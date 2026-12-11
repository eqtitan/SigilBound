// Relax a generated hero's joint weights so raised arms and bent hips stop stretching the skin (regen worker A, 2026-12-11).
// Why: the automatic weights on Wynn left his collarbone holding 60% of the skin AT the shoulder joint and his lower spine
// 5-7% of his upper arms; the arm only took over 14 cm past the joint, so every arm-up frame stretched the shoulder cap
// (8 of the 10 test poses failed, 3.1% of his triangles in his own battle idle). Ysolde, who passes 10/10, has the upper
// arm at 78% at the joint. Two steps, on the body piece only (the largest welded piece: rigid props, chains and bones
// named sb_/acc_ are never touched), in the bind T-pose:
//   1. shoulder ramp: past the joint by B metres only arm bones keep weight; between A before and B after it the
//      collarbone's share passes to the upper arm along a smooth ramp
//   2. smoothing: N rounds of averaging each welded vertex's weights with its neighbours, inside the shoulder zone and,
//      with --hips N, inside the hip zone
//   node weight_relax.mjs IN.glb OUT.glb [--ramp A,B] [--smooth N] [--hips N] [--mix 0.5]
// Pick the numbers with pose_reach.mjs (ten poses and the hero's own clips), then look at the frames.
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero, prepare, skin } from "./tear_check.mjs";

const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const [inF, outF] = argv, [A, B] = opt("--ramp", "0.07,0.04").split(",").map(Number), N = +opt("--smooth", 4), NH = +opt("--hips", 0), MIX = +opt("--mix", 0.5);
const h = loadHero(inF), m = prepare(h.P, h.I, 1.0, h.spring), { pos, world } = skin(h, null, 0), names = h.joints.map((j) => h.names[j]), nj = names.length;
const at = (n) => { const w = world[h.names.indexOf(n)]; return [w[12], w[13], w[14]]; }, J = (n) => names.indexOf(n);
const fixed = names.map((n) => /^(sb_|acc_)/.test(n));
// welded weights of the body piece, dense
const W = new Map(), nb = new Map(), rep = m.rep;
for (let w = 0; w < m.nw; w++) if (m.pid[w] === m.main) { const a = new Float64Array(nj), v = rep[w]; let f = 0; for (let k = 0; k < 4; k++) { a[h.J[v * 4 + k]] += h.W[v * 4 + k]; if (fixed[h.J[v * 4 + k]]) f += h.W[v * 4 + k]; } if (f < 0.01) W.set(w, a); }
for (let t = 0; t < h.I.length; t += 3) for (let e = 0; e < 3; e++) { const a = m.weld[h.I[t + e]], b = m.weld[h.I[t + (e + 1) % 3]]; if (a === b || !W.has(a) || !W.has(b)) continue; (nb.get(a) || nb.set(a, new Set()).get(a)).add(b); (nb.get(b) || nb.set(b, new Set()).get(b)).add(a); }
const P = (w) => [0, 1, 2].map((c) => pos[rep[w] * 3 + c]), ss = (x) => { x = Math.max(0, Math.min(1, x)); return x * x * (3 - 2 * x); };
let ramped = 0;
for (const s of ["l", "r"]) {
  const sg = s === "l" ? 1 : -1, X = Math.abs(at("upperarm_" + s)[0]), Y = at("upperarm_" + s)[1], cl = J("clavicle_" + s), ua = J("upperarm_" + s);
  const arm = new Set(names.map((n, i) => (n.endsWith("_" + s) && /^(upperarm|lowerarm|hand|index|middle|ring|pinky|thumb)/.test(n) ? i : -1)).filter((i) => i >= 0));
  for (const [w, a] of W) { const p = P(w), x = p[0] * sg; if (x < X - A || Math.abs(p[1] - Y) > 0.2) continue; ramped++;
    if (x > X + B) { let k = 0; for (const i of arm) k += a[i]; if (k > 0.05) { for (let i = 0; i < nj; i++) a[i] = arm.has(i) ? a[i] / k : 0; } else { a.fill(0); a[ua] = 1; } continue; }
    const t = ss((x - (X - A)) / (A + B)), want = t * (a[cl] + a[ua]); if (a[ua] < want) { const d = want - a[ua]; a[ua] += d; a[cl] -= d; }
    for (let i = 0; i < nj; i++) if (i !== cl && i !== ua && !arm.has(i)) { const g = a[i] * t * t; a[i] -= g; a[ua] += g; } }
}
const sh = ["l", "r"].map((s) => at("upperarm_" + s)), hip = ["l", "r"].map((s) => at("thigh_" + s)), d = (p, q) => Math.hypot(p[0] - q[0], p[1] - q[1], p[2] - q[2]);
// zone strength 1 near the joint, 0 at the edge, so smoothing never makes a new seam
const zone = (p, js, r) => Math.max(...js.map((q) => ss((r - d(p, q)) / (0.4 * r))));
const smooth = (js, r, n) => { const Z = new Map(); for (const w of W.keys()) { const z = zone(P(w), js, r); if (z > 0 && nb.has(w)) Z.set(w, z); }
  for (let k = 0; k < n; k++) { const next = new Map(); for (const [w, z] of Z) { const a = W.get(w), o = new Float64Array(nj), L = nb.get(w); for (const q of L) { const b = W.get(q); for (let i = 0; i < nj; i++) o[i] += b[i] / L.size; } for (let i = 0; i < nj; i++) o[i] = a[i] + (o[i] - a[i]) * MIX * z; next.set(w, o); } for (const [w, o] of next) W.set(w, o); } return Z.size; };
const n1 = N ? smooth(sh, 0.24, N) : 0, n2 = NH ? smooth(hip, 0.26, NH) : 0;
const doc = await new NodeIO().registerExtensions(ALL_EXTENSIONS).read(inF);
const prim = doc.getRoot().listMeshes().flatMap((q) => q.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const ja = prim.getAttribute("JOINTS_0").getArray(), wa = Float32Array.from(h.W);
for (let v = 0; v < h.nv; v++) { const a = W.get(m.weld[v]); if (!a) continue; const top = Array.from(a, (x, i) => [x, i]).sort((x, y) => y[0] - x[0]).slice(0, 4), s = top.reduce((q, t) => q + t[0], 0); top.forEach(([x, i], k) => { ja[v * 4 + k] = x > 0 ? i : 0; wa[v * 4 + k] = x / s; }); }
prim.getAttribute("JOINTS_0").setArray(ja); prim.getAttribute("WEIGHTS_0").setNormalized(false).setArray(wa);
await new NodeIO().registerExtensions(ALL_EXTENSIONS).write(outF, doc);
console.log(`[relax] ${ramped} shoulder vertices ramped (${A}..${B} m), ${n1} smoothed x${N}, ${n2} hip vertices smoothed x${NH} -> ${outF}`);
