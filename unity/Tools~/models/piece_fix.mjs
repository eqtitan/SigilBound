// Piece fixes for MODEL_STANDARD.md rule 1 and 3 (AAA rollout, 2026-12-01): small, per-hero edits of the shipped HD GLB
// that model_audit.mjs points at and the clip sweep confirmed in the game. Nothing else about the model changes
// (vertex order, weights and UVs of every other piece stay as they are, so face_lock.json and physics chains still fit).
// Ops per hero (table below):
//   drop: { bone }            delete the triangles whose three vertices are all dominated by `bone` (stray pieces left on a
//                              bone that never moves, e.g. a 1.85 m pole on neutral_bone that stands up through a lying hero)
//   seat: { near, move, ... }  a small piece (by its centre within 3 cm of `near`) moves by `move` metres onto the surface it
//                              sits on and takes the weights of the nearest vertex of the piece under it, so it overlaps that
//                              surface and follows it in every clip (a brooch 1 cm off a coat, rigid on a clavicle)
// Usage: node piece_fix.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<hero>_HD.glb in place)
//        then the audit: node model_audit.mjs
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const FIXES = {
  // a 1.85 m vertical pole (y -0.65..1.20) left on neutral_bone at the model origin by the kit build: it stands between his
  // legs in every upright clip and straight up out of the floor through his body in Death01 and Defeat_Slump (editor, High)
  stormbearer: [{ drop: { bone: "neutral_bone" } }],
  ondessa: [{ drop: { bone: "neutral_bone" } }],
  // the same kit pole in front of Calder in every clip (Epic batch 1, PR #36; its GLB is already fixed)
  calder: [{ drop: { bone: "neutral_bone" } }],
  // a claw torn off the right hand by the rig's T-pose step, left hanging at hip height on the pelvis, 55 cm to his right
  // model-finish list (owner, 2026-12-04): dark shards under the outstretched sleeve = a 31 cm web triangle from the right
  // upper arm to the thigh (stretches into a spike with every arm move) and tatter cards hanging below both sleeves on the
  // arm bones (they swing out with the arm, apart from the robe)
  vex: [{ dropNear: { at: [-0.551, 1.082, 0.101] } },
    { dropCross: { a: ["upperarm", "lowerarm", "hand"], b: ["thigh", "calf", "foot", "pelvis"] } },
    { dropHang: { bones: ["upperarm", "lowerarm", "hand"], belowY: 1.31 } }],
  // torn fragments that drift off the body as chips in Run, Hit_Kneel, Walk and the falls; held props stay
  morvoren: [{ dropSmall: { max: 160 } }],
  kharra: [{ dropSmall: { max: 360 } }],
  // owner 2026-12-04 (after the hair cap): the kit hair's sawtooth strand cards poke out pale under the hair shell at the back
  // and sides; the teeth are the Head triangles in the band with two open edges, outside the shell island (hair_cap.mjs first)
  morwenna: [{ dropFringe: { bone: "Head", y: [1.6, 1.8], zMax: 0.04, open: 2, shellAbove: 1.75 } },
    // owner 2026-12-04: "the floating hair model ... lines up like a puzzle ... just move the 3d hair down": the hair shell sat
    // high (bald scalp under it); moved down onto the natural hairline, tilted (more at the back, less at the front), with the
    // crown that sits on it
    { hairDown: { shellAbove: 1.8, crownMinY: 1.76, dyBack: 0.065, dyFront: 0.025, zBack: -0.11, zFront: 0.1, scaleXZ: 1.06 } }],
  // hair-shell batch A (owner 2026-12-04: Morwenna's fix on the heroes with the same kit hair shell, its back edge +6.8-6.9 cm over
  // the nape in scalp_check.py): her values, relative to each hero's own scalp
  clover: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  orla: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  hettie: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],   // cap: hair compressed under it, the cap stays
  lyra: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, rings: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  selene: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, rings: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  isla: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, rings: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  liora: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  seraphine: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  ondessa: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  // hair batch B (owner approved batch A, 2026-12-04): the same move; rings: a circlet or band on the hair rides with it
  ottavia: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  clemence: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  ysabeau: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],   // helmets and a hat (Ottavia, Clemence, Ysabeau): the hair moves down under it and the hat rides down with it (owner)
  imogen: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, rings: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  tindra: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, rings: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  // ysolde: left out of batch B - remodel wave 1 (#113) replaces her model, and the new one's hair already covers her head
  solenne: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, rings: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],
  aelira: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, crown: false, ride: true, dyBack: 0.065, dyFront: 0.025, scaleXZ: 1.06 } }],   // her halo and antler crown move down level with the hair (owner: objects above the head move equally); the horns stay
  // hair batch C (owner: objects on or above the head ride down with the hair): shells 5.0-5.3 cm high (scalp_check), so the
  // drop scales from batch A's 6.5/2.5 cm for a +6.9 cm shell
  rhea: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, rings: true, ride: true, dyBack: 0.05, dyFront: 0.019, scaleXZ: 1.06 } }],
  rhosyn: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, ride: true, dyBack: 0.05, dyFront: 0.019, scaleXZ: 1.06 } }],
  pernille: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  dulcie: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  morag: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  greta: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  nerys: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, rings: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  marisol: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, rings: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  // hair batch D (same rules as C; shells 4.9-5.0 cm high): ponytails ride (tails), circlets on the brow, hats seated
  ilsabet: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  zephyrine: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, rings: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  thessaly: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  tilly: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  ember: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  hilde: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  // mira: left out of batch D - remodel wave 1 (#113) replaces her model, and the new one's hair already covers her head
  briar: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, rings: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  elowen: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, ride: true, dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
  tamsin: [{ dropFringe: { rel: true } }, { hairDown: { rel: true, tails: true, shellAboveOffset: 0.0, hangBelow: 0.08, ride: "hat", dyBack: 0.047, dyFront: 0.018, scaleXZ: 1.06 } }],
};

