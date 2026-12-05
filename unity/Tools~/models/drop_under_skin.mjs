// Drop the leftover leg-skin piece under a kit hero's trousers or gown (shipped-model triage, 2026-12-05).
// The female kit base leaves a small skin piece over the hips and upper thighs (about 280-345 triangles, y 0.60-0.99 m,
// three quarters on the thighs, the rest on the pelvis) under the outfit. It pokes through the trousers as pale or
// skin-coloured shards on the thighs (Agathe, Pernille, Clemence) and shows as dark blots on a light gown (Ember, Oriel).
// Its triangles are removed from the index list; nothing else changes (vertex order, weights, UVs, morph targets and the
// order of the remaining triangles stay, so face locks, hair layers - the last `hairCap` triangles - and chains still fit).
//
//   node drop_under_skin.mjs [--dry] HERO ...      (heroes_hd/SB_Hero_<HERO>_HD.glb in place; --dry only reports)
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2), dry = args.includes("--dry"), heroes = args.filter((a) => !a.startsWith("--"));
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
for (const hero of heroes) {
  const file = path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`);
  const doc = await io.read(file), root = doc.getRoot();
  const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
  const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0"), I = prim.getIndices();
  const nv = P.getCount(), idx = I.getArray(), nt = idx.length / 3, e = [0, 0, 0], j4 = [0, 0, 0, 0], w4 = [0, 0, 0, 0];
  const pos = new Float32Array(nv * 3), dom = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { P.getElement(i, e); pos.set(e, i * 3); J.getElement(i, j4); W.getElement(i, w4); let k = 0; for (let q = 1; q < 4; q++) if (w4[q] > w4[k]) k = q; dom[i] = j4[k]; }
  const key = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
  const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < nt; t++) { const a = find(rep[idx[3 * t]]); par[find(rep[idx[3 * t + 1]])] = a; par[find(rep[idx[3 * t + 2]])] = a; }
  const st = new Map();   // component -> { n, thigh, pelvis, ylo, yhi }
  for (let t = 0; t < nt; t++) {
    const c = find(rep[idx[3 * t]]), b = jn[dom[idx[3 * t]]] || "";
    const s = st.get(c) || st.set(c, { n: 0, thigh: 0, pelvis: 0, ylo: 9, yhi: -9 }).get(c);
    s.n++; if (b.startsWith("thigh")) s.thigh++; else if (b === "pelvis") s.pelvis++;
    for (let k = 0; k < 3; k++) { const y = pos[idx[3 * t + k] * 3 + 1]; s.ylo = Math.min(s.ylo, y); s.yhi = Math.max(s.yhi, y); }
  }
  const hits = [...st].filter(([, s]) => s.n >= 250 && s.n <= 380 && s.thigh / s.n > 0.68 && s.thigh / s.n < 0.85 && s.thigh + s.pelvis >= 0.97 * s.n && s.ylo > 0.5 && s.yhi < 1.08);
  if (hits.length !== 1) { console.log(`${hero}: ${hits.length} pieces match the leftover hip-and-thigh skin: nothing done`); continue; }
  const [c, s] = hits[0];
  if (dry) { console.log(`${hero}: would drop ${s.n} triangles (thighs ${s.thigh}, pelvis ${s.pelvis}, y ${s.ylo.toFixed(2)}..${s.yhi.toFixed(2)})`); continue; }
  const keep = []; for (let t = 0; t < nt; t++) if (find(rep[idx[3 * t]]) !== c) keep.push(idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]);
  I.setArray(new idx.constructor(keep));
  await io.write(file, doc);
  console.log(`${hero}: dropped the leftover hip-and-thigh skin piece, ${s.n} triangles (y ${s.ylo.toFixed(2)}..${s.yhi.toFixed(2)}); ${nt} -> ${keep.length / 3} triangles`);
}
