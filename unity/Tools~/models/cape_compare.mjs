// Before/after sheets for the cape system (docs/sigilbound/art/CAPE_SYSTEM.md): plays a hero the way the game does (gear_sim playTour:
// the build's gear order run -> strike -> roll, and the clip tour from a settled idle, one solver update per frame) twice - A with the
// shipped settings, B with candidate settings - and writes one PNG per view: rows = clips, the six shots of A above the six of B.
// Cameras are the real tour's (L299): tour_f (-55, 33), tour_b (125, 33), side (-90, 33); Unity mirrors glTF x, so az is flipped.
//   node cape_compare.mjs HERO --b "Hang=1,Sheet=1,Segments=1" [--a "Hang=0,Sheet=0,Segments=0"] [--glb F | --glb-b F] [--views tour_f,tour_b] [--clips A,B] [--out DIR] [--size 180] [--fps 20]
//   SB_NO_INTERP=1 / --legacy-a: A as the old solver stepped (no frame blending, one update per step)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { playTour, VIEWS, writePng, text, INTERP } from "./gear_sim.mjs";
import { strikeOf } from "./cape_measure.mjs";

Object.assign(VIEWS, { tour_f: [-55, 33], tour_b: [125, 33], side: [-90, 33], tour_top: [125, 70], top: [180, 82], lo: [-90, 8] });
const parseSet = (s) => { const r = {}; if (s) for (const kv of s.split(",")) { const [k, v] = kv.split("="); r[k] = +v; } return r; };

export function shots(id, rig, opts) {
  const views = opts.views, base = { fps: opts.fps || 20, views, size: opts.size || 180, rig, legacySteps: opts.legacy, glb: opts.glb };
  const strike = strikeOf(id), rows = {};
  const add = (fr) => { for (const v of views) for (const [clip, list] of Object.entries(fr.frames[v] || {})) (rows[v] ||= {})[clip] = list; };
  add(playTour(id, { ...base, gearRoll: strike }));
  add(playTour(id, { ...base, clips: opts.clips || ["Run", strike, "Hit_Kneel", "Death01", "Defeat_Slump", "Roll"] }));
  return rows;
}

function main() {
  const a = process.argv.slice(2), opt = (k) => { const i = a.indexOf(k); return i >= 0 ? a[i + 1] : undefined; };
  const id = a[0], S = opt("--size") ? +opt("--size") : 180, views = (opt("--views") || "tour_f,tour_b").split(",");
  const out = opt("--out") || path.join("cape_out", id); fs.mkdirSync(out, { recursive: true });
  const o = { views, size: S, fps: opt("--fps") ? +opt("--fps") : 20, clips: opt("--clips")?.split(",") };
  const legacyA = a.includes("--legacy-a");
  if (legacyA) INTERP.on = false;
  const A = shots(id, opt("--a") ? parseSet(opt("--a")) : undefined, { ...o, legacy: legacyA, glb: opt("--glb") });
  INTERP.on = !process.env.SB_NO_INTERP;
  const B = shots(id, parseSet(opt("--b")), { ...o, glb: opt("--glb-b") || opt("--glb") });
  for (const v of views) {
    const clips = Object.keys(A[v]), cols = 6, W = cols * S + 90, H = clips.length * 2 * S, img = new Uint8Array(W * H * 3).fill(255);
    clips.forEach((c, r) => {
      for (const [k, set] of [[0, A], [1, B]]) {
        const list = set[v][c] || [], oy = (r * 2 + k) * S;
        text(img, H, W, 4, oy + 8, k ? "AFTER" : "BEFORE", k ? [20, 110, 20] : [150, 30, 30], 2);
        text(img, H, W, 4, oy + 26, c.slice(0, 9), [30, 30, 30], 1);
        list.slice(0, cols).forEach((cell, i) => { const ox = 90 + i * S; for (let y = 0; y < S; y++) img.set(cell.subarray(y * S * 3, (y + 1) * S * 3), ((oy + y) * W + ox) * 3); });
      }
    });
    writePng(path.join(out, `${id}_${v}.png`), img, W, H);
  }
  fs.writeFileSync(path.join(out, `${id}_settings.txt`), `A: ${legacyA ? "old solver stepping, " : ""}${opt("--a") || "shipped"}\nB: ${opt("--b")}\n`);
  console.log("wrote", out);
}
if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) main();
