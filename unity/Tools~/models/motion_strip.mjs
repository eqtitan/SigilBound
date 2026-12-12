// Offline motion strips for the hero pipeline reviews (HERO_PIPELINE.md: "animated mockups are part of every review").
// Poses a hero GLB with every clip it plays (clipcheck.txt, the game's ClipTour list) at six frames and renders each
// frame the game's way (albedo lit, back faces culled, see-through MAGENTA, solid_check.mjs rule) from the battle camera
// on both sides and from behind. One row per clip and view, six frames across (0.08 .. 0.92 of the clip).
//
//   node motion_strip.mjs HERO|FILE.glb OUT.png [--clips A,B,...] [--frames 6] [--size 200] [--views battle_l,battle_r,back] [--tight]
//     FILE.glb outside heroes_hd: the albedo beside it is used (SB_HD_DIR is set to its folder).
// Numbers only find candidates; the reviewer judges these frames (L008).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { PNG } from "pngjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2);
const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const vals = new Set(["--clips", "--frames", "--size", "--views"].map(opt).filter(Boolean));
const [heroArg, out] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
if (!heroArg || !out) { console.error("usage: node motion_strip.mjs HERO|FILE.glb OUT.png [--clips A,B] [--frames 6] [--size 200] [--views battle_l,battle_r,back]"); process.exit(2); }
const file = heroArg.endsWith(".glb") ? path.resolve(heroArg) : path.join(HERE, "heroes_hd", `SB_Hero_${heroArg}_HD.glb`);
const id = (path.basename(file, ".glb").match(/^SB_Hero_(.+)_HD$/) || [])[1] || path.basename(file, ".glb");
if (heroArg.endsWith(".glb")) process.env.SB_HD_DIR = path.dirname(file);
const { loadAll, loadAlbedo, renderView } = await import("./solid_check.mjs");
const { skin } = await import("./tear_check.mjs");

const line = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id);
const clips = opt("--clips") ? opt("--clips").split(",") : (line ? line.trim().split(/\s+/).slice(1) : ["Idle_Loop", "Sword_Attack", "Spell_Simple_Shoot", "Hit_Chest", "Death01"]);
const tight = argv.includes("--tight");
const F = +(opt("--frames") || 6), S = +(opt("--size") || 200);
const views = (opt("--views") || "battle_l,battle_r,back").split(",");
const h = loadAll(file);
const restHead = skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6; h.unit = Math.max(0.3, restHead) / 1.6;
const alb = loadAlbedo(id);
const VIEW = { battle_l: [70, 33], battle_r: [-70, 33], back: [180, 12], front: [0, 8], menu: [20, 8],
  // the clip tour's own cameras (ShotsMode: az 55 front, -125 back, el 33; Unity mirrors glTF x, so the azimuth flips)
  tour_f: [-55, 33], tour_b: [125, 33], tour_fm: [55, 33], tour_bm: [-125, 33] };

