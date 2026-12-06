// Kaelith's veil, built round her own mesh (regen worker A, 2026-12-05).
// Why: her card has a veil falling from the tiara over her hair and shoulders (art review r1; the lead: portraits are
// truth, no exception). The hero shader is opaque, so it is a dark violet drape over the back of her head: from the
// crown and behind the tiara's ends down to the top of her shoulder blades, a closed two-layer shell 1.2 cm outside the
// outermost hair and head at each angle and height. The last rows are the lighter violet lace hem.
//   node veil_kaelith.mjs HERO.glb OUT_PART.glb
// The part is in the hero's own space (glTF y up, face +z); append it with append_part.mjs --uvlike (UV: u round, v top to hem).
import { NodeIO, Document } from "@gltf-transform/core";
import { loadHero, skin } from "./tear_check.mjs";

const [heroF, outF] = process.argv.slice(2);
const h = loadHero(heroF), P = skin(h, null, 0).pos;
const handK = new Set(h.joints.map((ji, k) => [k, h.names[ji]]).filter(([, n]) => /hand_r|^(index|middle|ring|pinky|thumb)_.*_r$/.test(n)).map(([k]) => k));
// r2: wrapped round the sides (70-290 deg) to the shoulders it read as a box on her head; it hangs over the back of the
// head only, like a mantilla, framing her hair from the front, and ends at the top of her shoulder blades, above the wings
const A0 = 100, A1 = 260, NA = 32, NY = 14, OFF = 0.012, TH = 0.004, RMAX = 0.17;   // head and hair lie within 0.15 m; the eclipse ring behind the head is 0.20 m and more out (r2: at 0.26 the veil wrapped it into a box)
const bk = (t) => (1 + Math.cos((t - 180) * Math.PI / 180)) / 2;   // 1 at the back, ~0.6 at the edges
const ytop = (t) => 1.79 + 0.08 * bk(t) ** 3;   // r4: falls away from the crown toward the edges (a rounded top, not a flat-topped box)   // r3: up over the crown at the back (a rounded top, no flat ledge), behind the tiara's ends at the sides
const ybot = (t) => 1.56 - 0.14 * bk(t);   // r3: down to the shoulder blades at the back (1.42) over her hair, higher at the edges
const pts = [];
for (let v = 0; v < h.nv; v++) {
  let hw = 0; for (let k = 0; k < 4; k++) if (handK.has(h.J[v * 4 + k])) hw += h.W[v * 4 + k];
  if (hw > 0.5) continue;   // the staff and hand
  const x = P[v * 3], y = P[v * 3 + 1], z = P[v * 3 + 2], r = Math.hypot(x, z);
  if (y < 1.38 || y > 1.92 || r > (y < 1.58 ? 0.24 : RMAX)) continue;   // below the ring the back hair hangs further out (r3: it poked through)
  pts.push([Math.atan2(x, z) * 180 / Math.PI, y, r]);
}
const ang = (a, b) => { let d = Math.abs(a - b) % 360; return d > 180 ? 360 - d : d; };
const R = [];   // R[i][j]: radius at angle i, row j (row 0 = top)
for (let i = 0; i <= NA; i++) {
  const t = A0 + (A1 - A0) * i / NA, yb = ybot(t); R.push([]);
  for (let j = 0; j <= NY; j++) {
    const y = ytop(t) + (yb - ytop(t)) * j / NY; let r = 0.06;
    for (const p of pts) if (Math.abs(p[1] - y) < 0.025 && ang(p[0], t) < 8) r = Math.max(r, p[2]);
    R[i].push(r + OFF);
  }
}
// smooth across angle and height (r3: max-smoothing lifted the top row into a flat ledge over the crown; an average,
// never closer than half the clearance to the measured surface, follows the crown's curve)
const M0 = R.map((row) => row.slice());
for (let pass = 0; pass < 3; pass++) {
  const Rn = R.map((row) => row.slice());
  for (let i = 0; i <= NA; i++) for (let j = 0; j <= NY; j++) {
    const a = R[Math.max(0, i - 1)][j], b = R[Math.min(NA, i + 1)][j], c = R[i][Math.max(0, j - 1)], d = R[i][Math.min(NY, j + 1)];
    Rn[i][j] = Math.max(M0[i][j] - OFF / 2, (a + b + c + d + 2 * R[i][j]) / 6);
  }
  for (let i = 0; i <= NA; i++) R[i] = Rn[i];
}
// cloth: soft vertical folds that deepen toward the hem, and a little flare at the bottom (r3: it read as a stiff panel)
for (let i = 0; i <= NA; i++) for (let j = 0; j <= NY; j++) {
  const t = (A0 + (A1 - A0) * i / NA) * Math.PI / 180, u = j / NY;
  R[i][j] = R[i][j] * (1 + 0.06 * u * u) + 0.006 * u * Math.sin(9 * t + 0.6) + 0.003 * u * Math.sin(23 * t);   // r3: less flare (a bell)
}
const pos = [], uv = [], idx = [];
const vert = (i, j, inset) => { const td = A0 + (A1 - A0) * i / NA, t = td * Math.PI / 180, y = ytop(td) + (ybot(td) - ytop(td)) * j / NY, r = R[i][j] - inset;
  pos.push(r * Math.sin(t), y, r * Math.cos(t)); uv.push(i / NA, j / NY); return pos.length / 3 - 1; };   // r3: u round, v down: mapped onto her gown swatch (folds, lace hem at the bottom)
