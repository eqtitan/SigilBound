// pose_check.py's stretch rule on the hero's REAL clips (lead, 2026-12-10, the Silas trunk trial). pose_check sets ten poses by
// hand; this asks whether the game ever reaches them: every frame of every clip the hero plays (clipcheck.txt) is posed the
// game's way (tear_check.mjs) and measured against the same reference shape (arms hanging, as pose_check's "idle": the shape
// an A-pose body was generated in) with the same rule: a triangle is bad when an edge is over 1.8x or under 0.45x its
// reference length; a frame passes under 0.5 %. Per frame it also gives each upper arm's lift (0 = hanging along the trunk, 90 =
// T-pose, over 90 = overhead) and the share under the floor, without and WITH the game's ground clamp (Client/BodyPhysics.Clamp:
// hips lifted until the lowest head, trunk or arm collider, radii from BodyColliderData.cs, rests on the floor).
//   node clip_stretch.mjs FILE.glb --id HERO [--frames 24] [--json OUT]
// Read only. Numbers find candidates; a frame is judged by looking at it (L008).
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadHero, skin, prepare, measure } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2), opt = (n, d) => { const i = args.indexOf(n); return i >= 0 ? args[i + 1] : d; };
const file = args[0], id = opt("--id", (path.basename(file).match(/SB_Hero_(.+)_HD/) || [])[1]), N = +opt("--frames", 24);
const h = loadHero(file), nv = h.nv;
const at = (w, n) => { const m = w[h.names.indexOf(n)]; return [m[12], m[13], m[14]]; };
const sub = (a, b) => a.map((x, i) => x - b[i]), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.hypot(...a);
const unit = (a) => { const l = len(a) || 1; return a.map((x) => x / l); }, cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const add = (...v) => v.reduce((a, b) => a.map((x, i) => x + b[i])), mul = (a, s) => a.map((x) => x * s);
const mm = (a, b) => { const o = new Float64Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) { let s = 0; for (let k = 0; k < 4; k++) s += a[k * 4 + r] * b[c * 4 + k]; o[c * 4 + r] = s; } return o; };
function turn(from, to, p) {   // rotation taking direction `from` to `to`, about point p
  const a = unit(from), b = unit(to), v = cross(a, b), c = dot(a, b), k = 1 / (1 + c);
  const R = [v[0] * v[0] * k + c, v[0] * v[1] * k + v[2], v[0] * v[2] * k - v[1], 0, v[0] * v[1] * k - v[2], v[1] * v[1] * k + c, v[1] * v[2] * k + v[0], 0, v[0] * v[2] * k + v[1], v[1] * v[2] * k - v[0], v[2] * v[2] * k + c, 0, 0, 0, 0, 1];
  for (let i = 0; i < 3; i++) R[12 + i] = p[i] - (R[i] * p[0] + R[4 + i] * p[1] + R[8 + i] * p[2]);
  return Float64Array.from(R);
}
function skinWith(world) {
  const jm = h.joints.map((ji, k) => mm(world[ji], h.ibm.subarray(k * 16, k * 16 + 16))), out = new Float64Array(nv * 3);
  for (let v = 0; v < nv; v++) for (let k = 0; k < 4; k++) {
    const w = h.W[v * 4 + k]; if (w <= 0) continue; const m = jm[h.J[v * 4 + k]], x = h.P[v * 3], y = h.P[v * 3 + 1], z = h.P[v * 3 + 2];
    for (let i = 0; i < 3; i++) out[v * 3 + i] += w * (m[i] * x + m[4 + i] * y + m[8 + i] * z + m[12 + i]);
  }
  return out;
}
// the reference: pose_check's idle (arms hanging), set by directions in the body frame
const bind = skin(h, null, 0), ref = bind.world.map((m) => Float64Array.from(m));
const under = (i, r) => { while (i !== undefined) { if (i === r) return true; i = h.parent[i]; } return false; };
const frame = (w) => { const up = unit(sub(at(w, "Head"), at(w, "pelvis"))); let l = sub(at(w, "upperarm_l"), at(w, "upperarm_r")); l = unit(sub(l, mul(up, dot(l, up)))); return { up, left: l, fwd: cross(l, up) }; };
const fr = frame(ref), D = (f, l, u) => unit(add(mul(fr.fwd, f), mul(fr.left, l), mul(fr.up, u)));
for (const [s, q] of [["l", 1], ["r", -1]]) for (const [b, c, d] of [["upperarm_", "lowerarm_", D(0, .3 * q, -1)], ["lowerarm_", "hand_", D(.15, .25 * q, -1)]]) {
  const p = at(ref, b + s), M = turn(sub(at(ref, c + s), p), d, p), r = h.names.indexOf(b + s);
  for (let i = 0; i < ref.length; i++) if (under(i, r)) ref[i] = mm(M, ref[i]);
}
const R0 = skinWith(ref), tri = h.I, el = (p, a, b) => Math.hypot(p[a * 3] - p[b * 3], p[a * 3 + 1] - p[b * 3 + 1], p[a * 3 + 2] - p[b * 3 + 2]);
const dom = new Int32Array(nv); for (let v = 0; v < nv; v++) { let b = -1; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > b) { b = h.W[v * 4 + k]; dom[v] = h.J[v * 4 + k]; } }
const rl = new Float64Array(tri.length); for (let t = 0; t < tri.length; t += 3) for (let e = 0; e < 3; e++) rl[t + e] = el(R0, tri[t + e], tri[t + (e + 1) % 3]);
export function stretch(pos) {
  let bad = 0; const own = {};
  for (let t = 0; t < tri.length; t += 3) {
    let worst = 0, k0 = 1; for (let e = 0; e < 3; e++) { if (rl[t + e] < 1e-5) continue; const k = Math.max(el(pos, tri[t + e], tri[t + (e + 1) % 3]) / rl[t + e], 1e-4); if (Math.abs(Math.log(k)) > worst) { worst = Math.abs(Math.log(k)); k0 = k; } }
    if (k0 > 1.8 || k0 < .45) { bad++; const n = h.names[h.joints[dom[tri[t]]]]; own[n] = (own[n] || 0) + 1; }
  }
  const pc = (re) => Object.entries(own).filter(([n]) => re.test(n)).reduce((x, [, c]) => x + c, 0) / (tri.length / 3) * 100;
  return { pct: bad / (tri.length / 3) * 100, arm: pc(/^(upperarm|clavicle|lowerarm|hand|spine_03)/), leg: pc(/^(thigh|calf|foot|ball|pelvis|spine_01)/), own: Object.entries(own).sort((a, b) => b[1] - a[1]).slice(0, 3).map((x) => x.join(" ")).join(", ") };
}
const lift = (w, s) => { const f = frame(w); return Math.acos(Math.max(-1, Math.min(1, dot(unit(sub(at(w, "lowerarm_" + s), at(w, "upperarm_" + s))), mul(f.up, -1))))) * 180 / Math.PI; };
const thigh = (w, s) => { const f = frame(w); return Math.acos(Math.max(-1, Math.min(1, dot(unit(sub(at(w, "calf_" + s), at(w, "thigh_" + s))), mul(f.up, -1))))) * 180 / Math.PI; };   // 0 = straight down the trunk, 90 = level with the hip
// the game's clamp
const cs = fs.readFileSync(path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "Rig", "BodyColliderData.cs"), "utf8");
const names = cs.match(/Names = new List<string> \{([^}]*)\}/)[1].match(/[a-z_]+/g), rad = (cs.match(new RegExp(`\\["${id}"\\] = new\\[\\] \\{([^}]*)\\}`)) || [])[1]?.match(/[\d.]+/g).map(Number);
const caps = [["head", "Head", "Head"], ["neck", "neck_01", "Head"], ["chest", "spine_03", "neck_01"], ["spine", "spine_01", "spine_03"], ["hips", "pelvis", "spine_01"], ...["l", "r"].flatMap((s) => [["upperarm_" + s, "upperarm_" + s, "lowerarm_" + s], ["lowerarm_" + s, "lowerarm_" + s, "hand_" + s]])];
const clampLift = (w) => { let lo = Infinity; for (const [n, a, b] of caps) lo = Math.min(lo, Math.min(at(w, a)[1], at(w, b)[1]) - rad[names.indexOf(n)]); return lo < 0 && lo > -2 ? -lo : 0; };
const COMMON = ["Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sword_Attack", "Punch_Cross", "Spell_Simple_Enter", "Spell_Simple_Shoot", "Hit_Chest", "Hit_Head", "Hit_Kneel", "Death01", "Defeat_Slump", "Idle_Talking_Loop"];   // a hero with no clipcheck line
const un = Math.max(.3, at(bind.world, "Head")[1]) / 1.6, M = prepare(h.P, h.I, un, h.spring);
const line = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id), clips = line ? line.trim().split(/\s+/).slice(1) : COMMON;
const rows = [];
for (const c of clips) for (let k = 0; k < N; k++) {
  const s = skin(h, c, (k + .5) / N), st = stretch(s.pos), g = rad ? clampLift(s.world) : 0, raw = measure(M, s.pos, 0).sunk;
  let cl = raw; if (g > 0) { const q = s.pos.slice(); for (let v = 0; v < nv; v++) q[v * 3 + 1] += g; cl = measure(M, q, 0).sunk; }
  rows.push({ clip: c, u: +((k + .5) / N).toFixed(2), ...st, liftL: lift(s.world, "l"), liftR: lift(s.world, "r"), thighL: thigh(s.world, "l"), thighR: thigh(s.world, "r"), sunk: raw, clamp: g, sunkClamp: cl });
}
const tp = stretch(bind.pos);
console.log(`STRETCH ${id} ${path.basename(path.dirname(file))}: rest (T-pose) ${tp.pct.toFixed(3)}% [${tp.own}], arm lift at rest ${lift(bind.world, "l").toFixed(0)}/${lift(bind.world, "r").toFixed(0)} deg, reference ${lift(ref, "l").toFixed(0)}/${lift(ref, "r").toFixed(0)}`);
for (const c of clips) {
  const r = rows.filter((x) => x.clip === c), w = r.reduce((a, b) => (b.pct > a.pct ? b : a)), mx = (k) => Math.max(...r.map((x) => x[k]));
  console.log(`  ${c.padEnd(20)} worst ${w.pct.toFixed(3)}% at ${w.u} ${w.pct < .5 ? "ok  " : "OVER"} (${r.filter((x) => x.pct >= .5).length}/${N} frames over) [${w.own}]  arm lift max L ${mx("liftL").toFixed(0)} R ${mx("liftR").toFixed(0)}, at worst ${w.liftL.toFixed(0)}/${w.liftR.toFixed(0)}  thigh max ${Math.max(mx("thighL"), mx("thighR")).toFixed(0)}  under floor ${mx("sunk").toFixed(0)}% -> clamped ${mx("sunkClamp").toFixed(0)}% (lift ${(mx("clamp") * 100).toFixed(0)} cm)`);
}
if (opt("--json")) fs.writeFileSync(opt("--json"), JSON.stringify(rows));
