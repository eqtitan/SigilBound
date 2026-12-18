#!/usr/bin/env node
// Review-sheet videos (owner decision 2026-12-18; docs/sigilbound/studio/PROOFS.md "Review videos"). Needs ffmpeg on PATH
// (or --ffmpeg <path>). Two commands:
//   encode  CI: each numbered frame folder the video pass wrote (ShotsMode.Video.cs) -> <name>.mp4 and <name>.gif
//   side    a session, on downloaded artifacts: main's clip and the branch's clip side by side, labelled, the hero's card
//           in a corner -> one 5 s MP4 and one GIF
import { spawnSync } from "node:child_process";
import { existsSync, mkdirSync, readdirSync, readFileSync, statSync, rmSync } from "node:fs";
import { dirname, join, resolve, basename } from "node:path";
import { fileURLToPath } from "node:url";
import { GIF_MAX_BYTES, SECONDS, defaultCard, findFont, frameInput, gifArgs, gifLadder, heroOf, mp4Args, parseArgs, sideArgs, stripText } from "./sheet-video-core.mjs";

const REPO = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const HELP = `Usage:
  node tools/release/sheet-video.mjs encode <frames-root> <out-dir> [--gif-width 480]
      Every folder of <frames-root> holding 00000.jpg, 00001.jpg, ... (30 fps) becomes <out-dir>/<folder>.mp4
      (H.264, yuv420p, faststart, the frames' size) and <out-dir>/<folder>.gif (--gif-width px, default 480, or the
      folder's encode.json {"gifWidth": N}; 15 fps, two-pass palette, under 5 MB: a bigger GIF is made again at a lower
      fps or width, and the log says so).
  node tools/release/sheet-video.mjs side --main <main.mp4> --branch <branch.mp4> [options]
      One 5 s MP4 and one GIF: the two clips side by side, labelled, the hero's card in the top-right corner.
      --out <file.mp4>     output (default: sheet-<hero>-<clip>.mp4 beside the branch clip); the GIF gets the same name
      --hero <id>          the hero (default: from the branch file name, e.g. vex_battle.mp4 -> vex)
      --card <image>       the card image (default: unity/Assets/Resources/Portraits/portrait_<hero>.jpg; --card none = no card)
      --labels a,b         the two labels (default: main,branch)
      --panel 640x360      each panel's size (default 640x360, so the MP4 is 1280x360)
      --sha-main <sha>     main's commit, --sha-branch <sha> the branch's: a strip under the panels reads
                           "main <sha> | branch <sha>"
      --timecode           the clip time (00:00:01.234) at the right of that strip
      --gif-width <px>     the GIF's width (default 480)
      --font <ttf>         the label font (default: Arial or DejaVu Sans if found)
Common: --ffmpeg <path> (default: ffmpeg on PATH), --help.
Example: node tools/release/sheet-video.mjs side --main main/video/vex_battle.mp4 --branch branch/video/vex_battle.mp4 --sha-main 014f76f --sha-branch abc1234 --timecode
Compare clips from the same job and step only (video/ in sigilbound-unity-smoke on both runs; L351).`;

function run(ff, args) {
  const r = spawnSync(ff, args, { stdio: ["ignore", "inherit", "inherit"] });
  if (r.error) throw new Error(`could not run ${ff}: ${r.error.message} (install ffmpeg, or pass --ffmpeg <path>)`);
  if (r.status !== 0) throw new Error(`${ff} failed (${r.status}): ${args.slice(-1)[0]}`);
}

// The GIF, smaller and smaller until it fits under GIF_MAX_BYTES; returns what it settled on.
function makeGif(ff, input, out, { width = 480, fps = 15, seconds = SECONDS } = {}) {
  const palette = out.replace(/\.gif$/i, "") + ".palette.png";
  const ladder = gifLadder(width, fps);
  let last = null;
  for (let i = 0; i < ladder.length; i++) {
    const t = ladder[i];
    for (const a of gifArgs(input, palette, out, { ...t, seconds })) run(ff, a);
    last = { ...t, bytes: statSync(out).size, reduced: i > 0 };
    if (last.bytes <= GIF_MAX_BYTES) break;
    if (i + 1 < ladder.length) console.log(`GIF ${basename(out)} is ${(last.bytes / 1048576).toFixed(1)} MB at ${t.width} px ${t.fps} fps: over 5 MB, trying ${ladder[i + 1].width} px ${ladder[i + 1].fps} fps`);
  }
  rmSync(palette, { force: true });
  if (last.bytes > GIF_MAX_BYTES) console.log(`GIF ${basename(out)} still ${(last.bytes / 1048576).toFixed(1)} MB at the smallest try (${last.width} px ${last.fps} fps)`);
  return last;
}

