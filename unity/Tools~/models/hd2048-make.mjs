// Builds a hero's 2048 px albedo for the "sharper hero art" download (Core/Hd2048.cs, Client/HdMaps2048.cs) from sources
// that really are sharper than the shipped 1024 atlas. No upscaling passes for detail: a region only counts as sharper
// when its source, scaled down, matches the shipped pixels (it IS the same picture at a higher resolution).
//
// Method per region (hd2048.json): detail transfer. The shipped atlas already holds every edit made after the source
// (dark lift, glow paint, patches), so the result is
//     out = source at 2x  +  upscale(shipped - source scaled down to the shipped size)
// which keeps the shipped colours and edits exactly (scaled down again it gives the shipped atlas back) and adds only
// the source's finer detail. Regions without a matching source are a plain Lanczos upscale (no new detail, said so).
// Output: hd2048/SB_Hero_<id>_HD2048_albedo.ktx2 (ETC1S, sRGB, mips, bottom row first like every hero map) and the
// manifest hd2048/hd2048.txt (v1; file, bytes, sha256). These are NOT copied into the APK: CI publishes them to the
// public "hero-hd-2048" release.   Usage: node hd2048-make.mjs <heroId> [heroId ...] [--preview DIR] [--work DIR]
// Kit heroes (recipe src "work:<id>_transfer.png", perPixel): first rebuild the hero at 2048 and move that bake onto the
// shipped UVs, into DIR:
//   blender --background --python ../blenderforge/ubc.py -- --design ../../../docs/sigilbound/concepts/new_heroes.json --hero <id> --out DIR --tex 2048
//   blender --background --python ../blenderforge/hd2048_transfer.py -- DIR/SB_Hero_<id>_HD.glb DIR/SB_Hero_<id>_HD_albedo.png heroes_hd/SB_Hero_<id>_HD.glb DIR/<id>_transfer.png
import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";
import { fileURLToPath } from "node:url";
import sharp from "sharp";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder } from "meshoptimizer";
import { encodeToKTX2 } from "ktx2-encoder";

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const OUT = path.join(HERE, "hd2048");
export const MATCH_MAX = 8;   // mean absolute difference (0..255) under which a scaled-down source "is" the shipped region
// A 2048 map must be visibly sharper than the shipped atlas simply scaled up, or it is a placebo download. Gain = the
// share of pixels that differ by more than 10 of 255 from that plain upscale. Ashmira's TRELLIS source measured 1.9%
// here and 0.1% in a rendered close-up (no visible difference): soft generated textures hold no detail past 1024.
export const GAIN_MIN = 0.03;
// ...and it must still be the shipped hero: scaled down again it may differ from the shipped atlas by at most this much
// (mean, of 255), or the hero page and the battle would show two different paint jobs (Seraphine measured 8.2: her
// shipped atlas was repainted after the kit recipe; Aldric 2.6).
export const ROUND_TRIP_MAX = 4;
// A per-pixel region (a kit rebuild moved onto the shipped UVs) must still BE the shipped hero: at least this share of
// its pixels must agree with the shipped map. Seraphine (50%) and Vaelith (54%) were repainted after their kit recipes:
// their rebuilds passed the two checks above and rendered with embossed ghost lines on the face and arms. Aldric: 75%.
export const AGREE_MIN = 0.7;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder });

async function sourceTexture(glb, work) {
  // "work:NAME.png": an image made outside this tool (blenderforge/hd2048_transfer.py for kit heroes), in --work DIR
  if (glb.startsWith("work:")) {
    if (!work) throw new Error(`${glb}: give --work DIR (the folder holding the transferred bake)`);
    return fs.readFileSync(path.join(work, glb.slice(5)));
  }
  const doc = await io.read(path.resolve(HERE, glb));
  const tex = doc.getRoot().listTextures()[0];
  if (!tex) throw new Error(`${glb}: no texture`);
  return Buffer.from(tex.getImage());
}
const rgb = (input, w, h) => sharp(input).resize(w, h, { kernel: "lanczos3", fit: "fill" }).removeAlpha().raw().toBuffer();

