// Gear physics preview (docs/sigilbound/art/GEAR_PHYSICS.md): plays a hero's battle clips with the game's spring solver
// running on the GLB's sb_ chains, and writes animated GIFs and contact sheets from fixed cameras, plus per-clip numbers.
// It mirrors Core/SpringSolver.cs (step, swing limit, FloorBand, collision passes) and Client/SpringBones.cs (one solver
// per chain kind, collider groups, Inflate / ThighR / CalfR / HipR, ground) line for line, and reads the settings from
// Core/Kit/SpringRigs.cs and the radii from Core/Rig/BodyColliderData.cs, so what it shows is what the phone simulates.
// Posing comes from tear_check.mjs (the game's legacy rig path). Not simulated: RigProfile GroundClamp (lying heroes may
// sit a few cm low), effects, the face rig. A frozen pose cannot judge springs (L126): judge them from these live frames.
//
//   node gear_sim.mjs HERO [options]
//     --glb FILE        a candidate GLB instead of heroes_hd/SB_Hero_<HERO>_HD.glb
//     --clips A,B,..    clips to play (default: idle, run, the first strike, hit, Death01, victory = the hero's clipcheck.txt set)
//     --views a,b       cameras (default back,battle_l,front): front back side_l side_r battle_l battle_r (el 33, az +-70) q_bl q_br
//     --out DIR         output folder (default gear_out/HERO)
//     --size N          cell size in px (default 260)
//     --no-spring       sb_ chains held at their animated rest (the "before" of a chain change, or a hero without chains)
//     --carry           move the hero like the battle does (run-in 2.6 m/s in Jog/Run, hit knockback 0.2 m) and pass that motion
//                       to the solver as world inertia (SpringRig.Inertia; GEAR_PHYSICS.md 5)
//     --label TEXT      caption on every frame
// Writes: <clip>_<view>.gif (30 fps, real time), sheet_<view>.png (every 4th frame of every clip), metrics.json:
//   per clip: swing (largest tip move away from its animated rest, cm: ~0 = the item is rigid), inside (deepest chain joint
//   inside a body collider it should slide off, cm), low (lowest simulated node, m), and per-kind joint counts.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { loadHero, poseWorld, readGlb } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const ASSETS = path.join(HERE, "..", "..", "Assets", "Sigilbound");
const STEP = 1 / 60, PASSES = 2, GROUND_R = 1000;

// ---------- settings read from the C# sources (single source of truth) ----------
const KINDS = ["skirt", "cape", "tail", "softwings", "hair", "ears", "sash", "pouch", "chain", "banner"];
export const kindOf = (k) => k < 20 ? "skirt" : k < 30 ? "cape" : k < 35 ? "tail" : k < 40 ? "softwings" : k < 50 ? "hair" : k < 55 ? "ears" : k < 60 ? "sash" : k < 64 ? "pouch" : k < 67 ? "chain" : "banner";
const G = { Head: 1, Neck: 2, Torso: 4, Hips: 8, Arms: 16, Forearms: 32, Thighs: 64, Calves: 128, Extra: 256, Ground: 512 };
const MASK = {
  skirt: G.Hips | G.Thighs | G.Calves | G.Ground,
  cape: G.Torso | G.Hips | G.Thighs | G.Calves | G.Extra | G.Ground,
  tail: G.Hips | G.Thighs | G.Calves | G.Ground,
  softwings: G.Torso | G.Arms | G.Head | G.Ground,
  hair: G.Head | G.Neck | G.Torso | G.Arms | G.Ground,
  ears: G.Head, banner: G.Torso | G.Hips,
  sash: G.Hips | G.Thighs | G.Ground, pouch: G.Hips | G.Thighs | G.Ground, chain: G.Hips | G.Thighs | G.Ground,
};
const BASE = { Stiffness: 1.5, Drag: 0.45, Gravity: 0, JointRadius: 0.03, MaxAngle: 0, ThighR: 0, CalfR: 0, FootR: 0, HipR: 0, Inflate: 0, Mask: 0, FloorBand: 0, Inertia: 0, LieHeight: 0, GravityFrom: 0, GravityFull: 0, SpinCarry: 0, GravityLie: 0, FloorGrip: 0, HoldThighR: 0, HoldCalfR: 0 };
function parseRig(body) { const r = { ...BASE }; for (const m of body.matchAll(/(\w+)\s*=\s*(-?[\d.]+)f?/g)) r[m[1]] = +m[2]; return r; }
function readDefaults() {
  const src = fs.readFileSync(path.join(ASSETS, "Core", "Rig", "RigChains.cs"), "utf8"), out = {};
  for (const m of src.matchAll(/ChainKind\.(\w+)\s*=>\s*new SpringRig\s*\{([^}]*)\}/g)) out[m[1].toLowerCase()] = parseRig(m[2]);
  for (const k of KINDS) if (!out[k]) out[k] = k === "skirt" ? { ...BASE } : (out._ || { ...BASE });
  const def = src.match(/_\s*=>\s*new SpringRig\s*\{([^}]*)\}/); if (def) for (const k of ["sash", "pouch", "chain", "banner"]) if (!src.includes(`ChainKind.${k[0].toUpperCase() + k.slice(1)} => new SpringRig`)) out[k] = parseRig(def[1]);
  return out;
}
function readRigs() {
  const src = fs.readFileSync(path.join(ASSETS, "Core", "Kit", "SpringRigs.cs"), "utf8"), out = {};
  for (const m of src.matchAll(/\["([\w:]+)"\]\s*=\s*new SpringRig\s*\{([^}]*)\}/g)) out[m[1]] = parseRig(m[2]);
  return out;
}
export function rigOf(id, kind) {
  const R = readRigs(), D = readDefaults();
  if (process.env.SB_KIND_DEFAULTS) return D[kind];   // ignore per-hero entries: the kind's defaults (a before/after of settings)
  return R[`${id}:${kind}`] || R[id] || D[kind];
}
export function radiiOf(id) {
  const src = fs.readFileSync(path.join(ASSETS, "Core", "Rig", "BodyColliderData.cs"), "utf8");
  const m = src.match(new RegExp(`\\["${id}"\\]\\s*=\\s*new\\[\\]\\s*\\{([^}]*)\\}`));
  return m ? m[1].split(",").map((s) => parseFloat(s)) : null;
}
const SHAPES = [["head", "Head", null, 1.1], ["neck", "neck_01", "Head", 0.45], ["chest", "spine_03", "neck_01", 0.8], ["spine", "spine_01", "spine_03", 0.6], ["hips", "pelvis", "spine_01", 1.3],
  ["upperarm_l", "upperarm_l", "lowerarm_l", 0.2], ["lowerarm_l", "lowerarm_l", "hand_l", 0.17], ["thigh_l", "thigh_l", "calf_l", 0.22], ["calf_l", "calf_l", "foot_l", 0.17],
  ["upperarm_r", "upperarm_r", "lowerarm_r", 0.2], ["lowerarm_r", "lowerarm_r", "hand_r", 0.17], ["thigh_r", "thigh_r", "calf_r", 0.22], ["calf_r", "calf_r", "foot_r", 0.17]];
