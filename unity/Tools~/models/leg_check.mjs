// Legs and the floor in hits, deaths and defeat, as the game plays them: the ground clamp (BodyPhysics.Clamp), then the leg rule
// (Core/Rig/LegFloor.cs; keep Solve below equal to it). Prints, per hero, the worst frame without and with the rule.
//   node leg_check.mjs [--poses DIR] [--all] [--json OUT] [HERO ...]     default: every heroes_hd model
// Legacy-rig heroes are posed from the shared clips (tear_check.mjs; within 2 points of two real builds' SBTEAR sunk for the body).
// Library-rig heroes (RigProfiles.Table) play through Unity's retargeting, which this cannot do: give them poses exported by the
// game's own HumanoidRig (Tools~/posebox), NAME.json per hero, or they are refused. Cloth on springs (sb_) is left out: the game
// moves it, and Ashmira's cape read as a quarter of her under the floor.
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadHero, skin, skinWorld } from "./tear_check.mjs"; import { colliders, clampLift } from "./sunk_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), UP = 1;
export const CLIPS = ["Hit_Chest", "Hit_Head", "Hit_Kneel", "Death01", "Defeat_Slump"], US = [.08, .16, .24, .32, .4, .48, .56, .64, .72, .8, .9, 1];
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], mulS = (a, s) => a.map((x) => x * s), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.sqrt(dot(a, a)), norm = (a) => { const l = len(a) || 1; return mulS(a, 1 / l); }, cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const posOf = (m) => [m[12], m[13], m[14]];
// rotate matrix m (column-major) about point c by the shortest turn from a to b
function turn(a, b) { const u = norm(a), v = norm(b), c = cross(u, v), w = 1 + dot(u, v); if (w < 1e-6) return [0, 0, 0, 1]; const l = Math.hypot(...c, w); return [c[0] / l, c[1] / l, c[2] / l, w / l]; }
const rot = (q, v) => { const t = mulS(cross(q, v), 2); return add(add(v, mulS(t, q[3])), cross(q, t)); };
function spin(m, q, c) { const o = Float64Array.from(m); for (const k of [0, 4, 8]) { const r = rot(q, [m[k], m[k + 1], m[k + 2]]); o[k] = r[0]; o[k + 1] = r[1]; o[k + 2] = r[2]; } const p = add(c, rot(q, sub(posOf(m), c))); o[12] = p[0]; o[13] = p[1]; o[14] = p[2]; return o; }
const shift = (m, d) => { const o = Float64Array.from(m); o[12] += d[0]; o[13] += d[1]; o[14] += d[2]; return o; };
// LegFloor.Bend: the knee for an ankle goal, in the clip's own bend plane; the goal is pulled in when the leg is too short
export function bend(hip, knee, ankle, goal) {
  const la = len(sub(knee, hip)), lb = len(sub(ankle, knee)), to = sub(goal, hip), c = Math.max(Math.abs(la - lb) + 1e-4, Math.min(la + lb - 1e-4, len(to))), dir = norm(to);
  let pole = sub(knee, hip); pole = sub(pole, mulS(dir, dot(pole, dir))); if (len(pole) < 1e-4) pole = sub([0, 1, 0], mulS(dir, dir[1])); pole = norm(pole);
  const cosA = Math.max(-1, Math.min(1, (la * la + c * c - lb * lb) / (2 * la * c))); return { knee: add(hip, add(mulS(dir, la * cosA), mulS(pole, la * Math.sqrt(1 - cosA * cosA)))), ankle: add(hip, mulS(dir, c)) };
}
const MAXTILT = .6;   // radians the ankle may turn
const DIRS = []; for (let x = -1; x <= 1; x++) for (let y = -1; y <= 1; y++) for (let z = -1; z <= 1; z++) if (x || y || z) DIRS.push(norm([x, y, z]));
export function rig(h) {
  const idx = (n) => h.names.indexOf(n), dom = []; for (let v = 0; v < h.nv; v++) { let bw = -1, bj = 0; for (let q = 0; q < 4; q++) if (h.W[v * 4 + q] > bw) { bw = h.W[v * 4 + q]; bj = h.J[v * 4 + q]; } dom.push(h.spring[v] ? -1 : bj); }
  const legs = ["l", "r"].map((s) => { const digi = idx("meta_" + s) >= 0, end = digi ? "meta_" + s : "foot_" + s, skinOf = (n, keep) => { const k = h.joints.indexOf(idx(n)); if (k < 0) return null; const ib = h.ibm.subarray(k * 16, k * 16 + 16), pts = []; for (let v = 0; v < h.nv; v++) if (dom[v] === k) { const x = h.P[v * 3], y = h.P[v * 3 + 1], z = h.P[v * 3 + 2]; const q = [ib[0] * x + ib[4] * y + ib[8] * z + ib[12], ib[1] * x + ib[5] * y + ib[9] * z + ib[13], ib[2] * x + ib[6] * y + ib[10] * z + ib[14]]; if (!keep || keep(q)) pts.push(q); } if (!pts.length) return null; return { node: idx(n), pts: DIRS.map((d) => pts.reduce((a, b) => (dot(b, d) > dot(a, d) ? b : a))) }; };
    const rest = skin(h, null, 0).world, inv = (i, v) => { const m = rest[i]; return [0, 4, 8].map((k) => (m[k] * v[0] + m[k + 1] * v[1] + m[k + 2] * v[2]) / Math.hypot(m[k], m[k + 1], m[k + 2]) ** 2); }, C = idx("calf_" + s), E = idx(end), axis = C >= 0 && E >= 0 ? inv(C, sub(posOf(rest[E]), posOf(rest[C]))) : [0, 1, 0], up = E >= 0 ? inv(E, [0, 1, 0]) : [0, 1, 0];   // the ankle in the calf's frame; which way is up in the standing foot's
    return { side: s, thigh: idx("thigh_" + s), calf: idx("calf_" + s), end: idx(end), shank: skinOf("calf_" + s, (q) => dot(q, axis) > .5 * dot(axis, axis)), up, foot: ["meta_" + s, "foot_" + s, "ball_" + s].map((n) => skinOf(n)).filter(Boolean) }; });
  const kids = h.names.map(() => []); h.names.forEach((_, i) => { if (h.parent[i] !== undefined) kids[h.parent[i]].push(i); }); const subtree = (i) => [i, ...kids[i].flatMap(subtree)];
  return { legs, subtree, dom, root: idx("pelvis") };
}
const lowPt = (w, s) => { const m = w[s.node]; let b = [0, 9, 0]; for (const p of s.pts) { const y = m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13]; if (y < b[1]) b = [m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12], y, m[2] * p[0] + m[6] * p[1] + m[10] * p[2] + m[14]]; } return b; };
const sm = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const bare = (L) => !L.foot.length;   // a gown with no foot skin of its own (Lune, Wenna): nothing to rest
const low = (w, s) => { const m = w[s.node]; let y = 9; for (const p of s.pts) y = Math.min(y, m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13]); return y; };
// world: node matrices after the clamp; lift: what the clamp raised this frame
export function legRule(r, world, lift) {
  const w = world.slice();
  for (const L of r.legs) { if (L.thigh < 0 || L.calf < 0 || L.end < 0 || bare(L)) continue; const under = r.subtree(L.thigh), shank = r.subtree(L.calf), foot = r.subtree(L.end); let goal = add(posOf(w[L.end]), [0, -lift, 0]);
    const place = () => { const hip = posOf(w[L.thigh]), k0 = posOf(w[L.calf]), e0 = posOf(w[L.end]), b = bend(hip, k0, e0, goal); const keep = new Map(foot.map((i) => [i, w[i]]));
      const q1 = turn(sub(k0, hip), sub(b.knee, hip)); for (const i of under) if (w[i]) w[i] = spin(w[i], q1, hip); const e1 = posOf(w[L.end]), q2 = turn(sub(e1, b.knee), sub(b.ankle, b.knee)); for (const i of shank) if (w[i]) w[i] = spin(w[i], q2, b.knee);
      const d = sub(posOf(w[L.end]), e0); for (const [i, m] of keep) if (m) w[i] = shift(m, d); goal = posOf(w[L.end]); };
    if (lift > 1e-4) place();
    // a foot standing level is raised whole (the planted foot of a kneel); one that points its toes down or back (the trailing leg, lying
    // face down) turns at the ankle first, or its whole shin would be hoisted for a few centimetres of toe
    const m = w[L.end], uy = m[1] * L.up[0] + m[5] * L.up[1] + m[9] * L.up[2], level = sm(.45, .8, uy), raise = (d) => { goal = add(posOf(w[L.end]), [0, d, 0]); place(); }, footLow = () => Math.min(...L.foot.map((f) => low(w, f)));
    for (let n = 0; n < 3; n++) { const d = Math.max(L.shank ? -low(w, L.shank) : 0, -footLow() * level); if (d < .004) break; raise(d); }
    let left = MAXTILT * (1 - level); for (let n = 0; n < 3 && left > .01; n++) { const p = L.foot.map((f) => lowPt(w, f)).reduce((a, b) => (b[1] < a[1] ? b : a)); if (p[1] > -.004) break; const c = posOf(w[L.end]), o = sub(p, c), flat = Math.hypot(o[0], o[2]), R = len(o); if (flat < .03) break; const a0 = Math.asin(o[1] / R), a1 = Math.asin(Math.max(-1, Math.min(1, -c[1] / R))), a = Math.min(left, Math.max(0, a1 - a0)); left -= a; const ax = norm([-o[2], 0, o[0]]), q = [ax[0] * Math.sin(a / 2), 0, ax[2] * Math.sin(a / 2), Math.cos(a / 2)]; for (const i of foot) if (w[i]) w[i] = spin(w[i], rot(q, o)[1] > o[1] ? q : [-q[0], 0, -q[2], q[3]], c); }
    for (let n = 0; n < 2; n++) { const d = -footLow(); if (d < .004) break; raise(d); } }
  return w;
}
export function measure(h, r, world, lift) { const pos = skinWorld(h, world); let un = 0, n = 0; const legLow = [9, 9], S = { l: 0, r: 1 }; for (let v = 0; v < h.nv; v++) { if (r.dom[v] < 0) continue; const nm = h.names[h.joints[r.dom[v]]]; if (/^acc_form/.test(nm)) continue; const y = pos[v * 3 + 1]; n++; if (y < -.03) un++; const m = nm.match(/^(calf|meta|foot|ball)_([lr])$/); if (m) legLow[S[m[2]]] = Math.min(legLow[S[m[2]]], y); } return { under: 100 * un / n, legLow }; }
export function posesOf(dir, id, h) { const f = dir && path.join(dir, id + ".json"); if (!f || !fs.existsSync(f)) return null; const d = JSON.parse(fs.readFileSync(f, "utf8")), at = new Map(d.poses.map((p) => [p.clip + "@" + p.u, p.m])), k = h.names.map((n) => d.nodes.indexOf(n));
  const M = (p) => { const [tx, ty, tz, x, y, z, q, s] = p; return Float64Array.from([(1 - 2 * (y * y + z * z)) * s, 2 * (x * y + z * q) * s, 2 * (x * z - y * q) * s, 0, 2 * (x * y - z * q) * s, (1 - 2 * (x * x + z * z)) * s, 2 * (y * z + x * q) * s, 0, 2 * (x * z + y * q) * s, 2 * (y * z - x * q) * s, (1 - 2 * (x * x + y * y)) * s, 0, tx, ty, tz, 1]); };
  return (c, u) => { const m = at.get(c + "@" + u); return m ? k.map((i) => i < 0 ? null : M(m.slice(i * 8, i * 8 + 8))) : null; }; }
