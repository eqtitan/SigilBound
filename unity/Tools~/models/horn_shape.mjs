// Reshape a hero's horns (owner 2026-12-04, Aelira: "only the horns and give the horns a cooler shape"): each old horn
// (a welded Head island reaching above `minTop`) is replaced by a swept, tapered, ridged horn along a curve given per hero
// (right side; the left one is mirrored in x). The new horn keeps the old one's texture (each new vertex takes the UV of the
// horn's own colour: one texel inside its largest triangle, as kit atlases are per-triangle charts), is rigid on the Head bone, starts buried in the head and ends
// in a sharp tip. The old horn vertices are removed (no morph targets on these heroes; face_lock entries must be empty).
// Usage: node horn_shape.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<hero>_HD.glb in place), then bake-maps --force
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HORNS = {
  // swept back from the temples under her halo and on behind it, the tip hooking up and in; 9 ridges; owner: lowered half the
  // 4.5 cm base radius (2.25 cm) so they sit lower into her temples (mock-up approved 2026-12-04), a slight spiral, flattened
  // 0.8 across; it stays outside the halo's 11.6 cm ring while it is at the ring's height (1.81-1.88 m after the hair move)
  aelira: { minTop: 2.0, path: [[0.06, 1.7175, 0.03], [0.12, 1.7325, 0.01], [0.17, 1.7675, -0.05], [0.19, 1.8225, -0.13], [0.18, 1.8825, -0.21], [0.14, 1.9475, -0.25], [0.1, 1.9975, -0.215]],
    r0: 0.045, taper: 1.0, along: 20, around: 10, ridges: 9, ridgeAmp: 0.18, flat: 0.8, twist: 1.6, bury: 0.15 },
};

const HERE = path.dirname(fileURLToPath(import.meta.url));
const hero = process.argv[2], H = HORNS[hero];
if (!H) { console.error(`no horn entry for ${hero}`); process.exit(1); }
const inp = process.argv[3] || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), out = process.argv[4] || inp;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(inp), root = doc.getRoot();
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
if (prim.listTargets().length) throw new Error("morph targets: not handled");
for (const s of prim.listSemantics()) if (!["POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"].includes(s)) throw new Error(`unhandled attribute ${s}`);
const A = { P: prim.getAttribute("POSITION"), N: prim.getAttribute("NORMAL"), UV: prim.getAttribute("TEXCOORD_0"), J: prim.getAttribute("JOINTS_0"), W: prim.getAttribute("WEIGHTS_0") };
// normals and UVs are stored as normalized integers: read them as floats (getElement de-normalizes)
const readF = (acc, w) => { const o = [], e = new Array(w); for (let i = 0; i < acc.getCount(); i++) { acc.getElement(i, e); o.push(...e); } return o; };
const P = Array.from(A.P.getArray()), N = readF(A.N, 3), UV = readF(A.UV, 2), J = Array.from(A.J.getArray()), W = Array.from(A.W.getArray());
const idx = Array.from(prim.getIndices().getArray()), nv = P.length / 3, nt = idx.length / 3;
const skin = root.listSkins()[0], jn = skin.listJoints().map((j) => j.getName()), hb = jn.indexOf("Head");
const pos = (i) => [P[3 * i], P[3 * i + 1], P[3 * i + 2]];
const dom = (i) => { let b = 0; for (let k = 1; k < 4; k++) if (W[4 * i + k] > W[4 * i + b]) b = k; return J[4 * i + b]; };

// welded islands
const key = (i) => `${Math.round(P[3 * i] * 1e4)},${Math.round(P[3 * i + 1] * 1e4)},${Math.round(P[3 * i + 2] * 1e4)}`;
const kid = new Map(), K = new Int32Array(nv); for (let i = 0; i < nv; i++) { const k = key(i); if (!kid.has(k)) kid.set(k, kid.size); K[i] = kid.get(k); }
const par = Int32Array.from({ length: kid.size }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < nt; t++) { const a = find(K[idx[3 * t]]); par[find(K[idx[3 * t + 1]])] = a; par[find(K[idx[3 * t + 2]])] = a; }
const isl = new Map(); for (let t = 0; t < nt; t++) { const c = find(K[idx[3 * t]]); if (!isl.has(c)) isl.set(c, { tris: [], verts: new Set() }); isl.get(c).tris.push(t); for (let k = 0; k < 3; k++) isl.get(c).verts.add(idx[3 * t + k]); }
const horns = [...isl.values()].filter((h) => [...h.verts].every((i) => dom(i) === hb) && [...h.verts].some((i) => pos(i)[1] > H.minTop));
if (horns.length !== 2) throw new Error(`expected 2 horns, found ${horns.length}`);

