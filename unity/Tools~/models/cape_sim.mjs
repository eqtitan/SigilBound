// Does a leg come through a hero's cape? The game's own spring solver (Core/SpringSolver.cs, body capsules of Client/SpringBones.cs)
// played offline over the shared clips; motion_strip shows spring cloth at rest and proves nothing about it (L204).
//   node cape_sim.mjs HERO [--clips A,B] [--set "MaxAngle=25;CalfR=0.12"] [--file X.glb] [--frames 6]
// Prints per clip and frame: leg points seen from behind that lie behind the cape cloth, and the deepest one in cm.
// Settings come from SpringRigs.cs ("hero:cape"), radii from BodyColliderData.cs. Cape chains (sb_20..34) only; no floor-lying rule
// (FloorBand), so lying clips are not judged here. A copy of the solver: change both.
// gear_sim.mjs (gear-physics, PR 220) draws the same simulation; once both are on main this count belongs in it, on its one solver.
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), CORE = path.join(HERE, "../../Assets/Sigilbound/Core"), A = process.argv.slice(2), opt = (k, d) => { const i = A.indexOf(k); return i < 0 ? d : A[i + 1]; };
const id = A[0], h = loadHero(opt("--file", path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`))), FR = +opt("--frames", 6);
const rigs = fs.readFileSync(path.join(CORE, "Kit/SpringRigs.cs"), "utf8"), cols = fs.readFileSync(path.join(CORE, "Rig/BodyColliderData.cs"), "utf8");
const R = { Stiffness: 2.2, Drag: 0.55, Gravity: 0, JointRadius: 0.025, MaxAngle: 12, Inflate: 0.045, ThighR: 0, CalfR: 0, HipR: 0 };
const line = rigs.match(new RegExp(`\\["${id}:cape"\\][^\\n]*`)); if (line) for (const m of line[0].matchAll(/(\w+) = ([\d.]+)f/g)) R[m[1]] = +m[2];
for (const s of (opt("--set", "") || "").split(";").filter(Boolean)) { const [k, v] = s.split("="); R[k] = +v; }
const rad = cols.match(new RegExp(`\\["${id}"\\] = new\\[\\] \\{([^}]*)\\}`))[1].split(",").map(parseFloat);
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], mul = (a, s) => a.map((v) => v * s), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.hypot(...a), norm = (a) => mul(a, 1 / (len(a) || 1)), cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const qm = (a, b) => [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]];
const qr = (q, v) => { const t = mul(cross(q, v), 2); return add(add(v, mul(t, q[3])), cross(q, t)); }, qn = (q) => { const l = Math.hypot(...q); return q.map((v) => v / l); };
const fromTo = (a, b) => { a = norm(a); b = norm(b); const d = dot(a, b); if (d > 0.999999) return [0, 0, 0, 1]; return qn([...cross(a, b), 1 + d]); };
const mq = (m) => { const s = [0, 4, 8].map((k) => Math.hypot(m[k], m[k + 1], m[k + 2])), e = (r, c) => m[c * 4 + r] / s[c], w = Math.sqrt(Math.max(0, 1 + e(0, 0) + e(1, 1) + e(2, 2))) / 2, g = (a, b) => Math.sqrt(Math.max(0, a)) / 2 * Math.sign(b || 1); return qn([g(1 + e(0, 0) - e(1, 1) - e(2, 2), e(2, 1) - e(1, 2)), g(1 - e(0, 0) + e(1, 1) - e(2, 2), e(0, 2) - e(2, 0)), g(1 - e(0, 0) - e(1, 1) + e(2, 2), e(1, 0) - e(0, 1)), w]); };
const N = (n) => h.names.indexOf(n), T = (w, i) => [w[i][12], w[i][13], w[i][14]];
const J = []; for (let c = 20; c < 35; c++) for (let b = 0; N(`sb_${c}_${b + 1}`) >= 0; b++) J.push({ i: N(`sb_${c}_${b}`), up: b ? J.length - 1 : -1, ax: h.rest[N(`sb_${c}_${b + 1}`)].t });
if (!J.length) throw Error("no cape chains");
const names = ["head", "neck", "chest", "spine", "hips", "upperarm_l", "lowerarm_l", "thigh_l", "calf_l", "upperarm_r", "lowerarm_r", "thigh_r", "calf_r"];
const bones = { chest: ["spine_03", "neck_01"], spine: ["spine_01", "spine_03"], hips: ["pelvis", "spine_01"], thigh_l: ["thigh_l", "calf_l"], thigh_r: ["thigh_r", "calf_r"], calf_l: ["calf_l", "foot_l"], calf_r: ["calf_r", "foot_r"] };
const caps = (w) => { const o = names.map((n, k) => bones[n] && { a: T(w, N(bones[n][0])), b: T(w, N(bones[n][1])), r: n.startsWith("thigh") && R.ThighR ? R.ThighR : n.startsWith("calf") && R.CalfR ? R.CalfR : rad[k] + R.Inflate }).filter(Boolean); if (R.HipR) o.push({ a: T(w, N("pelvis")), b: T(w, N("pelvis")), r: R.HipR }); return o; };
const KIN = A.includes("--kin"), FPS = +opt("--fps", 60);
const cosM = R.MaxAngle > 0 ? Math.cos(R.MaxAngle * Math.PI / 180) : -2;
function step(st, w) {
  const C = caps(w), dt = 1 / 60, rot = [], head = [];
  J.forEach((j, i) => {
    const pi = h.parent[j.i], pr = j.up < 0 ? mq(w[pi]) : rot[j.up], pp = j.up < 0 ? T(w, pi) : head[j.up], hd = add(pp, qr(pr, h.rest[j.i].t)), rr = qn(qm(pr, h.rest[j.i].r)), L = len(j.ax), rest = qr(rr, j.ax);
    let n = KIN ? add(hd, rest) : st.cur[i] ? add(add(st.cur[i], mul(sub(st.cur[i], st.prev[i]), 1 - R.Drag)), add(mul(rest, R.Stiffness * dt / L), [0, -R.Gravity * dt, 0])) : add(hd, rest);
    const fit = () => { n = add(hd, mul(norm(sub(n, hd)), L)); }; fit();
    if (cosM > -1.5) { const d = mul(sub(n, hd), 1 / L), r = mul(rest, 1 / L), c = dot(d, r); if (c < cosM) n = add(hd, mul(add(mul(r, cosM), mul(norm(sub(d, mul(r, c))), Math.sqrt(1 - cosM * cosM))), L)); }
    for (let k = 0; k < 2; k++) for (const c of C) { const ab = sub(c.b, c.a), l = dot(ab, ab), t = l > 1e-12 ? Math.max(0, Math.min(1, dot(sub(n, c.a), ab) / l)) : 0, p = add(c.a, mul(ab, t)), dv = sub(n, p), dl = len(dv), q = c.r + R.JointRadius; if (dl < q) { n = add(p, mul(dv, q / (dl || 1))); fit(); } }
    st.prev[i] = st.cur[i] || n; st.cur[i] = n; rot[i] = qn(qm(fromTo(rest, sub(n, hd)), rr)); head[i] = hd;
  });
  return { rot, head };
}
const jn = h.joints.map((i) => h.names[i]), domin = (v, re) => { let s = 0; for (let k = 0; k < 4; k++) if (re.test(jn[h.J[v * 4 + k]])) s += h.W[v * 4 + k]; return s; };
const leg = [], cape = []; for (let v = 0; v < h.nv; v++) if (domin(v, /^(thigh|calf)_/) > 0.5) leg.push(v);
const soft = /^sb_(2\d|3[0-4])_/; for (let t = 0; t < h.I.length; t += 3) if ([0, 1, 2].every((k) => domin(h.I[t + k], soft) > 0.3)) cape.push(t);
function reskin(w, s) {
  const M = w.slice(), J2 = new Map(J.map((j, i) => [j.i, i]));
  const mat = (q, p) => { const x = qr(q, [1, 0, 0]), y = qr(q, [0, 1, 0]), z = qr(q, [0, 0, 1]); return [...x, 0, ...y, 0, ...z, 0, ...p, 1]; };
  J2.forEach((i, node) => { M[node] = mat(s.rot[i], s.head[i]); });
  const mm = (a, b) => { const o = new Float64Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) o[c * 4 + r] = a[r] * b[c * 4] + a[4 + r] * b[c * 4 + 1] + a[8 + r] * b[c * 4 + 2] + a[12 + r] * b[c * 4 + 3]; return o; };
  const jm = h.joints.map((ji, k) => mm(M[ji], h.ibm.subarray(k * 16, k * 16 + 16)));
  return (v) => { const x = h.P[v * 3], y = h.P[v * 3 + 1], z = h.P[v * 3 + 2], o = [0, 0, 0]; for (let k = 0; k < 4; k++) { const q = h.W[v * 4 + k], m = jm[h.J[v * 4 + k]]; if (q > 0) for (let r = 0; r < 3; r++) o[r] += q * (m[r] * x + m[4 + r] * y + m[8 + r] * z + m[12 + r]); } return o; };
}
// the model faces +Z: a leg point with a larger -Z than the outermost cloth over it is in front of the cape for a viewer behind
// `w` turns every point into the hips' own heading first: without it a hero who spins showed 52-67 cm where the truth was 0
function poke(at0, w) {
  const l = sub(T(w, N("thigh_l")), T(w, N("thigh_r"))), q = Math.hypot(l[0], l[2]) || 1, c = l[0] / q, s = l[2] / q;
  const at = (v) => { const p = at0(v); return [c * p[0] + s * p[2], p[1], c * p[2] - s * p[0]]; };
  const tri = cape.map((t) => [0, 1, 2].map((k) => at(h.I[t + k]))); let n = 0, deep = 0;
  for (const v of leg) {
    const p = at(v); let z = Infinity;
    for (const [a, b, c] of tri) { const d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]); if (Math.abs(d) < 1e-9) continue; const u = ((b[1] - c[1]) * (p[0] - c[0]) + (c[0] - b[0]) * (p[1] - c[1])) / d, w = ((c[1] - a[1]) * (p[0] - c[0]) + (a[0] - c[0]) * (p[1] - c[1])) / d; if (u < 0 || w < 0 || u + w > 1) continue; z = Math.min(z, u * a[2] + w * b[2] + (1 - u - w) * c[2]); }
    if (z < Infinity && p[2] < z - 0.002) { n++; deep = Math.max(deep, z - p[2]); }
  }
  return [n, deep * 100];
}
console.log(`${id}: ${J.length} cape joints, ${leg.length} leg points, MaxAngle ${R.MaxAngle} Inflate ${R.Inflate} CalfR ${R.CalfR || "measured"} ThighR ${R.ThighR || "measured"}`); let sum = 0;
const TOUR = +opt("--tour", 0); let last = null;
const secs = JSON.parse(opt("--secs", "1.2"));
for (const clip of (opt("--clips", "Idle_Loop,Walk_Loop,Jog_Fwd_Loop,Hit_Chest,Sword_Attack,Spell_Simple_Shoot")).split(",")) {
  const st = TOUR && last ? last : { cur: [], prev: [] }, n = Math.round(secs * 60), out = []; last = st;
  const look = (w, s) => { const [c, d] = poke(reskin(w, s), w); sum += c; out.push(`${c}/${d.toFixed(1)}`); };
  // --tour N: as the clip tour shoots (ShotsMode.ClipCheck): six poses, the hero JUMPS from one to the next, N solver steps later the picture
  if (TOUR) for (const t of [0.08, 0.24, 0.4, 0.56, 0.72, 0.9]) { const w = skin(h, clip, t).world; let s; for (let k = 0; k < TOUR; k++) s = step(st, w); look(w, s); }
  else for (let f = 0; f <= n; f++) { const w = skin(h, clip, f / n).world, s = step(st, w), f0 = f; for (let k = 1; k < 60 / FPS; k++, f++) step(st, w); if (f0 % Math.round(n / (FR - 1)) === 0) look(w, s); }
  console.log("  " + clip.padEnd(20) + out.join("  "));
}
console.log("total leg points through the cape: " + sum);
