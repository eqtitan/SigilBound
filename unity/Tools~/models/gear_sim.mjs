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
//     --views a,b       cameras (default back,battle_l,front): front back side_l side_r battle_l battle_r (el 33, az +-70) q_bl q_br low_f low_l low_r (el 2: grazing the floor, lower than any game camera; the views are orthographic, so below 0 looks up from under the floor)
//     --out DIR         output folder (default gear_out/HERO)
//     --size N          cell size in px (default 260)
//     --no-spring       sb_ chains held at their animated rest (the "before" of a chain change, or a hero without chains)
//     --carry           move the hero like the battle does (run-in 2.6 m/s in Jog/Run, hit knockback 0.2 m) and pass that motion
//                       to the solver as world inertia (SpringRig.Inertia; GEAR_PHYSICS.md 5)
//     --label TEXT      caption on every frame
// Writes: <clip>_<view>.gif (30 fps, real time), sheet_<view>.png (every 4th frame of every clip), metrics.json:
//   per clip: swing (largest tip move away from its animated rest, cm: ~0 = the item is rigid), inside (deepest chain joint
//   inside a body collider it should slide off, cm), low (lowest simulated node, m), slide (how far a chain end on the
//   floor travels while its chain root is still, cm: the FloorGrip proof), and per-kind joint counts.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { loadHero, poseWorld, poseMix, readGlb } from "./tear_check.mjs";
import { bodyRule, bodyLift } from "./sunk_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const ASSETS = path.join(HERE, "..", "..", "Assets", "Sigilbound");
const STEP = 1 / 60, PASSES = 2, GROUND_R = 1000;

