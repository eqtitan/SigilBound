// Bakes owner mockups for the gear system (docs/sigilbound/art/CAPE_SYSTEM.md): plays a hero's real clips the way the game does
// (gear_sim playTour, one solver update per frame at 30 fps) twice - BEFORE = the old solver (no frame blending, one update per step,
// Hang/Sheet/Segments/Under off) and AFTER = the hero's settings in Core/Kit/SpringRigs.cs - and writes every skin joint's world matrix
// per frame. A three.js page (tools mockup/index.html) plays them on the hero's own GLB.
//   node gear_mockup.mjs OUT_DIR leofric clemence ysabeau [--after-glb DIR]   (DIR/SB_Hero_<id>_HD.glb: the AFTER model, e.g. cape_drape.py output)
// Writes OUT_DIR/<id>.glb, <id>_albedo.jpg, <id>.bin (Float32 column-major 4x4 per joint per frame) and OUT_DIR/heroes.json (index).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { playTour, INTERP } from "./gear_sim.mjs";
import { strikeOf } from "./cape_measure.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url)), FPS = 30;
const RUN_SPEED = 6;   // m/s: the Run clip is played with the hero running forward (a battle run-in is 6-12 m/s over 0.26-0.55 s), so the cloth trails as in the game
const OFF = { Hang: 0, Sheet: 0, Segments: 0, Under: 0 };

function idleOf(id) {
  const f = path.join(HERE, "clipcheck.txt"); let set = [];
  if (fs.existsSync(f)) { const l = fs.readFileSync(f, "utf8").split(/\r?\n/).find((x) => x.split(" ")[0] === id); if (l) set = l.trim().split(" ").slice(1); }
  return set.find((c) => /Idle/.test(c)) || "Sword_Idle";
}

function bake(id, clip, idle, before, glb, arig) {
  INTERP.on = !before;
  const frames = []; let joints = null, n = 0;
  playTour(id, {
    clips: [clip], views: [], fps: FPS, idle, glb, rig: before ? OFF : arig, legacySteps: before,
    travel: (name) => (clip === "Run" && /^(Jog|Run)/.test(name) ? RUN_SPEED : 0),
    onFrame: ({ h, world, cur }) => {
      n++;
      if (!joints) joints = h.j.skins[0].joints;
      const isIdle = clip === idle;
      if (isIdle ? n <= Math.round(1.6 * FPS) : cur === idle) return;   // the idle: after the tour's own 1.6 s settle; a clip: from its start (Run plays under its alias)
      const m = new Float32Array(joints.length * 16);
      joints.forEach((ji, k) => m.set(world[ji], k * 16));
      frames.push(m);
    },
  });
  INTERP.on = true;
  if (/^Death|Defeat/.test(clip)) for (let k = 0; k < FPS; k++) frames.push(frames[frames.length - 1]);   // hold the lying pose a second
  return { frames, joints };
}

function main() {
  const args = process.argv.slice(2), ai = args.indexOf("--after-glb"), adir = ai >= 0 ? args.splice(ai, 2)[1] : null;
  const ri = args.indexOf("--after-rig"), arig = ri >= 0 ? JSON.parse(args.splice(ri, 2)[1]) : undefined;   // settings for the AFTER chains (e.g. a re-chained cape's)
  const [out, ...ids] = args;
  fs.mkdirSync(out, { recursive: true });
  const index = { fps: FPS, heroes: [] };
  for (const id of ids) {
    const idle = idleOf(id), strike = strikeOf(id);
    const clips = [[idle, "Idle"], ["Run", "Run"], [strike, "Attack"], ["Roll", "Roll"], ["Hit_Chest", "Hit"], ["Death01", "Death"]];
    const parts = []; let offset = 0, names = null, namesB = null; const entry = { id, clips: [] };
    for (const [clip, label] of clips) {
      const c = { clip, label };
      for (const v of ["before", "after"]) {
        const ag = adir && fs.existsSync(path.join(adir, `SB_Hero_${id}_HD.glb`)) ? path.join(adir, `SB_Hero_${id}_HD.glb`) : undefined;
        const { frames, joints } = bake(id, clip, idle, v === "before", v === "after" ? ag : undefined, v === "after" ? arig : undefined);
        if (!frames.length) { console.error(`  ${id} ${clip}: no frames`); continue; }
        if (v === "before" && !names) {
          const j = JSON.parse(readJsonChunk(path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`))); names = joints.map((ji) => j.nodes[ji].name || `node_${ji}`);
        }
        if (v === "after" && !namesB) {   // the AFTER model may have more joints (cape_drape --bones re-chains the cape)
          const j = JSON.parse(readJsonChunk(ag || path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`))); namesB = joints.map((ji) => j.nodes[ji].name || `node_${ji}`);
        }
        c[v] = { offset, frames: frames.length };
        for (const f of frames) { parts.push(Buffer.from(f.buffer)); offset += f.length; }
      }
      entry.clips.push(c);
      console.log(`${id} ${label} (${clip}): before ${c.before?.frames} / after ${c.after?.frames} frames`);
    }
    entry.joints = names; entry.jointsAfter = namesB;
    fs.writeFileSync(path.join(out, `${id}.bin`), Buffer.concat(parts));
    fs.copyFileSync(path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`), path.join(out, `${id}.glb`));
    const ag = adir && path.join(adir, `SB_Hero_${id}_HD.glb`);
    fs.copyFileSync(ag && fs.existsSync(ag) ? ag : path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`), path.join(out, `${id}_after.glb`));
    fs.copyFileSync(path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD_albedo.jpg`), path.join(out, `${id}_albedo.jpg`));
    index.heroes.push(entry);
  }
  fs.writeFileSync(path.join(out, "heroes.json"), JSON.stringify(index));
  console.log("wrote", out);
}

function readJsonChunk(file) {   // the GLB's JSON chunk
  const b = fs.readFileSync(file), len = b.readUInt32LE(12);
  return b.subarray(20, 20 + len).toString("utf8");
}

main();
