// Give an image-to-3D hero's arms a solid core (art gate, stage 17, 2026-12-05: Holt's and Nettle's striking arm "thins to
// a thread" in Sword_Attack and the forearm hangs away from the shoulder). The cause is the mesh, not the weights: the
// generated arm is an open sheet (the side the concept image showed) with ragged edges and gaps, so seen edge-on, or with
// its open side to the camera, there is no arm, and where the sheet has a gap at the elbow the forearm is not joined on.
//
// For each side a closed tube is added under the sheet from just inside the shoulder to the wrist, following the rest
// joints (shoulder -> elbow -> wrist), round, with the radius measured from the sheet itself (how far the bone's own
// vertices sit from the bone axis), tapering to the wrist. The upper arm and the forearm each take one texel (the arm's own
// median colour), so the core is painted flat in the sleeve's or fur's main colour. Weights: upper arm and forearm with a blend across the elbow, so the tube
// bends like an arm and bridges the elbow; the shoulder end starts inside the torso. Everything already in the model stays
// (vertex order, triangles, weights, morph targets: the new vertices and triangles are appended).
//
//   node arm_fill.mjs IN.glb OUT.glb [--sides l,r] [--scale 0.8] [--min 0.03] [--max 0.11] [--rings 9] [--segs 10] [--albedo FILE] [--tone 0.5]
//     --tone   which colour of the arm the core takes: 0.5 = its median, higher = lighter (a dark bake's lit fur: 0.7)
//     --scale  tube radius as a share of the measured arm half-width (default 0.8: the sheet stays the outer surface)
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import sharp from "sharp";

const args = process.argv.slice(2), opt = (k, d) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : d; };
const pos = args.filter((a, i) => !a.startsWith("--") && !(i > 0 && args[i - 1].startsWith("--")));
const [src, dst] = pos;
const SIDES = opt("--sides", "l,r").split(","), SCALE = +opt("--scale", 0.8), RMIN = +opt("--min", 0.03), RMAX = +opt("--max", 0.11);
const TONE = +opt("--tone", 0.5), RINGS = +opt("--rings", 9), SEGS = +opt("--segs", 10);

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const skin = root.listSkins()[0], joints = skin.listJoints(), jn = joints.map((n) => n.getName());
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
if ((prim.getExtras() || {}).hairCap) throw new Error("this hero has a hair layer at the end of its triangles: append before it, not after");
const A = (n) => prim.getAttribute(n), P = A("POSITION"), nv = P.getCount();
const V = P.getArray(), UV = A("TEXCOORD_0").getArray(), J = A("JOINTS_0"), W = A("WEIGHTS_0");
const jw = J.getArray(), ww = W.getArray(), wn = W.getNormalized() ? (W.getComponentSize() === 1 ? 255 : 65535) : 1;

// rest joint positions in model space: the translation of the inverse of each inverse bind matrix
const ibm = skin.getInverseBindMatrices().getArray();
const inv4 = (m) => {   // affine inverse, column-major
  const r = [m[0], m[1], m[2], m[4], m[5], m[6], m[8], m[9], m[10]], t = [m[12], m[13], m[14]];
  const d = r[0] * (r[4] * r[8] - r[5] * r[7]) - r[3] * (r[1] * r[8] - r[2] * r[7]) + r[6] * (r[1] * r[5] - r[2] * r[4]);
  const i = [(r[4] * r[8] - r[5] * r[7]) / d, (r[2] * r[7] - r[1] * r[8]) / d, (r[1] * r[5] - r[2] * r[4]) / d,
    (r[5] * r[6] - r[3] * r[8]) / d, (r[0] * r[8] - r[2] * r[6]) / d, (r[2] * r[3] - r[0] * r[5]) / d,
    (r[3] * r[7] - r[4] * r[6]) / d, (r[1] * r[6] - r[0] * r[7]) / d, (r[0] * r[4] - r[1] * r[3]) / d];
  return [-(i[0] * t[0] + i[3] * t[1] + i[6] * t[2]), -(i[1] * t[0] + i[4] * t[1] + i[7] * t[2]), -(i[2] * t[0] + i[5] * t[1] + i[8] * t[2])];
};
const jpos = (name) => { const k = jn.indexOf(name); if (k < 0) throw new Error("no joint " + name); return inv4(ibm.subarray(k * 16, k * 16 + 16)); };
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], mul = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.hypot(a[0], a[1], a[2]), nrm = (a) => mul(a, 1 / (len(a) || 1));
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

