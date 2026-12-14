// Cape behaviour measures (cape system, docs/sigilbound/art/CAPE_SYSTEM.md): plays a hero the way the game does (gear_sim playTour:
// the build's gear order run -> strike -> roll, and the clip tour from a settled idle) and measures, every frame, the faults the
// real builds kept showing, per clip:
//   stand  share of cloth joints pointing up (> 15 degrees) with nothing under them (no body collider or floor within 4 cm): a sail,
//          a fin or a board. Real cloth only points up when something holds it there.
//   clamp  share of joints held at the swing limit (MaxAngle): the limit, not gravity or the body, is deciding the shape.
//   joint  deepest chain joint inside a body collider it collides with (cm) - what the solver tests.
//   seg    deepest point of a whole BONE inside a body collider (cm) - what the eye sees: the cloth between joints.
//   gap    widest opening between neighbouring chains of one sheet over their rest spacing (cm): strips, walls, needles.
//   cross  neighbouring chains that swapped sides (count of joint pairs): a strip pulled between the legs, a fin.
//   low    lowest chain node (m).
//
//   node cape_measure.mjs HERO [--legacy (the old solver stepping)] [--fps 20] [--kinds cape,skirt] [--json OUT] [--glb F] [--set Key=V,...]
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { playTour, INTERP } from "./gear_sim.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const len = (a) => Math.hypot(a[0], a[1], a[2]), mpos = (m) => [m[12], m[13], m[14]];
const clamp01 = (x) => Math.max(0, Math.min(1, x));
// closest distance between segments p0-p1 and q0-q1
export function segSeg(p0, p1, q0, q1) {
  const d1 = sub(p1, p0), d2 = sub(q1, q0), r = sub(p0, q0), a = dot(d1, d1), e = dot(d2, d2), f = dot(d2, r);
  let s, t;
  if (a <= 1e-12 && e <= 1e-12) return len(r);
  if (a <= 1e-12) { s = 0; t = clamp01(f / e); }
  else {
    const c = dot(d1, r);
    if (e <= 1e-12) { t = 0; s = clamp01(-c / a); }
    else {
      const b = dot(d1, d2), den = a * e - b * b;
      s = den > 1e-12 ? clamp01((b * f - c * e) / den) : 0;
      t = (b * s + f) / e;
      if (t < 0) { t = 0; s = clamp01(-c / a); } else if (t > 1) { t = 1; s = clamp01((b - c) / a); }
    }
  }
  const cp = [p0[0] + d1[0] * s, p0[1] + d1[1] * s, p0[2] + d1[2] * s], cq = [q0[0] + d2[0] * t, q0[1] + d2[1] * t, q0[2] + d2[2] * t];
  return len(sub(cp, cq));
}

export function measureFrame(rig, world, kinds, acc) {
  for (const g of rig.groups) {
    if (!kinds.includes(g.kind) || !g.solver.tip) continue;
    const S = g.solver, R = g.rig, jr = R.JointRadius, n = S.parent.length;
    const caps = g.caps.map((c) => ({ A: mpos(world[c.a]), B: c.b >= 0 ? mpos(world[c.b]) : mpos(world[c.a]), R: c.R }));
    const cosMax = R.MaxAngle > 0 ? Math.cos(R.MaxAngle * Math.PI / 180) : -2;
    let stand = 0, clampN = 0;
    for (let i = 0; i < n; i++) {
      const h = S.head[i], t = S.tip[i], rt = S.restTip[i], d = sub(t, h), L = len(d) || 1e-9;
      if (h[1] < acc.low) acc.low = h[1]; if (t[1] < acc.low) acc.low = t[1];
      const rd = sub(rt, h), c = dot(d, rd) / (L * (len(rd) || 1e-9));
      if (cosMax > -1.5 && c <= cosMax + 1e-3) clampN++;
      let near = t[1] < jr + 0.04;   // floor under it
      for (const cp of caps) {
        if (S.flat[i] && cp.R < 100) continue;   // a joint lying flat on the floor meets only the floor (FloorBand, by design)
        const dj = segSeg(t, t, cp.A, cp.B) - cp.R - jr, ds = segSeg(h, t, cp.A, cp.B) - cp.R - jr;
        if (-dj > acc.joint) acc.joint = -dj;
        if (-ds > acc.seg) acc.seg = -ds;
        if (ds < 0.04) near = true;
      }
      if (d[1] / L > 0.26 && !near) stand++;
    }
    acc.stand = Math.max(acc.stand, stand / n); acc.clamp = Math.max(acc.clamp, clampN / n);
    // neighbouring chains of one sheet: same anchor, consecutive, roots within 0.25 m at rest
    const starts = []; for (let i = 0; i < n; i++) if (S.parent[i] < 0) starts.push(i);
    for (let c = 0; c + 1 < starts.length; c++) {
      const a0 = starts[c], b0 = starts[c + 1], na = b0 - a0, nb = (c + 2 < starts.length ? starts[c + 2] : n) - b0;
      if (S.anchor[a0] !== S.anchor[b0] || len(sub(S.head[a0], S.head[b0])) > 0.25) continue;
      for (let k = 0; k < Math.min(na, nb); k++) {
        const pa = S.tip[a0 + k], pb = S.tip[b0 + k], ra = S.restTip[a0 + k], rb = S.restTip[b0 + k];
        const dv = sub(pb, pa), rv = sub(rb, ra);
        const gap = len(dv) - len(rv); if (gap > acc.gap) acc.gap = gap;
        if (dot(dv, rv) < 0) acc.cross++;
      }
    }
  }
}

