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
  vex: [{ dropNear: { at: [-0.551, 1.082, 0.101] } }],
  // torn fragments that drift off the body as chips in Run, Hit_Kneel, Walk and the falls; held props stay
  morvoren: [{ dropSmall: { max: 160 } }],
  kharra: [{ dropSmall: { max: 360 } }],
  // a 2 cm pendant 2.4 cm in front of his shirt (bands reviewer, real build 47595434768: "a dark button floating beside his
  // chest"): back onto the shirt, a few mm into it, following the chest
  bastian: [{ seat: { near: [0.0, 1.396, 0.141], move: [0, 0, -0.032] } }],
  // owner 2026-12-04 (after the hair cap): the kit hair's sawtooth strand cards poke out pale under the hair shell at the back
  // and sides; the teeth are the Head triangles in the band with two open edges, outside the shell island (hair_cap.mjs first)
  morwenna: [{ dropFringe: { bone: "Head", y: [1.6, 1.8], zMax: 0.04, open: 2, shellAbove: 1.75 } },
    // owner 2026-12-04: "the floating hair model ... lines up like a puzzle ... just move the 3d hair down": the hair shell sat
    // high (bald scalp under it); moved down onto the natural hairline, tilted (more at the back, less at the front), with the
    // crown that sits on it
    { hairDown: { shellAbove: 1.8, crownMinY: 1.76, dyBack: 0.065, dyFront: 0.025, zBack: -0.11, zFront: 0.1, scaleXZ: 1.06 } }],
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

for (const op of FIXES[hero]) {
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
    const shell = [...above].filter(([c]) => c !== scalp).sort((a, b) => b[1] - a[1])[0][0];
    const move = [shell];
    for (const [c, vs] of verts) if (c !== scalp && c !== shell && [...vs].every((i) => pos(i)[1] > o.crownMinY)) move.push(c);
    let cx = 0, cz = 0, n = 0; for (const i of verts.get(scalp)) { const p = pos(i); cx += p[0]; cz += p[2]; n++; } cx /= n; cz /= n;
    let moved = 0;
    for (const c of move) for (const i of verts.get(c)) {
      const p = pos(i), t = Math.min(1, Math.max(0, (p[2] - o.zBack) / (o.zFront - o.zBack))), dy = o.dyBack + (o.dyFront - o.dyBack) * t;
      P.setElement(i, [cx + (p[0] - cx) * o.scaleXZ, p[1] - dy, cz + (p[2] - cz) * o.scaleXZ]); moved++;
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
      if (!bp) throw new Error(`${hero}: no piece near ${op.dropNear.at}`);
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