const libraryRig = (id) => new RegExp(`\\["${id}"\\] = P\\(`).test(fs.readFileSync(path.join(HERE, "../../Assets/Sigilbound/Core/Rig/RigProfiles.cs"), "utf8"));
// the node matrices of one frame after the clamp, without and with the rule
export function framesOf(h, r, id, poses, clip, u, raw = false) { const get = posesOf(poses, id, h); if (libraryRig(id) && !get) throw new Error("library rig: needs --poses (Tools~/posebox)"); let w = get ? get(clip, u) : skin(h, clip, u).world; const lift = clampLift(h, colliders(h, id), id, w, clip); if (lift > 0) { const s = new Set(r.subtree(r.root)); w = w.map((m, i) => s.has(i) ? shift(m, [0, lift, 0]) : m); } return [raw ? (get ? get(clip, u) : skin(h, clip, u).world) : w, legRule(r, w, lift)]; }   // raw: the first without the clamp either
export function hero(file, id, poses) {
  const h = loadHero(file), r = rig(h), lib = libraryRig(id), get = posesOf(poses, id, h); if (lib && !get) throw new Error("library rig: needs --poses (Tools~/posebox)");
  const caps = colliders(h, id), all = r.subtree(r.root), rows = [];
  for (const clip of CLIPS) for (const u of US) { let w = get ? get(clip, u) : skin(h, clip, u).world; if (!w) continue; const lift = clampLift(h, caps, id, w, clip); if (lift > 0) { const s = new Set(all); w = w.map((m, i) => s.has(i) ? shift(m, [0, lift, 0]) : m); } const a = measure(h, r, w, lift), b = measure(h, r, legRule(r, w, lift), lift); rows.push({ clip, u, lift, under0: a.under, under1: b.under, leg0: a.legLow, leg1: b.legLow }); }
  return { id, rows };
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2), opt = (n) => { const i = args.indexOf(n); return i < 0 ? null : args.splice(i, 2)[1]; }, poses = opt("--poses"), json = opt("--json"), dir = opt("--models") ?? path.join(HERE, "heroes_hd"); const out = []; const ids = args.length ? args : fs.readdirSync(dir).map((f) => f.match(/^SB_Hero_(.+)_HD\.glb$/)?.[1]).filter(Boolean);
  for (const id of ids) try { out.push(hero(path.join(dir, `SB_Hero_${id}_HD.glb`), id, poses)); } catch (e) { console.log(id, "skipped:", e.message); }
  const cm = (x) => (100 * x).toFixed(0).padStart(4), sum = (R, k) => { const kneel = R.rows.filter((q) => /^Hit/.test(q.clip)), lie = R.rows.filter((q) => !/^Hit/.test(q.clip) && q.u >= .72), m = (a, f, g) => a.length ? g(...a.map(f)) : 0; return { hit: m(kneel, (q) => Math.min(...q["leg" + k]), Math.min), lie: m(lie, (q) => Math.min(...q["leg" + k]), Math.min), hover: m(lie, (q) => Math.max(...q["leg" + k]), Math.max), under: m(lie, (q) => q["under" + k], Math.max) }; };
  out.forEach((R) => { R.a = sum(R, 0); R.b = sum(R, 1); }); out.sort((x, y) => Math.min(x.a.hit, x.a.lie) - Math.min(y.a.hit, y.a.lie)); console.log("cm: the lowest leg skin in hits, the lowest lying, the highest-hanging lying leg's lowest point; % of the body under the floor lying. without -> with the rule");
  for (const R of out) console.log(R.id.padEnd(11), `hit ${cm(R.a.hit)} ->${cm(R.b.hit)} | lying ${cm(R.a.lie)} ->${cm(R.b.lie)} | hover ${cm(R.a.hover)} ->${cm(R.b.hover)} | under ${R.a.under.toFixed(0).padStart(3)}% -> ${R.b.under.toFixed(0).padStart(3)}%`); if (json) fs.writeFileSync(json, JSON.stringify(out));
}
