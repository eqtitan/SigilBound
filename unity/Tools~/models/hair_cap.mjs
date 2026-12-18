// Hair cap: bring a kit hero's hair down to a clean hairline when the hair shell ends high with bare scalp under it
// (owner 2026-12-04, Morwenna: "hair is not on correctly look at the ear ... look at the gap in the hair right where an
// ear should fit"). The scalp triangles above the hero's hairline (hair_cap.json: a line y(z), the ear left bare, nothing
// above `top` where the shell already covers; every triangle reaching above the line) are copied as a new layer, pushed out along the smoothed scalp normal by up
// to `offset` (0 at the line, full `fade` above it, so the edge lies on the scalp with no step), with the scalp's own UVs
// and skin weights. The copied texels are painted as hair by albedo_recolor.py (rule "hairline", the same line), so the
// cap and the scalp under it both read as hair.
// New vertices and triangles are APPENDED (every old index stays: face_lock.json, face-rig morphs, physics chains).
// Run once on the shipped GLB (a second run adds a second layer: the tool refuses if the cap is already there).
//
//   node hair_cap.mjs HERO [IN.glb] [OUT.glb]
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
const cfg = JSON.parse(fs.readFileSync(path.join(HERE, "hair_cap.json"), "utf8"))[hero];
if (!cfg) { console.error(`no hairline for ${hero} in hair_cap.json`); process.exit(1); }
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const root = doc.getRoot();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
if (prim.listTargets().length) throw new Error("morph targets: run hair_cap before face-rig.mjs");
const ex = prim.getExtras() || {};
if (ex.hairCap) { console.log(`${hero}: hair cap already there (${ex.hairCap} triangles); nothing to do`); process.exit(0); }
const A = { P: prim.getAttribute("POSITION"), N: prim.getAttribute("NORMAL"), UV: prim.getAttribute("TEXCOORD_0"), J: prim.getAttribute("JOINTS_0"), W: prim.getAttribute("WEIGHTS_0") };
for (const s of prim.listSemantics()) if (!["POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"].includes(s)) throw new Error(`unhandled attribute ${s}`);
const read = (a) => { const o = [], e = new Array(a.getElementSize()); for (let i = 0; i < a.getCount(); i++) o.push(...a.getElement(i, e)); return o; };
const P = read(A.P), N = read(A.N), UV = read(A.UV), J = read(A.J), W = read(A.W);
const idx = Array.from(prim.getIndices().getArray()), nt = idx.length / 3, nv0 = P.length / 3;
const pos = (i) => [P[3 * i], P[3 * i + 1], P[3 * i + 2]];
const head = jn.indexOf("Head");
const dom = (i) => { let k = 0; for (let q = 1; q < 4; q++) if (W[4 * i + q] > W[4 * i + k]) k = q; return J[4 * i + k]; };
const lineY = (z) => { const L = cfg.line; if (z <= L[0][0]) return L[0][1]; for (let k = 1; k < L.length; k++) if (z <= L[k][0]) { const t = (z - L[k - 1][0]) / (L[k][0] - L[k - 1][0]); return L[k - 1][1] + t * (L[k][1] - L[k - 1][1]); } return L[L.length - 1][1]; };
const [eax, eay, eaz, rx, ry, rz] = cfg.ear;   // ellipsoid round the ear (|x|, y, z centre and radii)
const earD = (p) => ((Math.abs(p[0]) - eax) / rx) ** 2 + ((p[1] - eay) / ry) ** 2 + ((p[2] - eaz) / rz) ** 2;
const earV = []; for (let i = 0; i < nv0; i++) { const p = pos(i); if (cfg.earX && Math.abs(p[0]) > cfg.earX && earD(p) < 1) earV.push(p); }
const nearEar = (p, m) => cfg.earX ? earV.some((e) => (e[0] - p[0]) ** 2 + (e[1] - p[1]) ** 2 + (e[2] - p[2]) ** 2 < m * m) : earD(p) < 1.3;
// the scalp: the largest welded island among Head-dominated triangles (the skin; hair, brows, eyes are their own islands)
const key = (i) => `${Math.round(P[3 * i] * 1e4)},${Math.round(P[3 * i + 1] * 1e4)},${Math.round(P[3 * i + 2] * 1e4)}`;
const rep = new Map(), r = new Int32Array(nv0); for (let i = 0; i < nv0; i++) { const k = key(i); if (!rep.has(k)) rep.set(k, i); r[i] = rep.get(k); }
const par = Int32Array.from({ length: nv0 }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < nt; t++) { const a = find(r[idx[3 * t]]); par[find(r[idx[3 * t + 1]])] = a; par[find(r[idx[3 * t + 2]])] = a; }
const cnt = new Map();
for (let t = 0; t < nt; t++) if (dom(idx[3 * t]) === head) { const c = find(r[idx[3 * t]]); cnt.set(c, (cnt.get(c) || 0) + 1); }
const scalp = [...cnt].sort((a, b) => b[1] - a[1])[0][0];
// smoothed normal per position over the scalp island
const sn = new Map();
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const sel = [];
for (let t = 0; t < nt; t++) {
  const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]];
  if (find(r[v[0]]) !== scalp) continue;
  const fn = cross(sub(pos(v[1]), pos(v[0])), sub(pos(v[2]), pos(v[0])));
  for (const i of v) { const k = key(i), s = sn.get(k) || [0, 0, 0]; sn.set(k, [s[0] + fn[0], s[1] + fn[1], s[2] + fn[2]]); }
  const c = [0, 1, 2].map((a) => (P[3 * v[0] + a] + P[3 * v[1] + a] + P[3 * v[2] + a]) / 3);
  if (!v.every((i) => dom(i) === head)) continue;
  // every triangle that reaches above the line (the part below it gets no offset: same texels, same place, unseen)
  const front = c[2] > (Math.abs(c[0]) > (cfg.sideX ?? 9) ? (cfg.sideZ ?? cfg.maxZ) : cfg.maxZ);   // temples at the sides, never the forehead
  if (front || c[1] > cfg.top || !v.some((i) => P[3 * i + 1] >= lineY(P[3 * i + 2]))) continue;
  if (v.some((i) => nearEar(pos(i), 0.01))) continue;   // never over the ear: a big scalp triangle running under it would lift over it
  sel.push(v);
}
const map = new Map();
const smooth = (x) => (x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x));
const add = (i) => {
  if (map.has(i)) return map.get(i);
  const p = pos(i), s = sn.get(key(i)), l = Math.hypot(...s) || 1, n = s.map((x) => x / l);
  const off = cfg.offset * smooth((p[1] - lineY(p[2])) / cfg.fade) * (cfg.earX ? (nearEar(p, 0.012) ? 0 : 1) : smooth((earD(p) - 1) / 0.6));   // flat on the scalp at the line and round the ear
  const v = P.length / 3;
  P.push(p[0] + n[0] * off, p[1] + n[1] * off, p[2] + n[2] * off); N.push(...n); UV.push(UV[2 * i], UV[2 * i + 1]);
  for (let q = 0; q < 4; q++) { J.push(J[4 * i + q]); W.push(W[4 * i + q]); }
  map.set(i, v); return v;
};
const out = idx.slice();
for (const v of sel) out.push(add(v[0]), add(v[1]), add(v[2]));
A.P.setArray(Float32Array.from(P)); A.N.setNormalized(false).setArray(Float32Array.from(N)); A.UV.setNormalized(false).setArray(Float32Array.from(UV));
A.J.setArray(new (A.J.getArray().constructor)(J)); A.W.setArray(new (A.W.getArray().constructor)(W));
prim.getIndices().setArray(P.length / 3 > 65535 ? Uint32Array.from(out) : Uint16Array.from(out));
prim.setExtras({ ...ex, hairCap: sel.length });
await io.write(dst, doc);
console.log(`${hero}: hair cap ${sel.length} triangles (${map.size} vertices) over the scalp above the hairline; ${nt} -> ${out.length / 3} triangles; wrote ${dst}`);