const groupOf = (n) => n === "head" ? G.Head : n === "neck" ? G.Neck : n === "chest" || n === "spine" ? G.Torso : n === "hips" ? G.Hips : n.startsWith("upperarm") ? G.Arms : n.startsWith("lowerarm") ? G.Forearms : n.startsWith("thigh") ? G.Thighs : n.startsWith("calf") ? G.Calves : G.Extra;

// ---------- vector / quaternion (x, y, z, w), as Core/SpringSolver.cs ----------
const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], mul = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = (a) => Math.hypot(a[0], a[1], a[2]), nrm = (a) => { const l = len(a); return l > 1e-9 ? mul(a, 1 / l) : [0, 0, 0]; };
const qmul = (a, b) => [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]];
const qinv = (q) => [-q[0], -q[1], -q[2], q[3]];
const qn = (q) => { const l = Math.hypot(...q); return l > 1e-9 ? q.map((x) => x / l) : [0, 0, 0, 1]; };
const qrot = (q, v) => { const u = [q[0], q[1], q[2]], t = mul(cross(u, v), 2); return add(add(v, mul(t, q[3])), cross(u, t)); };
function fromTo(a, b) {
  a = nrm(a); b = nrm(b); const d = dot(a, b);
  if (d > 0.999999) return [0, 0, 0, 1];
  if (d < -0.999999) { let ax = cross([1, 0, 0], a); if (len(ax) < 1e-6) ax = cross([0, 1, 0], a); ax = nrm(ax); return [ax[0], ax[1], ax[2], 0]; }
  const c = cross(a, b); return qn([c[0], c[1], c[2], 1 + d]);
}
// rotation of a column-major 4x4 (unit scale assumed for bones) -> quaternion
function m2q(m) {
  const sx = Math.hypot(m[0], m[1], m[2]) || 1, sy = Math.hypot(m[4], m[5], m[6]) || 1, sz = Math.hypot(m[8], m[9], m[10]) || 1;
  const a = m[0] / sx, b = m[4] / sy, c = m[8] / sz, d = m[1] / sx, e = m[5] / sy, f = m[9] / sz, g = m[2] / sx, h = m[6] / sy, i = m[10] / sz;
  const tr = a + e + i; let q;
  if (tr > 0) { const s = Math.sqrt(tr + 1) * 2; q = [(h - f) / s, (c - g) / s, (d - b) / s, s / 4]; }
  else if (a > e && a > i) { const s = Math.sqrt(1 + a - e - i) * 2; q = [s / 4, (b + d) / s, (c + g) / s, (h - f) / s]; }
  else if (e > i) { const s = Math.sqrt(1 + e - a - i) * 2; q = [(b + d) / s, s / 4, (f + h) / s, (c - g) / s]; }
  else { const s = Math.sqrt(1 + i - a - e) * 2; q = [(c + g) / s, (f + h) / s, s / 4, (d - b) / s]; }
  return qn(q);
}
const mpos = (m) => [m[12], m[13], m[14]];
function trs(t, r, s = [1, 1, 1]) {
  const [x, y, z, w] = r, xx = x * x, yy = y * y, zz = z * z, xy = x * y, xz = x * z, yz = y * z, wx = w * x, wy = w * y, wz = w * z;
  return Float64Array.from([(1 - 2 * (yy + zz)) * s[0], 2 * (xy + wz) * s[0], 2 * (xz - wy) * s[0], 0, 2 * (xy - wz) * s[1], (1 - 2 * (xx + zz)) * s[1], 2 * (yz + wx) * s[1], 0, 2 * (xz + wy) * s[2], 2 * (yz - wx) * s[2], (1 - 2 * (xx + yy)) * s[2], 0, t[0], t[1], t[2], 1]);
}
function mmul(a, b) { const o = new Float64Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) { let s = 0; for (let k = 0; k < 4; k++) s += a[k * 4 + r] * b[c * 4 + k]; o[c * 4 + r] = s; } return o; }

