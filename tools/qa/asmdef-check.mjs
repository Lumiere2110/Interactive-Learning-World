// Unity を起動せずに、asmdef の区切りどおりに純C#層とそのテストをコンパイルする。
// Tests.DotNet は全ファイルを 1 つのアセンブリにまとめるので、internal の越境と asmdef の参照もれを見つけられない。
//   node tools/qa/asmdef-check.mjs [出力フォルダー]
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const out = path.resolve(process.argv[2] ?? path.join(os.tmpdir(), "ilw-asmdef-check"));
const walk = d => fs.readdirSync(d, { withFileTypes: true }).flatMap(e =>
  e.isDirectory() ? walk(path.join(d, e.name)) : [path.join(d, e.name)]);
const files = ["Assets/ILW/Pure", "Assets/ILW/Tests/Pure"].flatMap(d => walk(path.join(root, d)));
const asms = files.filter(f => f.endsWith(".asmdef")).map(f => ({ dir: path.dirname(f), ...JSON.parse(fs.readFileSync(f, "utf8").replace(/^\uFEFF/, "")), src: [] }));
const problems = [];
for (const f of files.filter(f => f.endsWith(".cs"))) {
  // Unity と同じく、いちばん近い親フォルダーの asmdef に属する
  const own = asms.filter(a => f.startsWith(a.dir + path.sep)).sort((a, b) => b.dir.length - a.dir.length)[0];
  if (own) own.src.push(f); else problems.push("asmdef に属していない：" + path.relative(root, f));
}
const names = new Set(asms.map(a => a.name));
const x = s => s.replace(/&/g, "&amp;").replace(/"/g, "&quot;");
for (const a of asms) {
  const test = a.name.includes(".Tests.");
  const refs = (a.references ?? []).filter(r => !/^Unity/.test(r));
  for (const r of refs.filter(r => !names.has(r))) problems.push(`${a.name} の参照先が無い：${r}`);
  const dir = path.join(out, a.name);
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, a.name + ".csproj"), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><Nullable>disable</Nullable><AssemblyName>${a.name}</AssemblyName>
<EnableDefaultCompileItems>false</EnableDefaultCompileItems><DisableTransitiveProjectReferences>true</DisableTransitiveProjectReferences>
<GenerateAssemblyInfo>false</GenerateAssemblyInfo><IsPackable>false</IsPackable></PropertyGroup><ItemGroup>
${a.src.map(f => `<Compile Include="${x(f)}" />`).join("\n")}
${refs.filter(r => names.has(r)).map(r => `<ProjectReference Include="../${r}/${r}.csproj" />`).join("\n")}
${test ? '<PackageReference Include="NUnit" Version="3.14.0" />' : ""}
</ItemGroup></Project>`);
}
fs.mkdirSync(path.join(out, "All"), { recursive: true });
fs.writeFileSync(path.join(out, "All/All.csproj"), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup>
${asms.map(a => `<ProjectReference Include="../${a.name}/${a.name}.csproj" />`).join("\n")}</ItemGroup></Project>`);
const r = spawnSync("dotnet", ["build", path.join(out, "All/All.csproj"), "-v:q", "-nologo", "-clp:NoSummary"], { encoding: "utf8", maxBuffer: 1 << 28 });
if (r.error) problems.push("dotnet を起動できない：" + r.error.message);
const errors = [...new Set((r.stdout ?? "").split(/\r?\n/).filter(l => /(: | )error /.test(l)).map(l => l.replace(root + path.sep, "").replace(/ \[.*\]$/, "").trim()))];
for (const p of [...problems, ...errors]) console.log(p);
if (r.status !== 0 && !errors.length) console.log(r.stdout, r.stderr);
const ok = r.status === 0 && !problems.length;
console.log(`${asms.length} アセンブリ、${asms.reduce((n, a) => n + a.src.length, 0)} ファイル：${ok ? "問題なし" : "失敗"}`);
process.exit(ok ? 0 : 1);
