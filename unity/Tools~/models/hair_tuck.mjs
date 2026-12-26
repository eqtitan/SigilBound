// Tucks the hair layer under the hair shell on the short-haired kit heads (Lumen, Emeric, Abel, Wick; 2026-12-26). The kit cuts the
// scalp off in a ragged line a little under the shell. hair_cap.mjs lifts the layer 4 mm off that scalp, so the ragged line came
// out through the shell behind the ears, and between the two one saw into the hollow head (real build 52004227286).
// 1. A layer vertex over or close under the shell goes back to `GAP` under it, and one on the ragged line to `RIM` off the skin.
// 2. The layer's edge along the scalp's own open edge is continued up under the shell by two rings of hair.
// New vertices and triangles go last, so the layer is still the last `hairCap` triangles. A second run does nothing (`hairTuck`).
//
//   node hair_tuck.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<hero>_HD.glb in place; run after hair_fade_uv)
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const GAP = 0.0015, SKIN = 0.0004, RIM = 0.0008, REACH = 0.025, RINGS = [[0.010, 0.001], [0.024, 0.004]];   // metres; rings: [up along the skull, in]
const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const ex = prim.getExtras() || {};
if (ex.hairTuck) { console.log(`${hero}: hair layer already tucked; nothing to do`); process.exit(0); }
if (!ex.hairCap) { console.error(`${hero}: no hair layer (run hair_cap.mjs first)`); process.exit(1); }
const attr = (s) => prim.getAttribute(s), P = attr("POSITION"), nv = P.getCount();
const idx = Array.from(prim.getIndices().getArray()), body = idx.length - 3 * ex.hairCap;
const get = (a, i) => a.getElement(i, []), pos = (i) => get(P, i);
const sub = (a, b) => a.map((v, k) => v - b[k]), dot = (a, b) => a.reduce((s, v, k) => s + v * b[k], 0), mad = (a, b, s) => a.map((v, k) => v + b[k] * s);
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], unit = (a) => { const l = Math.hypot(...a) || 1; return a.map((v) => v / l); };
// welded pieces of the body
const id = new Map(), w = new Array(nv), rep = [];
for (let i = 0; i < nv; i++) { const k = pos(i).map((v) => Math.round(v * 1e4)).join(); if (!id.has(k)) { id.set(k, rep.length); rep.push(i); } w[i] = id.get(k); }
const up = rep.map((_, k) => k), root = (k) => { while (up[k] !== k) k = up[k] = up[up[k]]; return k; };
for (let t = 0; t < body; t += 3) for (let k = 1; k < 3; k++) up[root(w[idx[t]])] = root(w[idx[t + k]]);
// the scalp vertex under each layer vertex: same texel, at most the layer's thickness away
const layer = [...new Set(idx.slice(body))], inLayer = new Set(layer), UV = attr("TEXCOORD_0"), under = new Map();
for (const i of layer) {
  const p = pos(i), t = get(UV, i); let best = 0.006;
  for (let q = 0; q < body; q++) { const j = idx[q]; const d = Math.hypot(...sub(pos(j), p)); if (d < best && Math.hypot(...sub(get(UV, j), t)) < 1e-4) { best = d; under.set(i, j); } }
}
const scalp = root(w[[...under.values()][0]]);
// the hair shell: the biggest other piece that covers the crown
const size = new Map(); for (let t = 0; t < body; t += 3) { const c = root(w[idx[t]]); if (c === scalp) continue; const s = size.get(c) || { n: 0, top: -9 }; s.n++; for (let k = 0; k < 3; k++) { const p = pos(idx[t + k]); if (Math.hypot(p[0], p[2]) < 0.12) s.top = Math.max(s.top, p[1]); } size.set(c, s); }
const shell = [...size].filter(([, s]) => s.top > 1.80 && s.top < 1.90).sort((a, b) => b[1].n - a[1].n)[0];
if (!shell) { console.error(`${hero}: no hair shell found`); process.exit(1); }
const faces = []; for (let t = 0; t < body; t += 3) if (root(w[idx[t]]) === shell[0]) faces.push([0, 1, 2].map((k) => pos(idx[t + k])));
// how far out along n the shell's nearest face is, from `back` inside to `REACH` outside
const toShell = (p, n, back) => {
  let best = null;
  for (const [a, b, c] of faces) {
    const e = sub(b, a), f = sub(c, a), h = cross(n, f), det = dot(e, h); if (Math.abs(det) < 1e-12) continue;
    const s = sub(p, a), u = dot(s, h) / det; if (u < 0 || u > 1) continue;
    const q = cross(s, e), v = dot(n, q) / det; if (v < 0 || u + v > 1) continue;
    const t = dot(f, q) / det; if (t > -back && t < REACH && (best === null || t < best)) best = t;
  }
  return best;
};
const sn = new Map();   // smoothed scalp normal
for (let t = 0; t < body; t += 3) { if (root(w[idx[t]]) !== scalp) continue; const v = [0, 1, 2].map((k) => idx[t + k]), n = cross(sub(pos(v[1]), pos(v[0])), sub(pos(v[2]), pos(v[0]))); for (const i of v) sn.set(w[i], mad(sn.get(w[i]) || [0, 0, 0], n, 1)); }
const normal = (i) => unit(sn.get(w[under.get(i)]));
// open edges of the scalp
const open = new Set(), count = new Map();
for (let t = 0; t < body; t += 3) for (let k = 0; k < 3; k++) { const a = w[idx[t + k]], b = w[idx[t + (k + 1) % 3]]; if (a !== b) { const e = a < b ? `${a}|${b}` : `${b}|${a}`; count.set(e, (count.get(e) || 0) + 1); } }
for (const [e, n] of count) if (n === 1) open.add(e);
const rim = new Set([...open].flatMap((e) => e.split("|").map(Number)));
let tucked = 0; const moved = new Map();
for (const i of under.keys()) {
  const s = pos(under.get(i)), n = normal(i), off = dot(sub(pos(i), s), n), t = toShell(s, n, 0.004);
  const lift = Math.max(SKIN, Math.min(off, t === null ? off : t - GAP, rim.has(w[under.get(i)]) ? RIM : off));   // never below the skin
  if (lift < off - 1e-6) { moved.set(i, mad(s, n, lift)); tucked++; }
}
const at = (i) => moved.get(i) || pos(i);
const edges = [];
for (let t = body; t < idx.length; t += 3) for (let k = 0; k < 3; k++) {
  const i = idx[t + k], j = idx[t + (k + 1) % 3], o = idx[t + (k + 2) % 3]; if (!under.has(i) || !under.has(j)) continue;
  const a = w[under.get(i)], b = w[under.get(j)]; if (open.has(a < b ? `${a}|${b}` : `${b}|${a}`)) edges.push([i, j, o]);
}
if (edges.length < 10) { console.error(`${hero}: only ${edges.length} layer edges on the scalp's open edge`); process.exit(1); }
// hair UV carries on: the affine map of the edge's own triangle, averaged where two edges meet
const U1 = attr("TEXCOORD_1"), from = [], where = [], hairUv = [], made = new Map(), tris = [];
const carry = ([i, j, o], p) => {
  const a = pos(i), e = sub(pos(j), a), f = sub(pos(o), a), d = sub(p, a), ee = dot(e, e), ef = dot(e, f), ff = dot(f, f), de = dot(d, e), df = dot(d, f), D = ee * ff - ef * ef;
  const u = (ff * de - ef * df) / D, v = (ee * df - ef * de) / D, A = get(U1, i), B = get(U1, j), C = get(U1, o); return A.map((x, k) => x + u * (B[k] - x) + v * (C[k] - x));
};
const ring = (i, r, edge) => {
  if (r < 0) return i;
  const k = `${w[under.get(i)]}|${i}|${r}`; let m = made.get(k);
  if (m === undefined) {
    const n = normal(i), rise = unit(mad([0, 1, 0], n, -n[1])), [u, inn] = RINGS[r]; let p = mad(mad(at(i), rise, u), n, -inn);
    const t = toShell(p, n, 0.02); if (t !== null && t < GAP) p = mad(p, n, t - GAP);   // never through the shell
    m = from.length; from.push(i); where.push(p); hairUv.push([0, 0, 0]); made.set(k, m);
  }
  const c = carry(edge, where[m]); hairUv[m][0] += c[0]; hairUv[m][1] += c[1]; hairUv[m][2]++;
  return nv + m;
};
for (const e of edges) { const [i, j] = e; for (let r = 0; r < RINGS.length; r++) { const a = ring(i, r - 1, e), b = ring(j, r - 1, e), c = ring(i, r, e), d = ring(j, r, e); tris.push(b, a, c, b, c, d); } }
for (const [i, p] of moved) P.setElement(i, p);
for (const s of prim.listSemantics()) {
  const a = attr(s), z = a.getElementSize(), old = a.getArray(), out = new old.constructor(old.length + from.length * z); out.set(old);
  from.forEach((i, k) => { for (let q = 0; q < z; q++) out[old.length + k * z + q] = old[i * z + q]; });
  a.setArray(out);
  if (s === "POSITION") where.forEach((p, k) => a.setElement(nv + k, p));
  if (s === "TEXCOORD_1") hairUv.forEach(([u, v, n], k) => a.setElement(nv + k, [u / n, v / n]));
}
for (const t of prim.listTargets()) for (const s of t.listSemantics()) {
  const a = t.getAttribute(s), z = a.getElementSize(), old = a.getArray(), out = new old.constructor(old.length + from.length * z); out.set(old);
  from.forEach((i, k) => { for (let q = 0; q < z; q++) out[old.length + k * z + q] = old[i * z + q]; }); a.setArray(out);
}
const all = [...idx, ...tris];
prim.getIndices().setArray(nv + from.length > 65535 ? new Uint32Array(all) : new Uint16Array(all));
prim.setExtras({ ...ex, hairCap: ex.hairCap + tris.length / 3, hairTuck: tris.length / 3 });
await io.write(dst, doc);
console.log(`${hero}: ${tucked} of ${layer.length} layer vertices tucked under the hair shell, ${edges.length} edges continued: ${tris.length / 3} triangles, ${from.length} vertices`);