const dom = new Int32Array(nv);
for (let i = 0; i < nv; i++) { let k = 0; for (let q = 1; q < 4; q++) if (ww[i * 4 + q] > ww[i * 4 + k]) k = q; dom[i] = jw[i * 4 + k]; }
// the albedo next to the model (SB_Hero_<id>_HD_albedo.jpg), or --albedo FILE: a texel's colour, for the core's colour
const alb = await sharp(opt("--albedo", src.replace(/\.glb$/, "_albedo.jpg"))).removeAlpha().raw().toBuffer({ resolveWithObject: true });
const rgb = (u, v) => { const x = Math.min(alb.info.width - 1, Math.max(0, Math.floor((u - Math.floor(u)) * alb.info.width))), y = Math.min(alb.info.height - 1, Math.max(0, Math.floor((v - Math.floor(v)) * alb.info.height))), o = (y * alb.info.width + x) * 3; return [alb.data[o], alb.data[o + 1], alb.data[o + 2]]; };
const pct = (a, p) => { const s = [...a].sort((x, y) => x - y); return s.length ? s[Math.min(s.length - 1, Math.floor(p * s.length))] : 0; };

const nP = [], nN = [], nUV = [], nJ = [], nW = [], nI = [];
for (const side of SIDES) {
  const ju = jn.indexOf("upperarm_" + side), jl = jn.indexOf("lowerarm_" + side);
  const S0 = jpos("upperarm_" + side), E = jpos("lowerarm_" + side), H = jpos("hand_" + side);
  // the arm's own vertices near each bone axis (a prop bound to the forearm lies further out and is left out)
  const near = (a, b, j, lim) => { const ax = nrm(sub(b, a)), L = len(sub(b, a)), out = [];
    for (let i = 0; i < nv; i++) { if (dom[i] !== j) continue; const p = [V[i * 3], V[i * 3 + 1], V[i * 3 + 2]], t = dot(sub(p, a), ax);
      if (t < -0.03 || t > L + 0.03) continue; const d = len(sub(sub(p, a), mul(ax, t))); if (d < lim) out.push({ i, d, t }); }
    return out; };
  const up = near(S0, E, ju, 0.25), lo = near(E, H, jl, 0.16);
  const clampR = (r) => Math.min(RMAX, Math.max(RMIN, r * SCALE));
  const rU = clampR(pct(up.map((v) => v.d), 0.6)), rL = clampR(Math.min(pct(lo.map((v) => v.d), 0.6) || rU * 0.8, rU));
  const pool = [...up, ...lo].map((v) => v.i);
  if (pool.length < 20) { console.log(`  ${side}: too few arm vertices (${pool.length}), skipped`); continue; }
  // centre line: from 4 cm inside the shoulder, through the elbow, to the wrist; rings spread by length
  const start = add(S0, mul(nrm(sub(S0, E)), 0.04)), path = [start, E, H], segL = [len(sub(E, start)), len(sub(H, E))], total = segL[0] + segL[1];
  const rings = [], ringAt = [];
  // a steady frame: "up" = world +y made perpendicular to each segment
  for (let k = 0; k <= RINGS; k++) {
    const s = (k / RINGS) * total, seg = s <= segL[0] ? 0 : 1, t = seg === 0 ? s / segL[0] : (s - segL[0]) / segL[1];
    const c = add(path[seg], mul(sub(path[seg + 1], path[seg]), t));
    // the axis turns smoothly through the elbow (blend of the two segment directions within 5 cm)
    const d0 = nrm(sub(path[1], path[0])), d1 = nrm(sub(path[2], path[1])), be = Math.min(1, Math.max(0, (s - segL[0] + 0.05) / 0.10));
    const ax = nrm(add(mul(d0, 1 - be), mul(d1, be)));
    let u = sub([0, 1, 0], mul(ax, ax[1])); if (len(u) < 0.2) u = sub([0, 0, 1], mul(ax, ax[2])); u = nrm(u); const v = cross(ax, u);
    const r = (k === RINGS ? 0.8 : 1) * (rU + (rL - rU) * Math.min(1, s / total * 1.15)) * (k === 0 ? 0.85 : 1);
    const wl = Math.min(1, Math.max(0, (s - segL[0] + 0.06) / 0.12));   // forearm share: 0 above the elbow, 1 below, blended over 12 cm
    ringAt.push(c); const ring = [];
    for (let q = 0; q < SEGS; q++) { const a = (q / SEGS) * Math.PI * 2, n = add(mul(u, Math.cos(a)), mul(v, Math.sin(a))); ring.push({ p: add(c, mul(n, r)), n, wl }); }
    rings.push(ring);
  }
  // One colour for the upper arm and one for the forearm: the texel of the arm vertex whose colour is nearest the median
  // colour of that part's own vertices. A UV per vertex stretches each triangle across unrelated atlas charts (first try:
  // black with stray red texels); a colour per band came out striped (Nettle); one UV for a whole part paints it flat in
  // the sleeve's or fur's main colour.
  const partUV = (list) => {
    const c = list.map((v) => rgb(UV[v.i * 2], UV[v.i * 2 + 1])), med = [0, 1, 2].map((k) => pct(c.map((x) => x[k]), TONE));
    let best = 0, bd = 1e9; c.forEach((x, n) => { const d = (x[0] - med[0]) ** 2 + (x[1] - med[1]) ** 2 + (x[2] - med[2]) ** 2; if (d < bd) { bd = d; best = n; } });
    const i = list[best].i; return [UV[i * 2], UV[i * 2 + 1]];
  };
  // only the vertices close to the bone count for the colour (within 1.6 x the measured half-width): further out a small
  // hero's head fur or pack is nearer than 25 cm and tinted the core (Nettle: orange)
  const closeTo = (list) => { const lim = 1.6 * pct(list.map((v) => v.d), 0.6), c = list.filter((v) => v.d <= lim); return c.length >= 10 ? c : list; };
  const uvUp = partUV(closeTo(up.length >= 10 ? up : lo)), uvLo = partUV(closeTo(lo.length >= 10 ? lo : up));
  const put = (v, uv) => { nP.push(...v.p); nN.push(...v.n); nUV.push(...uv); nJ.push(ju, jl, 0, 0); nW.push(1 - v.wl, v.wl, 0, 0); };
  let firstUV = null, lastUV = null;
  for (let k = 0; k < RINGS; k++) {
    const uv = ((k + 0.5) / RINGS) * total <= segL[0] ? uvUp : uvLo, base = nv + nP.length / 3; if (!firstUV) firstUV = uv; lastUV = uv;
    for (const v of rings[k]) put(v, uv); for (const v of rings[k + 1]) put(v, uv);
    for (let q = 0; q < SEGS; q++) { const a = base + q, b = base + (q + 1) % SEGS, c = a + SEGS, d = b + SEGS; nI.push(a, b, c, b, d, c); }
  }
  // caps (their own ring and a centre vertex each end), so the tube is closed from every side
  for (const [k, flip, uv] of [[0, false, firstUV], [RINGS, true, lastUV]]) {
    const r0 = nv + nP.length / 3, capN = nrm(k === 0 ? sub(path[0], path[1]) : sub(path[2], path[1]));
    for (const v of rings[k]) put({ p: v.p, n: capN, wl: v.wl }, uv);
    const ci = nv + nP.length / 3; put({ p: ringAt[k], n: capN, wl: rings[k][0].wl }, uv);
    for (let q = 0; q < SEGS; q++) { const a = r0 + q, b = r0 + (q + 1) % SEGS; if (flip) nI.push(ci, a, b); else nI.push(ci, b, a); }
  }
  console.log(`  ${side}: core from the shoulder to the wrist, ${(total * 100).toFixed(0)} cm, radius ${(rU * 100).toFixed(1)} -> ${(rL * 100).toFixed(1)} cm (arm vertices: ${up.length} upper, ${lo.length} fore)`);
}

