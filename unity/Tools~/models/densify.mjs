// Densify: refine the long-edged triangles of a hero's cloth so a sparse robe or gown stops reading as big flat planes
// (model-finish list, owner 2026-12-04: "large flat facets on Azura's gown and Vex's robe"). Not a shading fix: both meshes
// already have smooth normals in the game (Vex is welded at build time, Azura's gown is 2% flat); the planes are geometry,
// 3 m2 of gown on ~2,900 triangles.
//
// Every edge longer than the hero's threshold (picked so the hero lands on `tris`) is split at the midpoint of the curved
// PN-triangle edge through its two ends (cubic Bezier from the smoothed position normals: m = (p0+p1)/2 + (-w01 n0 - w10 n1)/8,
// capped at a quarter of the edge; linear past a 60 degree crease), so the new points bulge the cloth the way its normals say.
// The split depends on the edge's two positions only, so two triangles sharing an edge (across UV seams or soup copies) get
// the same point and no crack. Each triangle is re-cut by how many of its edges split (1 -> 2, 2 -> 3, 3 -> 4).
// New vertices are APPENDED and old ones stay (some unused), so every vertex-index tool still fits (face_lock.json,
// i3d_refit selections); UVs interpolate per corner, skin weights merge the two ends (top 4, normalised).
// Soups (image-to-3D, >= 90% flat, L085) stay soups: each new triangle gets its own corners with the face normal, and the
// build-time weld smooths them like the rest. Indexed (kit) meshes get averaged normals on the new vertices.
//
//   node densify.mjs HERO [IN.glb] [OUT.glb]      (default heroes_hd/SB_Hero_<hero>_HD.glb in place)
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { flatShare } from "./weld-hd.mjs";

const PLAN = {
  // the robe below the chest (y < 1.25 m): 15,462 triangles today, under the Legendary band; -> about 21k
  vex: { yMax: 1.25, tris: 21000 },
  // her gown (pelvis-dominated, 3 m2 on ~2,900 triangles), after decimate.mjs freed her legs and the gown's inside: -> 24k
  azura: { yMax: 1.2, bones: ["pelvis"], outward: true, tris: 23880 },   // edges it shares with outside triangles re-cut those too (+~100)
};

const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
const plan = PLAN[hero];
if (!plan) { console.error(`no plan for ${hero}; heroes: ${Object.keys(PLAN).join(" ")}`); process.exit(1); }
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const root = doc.getRoot();
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const soup = flatShare(prim) >= 0.9;
const A = { P: prim.getAttribute("POSITION"), N: prim.getAttribute("NORMAL"), UV: prim.getAttribute("TEXCOORD_0"), J: prim.getAttribute("JOINTS_0"), W: prim.getAttribute("WEIGHTS_0") };
for (const s of prim.listSemantics()) if (!["POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"].includes(s)) throw new Error(`unhandled attribute ${s}`);
if (prim.listTargets().length) throw new Error("morph targets: not handled");
const nv0 = A.P.getCount();
// decoded values (NORMAL and TEXCOORD_0 are stored normalised int16/uint16): read per element, write back as float
const arr = (a) => { const o = [], e = new Array(a.getElementSize()); for (let i = 0; i < a.getCount(); i++) o.push(...a.getElement(i, e)); return o; };
const dim = (a) => a.getElementSize();
const P = arr(A.P), N = arr(A.N), UV = arr(A.UV), J = arr(A.J), W = arr(A.W);
const idx = Array.from(prim.getIndices().getArray()), nt0 = idx.length / 3;
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = (a) => Math.hypot(a[0], a[1], a[2]), nrm = (a) => { const l = len(a) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };
const pos = (i) => [P[3 * i], P[3 * i + 1], P[3 * i + 2]];
const pk = (i) => `${Math.round(P[3 * i] * 1e4)},${Math.round(P[3 * i + 1] * 1e4)},${Math.round(P[3 * i + 2] * 1e4)}`;

