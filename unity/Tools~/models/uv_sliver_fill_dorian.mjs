// Paint the texels under UV-collapsed faces (regen-a Dorian, 2026-12-18). The 12k remesh + re-unwrap left a few sliver
// faces whose three UVs fall on a line in the atlas gutter, so they sample black: on Dorian's crown one such sliver read
// as a 1 cm dark stroke (a geometry relax only made it bigger). The UVs are kept (vertex count, order, UVs and skin stay
// as shipped): instead the texels along each collapsed face's UV footprint, grown by PAD px, are painted with the mean
// colour of the texels of its 3D neighbours (faces sharing a welded corner), but only texels no proper face covers,
// so no other island changes.
//   node uv_sliver_fill_dorian.mjs HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg [--pad 2] [--density 0.08]
// A face (over 0.02 cm2) counts as collapsed when its UV footprint holds no texel centre (it samples only the texels
// round it: on a chart edge, the black gutter; the crown sliver is a 0.4 px wide wedge at a chart edge) or its texel
// density (UV px2 per 3D cm2) is under DENSITY x the mesh median. Painting only unused texels makes this a local gutter
// dilation round those faces, so it is safe to run over the whole mesh.
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import jpeg from "jpeg-js";

const a = process.argv.slice(2), opt = (k, d) => (a.includes(k) ? a[a.indexOf(k) + 1] : d);
const [glb, src, dst] = a, PAD = +opt("--pad", 2), DENS = +opt("--density", 0.08);
const doc = await new NodeIO().registerExtensions(ALL_EXTENSIONS).read(glb);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives())
  .sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const PA = prim.getAttribute("POSITION"), TA = prim.getAttribute("TEXCOORD_0"), I = prim.getIndices().getArray();
// getElement decodes quantized (normalized integer) attributes; compress-hd stores the UVs as normalized uint16
const P = new Float64Array(PA.getCount() * 3), UV = new Float64Array(TA.getCount() * 2), e3 = [0, 0, 0], e2 = [0, 0];
for (let i = 0; i < PA.getCount(); i++) { PA.getElement(i, e3); P.set(e3, 3 * i); }
for (let i = 0; i < TA.getCount(); i++) { TA.getElement(i, e2); UV.set(e2, 2 * i); }
const img = jpeg.decode(fs.readFileSync(src), { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 });
const { width: W, height: H, data } = img;

const nt = I.length / 3, uvArea = new Float64Array(nt);
const tx = (t, k) => UV[2 * I[3 * t + k]] * W, ty = (t, k) => UV[2 * I[3 * t + k] + 1] * H;
const a3 = new Float64Array(nt), pv = (t, k, c) => P[3 * I[3 * t + k] + c];
for (let t = 0; t < nt; t++) {
  uvArea[t] = Math.abs((tx(t, 1) - tx(t, 0)) * (ty(t, 2) - ty(t, 0)) - (tx(t, 2) - tx(t, 0)) * (ty(t, 1) - ty(t, 0))) / 2;
  const e1 = [0, 1, 2].map((c) => pv(t, 1, c) - pv(t, 0, c)), e2 = [0, 1, 2].map((c) => pv(t, 2, c) - pv(t, 0, c));
  a3[t] = Math.hypot(e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]) / 2 * 1e4;
}
const dens = Array.from(uvArea, (u, t) => u / Math.max(a3[t], 1e-6)), med = dens.filter((_, t) => a3[t] > 0.05).sort((x, y) => x - y)[Math.floor(dens.filter((_, t) => a3[t] > 0.05).length / 2)];
const covers = new Int32Array(nt);                  // texel centres inside each face's UV footprint (filled below)
const collapsed = (t) => a3[t] > 0.02 && (covers[t] === 0 || dens[t] < DENS * med);
// texels covered by proper faces (never painted)
const used = new Uint8Array(W * H), texelsOf = (t, grow, cb) => {
  const xs = [0, 1, 2].map((k) => tx(t, k)), ys = [0, 1, 2].map((k) => ty(t, k));
  const x0 = Math.max(0, Math.floor(Math.min(...xs) - grow)), x1 = Math.min(W - 1, Math.ceil(Math.max(...xs) + grow));
  const y0 = Math.max(0, Math.floor(Math.min(...ys) - grow)), y1 = Math.min(H - 1, Math.ceil(Math.max(...ys) + grow));
  const d = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2]);
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5;
    if (grow > 0 || Math.abs(d) < 1e-9) {           // distance to the footprint's segments
      let m = 1e9;
      for (const [p, q] of [[0, 1], [1, 2], [2, 0]]) {
        const ex = xs[q] - xs[p], ey = ys[q] - ys[p], l2 = ex * ex + ey * ey || 1e-12;
        const s = Math.max(0, Math.min(1, ((px - xs[p]) * ex + (py - ys[p]) * ey) / l2));
        m = Math.min(m, Math.hypot(px - xs[p] - s * ex, py - ys[p] - s * ey));
      }
      if (m <= grow) cb(y * W + x);
      continue;
    }
    const l0 = ((ys[1] - ys[2]) * (px - xs[2]) + (xs[2] - xs[1]) * (py - ys[2])) / d, l1 = ((ys[2] - ys[0]) * (px - xs[2]) + (xs[0] - xs[2]) * (py - ys[2])) / d;
    if (l0 >= 0 && l1 >= 0 && 1 - l0 - l1 >= 0) cb(y * W + x);
  }
};
for (let t = 0; t < nt; t++) texelsOf(t, 0, () => { covers[t]++; });
for (let t = 0; t < nt; t++) if (!collapsed(t)) texelsOf(t, 0, (i) => { used[i] = 1; });
// welded-corner neighbours
const key = (v) => `${P[3 * v].toFixed(4)},${P[3 * v + 1].toFixed(4)},${P[3 * v + 2].toFixed(4)}`;
const facesAt = new Map();
for (let t = 0; t < nt; t++) for (let k = 0; k < 3; k++) { const kk = key(I[3 * t + k]); (facesAt.get(kk) || facesAt.set(kk, []).get(kk)).push(t); }
let n = 0, painted = 0; const DEBUG = +opt("--debug", -1);
for (let t = 0; t < nt; t++) {
  if (!collapsed(t)) continue;
  const nbs = new Set(); for (let k = 0; k < 3; k++) for (const f of facesAt.get(key(I[3 * t + k]))) if (!collapsed(f)) nbs.add(f);
  const c = [0, 0, 0]; let cnt = 0;
  for (const f of nbs) texelsOf(f, 0, (i) => { for (let k = 0; k < 3; k++) c[k] += data[4 * i + k]; cnt++; });
  if (!cnt) { if (t === DEBUG) console.log('no neighbour texels', t); continue; }
  n++; let mine = 0;
  texelsOf(t, PAD, (i) => { if (used[i]) return; for (let k = 0; k < 3; k++) data[4 * i + k] = Math.round(c[k] / cnt); painted++; mine++; });
  if (t === DEBUG) console.log('face', t, 'painted', mine, 'colour', c.map((x) => Math.round(x / cnt)));
}
const out = jpeg.encode({ width: W, height: H, data: Buffer.from(data) }, 95).data;
fs.writeFileSync(dst, out);
console.log(`uv slivers (median ${med.toFixed(2)} px2/cm2): ${n} collapsed faces filled from their neighbours, ${painted} gutter texels painted -> ${dst}`);
