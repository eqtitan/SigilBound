// Forehead fill for the short-haired kit heads (Lumen, Emeric, Abel, Wick; 2026-12-26). piece_fix.mjs dropFringe takes the
// pale strand-card teeth off the top of the forehead, which left its upper edge open a few millimetres under the hair: from the
// side one looked through that gap at the lit inside of the far temple (a bright L at the hairline, real build 51997811545).
// The forehead's open top edge is continued up under the hair shell by two rings (9 mm, then 24 mm, leaning in like the skull).
// New vertices copy their edge vertex's UV, normal, skin and face-rig deltas and go last; the new triangles go in before the hair
// layer's, which must stay the last `hairCap` triangles (extras). A second run finds `browFill` and does nothing.
//
//   node brow_fill.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<hero>_HD.glb in place; run after hair_fade_uv)
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const RINGS = [[0.009, 0.002], [0.024, 0.010]];   // [up, in] in metres
const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const ex = prim.getExtras() || {};
if (ex.browFill) { console.log(`${hero}: forehead already filled (${ex.browFill} triangles); nothing to do`); process.exit(0); }
if (!ex.hairCap) { console.error(`${hero}: no hair layer (run hair_cap.mjs first)`); process.exit(1); }
const P = prim.getAttribute("POSITION"), nv = P.getCount(), idx = Array.from(prim.getIndices().getArray()), body = idx.length - 3 * ex.hairCap;
const pos = (i) => P.getElement(i, []);
const key = (i) => pos(i).map((v) => Math.round(v * 1e4)).join();
const id = new Map(), rep = [], w = new Array(nv);
for (let i = 0; i < nv; i++) { const k = key(i); if (!id.has(k)) { id.set(k, rep.length); rep.push(i); } w[i] = id.get(k); }
// open edges (used by one triangle) of the forehead's top: between the temples, in front, above the brows
const edges = new Map();
for (let t = 0; t < body; t += 3) for (let k = 0; k < 3; k++) {
  const i = idx[t + k], j = idx[t + (k + 1) % 3], a = w[i], b = w[j]; if (a === b) continue;
  const e = a < b ? `${a}|${b}` : `${b}|${a}`; edges.set(e, edges.has(e) ? null : [i, j]);
}
const inBand = (i) => { const p = pos(i); return p[1] > 1.73 && p[1] < 1.775 && p[2] > 0.03 && Math.abs(p[0]) < 0.07; };
// only the piece the forehead itself belongs to (the hair shell has an open edge here too)
const up = rep.map((_, k) => k), root = (k) => { while (up[k] !== k) k = up[k] = up[up[k]]; return k; };
for (let t = 0; t < body; t += 3) for (let k = 1; k < 3; k++) up[root(w[idx[t]])] = root(w[idx[t + k]]);
let brow = 0, best = 9; rep.forEach((i, k) => { const p = pos(i), d = Math.hypot(p[0], p[1] - 1.70, p[2] - 0.115); if (d < best) { best = d; brow = k; } });
const top = [...edges.values()].filter((e) => e && e.every(inBand) && root(w[e[0]]) === root(brow));
// one connected chain that crosses the middle: anything else in the band is left alone
const near = (e, f) => e.some((i) => f.some((j) => w[i] === w[j]));
const chain = top.filter((e) => e.some((i) => Math.abs(pos(i)[0]) < 0.005));
for (let grew = true; grew;) { grew = false; for (const e of top) if (!chain.includes(e) && chain.some((f) => near(e, f))) { chain.push(e); grew = true; } }
const span = Math.max(...chain.flat().map((i) => Math.abs(pos(i)[0])));
if (chain.length < 10 || !(span > 0.045)) { console.error(`${hero}: no open forehead edge found (${chain.length} edges, half width ${span})`); process.exit(1); }
const from = [], at = [], made = new Map(), tris = [];
const ring = (i, r) => {
  if (r < 0) return i;
  const k = `${i}|${r}`; if (made.has(k)) return made.get(k);
  const p = pos(i), h = Math.hypot(p[0], p[2]), [up, inn] = RINGS[r];
  from.push(i); at.push([p[0] * (1 - inn / h), p[1] + up, p[2] * (1 - inn / h)]); made.set(k, nv + from.length - 1); return nv + from.length - 1;
};
// the neighbour across an open edge runs it the other way round, so the new faces look the same way as the forehead
for (const [i, j] of chain) for (let r = 0; r < RINGS.length; r++) { const a = ring(i, r - 1), b = ring(j, r - 1), c = ring(i, r), d = ring(j, r); tris.push(b, a, c, b, c, d); }
const grow = (a, isPos, delta) => {
  const s = a.getElementSize(), old = a.getArray(), out = new old.constructor(old.length + from.length * s); out.set(old);
  from.forEach((i, k) => { for (let q = 0; q < s; q++) out[old.length + k * s + q] = isPos && !delta ? at[k][q] : old[i * s + q]; });
  a.setArray(out);
};
for (const s of prim.listSemantics()) grow(prim.getAttribute(s), s === "POSITION", false);
for (const t of prim.listTargets()) for (const s of t.listSemantics()) grow(t.getAttribute(s), s === "POSITION", true);
const all = [...idx.slice(0, body), ...tris, ...idx.slice(body)];
prim.getIndices().setArray(nv + from.length > 65535 ? new Uint32Array(all) : new Uint16Array(all));
prim.setExtras({ ...ex, browFill: tris.length / 3 });
await io.write(dst, doc);
console.log(`${hero}: forehead edge of ${chain.length} edges (half width ${(span * 1000).toFixed(0)} mm) continued under the hair: ${tris.length / 3} triangles, ${from.length} vertices`);