export async function makeHero(id, recipe, work) {
  const shippedFile = ["jpg", "png"].map((e) => path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD_albedo.${e}`)).find((f) => fs.existsSync(f));
  if (!shippedFile) throw new Error(`${id}: no shipped albedo`);
  const meta = await sharp(shippedFile).metadata(), W = meta.width, H = meta.height;
  const shipped = await sharp(shippedFile).removeAlpha().raw().toBuffer();
  // start from a plain 2x upscale of the whole atlas; sharper regions replace their rectangles
  const out = Buffer.from(await rgb(shippedFile, W * 2, H * 2));
  const notes = []; let disagree = null;
  for (const r of recipe.regions) {
    const [x, y, w, h] = r.rect;
    const src = await sourceTexture(r.src, work), sm = await sharp(src).metadata();
    if (sm.width < w * 2 || sm.height < h * 2) { notes.push(`${r.name}: source ${sm.width}x${sm.height} is not sharper than ${w}x${h} x2 (upscaled)`); continue; }
    const low = await rgb(src, w, h);          // the source as it was scaled into the shipped atlas
    let diff = 0;
    const resid = Buffer.alloc(w * h * 3);     // shipped - low, stored +128
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) for (let c = 0; c < 3; c++) {
      const s = shipped[((y + j) * W + x + i) * 3 + c], l = low[(j * w + i) * 3 + c];
      diff += Math.abs(s - l);
      resid[(j * w + i) * 3 + c] = Math.max(0, Math.min(255, s - l + 128));
    }
    diff /= w * h * 3;
    if (diff > MATCH_MAX && !r.perPixel) { notes.push(`${r.name}: source does not match the shipped region (mean diff ${diff.toFixed(1)} > ${MATCH_MAX}; upscaled)`); continue; }
    // Per pixel: where the scaled-down source disagrees with the shipped map (a part the rebuild no longer has, a missed
    // ray, a later paint fix), the shipped pixel stays. Weight 1 under 12 of 255, 0 over 30, on a blurred difference.
    const dmap = Buffer.alloc(w * h);
    for (let k = 0; k < w * h; k++) dmap[k] = Math.min(255, Math.max(Math.abs(resid[k * 3] - 128), Math.abs(resid[k * 3 + 1] - 128), Math.abs(resid[k * 3 + 2] - 128)) * 4);
    const wUp = await sharp(dmap, { raw: { width: w, height: h, channels: 1 } }).blur(1.2).resize(w * 2, h * 2, { kernel: "cubic", fit: "fill" }).raw().toBuffer();
    let used = 0; r._total = w * h * 4;
    const hi = await rgb(src, w * 2, h * 2);
    const residUp = await sharp(resid, { raw: { width: w, height: h, channels: 3 } }).resize(w * 2, h * 2, { kernel: "cubic", fit: "fill" }).raw().toBuffer();
    for (let j = 0; j < h * 2; j++) for (let i = 0; i < w * 2; i++) for (let c = 0; c < 3; c++) {
      const k = j * w * 2 + i, d4 = wUp[k] / 4, wt = d4 <= 12 ? 1 : d4 >= 30 ? 0 : 1 - (d4 - 12) / 18;
      const o = ((y * 2 + j) * W * 2 + x * 2 + i) * 3 + c;
      const v = hi[k * 3 + c] + residUp[k * 3 + c] - 128;
      out[o] = Math.max(0, Math.min(255, Math.round(out[o] * (1 - wt) + v * wt)));
      if (c === 0 && wt > 0.5) used++;
    }
    if (r.perPixel && used / r._total < AGREE_MIN) disagree = `${r.name}: only ${(100 * used / r._total).toFixed(0)}% of the rebuild agrees with the shipped map (needs ${AGREE_MIN * 100}%)`;
    notes.push(`${r.name}: ${w * 2}x${h * 2} from the ${sm.width}x${sm.height} source (mean diff to shipped ${diff.toFixed(1)}; ${(100 * used / (w * h * 4)).toFixed(0)}% of its pixels taken from the source)`);
  }
  // Back-projection: whatever the regions did, pull the result to where it scales down to the shipped atlas exactly
  // (out += upscale(shipped - downscale(out)), three rounds). Only what the shipped map cannot hold (the finer detail) is left over.
  for (let round = 0; round < 3; round++) {
    const down = await sharp(out, { raw: { width: W * 2, height: H * 2, channels: 3 } }).resize(W, H, { kernel: "lanczos3" }).raw().toBuffer();
    const e = Buffer.alloc(down.length);
    for (let i = 0; i < down.length; i++) e[i] = Math.max(0, Math.min(255, shipped[i] - down[i] + 128));
    const eUp = await sharp(e, { raw: { width: W, height: H, channels: 3 } }).resize(W * 2, H * 2, { kernel: "cubic", fit: "fill" }).raw().toBuffer();
    for (let i = 0; i < out.length; i++) out[i] = Math.max(0, Math.min(255, out[i] + eUp[i] - 128));
  }
  // gain over a plain upscale of what already ships (out started as exactly that)
  const plain = await rgb(shippedFile, W * 2, H * 2);
  let changed = 0; for (let i = 0; i < out.length; i++) if (Math.abs(out[i] - plain[i]) > 10) changed++;
  const gain = changed / out.length;
  // check: scaled down again, the result is the shipped atlas (edits and colours kept)
  const back = await sharp(out, { raw: { width: W * 2, height: H * 2, channels: 3 } }).resize(W, H, { kernel: "lanczos3" }).raw().toBuffer();
  let d = 0; for (let i = 0; i < back.length; i++) d += Math.abs(back[i] - shipped[i]);
  const roundTrip = d / back.length;
  if (gain < GAIN_MIN || roundTrip > ROUND_TRIP_MAX || disagree) return { disagree, name: null, width: W * 2, height: H * 2, bytes: 0, roundTrip, gain, notes, rgb: out };   // nothing written
  const rgba = Buffer.alloc(W * 2 * H * 2 * 4, 255);
  for (let i = 0, n = W * 2 * H * 2; i < n; i++) { rgba[i * 4] = out[i * 3]; rgba[i * 4 + 1] = out[i * 3 + 1]; rgba[i * 4 + 2] = out[i * 3 + 2]; }
  const img = { width: W * 2, height: H * 2, data: new Uint8Array(rgba.buffer, rgba.byteOffset, rgba.length) };
  const log = console.log; console.log = () => {};
  let ktx;
  try { ktx = await encodeToKTX2(new Uint8Array(1), { isUASTC: false, qualityLevel: 255, compressionLevel: 2, isPerceptual: true, isSetKTX2SRGBTransferFunc: true, generateMipmap: true, isKTX2File: true, isYFlip: true, imageDecoder: async () => img }); }
  finally { console.log = log; }
  fs.mkdirSync(OUT, { recursive: true });
  const name = `SB_Hero_${id}_HD2048_albedo.ktx2`;
  fs.writeFileSync(path.join(OUT, name), ktx);
  return { name, width: W * 2, height: H * 2, bytes: ktx.length, roundTrip, gain, notes, rgb: out };
}

// The manifest lists every .ktx2 in hd2048/ (sorted), so a re-run for one hero keeps the others.
export function writeManifest() {
  const files = fs.readdirSync(OUT).filter((f) => /^SB_Hero_[a-z0-9_]+_HD2048_(albedo|normal)\.ktx2$/.test(f)).sort();
  const lines = ["# Sharper hero art (2048 px maps): <file> <bytes> <sha256>. Written by unity/Tools~/models/hd2048-make.mjs.", "v1"];
  for (const f of files) { const b = fs.readFileSync(path.join(OUT, f)); lines.push(`${f} ${b.length} ${crypto.createHash("sha256").update(b).digest("hex")}`); }
  fs.writeFileSync(path.join(OUT, "hd2048.txt"), lines.join("\n") + "\n");
  return files.length;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2);
  const take = (flag) => { const i = args.indexOf(flag); return i >= 0 ? args.splice(i, 2)[1] : null; };
  const preview = take("--preview"), work = take("--work");
  const recipes = JSON.parse(fs.readFileSync(path.join(HERE, "hd2048.json"), "utf8"));
  if (!args.length) { console.log("usage: node hd2048-make.mjs <heroId> [heroId ...] [--preview DIR]"); process.exit(1); }
  for (const id of args) {
    if (!recipes[id]) { console.error(`${id}: no recipe in hd2048.json`); process.exit(1); }
    const r = await makeHero(id, recipes[id], work);
    if (!r.name && r.disagree) console.log(`${id}: NOT written: ${r.disagree}: the shipped hero was repainted after its kit recipe`);
    else if (!r.name && r.roundTrip > ROUND_TRIP_MAX) console.log(`${id}: NOT written: scaled down again it differs from the shipped atlas by ${r.roundTrip.toFixed(1)} of 255 (at most ${ROUND_TRIP_MAX}): the rebuild is not the shipped paint job`);
    else if (!r.name) console.log(`${id}: NOT written: only ${(r.gain * 100).toFixed(1)}% of pixels are sharper than a plain upscale (needs ${GAIN_MIN * 100}%): its sources hold no detail past the shipped map`);
    else console.log(`${r.name}: ${r.width}x${r.height}, ${(r.bytes / 1048576).toFixed(2)} MB, ${(r.gain * 100).toFixed(1)}% of pixels sharper than a plain upscale, scaled down again differs from the shipped atlas by ${r.roundTrip.toFixed(2)} of 255`);
    for (const n of r.notes) console.log("  " + n);
    if (preview) { fs.mkdirSync(preview, { recursive: true }); await sharp(r.rgb, { raw: { width: r.width, height: r.height, channels: 3 } }).png().toFile(path.join(preview, `${id}_2048.png`)); }
  }
  console.log(`manifest: ${writeManifest()} file(s) in hd2048/hd2048.txt`);
}
