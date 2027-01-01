// WebGL 版を手元のブラウザで開くための小さなサーバー。使い方：node tools/serve-webgl.mjs [フォルダ] [ポート]
// 自分のパソコンからだけ開ける（127.0.0.1）。外へは公開しない。
import http from "node:http";
import fs from "node:fs";
import path from "node:path";

const root = path.resolve(process.argv[2] ?? "Builds/WebGL");
const port = Number(process.argv[3] ?? 8797);
const types = { ".html": "text/html; charset=utf-8", ".js": "application/javascript", ".css": "text/css", ".png": "image/png", ".ico": "image/x-icon", ".wasm": "application/wasm" };

http.createServer((req, res) => {
  let file;
  try { file = path.join(root, decodeURIComponent(req.url.split("?")[0])); } catch { res.writeHead(400).end(); return; }
  if (file.endsWith(path.sep)) file += "index.html";
  if (!file.startsWith(root + path.sep)) { res.writeHead(403).end(); return; }
  fs.readFile(file, (error, data) => {
    if (error) { res.writeHead(404).end(); return; }
    res.writeHead(200, { "Content-Type": types[path.extname(file)] ?? "application/octet-stream", "Cache-Control": "no-cache" }).end(data);
  });
}).listen(port, "127.0.0.1", () => console.log(`http://localhost:${port} をブラウザで開いてください（終わるときは Ctrl+C）`));