const add_ = nP.length / 3;
const grow = (acc, extra) => { const old = acc.getArray(), out = new old.constructor(old.length + extra.length); out.set(old); out.set(extra, old.length); acc.setArray(out); };
const es = (acc) => acc.getElementSize();
for (const sem of prim.listSemantics()) {
  const acc = prim.getAttribute(sem);
  if (sem === "POSITION") grow(acc, nP);
  else if (sem === "NORMAL") grow(acc, acc.getNormalized() ? nN.map((x) => Math.round(x * 127)) : nN);
  else if (sem === "TEXCOORD_0") grow(acc, acc.getNormalized() ? nUV.map((x) => Math.round(x * 65535)) : nUV);
  else if (sem === "JOINTS_0") grow(acc, nJ);
  else if (sem === "WEIGHTS_0") grow(acc, nW.map((x) => (wn === 1 ? x : Math.round(x * wn))));
  else if (sem === "COLOR_0") grow(acc, new Array(add_ * es(acc)).fill(acc.getNormalized() ? (acc.getComponentSize() === 1 ? 255 : 65535) : 1));
  else grow(acc, new Array(add_ * es(acc)).fill(0));   // TANGENT, TEXCOORD_1 ...: zero (the shader derives tangents from UVs)
}
for (const t of prim.listTargets()) for (const sem of t.listSemantics()) { const acc = t.getAttribute(sem); grow(acc, new Array(add_ * es(acc)).fill(0)); }
const I = prim.getIndices(), oldI = I.getArray(), wide = nv + add_ > 65535;
const outI = new (wide ? Uint32Array : oldI.constructor)(oldI.length + nI.length); outI.set(oldI); outI.set(nI, oldI.length); I.setArray(outI);
await io.write(dst, doc);
console.log(`${src}: ${add_} vertices and ${nI.length / 3} triangles added (${oldI.length / 3} -> ${outI.length / 3} triangles)`);
