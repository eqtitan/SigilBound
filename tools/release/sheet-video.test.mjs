// Review-sheet videos: the ffmpeg arguments and the GIF size ladder (node --test tools/release/*.test.mjs; no ffmpeg needed)
import test from "node:test";
import assert from "node:assert/strict";
import { join } from "node:path";
import { GIF_MAX_BYTES, defaultCard, ffText, findFont, frameInput, gifArgs, gifLadder, heroOf, mp4Args, parseArgs, sideArgs, sideFilter, stripText, parseCues, cueAudio, sideAudio, audioFile, MAX_CUES, clipSeconds, streamInfo } from "./sheet-video-core.mjs";
import { main } from "./sheet-video.mjs";

test("the MP4 is H.264, yuv420p, faststart, 5 s at the frames' own (even) size from 30 fps frames", () => {
  const a = mp4Args(frameInput("frames/vex_battle"), "out/vex_battle.mp4");
  const s = a.join(" ");
  assert.match(s, /-framerate 30 -i frames[\\/]vex_battle[\\/]%05d\.jpg/);
  assert.match(s, /-c:v libx264/); assert.match(s, /-pix_fmt yuv420p/); assert.match(s, /-movflags \+faststart/);
  assert.match(s, /-t 5 /); assert.match(s, /scale=trunc\(iw\/2\)\*2:trunc\(ih\/2\)\*2/); assert.match(s, /-an /);
  assert.equal(a[a.length - 1], "out/vex_battle.mp4");
});

test("the GIF is two passes: palettegen, then paletteuse with that palette, at 480 px and 15 fps", () => {
  const [p1, p2] = gifArgs("v.mp4", "v.palette.png", "v.gif");
  assert.match(p1.join(" "), /fps=15,scale=480:-2:flags=lanczos,palettegen/);
  assert.equal(p1[p1.length - 1], "v.palette.png");
  assert.ok(p2.includes("v.palette.png") && p2.join(" ").includes("paletteuse") && p2[p2.length - 1] === "v.gif");
});

test("the GIF ladder starts at the standard and only goes down in fps or width, even widths, no repeats", () => {
  const l = gifLadder();
  assert.deepEqual(l[0], { width: 480, fps: 15 });
  for (let i = 1; i < l.length; i++) {
    assert.ok(l[i].width <= l[i - 1].width && l[i].fps <= l[i - 1].fps && (l[i].width < l[i - 1].width || l[i].fps < l[i - 1].fps), JSON.stringify(l));
    assert.equal(l[i].width % 2, 0);
  }
  assert.equal(new Set(l.map((t) => `${t.width}x${t.fps}`)).size, l.length);
  assert.equal(GIF_MAX_BYTES, 5 * 1024 * 1024);
});

test("side by side: two labelled panels, the card in a corner, one 5 s MP4", () => {
  const f = sideFilter({ labels: ["main", "branch"], font: null });
  assert.match(f, /\[0:v\][^;]*text='main'[^;]*\[p0\]/);
  assert.match(f, /\[1:v\][^;]*text='branch'[^;]*\[p1\]/);
  assert.match(f, /\[p0\]\[p1\]hstack=inputs=2\[s0\]/);
  assert.match(f, /\[s0\]\[c\]overlay=W-w-10:10\[s1\];\[s1\]format=yuv420p\[v\]$/);
  const a = sideArgs({ main: "m.mp4", branch: "b.mp4", card: "card.jpg", out: "s.mp4", labels: ["main", "branch"] });
  const s = a.join(" ");
  assert.match(s, /-i m\.mp4 -i b\.mp4 -loop 1 -i card\.jpg/);
  assert.match(s, /-map \[v\]/); assert.match(s, /-t 5 /); assert.match(s, /\+faststart/);
  const none = sideFilter({ card: false });
  assert.ok(!none.includes("overlay") && none.endsWith("[s0]format=yuv420p[v]"));
});

