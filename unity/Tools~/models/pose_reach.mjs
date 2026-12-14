// Do the ten test poses (blenderforge/pose_check.py) ask for more than the game ever plays? (regen worker A, 2026-12-10, for
// the lead.) Read-only: it changes no limit and skips no pose.
//   node pose_reach.mjs HERO|FILE.glb [--clips A,B] [--frames 24] [--report pose_check_report.json] [--json OUT.json]
//   ... --where POSE | --where CLIP@0.36   only lists WHERE that pose's stretched triangles sit in the rest pose, in 4 cm boxes
//   (x her left, y up, z front, cm), with how many grow and shrink and their rest edge length
// For one hero it prints:
//   1. the ten poses rebuilt here with pose_check.py's own directions and measure (a triangle counts when an edge is over
//      1.8x or under 0.45x its length in the relaxed idle pose; a pose fails at 0.5% of all triangles, or 3 cm under the
//      floor). --report prints pose_check's own number beside each, so the two methods can be seen to agree.
//   2. the SAME measure on every sampled frame of every clip the hero plays (clipcheck.txt: shared and hero clips).
//   3. per failing pose and limb: the angle the pose asks for (from the relaxed idle), the furthest any played clip takes
//      that limb the same way, the closest any clip comes to the pose (degrees), and the stretch in that very frame.
//      Upper arms are measured against the chest (spine_03), thighs against the pelvis, forearms and shins against the
//      bone above: the bends that stretch the skin, whatever way the body faces.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url)), argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const file = argv[0].endsWith(".glb") ? path.resolve(argv[0]) : path.join(HERE, "heroes_hd", `SB_Hero_${argv[0]}_HD.glb`);
const id = (path.basename(file, ".glb").match(/^SB_Hero_(.+)_HD$/) || [])[1] || argv[0], F = +opt("--frames", 24);
const LIMIT = 0.5, HI = Math.log(1.8), LO = Math.log(0.45);
const line = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id);
const clips = opt("--clips") ? opt("--clips").split(",") : line.trim().split(/\s+/).slice(1);

const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const mul = (a, s) => a.map((x) => x * s), add = (...v) => v.reduce((a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]]);
const norm = (a) => mul(a, 1 / Math.hypot(...a)), cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const deg = (a, b) => Math.acos(Math.max(-1, Math.min(1, dot(a, b)))) * 180 / Math.PI;
const mmul = (a, b) => { const r = new Float64Array(16); for (let c = 0; c < 4; c++) for (let k = 0; k < 4; k++) { let s = 0; for (let j = 0; j < 4; j++) s += a[j * 4 + k] * b[c * 4 + j]; r[c * 4 + k] = s; } return r; };
const col = (m, c) => norm([m[c * 4], m[c * 4 + 1], m[c * 4 + 2]]), at = (m) => [m[12], m[13], m[14]];
const inFrame = (m, v) => [dot(col(m, 0), v), dot(col(m, 1), v), dot(col(m, 2), v)];

