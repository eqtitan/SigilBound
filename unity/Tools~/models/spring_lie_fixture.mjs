// Writes unity/Tests~/fixtures/spring_lie_gravity.json: Talvo's and Vorgrim's tails on their real clips, as gear_sim.mjs simulates them (the
// solver's inputs and its output). SpringTests.cs runs the game's solver on the same inputs: the two must agree, and SpringRig.LieGravity
// must change nothing outside the face-down clip. Run again after a change to the tails' rig, their settings or the solver:
//   node spring_lie_fixture.mjs
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { Solver, simulate } from "./gear_sim.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), r5 = (a) => a.map((x) => Math.round(x * 1e5) / 1e5);
const CLIPS = { Jog_Fwd_Loop: 40, Death01: 70, Defeat_Slump: 170 };   // frames kept, from the clip's start
const update = Solver.prototype.update, carry = Solver.prototype.carry; let log = null, move = null;
Solver.prototype.carry = function (r, t) { move = r5([...r, ...t]); return carry.call(this, r, t); };
Solver.prototype.update = function (dt, aRot, aPos, caps, kin) {
  log?.push({ s: this, c: move, ar: r5([...aRot[0]]), ap: r5([...aPos[0]]), caps: caps.flatMap((c) => r5([...c.A, ...c.B, c.R])) }); move = null;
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
const file = path.join(HERE, "..", "..", "Tests~", "fixtures", "spring_lie_gravity.json");
fs.writeFileSync(file, JSON.stringify({ heroes }) + "\n"); console.log(path.basename(file), (fs.statSync(file).size / 1024).toFixed(0), "KB");
