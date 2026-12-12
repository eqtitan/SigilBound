// Offline vs in-game tear measures (rarity bands batch 1 review, L282). tear_check.mjs poses heroes without springs or the
// game's ground handling, so its area can be far below what the smoke tour measures (capes swinging, lying frames): an
// accepted line written offline for a hero never measured in a real build is not a valid in-game gate. This reads a
// smoke artifact's SBTEAR lines and, per hero, prints the accepted line, the offline number for the same shipped mesh
// (`tear_check.mjs --prepared`), the game's number, their ratio, and a verdict:
//   ok                 the game is within the line
//   OVER line-offline  the line was never a game number (game/offline ratio shows the gap): measure the hero UNTRIMMED
//                      in a real build before blaming the change
//   OVER               the line came from a real build: a real regression, look at the frames
// --record RUN appends/updates docs/sigilbound/art/tear_game.txt ("hero area=.. verdict=.. run=.. trimmed=yes|no"), the
// in-game record PolyBandTests needs before a hero may ship band-trimmed.
// Usage: node tear_compare.mjs SMOKE_DIR [--record RUN] [hero ...]   (run prepare-models first: offline = shipped mesh)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { checkHero, readBaseline, over } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const ri = args.indexOf("--record"), run = ri >= 0 ? args[ri + 1] : null;
const [dir, ...only] = args.filter((a, i) => !a.startsWith("--") && i !== ri + 1);
const log = ["player.log", "smoke.log"].map((f) => path.join(dir, f)).find(fs.existsSync);
if (!log) { console.error("no player.log in " + dir); process.exit(1); }
const game = {};
for (const l of fs.readFileSync(log, "utf8").split(/\r?\n/)) {
  const m = l.match(/SBTEAR-HERO (\w+) (.*)$/); if (!m) continue;
  const o = {}; for (const p of m[2].split(/\s+/)) { const [k, v] = p.split("="); if (v !== undefined && !isNaN(+v)) o[k] = +v; }
  game[m[1]] = o;
}
const baseFile = path.join(HERE, "..", "..", "..", "docs", "sigilbound", "art", "tear_baseline.txt");
const base = readBaseline(baseFile);
const bands = JSON.parse(fs.readFileSync(path.join(HERE, "rarity_bands.json"), "utf8"));
const trimmed = new Set(bands.decimate || []);
const recFile = path.join(HERE, "..", "..", "..", "docs", "sigilbound", "art", "tear_game.txt");
const rec = {};
if (fs.existsSync(recFile)) for (const l of fs.readFileSync(recFile, "utf8").split(/\r?\n/)) { const t = l.replace(/#.*/, "").trim(); if (t) rec[t.split(/\s+/)[0]] = t; }

console.log("hero         line  offline  game  game/off  verdict");
for (const id of Object.keys(game).filter((h) => !only.length || only.includes(h))) {
  const g = game[id], b = base[id] || {};
  const file = path.join(HERE, "..", "..", "Assets", "StreamingAssets", "Models", "heroes_hd", `SB_Hero_${id}_HD.glbz`);
  const off = fs.existsSync(file) ? checkHero(file, id, { quiet: true }).sum : null;
  const why = over(g, b);
  // a line at (or within 1 of) the offline number was written offline; a larger one came from a real build
  const lineOffline = off && b.area !== undefined && b.area <= Math.ceil(off.area) + 1;
  const verdict = !why.length ? "ok" : lineOffline ? "OVER line-offline" : "OVER";
  const ratio = off && off.area > 1 ? (g.area / off.area).toFixed(2) : "-";
  console.log(`${id.padEnd(12)} ${String(b.area ?? "-").padStart(5)} ${String(off ? Math.ceil(off.area) : "-").padStart(8)} ${String(g.area).padStart(5)} ${ratio.padStart(9)}  ${verdict}${why.length ? " (" + why.join(", ") + ")" : ""}`);
  if (run) rec[id] = `${id} area=${g.area} verdict=${verdict.replace(/ /g, "-")} run=${run} trimmed=${trimmed.has(id) ? "yes" : "no"}`;
}
if (run) {
  const head = "# In-game tear measures per hero from real builds (tear_compare.mjs --record RUN SMOKE_DIR; L282). PolyBandTests:\n" +
    "# a hero listed in rarity_bands.json \"decimate\" needs a verdict=ok line measured with trimmed=yes before it can ship trimmed.\n";
  fs.writeFileSync(recFile, head + Object.keys(rec).sort().map((k) => rec[k]).join("\n") + "\n");
  console.log("recorded", path.relative(process.cwd(), recFile));
}
