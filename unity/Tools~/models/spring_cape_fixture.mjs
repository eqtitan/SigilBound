// Writes unity/Tests~/fixtures/spring_cape.json: three caped heroes (Clemence, Vorgrim; Kaija on her back for Under) played as the game plays them (gear_sim playTour at 20 fps:
// one solver update per frame of 1/20 s, so three blended steps a frame) with their cape settings from Core/Kit/SpringRigs.cs - Hang, Sheet and
// Segments on (cape system, docs/sigilbound/art/CAPE_SYSTEM.md). It records the solver's inputs (rounded) and gear_sim's output on those rounded
// inputs; SpringTests 6k replays them through Core/SpringSolver.cs and the two must agree. Run again after a change to the solver, these
// heroes' cape chains or their settings:   node spring_cape_fixture.mjs
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { Solver, playTour } from "./gear_sim.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), r5 = (a) => a.map((x) => Math.round(x * 1e5) / 1e5);
const update = Solver.prototype.update; let log = null;
Solver.prototype.update = function (dt, aRot, aPos, caps, kin) {
  if (log && (this.rig.Hang > 0 || this.rig.Under > 0)) log.push({ s: this, dt, ar: aRot.map((q) => r5([...q])), ap: aPos.map((v) => r5([...v])), caps: caps.flatMap((c) => r5([...c.A, ...c.B, c.R])), kin });
  return update.call(this, dt, aRot, aPos, caps, kin);
};
const heroes = {};
// Kaija: Under alone (SpringRig.Under), on her back in Death01 - the floor rule for the whole cape at once
for (const [id, strike] of [["clemence", "Sword_Attack"], ["vorgrim", "Sword_Attack"], ["kaija", null]]) {
  log = [];
  if (strike) { playTour(id, { fps: 20, views: [], gearRoll: strike }); playTour(id, { fps: 20, views: [], clips: ["Defeat_Slump"] }); }
  else playTour(id, { fps: 20, views: [], clips: ["Death01"] });
  // 140 frames: the slump's last frames are chaotic contact, where the game's floats and this file's doubles drift apart (Clemence at half
  // sheet: first gap over 1e-5 at frame 147); the frames kept cover the roll and the fall
  const fr = log.slice(0, 140); log = null; const src = fr[0].s;
  const s = new Solver(src.parent, src.anchor, src.lpos, src.lrot, src.axis, src.rig);
  const frames = fr.map(({ dt, ar, ap, caps, kin }) => {
    const cp = []; for (let k = 0; k < caps.length; k += 7) cp.push({ A: caps.slice(k, k + 3), B: caps.slice(k + 3, k + 6), R: caps[k + 6] });
    update.call(s, dt, ar, ap, cp, kin);
    return { dt, kin, ar: ar.flat(), ap: ap.flat(), caps, out: r5(s.local.flatMap((q) => [...q])) };
  });
  heroes[id] = { joints: src.parent.map((p, i) => ({ parent: p, anchor: src.anchor[i], lpos: src.lpos[i], lrot: src.lrot[i], axis: src.axis[i] })), frames };
  console.log(id, frames.length, "frames,", src.parent.length, "joints");
}
const file = path.join(HERE, "..", "..", "Tests~", "fixtures", "spring_cape.json");
fs.writeFileSync(file, JSON.stringify({ heroes }) + "\n"); console.log(path.basename(file), (fs.statSync(file).size / 1024).toFixed(0), "KB");
