// Review-sheet videos (owner decision 2026-12-18: review sheets are ~5 s videos and GIFs from real builds, not still
// grids). Pure helpers for tools/release/sheet-video.mjs: the ffmpeg argument lists for the MP4, the two-pass GIF and the
// main-vs-branch side-by-side, the GIF size ladder, and argument parsing. Nothing here runs ffmpeg (sheet-video.test.mjs).
import { existsSync } from "node:fs";
import { join } from "node:path";

export const FPS = 30;                          // ShotsMode.Video.cs records at TrailerFps = 30 steps per game second
export const SECONDS = 5;
// A frame folder's length: frames / FPS (the encoder trims the video, the GIF and the mix to it).
export const clipSeconds = (frames, fps = FPS) => Math.max(1, frames) / fps;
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
// audio (optional): { inputs: ["-i", file, ...], graph, label } from cueAudio or sideAudio; the inputs follow the video
// inputs, the graph ends in [label], and the track is muxed as AAC 128k stereo 48 kHz. Without it the MP4 is silent.
export function mp4Args(inputArgs, out, { seconds = SECONDS, crf = 20, filter = null, audio = null } = {}) {
  const vgraph = filter ?? "[0:v]scale=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p[v]";
  const graph = audio ? `${vgraph};${audio.graph}` : vgraph;
  return ["-y", "-hide_banner", "-loglevel", "error", ...inputArgs, ...(audio ? audio.inputs : []), "-t", String(seconds),
    "-filter_complex", graph, "-map", "[v]", ...(audio ? ["-map", `[${audio.label}]`, "-c:a", "aac", "-b:a", "128k", "-ar", "48000", "-ac", "2"] : ["-an"]),
    "-c:v", "libx264", "-preset", "medium", "-crf", String(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", out];
}

// ---- sound (phase 3): the offline mix of a clip's cue sheet ----
export const MAX_CUES = 64;   // ffmpeg inputs per clip; later cues are dropped and logged
const num = (x, d = 4) => String(Math.round(x * 10 ** d) / 10 ** d);

// cues.txt (ShotsMode.Video.cs WriteCues): "# ..." comments, then "time file volume pitch pan [offset [until]]" per line,
// tab separated. offset: seconds into the file the cue starts at (a seek or an UnPause on Hell's Puzzle's own cue source,
// CueWatch); until: the clip time it stops at (a Pause or a seek cut it; "-" = plays to its end). Both only when set.
export function parseCues(text) {
  const out = [];
  for (const line of String(text).split(/\r?\n/)) {
    if (!line.trim() || line.startsWith("#")) continue;
    const [t, file, vol, pitch, pan, offset, until] = line.split("\t");
    const c = { t: Number(t), file, vol: Number(vol), pitch: Number(pitch), pan: Number(pan) };
    if (!file || !Number.isFinite(c.t)) continue;
    if (!Number.isFinite(c.vol)) c.vol = 1; if (!Number.isFinite(c.pitch) || c.pitch <= 0) c.pitch = 1; if (!Number.isFinite(c.pan)) c.pan = 0;
    if (offset !== undefined && Number(offset) > 0) c.offset = Number(offset);
    if (until !== undefined && until !== "-" && until.trim() !== "" && Number.isFinite(Number(until))) c.until = Number(until);
    out.push(c);
  }
  return out.sort((a, b) => a.t - b.t);
}

// The game's sound files: unity/Assets/Resources/Audio/<file>.ogg (all effects are .ogg; Sound.Files maps cue names to them).
export const audioFile = (repo, file, exists = existsSync) => {
  for (const ext of [".ogg", ".wav", ".mp3"]) { const p = join(repo, "unity", "Assets", "Resources", "Audio", file + ext); if (exists(p)) return p; }
  return null;
};

// One input per cue, each: stereo 48 kHz; a cue that began before frame 0 starts part-way (atrim); Unity's pitch (speed
// and pitch together) as asetrate; its volume; its pan as a balance; then adelay to its time. All amixed with normalize=0
// (the game's levels, not divided by the count), a limiter at -1 dBFS, padded and trimmed to the clip.
// resolve(file) -> path or null. firstInput: the index of the first audio input (after the video inputs).
export function cueAudio(cues, { seconds = SECONDS, firstInput = 1, max = MAX_CUES, resolve = () => null } = {}) {
  const dropped = [], kept = [];
  for (const c of cues) {
    if (c.t >= seconds) { dropped.push({ ...c, why: "after the clip" }); continue; }
    if (c.until !== undefined && c.until <= Math.max(0, c.t)) { dropped.push({ ...c, why: "stopped before the clip" }); continue; }
    const path = resolve(c.file);
    if (!path) { dropped.push({ ...c, why: "no file" }); continue; }
    if (kept.length >= max) { dropped.push({ ...c, why: `over ${max} inputs` }); continue; }
    kept.push({ ...c, path });
  }
  if (kept.length === 0) return { audio: null, kept, dropped };
  const inputs = [], parts = [];
  kept.forEach((c, k) => {
    inputs.push("-i", c.path);
    const l = c.pan > 0 ? 1 - c.pan : 1, r = c.pan < 0 ? 1 + c.pan : 1;
    let g = `[${firstInput + k}:a]aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts=stereo`;
    const start = (c.offset || 0) + (c.t < 0 ? -c.t * c.pitch : 0);   // seconds into the file
    if (start > 0) g += `,atrim=start=${num(start)},asetpts=PTS-STARTPTS`;
    if (Math.abs(c.pitch - 1) > 1e-3) g += `,asetrate=${Math.round(48000 * c.pitch)},aresample=48000`;
    if (c.until !== undefined) g += `,atrim=duration=${num(c.until - Math.max(0, c.t))},asetpts=PTS-STARTPTS`;   // cut by a Pause or a seek
    g += `,volume=${num(c.vol)},pan=stereo|c0=${num(l, 3)}*c0|c1=${num(r, 3)}*c1`;
    if (c.t > 0) { const ms = Math.round(c.t * 1000); g += `,adelay=${ms}|${ms}`; }
    parts.push(`${g}[c${k}]`);
  });
  const mix = kept.length === 1 ? "[c0]anull" : `${kept.map((_, k) => `[c${k}]`).join("")}amix=inputs=${kept.length}:normalize=0:dropout_transition=0`;
  parts.push(`${mix},alimiter=limit=0.891:level=0,apad=whole_dur=${seconds},atrim=duration=${seconds}[aout]`);
  return { audio: { inputs, graph: parts.join(";"), label: "aout" }, kept, dropped };
}

// The side-by-side's track: the branch's (default), main's, or both (main left, branch right, each folded to mono);
// "none" or a side without sound = silent. hasMain/hasBranch: whether each clip has an audio stream.
export function sideAudio(mode = "branch", { hasMain = true, hasBranch = true, seconds = SECONDS } = {}) {
  const fit = `apad=whole_dur=${seconds},atrim=duration=${seconds}`;
  if (mode === "both" && hasMain && hasBranch)
    return { inputs: [], label: "aout", graph: `[0:a]aformat=channel_layouts=stereo,pan=mono|c0=0.5*c0+0.5*c1[am];[1:a]aformat=channel_layouts=stereo,pan=mono|c0=0.5*c0+0.5*c1[ab];[am][ab]join=inputs=2:channel_layout=stereo,${fit}[aout]` };
  const i = mode === "main" ? (hasMain ? 0 : -1) : mode === "branch" || mode === "both" ? (hasBranch ? 1 : hasMain && mode === "both" ? 0 : -1) : -1;
  return i < 0 ? null : { inputs: [], label: "aout", graph: `[${i}:a]aformat=sample_rates=48000:channel_layouts=stereo,${fit}[aout]` };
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

export function sideArgs({ main, branch, card, out, labels, panelW, panelH, font, seconds = SECONDS, strip = null, timecode = false, audio = null }) {
  const inputs = ["-i", main, "-i", branch, ...(card ? ["-loop", "1", "-i", card] : [])];
  const filter = sideFilter({ labels, panelW, panelH, card: !!card, font, seconds, strip, timecode });
  return mp4Args(inputs, out, { filter, seconds, audio });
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

// ffmpeg -i's stream listing (stderr) read for what the side sheet needs: whether there is an audio stream, and the length.
export function streamInfo(text) {
  const audio = /^\s*Stream #\d+:\d+.*?: Audio:/m.test(text);
  const m = /Duration: (\d+):(\d+):(\d+(?:\.\d+)?)/.exec(text);
  const seconds = m ? Number(m[1]) * 3600 + Number(m[2]) * 60 + Number(m[3]) : null;
  return { audio, seconds: seconds > 0 ? seconds : null };
}
