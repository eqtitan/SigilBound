// Smoke gate (L262): a hero clip frame that is mostly glare means a broken pixel (a vertex without a normal becomes
// not-a-number in the shader) spread over the screen by bloom. Run 48789698700 passed with all 192 of Stormbearer's frames white.
// Only the clip pass is judged (files named *-clip-*): a hero on the plain dark stage has a mean brightness of at most about 55
// of 255, the broken frames at least 100. Battle beats are left out: a real ultimate's flash reaches 152.
// Usage: node tools/shot-glare.mjs <shots dir> [max mean brightness, default 90]. Same image readers as shot-magenta.mjs.
// Prints "bad: <file> <mean>" per frame over the limit; exit 1 if any, 2 if it cannot run.
import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
const req = createRequire(path.resolve("unity/Tools~/models/package.json"));
let jpeg, PNG;
try { jpeg = req("jpeg-js"); PNG = req("pngjs").PNG; } catch { console.log("skip: jpeg-js/pngjs not found"); process.exit(2); }
const dir = process.argv[2], max = Number(process.argv[3] || 90), files = [];
(function walk(d) { for (const e of fs.readdirSync(d, { withFileTypes: true })) {
  const p = path.join(d, e.name); if (e.isDirectory()) walk(p); else if (/-clip-.*\.(png|jpe?g)$/i.test(e.name)) files.push(p); } })(dir);
const mean = ({ data, width, height }) => {
  let n = 0, s = 0; const step = Math.max(1, Math.floor(Math.sqrt((width * height) / 4096)));
  for (let y = 0; y < height; y += step) for (let x = 0; x < width; x += step) { const i = (y * width + x) * 4; n++; s += (data[i] + data[i + 1] + data[i + 2]) / 3; }
  return s / n; };
let bad = 0, worst = 0;
for (const f of files) {
  let img; try { const buf = fs.readFileSync(f); img = /\.png$/i.test(f) ? PNG.sync.read(buf) : jpeg.decode(buf, { useTArray: true, maxMemoryUsageInMB: 1024 }); }
  catch { continue; }
  const m = mean(img); worst = Math.max(worst, m);
  if (m > max) { bad++; if (bad <= 10) console.log(`bad: ${path.relative(dir, f)} mean ${m.toFixed(0)} of 255`); }
}
console.log(`${bad ? "bad" : "ok"}: ${bad} of ${files.length} hero clip frames blown out (mean brightness over ${max}; worst ${worst.toFixed(0)})`);
process.exit(bad ? 1 : 0);