// ---------- the solver: Core/SpringSolver.cs ----------
export class Solver {
  constructor(parent, anchor, lpos, lrot, axis, rig) {
    Object.assign(this, { parent, anchor, lpos, lrot, axis, rig });
    this.chainOf = []; this.rootOf = []; parent.forEach((p, i) => { if (p < 0) { this.rootOf.push(i); this.chainOf.push(this.rootOf.length - 1); } else this.chainOf.push(this.chainOf[p]); });
    { const R = this.rootOf.map((i) => lpos[i]), m = [0, 1, 2].map((k) => R.reduce((x, q) => x + q[k], 0) / Math.max(1, R.length)); this.out = R.map((q) => { const d = sub(q, m); return len(d) > 1e-4 ? nrm(d) : null; }); }
    const n = parent.length; this.L = axis.map((a) => Math.max(1e-5, len(a)));
    this.cur = Array(n).fill(null); this.prev = Array(n).fill(null); this.head = Array(n); this.rot = Array(n); this.flat = Array(n).fill(false); this.lie = Array(n).fill(false); this.arot = Array(n);
    this.local = lrot.slice(); this.started = false; this.acc = 0;
  }
  // Carry (GEAR_PHYSICS.md 5): the holder moved by `d` (holder space, metres) since the last update; the simulated tails keep
  // their world place (scaled by rig.Inertia), so a run-in trails the cloth back and a knockback flicks it forward.
  carry(r, t) {   // Core/SpringSolver.Carry: a world-still point moves p -> r p + t in holder space
    const s = this.rig.Inertia || 0; if (s <= 0 || !this.started) return;
    if (len(t) > 0.5 || Math.abs(r[3]) < Math.cos(60 * Math.PI / 360)) return;   // CarryLimit
    for (let i = 0; i < this.cur.length; i++) if (this.cur[i]) {
      this.cur[i] = add(this.cur[i], mul(sub(add(qrot(r, this.cur[i]), t), this.cur[i]), s));
      this.prev[i] = add(this.prev[i], mul(sub(add(qrot(r, this.prev[i]), t), this.prev[i]), s));
    }
  }
  update(dt, aRot, aPos, caps, kinematic) {
    if (kinematic) { this.solve(aRot, aPos, caps, 0, true); this.started = false; return 0; }
    if (!this.started || dt > 0.25 || dt < 0) { this.started = false; this.acc = 0; this.solve(aRot, aPos, caps, STEP, false); this.started = true; return 1; }
    this.acc += dt; let steps = 0;
    while (this.acc >= STEP - 1e-7 && steps < 4) { this.solve(aRot, aPos, caps, STEP, false); this.acc -= STEP; steps++; }
    if (steps === 4) this.acc = 0;
    return steps;
  }
  // a gown holds the legs (SpringRig.HoldThighR / HoldCalfR, Core/SpringSolver.HoldLegs): along the gown's own axis (hips to ankles) every joint stays further out, in its chain's own direction
  // round the body, than any leg at its height
  contain(i, head, next, L, aRot, aPos) {
    const c0 = this.chainOf[i], n0 = this.out[c0]; if (!n0) return next; const ai = this.anchor[this.rootOf[c0]]; let n = qrot(aRot[ai], n0);
    const { o, u, caps } = this.legs; n = nrm(sub(n, mul(u, dot(n, u)))); const h0 = dot(sub(next, o), u); let need;
    if (this.half === undefined) { const A = this.out.filter(Boolean).map((q) => Math.atan2(q[0], q[2])).sort((x, y) => x - y); let g = 0; A.forEach((x, k) => { g = Math.max(g, (k ? x - A[k - 1] : x + 2 * Math.PI - A[A.length - 1])); }); this.half = Math.min(0.7, g / 2); }
    const half = this.half, ch = Math.cos(half), win = L * 0.5; const stand = Math.max(0, Math.min(1, (-u[1] - 0.2) / 0.4)), lies = [0.8 + 0.2 * stand, 0.35 + 0.65 * stand];   // 1 = legs under her, 0 = lying or kicked up. The margin is for fast legs: once she lies the cloth rests on them, close at the shins, with room for the hips at the thighs
    const clear = (h) => { let need = -1e9; for (let ci = 0; ci < caps.length; ci++) { const c = caps[ci], R = (c.R + this.rig.JointRadius) * lies[ci % 2], a = dot(sub(c.A, o), u), b = dot(sub(c.B, o), u); const lo = h - Math.max(c.R, win), hi = h + Math.max(c.R, win); const far = Math.max(0, lo - Math.max(a, b), Math.min(a, b) - hi) * 2; if (far > 0.5) continue;   // past the leg's end the hold fades, it does not switch
      for (const z of [lo, hi]) { let t = Math.abs(b - a) < 1e-6 ? (z === lo ? 0 : 1) : (z - a) / (b - a); t = Math.max(0, Math.min(1, t)); let q = sub(add(c.A, mul(sub(c.B, c.A), t)), o); q = sub(q, mul(u, dot(q, u)));
        const r = len(q), d = dot(q, n), cd = r > 1e-5 ? d / r : 0; need = Math.max(need, d + R - far, cd > 0 ? (r + R) / ch * Math.min(1, cd / ch) - far : -1e9); } } return need; };   // the cloth runs straight between neighbouring chains: the corner stands out further
    {   // a push also lifts the joint, and higher up the legs may ask for less: solve for the push that clears them where it leaves the joint
      const v = sub(next, head), hn = dot(sub(head, o), n), hh = dot(sub(head, o), u), vn = dot(v, n), vg = dot(v, cross(u, n)); const at = (x) => hh + Math.sqrt(Math.max(0, L * L - x * x - vg * vg));
      need = clear(h0);
      if (need > hn + vn) { let lo = vn, hi = Math.max(vn, 0.98 * L); for (let k = 0; k < 8; k++) { const m = (lo + hi) / 2; if (hn + m < clear(at(m))) lo = m; else hi = m; } need = hn + hi; }
    }
    // the push builds fast and lets go slowly: over a shin lying flat, cloth pushed out also rises clear of it, and a push that let go at once would start again every few frames
    this.needS = this.needS || []; { const was = this.needS[i], t = Math.max(0, need); this.needS[i] = !this.started || was === undefined ? t : t > was ? was + Math.min(t - was, 3 / 60) : was - (was - t) * Math.min(1, 4 / 60); need = this.needS[i]; }
    const g = cross(u, n), v = sub(next, head), hn = dot(sub(head, o), n), hg = dot(sub(head, o), g); let vn = dot(v, n), vg = dot(v, g);
    let out = Math.max(hn + vn, need); if (this.started) out -= (out - need) * 0.5 * (1 - stand);   // nothing but air holds cloth out: as she goes down the gown closes round her legs, it does not stand open like a bell
    const lim = Math.max(0.03, out * 0.25), side = Math.max(-lim, Math.min(lim, hg + vg));   // and in its own sector of the ring: front chains that drift apart leave the cloth flat across the front
    const held = Math.abs(out - hn - vn) < 1e-6 && Math.abs(side - hg - vg) < 1e-6 && dot(v, u) >= 0;
    vn = out < hn + vn - 1e-6 ? Math.max(-0.98 * L, out - hn) : Math.max(vn, Math.min(0.98 * L, out - hn)); const room = Math.sqrt(Math.max(0, L * L - vn * vn)); vg = Math.max(-room, Math.min(room, side - hg));
    const down = Math.sqrt(Math.max(0, L * L - vn * vn - vg * vg)); let w = held ? next : add(head, add(add(mul(n, vn), mul(g, vg)), mul(u, down)));   // always on down the gown, never folded back towards the waist
    const jr = this.rig.JointRadius;
    if (w[1] < jr) {   // on the floor, not under it, and running outward along it, towards the feet once she lies
      const dy = Math.max(-0.999 * L, Math.min(0.999 * L, jr - head[1])), nh = nrm([n[0] + u[0], 0, n[2] + u[2]]); let d = [w[0] - head[0], 0, w[2] - head[2]]; const dn = dot(d, nh); if (dn < 0) d = sub(d, mul(nh, dn)); d = add(d, mul(nh, Math.max(0, 0.1 * L - len(d)))); d = len(d) > 1e-5 ? nrm(d) : nh;
      const e = Math.min(1, (jr - w[1]) / 0.04), f = add(head, add(mul(d, Math.sqrt(L * L - dy * dy)), [0, dy, 0]));
      w = add(head, mul(nrm(add(mul(sub(w, head), 1 - e), mul(sub(f, head), e))), L));   // eased in with depth: a hem that only brushes the floor is not thrown sideways
    }
    if (this.started) {   // and no faster than cloth moves: a hem that has to change sides sweeps there
      const d0 = nrm(sub(this.cur[i], head)), d1 = nrm(sub(w, head)), c = Math.max(-1, Math.min(1, dot(d0, d1))), an = Math.acos(c), mx = 4 / 60 / L;
      if (an > mx) { let pe = sub(d1, mul(d0, c)); pe = len(pe) > 1e-4 ? nrm(pe) : nrm(cross(u, n)); w = add(head, mul(add(mul(d0, Math.cos(mx)), mul(pe, Math.sin(mx))), L));
        if (w[1] < jr) {   // still on the floor: straight up, the way it already runs
          const dy = Math.max(-0.999 * L, Math.min(0.999 * L, jr - head[1])), d = [w[0] - head[0], 0, w[2] - head[2]];
          if (len(d) > 1e-5) { const e = Math.min(1, (jr - w[1]) / 0.04), f = add(mul(nrm(d), Math.sqrt(L * L - dy * dy)), [0, dy, 0]); w = add(head, mul(nrm(add(mul(sub(w, head), 1 - e), mul(f, e))), L)); }
        } }
    }
    return w;   // still L long
  }
  solve(aRot, aPos, caps, dt, kinematic) {
    let gf = 1;
    if (this.rig.SpinCarry > 0 && this.parent.length) {   // a fast turn takes the cloth along (SpringRig.SpinCarry, Core/SpringSolver.cs)
      const r0 = aRot[this.anchor[0]], o = add(aPos[this.anchor[0]], qrot(r0, this.lpos[0]));
      if (this.spinR && this.started && !kinematic) {
        const d = qmul(r0, qinv(this.spinR)); let y = 2 * Math.atan2(d[1], d[3]); if (y > Math.PI) y -= 2 * Math.PI; if (y < -Math.PI) y += 2 * Math.PI;
        if (Math.abs(y) < 1) { const q = [0, Math.sin(y * this.rig.SpinCarry / 2), 0, Math.cos(y * this.rig.SpinCarry / 2)]; for (let i = 0; i < this.cur.length; i++) { this.cur[i] = add(o, qrot(q, sub(this.cur[i], o))); this.prev[i] = add(o, qrot(q, sub(this.prev[i], o))); } }
      }
      this.spinR = r0;
    }
    if (this.rig.GravityFull > this.rig.GravityFrom && this.parent.length) {   // upright-only gravity (Core/SpringSolver.cs)
      const h0 = add(aPos[this.anchor[0]], qrot(aRot[this.anchor[0]], this.lpos[0]));
      const u = Math.max(0, Math.min(1, (h0[1] - this.rig.GravityFrom) / (this.rig.GravityFull - this.rig.GravityFrom)));
      let target = u * u * (3 - 2 * u);
      if (this.rig.GravityLie > 0) {   // he goes down: the cloth comes down with its root instead of hanging in the air (SpringRig.GravityLie)
        const dy = this.rootY === undefined ? 0 : h0[1] - this.rootY; this.rootY = h0[1];
        if (dy < 0 && dy > -0.2 && this.started && !kinematic) { const f = dy * (1 - target); for (let i = 0; i < this.cur.length; i++) { this.cur[i] = add(this.cur[i], [0, f, 0]); this.prev[i] = add(this.prev[i], [0, f, 0]); } }
      }
      if (this.rig.GravityLie > 0) { const v = Math.max(0, Math.min(1, (this.rig.GravityLie + 0.15 - h0[1]) / 0.15)); target = Math.max(target, v * v * (3 - 2 * v) * 0.2); }   // and back on once he lies (SpringRig.GravityLie)
      this.gf = !this.started || kinematic || this.gf === undefined ? target : this.gf + (target - this.gf) * Math.min(1, dt * 8);
      gf = this.gf;
    }
    const R = this.rig, drag = R.Drag, stiff = R.Stiffness * dt, grav = R.Gravity * dt * gf, jr = R.JointRadius;
    const cosMax = R.MaxAngle > 0 ? Math.cos(R.MaxAngle * Math.PI / 180) : -2, band = R.FloorBand;
    for (let i = 0; i < this.parent.length; i++) {
      let pr, pp;
      if (this.parent[i] < 0) { pr = aRot[this.anchor[i]]; pp = aPos[this.anchor[i]]; } else { pr = this.rot[this.parent[i]]; pp = this.head[this.parent[i]]; }
      const head = add(pp, qrot(pr, this.lpos[i])), restR = qn(qmul(pr, this.lrot[i])), L = this.L[i];
      if (band > 0) this.arot[i] = qn(qmul(this.parent[i] < 0 ? aRot[this.anchor[i]] : this.arot[this.parent[i]], this.lrot[i]));
      const boneDir = qrot(restR, this.axis[i]); let restDir = boneDir;
      const lie = R.LieHeight > 0 && (this.parent[i] < 0 ? head[1] < R.LieHeight : this.lie[this.parent[i]]); this.lie[i] = lie;
      const flat = band > 0 && (R.LieHeight > 0 ? lie : head[1] < jr + band && (restDir[1] < 0 || this.parent[i] >= 0 && this.flat[this.parent[i]]));
      this.flat[i] = flat;
      if (flat) {
        const ad = qrot(this.arot[i], this.axis[i]), hz = [ad[0], 0, ad[2]], hl = len(hz);
        if (hl > 1e-4 * L) { const sy = Math.min(0.95, Math.max(-0.95, (jr - head[1]) / L)); restDir = mul(add(mul(hz, Math.sqrt(1 - sy * sy) / hl), [0, sy, 0]), L); }
      }
      if (lie && band <= 0 && !kinematic && this.started) {   // hold the animated rest while lying (Core/SpringSolver.cs)
        let e = add(head, restDir);   // snap, as Core/SpringSolver.cs
        this.prev[i] = e; this.cur[i] = e; const qh = qn(qmul(fromTo(boneDir, sub(e, head)), restR));
        this.rot[i] = qh; this.head[i] = head; this.local[i] = qn(qmul(qinv(pr), qh));
        this.restTip = this.restTip || []; this.restTip[i] = add(head, boneDir); this.tip = this.tip || []; this.tip[i] = e; continue;
      }
      let next;
      if (kinematic || !this.started) next = add(head, restDir);
      else next = add(add(add(this.cur[i], mul(sub(this.cur[i], this.prev[i]), 1 - drag)), mul(restDir, stiff / L)), [0, -grav, 0]);
      next = add(head, mul(nrm(sub(next, head)), L));
      if (cosMax > -1.5) {
        const d = mul(sub(next, head), 1 / L), r = mul(restDir, 1 / L), c = dot(d, r);
        if (c < cosMax) { let perp = nrm(sub(d, mul(r, c))); const sn = Math.sqrt(Math.max(0, 1 - cosMax * cosMax)); if (len(perp) < 0.5) perp = nrm(cross(r, [1, 0, 0])); next = add(head, mul(add(mul(r, cosMax), mul(perp, sn)), L)); }
      }
      let grounded = false;
      for (let it = 0; it < PASSES; it++) for (const cp of caps) {
        if (flat && cp.R < GROUND_R * 0.5) continue;
        const ab = sub(cp.B, cp.A), abl = dot(ab, ab);
        const t = abl > 1e-12 ? Math.max(0, Math.min(1, dot(sub(next, cp.A), ab) / abl)) : 0;
        const c = add(cp.A, mul(ab, t)), rr = cp.R + jr, dv = sub(next, c), dl = len(dv);
        if (dl < rr) { next = add(c, mul(dl > 1e-9 ? mul(dv, 1 / dl) : [0, 0, 0], rr)); next = add(head, mul(nrm(sub(next, head)), L)); if (cp.R >= GROUND_R * 0.5) grounded = true; }
      }
      const grip = grounded && this.started && !kinematic ? this.rig.FloorGrip : 0;   // friction (SpringRig.FloorGrip)
      if (grip > 0) { const o = this.cur[i]; next = [next[0] + (o[0] - next[0]) * grip, next[1], next[2] + (o[2] - next[2]) * grip]; next = add(head, mul(nrm(sub(next, head)), L)); }
      if (this.rig.HoldThighR > 0 && this.rig.HoldCalfR > 0 && this.legs) next = this.contain(i, head, next, L, aRot, aPos);
      if (!kinematic) { this.prev[i] = this.started ? add(this.cur[i], mul(sub(next, this.cur[i]), grip)) : next; this.cur[i] = next; }
      const q = qn(qmul(fromTo(boneDir, sub(next, head)), restR));
      this.rot[i] = q; this.head[i] = head; this.local[i] = qn(qmul(qinv(pr), q));
      this.restTip = this.restTip || []; this.restTip[i] = add(head, boneDir); this.tip = this.tip || []; this.tip[i] = next;
    }
  }
}