const h = loadHero(file), BONE = { hips: "pelvis", head: "Head", uparm_l: "upperarm_l", loarm_l: "lowerarm_l", uparm_r: "upperarm_r", loarm_r: "lowerarm_r", upleg_l: "thigh_l", loleg_l: "calf_l", upleg_r: "thigh_r", loleg_r: "calf_r", chest: "spine_03" };
const ix = Object.fromEntries(Object.entries(BONE).map(([r, n]) => [r, h.names.indexOf(n)]));
const PARENT = { uparm_l: "chest", uparm_r: "chest", upleg_l: "hips", upleg_r: "hips", loarm_l: "uparm_l", loarm_r: "uparm_r", loleg_l: "upleg_l", loleg_r: "upleg_r" };
const rest = skin(h, null, 0), RW = rest.world, J = (r) => at(RW[ix[r]]);
const up = norm(sub(J("head"), J("hips"))); let left = sub(J("uparm_l"), J("uparm_r")); left = norm(sub(left, mul(up, dot(left, up)))); const fwd = norm(cross(left, up));
const D = (f = 0, l = 0, u = 0) => norm(add(mul(fwd, f), mul(left, l), mul(up, u)));
// pose_check.py's POSES, unchanged
const POSES = {
  tpose: { uparm_l: D(0, 1), loarm_l: D(0, 1), uparm_r: D(0, -1), loarm_r: D(0, -1) },
  idle: { uparm_l: D(0, .3, -1), loarm_l: D(.15, .25, -1), uparm_r: D(0, -.3, -1), loarm_r: D(.15, -.25, -1) },
  walk: { upleg_l: D(.45, 0, -1), loleg_l: D(.15, 0, -1), upleg_r: D(-.35, 0, -1), loleg_r: D(-.6, 0, -1), uparm_l: D(-.4, .2, -1), uparm_r: D(.4, -.2, -1) },
  run: { upleg_l: D(.9, 0, -1), loleg_l: D(-.3, 0, -1), upleg_r: D(-.5, 0, -1), loleg_r: D(-1.2, 0, -.6), uparm_l: D(-.7, .2, -1), loarm_l: D(.6, 0, -.3), uparm_r: D(.7, -.2, -1), loarm_r: D(1, 0, .3) },
  overhead: { uparm_r: D(0, -.3, 1), loarm_r: D(-.3, -.1, 1), uparm_l: D(.3, .4, -1) },
  thrust: { uparm_r: D(1, -.2), loarm_r: D(1), uparm_l: D(-.2, .4, -1), upleg_l: D(.5, 0, -1), loleg_l: D(0, 0, -1) },
  cast: { uparm_l: D(1, .25, .2), loarm_l: D(1, 0, .3), uparm_r: D(1, -.25, .2), loarm_r: D(1, 0, .3) },
  crouch: { upleg_l: D(.8, .15, -.6), loleg_l: D(-.25, 0, -1), upleg_r: D(.8, -.15, -.6), loleg_r: D(-.25, 0, -1), uparm_l: D(.5, .3, -1), uparm_r: D(.5, -.3, -1) },
  kneel: { upleg_l: D(1, 0, -.1), loleg_l: D(0, 0, -1), upleg_r: D(-.15, 0, -1), loleg_r: D(-1, 0, -.1), uparm_l: D(0, .3, -1), uparm_r: D(.3, -.3, -1) },
  lying: { uparm_l: D(0, 1, -.3), uparm_r: D(0, -1, -.3) },   // laid on the back: the same skin as standing, so only the floor differs
};
const ORDER = ["uparm_l", "loarm_l", "uparm_r", "loarm_r", "upleg_l", "loleg_l", "upleg_r", "loleg_r"];
const kids = h.names.map(() => []); h.names.forEach((_, i) => { if (h.parent[i] !== undefined) kids[h.parent[i]].push(i); });
const under = (i) => [i, ...kids[i].flatMap(under)], tree = Object.fromEntries(ORDER.map((r) => [r, under(ix[r])]));
function poseWorld(spec) {   // pose_check.aim: turn the bone's own long axis (its local Y) the shortest way onto the target
  const W = RW.map((m) => Float64Array.from(m));
  for (const r of ORDER) { if (!spec[r]) continue;
    const y = col(W[ix[r]], 1), t = spec[r], ax = cross(y, t), s = Math.hypot(...ax), c = dot(y, t), o = at(W[ix[r]]); if (s < 1e-9) continue;
    const [x, yy, z] = mul(ax, 1 / s), k = 1 - c;
    const R = [c + x * x * k, yy * x * k + z * s, z * x * k - yy * s, 0, x * yy * k - z * s, c + yy * yy * k, z * yy * k + x * s, 0, x * z * k + yy * s, yy * z * k - x * s, c + z * z * k, 0, 0, 0, 0, 1];
    for (let a = 0; a < 3; a++) R[12 + a] = o[a] - (R[a] * o[0] + R[4 + a] * o[1] + R[8 + a] * o[2]);
    for (const i of tree[r]) W[i] = mmul(R, W[i]); }
  return W;
}
function skinWith(W) {
  const M = h.joints.map((ji, k) => mmul(W[ji], h.ibm.subarray(k * 16, k * 16 + 16))), out = new Float64Array(h.nv * 3);
  for (let v = 0; v < h.nv; v++) { const x = h.P[v * 3], y = h.P[v * 3 + 1], z = h.P[v * 3 + 2];
    for (let k = 0; k < 4; k++) { const w = h.W[v * 4 + k]; if (w <= 0) continue; const m = M[h.J[v * 4 + k]]; for (let a = 0; a < 3; a++) out[v * 3 + a] += w * (m[a] * x + m[4 + a] * y + m[8 + a] * z + m[12 + a]); } }
  return out;
}
const dom = Array.from({ length: h.nv }, (_, v) => { let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k; return h.names[h.joints[h.J[v * 4 + b]]]; });
const feet = dom.map((n) => /^(foot|ball)/.test(n)), REF = skinWith(poseWorld(POSES.idle)), T = h.I.length / 3;
const len = (P, a, b) => Math.hypot(P[a * 3] - P[b * 3], P[a * 3 + 1] - P[b * 3 + 1], P[a * 3 + 2] - P[b * 3 + 2]);
const refLen = new Float64Array(h.I.length); for (let t = 0; t < T; t++) for (let e = 0; e < 3; e++) refLen[t * 3 + e] = len(REF, h.I[t * 3 + e], h.I[t * 3 + (e + 1) % 3]);
function stretch(P) {
  let bad = 0; const own = {};
  for (let t = 0; t < T; t++) { let w = 0; for (let e = 0; e < 3; e++) { const r = refLen[t * 3 + e]; if (r < 1e-5) continue; const k = Math.log(Math.max(len(P, h.I[t * 3 + e], h.I[t * 3 + (e + 1) % 3]) / r, 1e-4)); if (Math.abs(k) > Math.abs(w)) w = k; }
    if (w > HI || w < LO) { bad++; const n = dom[h.I[t * 3]]; own[n] = (own[n] || 0) + 1; } }
  return { pct: bad / T * 100, own: Object.entries(own).sort((a, b) => b[1] - a[1]).slice(0, 3).map(([n, c]) => `${n} ${(c / T * 100).toFixed(2)}%`).join(", ") };
}
if (opt("--where")) {
  const [n, u] = opt("--where").split("@"), P = POSES[n] ? skinWith(poseWorld(POSES[n])) : skin(h, n, +u).pos, box = {};
  for (let t = 0; t < T; t++) { let w = 0, l = 0; for (let e = 0; e < 3; e++) { const r = refLen[t * 3 + e]; if (r < 1e-5) continue; l += r / 3; const k = Math.log(Math.max(len(P, h.I[t * 3 + e], h.I[t * 3 + (e + 1) % 3]) / r, 1e-4)); if (Math.abs(k) > Math.abs(w)) w = k; }
    if (w <= HI && w >= LO) continue; const c = [0, 1, 2].map((a) => [0, 1, 2].reduce((q, e) => q + rest.pos[h.I[t * 3 + e] * 3 + a], 0) / 3), k = c.map((v) => Math.round(v * 25) * 4).join(",");
    const b = box[k] ||= { n: 0, up: 0, l: 0, own: {} }; b.n++; if (w > 0) b.up++; b.l += l; const d = dom[h.I[t * 3]]; b.own[d] = (b.own[d] || 0) + 1; }
  for (const [k, b] of Object.entries(box).sort((a, c) => c[1].n - a[1].n).slice(0, 24)) console.log(`${k.padEnd(14)} ${b.n} faces, ${b.up} grow, ${b.n - b.up} shrink, edge ${(b.l / b.n * 100).toFixed(1)} cm  ${Object.keys(b.own).join("/")}`);
  process.exit(0);
}
const lowest = (P, only) => { let m = Infinity; for (let v = 0; v < h.nv; v++) if (!only || feet[v]) m = Math.min(m, P[v * 3 + 1]); return m; }, FLOOR = lowest(rest.pos);
const rel = (W, r) => inFrame(W[ix[PARENT[r]]], col(W[ix[r]], 1));

