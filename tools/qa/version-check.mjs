// 版の整合性を確かめる。元になる値は ProjectSettings の bundleVersion（実行時の Application.version）だけ。
//   node tools/qa/version-check.mjs                     開発中：書き方と、公開済みの版を使い回していないか
//   node tools/qa/version-check.mjs --tag v1.28.0       公開時：タグ・リリースノート・README と一致するか
//   node tools/qa/version-check.mjs --web Builds/WebGL  Web 版の HTML（フォルダーか https:// の URL）
//   node tools/qa/version-check.mjs --win Builds/Windows  Windows 版に入っている版
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const arg = n => { const i = process.argv.indexOf("--" + n); if (i < 0) return null; if (!process.argv[i + 1]) throw new Error("--" + n + " の値が無い"); return process.argv[i + 1]; };
const read = p => fs.readFileSync(path.join(root, p), "utf8");
const git = (...a) => { try { return execFileSync("git", ["-C", root, ...a], { encoding: "utf8", stdio: ["ignore", "pipe", "ignore"] }).trim(); } catch { return null; } };
const problems = [], done = [];
const check = (ok, name, why) => ok ? done.push(name) : problems.push(name + "：" + why);

const version = /^\s*bundleVersion:\s*(.+?)\s*$/m.exec(read("ProjectSettings/ProjectSettings.asset"))?.[1] ?? "";
const tag = "v" + version;
check(/^\d+\.\d+\.\d+(-(alpha|beta|rc)\.\d+)?$/.test(version), "版の書き方", `「${version}」は 1.28.0 か 1.28.0-beta.1 の形ではない`);

const release = arg("tag");
if (release) {
  check(release === tag, "タグ", `タグ ${release} と bundleVersion ${version} が違う`);
  const notes = `docs/RELEASE_NOTES_${release}.md`;
  check(fs.existsSync(path.join(root, notes)), "リリースノート", notes + " が無い");
  check(read("README.md").includes(release), "README", release + " が書かれていない");
} else if (git("rev-parse", "-q", "--verify", `refs/tags/${tag}`)) {
  // 公開済みの版と同じ番号のまま中身を変えると、どちらの版か画面で見分けられない
  const diff = git("diff", "--name-only", tag, "--", "Assets", "ProjectSettings", "Packages");
  check(diff === "", "公開済みの版の使い回し", diff === null ? "タグと比べられない" : `${tag} は公開済みなのに中身が違う。bundleVersion を上げる`);
}

const web = arg("web");
if (web) {
  const html = /^https?:/.test(web) ? await (await fetch(web.replace(/\/?$/, "/") + "index.html", { cache: "no-store" })).text() : fs.readFileSync(path.join(path.resolve(web), "index.html"), "utf8");
  const pick = re => re.exec(html)?.[1]?.trim() ?? "（無い）";
  const title = pick(/<title>([^<]*)<\/title>/), loading = pick(/<div id="ilw-version"[^>]*>([^<]*)</), product = pick(/productVersion:\s*"([^"]*)"/);
  check(title.endsWith(" " + tag), "Web：ページの題名", `「${title}」が ${tag} で終わらない`);
  check(loading === tag, "Web：読み込み画面", `「${loading}」が ${tag} と違う`);
  check(product === version, "Web：productVersion", `「${product}」が ${version} と違う`);
}

const win = arg("win");
if (win) {
  const data = fs.readdirSync(win).find(f => f.endsWith("_Data"));
  const bytes = data ? fs.readFileSync(path.join(win, data, "globalgamemanagers")) : Buffer.alloc(0);
  // Unity は文字列を「長さ 4 バイト＋中身」で書く。長さも見るので、1.28.0 と 1.28.0-beta.1 を取り違えない
  const size = Buffer.alloc(4); size.writeInt32LE(Buffer.byteLength(version));
  check(bytes.includes(Buffer.concat([size, Buffer.from(version)])), "Windows：埋め込まれた版", `${version} が見つからない`);
}

console.log(`bundleVersion ${version}`);
for (const d of done) console.log("○ " + d);
for (const p of problems) console.log("× " + p);
process.exit(problems.length ? 1 : 0);
