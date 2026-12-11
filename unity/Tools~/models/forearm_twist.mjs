// Forearm twist bones for a high-detail hero (owner rule "production ready", lead 2026-12-05; lesson L234): the shared
// clips roll the forearm up to 168 degrees against the upper arm (Sword_Attack 1-3), and our skeleton has no twist bones,
// so the whole roll lands at the elbow and linear blend skinning pinches it to a third ("candy wrapper": Holt, Brega).
// The game's ForearmTwist component (Client/ForearmTwist.cs) takes that roll off lowerarm_<s> each frame, gives it to the
// hand (whose world pose stays the clip's) and spreads it over two helper bones on the forearm:
// lowerarm_twist_01_<s> (a third of the roll) and lowerarm_twist_02_<s> (two thirds). tear_check.mjs does the same offline.
// This tool adds those two bones to the GLB (children of lowerarm_<s>, rest rotation identity, on the elbow -> wrist line
// at 1/3 and 2/3) and moves each forearm vertex's lowerarm weight onto lowerarm / twist_01 / twist_02 by its place
// along the forearm (elbow: lowerarm, then a ramp to twist_01 by 40 %, to twist_02 by 75 %). Hand weights near the wrist
// stay on the hand. Rigid items on the forearm (Holt's cauldron and bracer: islands 100% on lowerarm) move to a third
// helper, lowerarm_roll_<s>, that carries the whole roll, so they turn exactly as before (review 2026-12-05). Nothing else changes (positions, UVs, other weights, morph targets, the order of everything).
// --plate FROM,TO,BONE : a stiff vambrace. The skin between FROM and TO (0 elbow, 1 wrist) turns as one piece on twist bone 1 or 2
// and the sleeve before it and the wrist after it take up the rest (Brega: his steel plate was wrung like a cloth in the strike).
//   node forearm_twist.mjs HERO|FILE.glb [OUT.glb] [--plate FROM,TO,BONE]     (heroes_hd/SB_Hero_<HERO>_HD.glb in place by default)
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2), pi = argv.indexOf("--plate"), plate = pi >= 0 ? argv.splice(pi, 2)[1].split(",").map(Number) : null;
const [arg, outArg] = argv;
const src = arg.endsWith(".glb") ? arg : path.join(HERE, "heroes_hd", `SB_Hero_${arg}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const skin = root.listSkins()[0], joints = skin.listJoints();
const byName = (n) => root.listNodes().find((x) => x.getName() === n);
if (joints.some((n) => /^lowerarm_(twist|roll)_/.test(n.getName()))) { console.log(`${path.basename(src)}: already has forearm twist bones`); process.exit(0); }
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), JA = prim.getAttribute("JOINTS_0"), WA = prim.getAttribute("WEIGHTS_0"), nv = P.getCount();
const wNorm = WA.getNormalized() ? (WA.getComponentSize() === 1 ? 255 : 65535) : 1;

// world matrix of a node at rest (column-major), from its TRS chain
const mat = (n) => {
  const t = n.getTranslation(), r = n.getRotation(), s = n.getScale(); const [x, y, z, w] = r;
  const m = [1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0, 2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
    2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0, 0, 0, 0, 1];
  for (let c = 0; c < 3; c++) for (let k = 0; k < 3; k++) m[c * 4 + k] *= s[c];
  m[12] = t[0]; m[13] = t[1]; m[14] = t[2]; return m;
};
const mmul = (a, b) => { const o = new Array(16).fill(0); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
const world = (n) => { const ps = []; for (let p = n; p; p = p.getParentNode()) ps.unshift(p); return ps.reduce((m, p) => mmul(m, mat(p)), [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]); };
const inv = (m) => {   // affine inverse (rotation + uniform scale + translation)
  const r = [m[0], m[1], m[2], m[4], m[5], m[6], m[8], m[9], m[10]];
  const d = r[0] * (r[4] * r[8] - r[5] * r[7]) - r[3] * (r[1] * r[8] - r[2] * r[7]) + r[6] * (r[1] * r[5] - r[2] * r[4]);
  const i = [(r[4] * r[8] - r[5] * r[7]) / d, (r[2] * r[7] - r[1] * r[8]) / d, (r[1] * r[5] - r[2] * r[4]) / d, (r[5] * r[6] - r[3] * r[8]) / d,
    (r[0] * r[8] - r[2] * r[6]) / d, (r[2] * r[3] - r[0] * r[5]) / d, (r[3] * r[7] - r[4] * r[6]) / d, (r[1] * r[6] - r[0] * r[7]) / d, (r[0] * r[4] - r[1] * r[3]) / d];
  const t = [m[12], m[13], m[14]];
  return [i[0], i[1], i[2], 0, i[3], i[4], i[5], 0, i[6], i[7], i[8], 0, -(i[0] * t[0] + i[3] * t[1] + i[6] * t[2]), -(i[1] * t[0] + i[4] * t[1] + i[7] * t[2]), -(i[2] * t[0] + i[5] * t[1] + i[8] * t[2]), 1];
};
// joint positions in the mesh's bind space: the inverse of each inverse bind matrix
const ibmAcc = skin.getInverseBindMatrices(), ibm = Array.from(ibmAcc.getArray());
const bindPos = (k) => { const m = inv(ibm.slice(k * 16, k * 16 + 16)); return [m[12], m[13], m[14]]; };
const jIndex = (n) => joints.findIndex((x) => x.getName() === n);

const ja = Array.from(JA.getArray()), wa = Array.from(WA.getArray()).map((x) => x / wNorm);
// rigid items bound to the forearm (a cauldron or shield on lowerarm_<s>, accessory_attach.py) must not twist: islands
// (welded by position) whose every vertex is 100% one joint are left alone
const idx = prim.getIndices().getArray(), key = new Map(), rep = new Int32Array(nv), par = Int32Array.from({ length: nv }, (_, i) => i);
const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let v = 0; v < nv; v++) { const p = P.getElement(v, []), k = p.map((x) => Math.round(x * 1e4)).join(","); if (!key.has(k)) key.set(k, v); rep[v] = key.get(k); }
for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]); par[find(rep[idx[t + 1]])] = a; par[find(rep[idx[t + 2]])] = a; }
const islandJoint = new Map();   // island -> its single joint, or -1 when mixed
for (let v = 0; v < nv; v++) {
  let jj = -1; for (let q = 0; q < 4; q++) if (wa[v * 4 + q] > 0.999) jj = ja[v * 4 + q];
  const c = find(rep[v]), prev = islandJoint.get(c);
  islandJoint.set(c, prev === undefined ? jj : prev === jj ? jj : -1);
}
const rigidItem = (v) => islandJoint.get(find(rep[v])) >= 0;
const added = [];
for (const s of ["l", "r"]) {
  const lo = byName("lowerarm_" + s), hand = byName("hand_" + s);
  const kLo = jIndex("lowerarm_" + s), kHand = jIndex("hand_" + s);
  if (!lo || !hand || kLo < 0 || kHand < 0) { console.log(`  ${s}: no lowerarm/hand joint, skipped`); continue; }
  const ht = hand.getTranslation();   // the wrist in lowerarm's local frame (the twist axis)
  const ks = [];
  for (const [f, k] of [[1 / 3, 1], [2 / 3, 2]]) {
    const n = doc.createNode(`lowerarm_twist_0${k}_${s}`).setTranslation([ht[0] * f, ht[1] * f, ht[2] * f]).setRotation([0, 0, 0, 1]);
    lo.addChild(n); skin.addJoint(n);
    // bind matrix from lowerarm's own (world_tw = world_lo * local, so its inverse = local^-1 * IBM_lo): exact in the
    // mesh's bind space whatever the armature's root transform is
    const iw = mmul(inv(mat(n)), ibm.slice(kLo * 16, kLo * 16 + 16)); ibm.push(...iw); ks.push(joints.length + added.length); added.push(n.getName());
  }
  const rn = doc.createNode(`lowerarm_roll_${s}`).setTranslation([ht[0] * 0.5, ht[1] * 0.5, ht[2] * 0.5]).setRotation([0, 0, 0, 1]);
  lo.addChild(rn); skin.addJoint(rn); ibm.push(...mmul(inv(mat(rn)), ibm.slice(kLo * 16, kLo * 16 + 16)));
  const kRoll = joints.length + added.length; added.push(rn.getName()); let rolled = 0;
  // weights: by the vertex's place along elbow -> wrist in bind space
  const E = bindPos(kLo), Wr = bindPos(kHand), ax = [Wr[0] - E[0], Wr[1] - E[1], Wr[2] - E[2]], L2 = ax[0] ** 2 + ax[1] ** 2 + ax[2] ** 2;
  const ramp = (t, a, b) => Math.min(1, Math.max(0, (t - a) / (b - a)));
  let moved = 0;
  for (let v = 0; v < nv; v++) {
    let slot = -1; for (let q = 0; q < 4; q++) if (ja[v * 4 + q] === kLo && wa[v * 4 + q] > 0) slot = q;
    if (slot >= 0 && rigidItem(v)) { ja[v * 4 + slot] = kRoll; rolled++; continue; }
    if (slot < 0) continue;
    const p = P.getElement(v, []), t = ((p[0] - E[0]) * ax[0] + (p[1] - E[1]) * ax[1] + (p[2] - E[2]) * ax[2]) / L2;
    const off = [p[0] - E[0] - ax[0] * t, p[1] - E[1] - ax[1] * t, p[2] - E[2] - ax[2] * t];
    if (t < (plate ? Math.min(0, plate[0] - 0.12) : 0) || t > 1.15 || Math.hypot(...off) > 0.22) continue;   // only the forearm's own skin
    let a1 = ramp(t, 0.08, 0.40), a2 = ramp(t, 0.40, 0.75);
    if (plate) { a1 = ramp(t, plate[0] - 0.12, plate[0]); a2 = plate[2] === 2 ? 1 : ramp(t, plate[1], plate[1] + 0.12); }
    const share = { [kLo]: (1 - a1), [ks[0]]: a1 * (1 - a2), [ks[1]]: a1 * a2 };
    const w0 = wa[v * 4 + slot], inf = {};
    for (let q = 0; q < 4; q++) if (q !== slot && wa[v * 4 + q] > 0) inf[ja[v * 4 + q]] = (inf[ja[v * 4 + q]] || 0) + wa[v * 4 + q];
    for (const [k, x] of Object.entries(share)) if (x > 1e-4) inf[k] = (inf[k] || 0) + w0 * x;
    const top = Object.entries(inf).sort((x, y) => y[1] - x[1]).slice(0, 4), sum = top.reduce((a, [, x]) => a + x, 0);
    for (let q = 0; q < 4; q++) { ja[v * 4 + q] = top[q] ? +top[q][0] : 0; wa[v * 4 + q] = top[q] ? top[q][1] / sum : 0; }
    if (t > 0.08) moved++;
  }
  console.log(`  ${s}: twist bones at 1/3 and 2/3 of the forearm, ${moved} forearm vertices share their lowerarm weight with them; ${rolled} rigid-item vertices on lowerarm_roll_${s}`);
}
ibmAcc.setArray(new Float32Array(ibm));
if (ja.reduce((m, x) => Math.max(m, x), 0) > 255 && JA.getComponentSize() === 1) throw new Error("more than 256 joints");
JA.setArray(new (JA.getArray().constructor)(ja));
WA.setArray(new (WA.getArray().constructor)(wa.map((x) => (wNorm === 1 ? x : Math.round(x * wNorm)))));
await io.write(dst, doc);
console.log(`${path.basename(src)}: added ${added.join(", ")} (${joints.length} -> ${skin.listJoints().length} joints)`);
