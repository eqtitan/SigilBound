// Re-fit an image-to-3D hero whose rig landmarks missed the body (Maelis, 2026-11-30; brain lesson "rig landmarks
// off the body"). Works on the shipped HD GLB (no Blender, no source mesh needed):
//   1. drops small loose islands (default < 150 vertices) left by the rig's tear step;
//   2. moves joints to where the body really is (per-hero table below; rotations and rolls are kept, so the
//      shared clips still play through RigExtras' rest_fit re-expression), and rewrites the inverse bind matrices;
//   3. optionally rebuilds a limb the tear step removed by mirroring the other side's limb across the body's
//      mid-plane (copy, mirror x, flip winding, shift);
//   4. re-weights every vertex that is not rigid: inverse-distance to the deforming bone segments with side
//      masks (no left-leg weight on the right leg, no arm weight on the trunk), then smoothing over the welded
//      mesh, top four bones, normalised.
// Usage: node i3d_refit.mjs HERO IN.glb OUT.glb       then  node compress-hd.mjs DIR  on the output's folder.
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

// Per-hero fit. World (glTF) metres: +x = the hero's left, +y up, +z front. mid = the body's mid-plane x.
// joints: new world x (and optionally y/z) per bone; a bone not listed moves with its parent's offset.
// mirror: rebuild one limb from the other: source box, mid-plane, z shift; bones then get the mirrored side.
// rigid: vertices (by welded component) whose dominant bone is listed keep 100% that bone (held props).
const FITS = {
  maelis: {
    // i3d_prep centred the TRELLIS mesh on its bounding box, which included the trident beside him, so the body
    // sat 13.5 cm to his right of the landmark mid-line: both legs went to thigh_r, the head to clavicle_r, and the
    // T-pose tore off the left arm and the left knee. Measured on the shipped mesh: feet -0.28 / +0.01, knees
    // -0.27 / 0.00, head -0.17, neck -0.17 at y 1.52.
    mid: -0.135,
    joints: {
      pelvis: { x: -0.135 }, spine_01: { x: -0.135 }, spine_02: { x: -0.135 }, spine_03: { x: -0.135 },
      neck_01: { x: -0.16 }, Head: { x: -0.165 },
      thigh_r: { x: -0.25 }, calf_r: { x: -0.27 }, foot_r: { x: -0.28 },
      thigh_l: { x: -0.02 }, calf_l: { x: 0.0 }, foot_l: { x: 0.01 },
      clavicle_r: { x: -0.165 }, clavicle_l: { x: -0.105 },
      upperarm_r: { x: -0.26 }, lowerarm_r: { x: -0.63 }, hand_r: { x: -0.89 },   // the right arm stays: the T-pose put the mesh there
      upperarm_l: { x: -0.01 }, lowerarm_l: { x: 0.36 }, hand_l: { x: 0.62 },
    },
    // the right upper arm and forearm (pauldron edge to the wrist) mirrored onto the left, 11 cm back so the
    // forearm meets the left fist on the trident (the right arm sits 11 cm forward of the shoulder line)
    mirror: { box: { x: [-0.865, -0.41], y: [1.15, 1.62] }, dz: -0.11 },
    rigid: ["hand_l"],
    // the trident (and the fist round it) came out of the T-pose upright in bind space, which Sword_Idle (the polearm
    // idle) tips 42 degrees across the body. Turn it about the hand joint so its haft points along "up" - the hand_l
    // bind-space direction that is world-up in Sword_Idle (measured in the editor on the hero detail screen) - so it
    // stands upright beside him as in his portrait.
    turn: { bone: "hand_l", up: [-0.497, 0.744, 0.448] },
    restLike: ["pelvis"],
    // where the arms start (world x): the torso is wider on his left than on his right (the right shoulder was
    // pulled in when the arm was posed), so the arm bones take nothing inside these lines
    armStart: { l: 0.165, r: -0.28 },
    armMinY: { l: 1.18, r: 1.0 },   // the fins on his left hip reach out past the arm line; the arm is above them
    minIsland: 150,
  },
};

// Wenna (portrait-card body): only the pelvis rest is set to the library's, before accessory_attach.py.
FITS.wenna = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 40 };
// Kettle (portrait-card body): only the pelvis rest is set to the library's, before accessory_attach.py.
FITS.kettle = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 40 };
FITS.obrecht = {
  // The T-pose step tore both forearms and stone fists off at the elbow plates: they still hang at his hips in the
  // generated pose (the fists skinned to the thighs, the left forearm to hand_l), and hand_l sat at x 1.86, past the
  // end of the arm, so the pick floated beyond his reach. Forearms and fists go back on through the landmark arm pose
  // (i3d_landmarks_portrait.py: elbow (0.48, 1.0), wrist (0.52, 0.70)); hand_l goes to the mirror of hand_r and the
  // pick (rigid on hand_l, gripped at the old joint) moves with it.
  restLike: ["pelvis"],   // lying clips sank: the pelvis rest was off the reference (L065)
  mid: 0,
  joints: { hand_l: { x: 1.09 } },
  rigid: ["hand_l"],
  pieces: [
    { bone: "lowerarm_l", pivot: "elbow", rigid: false, sel: { verts: true, x: [0.46, 0.85], y: [0.3, 1.16] }, src: { elbow: [0.48, 1.0], wrist: [0.52, 0.70] } },
    { bone: "lowerarm_r", pivot: "elbow", rigid: false, sel: { verts: true, x: [-0.85, -0.46], y: [0.3, 1.16] }, src: { elbow: [-0.48, 1.0], wrist: [-0.52, 0.70] } },
  ],
  moveRigid: [{ bone: "hand_l", by: [-0.77, 0, 0] }],
  armStart: { l: 0.40, r: -0.40 }, armMinY: { l: 1.1, r: 1.1 },
  minIsland: 150,
};