// ---------- settings read from the C# sources (single source of truth) ----------
const KINDS = ["skirt", "cape", "tail", "softwings", "hair", "ears", "sash", "pouch", "chain", "banner"];
export const kindOf = (k) => k < 20 ? "skirt" : k < 30 ? "cape" : k < 35 ? "tail" : k < 40 ? "softwings" : k < 50 ? "hair" : k < 55 ? "ears" : k < 60 ? "sash" : k < 64 ? "pouch" : k < 67 ? "chain" : k >= 70 && k < 80 ? "softwings" : "banner";   // Core/Rig/RigChains.cs (70-79: soft wing again, L367)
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
const MENU_EASE = 0.15, LIE_CAP = 2, LIE_SLOPE = 0.7;
const LIE_FROM = 0.3, LIE_TO = 0.9;   // Core/SpringSolver.LieFrom / LieTo
const BASE = { HangItem: 0, Stiffness: 1.5, Drag: 0.45, Gravity: 0, JointRadius: 0.03, MaxAngle: 0, ThighR: 0, CalfR: 0, FootR: 0, HipR: 0, Inflate: 0, StrikeFold: 0, StrikeFoldDeg: 5, Sweep: 0, Lift: 0, StrikeZig: 0, StrikeGather: 0, Cupped: 0, ArmYield: 0, YieldMargin: 0.03, MenuPose: 0, MenuSquare: 0, MenuSweep: 0, MenuRoll: 0, MenuLift: 0, MenuLowRib: 0, LieSpread: 0, BladeX: 0, BladeY: 0, BladeZ: 0, Mask: 0, FloorBand: 0, Inertia: 0, LieHeight: 0, LayFlat: 0, GravityFrom: 0, GravityFull: 0, SpinCarry: 0, GravityLie: 0, FloorGrip: 0, LieGravity: 0, Hang: 0, Sheet: 0, Segments: 0, Under: 0, StiffnessTip: 0, DragTip: 0, TailR: 0, MaxPull: 0, Flutter: 0, HoldThighR: 0, HoldCalfR: 0, UnderAlong: 0, Wrap: 0, Bow: 0 };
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
// SpringRig.FloorRoll: the roll eases in over the last 8 cm above the floor, and in full once the tangent tips 0.25 (Core/SpringSolver.cs)
const FLOOR_ROLL_BAND = 0.08, FLOOR_ROLL_TIP = 0.25;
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
const LIE_SIN = Math.sin(20 * Math.PI / 180);   // SpringRig.LieGravityFull
export function lieGravityShare(s) { const u = Math.max(0, Math.min(1, s / LIE_SIN)); return u * u * (3 - 2 * u); }
const LAY_RAMP = 0.18, LAY_TIP = 0.25;   // SpringSolver.LayRamp / LayTip (SpringRig.LayBelow, L529)
function turnDir(a, b, t) { const c = Math.max(-1, Math.min(1, dot(a, b))), th = Math.acos(c), s = Math.sin(th); if (s < 1e-3) return t < 0.5 ? a : b; return mul(add(mul(a, Math.sin((1 - t) * th)), mul(b, Math.sin(t * th))), 1 / s); }   // SpringSolver.Turn (L529)
export class Solver {
  constructor(parent, anchor, lpos, lrot, axis, rig) {
    Object.assign(this, { parent, anchor, lpos, lrot, axis, rig });
    this.chainOf = []; this.rootOf = []; parent.forEach((p, i) => { if (p < 0) { this.rootOf.push(i); this.chainOf.push(this.rootOf.length - 1); } else this.chainOf.push(this.chainOf[p]); });
    { const R = this.rootOf.map((i) => lpos[i]), m = [0, 1, 2].map((k) => R.reduce((x, q) => x + q[k], 0) / Math.max(1, R.length)); this.out = R.map((q) => { const d = sub(q, m); return len(d) > 1e-4 ? nrm(d) : null; }); }
    const n = parent.length; this.L = axis.map((a) => Math.max(1e-5, len(a)));
    this.cur = Array(n).fill(null); this.prev = Array(n).fill(null); this.head = Array(n); this.rot = Array(n); this.flat = Array(n).fill(false); this.lie = Array(n).fill(false); this.arot = Array(n);
    this.local = lrot.slice(); this.started = false; this.acc = 0;
    if (rig.FloorRoll > 0) {   // SpringRig.FloorRoll (Core/SpringSolver.cs): each joint's ring tangent (towards the next chain) in its own frame
      const brot = []; this.side = Array(n).fill(null);
      for (let i = 0; i < n; i++) brot[i] = parent[i] < 0 ? lrot[i] : qmul(brot[parent[i]], lrot[i]);
      for (let i = 0; i < n; i++) { const c = this.chainOf[i], r = this.rootOf[c], o = this.out[c]; if (!o) continue; const tg = cross(nrm(qrot(lrot[r], axis[r])), o); if (len(tg) > 0.5) this.side[i] = qrot(qinv(brot[i]), nrm(tg)); }
    }
    // the joint's place down its chain, 0 at the root .. 1 at the last joint (SpringRig.StiffnessTip, Core/SpringSolver.cs)
    const depth = [], root = [], deepest = Array(n).fill(0);
    for (let i = 0; i < n; i++) { depth[i] = parent[i] < 0 ? 0 : depth[parent[i]] + 1; root[i] = parent[i] < 0 ? i : root[parent[i]]; deepest[root[i]] = Math.max(deepest[root[i]], depth[i]); }
    this.down = depth.map((d, i) => (deepest[root[i]] > 0 ? d / deepest[root[i]] : 0));
    { const R = []; this.lieSpan = [0, 0, 0]; for (let i = 0; i < n; i++) { R[i] = parent[i] < 0 ? lrot[i] : qmul(R[parent[i]], lrot[i]); if (root[i] === 0) this.lieSpan = add(this.lieSpan, qrot(qn(R[i]), axis[i])); } this.lieSpanL = Math.max(1e-5, len(this.lieSpan)); }   // the first chain's rest span, root to tip (SpringRig.LieGravity)
    const ord = []; let roots = 0; for (let i = 0; i < n; i++) if (parent[i] < 0) ord[i] = roots++;
    this.chain = root.map((r) => ord[r]); this.flTime = 0; this.flSpeed = 0; this.flTarget = 0;   // SpringRig.Flutter
    this.lay = Array(n).fill(false);
    if (rig.LayFlat > 0) {   // SpringRig.LayFlat (Core/SpringSolver.cs): a root's fan-plane normal from the most spread chain on its anchor
      this.layN = Array(n).fill(null);
      for (let i = 0; i < n; i++) {
        if (parent[i] >= 0) continue;
        const di = nrm(qrot(lrot[i], axis[i])); let best = 2, dj = null, pj = -1;
        for (let j = 0; j < n; j++) { if (j === i || parent[j] >= 0 || anchor[j] !== anchor[i]) continue; const d = nrm(qrot(lrot[j], axis[j])), c = dot(di, d); if (c < best) { best = c; dj = d; pj = j; } }
        const nn = best < 0.98 ? (i < pj ? cross(di, dj) : cross(dj, di)) : [0, 0, 0]; this.layN[i] = len(nn) > 1e-3 ? nrm(nn) : null;
      }
      for (let i = 0; i < n; i++) {   // > 2 chains on one anchor: one plane for all (Core/SpringSolver.cs, Ysabeau's rib fan, L367)
        if (parent[i] >= 0) continue;
        const roots = []; for (let j = 0; j < n; j++) if (parent[j] < 0 && anchor[j] === anchor[i]) roots.push(j);
        if (roots.length <= 2) continue;
        const D = roots.map((j) => nrm(qrot(lrot[j], axis[j]))); let refN = null, bestC = 2, sum = [0, 0, 0];
        for (let a = 0; a < D.length; a++) for (let b = a + 1; b < D.length; b++) { const c = dot(D[a], D[b]); if (c < bestC) { bestC = c; refN = cross(D[a], D[b]); } }
        for (let a = 0; a < D.length; a++) for (let b = a + 1; b < D.length; b++) { const cr = cross(D[a], D[b]); sum = add(sum, dot(cr, refN) >= 0 ? cr : mul(cr, -1)); }
        this.layN[i] = len(sum) > 1e-3 ? nrm(sum) : null;
      }
    }
  }
  strikeZig() { const g = this.rig.StrikeGather || 0; let c = (this.strikeT || 0) / 0.3; c = g > 0 ? Math.max(0, (c - g) / (1 - g)) : c; return c * c * (3 - 2 * c); }   // Core/SpringSolver.StrikeZigAmount
  strikeGather() { const g = this.rig.StrikeGather || 0; let c = g > 0 ? Math.min(1, (this.strikeT || 0) / 0.3 / g) : 1; return c * c * (3 - 2 * c); }   // Core/SpringSolver.StrikeGatherAmount
  setMenu(on) { this.menu = !!on; this.menuT = on && this.rig.MenuPose > 0 ? 1 : 0; }   // Core/SpringSolver.SetMenu
  isLowRib(i) {   // Core/SpringSolver.IsLowRib: each wing's lowest rib, for SpringRig.MenuLowRib
    if (!this.lowRibs) {
      if (!this.sweepSg) return false;
      const low = {}; this.parent.forEach((q, k) => { const sg = this.sweepSg[k]; if (q >= 0 || !sg) return; const y = dot(qrot(this.lrot[k], this.axis[k]), this.upA) / Math.hypot(...this.axis[k]); if (!low[sg] || y < low[sg].y) low[sg] = { y, k }; });
      this.lowRibs = Object.values(low).map((x) => x.k);
    }
    return this.lowRibs.includes(i);
  }
  menuAmount() { const t = this.menuT || 0; return t * t * (3 - 2 * t); }
  strikeAmount() { let c = (this.strikeT || 0) / 0.3; return c * c * (3 - 2 * c); }
  foldAmount() { let a = (this.foldT || 0) / 0.3, b = this.tiltT || 0, c = (this.strikeT || 0) / 0.3; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); c = c * c * (3 - 2 * c); return Math.max(a, b, c); }   // Core/SpringSolver.FoldAmount
  levelBy(nW) {   // Core/SpringSolver.LevelBy: SpringRig.LieSpread levels the fan as she tips over, not only once she is down
    const q = fromTo(nW, [0, nW[1] >= 0 ? 1 : -1, 0]); let t = this.spreadT || 0; t = t * t * (3 - 2 * t); const s = q[3] < 0 ? -1 : 1;
    return qn([q[0] * s * t, q[1] * s * t, q[2] * s * t, 1 - t + q[3] * s * t]);
  }
  zigAmount() { let a = (this.foldT || 0) / 0.3, b = this.tiltT || 0; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); return Math.max(a, b); }   // Core/SpringSolver.ZigAmount: the zig-zag is for lying only; a strike fold keeps each wing one flat panel (L367)
  layChild(restR, i, head) {   // Core/SpringSolver.LayChild: later joints of a folding spar zig-zag back ZigDeg 170 toward the root (L367)
    const zs = this.rig.StrikeZig > 0 && !(this.zigAmount() > 0) ? this.strikeZig() : 0;   // SpringRig.StrikeZig: a strike folds the closed ribs too (L367 pass 10)
    if (!(this.zigAmount() > 0) && !(zs > 0)) return restR;
    let r = i; while (this.parent[r] >= 0) r = this.parent[r];
    const rh = this.head[r], hh = 170 * Math.PI / 360, sn = Math.sin(hh), cs = Math.cos(hh);
    const ax = zs > 0 ? nrm(cross(qrot(restR, this.axis[i]), this.foldBack)) : this.layNow ? [0, 1, 0] : nrm(this.foldN[r]);   // strike: in the plane of her back; not yet laid: about the fan's own normal (L367)
    const qa = qn(qmul([ax[0] * sn, ax[1] * sn, ax[2] * sn, cs], restR)), qb = qn(qmul([-ax[0] * sn, -ax[1] * sn, -ax[2] * sn, cs], restR));
    const ta = sub(add(head, qrot(qa, this.axis[i])), rh), tb = sub(add(head, qrot(qb, this.axis[i])), rh);
    const da = this.layNow ? ta[0] * ta[0] + ta[2] * ta[2] : len(ta), db = this.layNow ? tb[0] * tb[0] + tb[2] * tb[2] : len(tb), sd = (this.foldSide || [])[r] || [0, 0, 0];
    const fold = (Math.abs(da - db) > Math.fround(1e-3) * Math.max(Math.fround(1e-3), Math.max(da, db)) ? da <= db : dot(sub(ta, tb), sd) >= 0) ? qa : qb;   // tie: toward the wing's outer side (Core/SpringSolver.LayChild, L367)
    const t = zs > 0 ? zs : this.zigAmount();
    let b = fold; if (restR[0] * b[0] + restR[1] * b[1] + restR[2] * b[2] + restR[3] * b[3] < 0) b = b.map(x => -x);
    return qn(restR.map((x, k) => x + (b[k] - x) * t));
  }
  // SpringRig.FloorRoll (Core/SpringSolver.FloorRoll): a robe bone low over the floor turns about its own length so its ring tangent
  // (the way to the next chain) lies level. Kneeling and falling the body's lean rolled the chains, the tangent stood near upright and
  // the cloth between two chains went 8 cm under the ground while the bones sat on it (Ansel, build 51215106474, L528)
  floorRoll(i, q, head, next, jr) {
    const s0 = this.side && this.side[i]; if (!s0) return q;
    const f = Math.min(1, Math.max(0, 1 - (next[1] - jr) / FLOOR_ROLL_BAND)) * Math.min(1, this.rig.FloorRoll); if (f <= 0) return q;
    const a = nrm(sub(next, head)); let s = qrot(q, s0); s = nrm(sub(s, mul(a, dot(s, a))));
    let tg = cross(a, [0, 1, 0]); if (len(tg) < 1e-3) return q; tg = nrm(tg); if (dot(tg, s) < 0) tg = mul(tg, -1);
    const k = f * Math.min(1, Math.abs(s[1]) / FLOOR_ROLL_TIP); if (k <= 0) return q;   // a bone near upright: every tangent is near level already
    const ang = Math.atan2(dot(cross(s, tg), a), dot(s, tg)) * k, sn = Math.sin(ang / 2);
    return qn(qmul([a[0] * sn, a[1] * sn, a[2] * sn, Math.cos(ang / 2)], q));
  }
  restOf(pr, i) {   // Core/SpringSolver.RestOf: a swept fan's root turned about the back's vertical (SpringRig.Sweep), eased out while it folds
    const sg = this.parent[i] < 0 && this.sweepSg ? this.sweepSg[i] : 0;
    if (!sg) return qn(qmul(pr, this.lrot[i]));
    const open = 1 - this.foldAmount(), u = this.upA, x = nrm(cross(u, this.backA));
    const m = this.menuAmount(), bk = this.backA;   // SpringRig.MenuPose (Core/SpringSolver.RestOf): shown on a menu, the fans take their menu sweep, roll and lift
    const r = ((this.rig.MenuRoll || 0) + (this.isLowRib(i) ? this.rig.MenuLowRib || 0 : 0)) * m * open * -sg * Math.PI / 360, sr = Math.sin(r);
    const h = ((this.rig.Sweep || 0) + (this.rig.MenuSweep || 0) * m + this.yieldOf(i)) * open * sg * Math.PI / 360, sn = Math.sin(h), l = ((this.rig.Lift || 0) + (this.rig.MenuLift || 0) * m) * open * Math.PI / 360, sl = Math.sin(l);   // Lift: about the back's side axis, its back turning down (fan upright)
    const q = qn(qmul(qmul(qmul(qmul(pr, [bk[0] * sr, bk[1] * sr, bk[2] * sr, Math.cos(r)]), [u[0] * sn, u[1] * sn, u[2] * sn, Math.cos(h)]), [x[0] * sl, x[1] * sl, x[2] * sl, Math.cos(l)]), this.lrot[i]));
    const sq = this.squareRot(pr, open); return sq ? qn(qmul(sq, q)) : q;
  }
  squareRot(pr, open) {   // Core/SpringSolver.SquareRot: SpringRig.Square and Plumb, the open fans held square behind the way she faces and upright
    const S0 = this.rig.Square || 0, S = S0 + ((this.rig.MenuSquare || 0) - S0) * this.menuAmount(), P = this.rig.Plumb || 0; if (!(S > 0 || P > 0) || !this.backA || !(open > 0)) return null;
    const b = qrot(pr, this.backA), hl = Math.hypot(b[0], b[2]); if (hl < 1e-4) return null;
    const lev = Math.min(1, Math.max(0, (hl - 0.5) / 0.3)), fr = Math.min(1, Math.max(0, -b[2] / hl / 0.5));   // not when she lies, not when she has turned round
    const w = open * lev * lev * (3 - 2 * lev) * fr * fr * (3 - 2 * fr); if (!(w > 0)) return null;
    const az = Math.atan2(b[0], -b[2]) * (1 - S * w), el = Math.asin(Math.max(-1, Math.min(1, b[1]))) * (1 - P * w), ce = Math.cos(el);
    return fromTo(b, [Math.sin(az) * ce, Math.sin(el), -Math.cos(az) * ce]);
  }
  // Core/SpringSolver.ArmYield (SpringRig.ArmYield): an open fan swings back about its root, as one piece, just far enough to stay
  // behind the arms and the blade the game feeds in (sweepers: segments), instead of folding shut for the whole strike (L367 pass 18)
  yieldOf(i) { return this.yld && this.parent[i] < 0 && this.sweepSg && this.sweepSg[i] ? this.yld[this.sweepSg[i] > 0 ? 0 : 1] : 0; }
  armYield(aRot, aPos, dt, kinematic) {
    const R = this.rig, n = this.parent.length, u = this.upA, bk = this.backA, D2R = Math.PI / 180, max = R.ArmYield * D2R, m = R.YieldMargin, ss = (x) => { x = Math.max(0, Math.min(1, x)); return x * x * (3 - 2 * x); };
    if (!this.wing) {   // per side, once, in the anchor's space: the roots' mean place, the outward direction, and each rib's rise and sweep (sorted by rise) and reach
      this.wing = [null, null]; this.yld = [0, 0];
      for (let w = 0; w < 2; w++) {
        const roots = []; for (let i = 0; i < n; i++) if (this.parent[i] < 0 && this.sweepSg[i] === (w === 0 ? 1 : -1)) roots.push(i);
        if (!roots.length) continue;
        let c = [0, 0, 0], side = [0, 0, 0]; const dirs = [];
        for (const i of roots) { c = add(c, this.lpos[i]); const d = nrm(qrot(this.lrot[i], this.axis[i])); dirs.push(d); side = add(side, sub(sub(d, mul(u, dot(d, u))), mul(bk, dot(d, bk)))); }
        if (len(side) < 1e-4) continue; side = nrm(side);
        let reach = 0; let ribs = roots.map((i, k) => { const d = dirs[k]; let L = 0; for (let j = i; j < n && (j === i || this.parent[j] >= 0); j++) L += this.L[j]; reach = Math.max(reach, L);
          return [Math.asin(Math.max(-1, Math.min(1, dot(d, u)))), Math.atan2(dot(d, bk), dot(d, side))]; }), rest = ribs.slice(); ribs.sort((x, y) => x[0] - y[0]);
        this.wing[w] = { anchor: this.anchor[roots[0]], c: mul(c, 1 / roots.length), side, ribs, rest, reach, roots, tips: roots.map((i) => { let j = i; while (j + 1 < n && this.parent[j + 1] >= 0) j++; return j; }) };
      }
    }
    const open = 1 - this.foldAmount(), S = this.lying || !this.striking ? [] : this.sweepers || [], live = this.started && !kinematic;
    for (let w = 0; w < 2; w++) {
      const W = this.wing[w]; if (!W) continue;
      const pr = aRot[W.anchor], sq = this.squareRot(pr, open), rf = sq ? qn(qmul(sq, pr)) : pr;
      const hinge = add(aPos[W.anchor], qrot(pr, W.c)), up = qrot(rf, u), back = qrot(rf, bk), side = qrot(rf, W.side), nr = W.ribs.length, was = live ? this.yld[w] * D2R : 0;
      // where the ribs are now: the simulated tips (they sway up to the swing limit off their rest), or the rest with no yield
      let ribs = W.ribs;
      if (live) ribs = W.tips.map((j, k) => { const v = sub(this.cur[j], hinge), a = dot(v, side), b = dot(v, back); return [Math.atan2(dot(v, up), Math.hypot(a, b)), Math.min(Math.atan2(b, a), W.rest[k][1] + ((R.Sweep || 0) * D2R + was) * open)]; }).sort((x, y) => x[0] - y[0]);   // ...or the rest it is being pulled to, whichever is nearer the arm
      const room = max - was; let push = 0, free = 1e9;
      for (const sw of S) for (let pass = 0; pass < (sw.vA ? 2 : 1); pass++) for (let j = 0; j <= YIELD_SAMPLES; j++) {   // where it is, and where it will be YieldLook seconds on
        const t = j / YIELD_SAMPLES, A = pass ? add(sw.A, mul(sw.vA, YIELD_LOOK)) : sw.A, B = pass ? add(sw.B, mul(sw.vB, YIELD_LOOK)) : sw.B, p = add(mul(A, 1 - t), mul(B, t));
        const v = sub(p, hinge), a = dot(v, side), b = dot(v, back), h = dot(v, up), rh = Math.hypot(a, b); if (rh < 1e-4) continue;
        const el = Math.atan2(h, rh); let az0 = el <= ribs[0][0] ? ribs[0][1] : ribs[nr - 1][1];   // the sail's own sweep at this height: between the two ribs either side
        for (let q = 0; q + 1 < nr; q++) if (el > ribs[q][0] && el <= ribs[q + 1][0]) { const f = (el - ribs[q][0]) / Math.max(1e-6, ribs[q + 1][0] - ribs[q][0]); az0 = ribs[q][1] + (ribs[q + 1][1] - ribs[q][1]) * f; }
        const dr = Math.atan2(sw.R, rh), dl = Math.atan2(sw.R + m, rh), ex = Math.max(ribs[0][0] - el, el - ribs[nr - 1][0]), r3 = Math.hypot(rh, h);
        const wg = ss((rh - YIELD_AXIS0) / (YIELD_AXIS1 - YIELD_AXIS0)) * (1 - ss((ex - dr) / (dl - dr))) * (1 - ss((r3 - W.reach - sw.R) / m)); if (!(wg > 0)) continue;   // not at the hinge, not above or below the sail, not past its edge
        const az = Math.atan2(b, a), d = az + dl - az0;
        if (d <= 0) { free = Math.min(free, -d / wg); continue; }
        const past = az - (az0 + room);   // past the furthest sweep: between the wings, nothing to clear
        push = Math.max(push, (past > 0 ? room * (1 - ss(past / YIELD_PAST)) : Math.min(d, room)) * wg);
      }
      const pushD = push / D2R, freeD = free / D2R;
      const now = !live ? Math.min(R.ArmYield, pushD) : pushD > 1e-3 ? Math.min(R.ArmYield, this.yld[w] + Math.min(pushD, YIELD_RISE * dt)) : Math.max(0, this.yld[w] - Math.min(freeD, this.yld[w] * Math.min(1, YIELD_FALL * dt)));
      const d = (now - this.yld[w]) * open * (w === 0 ? 1 : -1) * D2R; this.yld[w] = now;
      if (d !== 0 && live) {   // the simulated tails turn with it: the swing is the arm's push, not a spring catching up
        const q = [up[0] * Math.sin(d / 2), up[1] * Math.sin(d / 2), up[2] * Math.sin(d / 2), Math.cos(d / 2)];
        for (let i = 0; i < n; i++) { let r = i; while (this.parent[r] >= 0) r = this.parent[r]; if (!W.roots.includes(r) || !this.cur[i]) continue; this.cur[i] = add(hinge, qrot(q, sub(this.cur[i], hinge))); this.prev[i] = add(hinge, qrot(q, sub(this.prev[i], hinge))); }
      }
    }
  }
  layRot(aR, restR, i) {   // Core/SpringSolver.LayRot: flat, then folded down the back once Lying (FoldTime 0.3 s, FoldDeg 5, L367)
    const nW = qrot(aR, this.layN[i]), lv = this.spreadT > 0 ? this.levelBy(nW) : this.layNow ? fromTo(nW, [0, nW[1] >= 0 ? 1 : -1, 0]) : [0, 0, 0, 1], flat = qn(qmul(lv, restR));   // not yet laid: no levelling (L367)
    (this.foldN ||= [])[i] = nW;
    if (!(this.foldAmount() > 0)) return flat;
    const dt = (u, v) => u[0] * v[0] + u[1] * v[1] + u[2] * v[2], nA = this.layN[i], d = qrot(this.lrot[i], this.axis[i]);
    let down = mul(this.upA, -1); down = nrm(sub(down, mul(nA, dt(down, nA))));
    let side = sub(d, mul(nA, dt(d, nA))); side = sub(side, mul(down, dt(side, down))); const sl = len(side); side = sl > 1e-4 ? mul(side, 1 / sl) : [0, 0, 0];
    (this.foldSide ||= [])[i] = qrot(aR, side);   // model space, LayChild's tie-break (Core/SpringSolver.LayRot)
    if (this.backA) this.foldBack = qrot(aR, this.backA);   // model space, the strike zig-zag's plane (Core/SpringSolver.LayRot)
    const a = (this.zigAmount() > 0 ? 5 : this.rig.StrikeFoldDeg) * Math.PI / 180;
    let fA = nrm(add(mul(down, Math.cos(a)), mul(side, Math.sin(a))));
    if (!(this.zigAmount() > 0) && this.backA) {   // Core/SpringSolver.LayRot: a strike fold aims down her back, not down the fan's plane (L367 pass 9)
      const u = this.upA, b = this.backA, x = nrm([u[1] * b[2] - u[2] * b[1], u[2] * b[0] - u[0] * b[2], u[0] * b[1] - u[1] * b[0]]), sg = dt(side, x) >= 0 ? 1 : -1;
      const dw = qrot([-aR[0], -aR[1], -aR[2], aR[3]], [0, -1, 0]), dn = nrm(add(mul(u, -(1 - STRIKE_WORLD)), mul(dw, STRIKE_WORLD)));   // part world down: a lunge tips her back toward level
      fA = nrm(add(add(mul(dn, Math.cos(a)), mul(x, sg * Math.sin(a))), mul(b, STRIKE_BACK)));
    }
    const fold = qn(qmul(qmul(qmul(lv, aR), fromTo(d, fA)), this.lrot[i]));
    const mix = (p, q, t) => { let b = q; if (p[0] * b[0] + p[1] * b[1] + p[2] * b[2] + p[3] * b[3] < 0) b = b.map(x => -x); return qn(p.map((x, k) => x + (b[k] - x) * t)); };
    if (!(this.zigAmount() > 0) && this.backA && this.rig.StrikeGather > 0) {   // SpringRig.StrikeGather: the fan closes on its top rib first, then the closed fan stows (Core/SpringSolver.LayRot)
      const u = this.upA, x = nrm(cross(u, this.backA)), sgn = (j) => dt(qrot(this.lrot[j], this.axis[j]), x) >= 0 ? 1 : -1; let top = i, best = -2;
      for (let j = 0; j < this.parent.length; j++) { if (this.parent[j] >= 0 || this.anchor[j] !== this.anchor[i] || sgn(j) !== sgn(i)) continue; const c = dt(qrot(this.lrot[j], this.axis[j]), u); if (c > best) { best = c; top = j; } }
      const gA = qrot(this.lrot[top], this.axis[top]), gather = qn(qmul(qmul(qmul(lv, aR), fromTo(d, gA)), this.lrot[i]));
      return mix(mix(flat, gather, this.strikeGather()), fold, this.strikeZig());
    }
    return mix(flat, fold, this.foldAmount());
  }
  // Carry (GEAR_PHYSICS.md 5): the holder moved by `d` (holder space, metres) since the last update; the simulated tails keep
  // their world place (scaled by rig.Inertia), so a run-in trails the cloth back and a knockback flicks it forward.
  carry(r, t, dt = 0) {   // Core/SpringSolver.Carry: a world-still point moves p -> r p + t in holder space
    if (dt > 0 && len(t) <= 0.5 && Math.abs(r[3]) >= Math.cos(60 * Math.PI / 360)) this.flTarget = Math.fround(len(t) / dt);   // SpringRig.Flutter's speed
    const s = this.rig.Inertia || 0; if (s <= 0 || !this.started) return;
    if (len(t) > 0.5 || Math.abs(r[3]) < Math.cos(60 * Math.PI / 360)) return;   // CarryLimit
    const tl = len(t), cap = Math.fround((this.rig.MaxPull || 0) * dt);   // SpringRig.MaxPull: carried travel capped at MaxPull m/s
    if (cap > 0 && tl > cap) t = mul(t, Math.fround(cap / tl));
    for (let i = 0; i < this.cur.length; i++) if (this.cur[i]) {
      this.cur[i] = add(this.cur[i], mul(sub(add(qrot(r, this.cur[i]), t), this.cur[i]), s));
      this.prev[i] = add(this.prev[i], mul(sub(add(qrot(r, this.prev[i]), t), this.prev[i]), s));
    }
  }
  update(dt, aRot, aPos, caps, kinematic) {
    if (this.sweepers) {   // SpringRig.ArmYield: the sweepers' speed since the last update (Core/SpringSolver.Update)
      const P = this.sweepPrev, ok = P && P.length === this.sweepers.length && dt > 1e-4 && dt <= 0.25, cl = (v) => { const l = len(v); return l > YIELD_VMAX ? mul(v, YIELD_VMAX / l) : v; };
      this.sweepers.forEach((q, k) => { q.vA = ok ? cl(mul(sub(q.A, P[k].A), 1 / dt)) : null; q.vB = ok ? cl(mul(sub(q.B, P[k].B), 1 / dt)) : null; });
      this.sweepPrev = this.sweepers.map((q) => ({ A: q.A.slice(), B: q.B.slice() }));
    }
    if (kinematic) { this.solve(aRot, aPos, caps, 0, true); this.started = false; this.prevPose = null; return 0; }
    const blends = INTERP.on && (this.rig.Hang > 0 || this.rig.Sheet > 0 || this.rig.Segments > 0 || this.rig.Under > 0);   // SpringSolver.Blends
    const keep = () => { if (blends) this.prevPose = { r: aRot.map((q) => q.slice()), p: aPos.map((v) => v.slice()), c: caps.map((c) => ({ A: c.A.slice(), B: c.B.slice(), R: c.R })) }; };
    if (!this.started || dt > 0.25 || dt < 0) { this.started = false; this.acc = 0; this.solve(aRot, aPos, caps, STEP, false); this.started = true; keep(); return 1; }
    this.acc += dt; let steps = 0;
    let due = 0; for (let a = this.acc; a >= STEP - 1e-7 && due < 4; a -= STEP) due++;   // Core/SpringSolver.Update: frame-rate independence
    const pv = this.prevPose, blend = blends && pv && due > 1 && pv.c.length === caps.length && pv.r.length === aRot.length;
    while (this.acc >= STEP - 1e-7 && steps < 4) {
      if (blend && steps < due - 1) {
        const t = (steps + 1) / due, L3 = (a, b) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
        const ir = aRot.map((q, i) => { let b = q; const a = pv.r[i]; if (a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0) b = b.map((x) => -x); return qn([0, 1, 2, 3].map((k) => a[k] + (b[k] - a[k]) * t)); });
        this.solve(ir, aPos.map((v, i) => L3(pv.p[i], v)), caps.map((c, i) => ({ A: L3(pv.c[i].A, c.A), B: L3(pv.c[i].B, c.B), R: c.R })), STEP, false);
      } else this.solve(aRot, aPos, caps, STEP, false);
      this.acc -= STEP; steps++;
    }
    if (steps === 4) this.acc = 0;
    if (steps > 0) keep();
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
  underBody(aRot, aPos) {   // Core/SpringSolver.UnderBody: the roots face the floor under a low body (sticky)
    let b = [0, 0, 0], ay = 0, n = 0;
    for (let i = 0; i < this.parent.length; i++) if (this.parent[i] < 0) { b = add(b, qrot(aRot[this.anchor[i]], this.lpos[i])); ay += aPos[this.anchor[i]][1]; n++; }
    const bl = len(b); if (!n || bl < 1e-4) return false;
    let c = b[1] / bl; ay /= n;
    if (this.layN) {   // a LayFlat fan reads the back, not the roots' offset (Core/SpringSolver.UnderBody, L366)
      let r0 = 0; while (r0 < this.parent.length && this.parent[r0] >= 0) r0++;
      const ar = aRot[this.anchor[r0]];
      if (this.backA) c = qrot(ar, this.backA)[1];
    }
    return this.under ? c < -UNDER.exit && ay < UNDER.h + UNDER.band : c < -UNDER.cos && ay < UNDER.h;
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
    let upright = 1;   // Core/SpringSolver.cs upright (SpringRig.Wrap)
    if (this.rig.GravityFull > this.rig.GravityFrom && this.parent.length) {   // upright-only gravity (Core/SpringSolver.cs)
      const h0 = add(aPos[this.anchor[0]], qrot(aRot[this.anchor[0]], this.lpos[0]));
      const u = Math.max(0, Math.min(1, (h0[1] - this.rig.GravityFrom) / (this.rig.GravityFull - this.rig.GravityFrom)));
      let target = u * u * (3 - 2 * u); upright = target;
      if (this.rig.GravityLie > 0) {   // he goes down: the cloth comes down with its root instead of hanging in the air (SpringRig.GravityLie)
        const dy = this.rootY === undefined ? 0 : h0[1] - this.rootY; this.rootY = h0[1];
        if (dy < 0 && dy > -0.2 && this.started && !kinematic) { const f = dy * (1 - target); for (let i = 0; i < this.cur.length; i++) { this.cur[i] = add(this.cur[i], [0, f, 0]); this.prev[i] = add(this.prev[i], [0, f, 0]); } }
      }
      if (this.rig.GravityLie > 0) { const v = Math.max(0, Math.min(1, (this.rig.GravityLie + 0.15 - h0[1]) / 0.15)); target = Math.max(target, v * v * (3 - 2 * v) * 0.2); }   // and back on once he lies (SpringRig.GravityLie)
      this.gf = !this.started || kinematic || this.gf === undefined ? target : this.gf + (target - this.gf) * Math.min(1, dt * 8);
      gf = this.gf;
    }
    const R = this.rig, drag = R.Drag, stiff = R.Stiffness * dt, jr = R.JointRadius; let grav = R.Gravity * dt * gf;
    let fl = 0;   // SpringRig.Flutter, this step (Core/SpringSolver.cs)
    if (R.Flutter > 0 && this.started && !kinematic) {
      this.flSpeed = Math.fround(this.flSpeed + (this.flTarget - this.flSpeed) * Math.min(1, dt * 8)); this.flTime = Math.fround(this.flTime + dt);
      fl = Math.fround(R.Flutter * R.Gravity * dt * (0.2 + 0.05 * this.flSpeed));
    }
    let sag = 0;   // SpringRig.LieGravity (Core/SpringSolver.cs): a pull that comes on only when the chain's first bone points up
    if (R.LieGravity > 0 && this.parent.length) {
      const up = lieGravityShare(qrot(qn(aRot[this.anchor[0]]), this.lieSpan)[1] / this.lieSpanL);
      if (up > 0) { grav += R.LieGravity * up * dt; sag = R.LieGravity * up / Math.max(1e-3, R.Stiffness); }
    }
    if (R.LowHang > 0 && kinematic) sag += R.LowHang * R.Gravity * gf / Math.max(1e-3, R.Stiffness);   // Low quality: hangs where it would come to rest (L474)
    const cosMax = R.MaxAngle > 0 ? Math.cos(R.MaxAngle * Math.PI / 180) : -2, band = R.FloorBand;
    if ((R.Wrap > 0 || R.Bow > 0) && !this.wrapU) this.readWrap();
    if (this.layN && !this.backA) {   // Core/SpringSolver.ReadBack: every path, kinematic too (L367)
      let r0 = 0; while (r0 < this.parent.length && this.parent[r0] >= 0) r0++;
      const ar = aRot[this.anchor[r0]]; let b0 = [0, 0, 0]; for (let i = 0; i < this.parent.length; i++) if (this.parent[i] < 0) b0 = add(b0, this.lpos[i]);
      const up = qrot(qinv(ar), [0, 1, 0]), d = b0[0] * up[0] + b0[1] * up[1] + b0[2] * up[2], h = sub(b0, mul(up, d)), hl = len(h);
      this.upA = mul(up, 1 / len(up));   // always (Core/SpringSolver.ReadBack)
      if (hl > 1e-4) { this.backA = mul(h, 1 / hl); }
      if (this.backA && this.rig.Cupped > 0) for (let i = 0; i < this.parent.length; i++) if (this.parent[i] < 0 && this.layN[i]) this.layN[i] = this.backA;   // SpringRig.Cupped (Core/SpringSolver.ReadBack)
      if (this.backA && (this.rig.Sweep > 0 || this.rig.Lift > 0 || this.rig.Square > 0 || this.rig.Plumb > 0 || this.rig.ArmYield > 0)) {   // Core/SpringSolver.ReadBack: SpringRig.Sweep's turn sign per root
        const u = this.upA, b = this.backA, x = nrm(cross(u, b)); this.sweepSg = this.parent.map(() => 0);
        for (let i = 0; i < this.parent.length; i++) {
          if (this.parent[i] >= 0 || !this.layN[i]) continue;
          const d = qrot(this.lrot[i], this.axis[i]), nA = this.layN[i]; let down = mul(u, -1); down = nrm(sub(down, mul(nA, dot(down, nA))));
          let side = sub(d, mul(nA, dot(d, nA))); side = sub(side, mul(down, dot(side, down))); this.sweepSg[i] = dot(side, x) >= 0 ? -1 : 1;
        }
      }
    }
    this.under = R.Under > 0 && band > 0 && !kinematic ? this.underBody(aRot, aPos) : false;   // SpringRig.Under (Core/SpringSolver.cs)
    let layNow = false;
    if (this.layN) {   // SpringRig.LayFlat delay (Core/SpringSolver.cs LayDelay 0.25 s; kinematic lays at once)
      const hL = R.LieHeight + (this.layOn ? 0.15 : 0);   // LayExit (Core/SpringSolver.cs)
      const low = this.under || this.parent.some((p, j) => p < 0 && add(aPos[this.anchor[j]], qrot(aRot[this.anchor[j]], this.lpos[j]))[1] < hL);
      this.lowT = low ? (this.lowT || 0) + dt : 0; layNow = low && (kinematic || this.under && this.lying || this.layOn || this.lowT >= 0.25 - 1e-4); this.layOn = layNow; this.layNow = layNow;
      const fr = this.parent.findIndex(p => p < 0);
      if (!this.lying && fr >= 0) {   // the tip is measured from her last pose before the clip (Core/SpringSolver: _backT, L367)
        let b0 = [0, 0, 0]; for (let i = 0; i < this.parent.length; i++) if (this.parent[i] < 0) b0 = add(b0, this.lpos[i]);
        const up = qrot(qinv(aRot[this.anchor[fr]]), [0, 1, 0]), h = sub(b0, mul(up, b0[0] * up[0] + b0[1] * up[1] + b0[2] * up[2]));
        if (len(h) > 1e-4) this.backT = mul(h, 1 / len(h));
      }
      const back = this.backT && fr >= 0 ? -qrot(aRot[this.anchor[fr]], this.backT)[1] : 0;   // TiltFrom/TiltTo (L367)
      const spread = R.LieSpread > 0;   // SpringRig.LieSpread: lying, the fan stays open on the ground instead of folding under her
      this.tiltT = this.lying && this.backT && !spread ? Math.max(this.tiltT || 0, Math.min(1, Math.max(0, (back - 0.3) / 0.25))) : 0;
      this.spreadT = spread && this.lying && this.backT ? Math.max(this.spreadT || 0, Math.min(1, Math.max(0, (back - LIE_FROM) / (LIE_TO - LIE_FROM)))) : 0;   // Core/SpringSolver: _spreadT
      this.foldT = this.lying && this.backA && !spread && (layNow || this.foldT > 0) ? (kinematic ? 0.3 : Math.min(0.3, (this.foldT || 0) + dt)) : 0;
      this.strikeT = this.striking && this.rig.StrikeFold > 0 && !this.lying ? (kinematic ? 0.3 : Math.min(0.3, (this.strikeT || 0) + dt * 0.3 / this.rig.StrikeFold)) : kinematic ? 0 : Math.max(0, (this.strikeT || 0) - dt * 0.3 / Math.max(this.rig.StrikeFold, 1e-3));   // SpringRig.StrikeFold
      if (this.rig.MenuPose > 0) this.menuT = this.menu && !this.striking && !this.lying ? (kinematic ? 1 : Math.min(1, (this.menuT || 0) + dt / MENU_EASE)) : kinematic ? 0 : Math.max(0, (this.menuT || 0) - dt / MENU_EASE);   // Core/SpringSolver.MenuEase
    }
    if (R.ArmYield > 0 && this.sweepSg) this.armYield(aRot, aPos, dt, kinematic);   // SpringRig.ArmYield (Core/SpringSolver.ArmYield)
    for (let i = 0; i < this.parent.length; i++) {
      let pr, pp;
      if (this.parent[i] < 0) { pr = aRot[this.anchor[i]]; pp = aPos[this.anchor[i]]; } else { pr = this.rot[this.parent[i]]; pp = this.head[this.parent[i]]; }
      const head = add(pp, qrot(pr, this.lpos[i])), restR = this.restOf(pr, i), L = this.L[i];
      if (band > 0) this.arot[i] = qn(qmul(this.parent[i] < 0 ? aRot[this.anchor[i]] : this.arot[this.parent[i]], this.lrot[i]));
      const boneDir = qrot(restR, this.axis[i]); let restDir = R.HangItem > 0 ? [0, -L, 0] : boneDir;
      const lie = R.LieHeight > 0 && (this.parent[i] < 0 ? head[1] < R.LieHeight : this.lie[this.parent[i]]); this.lie[i] = lie;
      this.lay[i] = !!this.layN && (this.parent[i] < 0 ? !!this.layN[i] && (this.rig.LieSpread > 0 && this.lying ? this.spreadT > 0 : layNow || this.foldAmount() > 0) : this.lay[this.parent[i]]);   // SpringRig.LayFlat
      if (this.lay[i]) {
        let ql = this.parent[i] < 0 ? this.layRot(aRot[this.anchor[i]], restR, i) : this.layChild(restR, i, head), tl = add(head, qrot(ql, this.axis[i]));
        if (this.spreadT > 0) {   // SpringRig.LieSpread (Core/SpringSolver.Solve): every joint at that height over the floor, eased from where the fall left it
          let d = nrm(sub(tl, head));
          const st = this.spreadT * this.spreadT * (3 - 2 * this.spreadT), want = tl[1] < R.LieSpread ? R.LieSpread : Math.min(tl[1], R.LieSpread + (1 - st) * LIE_CAP);   // and down to it as the spread completes
          if (want !== tl[1]) {   // its tip at that height, heading kept
            const dy = Math.max(want < tl[1] ? -LIE_SLOPE : -1, Math.min(1, (want - head[1]) / L)), hl = Math.hypot(d[0], d[2]), k = hl > 1e-4 ? Math.sqrt(1 - dy * dy) / hl : 0;
            d = hl > 1e-4 ? [d[0] * k, dy, d[2] * k] : d;
          }
          ql = qn(qmul(fromTo(qrot(ql, this.axis[i]), d), ql)); tl = add(head, mul(d, L));
        }
        this.prev[i] = tl; this.cur[i] = tl; this.flat[i] = false; if (R.Sheet > 0) (this.rtip ||= [])[i] = tl;
        this.rot[i] = ql; this.head[i] = head; this.local[i] = qn(qmul(qinv(pr), ql)); this.restTip = this.restTip || []; this.restTip[i] = add(head, boneDir); this.tip = this.tip || []; this.tip[i] = tl;
        continue;
      }
      const flat = band > 0 && (this.under || (R.LieHeight > 0 ? lie : head[1] < jr + band && (restDir[1] < 0 || this.parent[i] >= 0 && this.flat[this.parent[i]])));
      this.flat[i] = flat;
      if (flat) {
        const ad = qrot(this.arot[i], this.axis[i]); let hz = [ad[0], 0, ad[2]], hl = len(hz);
        if (this.under && R.UnderAlong > 0 && this.pelvis && hl > 1e-4 * L) {   // SpringRig.UnderAlong (Core/SpringSolver.cs, L454)
          let r = i; while (this.parent[r] >= 0) r = this.parent[r]; const a = aPos[this.anchor[r]], b = [this.pelvis[0] - a[0], 0, this.pelvis[2] - a[2]], bl = len(b);
          if (bl > 1e-4) { const k = Math.min(1, R.UnderAlong); hz = add(mul(hz, (1 - k) / hl), mul(b, k / bl)); hl = len(hz); }
        }
        if (hl > 1e-4 * L) { const sy = Math.min(0.95, Math.max(-0.95, (jr - head[1]) / L)); restDir = mul(add(mul(hz, Math.sqrt(1 - sy * sy) / hl), [0, sy, 0]), L); }
      }
      if (R.Hang > 0 && !flat) restDir = hangDir(restDir, L, R.Hang);   // SpringRig.Hang (Core/SpringSolver.cs)
      if ((R.Wrap > 0 || R.Bow > 0) && !flat && this.wrapN) { const u = this.wrapU[i], k = R.Wrap * u - R.Bow * (1 - Math.min(1, u)); if (k !== 0) restDir = mul(nrm(add(restDir, mul(qrot(aRot[this.anchor[this.rootOf[this.chainOf[i]]]], this.wrapN), k * upright * this.down[i] * L))), L); }   // SpringRig.Wrap (edges and hem in) and Bow (middle out), upright only
      if (R.Sheet > 0) (this.rtip ||= [])[i] = add(head, restDir);
      if (lie && band <= 0 && !kinematic && this.started) {   // hold the animated rest while lying (Core/SpringSolver.cs)
        let e = add(head, restDir);   // snap, as Core/SpringSolver.cs
        this.prev[i] = e; this.cur[i] = e; const qh = qn(qmul(fromTo(boneDir, sub(e, head)), restR));
        this.rot[i] = qh; this.head[i] = head; this.local[i] = qn(qmul(qinv(pr), qh));
        this.restTip = this.restTip || []; this.restTip[i] = add(head, boneDir); this.tip = this.tip || []; this.tip[i] = e; continue;
      }
      let next;
      if (kinematic || !this.started) next = sag > 0 ? add(add(head, restDir), [0, -sag * L, 0]) : add(head, restDir);
      else {
        const sI = R.StiffnessTip > 0 ? (R.Stiffness + (R.StiffnessTip - R.Stiffness) * this.down[i]) * dt : stiff;
        const dI = R.DragTip > 0 ? R.Drag + (R.DragTip - R.Drag) * this.down[i] : drag;
        next = add(add(add(this.cur[i], mul(sub(this.cur[i], this.prev[i]), 1 - dI)), mul(restDir, sI / L)), [0, -grav, 0]);
        if (fl > 0) next = add(next, [0, Math.fround(fl * this.down[i] * this.down[i] * Math.sin(this.flTime * 7.5 - this.down[i] * 3 + this.chain[i] * 1.7)), 0]);
      }
      let laid = false;   // SpringSolver: laid along the floor on Low, past the swing limit by design
      let layW = 0;   // SpringSolver: a gown lies on Low only once the body is down (SpringRig.LayBelow), eased in (L529)
      if (R.FloorRoll > 0) layW = R.LayBelow > 0 ? Math.min(1, Math.max(0, (R.LayBelow - aPos[this.anchor[this.rootOf[this.chainOf[i]]]][1]) / LAY_RAMP)) * Math.min(1, Math.max(0, (jr - next[1]) / (LAY_TIP * L))) : head[1] < jr + 0.5 * L ? 1 : 0;
      if (kinematic && R.LowHang > 0 && (R.FloorGrip > 0 || layW > 0) && !(band > 0) && next[1] < jr) {   // a gown bone only once it is low enough to lie (standing it would flare like a bell)   // Core/SpringSolver: a floor chain lies along the floor on Low (L506)
        let hz = [restDir[0], 0, restDir[2]], hl = Math.hypot(hz[0], hz[2]);
        if (hl < 1e-3 * L && this.parent[i] >= 0) { const pd = this.rot[this.parent[i]] && qrot(this.rot[this.parent[i]], this.axis[this.parent[i]]); if (pd) { hz = [pd[0], 0, pd[2]]; hl = Math.hypot(hz[0], hz[2]); } }
        if (R.FloorRoll > 0) {   // SpringSolver: a gown on the floor lies out along its chain's own direction round the body (as contain keeps it; Ansel Low, Defeat, L528)
          const n0 = this.out[this.chainOf[i]]; if (n0) { const o = qrot(aRot[this.anchor[this.rootOf[this.chainOf[i]]]], n0), ol = Math.hypot(o[0], o[2]); if (ol > 0.3) { hz = [o[0] / ol, 0, o[2] / ol]; hl = 1; } }
        }
        if (hl > 1e-4 * L) { const sy = Math.min(0.95, Math.max(-0.95, (jr - head[1]) / L)), c = Math.sqrt(1 - sy * sy) / hl, lay = add(head, [hz[0] * c * L, sy * L, hz[2] * c * L]); next = layW >= 1 || !(R.FloorRoll > 0) ? lay : add(head, mul(turnDir(nrm(sub(next, head)), nrm(sub(lay, head)), layW), L)); laid = R.FloorRoll > 0; }
      }
      next = add(head, mul(nrm(sub(next, head)), L));
      if (cosMax > -1.5 && !laid) {
        const d = mul(sub(next, head), 1 / L), r = mul(restDir, 1 / L), c = dot(d, r);
        if (c < cosMax) { let perp = nrm(sub(d, mul(r, c))); const sn = Math.sqrt(Math.max(0, 1 - cosMax * cosMax)); if (len(perp) < 0.5) perp = nrm(cross(r, [1, 0, 0])); next = add(head, mul(add(mul(r, cosMax), mul(perp, sn)), L)); }
      }
      const cr = this.collide(next, head, L, jr, flat, caps); next = cr.next; const grounded = cr.grounded;
      const grip = grounded && this.started && !kinematic ? this.rig.FloorGrip : 0;   // friction (SpringRig.FloorGrip)
      if (grip > 0) { const o = this.cur[i]; next = [next[0] + (o[0] - next[0]) * grip, next[1], next[2] + (o[2] - next[2]) * grip]; next = add(head, mul(nrm(sub(next, head)), L)); }
      if (this.rig.HoldThighR > 0 && this.rig.HoldCalfR > 0 && this.legs) next = this.contain(i, head, next, L, aRot, aPos);
      if (this.layN && next[1] < jr) { next = [next[0], jr, next[2]]; next = add(head, mul(nrm(sub(next, head)), L)); }   // LayFlat: tips above the floor before the lay (L364)
      if (!kinematic) { this.prev[i] = this.started ? add(this.cur[i], mul(sub(next, this.cur[i]), grip)) : next; this.cur[i] = next; }
      let q = qn(qmul(fromTo(boneDir, sub(next, head)), restR));
      if (R.HangItem > 0) {   // Core/SpringSolver.Orient: the handle (local X) lies across the forearm
        const d = nrm(sub(next, head)), flat = (v) => sub(v, mul(d, dot(v, d))), have = nrm(flat(qrot(q, [1, 0, 0]))); let grip = flat(qrot(restR, [1, 0, 0])); grip = len(grip) > 0.2 ? nrm(grip) : have;
        this.bar ??= []; const last = this.started && this.bar[i] ? this.bar[i] : grip; if (dot(grip, last) < 0) grip = mul(grip, -1);
        let want = grip, arm = this.arm && this.anchor[i] >= 0 ? cross(nrm(this.arm[this.anchor[i]]), d) : [0, 0, 0]; const w = len(arm);
        if (w > 0.25) { arm = mul(arm, 1 / w); if (dot(arm, last) < 0) arm = mul(arm, -1); const f = Math.min(1, (w - 0.25) / 0.25); want = nrm(add(mul(grip, 1 - f), mul(arm, f))); }
        want = nrm(flat(want)); if (len(want) >= 0.5) { this.bar[i] = want; const hf = 0.5 * Math.atan2(dot(cross(have, want), d), dot(have, want)), sn = Math.sin(hf); q = qn(qmul([d[0] * sn, d[1] * sn, d[2] * sn, Math.cos(hf)], q)); }
      }
      q = this.floorRoll(i, q, head, next, jr);
      this.rot[i] = q; this.head[i] = head; this.local[i] = qn(qmul(qinv(pr), q));
      this.restTip = this.restTip || []; this.restTip[i] = add(head, boneDir); this.tip = this.tip || []; this.tip[i] = next;
    }
    if (R.Sheet > 0 && !kinematic) this.sheetPass(aRot, aPos, caps, jr);
  }
  readWrap() {   // Core/SpringSolver.ReadWrap (SpringRig.Wrap, L454): in anchor space, from the bind layout alone (no bone-axis convention)
    const R = this.rootOf, n = this.parent.length; this.wrapU = Array(n).fill(0); if (R.length < 3) return;
    let a = R[0], b = R[1], best = -1; for (const i of R) for (const j of R) { const d = len(sub(this.lpos[i], this.lpos[j])); if (d > best) { best = d; a = i; b = j; } }
    const e = nrm(sub(this.lpos[b], this.lpos[a])), c = mul(R.reduce((s, i) => add(s, this.lpos[i]), [0, 0, 0]), 1 / R.length);
    let d = R.reduce((s, i) => add(s, qrot(this.lrot[i], this.axis[i])), [0, 0, 0]); d = sub(d, mul(e, dot(d, e))); if (len(d) < 1e-6) return; d = nrm(d);
    let v = mul(c, -1); v = sub(v, mul(e, dot(v, e))); v = sub(v, mul(d, dot(v, d))); if (len(v) < 1e-6) return;
    this.wrapN = nrm(v);   // the sheet's inward normal: towards the anchor, square to the shoulder line and the hang
    const half = best / 2; for (let i = 0; i < n; i++) { const t = dot(sub(this.lpos[this.rootOf[this.chainOf[i]]], c), e) / half; this.wrapU[i] = t * t; }
  }
  collide(next, head, L, jr, flat, caps) {   // Core/SpringSolver.Collide
    let grounded = false; const seg = this.rig.Segments > 0, c01 = (x) => x < 0 ? 0 : x > 1 ? 1 : x;
    for (let it = 0; it < PASSES; it++) for (const cp of caps) {
      if (flat && cp.R < GROUND_R * 0.5) continue;
      const ab = sub(cp.B, cp.A), abl = dot(ab, ab);
      if (seg && cp.R < GROUND_R * 0.5) {
        const d1 = sub(next, head), r0 = sub(head, cp.A), a = dot(d1, d1), f = dot(ab, r0), c1 = dot(d1, r0), b = dot(d1, ab); let su, tu;
        if (abl <= 1e-12) { tu = 0; su = a > 1e-12 ? c01(-c1 / a) : 0; }
        else { const den = a * abl - b * b; su = den > 1e-12 ? c01((b * f - c1 * abl) / den) : 0; tu = (b * su + f) / abl; if (tu < 0) { tu = 0; su = a > 1e-12 ? c01(-c1 / a) : 0; } else if (tu > 1) { tu = 1; su = a > 1e-12 ? c01((b - c1) / a) : 0; } }
        const cpt = add(head, mul(d1, su)), cc = add(cp.A, mul(ab, tu)), sv = sub(cpt, cc), sl = len(sv), sr = cp.R + jr;
        if (sl < sr && su >= 0.25) { const tg = add(cc, mul(sl > 1e-9 ? mul(sv, 1 / sl) : nrm(sub(next, cc)), sr)); next = add(head, mul(nrm(sub(tg, head)), L)); continue; }
      }
      const t = abl > 1e-12 ? Math.max(0, Math.min(1, dot(sub(next, cp.A), ab) / abl)) : 0;
      const c = add(cp.A, mul(ab, t)), rr = cp.R + jr, dv = sub(next, c), dl = len(dv);
      if (dl < rr) { next = add(c, mul(dl > 1e-9 ? mul(dv, 1 / dl) : [0, 0, 0], rr)); next = add(head, mul(nrm(sub(next, head)), L)); if (cp.R >= GROUND_R * 0.5) grounded = true; }
    }
    return { next, grounded };
  }
  sheetPass(aRot, aPos, caps, jr) {   // Core/SpringSolver.SheetPass (SpringRig.Sheet)
    const n = this.parent.length;
    if (!this.pairs) {
      this.pairs = []; let prev = -1;
      for (let i = 0; i <= n; i++) {
        if (i < n && this.parent[i] >= 0) continue;
        if (prev >= 0 && i < n && this.anchor[prev] === this.anchor[i] && len(sub(this.head[prev], this.head[i])) < 0.25) {
          const na = i - prev; let nb = 1; while (i + nb < n && this.parent[i + nb] >= 0) nb++;
          for (let k = 0; k < Math.min(na, nb); k++) this.pairs.push([prev + k, i + k, Math.max(1e-3, len(sub(this.cur[i + k], this.cur[prev + k])))]);
        }
        prev = i;
      }
      return;
    }
    const sh = this.rig.Sheet * 0.5;
    for (const [a, b, d0] of this.pairs) {
      let dv = sub(this.cur[b], this.cur[a]); const d = len(dv);
      if (d > d0 * 1.15 && d > 1e-6) { const corr = mul(dv, (d - d0 * 1.15) / d * sh); this.cur[a] = add(this.cur[a], corr); this.cur[b] = sub(this.cur[b], corr); }
      const rv = sub(this.rtip[b], this.rtip[a]), rl = len(rv);
      if (rl > 1e-6) { const u = mul(rv, 1 / rl); dv = sub(this.cur[b], this.cur[a]); const along = dot(dv, u), mn = d0 * 0.3; if (along < mn) { const push = mul(u, (mn - along) * sh); this.cur[a] = sub(this.cur[a], push); this.cur[b] = add(this.cur[b], push); } }
    }
    for (let i = 0; i < n; i++) {
      if (this.lie[i] && this.rig.FloorBand <= 0 || this.lay[i]) continue;
      let pr, pp; if (this.parent[i] < 0) { pr = aRot[this.anchor[i]]; pp = aPos[this.anchor[i]]; } else { pr = this.rot[this.parent[i]]; pp = this.head[this.parent[i]]; }
      const head = add(pp, qrot(pr, this.lpos[i])), restR = this.restOf(pr, i), L = this.L[i];
      const next = this.collide(add(head, mul(nrm(sub(this.cur[i], head)), L)), head, L, jr, this.flat[i], caps).next;
      this.cur[i] = next; const q = qn(qmul(fromTo(qrot(restR, this.axis[i]), sub(next, head)), restR));
      this.rot[i] = q; this.head[i] = head; this.local[i] = qn(qmul(qinv(pr), q)); this.tip[i] = next;
    }
  }
}
// SpringRig.Hang (Core/SpringSolver.HangDir): a rest direction that points above the drape cone (less than HangDeg below level) is turned
// down toward it by Hang, keeping its heading; one pointing (almost) straight up has no heading and blends to straight down.
export const UNDER = { cos: 0.5, exit: 0.3, h: 0.35, band: 0.1 };   // SpringRig.UnderCos/UnderExit/UnderHeight/UnderBand
// SpringSolver.YieldPast / YieldAxis0 / YieldAxis1 / YieldRise / YieldFall / YieldSamples; SpringBones.BladePommel
export const YIELD_PAST = 30 * Math.PI / 180, YIELD_AXIS0 = 0.03, YIELD_AXIS1 = 0.1, YIELD_RISE = 1e9, YIELD_FALL = 5, YIELD_SAMPLES = 6, YIELD_VMAX = 8, YIELD_LOOK = 0.03, BLADE_POMMEL = -0.18, SWEEP_ARM_R = 0.045, SWEEP_HAND_R = 0.05, SWEEP_BLADE_R = 0.03;
export const STRIKE_WORLD = 0;   // SpringSolver.StrikeWorld
export const STRIKE_BACK = 0;   // SpringSolver.StrikeBack
export const HANG_DEG = +process.env.SB_HANG_DEG || 15;   // SpringSolver.HangDeg
export function hangDir(d, L, hang) {
  const u = d[1] / L, lim = -Math.sin(HANG_DEG * Math.PI / 180);
  if (u <= lim) return d;
  const hz = [d[0], 0, d[2]], hl = len(hz);
  let t;
  if (hl > 0.2 * L) { const e = Math.asin(Math.max(-1, Math.min(1, u))), el = e + (Math.asin(lim) - e) * hang; t = add(mul(hz, Math.cos(el) / hl), [0, Math.sin(el), 0]); }
  else { t = add(mul(d, (1 - hang) / L), [0, -hang, 0]); const tl = len(t); if (tl < 1e-4) return d; t = mul(t, 1 / tl); }
  return mul(t, L);
}
export const INTERP = { on: !process.env.SB_NO_INTERP };   // Core/SpringSolver.Interpolate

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
  if (!/\.glb$/.test(file)) file = path.join(HERE, "heroes_hd", path.basename(file).replace(/\.glbz$/, ".glb"));   // a prepared .glbz: the source GLB's albedo (same UVs)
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
    const rig = { ...rigOf(id, kind) }; if (opts.inertia !== undefined) rig.Inertia = opts.inertia; if (opts.rig) Object.assign(rig, opts.rig); if (opts.rigByKind?.[kind]) Object.assign(rig, opts.rigByKind[kind]);   // per chain kind (cape, tail...)
    if (process.env.SB_RIG_SET) for (const kv of process.env.SB_RIG_SET.split(',')) { const [k, v] = kv.split('='); rig[k] = +v; }   // try settings: SB_RIG_SET=Gravity=1.2,CalfR=0.16
    const mask = rig.Mask ? rig.Mask : MASK[kind];
    const caps = bodies.filter((b) => b.g & mask).map((b) => ({ ...b, R: b.g === G.Thighs && rig.ThighR > 0 ? rig.ThighR : b.g === G.Calves && rig.CalfR > 0 ? rig.CalfR : b.r + rig.Inflate }));
    const extra = [];
    for (const s of ["l", "r"]) { const fo = idx("foot_" + s), ba = idx("ball_" + s); if (fo >= 0 && ba >= 0 && rig.FootR > 0) extra.push({ a: fo, b: ba, R: rig.FootR }); }
    if (idx("pelvis") >= 0 && rig.HipR > 0) extra.push({ a: idx("pelvis"), b: idx("pelvis"), R: rig.HipR });
    if (rig.TailR > 0) {   // SpringRig.TailR (Client/SpringBones.MakeGroup): the tail's bones as capsules, narrowing to TailTaper at the tip
      const tb = []; for (let k = 0; idx("sb_30_" + k) >= 0; k++) tb.push(idx("sb_30_" + k));
      for (let k = 0; k + 1 < tb.length; k++) extra.push({ a: tb[k], b: tb[k + 1], R: Math.fround(rig.TailR * (1 - (1 - 0.4) * k / Math.max(1, tb.length - 2))) });
    }
    groups.push({ kind, joints, anchors, rig, caps: caps.concat(extra), ground: !!(mask & G.Ground), solver: new Solver(parent, anchor, lpos, lrot, axis, rig), list });
  }
  if (groups.some((g) => g.rig.TailR > 0)) groups.sort((a, b) => (b.kind === "tail") - (a.kind === "tail"));   // SpringRig.TailR: the tail moves first (Client/SpringBones)
  return { groups, bodies, chains };
}

