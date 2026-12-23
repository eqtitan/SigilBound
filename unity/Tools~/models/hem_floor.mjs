// A gown's hem under the floor (gear physics gate, docs/sigilbound/art/GEAR_PHYSICS.md): plays every clip a listed hero plays
// (clipcheck.txt) with the game's spring solver (gear_sim.mjs), on High (springs) and on Low (kinematic, no steps), and counts
// the skirt-cloth vertices (dominant joint a Skirt-kind chain bone sb_0..19) more than 5 mm under the floor (the holder's y = 0,
// where the ground is drawn). The chain bones never go under it, but the cloth between two chains can: lying on the floor the
// cloth curved inside the line of two chains 45 deg apart, and the body's lean rolled the chains, so in Ansel's kneel and death
// the hem went up to 8 cm under the ground and the ground cut stretches of it out of the picture (build 51215106474, L516).
// Every frame counts: there is no accepted line, a hem under the floor is a fault.
//
//   node hem_floor.mjs [HERO ...]    print the numbers per clip (default: every hero in HEROES)
//   node hem_floor.mjs --check       every hero in HEROES; exit 1 when any frame of any clip has a hem vertex under the floor
//   SB_GLB=path node hem_floor.mjs HERO   the same for another model of the hero (a before/after)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
// floor-length robes and gowns on Skirt-kind chains whose hem reaches the floor (add a hero once its hem passes)
export const HEROES = ["ansel"];
export const SINK = 0.005;   // m under the floor a hem vertex may sit (a sliver the ground hides without a visible cut)

function clipsOf(id) {
  const l = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((x) => x.split(" ")[0] === id);
  if (!l) throw new Error(`${id}: not in clipcheck.txt`);
  return l.trim().split(" ").slice(1);
}

// skirt cloth: the vertices whose largest weight is on a Skirt-kind chain bone (sb_0_* .. sb_19_*, GEAR_PHYSICS.md chain names)
export function skirtOf(h) {
  const out = [];
  for (let v = 0; v < h.nv; v++) {
    let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; }
    const m = /^sb_(\d+)_/.exec(h.names[h.joints[bj]] || ""); if (m && +m[1] < 20) out.push(v);
  }
  return out;
}

// per clip: frames with a hem vertex under the floor, the deepest (mm) and the most vertices under in one frame
export async function measure(id, low = false) {
  const M = await import("./gear_sim.mjs");
  const clips = clipsOf(id), res = Object.fromEntries(clips.map((c) => [c, { frames: 0, of: 0, mm: 0, verts: 0 }])); let skirt = null;
  M.simulate(id, { glb: process.env.SB_GLB || undefined, clips, views: [], size: 32, carry: true, noSpring: low, onFrame: ({ h, P, clip }) => {
    if (!skirt) skirt = skirtOf(h);
    const r = res[clip]; let n = 0, deep = 0;
    for (const v of skirt) { const y = P[v * 3 + 1]; if (y < -SINK) { n++; if (-y > deep) deep = -y; } }
    r.of++; if (n) { r.frames++; r.verts = Math.max(r.verts, n); r.mm = Math.max(r.mm, Math.round(deep * 1000)); }
  } });
  if (!skirt || !skirt.length) throw new Error(`${id}: no skirt-kind cloth (sb_0..19 chains)`);
  return res;
}

if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) {
  const args = process.argv.slice(2), check = args.includes("--check"), ids = args.filter((a) => !a.startsWith("--"));
  let bad = 0;
  for (const id of ids.length ? ids : HEROES) for (const low of [false, true]) {
    const res = await measure(id, low), tier = low ? "Low" : "High";
    for (const [clip, r] of Object.entries(res)) {
      const over = r.frames > 0; if (over) bad++;
      if (over || !check) console.log(`HEM ${id} ${tier} ${clip}: ${r.frames}/${r.of} frames under the floor, deepest ${r.mm} mm, ${r.verts} vertices${over ? " OVER" : ""}`);
    }
    console.log(`HEM ${id} ${tier}: ${Object.values(res).filter((r) => r.frames).length} of ${Object.keys(res).length} clips with the hem under the floor`);
  }
  if (check && bad) { console.error(`hem_floor: ${bad} clip(s) with a hem more than ${SINK * 1000} mm under the floor (L516)`); process.exit(1); }
}
