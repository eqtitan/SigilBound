// Smoke gate (L101): a shot that is mostly Unity's missing-material magenta means a destroyed or missing material or
// shader drew the scene (run 46666532958: 1530 of 1544 close-up shots had a magenta ground and sky; the tour passed).
// The same for a blown-out screen: one infinite pixel from a shader and bloom paints the middle of the picture white
// (proof 51172823136: every boss lair, 14 to 49% white; the 128 shots of the build before it all stay under 5%). Over 10% fails.
// Usage: node tools/shot-magenta.mjs <shots dir> [max share, default 0.25]. Needs jpeg-js and pngjs (NODE_PATH or
// unity/Tools~/models/node_modules). Prints "bad: <file> <share>" per shot over the limit; exit 1 if any, 2 if it cannot run.
import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
const req = createRequire(path.resolve("unity/Tools~/models/package.json"));
let jpeg, PNG;
try { jpeg = req("jpeg-js"); PNG = req("pngjs").PNG; } catch { console.log("skip: jpeg-js/pngjs not found"); process.exit(2); }
const dir = process.argv[2], max = Number(process.argv[3] || 0.25);
const files = [];
(function walk(d) { for (const e of fs.readdirSync(d, { withFileTypes: true })) {
  const p = path.join(d, e.name); if (e.isDirectory()) walk(p); else if (/\.(png|jpe?g)$/i.test(e.name)) files.push(p); } })(dir);
// Magenta under the game's lighting and grade: red and blue high, green far below both.
const share = ({ data, width, height }) => {
  let n = 0, m = 0, w = 0; const step = Math.max(1, Math.floor(Math.sqrt((width * height) / 4096)));
  for (let y = 0; y < height; y += step) for (let x = 0; x < width; x += step) {
    const i = (y * width + x) * 4, r = data[i], g = data[i + 1], b = data[i + 2]; n++;
    if (r > 170 && b > 150 && r - g > 110 && b - g > 90) m++;
    if (r > 250 && g > 250 && b > 250) w++; }
  return [m / n, w / n]; };
const maxWhite = 0.10;
let bad = 0, worst = 0;
for (const f of files) {
  let img; try { const buf = fs.readFileSync(f); img = /\.png$/i.test(f) ? PNG.sync.read(buf) : jpeg.decode(buf, { useTArray: true, maxMemoryUsageInMB: 1024 }); }
  catch { continue; }
  const [s, w] = share(img); worst = Math.max(worst, s);
  if (s > max) { bad++; if (bad <= 10) console.log(`bad: ${path.relative(dir, f)} ${(s * 100).toFixed(0)}% magenta`); }
  if (w > maxWhite) { bad++; if (bad <= 10) console.log(`bad: ${path.relative(dir, f)} ${(w * 100).toFixed(0)}% blown-out white`); }
}
console.log(`${bad ? "bad" : "ok"}: ${bad} of ${files.length} shots over ${(max * 100).toFixed(0)}% magenta or ${maxWhite * 100}% blown-out white (magenta worst ${(worst * 100).toFixed(0)}%)`);
process.exit(bad ? 1 : 0);