// world matrices with the simulated sb_ joints written back (children re-derived from the parents)
// The game's ground clamp (Client/BodyPhysics.Clamp, RigProfiles.LegacyGroundClamp): the body of a listed hero is lifted so its
// lowest head, trunk or arm collider sits on the floor. Without it the preview had Nettle's tail root 17 cm lower than the game.
// Dying or defeated, the body rule (Core/Rig/BodyFloor.cs) takes its place for the heroes it covers.
let CLAMPED = null, LYING = new Set();
function groundClamp(id, rig, world, h, clip) {
  const lift = colliderClamp(id, rig, world), want = bodyRule(id) && /^(Death|Defeat|Sig_.*_(Death|Defeat))/.test(clip) ? bodyLift(h, id, world, lift) : lift;
  if (want) for (const w of world) if (w) w[13] += want;
  return want;
}
function colliderClamp(id, rig, world) {
  if (!CLAMPED) { const src = fs.readFileSync(path.join(ASSETS, "Core", "Rig", "RigProfiles.cs"), "utf8"), m = src.match(/LegacyGroundClamp\s*=\s*new HashSet<string>\s*\{([^}]*)\}/), ml = src.match(/LegacyClampLying\s*=\s*new HashSet<string>\s*\{([^}]*)\}/); LYING = new Set(ml ? [...ml[1].matchAll(/"([a-z_]+)"/g)].map((x) => x[1]) : []); CLAMPED = new Set(m ? [...m[1].matchAll(/"([a-z_]+)"/g)].map((x) => x[1]) : []); }
  if (!CLAMPED.has(id) && !LYING.has(id)) return 0;
  let low = 0, trunk = 0;
  for (const b of rig.bodies) if (/^(head|neck|chest|spine|hips|upperarm|lowerarm)/.test(b.name)) {
    const y = Math.min(world[b.a][13], b.b >= 0 ? world[b.b][13] : 1e9) - b.r; low = Math.min(low, y);
    if (/^(head|neck|chest|spine|hips)/.test(b.name)) trunk = Math.min(trunk, y);
  }
  if (LYING.has(id)) low = Math.max(low, 3 * trunk);   // RigProfiles.LegacyClampLying / RigPhysics.LyingLift: only once the trunk is down (L506)
  return -low;
}
function applySprings(h, world, rig, carry, kinematic, stats, dt = STEP) {
  for (const g of rig.groups) {
    const aRot = g.anchors.map((a) => m2q(world[a])), aPos = g.anchors.map((a) => mpos(world[a]));
    g.solver.arm = g.rig.HangItem > 0 ? g.anchors.map((a) => sub(mpos(world[a]), mpos(world[h.parent[a]]))) : null;   // the forearm (SpringSolver.Arm)
    const caps = g.caps.map((c) => ({ A: mpos(world[c.a]), B: c.b >= 0 ? mpos(world[c.b]) : mpos(world[c.a]), R: c.R }));
    if (g.ground) caps.push({ A: [0, -GROUND_R, 0], B: [0, -GROUND_R, 0], R: GROUND_R });
    if (carry) g.solver.carry(carry.r, carry.t, dt);
    if (g.rig.HoldThighR > 0 && g.rig.HoldCalfR > 0) {   // the legs for a gown that holds them (SpringBones feeds the same bones)
       const ix = (n) => h.names.indexOf(n), W = (n) => mpos(world[ix(n)]); const o = W('pelvis'), an = mul(add(W('foot_l'), W('foot_r')), 0.5); const kn = mul(add(W('calf_l'), W('calf_r')), 0.5);
      const R = g.rig; g.solver.legs = { o, u: nrm(sub(mul(add(an, kn), 0.5), o)), caps: ['l', 'r'].flatMap((d) => [{ A: W('thigh_' + d), B: W('calf_' + d), R: R.HoldThighR }, { A: W('calf_' + d), B: W('foot_' + d), R: R.HoldCalfR }]) }; }
    if (g.rig.ArmYield > 0) {   // Client/SpringBones: each forearm from the elbow to the knuckles, and the blade in the right hand from pommel to tip (SpringRig.BladeX/Y/Z: the tip in the hand's space)
      const ix = (n) => h.names.indexOf(n), seg = [];
      for (const sd of ["l", "r"]) { const e = ix("lowerarm_" + sd), w = ix("hand_" + sd), k = ix("middle_03" + "_" + sd); if (e < 0 || w < 0) continue; const E = mpos(world[e]), Wp = mpos(world[w]); seg.push({ A: E, B: Wp, R: SWEEP_ARM_R }); if (k >= 0) seg.push({ A: Wp, B: mpos(world[k]), R: SWEEP_HAND_R });
        if (sd === "r" && (g.rig.BladeX || g.rig.BladeY || g.rig.BladeZ)) { const mw = world[w], t = [g.rig.BladeX, g.rig.BladeY, g.rig.BladeZ], at = (f) => [0, 1, 2].map((c) => mw[12 + c] + (mw[c] * t[0] + mw[4 + c] * t[1] + mw[8 + c] * t[2]) * f); seg.push({ A: at(BLADE_POMMEL), B: at(1), R: SWEEP_BLADE_R }); } }
      g.solver.sweepers = seg;
    }
    if (g.rig.UnderAlong > 0) g.solver.pelvis = mpos(world[h.names.indexOf("pelvis")]);   // SpringBones feeds the pelvis (SpringRig.UnderAlong)
    g.solver.update(dt, aRot, aPos, caps, kinematic);
    // write back: chain joints in order, then everything below them
    const set = new Set(g.joints);
    g.joints.forEach((ji, k) => { const p = h.parent[ji]; const n = h.j.nodes[ji]; world[ji] = mmul(world[p], trs(n.translation || [0, 0, 0], g.solver.local[k], n.scale || [1, 1, 1])); });
    for (const bones of g.list) { const tipI = bones[bones.length - 1]; const p = h.parent[tipI]; const n = h.j.nodes[tipI]; if (!set.has(tipI)) world[tipI] = mmul(world[p], trs(n.translation || [0, 0, 0], n.rotation || [0, 0, 0, 1], n.scale || [1, 1, 1])); }
    if (stats && g.solver.tip) {
      for (let k = 0; k < g.joints.length; k++) {
        const sw = len(sub(g.solver.tip[k], g.solver.restTip[k])); if (sw > stats.swing) stats.swing = sw;
        const hp = g.solver.head[k]; if (hp[1] < stats.low) stats.low = hp[1];
        // slide: how far a grounded chain end travels along the floor while the hand holding it is still (a ball resting by a lying hand = 0)
        if (k === g.joints.length - 1) { const tp = g.solver.tip[k], hd = g.solver.head[0]; const r = [tp[0], tp[2], hd[0], hd[2]]; const key = g.joints[k];
          const was = stats.prev[key]; if (was && tp[1] < 0.15 && was.y < 0.15 && Math.hypot(r[2] - was.r[2], r[3] - was.r[3]) < 5e-4) stats.slide += Math.hypot(r[0] - was.r[0], r[1] - was.r[1]); stats.prev[key] = { r, y: tp[1] }; }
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
const SOLID_FLOOR = process.env.SB_SOLID_FLOOR === "1";
export const VIEWS = { front: [0, 8], back: [180, 8], side_l: [90, 5], side_r: [-90, 5], battle_l: [70, 33], battle_r: [-70, 33], q_bl: [145, 12], q_br: [-145, 12], top: [180, 70], top_s: [90, 70], top_f: [0, 70], tour: [-55, 33], low_f: [0, 2], low_l: [60, 2], low_r: [-60, 2] };   // tour = the real build's clip-tour camera (ShotsMode clip tour, front side, el 33)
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
      if (SOLID_FLOOR && l1 * P[A * 3 + 1] + l2 * P[B * 3 + 1] + l3 * P[C * 3 + 1] < 0) continue;   // SB_SOLID_FLOOR=1: the arena ground is opaque, so what sinks below it is hidden, as in the game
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
    const st = { swing: 0, inside: 0, low: 9, slide: 0, prev: {} }; let x = 0, lastX = 0;
    for (const v of views) frames[v][clip] = [];
    const nSteps = opts.tour ? opts.tour * 6 : Math.round(dur / STEP);
    for (let s = 0; s < nSteps; s++) {
      const t = s * STEP; let u = loop ? (t % L) / L : Math.min(1, t / L);
      if (opts.tour) { const F = [0.08, 0.24, 0.41, 0.57, 0.74, 0.9]; u = F[Math.min(5, Math.floor(s / opts.tour))]; }   // the clip tour: six frozen poses, opts.tour solver steps each
      const world = poseWorld(h, clip, u);
      groundClamp(id, rig, world, h, clip);
      // battle motion of the holder (--carry): run-in at 2.6 m/s along +z (hero faces +z), knockback 0.2 m back on a hit
      if (opts.carry) {
        if (/Jog|Run|Walk/.test(clip)) x = 2.6 * t;
        else if (/Hit/.test(clip)) { const k = t < 0.08 ? 1 - (1 - t / 0.08) ** 2 : t < 0.13 ? 1 : t < 0.43 ? 1 - ((t - 0.13) / 0.3) : 0; x = -0.2 * Math.max(0, k); }
        else x = 0;
      }
      const d = opts.carry ? { r: [0, 0, 0, 1], t: [0, 0, -(x - lastX)] } : null; lastX = x;   // the holder moved +dx: a world-still point moves -dx
      applySprings(h, world, rig, d, kin, st);
      if (opts.tour ? s % opts.tour === opts.tour - 1 : s % 2 === 0) {   // the tour shoots each pose after its steps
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
    out.clips[clip] = { swing_cm: +(st.swing * 100).toFixed(1), inside_cm: +(st.inside * 100).toFixed(1), low_m: st.low === 9 ? null : +st.low.toFixed(3), slide_cm: +(st.slide * 100).toFixed(1) };
  }
  return { out, frames, S, views };
}

// The hand-picked clip tour as ShotsMode plays it (L303): each clip from a settled idle with the battle's own fade and speed
// (HeroModel.PlayAsGame), played through on HumanoidRig's crossfade at the game's frame rate (opts.fps, 3 solver steps a frame
// at 20), shot in flight at each PilotFrames time; "Snap" = a big hit cutting the strike at 0.45, death 0.3 into the flinch.
// opts.clips = tour names (Run = the jog); onShot({ clip, k, P, h, world }) and frames[view][clip] = the six shots.
export const PILOT = [0.08, 0.24, 0.4, 0.56, 0.72, 0.9];
// Per-hero dodge in place of the shared Roll (AnimStyle.HdOverrides Roll, mirrored here); ROLL_CLIP env tries one.
export const ROLL_OVERRIDE = { vorgrim: "Jump_Start" };
export function entryOf(clip, id) {
  if (clip === "Roll") return { name: process.env.ROLL_CLIP || ROLL_OVERRIDE[id] || "Roll", fade: 0.1, speed: 1.5 };
  if (clip === "Run") return { name: "Jog_Fwd_Loop", fade: 0.15, speed: 1.4, loop: true };
  if (clip === "Death01") return { name: clip, fade: 0.12, speed: 1, clamp: true };
  if (clip === "Defeat_Slump") return { name: clip, fade: 0.3, speed: 1, clamp: true };
  if (clip === "Sword_Attack") return { name: clip, fade: 0.1, speed: 1.1 };
  if (/^Hit_/.test(clip)) return { name: clip, fade: 0.08, speed: 1 };
  if (/^(Walk|Jog)/.test(clip)) return { name: clip, fade: 0.15, speed: 1, loop: true };
  if (/_Loop$|^Idle|_Idle$/.test(clip)) return { name: clip, fade: 0.25, speed: 1, loop: true };
  return { name: clip, fade: 0.12, speed: Math.abs(clip === "Ult_DashStrike" ? 1 : 1) };
}
export function playTour(id, opts = {}) {
  const file = opts.glb || path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`);
  const h = loadAllPrims(file), alb = albedoOf(file), rig = buildRig(h, id, opts);
  const views = opts.views || [], S = opts.size || 400, fps = opts.fps || 20, sub = Math.round(1 / (fps * STEP));
  const R = readGlb(path.join(HERE, "ubc_anims.glb")), len = {};
  for (const a of R.animations) { let m = 0; for (const s of a.samplers) { const t = R.acc(s.input); m = Math.max(m, t[t.length - 1]); } len[a.name] = m; }
  let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9]; for (let v = 0; v < h.nv; v++) for (let c = 0; c < 3; c++) { const x = h.P[v * 3 + c]; if (x < mn[c]) mn[c] = x; if (x > mx[c]) mx[c] = x; }
  const height = Math.max(0.6, mx[1]), cams = Object.fromEntries(views.map((v) => [v, camera(v, S, [0, height * 0.5, 0], Math.max(height * 0.62, 0.55))]));
  const frames = {}; for (const v of views) frames[v] = {};
  const idle = opts.idle || "Sword_Idle", dt = 1 / fps;
  let slots = [], cur = null, seqN = 0;
  const play = (e) => {
    const L = len[e.name] || 1; slots = slots.filter((o) => o.name !== e.name);
    for (const o of slots) { o.target = 0; o.rate = e.fade > 1e-3 ? 1 / e.fade : 1e3; }
    cur = { name: e.name, len: L, time: 0, speed: e.speed, loop: !!e.loop, clamp: !!e.clamp, w: e.fade > 1e-3 ? 0 : 1, target: 1, rate: e.fade > 1e-3 ? 1 / e.fade : 1e3 };
    // a one-shot that neither loops nor holds queues the idle (HeroModel.Play -> HumanoidRig queueIdle): opts.queueIdle (the gear pass)
    cur.queue = !!opts.queueIdle && !e.loop && !e.clamp && e.name !== idle;
    slots.push(cur);
  };
  const norm = () => Math.min(1, cur.time / cur.len);
  let world;
  const frame = () => {
    for (const o of slots) { o.time += dt * o.speed; if (!o.loop) o.time = Math.min(o.time, o.len); o.w += Math.sign(o.target - o.w) * Math.min(Math.abs(o.target - o.w), o.rate * dt); }
    // HumanoidRig.Evaluate: the queued idle fades in over 0.22 s from 0.22 s before the one-shot's end (L454: the hit's cape kick)
    if (cur.queue && cur.time >= cur.len - 0.22 * Math.abs(cur.speed)) { cur.queue = false; play({ name: idle, fade: 0.22, speed: 1, loop: true }); }
    slots = slots.filter((o) => o.w > 1e-4 || o.target > 0);
    const layers = slots.filter((o) => o.w > 1e-4).map((o) => ({ name: o.name, u: o.loop ? (o.time % o.len) / o.len : o.time / o.len, w: o.w }));
    world = poseMix(h, layers.length ? layers : [{ name: cur.name, u: 0, w: 1 }]);
    groundClamp(id, rig, world, h, cur.name);
    // one solver update per frame with the frame's time, as Client/SpringBones.LateUpdate (Update caps it at 4 steps: at 12 fps the
    // game runs 4 of the 5 steps due, and the old preview ran all 5 as separate updates; cape system, CAPE_SYSTEM.md 4)
    // opts.travel(clip) m/s: the holder runs forward (+z) while that clip plays, as the battle's run-in moves it (Client/SpringBones
    // passes the holder's move to Carry); a world-still point moves back in holder space
    const tv = opts.travel ? opts.travel(cur.name) : 0, carry = tv ? { r: [0, 0, 0, 1], t: [0, 0, -tv * dt] } : null;
    for (const g of rig.groups) { g.solver.lying = /^(Death|Defeat)/.test(cur.name); g.solver.striking = /^(Sword_Attack|Ult_)/.test(cur.name); }   // + Striking (SpringRig.StrikeFold)   // HeroModel.SetCurrent -> SpringSolver.Lying (L364)
    if (opts.legacySteps) for (let k = 0; k < sub; k++) applySprings(h, world, rig, k ? null : carry, !!opts.noSpring, null);
    else applySprings(h, world, rig, carry, !!opts.noSpring, null, dt);
    if (opts.onFrame) opts.onFrame({ h, world, rig, cur: cur.name, t: norm() });   // per-frame measures (cape_measure.mjs)
    if (opts.shootIf && opts.shootIf({ cur: cur.name, t: norm(), time: cur.time })) shoot("Seq", seqN++);   // a strip of chosen frames across clip changes (a fold closing, then reopening in the idle after it)
  };
  const shoot = (clip, k) => {
    const P = skinAll(h, world);
    if (opts.onShot) opts.onShot({ clip, k, P, h, world, t: norm(), cur: cur.name });
    for (const v of views) {
      // opts.follow: the camera looks at the pelvis as the game's gear camera does (ShotsMode Cam), so a lying hero stays framed
      const pv = opts.follow ? world[h.names.indexOf("pelvis")] : null, cam = pv ? camera(v, S, [pv[12], height * 0.25, pv[14]], Math.max(height * 0.62, 0.55)) : cams[v];
      const img = render(h, P, alb, cam, 0); text(img, S, S, 6, 6, `${id} ${clip} ${k}`, [30, 30, 30], 2);
      (frames[v][clip] ||= []).push(img);
    }
  };
  const wait = (u, max = 8) => { for (let w = 0; w < max && norm() < u; w += dt) frame(); };
  const hold = (sec) => { for (let w = 0; w < sec; w += dt) frame(); };
  // opts.bindFirst / SB_BIND_FIRST=1: one solver update on the bind pose before the idle, as the game's first update (L367 pass 5 and 13):
  // a fan's back and up (ReadBack, the axes of SpringRig.Sweep and Lift) are read once from the first pose, and Sword_Idle leans 24 degrees
  if (opts.bindFirst || process.env.SB_BIND_FIRST) { world = bindWorld(h); applySprings(h, world, rig, null, !!opts.noSpring, null, dt); }
  play({ name: idle, fade: 0, speed: 1, loop: true }); hold(1);
  if (opts.gearShots) {
    // the real build's gear pass (Client/ShotsMode CapeTour, gear: true) on the game's clock, shot for shot (L454): idle; the run
    // (HeroModel.Run) travelling 2.6 m/s, shot 0.5/0.65/0.8 s in and from behind at 0.95 s, then home in one jump (not carried);
    // the strike played through (fade 0.12), shot at 30/50/75%; the hit at 40%; Death01 straight out of it (clamped), shot at
    // 30/55/85% and once more a frame later (death-2-top). onShot gets { clip: state, nodes } with every chain joint's height
    // above the floor, as the build's SBGEAR nodes= list, so a sim frame and a build frame compare number for number.
    let state = null, t0 = 0, now = 0, travel = 0; opts.queueIdle = opts.queueIdle !== false;
    const tick = () => { frame(); now += dt; };
    const gtv = opts.travel; opts.travel = () => travel;
    const nodes = () => { const o = {}; for (const g of rig.groups) for (const ji of g.joints) o[h.names[ji]] = +world[ji][13].toFixed(3); return o; };
    opts.nodes = nodes;
    const at = (t, name) => { while (now < t0 + t - 1e-6) tick(); state = name; shoot(name, 0); };
    const begin = (e) => { play(e); t0 = now; };
    state = "idle"; shoot("idle", 0);
    begin(entryOf("Run")); travel = 2.6;
    at(0.5, "run-0"); at(0.65, "run-1"); at(0.8, "run-2"); at(0.95, "run-back");
    travel = 0;
    const atk = opts.gearShots === true ? "Sword_Attack" : opts.gearShots, al = len[atk] || 1;
    begin({ name: atk, fade: 0.12, speed: 1 }); [0.3, 0.5, 0.75].forEach((f, k) => at(al * f, `attack-${k}`)); at(al, "attack-end");
    const hit = opts.hit || "Hit_Chest"; begin({ name: hit, fade: 0.12, speed: 1 }); at((len[hit] || 1) * 0.4, "hit");
    const dl = len.Death01 || 1; begin({ name: "Death01", fade: 0.12, speed: 1, clamp: true });
    [0.3, 0.55, 0.85].forEach((f, k) => at(dl * f, `death-${k}`)); tick(); shoot("death-2-top", 0);
    opts.travel = gtv; opts.nodes = nodes;
    return { frames, S, views, nodes };
  }
  if (opts.gearRoll) {
    // the real build's gear shots in their own order (ShotsMode capes, gear: true): run, then the strike played through
    // (fade 0.12, speed 1), then the Roll straight out of it (HeroModel.Roll: fade 0.1, speed 1.5), shot at 20/26/32/40/55%
    // of its played length. The tour above settles in the idle before each clip; the game does not (Vorgrim roll-1, L305).
    play(entryOf("Run")); hold(0.95);
    const atk = opts.gearRoll === true ? "Sword_Attack" : opts.gearRoll;
    play({ name: atk, fade: 0.12, speed: 1 }); hold(len[atk] || 1);
    const re = entryOf("Roll", id); play(re); const T = (len[re.name] || 1) / 1.5; let t = 0;
    [0.2, 0.26, 0.32, 0.4, 0.55].forEach((f, k) => { for (; t < T * f - 1e-6; t += dt) frame(); shoot("GearRoll", k); });
    return { frames, S, views };
  }
  for (const clip of opts.clips) {
    play({ name: idle, fade: 0.25, speed: 1, loop: true }); hold(0.6);
    if (clip === "Snap") {
      play(entryOf("Sword_Attack")); wait(0.45, 3);
      play(entryOf("Hit_Kneel")); hold(0.06); shoot(clip, 0); wait(0.3, 3); shoot(clip, 1);
      play(entryOf("Death01")); hold(0.08); shoot(clip, 2);
      [0.4, 0.7, 0.95].forEach((u, i) => { wait(u, 6); shoot(clip, 3 + i); });
      continue;
    }
    const e = entryOf(clip); if (!(e.name in len)) { console.error(`  no clip ${e.name}`); continue; }
    play(e); frame();
    PILOT.forEach((u, k) => { wait(u); shoot(clip, k); frame(); });
  }
  return { frames, S, views };
}

function main() {
  const a = process.argv.slice(2); if (!a.length) { console.error("usage: node gear_sim.mjs HERO [--glb F] [--clips A,B] [--views a,b] [--out DIR] [--size N] [--no-spring | --low (what Low quality draws)] [--carry] [--label T]"); process.exit(1); }
  const id = a[0], opt = (k) => { const i = a.indexOf(k); return i > 0 ? a[i + 1] : undefined; };
  const opts = { glb: opt("--glb"), clips: opt("--clips")?.split(","), views: opt("--views")?.split(","), size: opt("--size") ? +opt("--size") : undefined, noSpring: a.includes("--no-spring") || a.includes("--low"), carry: a.includes("--carry"), label: opt("--label"), tour: opt("--tour") ? +opt("--tour") : 0, inertia: opt("--inertia") !== undefined ? +opt("--inertia") : undefined };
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
export { writePng, gif, applySprings, groundClamp, loadAllPrims, skinAll, render, camera, text };
export function bindWorld(h) { return poseWorld(h, null, 0); }
