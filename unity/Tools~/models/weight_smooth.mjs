// Smooth skin weights in a region of a shipped HD GLB (character TD, 2026-12-04): each selected vertex's weights are
// averaged with its welded mesh neighbours' `iters` times, the mix fading to 0 over `fade` metres inside the box edge.
// For gowns and hems whose weights jump between the pelvis and one thigh from vertex to vertex: the jump stretches
// a strip of the hem into a long point when the thighs turn (Kaelith lying in Death01, run 47271299069). Smoothing
// keeps each vertex's bones (no new bone is brought in from outside the region) and never touches vertices that carry
// any weight of an `exclude` bone (the legs inside a gown: they are their own surface).
// Optional `drop`: bone names whose share is removed first (scaled by the same fade; the vertex's other bones take it),
// for skin bone heat gave to a bone far away (Holt's left back flank on clavicle_l and thigh_l: it stretched into a strip
// up to the raised arm in Sword_Attack, run 47364382958).
// Per hero in weight_smooth.json: [{ "box": {x:[a,b], y:[a,b], z:[a,b]}, "iters": N, "fade": m, "exclude": ["calf", ...], "drop": ["clavicle_l"] }]
// Optional `detach` (gear physics, Vorgrim 2026-12-11): a chain prefix such as "sb_30". Vertices farther than `tube` metres
// from the chain's bind centre line (extended `tip` metres past its last joint; fading in over `band` metres) lose every weight on the chain's bones to the
// spine bone nearest in height (pelvis, spine_01..03), and the smoothing never brings a chain bone back. For a cloak that
// bone heat tied to the tail (Vorgrim's cloak hung on tail_01 and tail_06: it tore into flat boards when the Roll swung
// the tail root and the tail spring moved the tip, run 48857615682).
// Optional `also` with `detach`: bone-name prefixes (e.g. spine_02, spine_03, clavicle); a chain vertex that carries any of them is
// cloth, not the chain, and leaves the chain wherever it is (the cloak over Vorgrim's tail root, 2026-12-11).
// Optional `limbs: true` (an op of its own, whole mesh unless boxed): each vertex keeps only the bones of its own limb chain and
// the trunk (pelvis, spine, neck, head): a vertex led by an arm, leg or spring chain loses the other limbs' weights; a vertex led
// by the trunk keeps only the roots (clavicle/upperarm, thigh, chain joints 0-1) of its strongest limb. Legs keep the other thigh
// (the crotch). The changed vertices are then smoothed `iters` times among their own allowed bones (soft joints). For bone
// heat that tied a hip to the hand and a hand to the thigh (Vorgrim's roll, run 48879182400). `limbs: "arms"` touches only the
// arm <-> leg cross weights: a vertex with both loses the weaker side, faded by how one-sided it is (none at 50/50, all once one
// side leads by `lead` = 0.5 of the two), so the change is smooth over the mesh; everything else is left alone. The full mode
// made Vorgrim's run and kneel worse (his cloak hem and crotch need their leg mix); a hard cut by the larger weight or by bind
// distance split the hand-thigh blend of his held sword into a rod and tore the mesh at the cut line.
// Optional `rigid: "thigh_r"` (an op of its own, inside `box`): every texture chart (triangles joined where position and uv both
// match) wholly inside the box whose mean arm share (forearm, hand, fingers) is at least `minArm` (0.15) and leg share at least
// `minLeg` (0.4) is bound 100% to that bone; `rigid: "noarm"` instead only takes the arm bones off it (its leg and trunk blend stays:
// bound to one bone, Vorgrim's hip pieces tore from the leg armour they are welded to). For pieces hung at the hip that bone heat shared with the resting hand (Vorgrim's
// right-hip pieces stretched into pale slivers when the hand swung away in the attack, and by his head when he lay dead).
// Optional `hang: "hand_r"` with `from: "sb_30_0"` (an op of its own, put it first; `len` 0.4 m, `clip` Sword_Idle, `u` 0): a weapon strip bone heat
// stretched from the fist to the body (rest triangles longer than `len` joining the two bones) hangs from the fist as it does in that clip,
// its `from` corners moved there and 100% on `hang` (Talvo's sabre, L247).
// Optional `only: "sb_30"` (an op of its own): smooth the chain's own vertices (all weight on the chain) among themselves, so
// the segments blend instead of stepping at each joint.
// Optional `respine: "pelvis"` (an op of its own; `below` 0.95 m, `band` 0.25 m, `iters`): upper-spine weight on vertices low on the body
// goes to that bone (Vorgrim's cloak at hip height on spine_03 beside the tail root: a 59 cm strip even standing, L245).
// Optional `skip: true` or `skip: ["ball_", ...]` (an op of its own): weights on bones more than `hops` (1) skeleton hops from the
// vertex's leading bone fade out by how far they trail it (as `limbs: "arms"`); trunk-trunk pairs and the two thighs are kept; a
// list limits it to those bones; `iters` then blends the changed vertices among their remaining bones (Vorgrim's shin on the toe, L245).
// (glTF metres: +x = the hero's left, +y up, +z front; `exclude` entries match bone-name prefixes).
// Usage: node weight_smooth.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<HERO>_HD.glb in place)
// Not idempotent: run it once per hero on the committed GLB (a second run smooths further).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const SPEC = JSON.parse(fs.readFileSync(path.join(HERE, "weight_smooth.json"), "utf8"));
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);