// ---------- the hero: chains, colliders, skinning ----------
function loadAllPrims(file) {
  const h = loadHero(file), j = h.j;
  const meshNode = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined);
  const prims = j.meshes[j.nodes[meshNode].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count);
  const Ps = [], Js = [], Ws = [], Is = [], UVs = [], tex = []; let base = 0;
  prims.forEach((pr, pi) => {
    if (pr.attributes.JOINTS_0 === undefined) return;
    const P = j.acc(pr.attributes.POSITION), n = P.length / 3;
    Ps.push(P); Js.push(j.acc(pr.attributes.JOINTS_0)); Ws.push(j.acc(pr.attributes.WEIGHTS_0));
    const I = pr.indices !== undefined ? Uint32Array.from(j.acc(pr.indices)) : Uint32Array.from({ length: n }, (_, i) => i);
    Is.push(I.map((x) => x + base)); UVs.push(pr.attributes.TEXCOORD_0 !== undefined ? j.acc(pr.attributes.TEXCOORD_0) : new Float64Array(n * 2));
    const mat = j.materials?.[pr.material]; tex.push(new Uint8Array(n).fill(pi === 0 || mat?.pbrMetallicRoughness?.baseColorTexture ? 1 : 0));
    base += n;
  });
  const cat = (arrs, C) => { const out = new C(arrs.reduce((s, a) => s + a.length, 0)); let o = 0; for (const a of arrs) { out.set(a, o); o += a.length; } return out; };
  Object.assign(h, { P: cat(Ps, Float64Array), J: cat(Js, Float64Array), W: cat(Ws, Float64Array), I: cat(Is, Uint32Array), UV: cat(UVs, Float64Array), onTex: cat(tex, Uint8Array), nv: base });
  return h;
}
function albedoOf(file) {
  const f = file.replace(/\.glb$/, "_albedo.jpg");
  if (fs.existsSync(f)) { const im = jpeg.decode(fs.readFileSync(f), { useTArray: true, maxMemoryUsageInMB: 1024 }); return { w: im.width, h: im.height, d: im.data }; }
  const p = file.replace(/\.glb$/, "_albedo.png"); if (fs.existsSync(p)) { const im = PNG.sync.read(fs.readFileSync(p)); return { w: im.width, h: im.height, d: im.data }; }
  return null;
}

