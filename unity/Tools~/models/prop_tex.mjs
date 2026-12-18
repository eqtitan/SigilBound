// Merge a prop baked by blenderforge/prop_swap.py into a hero's shipped maps: copies the prop's texels (MASK: 1024 x 1024
// bytes, row 0 = v 0, 1 where the prop's islands lie) from _prop_<id>_<map>.png into the albedo/normal JPEGs (re-encoded with the
// sb-tex-v1 marker at compress-textures' qualities) and the glow/mat PNGs. A hero without a _mat.png gets one
// (R metal, G smoothness; 0/90 off the prop, hd_materials.py's values) and is added to index_mat.txt.
//   node prop_tex.mjs ID SRC_DIR OUT_DIR MASK.bin
import fs from "node:fs";
import path from "node:path";
import { PNG } from "pngjs";
import { decodeImage, encodeJpegMarked } from "./bake-maps.mjs";

const [id, src, out, maskPath] = process.argv.slice(2);
const mask = fs.readFileSync(maskPath), MR = Math.round(Math.sqrt(mask.length));
const MAPS = [["albedo", "jpg", 82], ["normal", "jpg", 88], ["glow", "png"], ["mat", "png"]];
for (const [map, ext, q] of MAPS) {
  const baked = path.join(out, `_prop_${id}_${map}.png`);
  if (!fs.existsSync(baked)) { console.log(`${map}: no bake`); continue; }
  const b = PNG.sync.read(fs.readFileSync(baked));
  const file = path.join(src, `SB_Hero_${id}_HD_${map}.${ext}`);
  let img, colorType = 2;
  if (fs.existsSync(file)) {
    const buf = fs.readFileSync(file);
    if (ext === "png") colorType = buf[25];
    img = decodeImage(buf);
  } else {
    img = { width: b.width, height: b.height, data: new Uint8Array(b.width * b.height * 4) };
    for (let i = 0; i < img.data.length; i += 4) { img.data[i] = 0; img.data[i + 1] = 90; img.data[i + 2] = 0; img.data[i + 3] = 255; }
  }
  if (img.width !== b.width || img.height !== b.height) throw new Error(`${map}: bake ${b.width} vs map ${img.width}`);
  const W = img.width, H = img.height;
  let metal = 0, n = 0;
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    if (!mask[Math.floor((y + 0.5) * MR / H) * MR + Math.floor((x + 0.5) * MR / W)]) continue;
    const i = (y * W + x) * 4; n++;
    for (let k = 0; k < 3; k++) img.data[i + k] = b.data[i + k];
    img.data[i + 3] = 255;
    if (map === "mat" && b.data[i] > 100) metal++;
  }
  const dst = path.join(out, `SB_Hero_${id}_HD_${map}.${ext}`);
  if (ext === "jpg") fs.writeFileSync(dst, encodeJpegMarked(img, q));
  else {
    if (map === "mat" && !fs.existsSync(file) && metal === 0) { console.log("mat: no metal on the prop, no map"); fs.unlinkSync(baked); continue; }
    const p = new PNG({ width: W, height: H, colorType: colorType === 6 ? 6 : 2, inputHasAlpha: true });
    p.data = Buffer.from(img.data);
    fs.writeFileSync(dst, PNG.sync.write(p, { colorType: colorType === 6 ? 6 : 2, inputHasAlpha: true }));
    if (map === "mat") {
      const idx = path.join(out, "index_mat.txt");
      const have = fs.existsSync(idx) ? fs.readFileSync(idx, "utf8").split(/\r?\n/).filter(Boolean) : [];
      if (!have.includes(id)) { have.push(id); have.sort(); fs.writeFileSync(idx, have.join("\n") + "\n"); console.log(`index_mat.txt: added ${id}`); }
    }
  }
  fs.unlinkSync(baked);
  console.log(`${map}: ${n} texels of ${W}x${H} merged into ${path.basename(dst)}`);
}
fs.unlinkSync(maskPath);