// Lazlo was re-rigged from his generated-pose mesh (blenderforge/i3d_unpose.py + i3d_rig.py, 2026-11-30) and Aveline remodelled
// from a new TRELLIS mesh (i3d_aveline_fix.py + i3d_rig.py, 2026-11-30); i3d_rig builds the pelvis from the landmark spine,
// 16 (Lazlo) and 9 (Aveline) degrees off the clip library's pelvis, which sinks the lying clips (L065). Only that is changed
// here: weights, islands and the mesh stay as i3d_rig wrote them.
for (const h of ["lazlo", "aveline"]) FITS[h] = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 1 };
// Remodels 2026-12-03 (separate-parts builds): only the pelvis rest is set to the library's, before accessory_attach.py.
for (const h of ["brega", "barley", "odo"]) FITS[h] = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 1 };
// Holt and Odo: chips under 60 vertices the T-pose tear cut loose (pelt and wrist-wrap bits on the wrong bones, run 47257375069).
for (const h of ["odo"]) FITS[h].minIsland = 60;
// Remodel wave 1 (2026-12-04, separate-parts builds): the same pelvis-only fit before accessory_attach.py.
for (const h of ["hask", "pell", "ysolde", "wren", "kettle", "mira"]) FITS[h] = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 40 };
// remodel wave R1 (repairs, 2026-12-04): separate-parts rebuilds of the heroes whose re-rigs tore in stage 14
for (const h of ["wenna", "fennick", "lune", "marrow", "astrid", "caspian"]) FITS[h] = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 40 };
// Ysolde: skirt-side chips (45-270 vertices) cut loose by the T-pose tear showed as dark shards by her knees and fists
FITS.ysolde.minIsland = 300;
FITS.nettle = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 40 };   // chips under 40 vertices the tear step cut loose (belt bits riding the arms)
// Corran was re-rigged the same way (step 132): the staff is one rigid part on hand_r.
// Nettle was re-rigged the same way (2026-12-03, arms torn at the T-pose: landmarks 10 cm off his body).
FITS.corran = { restLike: ["pelvis"], joints: {}, keepWeights: true, minIsland: 1, rigid: ["hand_r"], rigidWeighted: true, turn: { bone: "hand_r", up: [0.735, 0.600, 0.315], grip: true } };

// Trunk recentring (PLAN step 159, BASE_BODY_PLAN section 9, L166/L167; 2026-12-04). i3d_rig placed the spine from the
// front view only, so on these heroes the pelvis/spine/neck joints sit on or in front of the chest and every bend pivots
// about the skin. New depths: the middle of the first solid stretch (6 cm or thicker) a ray along z meets through each
// joint, median of 15 rays (scratchpad rc/ray.py), checked on side sheets; joints the rays missed are interpolated by
// height or taken from loop cross-sections (Wystan's open coat). Only z changes; every other joint stays where it is
// (pinOthers), weights, islands and the mesh are untouched. Run as  node i3d_refit.mjs recentre:HERO IN OUT.
const T = (o) => ({ keepWeights: true, minIsland: 1, pinOthers: true,
  joints: Object.fromEntries(Object.entries(o).map(([k, z]) => [k, typeof z === "number" ? { z } : z])) });   // number = depth only
export const RECENTRE = {
  // shipped (matched sheets: clearly less torn skin in Sword_Attack, Jog, Punch_Cross; tear_check torn area -41%)
  benedict: T({ pelvis: -0.105, spine_01: -0.11, spine_02: -0.10, spine_03: -0.11, neck_01: -0.09, Head: -0.087 }),   // pilot 1's depths
  // brega { spine_01 -0.104, spine_02 -0.055, spine_03 -0.074 } shipped on his old fused mesh; dropped 2026-12-20 (main remodelled
  // him from his portrait as separate parts, so these depths no longer apply).
  // shipped 2026-12-05 TOGETHER with blenderforge/i3d_soft.py wystan (trunk weights): the soft pilot (BASE_BODY_PLAN section 11).
  // Alone it gained little (section 10); his spine sat on the chest 30 cm in front of the arm pivots, so trunk weights tore the
  // shoulder blades until both moved. Run this, compress-hd, then  python3 blenderforge/i3d_soft.py GLB GLB wystan.
  wystan: T({ pelvis: 0.02, spine_01: 0.02, spine_02: 0.02, spine_03: 0.02, neck_01: 0.02, Head: -0.01 }),
  // shipped 2026-12-24 TOGETHER with blenderforge/i3d_soft.py HERO (BASE_BODY_PLAN section 12): alone these gained nothing visible on
  // 2026-12-04, because the sheets that tore were calves, hair and cape on the wrong bones. Poppy needed more than depths: her rest pose was a
  // crouch (blenderforge/i3d_straight.py).
  neve: T({ spine_01: 0.005, spine_02: 0.02, spine_03: 0.02 }),
  aurex: T({ pelvis: -0.035, spine_01: -0.03, spine_02: -0.02, spine_03: -0.03 }),
  // tried 2026-12-04, not shipped (no visible gain on matched sheets; numbers in BASE_BODY_PLAN section 9):
  // odo { pelvis -0.04, spine_01 0.018,
  // spine_02 0.012, spine_03 -0.096, neck_01 -0.205 }; worse: talvo { neck_01 0.021 }, corran { neck_01 0.003 }; no change: nell { spine_03 0 }.
};