test("side by side: the sha strip and the time code sit in a bar under the panels", () => {
  assert.equal(stripText(["main", "branch"], "014f76f3abc", "deadbeef00"), "main 014f76f | branch deadbee");
  assert.equal(stripText(["main", "branch"], "", "deadbeef"), "main | branch deadbee");
  assert.equal(stripText(), null);
  const f = sideFilter({ strip: "main 014f76f | branch deadbee", timecode: true });
  assert.match(f, /\[s1\]pad=iw:ih\+\d+:0:0:color=0x15151a,drawtext=text='main 014f76f \| branch deadbee':x=12:/);
  assert.match(f, /drawtext=text='%\{pts\\:hms\}':x=w-text_w-12/);
  assert.match(f, /\[s2\]format=yuv420p\[v\]$/);
  assert.ok(!sideFilter({}).includes("pad=iw:ih+"), "no strip unless asked");
  assert.match(sideFilter({ card: false, timecode: true }), /\[s0\]pad=iw:ih\+/);
});

test("labels and font paths are escaped for the filter graph", () => {
  assert.equal(ffText("main"), "'main'");
  assert.equal(ffText("a:b"), "'a\\:b'");
  assert.ok(!ffText("it's").slice(1, -1).includes("'"));
  assert.match(sideFilter({ font: "C:\\Windows\\Fonts\\arial.ttf" }), /fontfile='C\\:\/Windows\/Fonts\/arial\.ttf':/);
  assert.equal(findFont(["/no/such.ttf", "/yes.ttf"], (p) => p === "/yes.ttf"), "/yes.ttf");
  assert.equal(findFont(["/no/such.ttf"], () => false), null);
});

test("the default card is the hero's portrait; the hero comes from the clip name", () => {
  assert.equal(defaultCard("R", "vex"), join("R", "unity", "Assets", "Resources", "Portraits", "portrait_vex.jpg"));
  assert.equal(heroOf("dl/branch/video/vex_battle.mp4"), "vex");
  assert.equal(heroOf("C:\\x\\azura_turntable.mp4"), "azura");
  assert.equal(heroOf("scene.mp4"), null);
});

test("arguments: flags with values, --x=y, positionals, --help", () => {
  const o = parseArgs(["side", "--main", "a.mp4", "--labels=main,PR 12", "--help"]);
  assert.deepEqual(o._, ["side"]); assert.equal(o.main, "a.mp4"); assert.equal(o.labels, "main,PR 12"); assert.equal(o.help, true);
  const lines = []; const log = console.log; console.log = (s) => lines.push(s);
  try { assert.equal(main(["--help"]), 0); assert.equal(main(["nope"]), 2); } finally { console.log = log; }
  assert.match(lines.join("\n"), /side --main <main\.mp4> --branch <branch\.mp4>/);
});

test("cue sheet: comments skipped, tab-separated fields, sorted by time, bad numbers made safe", () => {
  const c = parseCues("# sheet fps=30\n0.500\tsfx_hit_blade_2\t0.41\t1.03\t-0.2\n-0.100\tsfx_swing_blade\t0.6\t1\t0\n\nx\n0.2\tsfx_crit\tNaN\t0\tq\n");
  assert.deepEqual(c.map((x) => x.file), ["sfx_swing_blade", "sfx_crit", "sfx_hit_blade_2"]);
  assert.deepEqual(c[1], { t: 0.2, file: "sfx_crit", vol: 1, pitch: 1, pan: 0 });
  assert.equal(c[2].pan, -0.2);
});