// curve helpers
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], mul = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const norm = (a) => mul(a, 1 / Math.hypot(...a));
function catmull(pts, u) {   // u in [0, 1] over the whole polyline, centripetal-free uniform Catmull-Rom
  const n = pts.length - 1, f = Math.min(n - 1e-9, u * n), i = Math.floor(f), t = f - i;
  const p0 = pts[Math.max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.min(n, i + 2)];
  return [0, 1, 2].map((k) => 0.5 * (2 * p1[k] + (-p0[k] + p2[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t * t + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * t * t * t));
}

const drop = new Set(), newP = [], newN = [], newUV = [], newJ = [], newW = [], newIdx = [];
for (const h of horns) {
  const vs = [...h.verts], side = Math.sign(vs.reduce((a, i) => a + pos(i)[0], 0));
  for (const t of h.tris) drop.add(t);
  // old horn parameterisation for UVs: root = the 20 vertices nearest the head axis, axis root -> tip
  const byX = vs.slice().sort((a, b) => Math.abs(pos(a)[0]) - Math.abs(pos(b)[0])), r0 = byX.slice(0, 20).reduce((a, i) => add(a, mul(pos(i), 1 / 20)), [0, 0, 0]);
  const tipV = vs.reduce((a, i) => (pos(i)[1] > pos(a)[1] ? i : a)), ax = sub(pos(tipV), r0), L = Math.hypot(...ax), axn = norm(ax);
  const ref = norm(cross(axn, [0, 0, 1])), ref2 = cross(axn, ref);
  const old = vs.map((i) => { const d = sub(pos(i), r0), s = dot(d, axn) / L, q = sub(d, mul(axn, dot(d, axn))); return { i, s, a: Math.atan2(dot(q, ref2), dot(q, ref)) }; });
  let bigT = h.tris[0], bigA = 0; for (const t of h.tris) { const [a0, a1, a2] = [0, 1, 2].map((k) => pos(idx[3 * t + k])), ar = Math.hypot(...cross(sub(a1, a0), sub(a2, a0))); if (ar > bigA) { bigA = ar; bigT = t; } }
  const uvC = [0, 1].map((k) => (UV[2 * idx[3 * bigT] + k] + UV[2 * idx[3 * bigT + 1] + k] + UV[2 * idx[3 * bigT + 2] + k]) / 3);
  const uvOf = () => uvC;   // one texel of the horn's own colour for the whole horn: kit atlases are per-triangle charts
  const uvNearest = (s, a) => { let best = old[0], bd = 9; for (const o of old) { let da = Math.abs(o.a - a); da = Math.min(da, 2 * Math.PI - da); const d = (o.s - s) ** 2 + (da / (2 * Math.PI) * 0.3) ** 2; if (d < bd) { bd = d; best = o; } } return [UV[2 * best.i], UV[2 * best.i + 1]]; };
  // the new horn
  const pts = H.path.map((p) => [p[0] * side, p[1], p[2]]), base = nv + newP.length / 3, M = H.along, R = H.around;
  let tan = norm(sub(catmull(pts, 0.01), catmull(pts, 0))), nrm = norm(cross(tan, [0, 1, 0])); if (!isFinite(nrm[0])) nrm = [1, 0, 0];
  const ringStart = [];
  for (let m = 0; m <= M; m++) {
    const u = m / M, c = catmull(pts, u), t2 = norm(sub(catmull(pts, Math.min(1, u + 0.01)), catmull(pts, Math.max(0, u - 0.01))));
    nrm = norm(sub(nrm, mul(t2, dot(nrm, t2)))); tan = t2; const bin = cross(tan, nrm);   // parallel transport
    const s = Math.max(0, (u - H.bury) / (1 - H.bury));   // the buried start keeps the root radius
    const r = H.r0 * Math.pow(1 - u, H.taper ?? 0.85) * (1 + H.ridgeAmp * Math.sin(2 * Math.PI * H.ridges * s) * (1 - u));
    ringStart.push(newP.length / 3);
    if (m === M) { newP.push(...c); newUV.push(...uvOf(1, 0)); newJ.push(hb, 0, 0, 0); newW.push(1, 0, 0, 0); continue; }
    for (let k = 0; k < R; k++) {
      const a = 2 * Math.PI * k / R + H.twist * u * side, v = add(c, add(mul(nrm, Math.cos(a) * r), mul(bin, Math.sin(a) * r * H.flat)));
      newP.push(...v); newUV.push(...uvOf(s, Math.atan2(Math.sin(a), Math.cos(a)))); newJ.push(hb, 0, 0, 0); newW.push(1, 0, 0, 0);
    }
  }
  for (let m = 0; m < M; m++) for (let k = 0; k < R; k++) {
    const a0 = base + ringStart[m] - ringStart[0] + k, a1 = base + ringStart[m] - ringStart[0] + (k + 1) % R;
    if (m === M - 1) { const tip = base + ringStart[M] - ringStart[0]; newIdx.push(a0, a1, tip); continue; }
    const b0 = a0 + R, b1 = a1 + R; newIdx.push(a0, a1, b1, a0, b1, b0);
  }
  // winding: outward normals (the first ring's triangle faces away from the axis)
  const [i0, i1, i2] = newIdx.slice(-((M - 1) * R * 6 + R * 3), -((M - 1) * R * 6 + R * 3) + 3).map((g) => g - nv), pp = (g) => newP.slice(3 * g, 3 * g + 3);
  const fn = cross(sub(pp(i1), pp(i0)), sub(pp(i2), pp(i0))), out0 = sub(pp(i0), catmull(pts, 0));
  if (dot(fn, out0) < 0) for (let g = newIdx.length - ((M - 1) * R * 6 + R * 3); g < newIdx.length; g += 3) [newIdx[g + 1], newIdx[g + 2]] = [newIdx[g + 2], newIdx[g + 1]];
  console.log(`${hero}: horn x${side > 0 ? "+" : "-"} replaced: ${h.tris.length} -> ${(M - 1) * R * 2 + R} triangles`);
}
// smooth normals for the new vertices
const nn = new Float64Array(newP.length);
for (let g = 0; g < newIdx.length; g += 3) {
  const [a, b, c] = [newIdx[g] - nv, newIdx[g + 1] - nv, newIdx[g + 2] - nv], pa = newP.slice(3 * a, 3 * a + 3), pb = newP.slice(3 * b, 3 * b + 3), pc = newP.slice(3 * c, 3 * c + 3);
  const f = cross(sub(pb, pa), sub(pc, pa)); for (const v of [a, b, c]) for (let k = 0; k < 3; k++) nn[3 * v + k] += f[k];
}
for (let v = 0; v < newP.length / 3; v++) { const l = Math.hypot(nn[3 * v], nn[3 * v + 1], nn[3 * v + 2]) || 1; newN.push(nn[3 * v] / l, nn[3 * v + 1] / l, nn[3 * v + 2] / l); }

// assemble: keep every triangle but the old horns, append the new ones, then drop the vertices nothing uses
const keep = []; for (let t = 0; t < nt; t++) if (!drop.has(t)) keep.push(idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]);
const allIdx = keep.concat(newIdx), allP = P.concat(newP), allN = N.concat(newN), allUV = UV.concat(newUV), allJ = J.concat(newJ), allW = W.concat(newW);
const used = new Int32Array(allP.length / 3).fill(-1); let n2 = 0; for (const g of allIdx) if (used[g] < 0) used[g] = n2++;
const take = (arr, w) => { const o = new Array(n2 * w); for (let v = 0; v < used.length; v++) if (used[v] >= 0) for (let k = 0; k < w; k++) o[used[v] * w + k] = arr[v * w + k]; return o; };
A.P.setArray(Float32Array.from(take(allP, 3))); A.N.setNormalized(false).setArray(Float32Array.from(take(allN, 3))); A.UV.setNormalized(false).setArray(Float32Array.from(take(allUV, 2)));
A.J.setArray(new (A.J.getArray().constructor)(take(allJ, 4))); A.W.setArray(new (A.W.getArray().constructor)(take(allW, 4)));
const remap = allIdx.map((g) => used[g]); prim.getIndices().setArray(n2 > 65535 ? Uint32Array.from(remap) : Uint16Array.from(remap));
console.log(`${hero}: ${nt} -> ${remap.length / 3} triangles, ${nv} -> ${n2} vertices`);
await io.write(out, doc); console.log(`wrote ${out}`);
