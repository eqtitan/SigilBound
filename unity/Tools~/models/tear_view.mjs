// Contact sheet for tear_check.mjs (PLAN step 136): renders a hero's frames with the triangles the detector counts as torn
// in red, loose pieces in orange, still pieces in blue and pieces already apart in the bind pose (float) in purple, so every flag is LOOKED at before it is believed (L008).
// Flat grey z-buffer render, battle camera (33 degrees up, 55 degrees round) or from behind (--back), floor line drawn.
//
//   node tear_view.mjs HERO|FILE.glb OUT.png [clip:k ...] [--back] [--size N] [--az DEG] [--el DEG]
//     with no clip:k list: the six frames of the hero's worst clips (by torn area), up to 12 frames
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { PNG } from "pngjs";
import { loadHero, skin, prepare, measureDetail, checkHero, T } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const back = args.includes("--back");
const si = args.indexOf("--size"); const S = si >= 0 ? +args[si + 1] : 320;
const pos = args.filter((a, i) => !a.startsWith("--") && !(si >= 0 && i === si + 1) && !(i > 0 && (args[i - 1] === "--az" || args[i - 1] === "--el")));
const [heroArg, out, ...frames] = pos;
const file = heroArg.endsWith(".glb") ? heroArg : path.join(HERE, "heroes_hd", `SB_Hero_${heroArg}_HD.glb`);
const base = path.basename(file, ".glb"), id = (base.match(/^SB_Hero_(.+)_HD$/) || [])[1] || base.split("@")[0];
const PILOT = [0.08, 0.24, 0.4, 0.56, 0.72, 0.9];

let list = frames.map((f) => { const [c, k] = f.split(":"); return { clip: c, k: +k }; });
if (!list.length) {
  const r = checkHero(file, id, {});
  const byClip = {}; for (const x of r.rows) byClip[x.clip] = Math.max(byClip[x.clip] || 0, x.area + x.loose * 50 + x.still * 50);
  const worst = Object.entries(byClip).sort((a, b) => b[1] - a[1]).slice(0, 2).map((e) => e[0]);
  list = worst.flatMap((c) => PILOT.map((_, k) => ({ clip: c, k })));
}
const h = loadHero(file);
const restHead = skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6;
const unit = Math.max(0.3, restHead) / 1.6;
const m = prepare(h.P, h.I, unit, h.spring);
const cols = Math.min(6, list.length), rows = Math.ceil(list.length / cols);
const img = new PNG({ width: cols * S, height: rows * S });
img.data.fill(255);
const azi = args.indexOf("--az"), eli = args.indexOf("--el");   // --az DEG / --el DEG: any side (a prop in the right hand hides behind the body at 55)
const az = (azi >= 0 ? +args[azi + 1] : back ? -125 : 55) * Math.PI / 180, el = (eli >= 0 ? +args[eli + 1] : 33) * Math.PI / 180;
const fwd = [-Math.sin(az) * Math.cos(el), -Math.sin(el), -Math.cos(az) * Math.cos(el)];
const right = [Math.cos(az), 0, -Math.sin(az)];
const up = [fwd[1] * right[2] - fwd[2] * right[1], fwd[2] * right[0] - fwd[0] * right[2], fwd[0] * right[1] - fwd[1] * right[0]].map((x) => -x);
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const L = [0.4, 0.8, 0.45]; const ll = Math.hypot(...L); L.forEach((x, i) => (L[i] = x / ll));

list.forEach(({ clip, k }, idx) => {
  const { pos: P } = skin(h, clip, PILOT[k] ?? k);
  const d = measureDetail(m, P, 0);
  const ox = (idx % cols) * S, oy = Math.floor(idx / cols) * S;
  const zb = new Float64Array(S * S).fill(Infinity);
  const scl = S / (2.6 * unit), cy = 0.9 * unit;
  const proj = (v) => { const p = [P[v * 3], P[v * 3 + 1] - cy, P[v * 3 + 2]]; return [S / 2 + dot(p, right) * scl, S / 2 - dot(p, up) * scl, dot(p, fwd)]; };
  const pv = new Array(h.nv); for (let v = 0; v < h.nv; v++) pv[v] = proj(v);
  for (let t = 0; t < h.I.length; t += 3) {
    const a = pv[h.I[t]], b = pv[h.I[t + 1]], c = pv[h.I[t + 2]];
    const A = h.I[t], B = h.I[t + 1], C = h.I[t + 2];
    const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]; const nl = Math.hypot(...n) || 1;
    const sh = 0.35 + 0.6 * Math.abs(dot(n, L) / nl);
    const w = m.weld[A], pc = m.pid[w];
    let col = [200 * sh, 200 * sh, 200 * sh];
    if (d.tornTri[t / 3]) col = [230, 30, 30];
    else if (d.loosePiece.has(pc)) col = [255, 140, 0];
    else if (d.stillPiece.has(pc)) col = [30, 90, 230];
    else if (!m.attached[pc]) col = [150, 40, 200];
    const x0 = Math.max(0, Math.floor(Math.min(a[0], b[0], c[0]))), x1 = Math.min(S - 1, Math.ceil(Math.max(a[0], b[0], c[0])));
    const y0 = Math.max(0, Math.floor(Math.min(a[1], b[1], c[1]))), y1 = Math.min(S - 1, Math.ceil(Math.max(a[1], b[1], c[1])));
    const den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]); if (Math.abs(den) < 1e-9) continue;
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const l1 = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / den, l2 = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / den, l3 = 1 - l1 - l2;
      if (l1 < 0 || l2 < 0 || l3 < 0) continue;
      const z = l1 * a[2] + l2 * b[2] + l3 * c[2];
      if (z >= zb[y * S + x]) continue; zb[y * S + x] = z;
      const o = ((oy + y) * img.width + ox + x) * 4; img.data[o] = col[0]; img.data[o + 1] = col[1]; img.data[o + 2] = col[2];
    }
  }
  // floor: a ring of radius 0.6 units at y 0
  for (let s = 0; s < 400; s++) {
    const an = s / 400 * Math.PI * 2, p = [Math.cos(an) * 0.6 * unit, -cy, Math.sin(an) * 0.6 * unit];
    const x = Math.round(S / 2 + dot(p, right) * scl), y = Math.round(S / 2 - dot(p, up) * scl);
    if (x >= 0 && x < S && y >= 0 && y < S) { const o = ((oy + y) * img.width + ox + x) * 4; img.data[o] = 0; img.data[o + 1] = 160; img.data[o + 2] = 0; }
  }
  console.log(`${clip} ${k}: area=${d.r.area.toFixed(0)}cm2 share=${(d.r.share * 100).toFixed(2)}% loose=${d.r.loose}v still=${d.r.still}v sunk=${d.r.sunk.toFixed(0)}%`);
});
fs.writeFileSync(out, PNG.sync.write(img));
console.log("wrote", out);
