// The real build's gear pass offline (L411): plays a hero through Client/ShotsMode's gear shots on the game's clock (gear_sim.mjs
// playTour gearShots: idle, the run travelling 2.6 m/s, the strike played through, the hit, Death01 straight out of it) and writes
// each shot from the gear camera's side (az 90 in the game = -90 here, 33 deg up; the top shot 70 deg), following the pelvis, plus
// nodes.txt: every chain joint's height above the floor, as the build's "SBGEAR <hero> <state> ... nodes=" log line.
// Before tuning a cape, run this and put its frames beside the build's gear-<hero>-* frames: they must show the same thing (CAPE
// rollout step 0). Leofric's cape lay flat in the clip tour yet stood beside him in the build; this pass shows it as the build does.
//   node gear_shots.mjs HERO STRIKE [OUT_DIR] [--no-spring] [--fps N] [--size PX] [--rig '{"Key":value}']
import fs from "node:fs";
import path from "node:path";
import { playTour, VIEWS, writePng } from "./gear_sim.mjs";

const a = process.argv.slice(2), opt = (k) => { const i = a.indexOf(k); return i >= 0 ? a[i + 1] : undefined; };
const pos = a.filter((x, i) => !x.startsWith("--") && !(i > 0 && a[i - 1].startsWith("--") && a[i - 1] !== "--no-spring"));
const [hero, strike = "Sword_Attack", out = path.join("gear_out", `${hero}_shots`)] = pos;
if (!hero) { console.error("usage: node gear_shots.mjs HERO STRIKE [OUT_DIR] [--no-spring] [--fps N] [--size PX] [--rig JSON]"); process.exit(1); }
VIEWS.g_side = [-90, 33]; VIEWS.g_top = [-90, 70];
fs.mkdirSync(out, { recursive: true });
const opts = { views: ["g_side", "g_top"], size: +(opt("--size") || 360), fps: +(opt("--fps") || 30), gearShots: strike, follow: true, noSpring: a.includes("--no-spring"), rig: opt("--rig") ? JSON.parse(opt("--rig")) : undefined };
const lines = [];
opts.onShot = (s) => { const n = opts.nodes(), v = Object.values(n); lines.push(`${s.clip} low=${Math.min(...v).toFixed(3)} nodes=` + Object.entries(n).map(([k, y]) => `${k}:${y.toFixed(3)}`).join(",")); };
const r = playTour(hero, opts);
for (const v of opts.views) for (const [clip, fr] of Object.entries(r.frames[v])) writePng(path.join(out, `${clip}_${v === "g_top" ? "top" : "side"}.png`), fr[0], r.S, r.S);
fs.writeFileSync(path.join(out, "nodes.txt"), lines.join("\n") + "\n");
console.log(`${hero}: ${lines.length} shots -> ${out}`);