// smoothed normal per position (area-weighted face normals of every triangle touching it)
const sn = new Map();
for (let t = 0; t < nt0; t++) {
  const [a, b, c] = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]];
  const fn = cross(sub(pos(b), pos(a)), sub(pos(c), pos(a)));
  for (const v of [a, b, c]) { const k = pk(v), s = sn.get(k) || [0, 0, 0]; sn.set(k, [s[0] + fn[0], s[1] + fn[1], s[2] + fn[2]]); }
}
for (const [k, v] of sn) sn.set(k, nrm(v));

// region triangles and their edges; pick the split threshold so the result lands near plan.tris
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const want = plan.bones ? new Set(jn.map((n, i) => (plan.bones.some((b) => n.startsWith(b)) ? i : -1)).filter((i) => i >= 0)) : null;
const domOf = (i) => { let k = 0; for (let q = 1; q < 4; q++) if (W[4 * i + q] > W[4 * i + k]) k = q; return J[4 * i + k]; };
const inRegion = (t) => {
  const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]];
  let y = 0; for (const i of v) y += P[3 * i + 1] / 3;
  if (y >= plan.yMax) return false;
  if (want && !v.every((i) => want.has(domOf(i)))) return false;
  if (plan.outward) {   // the outside of a gown only (its inner layer faces the body axis: decimate.mjs thins that)
    const n = cross(sub(pos(v[1]), pos(v[0])), sub(pos(v[2]), pos(v[0]))); const c = [0, 2].map((a) => (P[3 * v[0] + a] + P[3 * v[1] + a] + P[3 * v[2] + a]) / 3);
    if (n[0] * c[0] + n[2] * c[1] < 0) return false;
  }
  return true;
};
const edgeKey = (i, j) => { const a = pk(i), b = pk(j); return a < b ? a + "|" + b : b + "|" + a; };
const elen = new Map(), edgeTris = new Map();
for (let t = 0; t < nt0; t++) {
  if (!inRegion(t)) continue;
  for (let q = 0; q < 3; q++) {
    const i = idx[3 * t + q], j = idx[3 * t + (q + 1) % 3], k = edgeKey(i, j);
    elen.set(k, len(sub(pos(i), pos(j)))); edgeTris.set(k, (edgeTris.get(k) || 0) + 1);
  }
}
const sorted = [...elen.entries()].sort((a, b) => b[1] - a[1]);
let budget = plan.tris - nt0, split = new Set(), added = 0;
for (const [k] of sorted) { const add = edgeTris.get(k); if (added + add > budget) break; split.add(k); added += add; }
const thr = sorted[Math.max(0, split.size - 1)]?.[1] ?? 0;
// an edge on a region border also borders an outside triangle: split it there too (no T-junction), so outside triangles
// with a split edge are re-cut as well