function encode(ff, root, outDir, gifWidth = 480) {
  if (!root || !outDir) throw new Error("encode needs <frames-root> <out-dir> (--help)");
  if (!existsSync(root)) { console.log(`No frames in ${root}: nothing to encode.`); return []; }
  mkdirSync(outDir, { recursive: true });
  const done = [];
  for (const name of readdirSync(root).sort()) {
    const dir = join(root, name);
    if (!statSync(dir).isDirectory()) continue;
    const frames = readdirSync(dir).filter((f) => /^\d{5}\.jpg$/.test(f)).length;
    if (frames === 0) { console.log(`${name}: no frames, skipped`); continue; }
    const mp4 = join(outDir, `${name}.mp4`), gif = join(outDir, `${name}.gif`);
    run(ff, mp4Args(frameInput(dir), mp4));
    let width = gifWidth;
    try { width = Number(JSON.parse(readFileSync(join(dir, "encode.json"), "utf8")).gifWidth) || gifWidth; } catch { /* no hints: the default */ }
    const g = makeGif(ff, mp4, gif, { width });
    const line = `${name}: ${frames} frames -> ${name}.mp4 ${(statSync(mp4).size / 1048576).toFixed(1)} MB, ${name}.gif ${(g.bytes / 1048576).toFixed(1)} MB at ${g.width} px ${g.fps} fps${g.reduced ? " (reduced to fit 5 MB)" : ""}`;
    console.log(line);
    done.push({ name, frames, ...g });
  }
  return done;
}

function side(ff, o) {
  if (!o.main || !o.branch) throw new Error("side needs --main <file> and --branch <file> (--help)");
  for (const f of [o.main, o.branch]) if (!existsSync(f)) throw new Error(`no such clip: ${f}`);
  const hero = o.hero || heroOf(o.branch) || heroOf(o.main);
  let card = o.card === "none" ? null : o.card || (hero ? defaultCard(REPO, hero) : null);
  if (card && !existsSync(card)) { console.log(`No card at ${card}: made without one (--card <image>)`); card = null; }
  const clip = basename(o.branch).replace(/\.[^.]+$/, "");
  const out = o.out || join(dirname(o.branch), `sheet-${clip}.mp4`);
  const [panelW, panelH] = String(o.panel || "640x360").split("x").map(Number);
  if (!(panelW > 0 && panelH > 0) || panelW % 2 || panelH % 2) throw new Error("--panel must be WxH in even pixels, e.g. 640x360");
  const labels = String(o.labels || "main,branch").split(",");
  if (labels.length !== 2) throw new Error("--labels takes two labels, e.g. main,branch");
  mkdirSync(dirname(resolve(out)), { recursive: true });
  const strip = stripText(labels, o["sha-main"] === true ? "" : o["sha-main"], o["sha-branch"] === true ? "" : o["sha-branch"]);
  run(ff, sideArgs({ main: o.main, branch: o.branch, card, out, labels, panelW, panelH, font: o.font || findFont(), strip, timecode: !!o.timecode }));
  const gif = out.replace(/\.mp4$/i, "") + ".gif";
  const g = makeGif(ff, out, gif, { width: Number(o["gif-width"] || 480) });
  console.log(`${out}\n${gif} (${(g.bytes / 1048576).toFixed(1)} MB, ${g.width} px ${g.fps} fps${g.reduced ? ", reduced to fit 5 MB" : ""})`);
}

export function main(argv) {
  const o = parseArgs(argv);
  const cmd = o._[0];
  if (o.help || !cmd) { console.log(HELP); return 0; }
  const ff = o.ffmpeg || "ffmpeg";
  if (cmd === "encode") encode(ff, o._[1], o._[2], Number(o["gif-width"] || 480));
  else if (cmd === "side") side(ff, o);
  else { console.log(`Unknown command ${cmd}\n\n${HELP}`); return 2; }
  return 0;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try { process.exitCode = main(process.argv.slice(2)); }
  catch (e) { console.error(e.message); process.exitCode = 1; }
}
