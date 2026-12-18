// Review-sheet videos: the ffmpeg arguments and the GIF size ladder (node --test tools/release/*.test.mjs; no ffmpeg needed)
import test from "node:test";
import assert from "node:assert/strict";
import { join } from "node:path";
import { GIF_MAX_BYTES, defaultCard, ffText, findFont, frameInput, gifArgs, gifLadder, heroOf, mp4Args, parseArgs, sideArgs, sideFilter, stripText } from "./sheet-video-core.mjs";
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