export function strikeOf(id) {
  const f = path.join(HERE, "clipcheck.txt"); let set = [];
  if (fs.existsSync(f)) { const l = fs.readFileSync(f, "utf8").split(/\r?\n/).find((x) => x.split(" ")[0] === id); if (l) set = l.trim().split(" ").slice(1); }
  return set.find((c) => /Attack|Punch_Cross|Punch_Jab|Thrust|Shoot|Ult_/.test(c) && !/Enter/.test(c)) || "Sword_Attack";
}

// Every frame of the gear order (run, strike, roll) and of the clip tour, measured; returns { clip: metrics }.
export function measure(id, opts = {}) {
  const kinds = opts.kinds || ["cape", "skirt", "tail"], out = {};
  const blank = () => ({ stand: 0, clamp: 0, joint: 0, seg: 0, gap: 0, cross: 0, low: 9, frames: 0 });
  const onFrame = (prefix) => ({ world, rig, cur }) => { if (!prefix && /Idle/.test(cur)) return; const k = prefix + cur; /* the tour's idle holds include blends out of a fall: not a game path */ const a = (out[k] ||= blank()); a.frames++; measureFrame(rig, world, kinds, a); };
  const strike = strikeOf(id), base = { glb: opts.glb, fps: opts.fps || 20, views: [], rig: opts.rig, idle: opts.idle };
  playTour(id, { ...base, gearRoll: strike, onFrame: onFrame("gear:") });
  playTour(id, { ...base, clips: ["Run", strike, "Hit_Kneel", "Death01", "Defeat_Slump", "Roll"], onFrame: onFrame("") });
  INTERP.on = !process.env.SB_NO_INTERP;
  for (const v of Object.values(out)) for (const k of ["stand", "clamp"]) v[k] = +v[k].toFixed(2);
  for (const v of Object.values(out)) for (const k of ["joint", "seg", "gap"]) v[k] = +(v[k] * 100).toFixed(1);
  for (const v of Object.values(out)) v.low = +v.low.toFixed(3);
  return out;
}

function main() {
  const a = process.argv.slice(2), opt = (k) => { const i = a.indexOf(k); return i >= 0 ? a[i + 1] : undefined; };
  const id = a[0], rig = {};
  if (opt("--set")) for (const kv of opt("--set").split(",")) { const [k, v] = kv.split("="); rig[k] = +v; }
  const r = measure(id, { fps: opt("--fps") ? +opt("--fps") : 20, kinds: opt("--kinds")?.split(","), glb: opt("--glb"), legacy: a.includes("--legacy"), rig: Object.keys(rig).length ? rig : undefined });
  if (opt("--json")) fs.writeFileSync(opt("--json"), JSON.stringify({ id, r }, null, 1));
  console.log(`${id}  clip                      frames stand clamp joint  seg   gap cross   low`);
  for (const [c, v] of Object.entries(r)) console.log(`${id}  ${c.padEnd(26)}${String(v.frames).padStart(5)} ${v.stand.toFixed(2).padStart(5)} ${v.clamp.toFixed(2).padStart(5)} ${v.joint.toFixed(1).padStart(5)} ${v.seg.toFixed(1).padStart(5)} ${v.gap.toFixed(1).padStart(5)} ${String(v.cross).padStart(5)} ${v.low.toFixed(2).padStart(5)}`);
}
if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) main();