test("cue audio: one input per cue with delay, volume, pitch and pan, amixed unnormalized, limited, fitted to 5 s", () => {
  const cues = parseCues("-0.25\ta\t0.5\t1\t0\n1.2\tb\t0.4\t1.1\t-0.5\n6.0\tlate\t1\t1\t0\n2.0\tmissing\t1\t1\t0\n");
  const r = cueAudio(cues, { firstInput: 1, resolve: (f) => (f === "missing" ? null : `/a/${f}.ogg`) });
  assert.deepEqual(r.audio.inputs, ["-i", "/a/a.ogg", "-i", "/a/b.ogg"]);
  const g = r.audio.graph;
  assert.match(g, /\[1:a\]aformat=[^;]*,atrim=start=0\.25,asetpts=PTS-STARTPTS,volume=0\.5,pan=stereo\|c0=1\*c0\|c1=1\*c1\[c0\]/);
  assert.ok(!/\[c0\][^;]*adelay/.test(g.split(";")[0]), "a cue from before frame 0 is not delayed");
  assert.match(g, /\[2:a\][^;]*asetrate=52800,aresample=48000,volume=0\.4,pan=stereo\|c0=1\*c0\|c1=0\.5\*c1,adelay=1200\|1200\[c1\]/);
  assert.match(g, /\[c0\]\[c1\]amix=inputs=2:normalize=0:dropout_transition=0,alimiter=limit=0\.891:level=0,apad=whole_dur=5,atrim=duration=5\[aout\]$/);
  assert.deepEqual(r.dropped.map((d) => [d.file, d.why]), [["missing", "no file"], ["late", "after the clip"]]);
  assert.equal(r.audio.label, "aout");
});

test("cue audio: capped at MAX_CUES inputs, the rest logged; nothing resolvable = silent", () => {
  const many = Array.from({ length: MAX_CUES + 5 }, (_, i) => ({ t: i * 0.01, file: `f${i}`, vol: 1, pitch: 1, pan: 0 }));
  const r = cueAudio(many, { resolve: (f) => f });
  assert.equal(r.kept.length, MAX_CUES); assert.equal(r.dropped.length, 5); assert.match(r.dropped[0].why, /over 64 inputs/);
  assert.equal(cueAudio(many, { resolve: () => null }).audio, null);
  const one = cueAudio([{ t: 0, file: "x", vol: 1, pitch: 1, pan: 0 }], { resolve: (f) => f });
  assert.match(one.audio.graph, /\[c0\]anull,alimiter/);
});

test("the MP4 with sound: AAC 128k stereo mapped from the mix; without it, -an", () => {
  const r = cueAudio([{ t: 0.1, file: "x", vol: 1, pitch: 1, pan: 0 }], { resolve: (f) => `${f}.ogg` });
  const a = mp4Args(frameInput("d"), "o.mp4", { audio: r.audio }).join(" ");
  assert.match(a, /%05d\.jpg -i x\.ogg -t 5 -filter_complex \[0:v\]scale=[^ ]*\[v\];\[1:a\]/);
  assert.match(a, /-map \[v\] -map \[aout\] -c:a aac -b:a 128k -ar 48000 -ac 2/);
  assert.ok(!a.includes(" -an "));
  assert.match(mp4Args(frameInput("d"), "o.mp4").join(" "), / -an /);
});

test("the sound files are the game's Resources/Audio oggs", () => {
  assert.equal(audioFile("R", "sfx_hit_blade_2", (p) => p.endsWith(".ogg")), join("R", "unity", "Assets", "Resources", "Audio", "sfx_hit_blade_2.ogg"));
  assert.equal(audioFile("R", "nope", () => false), null);
});

test("side by side keeps sound: the branch's by default, main's, both left and right, or none", () => {
  assert.match(sideAudio().graph, /^\[1:a\]/);
  assert.match(sideAudio("main").graph, /^\[0:a\]/);
  assert.match(sideAudio("both").graph, /\[am\]\[ab\]join=inputs=2:channel_layout=stereo/);
  assert.equal(sideAudio("none"), null);
  assert.equal(sideAudio("branch", { hasBranch: false }), null);
  assert.match(sideAudio("both", { hasMain: false }).graph, /^\[1:a\]/);
  const a = sideArgs({ main: "m.mp4", branch: "b.mp4", card: null, out: "s.mp4", labels: ["main", "branch"], audio: sideAudio() }).join(" ");
  assert.match(a, /-map \[v\] -map \[aout\] -c:a aac/);
});

