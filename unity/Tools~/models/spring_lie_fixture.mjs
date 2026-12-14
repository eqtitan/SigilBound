// Writes unity/Tests~/fixtures/spring_lie_gravity.json: Talvo's and Vorgrim's tails on their real clips, as gear_sim.mjs simulates them (the
// solver's inputs and its output). SpringTests.cs runs the game's solver on the same inputs: the two must agree, and SpringRig.LieGravity
// must change nothing outside the face-down fall and the dodge roll. "lift" is, for every clip in the bundle, the highest the tail's base
// ever points (sine of its elevation): at 0 or below the pull is off, so the clip is untouched. Run again after a change to the tails' rig, their settings or the solver:
//   node spring_lie_fixture.mjs
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { Solver, simulate } from "./gear_sim.mjs";
import { readGlb } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), r5 = (a) => a.map((x) => Math.round(x * 1e5) / 1e5);
const CLIPS = { Jog_Fwd_Loop: 40, Death01: 70, Defeat_Slump: 170, Roll: 116 };   // frames kept, from the clip's start
const update = Solver.prototype.update, carry = Solver.prototype.carry; let log = null, move = null;
Solver.prototype.carry = function (r, t) { move = r5([...r, ...t]); return carry.call(this, r, t); };
Solver.prototype.update = function (dt, aRot, aPos, caps, kin) {
  if (this.rig.LieGravity > 0) log?.push({ s: this, c: move, ar: r5([...aRot[0]]), ap: r5([...aPos[0]]), caps: caps.flatMap((c) => r5([...c.A, ...c.B, c.R])) }); move = null;
  return update.call(this, dt, aRot, aPos, caps, kin);
};
const WARM = 60, heroes = {};   // simulate() settles in the idle for 60 steps first: dropped, the replay below starts from rest
for (const id of ["talvo", "vorgrim"]) {
  const h = heroes[id] = { clips: {} };
  for (const [clip, n] of Object.entries(CLIPS)) {
    log = []; simulate(id, { clips: [clip], views: [], carry: true }); const fr = log.slice(WARM, WARM + n), src = fr[0].s; log = null;
    const s = new Solver(src.parent, src.anchor, src.lpos, src.lrot, src.axis, src.rig);
    h.joints = src.parent.map((p, i) => ({ parent: p, lpos: src.lpos[i], lrot: src.lrot[i], axis: src.axis[i] }));
    h.clips[clip] = fr.map(({ c, ar, ap, caps }) => {   // the same rounded numbers the C# test reads
      if (c) carry.call(s, c.slice(0, 4), c.slice(4));
      const cp = []; for (let k = 0; k < caps.length; k += 7) cp.push({ A: caps.slice(k, k + 3), B: caps.slice(k + 3, k + 6), R: caps[k + 6] });
      update.call(s, 1 / 60, src.anchor.map(() => ar), src.anchor.map(() => ap), cp, false);
      return { c, ar, ap, caps, out: r5(s.local.flatMap((q) => [...q])) };
    });
  }
}
const rot = (q, v) => { const c = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], t = c(q, v).map((x) => 2 * x), u = c(q, t); return v.map((x, i) => x + q[3] * t[i] + u[i]); };
const all = readGlb(path.join(HERE, "ubc_anims.glb")).animations.map((a) => a.name);
for (const id of ["talvo", "vorgrim"]) {
  const h = heroes[id]; h.lift = {}; const j = h.joints[0], L = Math.hypot(...j.axis), dir = rot(j.lrot, j.axis).map((x) => x / L);
  for (const clip of all) { log = []; simulate(id, { clips: [clip], views: [] }); h.lift[clip] = +Math.max(...log.slice(WARM).map((f) => rot(f.ar, dir)[1])).toFixed(3); log = null; }
}
const file = path.join(HERE, "..", "..", "Tests~", "fixtures", "spring_lie_gravity.json");
fs.writeFileSync(file, JSON.stringify({ heroes }) + "\n"); console.log(path.basename(file), (fs.statSync(file).size / 1024).toFixed(0), "KB");
