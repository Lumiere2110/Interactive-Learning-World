// 全教材の一覧を教材ファイルから作る（読むだけ。何も書きかえない）。
//   node tools/qa/lesson-inventory.mjs          … Markdown の表
//   node tools/qa/lesson-inventory.mjs --json   … 移植計画などに使う JSON
//   node tools/qa/lesson-inventory.mjs --check  … 文章のデータで見つかる問題だけ（あれば終了コード 1）
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const at = (...p) => path.join(root, "Assets/ILW", ...p);
const read = f => JSON.parse(fs.readFileSync(f, "utf8").replace(/^\uFEFF/, ""));
const files = (dir, ext) => fs.readdirSync(dir, { recursive: true }).map(f => path.join(dir, f)).filter(f => f.endsWith(ext));
const sources = files(at("Pure/Lessons"), ".cs").map(f => ({ name: path.basename(f, ".cs"), text: fs.readFileSync(f, "utf8") }));

const lessons = fs.readdirSync(at("Resources/Lessons")).filter(f => f.endsWith(".json")).sort().map(f => {
  const j = read(at("Resources/Lessons", f)), texts = j.texts ?? {}, keys = Object.keys(texts);
  const pick = re => keys.filter(k => re.test(k)).map(k => texts[k]);
  const source = sources.find(s => s.text.includes(`"${j.id}"`));
  return {
    id: j.id, title: j.title, goals: j.goals ?? [], prerequisites: j.about?.prerequisites ?? null, updated: j.about?.updated ?? null,
    modes: pick(/^option\.mode\.\d+$/), presets: pick(/^preset\./), exercises: pick(/^exercise\.[^.]+\.title$/),
    predictions: keys.filter(k => /^predict\./.test(k)).length, mistakes: keys.filter(k => /\.mistake\./.test(k)).length,
    formulas: (j.formulas ?? []).length, source: source?.name ?? null,
    models: source ? [...source.text.matchAll(/^using (ILW\.Models\.[\w.]+);/gm)].map(m => m[1]) : [],
    lab: !!source && /:\s*LabLesson\b/.test(source.text), raw: j,
  };
});

const algorithms = fs.readdirSync(at("Resources/Lab/Algorithms"), { withFileTypes: true }).filter(d => d.isDirectory()).map(d => {
  const j = read(at("Resources/Lab/Algorithms", d.name, "content.json"));
  return { id: d.name, title: j.title ?? j.name ?? d.name, summary: j.summary ?? "" };
});

function* strings(value, where) {
  if (typeof value === "string") yield [where, value];
  else if (value && typeof value === "object") for (const [k, v] of Object.entries(value)) yield* strings(v, where ? `${where}.${k}` : k);
}

const problems = [];
const ids = new Set([...lessons.map(l => l.id), ...algorithms.map(a => a.id)]);
for (const l of lessons) {
  if (!l.raw.about) problems.push(`${l.id}: 更新日・出典（about）が無い`);
  for (const p of l.prerequisites ?? []) if (!ids.has(p)) problems.push(`${l.id}: 前提の教材 ${p} が無い`);
  for (const [where, s] of strings(l.raw, ""))
    if (!where.startsWith("texts.") && !where.endsWith("layout") && /[_^]\{\w|\\(frac|sqrt|paren)/.test(s)) problems.push(`${l.id}: ${where} に数式の書き方がそのまま入っている：${s.slice(0, 60)}`);
}

const arg = process.argv[2];
if (arg === "--json") console.log(JSON.stringify({ lessons: lessons.map(({ raw, ...l }) => l), algorithms }, null, 1));
else if (arg === "--check") { console.log(problems.join("\n") || "問題なし"); process.exitCode = problems.length ? 1 : 0; }
else {
  console.log(`| 教材 ID | 題名 | モード | 問題 | 予測 | 前提 | 実装 |\n|---|---|--:|--:|--:|---|---|`);
  for (const l of lessons) console.log(`| ${l.id} | ${l.title} | ${l.modes.length} | ${l.exercises.length} | ${l.predictions} | ${(l.prerequisites ?? []).join("、") || "なし"} | ${l.source ?? "？"} |`);
  console.log(`\nLAB ${algorithms.length} 教材：${algorithms.map(a => a.id).join("、")}`);
}