const report = opt("--report") ? JSON.parse(fs.readFileSync(opt("--report"), "utf8")).poses : null, out = { hero: id, limit_pct: LIMIT, poses: {}, clips: {}, reach: [] };
console.log(`== ${id}: ten poses (limit ${LIMIT}%, floor -3 cm)`);
const idleRel = {}, iw = poseWorld(POSES.idle); for (const r of ORDER) idleRel[r] = rel(iw, r);
for (const [n, spec] of Object.entries(POSES)) {
  const W = poseWorld(spec), P = skinWith(W), s = stretch(P), floor = n === "lying" ? 0 : (lowest(P) - lowest(P, true)) * 100, fail = [];
  if (s.pct >= LIMIT) fail.push("stretch"); if (n !== "lying" && floor <= -3) fail.push("floor");
  out.poses[n] = { pct: +s.pct.toFixed(3), owners: s.own, under_floor_cm: +floor.toFixed(1), fail, W };
  console.log(`${n.padEnd(9)} ${s.pct.toFixed(2)}%${report ? ` (pose_check ${report[n].stretched_tri_share_pct.toFixed(2)}%)` : ""}  floor ${floor.toFixed(1)} cm  ${fail.length ? "FAIL " + fail.join("+") : "pass"}  ${s.own}`);
}
const frames = [];
for (const c of clips) { let best = { pct: -1 };
  for (let k = 0; k < F; k++) { const u = F > 1 ? k / (F - 1) * 0.999 : 0, { pos, world } = skin(h, c, u), s = stretch(pos); const fr = { c, u, ...s, rel: Object.fromEntries(ORDER.map((r) => [r, rel(world, r)])) }; frames.push(fr); if (s.pct > best.pct) best = fr; }
  out.clips[c] = { peak_pct: +best.pct.toFixed(3), at: +best.u.toFixed(2), owners: best.own }; }