export function buildRig(h, id, opts = {}) {
  const names = h.names, idx = (n) => names.indexOf(n);
  const chains = new Map();
  names.forEach((n, i) => { const m = /^sb_(\d+)_(\d+)$/.exec(n); if (m) { const c = +m[1]; if (!chains.has(c)) chains.set(c, []); chains.get(c)[+m[2]] = i; } });
  const byKind = new Map();
  for (const c of [...chains.keys()].sort((a, b) => a - b)) { const k = kindOf(c); if (!byKind.has(k)) byKind.set(k, []); byKind.get(k).push(chains.get(c).filter((x) => x !== undefined)); }
  const radii = radiiOf(id);
  const bodies = SHAPES.map(([name, bone, tip, frac], si) => {
    const a = idx(bone), b = tip ? idx(tip) : -1;
    return { name, a, b, r: radii ? radii[si] : 0.05, g: groupOf(name) };
  }).filter((x) => x.a >= 0);
  const groups = [];
  for (const [kind, list] of byKind) {
    const parent = [], anchor = [], anchors = [], lpos = [], lrot = [], axis = [], joints = [];
    for (const bones of list) for (let s = 0; s < bones.length - 1; s++) {
      const t = bones[s], n = h.j.nodes[t];
      if (s === 0) { const p = h.parent[t]; let ai = anchors.indexOf(p); if (ai < 0) { anchors.push(p); ai = anchors.length - 1; } parent.push(-1); anchor.push(ai); }
      else { parent.push(joints.length - 1); anchor.push(-1); }
      joints.push(t); lpos.push(n.translation || [0, 0, 0]); lrot.push(n.rotation || [0, 0, 0, 1]); axis.push(h.j.nodes[bones[s + 1]].translation || [0, 0, 0]);
    }
    const rig = { ...rigOf(id, kind) }; if (opts.inertia !== undefined) rig.Inertia = opts.inertia;
    if (process.env.SB_RIG_SET) for (const kv of process.env.SB_RIG_SET.split(',')) { const [k, v] = kv.split('='); rig[k] = +v; }   // try settings: SB_RIG_SET=Gravity=1.2,CalfR=0.16
    const mask = rig.Mask ? rig.Mask : MASK[kind];
    const caps = bodies.filter((b) => b.g & mask).map((b) => ({ ...b, R: b.g === G.Thighs && rig.ThighR > 0 ? rig.ThighR : b.g === G.Calves && rig.CalfR > 0 ? rig.CalfR : b.r + rig.Inflate }));
    const extra = [];
    for (const s of ["l", "r"]) { const fo = idx("foot_" + s), ba = idx("ball_" + s); if (fo >= 0 && ba >= 0 && rig.FootR > 0) extra.push({ a: fo, b: ba, R: rig.FootR }); }
    if (idx("pelvis") >= 0 && rig.HipR > 0) extra.push({ a: idx("pelvis"), b: idx("pelvis"), R: rig.HipR });
    groups.push({ kind, joints, anchors, rig, caps: caps.concat(extra), ground: !!(mask & G.Ground), solver: new Solver(parent, anchor, lpos, lrot, axis, rig), list });
  }
  return { groups, bodies, chains };
}