const outer = [], inner = [];
for (let i = 0; i <= NA; i++) { outer.push([]); inner.push([]); for (let j = 0; j <= NY; j++) { outer[i].push(vert(i, j, 0)); inner[i].push(vert(i, j, TH)); } }
const quad = (a, b, c, d) => idx.push(a, b, c, a, c, d);
for (let i = 0; i < NA; i++) for (let j = 0; j < NY; j++) {
  quad(outer[i][j], outer[i][j + 1], outer[i + 1][j + 1], outer[i + 1][j]);   // outward
  quad(inner[i][j], inner[i + 1][j], inner[i + 1][j + 1], inner[i][j + 1]);   // inward (the lining)
}
for (let i = 0; i < NA; i++) { quad(outer[i][0], outer[i + 1][0], inner[i + 1][0], inner[i][0]); quad(outer[i][NY], inner[i][NY], inner[i + 1][NY], outer[i + 1][NY]); }
for (let j = 0; j < NY; j++) { quad(outer[0][j], inner[0][j], inner[0][j + 1], outer[0][j + 1]); quad(outer[NA][j], outer[NA][j + 1], inner[NA][j + 1], inner[NA][j]); }
// normals: per vertex, from the faces round it
const nrm = new Float32Array(pos.length);
for (let t = 0; t < idx.length; t += 3) {
  const [a, b, c] = [idx[t], idx[t + 1], idx[t + 2]], e1 = [0, 1, 2].map((k) => pos[b * 3 + k] - pos[a * 3 + k]), e2 = [0, 1, 2].map((k) => pos[c * 3 + k] - pos[a * 3 + k]);
  const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
  for (const v of [a, b, c]) for (let k = 0; k < 3; k++) nrm[v * 3 + k] += n[k];
}
for (let v = 0; v < pos.length / 3; v++) { const l = Math.hypot(nrm[v * 3], nrm[v * 3 + 1], nrm[v * 3 + 2]) || 1; for (let k = 0; k < 3; k++) nrm[v * 3 + k] /= l; }
const doc = new Document(), buf = doc.createBuffer();
const prim = doc.createPrimitive()
  .setAttribute("POSITION", doc.createAccessor().setType("VEC3").setArray(new Float32Array(pos)).setBuffer(buf))
  .setAttribute("NORMAL", doc.createAccessor().setType("VEC3").setArray(nrm).setBuffer(buf))
  .setAttribute("TEXCOORD_0", doc.createAccessor().setType("VEC2").setArray(new Float32Array(uv)).setBuffer(buf))
  .setIndices(doc.createAccessor().setType("SCALAR").setArray(new Uint32Array(idx)).setBuffer(buf));
doc.createScene().addChild(doc.createNode("veil").setMesh(doc.createMesh("veil").addPrimitive(prim)));
await new NodeIO().write(outF, doc);
const rr = R.flat(); console.log(`[veil] ${pos.length / 3} vertices, ${idx.length / 3} triangles, radius ${Math.min(...rr).toFixed(3)}-${Math.max(...rr).toFixed(3)} m -> ${outF}`);