// one frame of reference per clip (the union of its poses), so the motion reads and a lying body is never cut off
const box = (P, mn, mx) => { for (let v = 0; v < h.nv; v++) for (let c = 0; c < 3; c++) { mn[c] = Math.min(mn[c], P[v * 3 + c]); mx[c] = Math.max(mx[c], P[v * 3 + c]); } };
const LABEL = 150, rows = [];
for (const clip of clips) {
  const poses = [];
  for (let k = 0; k < F; k++) { try { poses.push(skin(h, clip, (k + 0.5) / F).pos); } catch { poses.push(null); } }
  const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  box(skin(h, null, 0).pos, mn, mx); poses.forEach((P) => P && box(P, mn, mx));
  mn[1] = Math.min(mn[1], 0);   // keep the floor in frame
  const fit = { ctr: [(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2], rad: 0.5 * Math.hypot(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]) };
  for (const v of views) {
    const cells = poses.map((P) => {
      if (!P) return null;
      // --tight: each frame framed on its own pose (about the clip tour's framing; judge shoulders and elbows, not the motion)
      let f = fit;
      if (tight) { const a = [1e9, 1e9, 1e9], b = [-1e9, -1e9, -1e9]; box(P, a, b); f = { ctr: [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2], rad: 0.42 * Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) }; }
      const r = renderView(h, P, alb, VIEW[v] || v, S, true, false, f);
      return { r, see: r.sil ? 100 * r.see / r.sil : 0 };
    });
    rows.push({ clip, v, cells });
  }
}
const img = new PNG({ width: LABEL + F * S, height: rows.length * S }); img.data.fill(255);
// tiny 3x5 pixel font for the row labels (digits, letters, _ and space)
const FONT = { A: "010101111101101", B: "110101110101110", C: "011100100100011", D: "110101101101110", E: "111100110100111", F: "111100110100100", G: "011100101101011", H: "101101111101101", I: "111010010010111", J: "001001001101010", K: "101101110101101", L: "100100100100111", M: "101111111101101", N: "110101101101101", O: "010101101101010", P: "110101110100100", Q: "010101101110011", R: "110101110101101", S: "011100010001110", T: "111010010010010", U: "101101101101111", V: "101101101101010", W: "101101111111101", X: "101101010101101", Y: "101101010010010", Z: "111001010100111", _: "000000000000111", " ": "000000000000000", "0": "111101101101111", "1": "010110010010111", "2": "110001010100111", "3": "110001010001110", "4": "101101111001001", "5": "111100110001110", "6": "011100110101010", "7": "111001010010010", "8": "010101010101010", "9": "010101011001110" };
const text = (s, x0, y0, sc) => { [...s.toUpperCase()].forEach((ch, i) => { const g = FONT[ch] || FONT[" "]; for (let p = 0; p < 15; p++) if (g[p] === "1") for (let dy = 0; dy < sc; dy++) for (let dx = 0; dx < sc; dx++) { const x = x0 + i * 4 * sc + (p % 3) * sc + dx, y = y0 + Math.floor(p / 3) * sc + dy; if (x < img.width && y < img.height) { const o = (y * img.width + x) * 4; img.data[o] = img.data[o + 1] = img.data[o + 2] = 30; } } }); };
rows.forEach((row, ri) => {
  text(row.clip.slice(0, 18), 4, ri * S + 8, 2); text(row.v, 4, ri * S + 26, 2);
  row.cells.forEach((c, k) => {
    if (!c) return;
    const ox = LABEL + k * S, oy = ri * S;
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const o = ((oy + y) * img.width + ox + x) * 4, q = (y * S + x) * 3; img.data[o] = c.r.rgb[q]; img.data[o + 1] = c.r.rgb[q + 1]; img.data[o + 2] = c.r.rgb[q + 2]; img.data[o + 3] = 255; }
    const col = c.see < 0.3 ? [40, 170, 60] : c.see < 1.5 ? [230, 160, 20] : [220, 30, 30];
    for (let y = S - 4; y < S; y++) for (let x = 0; x < S; x++) { const o = ((oy + y) * img.width + ox + x) * 4; img.data[o] = col[0]; img.data[o + 1] = col[1]; img.data[o + 2] = col[2]; }
    for (let y = 0; y < S; y++) { const o = ((oy + y) * img.width + ox) * 4; img.data[o] = img.data[o + 1] = img.data[o + 2] = 205; }
  });
});
fs.writeFileSync(out, PNG.sync.write(img));
const worst = rows.flatMap((r) => r.cells.filter(Boolean).map((c, k) => ({ clip: r.clip, v: r.v, k, see: c.see }))).sort((a, b) => b.see - a.see).slice(0, 5);
console.log(`motion strip: ${id}, ${clips.length} clips x ${views.length} views x ${F} frames -> ${out}`);
console.log("worst see-through frames: " + worst.map((w) => `${w.clip}:${w.k} ${w.v} ${w.see.toFixed(2)}%`).join(", "));