const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
if (!FIXES[hero]) { console.error(`no fixes for ${hero}; heroes: ${Object.keys(FIXES).join(" ")}`); process.exit(1); }
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const root = doc.getRoot();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0"), I = prim.getIndices();
const nv = P.getCount(), ej = [0, 0, 0, 0], ew = [0, 0, 0, 0], el = [0, 0, 0];
const dom = new Int32Array(nv);
for (let i = 0; i < nv; i++) { J.getElement(i, ej); W.getElement(i, ew); let k = 0; for (let q = 1; q < 4; q++) if (ew[q] > ew[k]) k = q; dom[i] = ej[k]; }

// the scalp's frame (rel ops: hair-shell batches, owner 2026-12-04): the largest welded island of triangles wholly on Head,
// its top height and its front/back depth, so one set of offsets fits heroes of any height
function scalpFrame() {
  const hb = jn.indexOf("Head"), idx = I.getArray(), nt = idx.length / 3, p = [0, 0, 0];
  const key = (i) => { P.getElement(i, p); return `${Math.round(p[0] * 1e4)},${Math.round(p[1] * 1e4)},${Math.round(p[2] * 1e4)}`; };
  const kid = new Map(), K = new Int32Array(nv); for (let i = 0; i < nv; i++) { const k = key(i); if (!kid.has(k)) kid.set(k, kid.size); K[i] = kid.get(k); }
  const par = Int32Array.from({ length: kid.size }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < nt; t++) { const a = find(K[idx[3 * t]]); par[find(K[idx[3 * t + 1]])] = a; par[find(K[idx[3 * t + 2]])] = a; }
  const cnt = new Map(); for (let t = 0; t < nt; t++) { const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]]; if (v.every((i) => dom[i] === hb)) { const c = find(K[v[0]]); cnt.set(c, (cnt.get(c) || 0) + 1); } }
  const sc = [...cnt].sort((a, b) => b[1] - a[1])[0][0];
  let top = -9, zmin = 9, zmax = -9;
  for (let i = 0; i < nv; i++) if (find(K[i]) === sc) { P.getElement(i, p); top = Math.max(top, p[1]); zmin = Math.min(zmin, p[2]); zmax = Math.max(zmax, p[2]); }
  return { top, zmin, zmax };
}
for (const op of FIXES[hero]) {
  if (op.dropFringe?.rel || op.hairDown?.rel) {
    // offsets from Morwenna's absolute values (scalp top 1.766, z -0.113 .. 0.112)
    const f = scalpFrame();
    if (op.dropFringe?.rel) Object.assign(op.dropFringe, { bone: "Head", y: [f.top - 0.166, f.top + 0.034], zMax: f.zmin + 0.153, open: 2, shellAbove: f.top - 0.016 });
    if (op.hairDown?.rel) Object.assign(op.hairDown, { shellAbove: f.top + (op.hairDown.shellAboveOffset ?? 0.034), crownMinY: f.top - 0.006, ...(op.hairDown.rings ? { ringMinY: f.top - 0.13, ringDyFront: 0 } : {}), top: f.top, ...(op.hairDown.ride === "hat" ? { rideMinY: f.top - 0.10 } : {}), zBack: f.zmin + 0.003, zFront: f.zmax - 0.012 });
    console.log(`${hero}: scalp top ${f.top.toFixed(3)} m, z ${f.zmin.toFixed(3)} .. ${f.zmax.toFixed(3)}`);
  }
  if (op.drop) {
    const b = jn.indexOf(op.drop.bone); if (b < 0) throw new Error(`no bone ${op.drop.bone}`);
    const idx = I.getArray(), keep = [];
    let dropped = 0;
    for (let t = 0; t < idx.length; t += 3) {
      if (dom[idx[t]] === b && dom[idx[t + 1]] === b && dom[idx[t + 2]] === b) { dropped++; continue; }
      keep.push(idx[t], idx[t + 1], idx[t + 2]);
    }
    I.setArray(new idx.constructor(keep));
    console.log(`${hero}: dropped ${dropped} triangles on ${op.drop.bone}`);
  }
  if (op.hairDown) {
    // the hair shell = the welded island with the most triangles above shellAbove that is not the scalp (the largest Head
    // island), the crown = Head islands entirely above crownMinY; every vertex of them moves down by dy(z), linear from dyBack
    // at zBack to dyFront at zFront, and is scaled in x/z by scaleXZ about the head axis. Weights and indices are unchanged.
    const o = op.hairDown, hb = jn.indexOf("Head"), idx = I.getArray(), nt = idx.length / 3;
    const pos = (i) => { P.getElement(i, el); return [el[0], el[1], el[2]]; };
    const key = (i) => { const p = pos(i); return `${Math.round(p[0] * 1e4)},${Math.round(p[1] * 1e4)},${Math.round(p[2] * 1e4)}`; };
    const kid = new Map(), K = new Int32Array(nv); for (let i = 0; i < nv; i++) { const k = key(i); if (!kid.has(k)) kid.set(k, kid.size); K[i] = kid.get(k); }
    const par = Int32Array.from({ length: kid.size }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
    for (let t = 0; t < nt; t++) { const a = find(K[idx[3 * t]]); par[find(K[idx[3 * t + 1]])] = a; par[find(K[idx[3 * t + 2]])] = a; }
    const headTris = new Map(), above = new Map(), verts = new Map();
    for (let t = 0; t < nt; t++) {
      const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]], c = find(K[v[0]]);
      if (!v.every((i) => dom[i] === hb)) continue;
      headTris.set(c, (headTris.get(c) || 0) + 1);
      if (v.reduce((a, i) => a + pos(i)[1], 0) / 3 > o.shellAbove) above.set(c, (above.get(c) || 0) + 1);
      if (!verts.has(c)) verts.set(c, new Set()); for (const i of v) verts.get(c).add(i);
    }
    const scalp = [...headTris].sort((a, b) => b[1] - a[1])[0][0];
    // the hair also hangs down past the scalp top (a halo or crown floating above the head does not)
    let stop = -9; for (const i of verts.get(scalp)) stop = Math.max(stop, pos(i)[1]);
    const hangs = (c) => [...verts.get(c)].some((i) => pos(i)[1] < stop - (o.hangBelow ?? 0.03));   // hangBelow 0.08 under a helmet: the helmet dips 4-5 cm, the hair 10
    // under a hat (hangBelow set) the hair also fits inside the scalp's footprint (a plume trails 26 cm back, Ottavia)
    let sb = [9, 9, -9, -9]; for (const i of verts.get(scalp)) { const p = pos(i); sb = [Math.min(sb[0], p[0]), Math.min(sb[1], p[2]), Math.max(sb[2], p[0]), Math.max(sb[3], p[2])]; }
    const fits = (c) => o.hangBelow === undefined || [...verts.get(c)].every((i) => { const p = pos(i); return p[0] > sb[0] - 0.02 && p[0] < sb[2] + 0.02 && p[2] > sb[1] - 0.03 && p[2] < sb[3] + 0.03; });
    const cand = [...above].filter(([c]) => c !== scalp && fits(c)).sort((a, b) => b[1] - a[1]);
    const shell = (cand.find(([c]) => hangs(c)) || cand[0])[0];
    const move = [shell];
    let cx = 0, cz = 0, n = 0; for (const i of verts.get(scalp)) { const p = pos(i); cx += p[0]; cz += p[2]; n++; } cx /= n; cz /= n;
    // a circlet or headband seated on the hair goes all the way round the head axis (both sides in x and in z) above
    // ringMinY: it rides down with the hair, or it floats where the hair used to be (batch A sheet, Lyra/Selene/Isla)
    const rings = (vs) => { if (o.ringMinY === undefined) return false; let x0 = 9, x1 = -9, z0 = 9, z1 = -9;
      for (const i of vs) { const p = pos(i); if (p[1] < o.ringMinY) return false; x0 = Math.min(x0, p[0]); x1 = Math.max(x1, p[0]); z0 = Math.min(z0, p[2]); z1 = Math.max(z1, p[2]); }
      return x0 < cx - 0.025 && x1 > cx + 0.025 && z0 < cz - 0.025 && z1 > cz + 0.025; };
    for (const [c, vs] of verts) if (!o.hangBelow && o.crown !== false && c !== scalp && c !== shell && ([...vs].every((i) => pos(i)[1] > o.crownMinY) || rings(vs))) move.push(c);
    // the stars and gems set on a circlet: islands inside the moved circlet's box (1 cm margin) ride with it
    if (o.tails) {
      // a ponytail or tail of hair is its own island touching the shell behind the head (Marisol, Nerys, Pernille): it is hair,
      // it moves with the shell (left behind, the hair slid down under it and Marisol's beads passed behind its root)
      const cell = (p) => p.map((v) => Math.floor(v / 0.006)).join(","), grid = new Set();
      for (const i of verts.get(shell)) { const p = pos(i); for (const dx of [-1, 0, 1]) for (const dy of [-1, 0, 1]) for (const dz of [-1, 0, 1]) grid.add(cell([p[0] + dx * 0.006, p[1] + dy * 0.006, p[2] + dz * 0.006])); }
      for (const [c, vs] of verts) {
        if (c === scalp || move.includes(c) || vs.size < 100) continue;   // beads are ~65 vertices
        let z = 0, hi = -9; for (const i of vs) { z += pos(i)[2]; hi = Math.max(hi, pos(i)[1]); } z /= vs.size;
        if (z < cz - 0.02 && hi < o.top &&   // a hat or kerchief reaches over the scalp top, a tail hangs below it
            [...vs].some((i) => grid.has(cell(pos(i))))) { move.push(c); console.log(`${hero}: hair tail (${vs.size} vertices) moves with the shell`); }
      }
    }
    const ringSet = new Set(move.slice(1).filter((c) => rings(verts.get(c))));
    if (o.ringMinY !== undefined) {
      // a bead circlet (Marisol): ~40 small separate beads on a ring round the head axis near the hairline; they move as one
      // circlet, or the beads above the scalp top move and the rest stay, breaking the ring
      const beads = [...verts].filter(([c, vs]) => c !== scalp && c !== shell && vs.size <= 120 && (() => { let x = 0, y = 0, z = 0, lo = 9; for (const i of vs) { const p = pos(i); x += p[0]; y += p[1]; z += p[2]; lo = Math.min(lo, p[1]); } x /= vs.size; y /= vs.size; z /= vs.size; const r = Math.hypot(x - cx, z - cz); return lo > o.ringMinY && y > o.top - 0.05 && r > 0.035 && r < 0.14; })()).map(([c]) => c);
      const sectors = new Set(beads.map((c) => { const p = pos([...verts.get(c)][0]); return Math.floor(((Math.atan2(p[2] - cz, p[0] - cx) / (2 * Math.PI) + 1) % 1) * 12); }));
      if (beads.length >= 12 && sectors.size >= 10) { for (const c of beads) { if (!move.includes(c)) move.push(c); ringSet.add(c); } console.log(`${hero}: bead circlet of ${beads.length} beads moves as one`); }
    }
    for (const r of [...ringSet]) {
      const bb = [9, 9, 9, -9, -9, -9]; for (const i of verts.get(r)) { const p = pos(i); for (let k = 0; k < 3; k++) { bb[k] = Math.min(bb[k], p[k] - 0.01); bb[k + 3] = Math.max(bb[k + 3], p[k] + 0.01); } }
      for (const [c, vs] of verts) if (!move.includes(c) && c !== scalp && [...vs].every((i) => { const p = pos(i); return p.every((v, k) => v >= bb[k] && v <= bb[k + 3]); })) { move.push(c); ringSet.add(c); }
    }
    let moved = 0;
    // a circlet keeps its front on the brow (ringDyFront, 0: moved 2.5 cm down there it sank into Lyra's forehead) and tilts
    // back with the hair
    for (const c of move) for (const i of verts.get(c)) {
      const f1 = ringSet.has(c) ? (o.ringDyFront ?? o.dyFront) : o.dyFront;
      const p = pos(i), t = Math.min(1, Math.max(0, (p[2] - o.zBack) / (o.zFront - o.zBack))), dy = o.dyBack + (f1 - o.dyBack) * t;
      P.setElement(i, [cx + (p[0] - cx) * o.scaleXZ, p[1] - dy, cz + (p[2] - cz) * o.scaleXZ]); moved++;
    }
    if (ringSet.size) {
      // then the circlet sits ON the head: per 5-degree sector round the head axis, the ring moves out by its deepest
      // vertex's shortfall below the skin (the fringe hangs in front of it by design, the back hair moved with it) (+4 mm), smoothed over the next sectors, so the tube keeps its shape
      // and follows the brow (moved down it sank into the forehead, Lyra/Selene/Isla close-ups); its gems use their sector
      const NA = 72, ang = (p) => Math.floor(((Math.atan2(p[2] - cz, p[0] - cx) / (2 * Math.PI) + 1) % 1) * NA) % NA, rad = (p) => Math.hypot(p[0] - cx, p[2] - cz);
      const body = new Map(); // "sector,cm" -> max radius
      for (const c of [scalp]) for (const i of verts.get(c)) { const p = pos(i), k = ang(p) + "," + Math.floor(p[1] * 100); body.set(k, Math.max(body.get(k) || 0, rad(p))); }
      const need = (p) => { let m = 0; const a0 = ang(p), h0 = Math.floor(p[1] * 100); for (let da = -1; da <= 1; da++) for (let dh = -1; dh <= 1; dh++) m = Math.max(m, body.get(((a0 + da + NA) % NA) + "," + (h0 + dh)) || 0); return m + 0.004; };
      const def = new Float64Array(NA);
      for (const c of ringSet) for (const i of verts.get(c)) { const p = pos(i); def[ang(p)] = Math.max(def[ang(p)], need(p) - rad(p)); }
      const sm = def.map((_, k) => Math.max(def[k], 0.5 * def[(k + 1) % NA], 0.5 * def[(k + NA - 1) % NA]));
      let mx = 0; for (const c of ringSet) for (const i of verts.get(c)) { const p = pos(i), d = sm[ang(p)]; if (d <= 0) continue; const r = rad(p); mx = Math.max(mx, d);
        P.setElement(i, [cx + (p[0] - cx) * (r + d) / r, p[1], cz + (p[2] - cz) * (r + d) / r]); }
      console.log(`${hero}: circlet moved out onto the head by up to ${(mx * 100).toFixed(1)} cm`);
    }
    if (o.ride) {
      // owner 2026-12-04 (batch B review): "if there are objects above the head ... the hair needed to move down than so
      // should the objects equally move down". Every Head piece reaching above the scalp top whose lowest point is above
      // rideMinY (horns rooted in the head start lower and stay; a hat with its plume reaches down to top - 0.10), plus the
      // pieces inside its box (bands, beads), moves down as one rigid piece by the hair's own drop at its centre, then is
      // lifted back in 2 mm steps while any vertex sits inside the skin (per 5-degree sector and 1 cm height of the scalp).
      const minY = o.rideMinY ?? (o.top - 0.01), done = new Set(move);
      const NA = 72, ang = (p) => Math.floor(((Math.atan2(p[2] - cz, p[0] - cx) / (2 * Math.PI) + 1) % 1) * NA) % NA, rad = (p) => Math.hypot(p[0] - cx, p[2] - cz);
      const skin = new Map(); for (const i of verts.get(scalp)) { const p = pos(i), k = ang(p) + "," + Math.floor(p[1] * 100); skin.set(k, Math.max(skin.get(k) || 0, rad(p))); }
      const inside = (p) => { const r = skin.get(ang(p) + "," + Math.floor(p[1] * 100)); return r !== undefined && rad(p) < r - 0.002; };
      const box = (c) => { const b = [9, 9, 9, -9, -9, -9]; for (const i of verts.get(c)) { const p = pos(i); for (let k = 0; k < 3; k++) { b[k] = Math.min(b[k], p[k]); b[k + 3] = Math.max(b[k + 3], p[k]); } } return b; };
      const lead = [...verts.keys()].filter((c) => !done.has(c) && c !== scalp && (() => { const b = box(c); return b[4] > o.top && b[1] > minY; })());
      // an assembly (a halo with its antlers and beads, a helmet with its plume) moves as one: lead pieces whose boxes touch
      // (1 cm) join one group, the group's box takes in what sits inside it
      const near = (p, q) => [0, 1, 2].every((k) => p[k] <= q[k + 3] + 0.01 && q[k] <= p[k + 3] + 0.01);
      const groups = []; for (const c of lead) { const bc = box(c), hit = groups.filter((g) => g.some((d) => near(box(d), bc))); const m = [c, ...hit.flat()]; for (const h of hit) groups.splice(groups.indexOf(h), 1); groups.push(m); }
      const gbox = (g) => g.map(box).reduce((p, q) => [Math.min(p[0], q[0]), Math.min(p[1], q[1]), Math.min(p[2], q[2]), Math.max(p[3], q[3]), Math.max(p[4], q[4]), Math.max(p[5], q[5])]);
      for (const g of groups) { const b = gbox(g); for (const c of verts.keys()) if (!done.has(c) && c !== scalp && !lead.includes(c) && !groups.some((h) => h.includes(c))) { const q = box(c); if (q[0] >= b[0] - 0.02 && q[1] >= b[1] - 0.02 && q[2] >= b[2] - 0.02 && q[3] <= b[3] + 0.02 && q[4] <= b[4] + 0.02 && q[5] <= b[5] + 0.02) g.push(c); } }
      for (const g of groups) {
        const b = gbox(g), zc = (b[2] + b[5]) / 2, t = Math.min(1, Math.max(0, (zc - o.zBack) / (o.zFront - o.zBack)));
        let dy = o.dyBack + (o.dyFront - o.dyBack) * t; const want = dy;
        const vs = g.flatMap((c) => [...verts.get(c)]), P0 = vs.map((i) => pos(i));
        while (dy > 0 && P0.some((p) => inside([p[0], p[1] - dy, p[2]]))) dy -= 0.002;
        dy = Math.max(0, dy); vs.forEach((i, k) => P.setElement(i, [P0[k][0], P0[k][1] - dy, P0[k][2]]));
        for (const c of g) done.add(c);
        console.log(`${hero}: head piece (${vs.length} vertices, top ${b[4].toFixed(3)} m) moved down ${(dy * 100).toFixed(1)} cm (hair drop there ${(want * 100).toFixed(1)} cm)`);
      }
    }
    console.log(`${hero}: hair shell + ${move.length - 1} crown pieces moved down (${o.dyBack} m at the back to ${o.dyFront} m at the front, x/z x${o.scaleXZ}): ${moved} vertices`);
  }
  if (op.dropFringe) {
    // triangles on `bone` (all three corners) whose centre is in the y band and behind zMax, with at least `open` edges that no
    // other triangle shares (by welded position): the teeth of a strand card. The hair shell (the welded island with the most
    // triangles above shellAbove) keeps its own edge.
    const o = op.dropFringe, b = jn.indexOf(o.bone), idx = I.getArray(), nt = idx.length / 3;
    const pos = (i) => { P.getElement(i, el); return [el[0], el[1], el[2]]; };
    const key = (i) => { const p = pos(i); return `${Math.round(p[0] * 1e4)},${Math.round(p[1] * 1e4)},${Math.round(p[2] * 1e4)}`; };
    const kid = new Map(), K = new Int32Array(nv); for (let i = 0; i < nv; i++) { const k = key(i); if (!kid.has(k)) kid.set(k, kid.size); K[i] = kid.get(k); }
    const par = Int32Array.from({ length: kid.size }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
    for (let t = 0; t < nt; t++) { const a = find(K[idx[3 * t]]); par[find(K[idx[3 * t + 1]])] = a; par[find(K[idx[3 * t + 2]])] = a; }
    const above = new Map();
    for (let t = 0; t < nt; t++) { const y = (pos(idx[3 * t])[1] + pos(idx[3 * t + 1])[1] + pos(idx[3 * t + 2])[1]) / 3; if (y > o.shellAbove) { const c = find(K[idx[3 * t]]); above.set(c, (above.get(c) || 0) + 1); } }
    const shell = [...above].sort((x, y) => y[1] - x[1])[0]?.[0];
    const ek = (a, c) => (a < c ? a + "_" + c : c + "_" + a), ec = new Map();
    for (let t = 0; t < nt; t++) for (let q = 0; q < 3; q++) { const e = ek(K[idx[3 * t + q]], K[idx[3 * t + (q + 1) % 3]]); ec.set(e, (ec.get(e) || 0) + 1); }
    const keep = []; let dropped = 0;
    for (let t = 0; t < nt; t++) {
      const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]], c = [0, 1, 2].map((a) => (pos(v[0])[a] + pos(v[1])[a] + pos(v[2])[a]) / 3);
      const open = [0, 1, 2].filter((q) => ec.get(ek(K[v[q]], K[v[(q + 1) % 3]])) === 1).length;
      if (v.every((i) => dom[i] === b) && c[1] > o.y[0] && c[1] < o.y[1] && c[2] < o.zMax && open >= o.open && find(K[v[0]]) !== shell) { dropped++; continue; }
      keep.push(...v);
    }
    I.setArray(new idx.constructor(keep));
    console.log(`${hero}: dropped ${dropped} strand-card teeth on ${o.bone} (${o.open}+ open edges, y ${o.y.join("-")})`);
  }
  if (op.dropCross || op.dropHang) {
    // dropCross: triangles with one corner dominated by an `a` bone and another by a `b` bone (a web from an arm to a leg:
    // it stretches across the body in every move). dropHang: triangles whose three corners are dominated by `bones` and lie
    // below `belowY` (cloth cards hanging under a sleeve on the arm bones swing out with the arm). Vertices stay (unused),
    // so vertex-index tools (face_lock.json, i3d_refit selections) still fit.
    const pre = (list) => new Set(jn.map((n, i) => (list.some((p) => n.startsWith(p)) ? i : -1)).filter((i) => i >= 0));
    const idx = I.getArray(), keep = []; let dropped = 0;
    const A = op.dropCross && pre(op.dropCross.a), B = op.dropCross && pre(op.dropCross.b), H = op.dropHang && pre(op.dropHang.bones);
    for (let t = 0; t < idx.length; t += 3) {
      const v = [idx[t], idx[t + 1], idx[t + 2]];
      let drop = false;
      if (A) drop = v.some((i) => A.has(dom[i])) && v.some((i) => B.has(dom[i]));
      if (H && !drop) drop = v.every((i) => { P.getElement(i, el); return H.has(dom[i]) && el[1] < op.dropHang.belowY; });
      if (drop) { dropped++; continue; }
      keep.push(...v);
    }
    I.setArray(new idx.constructor(keep));
    console.log(`${hero}: dropped ${dropped} triangles (${op.dropCross ? "arm-to-leg webs" : `hanging below ${op.dropHang.belowY} m on the arm`})`);
  }
  if (op.rigid || op.dropNear || op.dropSmall) {
    // welded components of the main primitive, largest = the body (never touched)
    const pos = new Float32Array(nv * 3); for (let i = 0; i < nv; i++) { P.getElement(i, el); pos.set(el, i * 3); }
    const idx = I.getArray(), key = new Map(), rep = new Int32Array(nv);
    for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
    const par = Int32Array.from({ length: nv }, (_, i) => i);
    const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
    for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]), c = find(rep[idx[t + 1]]), d = find(rep[idx[t + 2]]); par[c] = a; par[find(d)] = a; }
    const comp = new Map(); for (let t = 0; t < idx.length; t++) { const v = idx[t], r = find(rep[v]); if (!comp.has(r)) comp.set(r, new Set()); comp.get(r).add(v); }
    const pieces = [...comp.values()].map((s) => [...s]).sort((a, b) => b.length - a.length).slice(1);
    if (op.rigid) {
      // each loose piece mostly on one of `bones` goes 100% to that bone (stone fists, a rock club: blended weights stretch them)
      const want = new Set(op.rigid.bones.map((b) => jn.indexOf(b)));
      let n = 0;
      for (const p of pieces) {
        const cnt = new Map(); for (const i of p) cnt.set(dom[i], (cnt.get(dom[i]) || 0) + 1);
        const [b, c] = [...cnt].sort((x, y) => y[1] - x[1])[0];
        if (!want.has(b) || c < 0.6 * p.length) continue;
        for (const i of p) { J.setElement(i, [b, 0, 0, 0]); W.setElement(i, [1, 0, 0, 0]); }
        n++; console.log(`${hero}: piece of ${p.length} vertices rigid on ${jn[b]}`);
      }
      if (!n) console.log(`${hero}: no piece made rigid`);
    }
    if (op.dropSmall) {
      // every loose piece of at most `max` vertices that is not on a hand or forearm (held props stay): torn fragments the
      // rig's tear step left on a bone that does not carry them, so they drift off the body in motion (L065)
      const keepRe = /^(hand|lowerarm)_|^(index|middle|ring|pinky|thumb)_/;
      const drop = new Set(); let np = 0;
      for (const p of pieces) {
        if (p.length > op.dropSmall.max) continue;
        const cnt = new Map(); for (const i of p) cnt.set(dom[i], (cnt.get(dom[i]) || 0) + 1);
        const b = [...cnt].sort((x, y) => y[1] - x[1])[0][0];
        if (keepRe.test(jn[b])) continue;
        for (const i of p) drop.add(i); np++;
      }
      const keep = []; let dropped = 0;
      for (let t = 0; t < idx.length; t += 3) { if (drop.has(idx[t]) && drop.has(idx[t + 1]) && drop.has(idx[t + 2])) { dropped++; continue; } keep.push(idx[t], idx[t + 1], idx[t + 2]); }
      I.setArray(new idx.constructor(keep));
      console.log(`${hero}: dropped ${np} loose pieces of at most ${op.dropSmall.max} vertices (${dropped} triangles)`);
    }
    if (op.dropNear) {
      // the loose piece whose centre is nearest `at` (within 5 cm): a fragment the rig's tear step left behind (L065)
      let best = 0.05, bp = null;
      for (const p of pieces) { const c = [0, 0, 0]; for (const i of p) for (let a = 0; a < 3; a++) c[a] += pos[i * 3 + a] / p.length;
        const d = Math.hypot(c[0] - op.dropNear.at[0], c[1] - op.dropNear.at[1], c[2] - op.dropNear.at[2]); if (d < best) { best = d; bp = p; } }
      if (!bp) { console.log(`${hero}: no piece near [${op.dropNear.at}] (already dropped)`); continue; }
      const s = new Set(bp), keep = []; let dropped = 0;
      for (let t = 0; t < idx.length; t += 3) { if (s.has(idx[t]) && s.has(idx[t + 1]) && s.has(idx[t + 2])) { dropped++; continue; } keep.push(idx[t], idx[t + 1], idx[t + 2]); }
      I.setArray(new idx.constructor(keep));
      console.log(`${hero}: dropped the piece near [${op.dropNear.at}] (${bp.length} vertices, ${dropped} triangles)`);
    }
  }
  if (op.seat) {
    // the piece: welded component whose centre is within 3 cm of `near`
    const pos = new Float32Array(nv * 3); for (let i = 0; i < nv; i++) { P.getElement(i, el); pos.set(el, i * 3); }
    const idx = I.getArray(), key = new Map(), rep = new Int32Array(nv);
    for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
    const par = Int32Array.from({ length: nv }, (_, i) => i);
    const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
    for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]), c = find(rep[idx[t + 1]]), d = find(rep[idx[t + 2]]); par[c] = a; par[find(d)] = a; }
    const comp = new Map(); for (let i = 0; i < nv; i++) { const r = find(rep[i]); if (!comp.has(r)) comp.set(r, []); comp.get(r).push(i); }
    let piece = null, best = 0.03;
    for (const vs of comp.values()) { if (vs.length > 2000) continue; const c = [0, 0, 0]; for (const i of vs) for (let a = 0; a < 3; a++) c[a] += pos[i * 3 + a] / vs.length;
      const d = Math.hypot(c[0] - op.seat.near[0], c[1] - op.seat.near[1], c[2] - op.seat.near[2]); if (d < best) { best = d; piece = vs; } }
    if (!piece) throw new Error(`${hero}: no piece near ${op.seat.near}`);
    const inPiece = new Set(piece), mv = op.seat.move;
    // weights of the nearest vertex outside the piece (measured after the move)
    let nbest = 1e9, nidx = -1; const c = [0, 0, 0]; for (const i of piece) for (let a = 0; a < 3; a++) c[a] += (pos[i * 3 + a] + mv[a]) / piece.length;
    for (let i = 0; i < nv; i++) { if (inPiece.has(i)) continue; const d = Math.hypot(pos[i * 3] - c[0], pos[i * 3 + 1] - c[1], pos[i * 3 + 2] - c[2]); if (d < nbest) { nbest = d; nidx = i; } }
    J.getElement(nidx, ej); W.getElement(nidx, ew); const jj = ej.slice(), ww = ew.slice();
    for (const i of piece) { P.getElement(i, el); P.setElement(i, [el[0] + mv[0], el[1] + mv[1], el[2] + mv[2]]); J.setElement(i, jj); W.setElement(i, ww); }
    console.log(`${hero}: seated ${piece.length} vertices by [${mv.join(", ")}] m, weights of vertex ${nidx} (${(nbest * 100).toFixed(1)} cm from the piece centre)`);
  }
}
await io.write(dst, doc);
console.log(`wrote ${dst}`);
