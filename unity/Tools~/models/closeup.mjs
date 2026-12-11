// Close-ups of one part of a hero at a chosen bone, drawn the game's way (solid_check renderView: back faces culled, see-through
// magenta). For hands on weapons, armpits, faces and hems, which a whole-body strip shows too small to judge.
//   node closeup.mjs HERO|FILE.glb OUT.png --bone hand_r [--clips rest,Idle_Loop@0.5] [--rad 0.16] [--size 360] [--yaws 0,60,120,180,240,300] [--pitch 5] [--off x,y,z]
// One row per clip@time, one column per yaw. "rest" is the bind pose. A FILE outside heroes_hd uses the albedo beside it.
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url"; import { PNG } from "pngjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; }, [heroArg, out] = argv;
if (!heroArg || !out) { console.error("usage: node closeup.mjs HERO|FILE.glb OUT.png --bone hand_r [--clips rest,Idle_Loop@0.5]"); process.exit(2); }
const isFile = heroArg.endsWith(".glb"), file = isFile ? path.resolve(heroArg) : path.join(HERE, "heroes_hd", `SB_Hero_${heroArg}_HD.glb`);
const id = (path.basename(file, ".glb").match(/^SB_Hero_(.+)_HD$/) || [])[1] || path.basename(file, ".glb"); if (isFile) process.env.SB_HD_DIR = path.dirname(file);
const { loadAll, loadAlbedo, renderView } = await import("./solid_check.mjs"), { skin } = await import("./tear_check.mjs");
const h = loadAll(file), alb = loadAlbedo(id), S = +opt("--size", 360), R = +opt("--rad", 0.16), B = h.names.indexOf(opt("--bone", "hand_r")), off = opt("--off", "0,0,0").split(",").map(Number);
if (B < 0) { console.error("no such bone"); process.exit(2); }
h.unit = Math.max(0.3, skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6) / 1.6;
const yaws = opt("--yaws", "0,60,120,180,240,300").split(",").map(Number), rows = opt("--clips", "rest").split(","), img = new PNG({ width: yaws.length * S, height: rows.length * S }); img.data.fill(255);
rows.forEach((c, ri) => { const [clip, t] = c.split("@"), p = skin(h, clip === "rest" ? null : clip, +(t ?? 0.5)), m = p.world[B];
  yaws.forEach((y, k) => { const r = renderView(h, p.pos, alb, [y, +opt("--pitch", 5)], S, true, false, { ctr: [m[12] + off[0], m[13] + off[1], m[14] + off[2]], rad: R });
    for (let j = 0; j < S; j++) for (let i = 0; i < S; i++) { const o = ((ri * S + j) * img.width + k * S + i) * 4, q = (j * S + i) * 3; for (let n = 0; n < 3; n++) img.data[o + n] = r.rgb[q + n]; } }); });
fs.writeFileSync(out, PNG.sync.write(img)); console.log(`closeup: ${id} ${opt("--bone", "hand_r")} ${rows.join(" ")} -> ${out}`);