function mul4(a, b) { const o = new Float64Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) { let v = 0; for (let k = 0; k < 4; k++) v += a[k * 4 + r] * b[c * 4 + k]; o[c * 4 + r] = v; } return o; }
function inv4(m) {   // affine, column-major
  const a = m[0], b = m[4], c = m[8], d = m[1], e = m[5], f = m[9], g = m[2], h = m[6], k = m[10];
  const A = e * k - f * h, B = -(d * k - f * g), C = d * h - e * g, det = a * A + b * B + c * C;
  const r = [A / det, B / det, C / det, -(b * k - c * h) / det, (a * k - c * g) / det, -(a * h - b * g) / det, (b * f - c * e) / det, -(a * f - c * d) / det, (a * e - b * d) / det];
  const o = new Float64Array(16); o[0] = r[0]; o[1] = r[1]; o[2] = r[2]; o[4] = r[3]; o[5] = r[4]; o[6] = r[5]; o[8] = r[6]; o[9] = r[7]; o[10] = r[8]; o[15] = 1;
  const t = [m[12], m[13], m[14]]; o[12] = -(o[0] * t[0] + o[4] * t[1] + o[8] * t[2]); o[13] = -(o[1] * t[0] + o[5] * t[1] + o[9] * t[2]); o[14] = -(o[2] * t[0] + o[6] * t[1] + o[10] * t[2]);
  return o;
}
async function smooth(hero, inp, out) {
  const ops = SPEC[hero];
  if (!ops) throw new Error(`no weight_smooth.json entry for ${hero}`);
  const doc = await io.read(inp);
  const root = doc.getRoot();
  const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const skin = root.listSkins()[0], jn = skin.listJoints().map((n) => n.getName());
  // joint bind positions in mesh space: the translation of each inverse bind matrix's inverse
  const ibm = skin.getInverseBindMatrices().getArray(), jpos = jn.map((_, j) => bindPos(ibm.subarray(j * 16, j * 16 + 16)));
  const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
  const nv = P.getCount(), pos = new Float32Array(nv * 3), e3 = [0, 0, 0], e4 = [0, 0, 0, 0], f4 = [0, 0, 0, 0];
  for (let i = 0; i < nv; i++) { P.getElement(i, e3); pos.set(e3, i * 3); }
  // weights per vertex as maps; welded representative per position (an image-to-3D soup splits every corner)
  const wt = [];
  for (let i = 0; i < nv; i++) {
    J.getElement(i, e4); W.getElement(i, f4); const m = new Map();
    for (let k = 0; k < 4; k++) if (f4[k] > 0) m.set(e4[k], (m.get(e4[k]) || 0) + f4[k]);
    let s = 0; for (const v of m.values()) s += v; for (const [k, v] of m) m.set(k, v / (s || 1)); wt.push(m);
  }
  const km = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, i); rep[i] = km.get(k); }
  const idx = prim.getIndices().getArray();
  const nb = new Map();
  const link = (a, b) => { if (a === b) return; if (!nb.has(a)) nb.set(a, new Set()); nb.get(a).add(b); };
  for (let t = 0; t < idx.length; t += 3) for (let e = 0; e < 3; e++) { const a = rep[idx[t + e]], b = rep[idx[t + (e + 1) % 3]]; link(a, b); link(b, a); }
  for (const op of ops) {
    if (op.hang) {
      // hang (Talvo's sabre strip, L247): triangles longer than `len` (0.4 m) at rest that join corners led by `hang` (hand_r) to
      // corners led by `from` (sb_30_0) are a weapon piece bone heat stretched from the fist to the body. The `from` corners move
      // to where they sit relative to the `hang` bone in `clip` at `u` (the idle: the hand down by the hip, the strip a dark blade
      // hanging from it) and go 100% on `hang`, so the blade keeps its idle shape in every pose instead of reaching for the tail.
      const hb = jn.indexOf(op.hang), fb = jn.indexOf(op.from), len = op.len ?? 0.4; if (hb < 0 || fb < 0) throw new Error(`hang: no bone ${op.hang} / ${op.from}`);
      const leadOf = (i) => [...wt[rep[i]]].sort((x, y) => y[1] - x[1])[0][0];
      const dd = (x, y) => Math.hypot(pos[x * 3] - pos[y * 3], pos[x * 3 + 1] - pos[y * 3 + 1], pos[x * 3 + 2] - pos[y * 3 + 2]);
      const move = new Set();
      for (let t = 0; t < idx.length; t += 3) {
        const c = [idx[t], idx[t + 1], idx[t + 2]];
        if (Math.max(dd(c[0], c[1]), dd(c[1], c[2]), dd(c[0], c[2])) < len) continue;
        if (!c.some((i) => leadOf(i) === hb)) continue;
        for (const i of c) if (leadOf(i) === fb) move.add(rep[i]);
      }
      const T = await import("./tear_check.mjs"), h = T.loadHero(inp);
      if (h.nv !== nv) throw new Error(`hang: ${inp} largest primitive has ${h.nv} vertices, not ${nv}`);
      const { pos: posed, world } = T.skin(h, op.clip || "Sword_Idle", op.u ?? 0);
      const hk = h.joints.findIndex((ji) => h.names[ji] === op.hang), S = mul4(world[h.joints[hk]], h.ibm.subarray(hk * 16, hk * 16 + 16)), Si = inv4(S);
      let n = 0;
      for (let i = 0; i < nv; i++) {
        if (!move.has(rep[i])) continue;
        const x = posed[i * 3], y = posed[i * 3 + 1], z = posed[i * 3 + 2];
        const q = [Si[0] * x + Si[4] * y + Si[8] * z + Si[12], Si[1] * x + Si[5] * y + Si[9] * z + Si[13], Si[2] * x + Si[6] * y + Si[10] * z + Si[14]];
        P.setElement(i, q); n++;
        wt[i] = new Map([[hb, 1]]);
      }
      for (const r of move) wt[r] = new Map([[hb, 1]]);
      for (let i = 0; i < nv; i++) if (move.has(rep[i])) { P.getElement(i, e3); pos.set(e3, i * 3); }
      console.log(`[weight_smooth] ${hero}: ${move.size} corners (${n} vertices) of the ${op.hang}-${op.from} strip hung from ${op.hang} as in ${op.clip || "Sword_Idle"}${op.note ? " (" + op.note + ")" : ""}`);
      continue;
    }
    const b = op.box || {}, fade = op.fade ?? 0.03, ex = (op.exclude || []).map((s) => s.toLowerCase());
    const exBone = new Set(jn.map((n, i) => (ex.some((p) => n.toLowerCase().startsWith(p)) ? i : -1)).filter((i) => i >= 0));
    const mix = new Map();
    for (let i = 0; i < nv; i++) {
      if (rep[i] !== i) continue;
      let m = 1;
      for (const [a, k] of [[0, "x"], [1, "y"], [2, "z"]]) {
        if (!b[k]) continue; const v = pos[i * 3 + a];
        if (v < b[k][0] || v > b[k][1]) { m = 0; break; }
        m = Math.min(m, Math.min(1, (v - b[k][0]) / fade, (b[k][1] - v) / fade));
      }
      if (m <= 0) continue;
      if ([...wt[i].keys()].some((j) => exBone.has(j))) continue;
      mix.set(i, m);
    }
    if (op.respine) {
      // respine: upper-spine weight (spine_01..03) on vertices low on the body goes to op.respine (pelvis), fully below
      // `below` - `band` metres and fading out up to `below`; then the changed vertices blend `iters` times among their bones.
      // For cloth bone heat hung on the chest far below it: Vorgrim's cloak at hip height on spine_03 (85%) beside the tail root on
      // sb_30_0 - chest and tail root pulled that seam into a 59 cm strip even standing (the roll-2 spike, L245).
      const to = jn.indexOf(op.respine); if (to < 0) throw new Error(`no bone ${op.respine}`);
      const up = new Set(jn.map((n, j) => (/^spine_0[1-9]/.test(n) ? j : -1)).filter((j) => j >= 0));
      const below = op.below ?? 0.95, band = op.band ?? 0.25; let changed = 0;
      for (const i of [...mix.keys()]) {
        const f = Math.min(1, Math.max(0, (below - pos[i * 3 + 1]) / band)) * mix.get(i);
        let share = 0; for (const [j, w] of wt[i]) if (up.has(j)) share += w * f;
        if (share <= 1e-4) { mix.delete(i); continue; }
        const r = new Map(); for (const [j, w] of wt[i]) r.set(j, up.has(j) ? w * (1 - f) : w); r.set(to, (r.get(to) || 0) + share); wt[i] = r; changed++;
      }
      for (let it = 0; it < (op.iters ?? 0); it++) {
        const next = new Map();
        for (const i of mix.keys()) { const acc = new Map(wt[i]); for (const q of nb.get(i) || []) for (const [j, w] of wt[q]) if (wt[i].has(j)) acc.set(j, (acc.get(j) || 0) + w);
          let sm = 0; for (const v of acc.values()) sm += v; const r = new Map(); for (const [j, w] of acc) r.set(j, w / sm); next.set(i, r); }
        for (const [i, r] of next) wt[i] = r;
      }
      console.log(`[weight_smooth] ${hero}: ${changed} vertices below ${below} m moved off the upper spine to ${op.respine}${op.note ? " (" + op.note + ")" : ""}`);
      continue;
    }
    if (op.skip) {
      // skip: weights on a bone more than op.hops (1) skeleton hops from the vertex's leading bone fade out, by how far that
      // bone trails the lead (none at 50/50, all once the lead is `lead` (0.5) of the two ahead). Trunk-trunk pairs (pelvis,
      // spine, neck, head) and the two thighs (the crotch) are left alone. For bone heat that skipped bones on an image-to-3D
      // soup: a toe on the shin, a hand on the thigh, a far tail segment on the pelvis (Vorgrim's tour-camera faults, 2026-12-11).
      const par = jn.map(() => -1), nodes = skin.listJoints();
      nodes.forEach((n, j) => n.listChildren().forEach((c) => { const k = nodes.indexOf(c); if (k >= 0) par[k] = j; }));
      const up = (j) => { const a = []; for (let x = j; x >= 0; x = par[x]) a.push(x); return a; };
      const hop = (a, c) => { const A = up(a); let y = c, s = 0; while (y >= 0 && !A.includes(y)) { y = par[y]; s++; } return y < 0 ? 99 : s + A.indexOf(y); };
      const trunk = (j) => /^(pelvis|spine|neck|head|root)/i.test(jn[j]), thigh = (j) => /^thigh_/.test(jn[j]);
      const H = op.hops ?? 1, lead = op.lead ?? 0.5; let changed = 0;
      for (const i of [...mix.keys()]) {
        const e = [...wt[i]].sort((x, y) => y[1] - x[1]); const [d, wd] = e[0]; const r = new Map(wt[i]); let any = false;
        for (const [j, w] of e.slice(1)) {
          if (Array.isArray(op.skip) && !op.skip.some((p) => jn[j].startsWith(p))) continue;   // a list: only these bones are taken off
          if ((trunk(d) && trunk(j)) || (thigh(d) && thigh(j)) || hop(d, j) <= H) continue;
          const f = Math.min(1, (wd - w) / (wd + w) / lead) * mix.get(i); if (f <= 0) continue;
          r.set(j, w * (1 - f)); any = true;
        }
        if (!any) { mix.delete(i); continue; }
        let sm = 0; for (const v of r.values()) sm += v; for (const [j, w] of r) r.set(j, w / sm); wt[i] = r; changed++;
      }
      if (op.iters) for (let it = 0; it < op.iters; it++) {   // then blend the changed vertices among their remaining bones
        const next = new Map();
        for (const i of mix.keys()) { const acc = new Map(wt[i]); for (const q of nb.get(i) || []) for (const [j, w] of wt[q]) if (wt[i].has(j)) acc.set(j, (acc.get(j) || 0) + w);
          let sm = 0; for (const v of acc.values()) sm += v; const r = new Map(); for (const [j, w] of acc) r.set(j, w / sm); next.set(i, r); }
        for (const [i, r] of next) wt[i] = r;
      }
      console.log(`[weight_smooth] ${hero}: ${changed} vertices lost weight on bones more than ${H} hop(s) from their lead${op.note ? " (" + op.note + ")" : ""}`);
      continue;
    }
    if (op.limbs) {
      const grp = jn.map((n) => (/^sb_/.test(n) ? n.replace(/_\d+$/, "") : /^(thigh|calf|foot|ball)_/.test(n) ? "leg" + n.slice(-1) : /^(clavicle|upperarm|lowerarm|hand|index|middle|pinky|ring|thumb)_/.test(n) ? "arm" + n.slice(-1) : "trunk"));
      const isRoot = jn.map((n) => /^(clavicle|upperarm|thigh)_/.test(n) || /^sb_.*_[01]$/.test(n));
      const allowed = new Map(); let changed = 0;
      for (const i of [...mix.keys()]) {
        const g = new Map(); for (const [j, w] of wt[i]) g.set(grp[j], (g.get(grp[j]) || 0) + w);
        const d = [...g.entries()].sort((a, c) => c[1] - a[1])[0][0];
        let ok;
        const arm = (j) => grp[j].startsWith("arm");
        if (op.limbs === "arms") {
          // only arm <-> leg/trunk cross weights: an arm-led vertex keeps its own arm and the trunk; any other vertex drops arm
          // bones, except a trunk-led one keeps the shoulder roots (clavicle, upperarm)
          const armW = [...wt[i]].reduce((q, [j, w]) => q + (arm(j) ? w : 0), 0), legW = [...wt[i]].reduce((q, [j, w]) => q + (grp[j].startsWith("leg") ? w : 0), 0);
          if (armW < 0.02 || legW < 0.02) { mix.delete(i); continue; }
          // the weaker side fades out by how one-sided the vertex is: none at 50/50 (a blade held down along the thigh keeps its
          // blend - a hard cut there split Vorgrim's sword into a rod), all of it once one side leads by `lead` (0.5) of the two
          const f = Math.min(1, Math.abs(armW - legW) / (armW + legW) / (op.lead ?? 0.5)), drop = armW >= legW ? (j) => grp[j].startsWith("leg") : arm;
          const r = new Map(); for (const [j, w] of wt[i]) r.set(j, drop(j) ? w * (1 - f) : w);
          let sm = 0; for (const v of r.values()) sm += v; for (const [j, w] of r) r.set(j, w / sm);
          wt[i] = r; allowed.set(i, f >= 1 ? (j) => !drop(j) : () => true); changed++; continue;
        } else if (d !== "trunk") ok = (j) => grp[j] === d || grp[j] === "trunk" || (d.startsWith("leg") && jn[j].startsWith("thigh_"));
        else { const s2 = [...g.entries()].filter(([k]) => k !== "trunk").sort((a, c) => c[1] - a[1])[0]; ok = (j) => grp[j] === "trunk" || (s2 && grp[j] === s2[0] && isRoot[j]); }
        let lost = 0; const r = new Map(); for (const [j, w] of wt[i]) { if (ok(j)) r.set(j, w); else lost += w; }
        if (lost < 1e-3 || r.size === 0) { mix.delete(i); continue; }
        let sm = 0; for (const v of r.values()) sm += v; for (const [j, w] of r) r.set(j, w / sm);
        wt[i] = r; allowed.set(i, ok); changed++;
      }
      for (let it = 0; it < (op.iters ?? 3); it++) {
        const next = new Map();
        for (const [i] of mix) { const ok = allowed.get(i), acc = new Map(wt[i]); let n = 1;
          for (const q of nb.get(i) || []) { n++; for (const [j, w] of wt[q]) if (ok(j)) acc.set(j, (acc.get(j) || 0) + w); }
          let sm = 0; for (const v of acc.values()) sm += v; const r = new Map(); for (const [j, w] of acc) r.set(j, w / sm); next.set(i, r); }
        for (const [i, r] of next) wt[i] = r;
      }
      console.log(`[weight_smooth] ${hero}: ${changed} vertices kept to their own limb chain, smoothed ${op.iters ?? 3}x${op.note ? " (" + op.note + ")" : ""}`);
      continue;
    }
    if (op.rigid) {
      // texture charts (triangles joined where position AND uv match) inside the box that carry both arm and leg weight
      const to = op.rigid === "noarm" ? -1 : jn.indexOf(op.rigid); if (to < 0 && op.rigid !== "noarm") throw new Error(`no bone ${op.rigid}`);
      const UV = prim.getAttribute("TEXCOORD_0"), e2 = [0, 0], par = new Int32Array(nv).map((_, i) => i);
      const f = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
      const ck = new Map(); for (let i = 0; i < nv; i++) { UV.getElement(i, e2); const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}|${Math.round(e2[0] * 1e4)},${Math.round(e2[1] * 1e4)}`; if (!ck.has(k)) ck.set(k, i); par[f(i)] = f(ck.get(k)); }
      for (let t = 0; t < idx.length; t += 3) { par[f(idx[t + 1])] = f(idx[t]); par[f(idx[t + 2])] = f(idx[t]); }
      const isArm = (j) => /^(lowerarm|hand|index|middle|ring|pinky|thumb)_/.test(jn[j]), isLeg = (j) => /^(thigh|calf|foot|ball)_/.test(jn[j]);
      const st = new Map(); let inBox = new Set(mix.keys());
      for (let i = 0; i < nv; i++) { const r = f(i), o = st.get(r) || { n: 0, a: 0, l: 0, inb: 0, v: [] }; const w = wt[rep[i]];
        for (const [j, x] of w) { if (isArm(j)) o.a += x; if (isLeg(j)) o.l += x; } o.n++; if (inBox.has(rep[i])) o.inb++; o.v.push(i); st.set(r, o); }
      let nc = 0, nvx = 0; const done = new Set();
      for (const o of st.values()) { if (o.inb < o.n || o.a / o.n < (op.minArm ?? 0.15) || o.l / o.n < (op.minLeg ?? 0.4)) continue; nc++;
        for (const i of o.v) { const r = rep[i]; if (done.has(r)) continue; done.add(r); nvx++;
          if (to < 0) { const m = new Map([...wt[r]].filter(([j]) => !isArm(j))); let sm = 0; for (const v of m.values()) sm += v; if (sm > 1e-6) { for (const [j, w] of m) m.set(j, w / sm); wt[r] = m; } }
          else wt[r] = new Map([[to, 1]]); } }
      // a welded corner shared with a piece left alone takes the rigid bone too (its other copies follow below)
      console.log(`[weight_smooth] ${hero}: ${nc} texture pieces (${nvx} welded vertices) ${to < 0 ? "off the arm" : "bound rigid to " + op.rigid}${op.note ? " (" + op.note + ")" : ""}`);
      continue;
    }
    if (op.only) {
      const ch = new Set(jn.map((n, j) => (n.startsWith(op.only + "_") ? j : -1)).filter((j) => j >= 0));
      const own = (i) => { let s = 0; for (const [j, w] of wt[i]) if (ch.has(j)) s += w; return s >= 0.95; };
      const sel = [...mix.keys()].filter(own); const ss = new Set(sel);
      for (let it = 0; it < (op.iters ?? 3); it++) {
        const next = new Map();
        for (const i of sel) { const acc = new Map(wt[i]); let n = 1;
          for (const q of nb.get(i) || []) { if (!ss.has(q)) continue; n++; for (const [j, w] of wt[q]) acc.set(j, (acc.get(j) || 0) + w); }
          const r = new Map(); for (const [j, w] of acc) r.set(j, w / n); next.set(i, r); }
        for (const [i, r] of next) wt[i] = r;
      }
      console.log(`[weight_smooth] ${hero}: ${sel.length} ${op.only} vertices blended along the chain ${op.iters ?? 3}x`);
      continue;
    }
    const detF = new Map();
    const det = op.detach ? new Set(jn.map((n, j) => (n.startsWith(op.detach + "_") ? j : -1)).filter((j) => j >= 0)) : new Set();
    if (det.size) {
      const ch = [...det].sort((a, c) => +jn[a].split("_").pop() - +jn[c].split("_").pop()).map((j) => jpos[j]);
      const last = ch[ch.length - 1], prev = ch[ch.length - 2], dl = last.map((v, k) => v - prev[k]), ll = Math.hypot(...dl) || 1;
      ch.push(last.map((v, k) => v + dl[k] / ll * (op.tip ?? 0.3)));
      const segd = (p) => { let best = 9; for (let s = 0; s + 1 < ch.length; s++) { const a = ch[s], ab = ch[s + 1].map((v, k) => v - a[k]), ap = p.map((v, k) => v - a[k]); const t = Math.max(0, Math.min(1, ab.reduce((q, v, k) => q + v * ap[k], 0) / (ab.reduce((q, v) => q + v * v, 0) || 1))); best = Math.min(best, Math.hypot(...ap.map((v, k) => v - t * ab[k]))); } return best; };
      const spine = ["pelvis", "spine_01", "spine_02", "spine_03"].map((n) => jn.indexOf(n)).filter((j) => j >= 0);
      let moved = 0;
      for (const i of [...mix.keys()]) {
        const cloth = (op.also || []).length && [...wt[i]].some(([j, w]) => w >= 0.05 && op.also.some((p) => jn[j].startsWith(p)));
        const f = cloth ? 1 : Math.min(1, (segd([pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]]) - (op.tube ?? 0.2)) / (op.band ?? 0.1));
        if (f <= 0) { mix.delete(i); continue; }
        let share = 0; for (const j of det) share += (wt[i].get(j) || 0) * f;
        if (share <= 0) { mix.delete(i); continue; }   // only the moved vertices are smoothed
        const to = spine.reduce((b, j) => (Math.abs(jpos[j][1] - pos[i * 3 + 1]) < Math.abs(jpos[b][1] - pos[i * 3 + 1]) ? j : b), spine[0]);
        const r = new Map(); for (const [j, w] of wt[i]) r.set(j, det.has(j) ? w * (1 - f) : w); r.set(to, (r.get(to) || 0) + share); wt[i] = r; detF.set(i, f); moved++;
      }
      console.log(`[weight_smooth] ${hero}: ${moved} vertices off the ${op.detach} chain (tube ${op.tube ?? 0.2} m)`);
    }
    const dropB = new Set((op.drop || []).map((n) => jn.indexOf(n)).filter((i) => i >= 0));
    if (dropB.size) for (const [i, m] of mix) {
      const r = new Map(); for (const [j, w] of wt[i]) r.set(j, dropB.has(j) ? w * (1 - m) : w);
      let s2 = 0; for (const v of r.values()) s2 += v; if (s2 <= 1e-6) continue; for (const [j, w] of r) r.set(j, w / s2); wt[i] = r;
    }
    for (let it = 0; it < (op.iters ?? 10); it++) {
      const next = new Map();
      for (const [i, m] of mix) {
        const acc = new Map(); let n = 1;
        for (const [j, w] of wt[i]) acc.set(j, w);
        for (const q of nb.get(i) || []) { if ([...wt[q].keys()].some((j) => exBone.has(j))) continue; n++; for (const [j, w] of wt[q]) if (!det.has(j) || detF.get(i) < 1) acc.set(j, (acc.get(j) || 0) + w); }
        const r = new Map();
        for (const j of new Set([...acc.keys(), ...wt[i].keys()])) r.set(j, (1 - m) * (wt[i].get(j) || 0) + m * ((acc.get(j) || 0) / n));
        next.set(i, r);
      }
      for (const [i, r] of next) wt[i] = r;
    }
    console.log(`[weight_smooth] ${hero}: ${mix.size} welded vertices smoothed ${op.iters ?? 10}x${op.note ? " (" + op.note + ")" : ""}`);
  }
  for (let i = 0; i < nv; i++) {
    const top = [...wt[rep[i]].entries()].sort((a, c) => c[1] - a[1]).slice(0, 4); const s = top.reduce((a, c) => a + c[1], 0) || 1;
    const jj = [0, 0, 0, 0], ww = [0, 0, 0, 0];
    top.forEach(([j, w], k) => { jj[k] = j; ww[k] = w / s; });
    // the largest weight takes the rounding so they sum to 1 (model pack check)
    let mk = 0; for (let k = 1; k < 4; k++) if (ww[k] > ww[mk]) mk = k; ww[mk] += 1 - ww.reduce((a, c) => a + c, 0);
    J.setElement(i, jj); W.setElement(i, ww);
  }
  await io.write(out, doc);
  console.log(`[weight_smooth] ${hero} -> ${out}`);
}

function bindPos(m) {
  // inverse of a 4x4 column-major matrix, translation only (cofactors of the last column)
  const inv = new Float64Array(16), a = m;
  inv[0] = a[5] * a[10] * a[15] - a[5] * a[11] * a[14] - a[9] * a[6] * a[15] + a[9] * a[7] * a[14] + a[13] * a[6] * a[11] - a[13] * a[7] * a[10];
  inv[4] = -a[4] * a[10] * a[15] + a[4] * a[11] * a[14] + a[8] * a[6] * a[15] - a[8] * a[7] * a[14] - a[12] * a[6] * a[11] + a[12] * a[7] * a[10];
  inv[8] = a[4] * a[9] * a[15] - a[4] * a[11] * a[13] - a[8] * a[5] * a[15] + a[8] * a[7] * a[13] + a[12] * a[5] * a[11] - a[12] * a[7] * a[9];
  inv[12] = -a[4] * a[9] * a[14] + a[4] * a[10] * a[13] + a[8] * a[5] * a[14] - a[8] * a[6] * a[13] - a[12] * a[5] * a[10] + a[12] * a[6] * a[9];
  inv[13] = a[0] * a[9] * a[14] - a[0] * a[10] * a[13] - a[8] * a[1] * a[14] + a[8] * a[2] * a[13] + a[12] * a[1] * a[10] - a[12] * a[2] * a[9];
  inv[14] = -a[0] * a[5] * a[14] + a[0] * a[6] * a[13] + a[4] * a[1] * a[14] - a[4] * a[2] * a[13] - a[12] * a[1] * a[6] + a[12] * a[2] * a[5];
  const det = a[0] * inv[0] + a[1] * inv[4] + a[2] * inv[8] + a[3] * inv[12];
  return [inv[12] / det, inv[13] / det, inv[14] / det];
}

const argv = process.argv.slice(2);
const glb = (h) => path.join(HERE, "heroes_hd", `SB_Hero_${h}_HD.glb`);
if (argv[0]) await smooth(argv[0], argv[1] || glb(argv[0]), argv[2] || argv[1] || glb(argv[0]));
else console.log("usage: node weight_smooth.mjs HERO [IN.glb] [OUT.glb]");