test("cue sheet: a cue source's seek, Pause and UnPause (offset into the file, the clip time it stops at) start part-way and stop", () => {
  // Hell's Puzzle's own cue source (ShotsMode.Video.cs CueWatch): played at -0.05 s, paused at 1.5 s, resumed at 2.5 s from 1.55 s into the file
  const c = parseCues("-0.050\tsfx_hells_puzzle\t0.9\t1\t0.1\t0.000\t1.500\n2.500\tsfx_hells_puzzle\t0.9\t1\t0.1\t1.550\t-\n0.3\tsfx_crit\t1\t1\t0\n-1\tgone\t1\t1\t0\t0\t-0.2\n");
  assert.equal(c[1].until, 1.5); assert.equal(c[1].offset, undefined);
  assert.equal(c[3].offset, 1.55); assert.equal(c[3].until, undefined);
  const r = cueAudio(c, { seconds: 5.5, resolve: (f) => `/a/${f}.ogg` });
  assert.deepEqual(r.dropped.map((d) => [d.file, d.why]), [["gone", "stopped before the clip"]]);
  const parts = r.audio.graph.split(";");
  assert.match(parts[0], /atrim=start=0\.05,asetpts=PTS-STARTPTS,atrim=duration=1\.5,asetpts=PTS-STARTPTS,volume=0\.9/);
  assert.match(parts[2], /atrim=start=1\.55,asetpts=PTS-STARTPTS,volume=0\.9[^;]*adelay=2500\|2500\[c2\]/);
  assert.match(r.audio.graph, /apad=whole_dur=5\.5,atrim=duration=5\.5\[aout\]$/);
});

test("a clip is as long as its frames: 90 frames = 3 s, 165 frames = 5.5 s, and the MP4 and mix follow", () => {
  assert.equal(clipSeconds(90), 3); assert.equal(clipSeconds(165), 5.5); assert.equal(clipSeconds(150), 5);
  const a = mp4Args(frameInput("d"), "o.mp4", { seconds: 3 });
  assert.equal(a[a.indexOf("-t") + 1], "3");
  const r = cueAudio([{ t: 3.2, file: "x", vol: 1, pitch: 1, pan: 0 }, { t: 0.5, file: "y", vol: 1, pitch: 1, pan: 0 }], { seconds: 3, resolve: (f) => f });
  assert.deepEqual(r.dropped.map((d) => d.file), ["x"]);
});

test("without ffprobe, ffmpeg -i tells a silent turntable from a clip with sound, so --audio branch falls back to a silent sheet", () => {
  const silent = `Input #0, mov,mp4,m4a,3gp,3g2,mj2, from 'leofric_turntable.mp4':\n  Duration: 00:00:05.00, start: 0.000000, bitrate: 812 kb/s\n  Stream #0:0[0x1](und): Video: h264 (High) (avc1 / 0x31637661), yuv420p, 720x1280, 30 fps\nAt least one output file must be specified\n`;
  const sound = `  Duration: 00:01:08.53, start: 0.000000, bitrate: 900 kb/s\n  Stream #0:0[0x1](und): Video: h264, yuv420p, 720x1280\n  Stream #0:1[0x2](und): Audio: aac (LC) (mp4a / 0x6134706D), 48000 Hz, stereo, fltp, 128 kb/s\n`;
  assert.deepEqual(streamInfo(silent), { audio: false, seconds: 5 });
  assert.deepEqual(streamInfo(sound), { audio: true, seconds: 68.53 });
  assert.deepEqual(streamInfo(""), { audio: false, seconds: null });
  const s = streamInfo(silent);
  assert.equal(sideAudio("branch", { hasMain: s.audio, hasBranch: s.audio, seconds: 5 }), null);
  assert.match(sideAudio("both", { hasMain: true, hasBranch: false, seconds: 5 }).graph, /^\[0:a\]/);
});
