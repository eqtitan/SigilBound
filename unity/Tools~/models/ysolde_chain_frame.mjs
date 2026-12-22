// The design frame for Ysolde's whip chain (blenderforge/ysolde_chain.py; regen-a chain heroes, 2026-12-18): the world
// matrices (GLB model space, column-major) of the hands and legs in one clip frame, posed like the game (tear_check.mjs).
//   node ysolde_chain_frame.mjs HERO.glb OUT.json [CLIP:U]   (default Idle_Loop:0, the Home idle: her concept A stance)
import fs from "node:fs";
import { loadHero, poseWorld } from "./tear_check.mjs";
const [glb, out, cu = "Idle_Loop:0"] = process.argv.slice(2);
const [clip, u] = cu.split(":");
const h = loadHero(glb), w = poseWorld(h, clip, +u), r = poseWorld(h, null, 0), M = {};
for (const n of ["hand_r", "hand_l", "calf_l", "calf_r", "thigh_l", "thigh_r", "pelvis", "foot_l", "foot_r"]) {
  const i = h.names.indexOf(n); M[n] = { pose: Array.from(w[i]), bind: Array.from(r[i]) };
}
fs.writeFileSync(out, JSON.stringify({ clip, u: +u, nodes: M }, null, 1));
console.log(`frame ${clip}:${u} -> ${out}`);
