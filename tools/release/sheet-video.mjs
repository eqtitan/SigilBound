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
import { GIF_MAX_BYTES, SECONDS, defaultCard, findFont, frameInput, gifArgs, gifLadder, heroOf, mp4Args, parseArgs, sideArgs, stripText, parseCues, cueAudio, sideAudio, audioFile, MAX_CUES, clipSeconds, streamInfo } from "./sheet-video-core.mjs";

const REPO = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const HELP = `Usage:
  node tools/release/sheet-video.mjs encode <frames-root> <out-dir> [--gif-width 480]
      Every folder of <frames-root> holding 00000.jpg, 00001.jpg, ... (30 fps; the clip is as long as its frames: 3 s
      for a staged skill, 5.5 s for Hell's Puzzle) becomes <out-dir>/<folder>.mp4
      (H.264, yuv420p, faststart, the frames' size) and <out-dir>/<folder>.gif (--gif-width px, default 480, or the
      folder's encode.json {"gifWidth": N}; 15 fps, two-pass palette, under 5 MB: a bigger GIF is made again at a lower
      fps or width, and the log says so). A folder with cues.txt (the effects the clip played, ShotsMode.Video.cs) gets
      a sound track: each cue's file from unity/Assets/Resources/Audio mixed offline at its time, volume, pitch and pan
      (AAC 128k; at most ${MAX_CUES} cues, the rest logged). The GIF stays silent.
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
      --seconds <s>        the sheet's length (default: the shorter clip's, by ffprobe; else 5)
      --audio <which>      the sound track: branch (default), main, both (main left, branch right) or none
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
    const seconds = clipSeconds(frames);   // the clip's own length (a 3 s skill, the 5.5 s puzzle), not always 5 s
    const mp4 = join(outDir, `${name}.mp4`), gif = join(outDir, `${name}.gif`);
    let audio = null, sound = "silent";
    const cuesPath = join(dir, "cues.txt");
    if (existsSync(cuesPath)) {
      const r = cueAudio(parseCues(readFileSync(cuesPath, "utf8")), { seconds, firstInput: 1, resolve: (f) => audioFile(REPO, f) });
      audio = r.audio;
      sound = `${r.kept.length} cues mixed`;
      if (r.dropped.length) {
        sound += `, ${r.dropped.length} dropped`;
        for (const d of r.dropped) console.log(`${name}: cue dropped (${d.why}): ${d.file} at ${d.t.toFixed(3)} s`);
      }
    }
    run(ff, mp4Args(frameInput(dir), mp4, { audio, seconds }));
    let width = gifWidth;
    try { width = Number(JSON.parse(readFileSync(join(dir, "encode.json"), "utf8")).gifWidth) || gifWidth; } catch { /* no hints: the default */ }
    const g = makeGif(ff, mp4, gif, { width, seconds });
    const line = `${name}: ${frames} frames (${seconds.toFixed(2)} s), ${sound} -> ${name}.mp4 ${(statSync(mp4).size / 1048576).toFixed(1)} MB, ${name}.gif ${(g.bytes / 1048576).toFixed(1)} MB at ${g.width} px ${g.fps} fps${g.reduced ? " (reduced to fit 5 MB)" : ""}`;
    console.log(line);
    done.push({ name, frames, ...g });
  }
  return done;
}

// The ffmpeg tools beside ffmpeg: ffprobe if it is there, else ffmpeg's own stream listing (ffmpeg -i). Without ffprobe the old
// fallback assumed a sound track, so a silent turntable mapped [1:a] and ffmpeg failed with a 0-byte MP4 (cape-system, 2026-12-18).
function probeTool(ff) { return ff.replace(/ffmpeg(\.exe)?$/i, (m, exe) => `ffprobe${exe || ""}`); }
function ffInfo(ff, file) {
  const r = spawnSync(ff, ["-hide_banner", "-i", file], { encoding: "utf8" });
  return r.error ? null : streamInfo(r.stderr || "");
}

// Whether a clip has a sound track: ffprobe, else ffmpeg -i; only when neither runs, assume it has one.
function hasAudio(ff, file) {
  const r = spawnSync(probeTool(ff), ["-v", "error", "-select_streams", "a", "-show_entries", "stream=index", "-of", "csv=p=0", file], { encoding: "utf8" });
  if (!r.error && r.status === 0) return r.stdout.trim().length > 0;
  const info = ffInfo(ff, file);
  return info ? info.audio : true;
}

// A clip's length in seconds: ffprobe, else ffmpeg -i; null when neither tells.
function probeSeconds(ff, file) {
  const r = spawnSync(probeTool(ff), ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file], { encoding: "utf8" });
  const s = r.error || r.status !== 0 ? NaN : Number(r.stdout.trim());
  if (Number.isFinite(s) && s > 0) return s;
  return ffInfo(ff, file)?.seconds ?? null;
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
  const mode = String(o.audio || "branch");
  if (!["branch", "main", "both", "none"].includes(mode)) throw new Error("--audio takes branch, main, both or none");
  // the sheet's length: --seconds, else the shorter clip's (a 3 s skill clip makes a 3 s sheet), else 5 s
  const seconds = Number(o.seconds) > 0 ? Number(o.seconds) : Math.min(probeSeconds(ff, o.main) ?? SECONDS, probeSeconds(ff, o.branch) ?? SECONDS);
  const audio = mode === "none" ? null : sideAudio(mode, { hasMain: hasAudio(ff, o.main), hasBranch: hasAudio(ff, o.branch), seconds });
  run(ff, sideArgs({ main: o.main, branch: o.branch, card, out, labels, panelW, panelH, font: o.font || findFont(), strip, timecode: !!o.timecode, audio, seconds }));
  if (mode !== "none" && !audio) console.log(`No sound in the chosen clip(s) (--audio ${mode}): the sheet is silent.`);
  const gif = out.replace(/\.mp4$/i, "") + ".gif";
  const g = makeGif(ff, out, gif, { width: Number(o["gif-width"] || 480), seconds });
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