console.log(`-- same measure on the ${clips.length} clips ${id} plays, ${F} frames each, worst frame`);
for (const [c, r] of Object.entries(out.clips).sort((a, b) => b[1].peak_pct - a[1].peak_pct)) console.log(`${r.peak_pct.toFixed(2)}%${r.peak_pct >= LIMIT ? " OVER" : "     "} ${c} at ${(r.at * 100).toFixed(0)}%  ${r.owners}`);
console.log("-- do clips reach the failing poses? (degrees, limb against its parent)");
for (const [n, p] of Object.entries(out.poses)) { if (!p.fail.length) continue;
  for (const r of ORDER) { if (!POSES[n][r] || !/^up/.test(r)) continue;
    if (p.fail.includes("stretch") && !p.fail.includes("floor") && !new RegExp(r.startsWith("uparm") ? "arm|clavicle|spine_03" : "thigh|pelvis|calf").test(p.owners)) continue;
    const want = rel(p.W, r), from = deg(idleRel[r], want); let near = { d: 999 }, far = 0, axis = from > 5 ? norm(cross(idleRel[r], want)) : null;
    const side = axis && cross(axis, idleRel[r]);
    for (const f of frames) { const d = deg(f.rel[r], want); if (d < near.d) near = { d, f };
      if (axis) far = Math.max(far, Math.atan2(dot(f.rel[r], side), dot(f.rel[r], idleRel[r])) * 180 / Math.PI * (Math.abs(dot(f.rel[r], axis)) < 0.7 ? 1 : 0)); }
    const row = { pose: n, limb: r, asks_deg: +from.toFixed(0), clips_reach_deg: +far.toFixed(0), closest_deg: +near.d.toFixed(0), in_clip: near.f.c, at: +near.f.u.toFixed(2), stretch_there_pct: +near.f.pct.toFixed(2) }; out.reach.push(row);
    console.log(`${n.padEnd(9)}${r}: pose asks ${row.asks_deg} from idle, clips go ${row.clips_reach_deg} that way; closest ${row.closest_deg} off, ${row.in_clip} at ${(row.at * 100).toFixed(0)}% (stretch there ${row.stretch_there_pct}%)`); } }
if (opt("--json")) { for (const p of Object.values(out.poses)) delete p.W; fs.writeFileSync(opt("--json"), JSON.stringify(out, null, 1)); }