// world matrices with the simulated sb_ joints written back (children re-derived from the parents)
// The game's ground clamp (Client/BodyPhysics.Clamp, RigProfiles.LegacyGroundClamp): the body of a listed hero is lifted so its
// lowest head, trunk or arm collider sits on the floor. Without it the preview had Nettle's tail root 17 cm lower than the game.
let CLAMPED = null;
function groundClamp(id, rig, world) {
  if (!CLAMPED) { const src = fs.readFileSync(path.join(ASSETS, "Core", "Rig", "RigProfiles.cs"), "utf8"), m = src.match(/LegacyGroundClamp\s*=\s*new HashSet<string>\s*\{([^}]*)\}/); CLAMPED = new Set(m ? [...m[1].matchAll(/"([a-z_]+)"/g)].map((x) => x[1]) : []); }
  if (!CLAMPED.has(id)) return 0;
  let low = 0;
  for (const b of rig.bodies) if (/^(head|neck|chest|spine|hips|upperarm|lowerarm)/.test(b.name)) low = Math.min(low, Math.min(world[b.a][13], b.b >= 0 ? world[b.b][13] : 1e9) - b.r);
  if (low < 0) for (const w of world) if (w) w[13] -= low;
  return -low;
}
function applySprings(h, world, rig, carry, kinematic, stats) {
  for (const g of rig.groups) {
    const aRot = g.anchors.map((a) => m2q(world[a])), aPos = g.anchors.map((a) => mpos(world[a]));
    const caps = g.caps.map((c) => ({ A: mpos(world[c.a]), B: c.b >= 0 ? mpos(world[c.b]) : mpos(world[c.a]), R: c.R }));
    if (g.ground) caps.push({ A: [0, -GROUND_R, 0], B: [0, -GROUND_R, 0], R: GROUND_R });
    if (carry) g.solver.carry(carry.r, carry.t);
    if (g.rig.HoldThighR > 0 && g.rig.HoldCalfR > 0) {   // the legs for a gown that holds them (SpringBones feeds the same bones)
       const ix = (n) => h.names.indexOf(n), W = (n) => mpos(world[ix(n)]); const o = W('pelvis'), an = mul(add(W('foot_l'), W('foot_r')), 0.5); const kn = mul(add(W('calf_l'), W('calf_r')), 0.5);
      const R = g.rig; g.solver.legs = { o, u: nrm(sub(mul(add(an, kn), 0.5), o)), caps: ['l', 'r'].flatMap((d) => [{ A: W('thigh_' + d), B: W('calf_' + d), R: R.HoldThighR }, { A: W('calf_' + d), B: W('foot_' + d), R: R.HoldCalfR }]) }; }
    g.solver.update(STEP, aRot, aPos, caps, kinematic);
    // write back: chain joints in order, then everything below them
    const set = new Set(g.joints);
    g.joints.forEach((ji, k) => { const p = h.parent[ji]; const n = h.j.nodes[ji]; world[ji] = mmul(world[p], trs(n.translation || [0, 0, 0], g.solver.local[k], n.scale || [1, 1, 1])); });
    for (const bones of g.list) { const tipI = bones[bones.length - 1]; const p = h.parent[tipI]; const n = h.j.nodes[tipI]; if (!set.has(tipI)) world[tipI] = mmul(world[p], trs(n.translation || [0, 0, 0], n.rotation || [0, 0, 0, 1], n.scale || [1, 1, 1])); }
    if (stats && g.solver.tip) {
      for (let k = 0; k < g.joints.length; k++) {
        const sw = len(sub(g.solver.tip[k], g.solver.restTip[k])); if (sw > stats.swing) stats.swing = sw;
        const hp = g.solver.head[k]; if (hp[1] < stats.low) stats.low = hp[1];
        for (const c of caps) { if (c.R > 100) continue; const ab = sub(c.B, c.A), abl = dot(ab, ab); const t = abl > 1e-12 ? Math.max(0, Math.min(1, dot(sub(g.solver.tip[k], c.A), ab) / abl)) : 0; const dd = c.R - len(sub(g.solver.tip[k], add(c.A, mul(ab, t)))); if (dd > stats.inside) stats.inside = dd; }
      }
    }
  }
}
function skinAll(h, world) {
  const jm = h.joints.map((ji, k) => mmul(world[ji], h.ibm.subarray(k * 16, k * 16 + 16)));
  const out = new Float64Array(h.nv * 3), P = h.P, J = h.J, W = h.W;
  for (let v = 0; v < h.nv; v++) {
    const x = P[v * 3], y = P[v * 3 + 1], z = P[v * 3 + 2]; let ox = 0, oy = 0, oz = 0;
    for (let k = 0; k < 4; k++) { const w = W[v * 4 + k]; if (w <= 0) continue; const m = jm[J[v * 4 + k]]; ox += w * (m[0] * x + m[4] * y + m[8] * z + m[12]); oy += w * (m[1] * x + m[5] * y + m[9] * z + m[13]); oz += w * (m[2] * x + m[6] * y + m[10] * z + m[14]); }
    out[v * 3] = ox; out[v * 3 + 1] = oy; out[v * 3 + 2] = oz;
  }
  return out;
}

// ---------- rendering: fixed camera per view, back faces culled like the hero shader (L035), floor drawn (L043) ----------
export const VIEWS = { front: [0, 8], back: [180, 8], side_l: [90, 5], side_r: [-90, 5], battle_l: [70, 33], battle_r: [-70, 33], q_bl: [145, 12], q_br: [-145, 12], top: [180, 70], top_s: [90, 70], top_f: [0, 70] };
function camera(view, S, ctr, rad) {
  const [azd, eld] = VIEWS[view]; const az = azd * Math.PI / 180, el = eld * Math.PI / 180;
  const fwd = [-Math.sin(az) * Math.cos(el), -Math.sin(el), -Math.cos(az) * Math.cos(el)], right = [Math.cos(az), 0, -Math.sin(az)];
  const up = mul(cross(fwd, right), -1);
  return { fwd, right, up, ctr, scl: S / (2.3 * rad), S };
}
const LIGHT = nrm([0.35, 0.8, 0.5]);
function render(h, P, alb, cam, offX = 0) {
  const { fwd, right, up, ctr, scl, S } = cam, nv = h.nv;
  const img = new Uint8Array(S * S * 3), zb = new Float64Array(S * S).fill(Infinity);
  for (let o = 0; o < S * S; o++) { img[o * 3] = 204; img[o * 3 + 1] = 212; img[o * 3 + 2] = 204; }   // exact in the GIF colour cube
  const pv = new Float64Array(nv * 3), proj = (p) => { const q = sub(p, ctr); return [S / 2 + dot(q, right) * scl, S * 0.5 - dot(q, up) * scl, dot(q, fwd)]; };
  // floor grid (holder y = 0), 4 m square, lines every 0.25 m; the hero's carry offset slides it under the feet
  for (let gx = -2; gx <= 2.001; gx += 0.25) for (let s = 0; s < 400; s++) {
    for (const p of [[gx - offX, 0, -2 + s / 100], [-2 + s / 100 - offX, 0, gx]]) { const [x, y, z] = proj(p); const xi = Math.round(x), yi = Math.round(y); if (xi < 0 || yi < 0 || xi >= S || yi >= S) continue; const o = yi * S + xi; if (z < zb[o]) { zb[o] = z + 1e-3; img[o * 3] = 153; img[o * 3 + 1] = 170; img[o * 3 + 2] = 153; } }
  }
  for (let v = 0; v < nv; v++) { const [x, y, z] = proj([P[v * 3], P[v * 3 + 1], P[v * 3 + 2]]); pv[v * 3] = x; pv[v * 3 + 1] = y; pv[v * 3 + 2] = z; }
  const I = h.I;
  for (let t = 0; t < I.length; t += 3) {
    const A = I[t], B = I[t + 1], C = I[t + 2];
    const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
    const n = cross(e1, e2), nl = len(n); if (nl < 1e-14 || dot(n, fwd) > 0) continue;
    const ax = pv[A * 3], ay = pv[A * 3 + 1], az = pv[A * 3 + 2], bx = pv[B * 3], by = pv[B * 3 + 1], bz = pv[B * 3 + 2], cx = pv[C * 3], cy = pv[C * 3 + 1], cz = pv[C * 3 + 2];
    const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-12) continue;
    const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx))), x1 = Math.min(S - 1, Math.ceil(Math.max(ax, bx, cx))), y0 = Math.max(0, Math.floor(Math.min(ay, by, cy))), y1 = Math.min(S - 1, Math.ceil(Math.max(ay, by, cy)));
    const shade = 0.5 + 0.5 * Math.max(0, dot(n, LIGHT) / nl);
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const px = x + 0.5, py = y + 0.5, l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, l3 = 1 - l1 - l2;
      if (l1 < 0 || l2 < 0 || l3 < 0) continue;
      const z = l1 * az + l2 * bz + l3 * cz, o = y * S + x; if (z >= zb[o]) continue; zb[o] = z;
      let r = 175, g = 175, b = 175;
      if (alb && h.onTex[A]) {
        const u = l1 * h.UV[A * 2] + l2 * h.UV[B * 2] + l3 * h.UV[C * 2], vv = l1 * h.UV[A * 2 + 1] + l2 * h.UV[B * 2 + 1] + l3 * h.UV[C * 2 + 1];
        const tx = Math.min(alb.w - 1, Math.max(0, Math.floor((u - Math.floor(u)) * alb.w))), ty = Math.min(alb.h - 1, Math.max(0, Math.floor((vv - Math.floor(vv)) * alb.h)));
        const q = (ty * alb.w + tx) * 4; r = alb.d[q]; g = alb.d[q + 1]; b = alb.d[q + 2];
      }
      img[o * 3] = Math.min(255, r * shade + 12); img[o * 3 + 1] = Math.min(255, g * shade + 12); img[o * 3 + 2] = Math.min(255, b * shade + 12);
    }
  }
  return img;
}