const DEFORM = ["pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "Head", "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l",
  "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "foot_l", "ball_l", "thigh_r", "calf_r", "foot_r", "ball_r"];
const NEXT = { pelvis: "spine_01", spine_01: "spine_02", spine_02: "spine_03", spine_03: "neck_01", neck_01: "Head",
  clavicle_l: "upperarm_l", upperarm_l: "lowerarm_l", lowerarm_l: "hand_l", clavicle_r: "upperarm_r", upperarm_r: "lowerarm_r",
  lowerarm_r: "hand_r", thigh_l: "calf_l", calf_l: "foot_l", foot_l: "ball_l", ball_l: "ball_leaf_l", thigh_r: "calf_r",
  calf_r: "foot_r", foot_r: "ball_r", ball_r: "ball_leaf_r" };

// --- 4x4 column-major helpers (gltf-transform / glTF layout) ---
const mmul = (a, b) => { const o = new Array(16).fill(0); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
function minv(m) { // affine inverse (rotation*scale + translation)
  const a = [[m[0], m[4], m[8]], [m[1], m[5], m[9]], [m[2], m[6], m[10]]];
  const det = a[0][0] * (a[1][1] * a[2][2] - a[1][2] * a[2][1]) - a[0][1] * (a[1][0] * a[2][2] - a[1][2] * a[2][0]) + a[0][2] * (a[1][0] * a[2][1] - a[1][1] * a[2][0]);
  const i = [[(a[1][1] * a[2][2] - a[1][2] * a[2][1]) / det, (a[0][2] * a[2][1] - a[0][1] * a[2][2]) / det, (a[0][1] * a[1][2] - a[0][2] * a[1][1]) / det],
    [(a[1][2] * a[2][0] - a[1][0] * a[2][2]) / det, (a[0][0] * a[2][2] - a[0][2] * a[2][0]) / det, (a[0][2] * a[1][0] - a[0][0] * a[1][2]) / det],
    [(a[1][0] * a[2][1] - a[1][1] * a[2][0]) / det, (a[0][1] * a[2][0] - a[0][0] * a[2][1]) / det, (a[0][0] * a[1][1] - a[0][1] * a[1][0]) / det]];
  const t = [m[12], m[13], m[14]];
  const it = [0, 1, 2].map((r) => -(i[r][0] * t[0] + i[r][1] * t[1] + i[r][2] * t[2]));
  return [i[0][0], i[1][0], i[2][0], 0, i[0][1], i[1][1], i[2][1], 0, i[0][2], i[1][2], i[2][2], 0, it[0], it[1], it[2], 1];
}
const tpos = (m) => [m[12], m[13], m[14]];

function segDist(p, a, b) {
  const ab = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], ap = [p[0] - a[0], p[1] - a[1], p[2] - a[2]];
  const L = ab[0] * ab[0] + ab[1] * ab[1] + ab[2] * ab[2];
  const u = L > 0 ? Math.max(0, Math.min(1, (ap[0] * ab[0] + ap[1] * ab[1] + ap[2] * ab[2]) / L)) : 0;
  return Math.hypot(ap[0] - ab[0] * u, ap[1] - ab[1] * u, ap[2] - ab[2] * u);
}

export async function refit(hero, inPath, outPath, log = console.log) {
  const F = hero.startsWith("recentre:") ? RECENTRE[hero.slice(9)] : FITS[hero]; if (!F) throw new Error("no fit for " + hero);
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(inPath);
  const root = doc.getRoot();
  const prim = root.listMeshes()[0].listPrimitives()[0];
  const skin = root.listSkins()[0];
  const joints = skin.listJoints(); const jn = joints.map((n) => n.getName());
  const jix = Object.fromEntries(jn.map((n, i) => [n, i]));
  const get = (s) => { const a = prim.getAttribute(s); const n = a.getElementSize(); const out = []; const el = []; for (let i = 0; i < a.getCount(); i++) out.push(a.getElement(i, el).slice()); return out; };
  let P = get("POSITION"), N = get("NORMAL"), UV = get("TEXCOORD_0"), J = get("JOINTS_0"), W = get("WEIGHTS_0");
  let I = Array.from(prim.getIndices().getArray());
  const dom = (i) => { let m = 0; for (let k = 1; k < 4; k++) if (W[i][k] > W[i][m]) m = k; return jn[J[i][m]]; };

  // --- welded components ---
  const comps = () => {
    const km = new Map(); const rep = P.map((v, i) => { const k = v.map((x) => Math.round(x * 1e4)).join(","); if (!km.has(k)) km.set(k, i); return km.get(k); });
    const par = P.map((_, i) => i); const f = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
    for (let t = 0; t < I.length; t += 3) { const a = f(rep[I[t]]), b = f(rep[I[t + 1]]), c = f(rep[I[t + 2]]); par[b] = a; par[f(c)] = a; }
    return { id: P.map((_, i) => f(rep[i])), rep };
  };
  // 1. islands
  {
    const { id } = comps(); const size = new Map(); id.forEach((c) => size.set(c, (size.get(c) || 0) + 1));
    const keepV = P.map((_, i) => size.get(id[i]) >= (F.minIsland || 150));
    const dropped = [...size.values()].filter((s) => s < (F.minIsland || 150));
    const map = new Array(P.length).fill(-1); let n = 0; keepV.forEach((k, i) => { if (k) map[i] = n++; });
    const nI = []; for (let t = 0; t < I.length; t += 3) if (keepV[I[t]] && keepV[I[t + 1]] && keepV[I[t + 2]]) nI.push(map[I[t]], map[I[t + 1]], map[I[t + 2]]);
    const pick = (A) => A.filter((_, i) => keepV[i]);
    P = pick(P); N = pick(N); UV = pick(UV); J = pick(J); W = pick(W); I = nI;
    log(`[refit] ${hero}: dropped ${dropped.length} islands (${dropped.reduce((a, b) => a + b, 0)} vertices): ${dropped.sort((a, b) => b - a).join(" ")}`);
  }
  const rigidComp = new Set();
  {
    const { id } = comps(); const cnt = new Map();
    P.forEach((_, i) => { const c = id[i]; if (!cnt.has(c)) cnt.set(c, {}); const d = dom(i); cnt.get(c)[d] = (cnt.get(c)[d] || 0) + 1; });
    for (const [c, m] of cnt) { const tot = Object.values(m).reduce((a, b) => a + b, 0); const best = Object.entries(m).sort((a, b) => b[1] - a[1])[0]; if ((F.rigid || []).includes(best[0]) && best[1] > 0.9 * tot) rigidComp.add(c + ":" + best[0]); }
    var rigidOf = P.map((_, i) => { for (const r of rigidComp) { const [c, b] = r.split(":"); if (+c === id[i]) return b; } return null; });
    // rigidWeighted: a prop i3d_rig fused into the body shell (Corran's staff and the fist round it) is every vertex
    // weighted 100% to a rigid bone, not a component of its own
    if (F.rigidWeighted) P.forEach((_, i) => { if (rigidOf[i]) return; const k = W[i].findIndex((w) => w >= 0.999); if (k >= 0 && (F.rigid || []).includes(jn[J[i][k]])) rigidOf[i] = jn[J[i][k]]; });
    log(`[refit] rigid components: ${rigidComp.size}, vertices ${rigidOf.filter(Boolean).length}`);
  }

  // 2. joints: world bind matrices from the inverse bind matrices, new world translation, new local translation
  const ibmA = skin.getInverseBindMatrices(); const ibm = jn.map((_, i) => ibmA.getElement(i, []));
  const world0 = ibm.map(minv);
  const worldNew = world0.map((m) => m.slice());
  const delta = jn.map(() => [0, 0, 0]);
  const parentOf = new Map(); for (const n of root.listNodes()) for (const c of n.listChildren()) parentOf.set(c, n);
  // order joints parent-first
  const depth = (n) => { let d = 0; let p = parentOf.get(n); while (p) { d++; p = parentOf.get(p); } return d; };
  const order = jn.map((_, i) => i).sort((a, b) => depth(joints[a]) - depth(joints[b]));
  for (const i of order) {
    const name = jn[i]; const spec = F.joints[name];
    const p = parentOf.get(joints[i]); const pi = p ? jix[p.getName()] : undefined;
    let d = pi !== undefined && !F.pinOthers ? delta[pi].slice() : [0, 0, 0];   // pinOthers: unlisted joints stay put
    if (spec) { const w = tpos(world0[i]); d = [spec.x !== undefined ? spec.x - w[0] : d[0], spec.y !== undefined ? spec.y - w[1] : d[1], spec.z !== undefined ? spec.z - w[2] : d[2]]; }
    delta[i] = d; worldNew[i][12] += d[0]; worldNew[i][13] += d[1]; worldNew[i][14] += d[2];
  }
  // local translations: parent world rotation is unchanged, so local = inv(parentWorldNew) * worldNew (translation part)
  const nodeWorld = (n) => { const i = jix[n.getName()]; if (i !== undefined) return worldNew[i]; const p = parentOf.get(n); const l = n.getMatrix(); return p ? mmul(nodeWorld(p), l) : l; };
  let moved = 0;
  for (const i of order) {
    if (Math.hypot(...delta[i]) < 1e-6 && (() => { const p = parentOf.get(joints[i]); const pi = p ? jix[p.getName()] : undefined; return pi === undefined || Math.hypot(...delta[pi]) < 1e-6; })()) continue;
    const p = parentOf.get(joints[i]); const pw = p ? nodeWorld(p) : [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
    const loc = mmul(minv(pw), worldNew[i]); joints[i].setTranslation([loc[12], loc[13], loc[14]]); moved++;
  }
  // 2b. bones whose rest rotation must match the clip library's reference (ubc_anims.glb). RigExtras re-expresses a
  // clip's position keys in the bone's own rest (p' = T1 + D (p - T0), as Blender does), so a pelvis tilted away from
  // the reference turns every big hip move: Maelis's pelvis sat 27.6 degrees off, and the lying clips (Death01,
  // Defeat_Slump) put his body 0.2-0.3 m under the floor. The bone takes the reference local rotation; its direct
  // children take the inverse, so every bind-pose world matrix (and the mesh) stays where it was.
  if (F.restLike && F.restLike.length) {
    const ref = await io.read(fileURLToPath(new URL("./ubc_anims.glb", import.meta.url)));
    const refNode = (n) => ref.getRoot().listNodes().find((x) => x.getName() === n);
    const quatOf = (m) => { // rotation matrix (column-major, unit scale) -> [x, y, z, w]
      const [a, b, c, d, e, f, g, h, k] = [m[0], m[4], m[8], m[1], m[5], m[9], m[2], m[6], m[10]]; const tr = a + e + k; let q;
      if (tr > 0) { const s = Math.sqrt(tr + 1) * 2; q = [(h - f) / s, (c - g) / s, (d - b) / s, s / 4]; }
      else if (a > e && a > k) { const s = Math.sqrt(1 + a - e - k) * 2; q = [s / 4, (b + d) / s, (c + g) / s, (h - f) / s]; }
      else if (e > k) { const s = Math.sqrt(1 + e - a - k) * 2; q = [(b + d) / s, s / 4, (f + h) / s, (c - g) / s]; }
      else { const s = Math.sqrt(1 + k - a - e) * 2; q = [(c + g) / s, (f + h) / s, s / 4, (d - b) / s]; }
      const L = Math.hypot(...q); return q.map((x) => x / L); };
    for (const name of F.restLike) {
      const i = jix[name]; const rn = refNode(name); if (i === undefined || !rn) continue;
      const before = joints[i].getRotation().slice();
      joints[i].setRotation(rn.getRotation());
      const p = parentOf.get(joints[i]); const pw = p ? nodeWorld(p) : [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
      worldNew[i] = mmul(pw, joints[i].getMatrix());
      for (const c of joints[i].listChildren()) {
        const ci = jix[c.getName()]; if (ci === undefined) continue;
        const loc = mmul(minv(worldNew[i]), worldNew[ci]);
        c.setTranslation([loc[12], loc[13], loc[14]]); c.setRotation(quatOf(loc));
      }
      const dq = before[0] * rn.getRotation()[0] + before[1] * rn.getRotation()[1] + before[2] * rn.getRotation()[2] + before[3] * rn.getRotation()[3];
      log(`[refit] ${name}: rest rotation set to the reference (${(2 * Math.acos(Math.min(1, Math.abs(dq))) * 180 / Math.PI).toFixed(1)} degrees), children counter-rotated`);
    }
  }
  // check: rebuilt world == wanted
  let err = 0; for (const i of order) { const m = mmul(minv(nodeWorld(joints[i])), worldNew[i]); for (let k = 0; k < 16; k++) err = Math.max(err, Math.abs(m[k] - (k % 5 === 0 ? 1 : 0))); }
  for (let i = 0; i < jn.length; i++) ibmA.setElement(i, minv(worldNew[i]));
  log(`[refit] joints moved ${moved}, max world error ${err.toExponential(1)}`);
  const jw = (n) => tpos(worldNew[jix[n]]);

  // 2c. torn pieces: the T-pose step left a hand (or a held prop) where it was in the generated pose when the faces
  // joining it to the forearm stretched past the tear limit; it is skinned to the hand but sits far from it, so it
  // floats beside the arm in every clip. Each piece (whole welded components whose centre is in sel's box) is turned by
  // the rotation that takes the landmark forearm (elbow -> wrist, generated pose) onto the rig's forearm (lowerarm ->
  // hand, T-pose) and moved so the landmark wrist lands on the hand joint; it is then rigid on that bone.
  const pieceBone = new Map();   // vertex -> bone forced rigid
  const touched = new Set();     // vertices moved without a rigid bone: these get new weights even with keepWeights
  if (F.pieces || F.moveRigid || F.repose || F.assign || F.reweightBox) {
    const cid = comps().id; const members = new Map(); cid.forEach((c, i) => { if (!members.has(c)) members.set(c, []); members.get(c).push(i); });
    const centre = (ids) => [0, 1, 2].map((k) => ids.reduce((a, i) => a + P[i][k], 0) / ids.length);
    const rotTo = (a, b) => { const La = Math.hypot(...a), Lb = Math.hypot(...b); a = a.map((x) => x / La); b = b.map((x) => x / Lb);
      const v = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], c = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
      const K = [[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]; const K2 = K.map((r) => [0, 1, 2].map((q) => r[0] * K[0][q] + r[1] * K[1][q] + r[2] * K[2][q]));
      return [0, 1, 2].map((i) => [0, 1, 2].map((q) => (i === q ? 1 : 0) + K[i][q] + K2[i][q] / (1 + c))); };
    const mv = (R, x) => [0, 1, 2].map((r) => R[r][0] * x[0] + R[r][1] * x[1] + R[r][2] * x[2]);
    const inBox = (s, c) => c[0] >= s.x[0] && c[0] <= s.x[1] && c[1] >= s.y[0] && c[1] <= s.y[1] && (!s.z || (c[2] >= s.z[0] && c[2] <= s.z[1]));
    for (const pc of F.pieces || []) {
      // sel.verts: vertices in the box (a torn forearm still joined to the body); else whole components centred in it.
      // Faces with some corners moved and some not are dropped (they bridged the tear).
      // sel.near: vertices within r (in x/y) of the landmark forearm line (elbow -> wrist -> hand), inside the box;
      // sel.comps: also whole components centred in these boxes (a held prop that is its own piece).
      const s = pc.sel; const src = pc.src || { elbow: [0, 0], wrist: [0, 0] }; const line = [src.elbow, src.wrist, src.hand || src.wrist];
      const nearLine = (p) => { let best = 9; for (let k = 0; k < 2; k++) { const a = line[k], b = line[k + 1]; const ab = [b[0] - a[0], b[1] - a[1]], ap = [p[0] - a[0], p[1] - a[1]]; const L = ab[0] ** 2 + ab[1] ** 2; const u = L ? Math.max(0, Math.min(1, (ap[0] * ab[0] + ap[1] * ab[1]) / L)) : 0; best = Math.min(best, Math.hypot(ap[0] - ab[0] * u, ap[1] - ab[1] * u)); } return best; };
      let ids = s.verts ? P.map((p, i) => (inBox(s, p) && !rigidOf[i] && (!s.near || nearLine(p) < s.near) ? i : -1)).filter((i) => i >= 0)
                        : s.x ? [...members.values()].filter((m) => inBox(s, centre(m))).flat() : [];
      for (const cb of s.comps || []) ids = ids.concat([...members.values()].filter((m) => inBox(cb, centre(m))).flat());
      ids = [...new Set(ids)];
      if (!ids.length) { log(`[refit] piece for ${pc.bone}: nothing selected`); continue; }
      if (pc.translate) {   // the rest of its prop moved by a plain translation: follow it
        for (const i of ids) { P[i] = P[i].map((x, k) => x + pc.translate[k]); if (pc.rigid !== false) pieceBone.set(i, pc.bone); else touched.add(i); }
        log(`[refit] moved ${ids.length} left-behind vertices by ${pc.translate} onto ${pc.bone}`); continue;
      }
      const side = pc.bone.slice(-1); const elbowPivot = pc.pivot === "elbow";
      const tDir = jw("hand_" + side).map((x, k) => x - jw("lowerarm_" + side)[k]);
      const z3 = (q) => (q.length > 2 ? q[2] : 0);
      const sDir = [pc.src.wrist[0] - pc.src.elbow[0], pc.src.wrist[1] - pc.src.elbow[1], z3(pc.src.wrist) - z3(pc.src.elbow)];
      const R = rotTo(sDir, tDir); const cz = centre(ids)[2];
      const pv = elbowPivot ? pc.src.elbow : pc.src.wrist; const piv = [pv[0], pv[1], pv.length > 2 ? pv[2] : cz];
      const to = jw(elbowPivot ? "lowerarm_" + side : "hand_" + side);
      const moved = new Set(ids);
      for (const i of ids) { const d = mv(R, [P[i][0] - piv[0], P[i][1] - piv[1], P[i][2] - piv[2]]); P[i] = [to[0] + d[0], to[1] + d[1], (pc.keepZ ? cz : to[2]) + d[2]]; N[i] = mv(R, N[i]); if (pc.rigid !== false) pieceBone.set(i, pc.bone); else touched.add(i); }
      let cut = 0; if (s.verts) { const nI = []; for (let t = 0; t < I.length; t += 3) { const k = moved.has(I[t]) + moved.has(I[t + 1]) + moved.has(I[t + 2]); if (k === 0 || k === 3) nI.push(I[t], I[t + 1], I[t + 2]); else cut++; } I = nI; }
      log(`[refit] re-attached ${ids.length} torn vertices to ${pc.bone}${elbowPivot ? " (elbow pivot)" : ""}${cut ? `, ${cut} bridging faces dropped` : ""}`);
    }
    // repose: an arm the T-pose step never raised (its vertices were not weighted to the arm). Vertices within r of
    // the landmark arm (shoulder -> elbow -> wrist -> hand end, generated pose; sel box limits it) move segment by
    // segment: the upper arm turns about the shoulder onto upperarm -> lowerarm, the forearm and hand onto lowerarm ->
    // hand from the elbow joint. Faces split between moved and kept vertices are dropped.
    for (const rp of F.repose || []) {
      const sd = rp.side; const s3 = (q) => [q[0], q[1], q.length > 2 ? q[2] : rp.z];
      const S = s3(rp.src.shoulder), E = s3(rp.src.elbow), Wr = s3(rp.src.wrist), Hd = s3(rp.src.hand || rp.src.wrist);
      const tS = jw("upperarm_" + sd), tE = jw("lowerarm_" + sd), tH = jw("hand_" + sd);
      const sub = (a, b) => a.map((x, k) => x - b[k]);
      const R1 = rotTo(sub(E, S), sub(tE, tS)), R2 = rotTo(sub(Wr, E), sub(tH, tE));
      const segd = (p, a, b) => { const ab = sub(b, a), ap = sub(p, a); const L = ab[0] ** 2 + ab[1] ** 2 + ab[2] ** 2; const u = Math.max(0, Math.min(1, (ap[0] * ab[0] + ap[1] * ab[1] + ap[2] * ab[2]) / L)); return [Math.hypot(...ap.map((x, k) => x - ab[k] * u)), u]; };
      const moved = new Set(); const r = rp.r || 0.1;
      for (let i = 0; i < P.length; i++) {
        if (rigidOf[i] || pieceBone.has(i)) continue; const p = P[i];
        if (rp.sel && !inBox(rp.sel, p)) continue;
        const [d1] = segd(p, S, E), [d2] = segd(p, E, Wr), [d3] = segd(p, Wr, Hd);
        const d = Math.min(d1, d2, d3); if (d > r) continue;
        const up = d1 < Math.min(d2, d3);
        const q = up ? tS.map((x, k) => x + mv(R1, sub(p, S))[k]) : tE.map((x, k) => x + mv(R2, sub(p, E))[k]);
        P[i] = q; N[i] = mv(up ? R1 : R2, N[i]); moved.add(i); touched.add(i);
      }
      let cut = 0; const nI = []; for (let t = 0; t < I.length; t += 3) { const k = moved.has(I[t]) + moved.has(I[t + 1]) + moved.has(I[t + 2]); if (k === 0 || k === 3) nI.push(I[t], I[t + 1], I[t + 2]); else cut++; } I = nI;
      log(`[refit] reposed the ${sd} arm: ${moved.size} vertices raised into the T-pose, ${cut} bridging faces dropped`);
    }
    // assign: whole components centred in the boxes become rigid on a bone where they are (bits of a held prop
    // that were skinned to the head or a thigh)
    for (const as of F.assign || []) {
      let n = 0; for (const m of members.values()) if ((as.comps || []).some((b) => inBox(b, centre(m)))) for (const i of m) { pieceBone.set(i, as.bone); n++; }
      log(`[refit] assigned ${n} vertices rigid to ${as.bone}`);
    }
    // reweightBox: vertices in these boxes get new weights even with keepWeights (a head skinned to a clavicle)
    for (const b of F.reweightBox || []) { let n = 0; for (let i = 0; i < P.length; i++) if (!rigidOf[i] && !pieceBone.has(i) && inBox(b, P[i])) { touched.add(i); n++; } log(`[refit] re-weighting ${n} vertices in a box`); }
    for (const mr of F.moveRigid || []) {
      let n = 0; for (let i = 0; i < P.length; i++) if (rigidOf[i] === mr.bone && !pieceBone.has(i)) { P[i] = P[i].map((x, k) => x + mr.by[k]); n++; }
      log(`[refit] moved ${n} rigid ${mr.bone} vertices by ${mr.by}`);
    }
    for (const [i, b] of pieceBone) rigidOf[i] = b;
  }

  // 3. mirror a limb
  if (F.mirror) {
    const { box, dz } = F.mirror; const m = F.mid;
    const inBox = (p) => p[0] >= box.x[0] && p[0] <= box.x[1] && p[1] >= box.y[0] && p[1] <= box.y[1];
    const sel = new Map(); const nI = [];
    for (let t = 0; t < I.length; t += 3) {
      const a = I[t], b = I[t + 1], c = I[t + 2];
      if (!(inBox(P[a]) && inBox(P[b]) && inBox(P[c])) || rigidOf[a] || rigidOf[b] || rigidOf[c]) continue;
      for (const v of [a, b, c]) if (!sel.has(v)) {
        sel.set(v, P.length);
        P.push([2 * m - P[v][0], P[v][1], P[v][2] + dz]); N.push([-N[v][0], N[v][1], N[v][2]]); UV.push(UV[v].slice());
        J.push([0, 0, 0, 0]); W.push([1, 0, 0, 0]); rigidOf.push(null); touched.add(P.length - 1);
      }
      nI.push(sel.get(a), sel.get(c), sel.get(b)); // flipped winding
    }
    I = I.concat(nI);
    log(`[refit] mirrored ${sel.size} vertices, ${nI.length / 3} triangles`);
  }

  // 3b. turn a held prop (rigid vertices on one bone) about that bone's joint so its long axis points along F.turn.up
  if (F.turn) {
    const sel = P.map((_, i) => rigidOf[i] === F.turn.bone);
    const idx = sel.map((b, i) => (b ? i : -1)).filter((i) => i >= 0);
    const c = [0, 1, 2].map((k) => idx.reduce((a, i) => a + P[i][k], 0) / idx.length);
    const C = [[0, 0, 0], [0, 0, 0], [0, 0, 0]];
    for (const i of idx) for (let r = 0; r < 3; r++) for (let q = 0; q < 3; q++) C[r][q] += (P[i][r] - c[r]) * (P[i][q] - c[q]);
    let ax = [0, 1, 0]; for (let it = 0; it < 60; it++) { const n = [0, 1, 2].map((r) => C[r][0] * ax[0] + C[r][1] * ax[1] + C[r][2] * ax[2]); const L = Math.hypot(...n); ax = n.map((x) => x / L); }
    if (ax[1] < 0) ax = ax.map((x) => -x);   // the head end is up in bind space
    const up = F.turn.up.map((x) => x / Math.hypot(...F.turn.up));
    const v = [ax[1] * up[2] - ax[2] * up[1], ax[2] * up[0] - ax[0] * up[2], ax[0] * up[1] - ax[1] * up[0]], cs = ax[0] * up[0] + ax[1] * up[1] + ax[2] * up[2];
    const K = [[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]];
    const K2 = K.map((r, i) => [0, 1, 2].map((q) => r[0] * K[0][q] + r[1] * K[1][q] + r[2] * K[2][q]));
    const R = [0, 1, 2].map((i) => [0, 1, 2].map((q) => (i === q ? 1 : 0) + K[i][q] + K2[i][q] / (1 + cs)));
    let piv = jw(F.turn.bone); const rot = (x) => [0, 1, 2].map((r) => R[r][0] * x[0] + R[r][1] * x[1] + R[r][2] * x[2]);
    let moved = idx;
    if (F.turn.grip) {
      // grip: only the prop turns, about the point where its shaft passes through the fist; the fist (rigid on the
      // same bone, i3d_rig's near-the-shaft test) stays as rigged. A large turn about the wrist would bend the fist off
      // the forearm (Corran: 80 degrees). Shaft near the hand = rigid vertices 0.06-0.3 m from the hand joint; its
      // line (PCA) through the fist centre (rigid vertices within g.fist of the joint) gives the pivot; the fist is what
      // lies within g.fist of the joint and farther than g.r from that line.
      const g = { fist: 0.13, r: 0.035, ...(F.turn.grip === true ? {} : F.turn.grip) };
      const h = jw(F.turn.bone), dist = (i) => Math.hypot(P[i][0] - h[0], P[i][1] - h[1], P[i][2] - h[2]);
      const pca = (ids) => { const m = [0, 1, 2].map((k) => ids.reduce((a, i) => a + P[i][k], 0) / ids.length); const Cm = [[0, 0, 0], [0, 0, 0], [0, 0, 0]];
        for (const i of ids) for (let r = 0; r < 3; r++) for (let q = 0; q < 3; q++) Cm[r][q] += (P[i][r] - m[r]) * (P[i][q] - m[q]);
        let a = [0, 1, 0]; for (let it = 0; it < 60; it++) { const n = [0, 1, 2].map((r) => Cm[r][0] * a[0] + Cm[r][1] * a[1] + Cm[r][2] * a[2]); const L = Math.hypot(...n); a = n.map((x) => x / L); } return [m, a]; };
      const [sm, sa] = pca(idx.filter((i) => dist(i) > 0.06 && dist(i) < 0.3));
      const fistIds = idx.filter((i) => dist(i) < g.fist);
      const fc = [0, 1, 2].map((k) => fistIds.reduce((a, i) => a + P[i][k], 0) / fistIds.length);
      const u = (fc[0] - sm[0]) * sa[0] + (fc[1] - sm[1]) * sa[1] + (fc[2] - sm[2]) * sa[2];
      piv = [0, 1, 2].map((k) => sm[k] + sa[k] * u);
      const lineD = (i) => { const d = [0, 1, 2].map((k) => P[i][k] - piv[k]); const t = d[0] * sa[0] + d[1] * sa[1] + d[2] * sa[2]; return Math.hypot(d[0] - sa[0] * t, d[1] - sa[1] * t, d[2] - sa[2] * t); };
      moved = idx.filter((i) => !(dist(i) < g.fist && lineD(i) > g.r));
      log(`[refit] grip at ${piv.map((x) => x.toFixed(3))} (fist centre ${fc.map((x) => x.toFixed(3))}), fist kept: ${idx.length - moved.length} vertices`);
    }
    for (const i of moved) { const d = rot([P[i][0] - piv[0], P[i][1] - piv[1], P[i][2] - piv[2]]); P[i] = [d[0] + piv[0], d[1] + piv[1], d[2] + piv[2]]; N[i] = rot(N[i]); }
    log(`[refit] turned ${idx.length} ${F.turn.bone} vertices by ${(Math.acos(Math.min(1, cs)) * 180 / Math.PI).toFixed(1)} degrees (axis ${ax.map((x) => x.toFixed(2))})`);
  }

  // 4. weights
  const segs = DEFORM.filter((b) => jix[b] !== undefined).map((b) => {
    const a = jw(b); let e;
    if (NEXT[b] && jix[NEXT[b]] !== undefined) e = jw(NEXT[b]);
    else if (b === "Head") e = [a[0], a[1] + 0.24, a[2]];
    else if (b.startsWith("hand_")) { const fa = jw("lowerarm_" + b.slice(-1)); const d = [a[0] - fa[0], a[1] - fa[1], a[2] - fa[2]]; const L = Math.hypot(...d); e = [a[0] + d[0] / L * 0.1, a[1] + d[1] / L * 0.1, a[2] + d[2] / L * 0.1]; }
    else e = a;
    return { b, j: jix[b], a, e };
  });
  // defaults: the arms start at the shoulder joints and sit above shoulder height - 0.3
  F.armStart = F.armStart || { l: jw("upperarm_l")[0], r: jw("upperarm_r")[0] };
  F.armMinY = F.armMinY || { l: jw("upperarm_l")[1] - 0.3, r: jw("upperarm_r")[1] - 0.3 };
  if (F.mid === undefined) F.mid = jw("pelvis")[0];
  const m = F.mid; const pelvisY = jw("pelvis")[1]; const shY = jw("upperarm_r")[1];
  const allowed = (p, b) => {
    const side = b.endsWith("_l") ? 1 : b.endsWith("_r") ? -1 : 0; const isLeg = /^(thigh|calf|foot|ball)_/.test(b); const isArm = /^(upperarm|lowerarm|hand)_/.test(b);
    const dx = p[0] - m;
    if (isLeg && p[1] < pelvisY + 0.05 && side * dx < -0.01) return false;       // a leg bone never takes the other leg
    if (isLeg && p[1] > pelvisY + 0.25) return false;                              // nor the chest
    const beyond = (sd) => (sd > 0 ? p[0] > F.armStart.l : p[0] < F.armStart.r);
    if (isArm && (!beyond(side) || p[1] < (side > 0 ? F.armMinY.l : F.armMinY.r))) return false;                                      // the trunk (and the other side) is not the arm
    if (/^clavicle_/.test(b) && side * dx < -0.02) return false;
    if (b === "Head" && p[1] < jw("neck_01")[1] - 0.02) return false;
    if ((beyond(1) || beyond(-1)) && p[1] > shY - 0.25 && !isArm && !/^clavicle_/.test(b)) return false; // the arm is not the trunk
    return true;
  };
  const nv = P.length; const K = segs.length;
  let Wf = new Float64Array(nv * K);
  for (let i = 0; i < nv; i++) {
    if (rigidOf[i]) { Wf[i * K + segs.findIndex((s) => s.b === rigidOf[i])] = 1; continue; }
    if (F.keepWeights && !touched.has(i)) continue;   // its own weights stay (any bone: tails, digitigrade legs, chains)
    let sum = 0;
    for (let k = 0; k < K; k++) { if (!allowed(P[i], segs[k].b)) continue; const d = Math.max(0.015, segDist(P[i], segs[k].a, segs[k].e)); const w = 1 / d ** 6; Wf[i * K + k] = w; sum += w; }
    if (sum === 0) { let best = 0, bd = 1e9; for (let k = 0; k < K; k++) { const d = segDist(P[i], segs[k].a, segs[k].e); if (d < bd) { bd = d; best = k; } } Wf[i * K + best] = 1; sum = 1; }
    for (let k = 0; k < K; k++) Wf[i * K + k] /= sum;
  }
  // smoothing over welded neighbours (rigid vertices fixed)
  const { rep } = comps(); const adj = Array.from({ length: nv }, () => new Set());
  for (let t = 0; t < I.length; t += 3) for (const [a, b] of [[I[t], I[t + 1]], [I[t + 1], I[t + 2]], [I[t + 2], I[t]]]) { adj[rep[a]].add(rep[b]); adj[rep[b]].add(rep[a]); }
  const iters = F.smooth ?? 6;
  for (let it = 0; it < iters; it++) {
    const nw = new Float64Array(Wf);
    for (let i = 0; i < nv; i++) {
      if (rigidOf[i] || rep[i] !== i || adj[i].size === 0 || (F.keepWeights && !touched.has(i))) continue;
      for (let k = 0; k < K; k++) { let s = 0; for (const n of adj[i]) s += Wf[n * K + k]; nw[i * K + k] = 0.5 * Wf[i * K + k] + 0.5 * s / adj[i].size; }
      for (let k = 0; k < K; k++) if (Wf[i * K + k] === 0 && !allowed(P[i], segs[k].b)) nw[i * K + k] = 0;
    }
    for (let i = 0; i < nv; i++) if (rep[i] !== i) for (let k = 0; k < K; k++) nw[i * K + k] = nw[rep[i] * K + k];
    Wf = nw;
  }
  for (let i = 0; i < nv; i++) {
    if (F.keepWeights && !touched.has(i) && !rigidOf[i]) continue;
    const r = rep[i]; const top = [];
    for (let k = 0; k < K; k++) { const w = Wf[r * K + k]; if (w > 0.01) top.push([w, segs[k].j]); }
    top.sort((a, b) => b[0] - a[0]); top.length = Math.min(4, top.length);
    const s = top.reduce((a, b) => a + b[0], 0);
    J[i] = [0, 1, 2, 3].map((q) => (top[q] ? top[q][1] : 0)); W[i] = [0, 1, 2, 3].map((q) => (top[q] ? top[q][0] / s : 0));
  }
  const domCount = {}; for (let i = 0; i < nv; i++) { const b = jn[J[i][0]]; domCount[b] = (domCount[b] || 0) + 1; }
  log("[refit] dominant bones: " + Object.entries(domCount).sort((a, b) => b[1] - a[1]).map((e) => e.join(":")).join(" "));

  // 5. write new accessors
  const buf = root.listBuffers()[0];
  const mk = (type, arr) => doc.createAccessor().setType(type).setArray(arr).setBuffer(buf);
  const flat = (A, T) => { const n = A[0].length; const o = new T(A.length * n); A.forEach((v, i) => v.forEach((x, k) => (o[i * n + k] = x))); return o; };
  const old = prim.listAttributes().concat([prim.getIndices()]);
  prim.setAttribute("POSITION", mk("VEC3", flat(P, Float32Array)));
  prim.setAttribute("NORMAL", mk("VEC3", flat(N.map((v) => { const L = Math.hypot(...v) || 1; return v.map((x) => x / L); }), Float32Array)));
  prim.setAttribute("TEXCOORD_0", mk("VEC2", flat(UV, Float32Array)));
  prim.setAttribute("JOINTS_0", mk("VEC4", flat(J, jn.length > 255 ? Uint16Array : Uint8Array)));
  prim.setAttribute("WEIGHTS_0", mk("VEC4", flat(W, Float32Array)));
  prim.setIndices(doc.createAccessor().setType("SCALAR").setArray(nv > 65535 ? Uint32Array.from(I) : Uint16Array.from(I)).setBuffer(buf));
  for (const a of old) if (a.listParents().every((p) => p === root)) a.dispose();
  await io.write(outPath, doc);
  log(`[refit] wrote ${outPath}: ${nv} vertices, ${I.length / 3} triangles`);
}

if (process.argv[1] && process.argv[1].endsWith("i3d_refit.mjs")) {
  const [hero, inp, out] = process.argv.slice(2);
  await refit(hero, inp, out);
}
