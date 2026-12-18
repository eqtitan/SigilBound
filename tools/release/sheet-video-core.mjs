// Review-sheet videos (owner decision 2026-12-18: review sheets are ~5 s videos and GIFs from real builds, not still
// grids). Pure helpers for tools/release/sheet-video.mjs: the ffmpeg argument lists for the MP4, the two-pass GIF and the
// main-vs-branch side-by-side, the GIF size ladder, and argument parsing. Nothing here runs ffmpeg (sheet-video.test.mjs).
import { existsSync } from "node:fs";
import { join } from "node:path";

export const FPS = 30;                          // ShotsMode.Video.cs records at TrailerFps = 30 steps per game second
export const SECONDS = 5;
export const GIF_MAX_BYTES = 5 * 1024 * 1024;   // "under about 5 MB": a GIF over this is made again smaller (gifLadder)
export const FRAME_PATTERN = "%05d.jpg";        // the trailer recorder's names: 00000.jpg, 00001.jpg, ...

// The GIF tries, best first: the first is the sheet standard (480 px, 15 fps); each later try is logged as a reduction.
export function gifLadder(width = 480, fps = 15) {
  const out = [];
  for (const [w, f] of [[width, fps], [width, 12], [width * 5 / 6, 12], [width * 3 / 4, 10], [width * 2 / 3, 8]]) {
    const t = { width: even(w), fps: Math.min(fps, f) };
    if (!out.some((x) => x.width === t.width && x.fps === t.fps)) out.push(t);
  }
  return out;
}
const even = (n) => Math.max(2, Math.round(n / 2) * 2);

// ffmpeg input arguments for a numbered frame folder (fixed frame rate: the frames are 1/30 s of game time each).
export const frameInput = (dir, fps = FPS) => ["-framerate", String(fps), "-i", join(dir, FRAME_PATTERN)];