// ---------- tiny text (5x7) and GIF writer ----------
const FONT = { "0": "eaaae", "1": "4c444", "2": "e2e8e", "3": "e2e2e", "4": "aae22", "5": "e8e2e", "6": "e8eae", "7": "e2222", "8": "eaeae", "9": "eae2e", " ": "00000", "-": "00e00", ".": "00004", ":": "04040", "_": "0000e", "/": "22488", "+": "04e40", "%": "a248a", "(": "48884", ")": "42224", "=": "0e0e0" };
for (const [c, rows] of Object.entries({ A: "4aeaa", B: "caeac", C: "e888e", D: "caaac", E: "e8c8e", F: "e8c88", G: "e8aae", H: "aaeaa", I: "e444e", J: "2222e", K: "aacaa", L: "8888e", M: "aeeaa", N: "eaaaa", O: "eaaae", P: "eae88", Q: "eaae2", R: "eacaa", S: "e8e2e", T: "e4444", U: "aaaae", V: "aaaa4", W: "aaeea", X: "aa4aa", Y: "aa444", Z: "e248e" })) { FONT[c] = rows; FONT[c.toLowerCase()] = rows; }
function text(img, S, W, x, y, s, col = [20, 20, 20], scale = 2) {
  for (const ch of String(s)) {
    const g = FONT[ch] || FONT[" "];
    for (let r = 0; r < 5; r++) { const bits = parseInt(g[r], 16); for (let c = 0; c < 4; c++) if (bits & (8 >> c)) for (let dy = 0; dy < scale; dy++) for (let dx = 0; dx < scale; dx++) { const px = x + c * scale + dx, py = y + r * scale + dy; if (px >= 0 && py >= 0 && px < W && py < S) { const o = (py * W + px) * 3; img[o] = col[0]; img[o + 1] = col[1]; img[o + 2] = col[2]; } } }
    x += 4 * scale + scale;
  }
}
function gif(frames, W, H, delayCs) {
  // fixed 6x7x6 colour cube; LZW min code size 8
  const pal = []; for (let r = 0; r < 6; r++) for (let g = 0; g < 7; g++) for (let b = 0; b < 6; b++) pal.push([r * 51, Math.round(g * 42.5), b * 51]);
  while (pal.length < 256) pal.push([0, 0, 0]);
  const out = []; const w16 = (v) => out.push(v & 255, v >> 8);
  out.push(...Buffer.from("GIF89a")); w16(W); w16(H); out.push(0xf7, 0, 0); for (const c of pal) out.push(...c);
  out.push(0x21, 0xff, 11, ...Buffer.from("NETSCAPE2.0"), 3, 1, 0, 0, 0);
  for (const f of frames) {
    out.push(0x21, 0xf9, 4, 0, delayCs & 255, delayCs >> 8, 0, 0, 0x2c); w16(0); w16(0); w16(W); w16(H); out.push(0);
    const px = new Uint8Array(W * H);
    for (let i = 0; i < W * H; i++) { const x = i % W, y = (i / W) | 0, d = ((x & 1) ^ (y & 1)) ? 0.25 : -0.25; const r = Math.min(5, Math.max(0, Math.round(f[i * 3] / 51 + d))), g = Math.min(6, Math.max(0, Math.round(f[i * 3 + 1] / 42.5 + d))), b = Math.min(5, Math.max(0, Math.round(f[i * 3 + 2] / 51 + d))); px[i] = r * 42 + g * 6 + b; }
    out.push(8); const bytes = []; let cur = 0, nb = 0; const emit = (code, size) => { cur |= code << nb; nb += size; while (nb >= 8) { bytes.push(cur & 255); cur >>= 8; nb -= 8; } };
    let dict = new Map(), size = 9, next = 258; emit(256, size); let prefix = px[0];
    for (let i = 1; i < px.length; i++) {
      const k = prefix * 256 + px[i], hit = dict.get(k);
      if (hit !== undefined) { prefix = hit; continue; }
      emit(prefix, size); if (next < 4096) { dict.set(k, next++); if (next > (1 << size) && size < 12) size++; } else { emit(256, size); dict = new Map(); size = 9; next = 258; }
      prefix = px[i];
    }
    emit(prefix, size); emit(257, size); if (nb > 0) bytes.push(cur & 255);
    for (let i = 0; i < bytes.length; i += 255) { const c = bytes.slice(i, i + 255); out.push(c.length, ...c); } out.push(0);
  }
  out.push(0x3b); return Buffer.from(out);
}
function writePng(file, img, W, H) { const p = new PNG({ width: W, height: H }); for (let i = 0; i < W * H; i++) { p.data[i * 4] = img[i * 3]; p.data[i * 4 + 1] = img[i * 3 + 1]; p.data[i * 4 + 2] = img[i * 3 + 2]; p.data[i * 4 + 3] = 255; } fs.writeFileSync(file, PNG.sync.write(p)); }

// ---------- clips per hero ----------
function clipsFor(id) {
  const f = path.join(HERE, "clipcheck.txt"); let set = [];
  if (fs.existsSync(f)) { const l = fs.readFileSync(f, "utf8").split(/\r?\n/).find((x) => x.split(" ")[0] === id); if (l) set = l.trim().split(" ").slice(1); }
  const idle = set[0] || "Idle_Loop", run = set.find((c) => /Jog|Run|Walk_Formal/.test(c)) || "Jog_Fwd_Loop";
  const strike = set.find((c) => /Attack|Punch_Cross|Punch_Jab|Thrust|Shoot|Ult_/.test(c) && !/Enter/.test(c)) || "Sword_Attack";
  return [idle, run, strike, "Hit_Chest", "Death01", "Interact"];   // Interact = the victory beat the battle plays on a win (Win())
}