// midpoint position per split edge (shared by every triangle on it)
const mid = new Map();
const midPos = (i, j) => {
  const k = edgeKey(i, j); if (mid.has(k)) return mid.get(k);
  const [p0, p1] = pk(i) < pk(j) ? [pos(i), pos(j)] : [pos(j), pos(i)];
  const [n0, n1] = pk(i) < pk(j) ? [sn.get(pk(i)), sn.get(pk(j))] : [sn.get(pk(j)), sn.get(pk(i))];
  const m = [(p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2];
  if (dot(n0, n1) > 0.5) {
    const w01 = dot(sub(p1, p0), n0), w10 = dot(sub(p0, p1), n1);
    let off = [(-w01 * n0[0] - w10 * n1[0]) / 8, (-w01 * n0[1] - w10 * n1[1]) / 8, (-w01 * n0[2] - w10 * n1[2]) / 8];
    const cap = 0.25 * len(sub(p1, p0)), ol = len(off); if (ol > cap) off = off.map((x) => x * cap / ol);
    m[0] += off[0]; m[1] += off[1]; m[2] += off[2];
  }
  mid.set(k, m); return m;
};

// new vertex builders
const dJ = dim(A.J), dUV = dim(A.UV);
const newV = (p, n, uv, jw) => {
  const v = P.length / 3;
  P.push(...p); N.push(...n); UV.push(...uv);
  const js = jw.slice(0, 4); while (js.length < 4) js.push([0, 0]);
  const s = js.reduce((a, x) => a + x[1], 0) || 1;
  for (const [j] of js) J.push(j); for (const [, w] of js) W.push(w / s);
  return v;
};
const jwOf = (i) => { const o = []; for (let q = 0; q < 4; q++) if (W[4 * i + q] > 0) o.push([J[dJ * i + q], W[4 * i + q]]); return o; };
const mergeJW = (a, b) => { const m = new Map(); for (const [j, w] of [...a, ...b]) m.set(j, (m.get(j) || 0) + w / 2); return [...m].sort((x, y) => y[1] - x[1]); };
const uvOf = (i) => [UV[dUV * i], UV[dUV * i + 1]];
const nOf = (i) => [N[3 * i], N[3 * i + 1], N[3 * i + 2]];
const midIdx = new Map();   // indexed meshes: one midpoint vertex per (vertex pair)
const midVertex = (i, j) => {
  const key = i < j ? `${i}_${j}` : `${j}_${i}`;
  if (!soup && midIdx.has(key)) return midIdx.get(key);
  const uv = [(uvOf(i)[0] + uvOf(j)[0]) / 2, (uvOf(i)[1] + uvOf(j)[1]) / 2];
  const v = newV(midPos(i, j), nrm([nOf(i)[0] + nOf(j)[0], nOf(i)[1] + nOf(j)[1], nOf(i)[2] + nOf(j)[2]]), uv, mergeJW(jwOf(i), jwOf(j)));
  if (!soup) midIdx.set(key, v); return v;
};

const out = [];
let recut = 0;
const emit = (a, b, c) => {
  if (!soup) { out.push(a, b, c); return; }
  // soup: own corners, face normal
  const fn = nrm(cross(sub(pos(b), pos(a)), sub(pos(c), pos(a))));
  for (const v of [a, b, c]) out.push(newV(pos(v), fn, uvOf(v), jwOf(v)));
};
for (let t = 0; t < nt0; t++) {
  const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]];
  const s = [0, 1, 2].map((q) => split.has(edgeKey(v[q], v[(q + 1) % 3])));
  const ns = s.filter(Boolean).length;
  if (!ns) { out.push(...v); continue; }
  recut++;
  // rotate so the pattern is canonical: one split -> on edge 0; two splits -> edges 0 and 1
  let r = 0;
  if (ns === 1) r = s.indexOf(true); else if (ns === 2) r = (s.indexOf(false) + 1) % 3;
  const c = [v[r], v[(r + 1) % 3], v[(r + 2) % 3]];
  const m0 = midVertex(c[0], c[1]), m1 = ns >= 2 ? midVertex(c[1], c[2]) : -1, m2 = ns === 3 ? midVertex(c[2], c[0]) : -1;
  if (ns === 1) { emit(c[0], m0, c[2]); emit(m0, c[1], c[2]); }
  else if (ns === 2) { emit(m0, c[1], m1); emit(c[0], m0, m1); emit(c[0], m1, c[2]); }
  else { emit(c[0], m0, m2); emit(m0, c[1], m1); emit(m2, m1, c[2]); emit(m0, m1, m2); }
}
const T = (a, C) => new C(a);
A.P.setArray(T(P, Float32Array)); A.N.setNormalized(false).setArray(T(N, Float32Array)); A.UV.setNormalized(false).setArray(T(UV, Float32Array));
A.J.setArray(T(J, A.J.getArray().constructor)); A.W.setArray(T(W, A.W.getArray().constructor));
const nvNew = P.length / 3;
prim.getIndices().setArray(nvNew > 65535 ? Uint32Array.from(out) : Uint16Array.from(out));
await io.write(dst, doc);
console.log(`${hero}: ${soup ? "soup" : "indexed"}, ${split.size} edges over ${(thr * 100).toFixed(1)} cm split, ${recut} triangles re-cut: ${nt0} -> ${out.length / 3} triangles, ${nv0} -> ${nvNew} vertices; wrote ${dst}`);