// H.264, yuv420p (plays everywhere, browsers included), faststart (the index first, so it streams).
// The frames' own size (1280x720 for the hero clips; a capture's size=), rounded down to even pixels for yuv420p.
export function mp4Args(inputArgs, out, { seconds = SECONDS, crf = 20, filter = null } = {}) {
  const vf = filter ?? "scale=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p";
  return ["-y", "-hide_banner", "-loglevel", "error", ...inputArgs, "-t", String(seconds), ...(filter ? ["-filter_complex", vf, "-map", "[v]"] : ["-vf", vf]),
    "-an", "-c:v", "libx264", "-preset", "medium", "-crf", String(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", out];
}

// The two GIF passes: palettegen over the whole clip, then paletteuse with that palette (far cleaner than one pass).
export function gifArgs(input, palette, out, { width = 480, fps = 15, seconds = SECONDS } = {}) {
  const pre = `fps=${fps},scale=${width}:-2:flags=lanczos`;
  return [
    ["-y", "-hide_banner", "-loglevel", "error", "-t", String(seconds), "-i", input, "-vf", `${pre},palettegen=stats_mode=diff`, palette],
    ["-y", "-hide_banner", "-loglevel", "error", "-t", String(seconds), "-i", input, "-i", palette, "-lavfi",
      `${pre}[x];[x][1:v]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle`, "-loop", "0", out],
  ];
}

// Text inside an ffmpeg filter graph: quoted, with the characters the graph parser reads escaped.
export function ffText(s) {
  return "'" + String(s).replace(/\\/g, "\\\\").replace(/'/g, "\u2019").replace(/:/g, "\\:").replace(/%/g, "\\%") + "'";
}

// A font drawtext can open on this machine (Windows ffmpeg builds often have no fontconfig default), or null = ffmpeg's own.
export function findFont(candidates = ["C:/Windows/Fonts/arialbd.ttf", "C:/Windows/Fonts/arial.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
  "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/Library/Fonts/Arial.ttf"], exists = existsSync) {
  return candidates.find((f) => exists(f)) ?? null;
}

// The side-by-side graph: two panels (inputs 0 and 1), each scaled into panelW x panelH, labelled top-left, side by side,
// the card (input 2, optional) in the top-right corner at a quarter of the panel height, and an optional strip under
// them: `strip` text on the left ("main abc1234 | branch def5678") and, with timecode, the clip time on the right.
export function sideFilter({ labels = ["main", "branch"], panelW = 640, panelH = 360, card = true, font = null, seconds = SECONDS, strip = null, timecode = false } = {}) {
  const ff = font ? `fontfile=${ffText(font.replace(/\\/g, "/"))}:` : "";
  const size = Math.max(14, Math.round(panelH / 13));
  const panel = (i) => `[${i}:v]trim=duration=${seconds},setpts=PTS-STARTPTS,fps=${FPS},scale=${panelW}:${panelH}:force_original_aspect_ratio=decrease:flags=lanczos,` +
    `pad=${panelW}:${panelH}:(ow-iw)/2:(oh-ih)/2,setsar=1,drawtext=${ff}text=${ffText(labels[i])}:x=12:y=10:fontsize=${size}:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=6[p${i}]`;
  const parts = [panel(0), panel(1), `[p0][p1]hstack=inputs=2[s0]`];
  let last = "s0";
  if (card) { parts.push(`[2:v]scale=-2:${even(panelH / 4)}:flags=lanczos[c]`, `[${last}][c]overlay=W-w-10:10[s1]`); last = "s1"; }
  if (strip || timecode) {
    const bar = even(size * 1.8), y = `h-${bar}+(${bar}-text_h)/2`;
    let g = `[${last}]pad=iw:ih+${bar}:0:0:color=0x15151a`;
    if (strip) g += `,drawtext=${ff}text=${ffText(strip)}:x=12:y=${y}:fontsize=${size}:fontcolor=white`;
    // the clip's own time, 00:00:01.234 (pts\:hms), so a reviewer can name the moment in both panels
    if (timecode) g += `,drawtext=${ff}text='%{pts\\:hms}':x=w-text_w-12:y=${y}:fontsize=${size}:fontcolor=0xd8d8d8`;
    parts.push(`${g}[s2]`); last = "s2";
  }
  parts.push(`[${last}]format=yuv420p[v]`);
  return parts.join(";");
}

// "main abc1234 | branch def5678" from the labels and the two commits (either sha may be missing).
export function stripText(labels = ["main", "branch"], shaMain = "", shaBranch = "") {
  if (!shaMain && !shaBranch) return null;
  const one = (l, s) => (s ? `${l} ${String(s).slice(0, 7)}` : l);
  return `${one(labels[0], shaMain)} | ${one(labels[1], shaBranch)}`;
}

export function sideArgs({ main, branch, card, out, labels, panelW, panelH, font, seconds = SECONDS, strip = null, timecode = false }) {
  const inputs = ["-i", main, "-i", branch, ...(card ? ["-loop", "1", "-i", card] : [])];
  const filter = sideFilter({ labels, panelW, panelH, card: !!card, font, seconds, strip, timecode });
  return mp4Args(inputs, out, { filter, seconds });
}

// The default card for a hero: the portrait the game shows (unity/Assets/Resources/Portraits/portrait_<hero>.jpg).
export const defaultCard = (repo, hero) => join(repo, "unity", "Assets", "Resources", "Portraits", `portrait_${hero}.jpg`);

// "vex_battle.mp4" -> "vex" (the hero id is the name before the first underscore).
export const heroOf = (file) => (String(file).split(/[\\/]/).pop().match(/^([a-z]+)_/) || [])[1] ?? null;

export function parseArgs(argv) {
  const o = { _: [] };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === "--help" || a === "-h") o.help = true;
    else if (a.startsWith("--")) {
      const eq = a.indexOf("=");
      if (eq > 0) o[a.slice(2, eq)] = a.slice(eq + 1);
      else if (i + 1 < argv.length && !argv[i + 1].startsWith("--")) o[a.slice(2)] = argv[++i];
      else o[a.slice(2)] = true;
    } else o._.push(a);
  }
  return o;
}