export function simulate(id, opts = {}) {
  const file = opts.glb || path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`);
  const h = loadAllPrims(file), alb = albedoOf(file), rig = buildRig(h, id, opts);
  const clips = opts.clips || clipsFor(id), views = opts.views || ["back", "battle_l", "front"], S = opts.size || 260;
  const clipLen = Object.fromEntries(readGlb(path.join(HERE, "ubc_anims.glb")).animations.map((a) => [a.name, 0]));
  const R = readGlb(path.join(HERE, "ubc_anims.glb")); for (const a of R.animations) { let m = 0; for (const s of a.samplers) { const t = R.acc(s.input); m = Math.max(m, t[t.length - 1]); } clipLen[a.name] = m; }
  // camera: fixed per hero from the bind-pose bounds (so every frame of every clip uses one framing)
  let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9]; for (let v = 0; v < h.nv; v++) for (let c = 0; c < 3; c++) { const x = h.P[v * 3 + c]; if (x < mn[c]) mn[c] = x; if (x > mx[c]) mx[c] = x; }
  const height = Math.max(0.6, mx[1]); const ctr = [0, height * 0.5, 0], rad = Math.max(height * 0.62, 0.55);
  const cams = Object.fromEntries(views.map((v) => [v, camera(v, S, ctr, rad)]));
  const out = { id, file: path.basename(file), joints: rig.groups.reduce((s, g) => s + g.joints.length, 0), kinds: Object.fromEntries(rig.groups.map((g) => [g.kind, g.joints.length])), clips: {} };
  const frames = {}; for (const v of views) frames[v] = {};
  // warm-up: the idle for 1 s (the solver settles from rest, as the game's first frames do)
  const kin = !!opts.noSpring;
  const idle = clips[0];
  for (let s = 0; s < 60; s++) { const w = poseWorld(h, idle, ((s * STEP) % (clipLen[idle] || 1)) / (clipLen[idle] || 1)); applySprings(h, w, rig, null, kin, null); }
  for (const clip of clips) {
    if (!(clip in clipLen)) { console.error(`  no clip ${clip}`); continue; }
    const L = clipLen[clip] || 1, loop = /Loop|Idle/.test(clip), dur = loop ? Math.max(2 * L, 1.6) : L + 0.5;
    const st = { swing: 0, inside: 0, low: 9 }; let x = 0, lastX = 0;
    for (const v of views) frames[v][clip] = [];
    const nSteps = opts.tour ? opts.tour * 6 : Math.round(dur / STEP);
    for (let s = 0; s < nSteps; s++) {
      const t = s * STEP; let u = loop ? (t % L) / L : Math.min(1, t / L);
      if (opts.tour) { const F = [0.08, 0.24, 0.41, 0.57, 0.74, 0.9]; u = F[Math.min(5, Math.floor(s / opts.tour))]; }   // the clip tour: six frozen poses, opts.tour solver steps each
      const world = poseWorld(h, clip, u);
      groundClamp(id, rig, world);
      // battle motion of the holder (--carry): run-in at 2.6 m/s along +z (hero faces +z), knockback 0.2 m back on a hit
      if (opts.carry) {
        if (/Jog|Run|Walk/.test(clip)) x = 2.6 * t;
        else if (/Hit/.test(clip)) { const k = t < 0.08 ? 1 - (1 - t / 0.08) ** 2 : t < 0.13 ? 1 : t < 0.43 ? 1 - ((t - 0.13) / 0.3) : 0; x = -0.2 * Math.max(0, k); }
        else x = 0;
      }
      const d = opts.carry ? { r: [0, 0, 0, 1], t: [0, 0, -(x - lastX)] } : null; lastX = x;   // the holder moved +dx: a world-still point moves -dx
      applySprings(h, world, rig, d, kin, st);
      if (s % 2 === 0) {
        const P = skinAll(h, world);
        if (opts.onFrame) opts.onFrame({ h, P, clip, step: s, world });
        for (const v of views) {
          // the camera follows the hero (the floor slides) so the cloth motion stays in frame
          const img = render(h, P, alb, cams[v], 0);
          text(img, S, S, 6, 6, `${id} ${clip}`, [30, 30, 30], 2); text(img, S, S, 6, S - 18, `${v} ${opts.label || (kin ? "no springs" : "springs")}`, [60, 60, 60], 2);
          frames[v][clip].push(img);
        }
      }
    }
    out.clips[clip] = { swing_cm: +(st.swing * 100).toFixed(1), inside_cm: +(st.inside * 100).toFixed(1), low_m: st.low === 9 ? null : +st.low.toFixed(3) };
  }
  return { out, frames, S, views };
}

function main() {
  const a = process.argv.slice(2); if (!a.length) { console.error("usage: node gear_sim.mjs HERO [--glb F] [--clips A,B] [--views a,b] [--out DIR] [--size N] [--no-spring] [--carry] [--label T]"); process.exit(1); }
  const id = a[0], opt = (k) => { const i = a.indexOf(k); return i > 0 ? a[i + 1] : undefined; };
  const opts = { glb: opt("--glb"), clips: opt("--clips")?.split(","), views: opt("--views")?.split(","), size: opt("--size") ? +opt("--size") : undefined, noSpring: a.includes("--no-spring"), carry: a.includes("--carry"), label: opt("--label"), tour: opt("--tour") ? +opt("--tour") : 0, inertia: opt("--inertia") !== undefined ? +opt("--inertia") : undefined };
  const dir = opt("--out") || path.join("gear_out", id); fs.mkdirSync(dir, { recursive: true });
  const t0 = Date.now(); const { out, frames, S, views } = simulate(id, opts);
  for (const v of views) {
    const cells = [];
    for (const [clip, fr] of Object.entries(frames[v])) { fs.writeFileSync(path.join(dir, `${clip}_${v}.gif`), gif(fr, S, S, 3)); for (let i = 0; i < fr.length; i += 4) cells.push(fr[i]); }
    const cols = 10, rows = Math.ceil(cells.length / cols), W = cols * S, H = rows * S, img = new Uint8Array(W * H * 3).fill(255);
    cells.forEach((c, k) => { const ox = (k % cols) * S, oy = Math.floor(k / cols) * S; for (let y = 0; y < S; y++) img.set(c.subarray(y * S * 3, (y + 1) * S * 3), ((oy + y) * W + ox) * 3); });
    writePng(path.join(dir, `sheet_${v}.png`), img, W, H);
  }
  fs.writeFileSync(path.join(dir, "metrics.json"), JSON.stringify(out, null, 1));
  console.log(JSON.stringify(out), `${((Date.now() - t0) / 1000).toFixed(1)} s`);
}
if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) main();

// One still per view (idle at 30%, no springs) for roster grids: what a hero wears, from behind and the side.
export function still(id, views = ["back", "side_l"], S = 200, label = true) {
  const file = path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`);
  const h = loadAllPrims(file), alb = albedoOf(file);
  let mx = 0; for (let v = 0; v < h.nv; v++) mx = Math.max(mx, h.P[v * 3 + 1]);
  const height = Math.max(0.6, mx), ctr = [0, height * 0.5, 0], rad = Math.max(height * 0.56, 0.5);
  const P = skinAll(h, poseWorld(h, clipsFor(id)[0], 0.3));
  return views.map((v) => { const img = render(h, P, alb, camera(v, S, ctr, rad)); if (label) text(img, S, S, 4, 4, id, [20, 20, 20], 2); return img; });
}
export { writePng, gif };
export function bindWorld(h) { return poseWorld(h, null, 0); }
