// P0 Solidify driver (docs/sigilbound/art/HERO_PIPELINE.md): image-to-3D shell -> one watertight, seam-free, in-band skin.
//   1. solid_fill.mjs closes the real holes (no reverse copies);
//   2. blenderforge/i3d_solidify.py (headless Blender): voxel remesh to a closed surface, decimate to the hero's rarity
//      band, new padded UVs, every map re-baked texel by texel with unpainted areas inpainted, weights carried over;
//   3. the new mesh replaces the primitive in the SAME GLB (skeleton, inverse bind matrices and clips untouched; morph
//      targets dropped: re-run face-rig.mjs), normals and UVs quantized like compress-hd.mjs, maps written beside it.
// Works on a rigged shipped GLB (bind pose) and on a freshly rigged TRELLIS output alike.
//   node solidify.mjs HERO [IN.glb] [OUT_DIR] [--tris N] [--tex 1024] [--voxel M]
//     OUT_DIR default: heroes_hd (in place). Then: bake-maps.mjs HERO --force, face-rig.mjs HERO, solid_check, tear_check.
// Blender: SB_BLENDER or "C:\Program Files\Blender Foundation\Blender 4.2\blender.exe" (its python has numpy).
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { quantize, prune } from "@gltf-transform/functions";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { fillHero } from "./solid_fill.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
// owner-approved rarity triangle bands (2026-12-03); the target is the top of the band
export const BAND_TOP = { Common: 12000, Rare: 15000, Epic: 19000, Legendary: 24000, Mythical: 30000 };
function rarityOf(id) {
  const gd = fs.readFileSync(path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "GameData.cs"), "utf8");
  const m = gd.match(new RegExp(`Id = "${id}", Name = "[^"]*", Rarity = Rarity\\.(\\w+)`)) || gd.match(new RegExp(`\\bH\\("${id}", "[^"]*", Rarity\\.(\\w+)`));
  return m ? m[1] : "Common";
}

const argv = process.argv.slice(2);
const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const vals = new Set(["--tris", "--tex", "--voxel"].map(opt).filter(Boolean));
const [hero, inArg, outArg] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
const srcDir = path.join(HERE, "heroes_hd"), src = inArg || path.join(srcDir, `SB_Hero_${hero}_HD.glb`);
const outDir = outArg || srcDir; fs.mkdirSync(outDir, { recursive: true });
const dst = path.join(outDir, `SB_Hero_${hero}_HD.glb`);
const work = fs.mkdtempSync(path.join(os.tmpdir(), `solidify-${hero}-`));
const rarity = rarityOf(hero), target = +(opt("--tris") || Math.round(BAND_TOP[rarity] * 0.97));

// 1. holes
const filled = path.join(work, "filled.glb");
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const before = await io.read(src);
const primOf = (doc) => doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const origTris = primOf(before).getIndices().getCount() / 3;
const fr = await fillHero(hero, src, filled, { sheets: false });
console.log(fr.log.filter((l) => /open loops|guard|added/.test(l)).join("\n"));

// 2. arrays for Blender
const doc = await io.read(filled), prim = primOf(doc);
const get = (sem, n, C) => { const a = prim.getAttribute(sem), cnt = a.getCount(), out = new C(cnt * n), el = new Array(n).fill(0); for (let i = 0; i < cnt; i++) { a.getElement(i, el); out.set(el, i * n); } return out; };
const P = get("POSITION", 3, Float32Array), UV = get("TEXCOORD_0", 2, Float32Array), J = get("JOINTS_0", 4, Uint16Array), W = get("WEIGHTS_0", 4, Float32Array);
const I = Uint32Array.from(prim.getIndices().getArray());
let minY = 1e9, maxY = -1e9; for (let i = 1; i < P.length; i += 3) { if (P[i] < minY) minY = P[i]; if (P[i] > maxY) maxY = P[i]; }
const voxel = +(opt("--voxel") || ((maxY - minY) / 280).toFixed(5));
const wr = (n, a) => fs.writeFileSync(path.join(work, n), Buffer.from(a.buffer, a.byteOffset, a.byteLength));
wr("pos.f32", P); wr("idx.u32", I); wr("uv.f32", UV); wr("j.u16", J); wr("w.f32", W);
// maps on the old UV layout that must move to the new one (AO and the derived normal are re-baked by bake-maps.mjs)
const maps = {};
const inDir = path.dirname(src);
for (const [name, exts] of [["albedo", ["jpg", "png"]], ["glow", ["png", "jpg"]], ["mat", ["png", "jpg"]]]) for (const e of exts) {
  let f = path.join(inDir, `SB_Hero_${hero}_HD_${name}.${e}`); if (!fs.existsSync(f)) f = path.join(srcDir, `SB_Hero_${hero}_HD_${name}.${e}`);
  if (fs.existsSync(f) && !maps[name]) maps[name] = path.resolve(f);
}
const tex = +(opt("--tex") || 1024);
fs.writeFileSync(path.join(work, "in.json"), JSON.stringify({ voxel, targetTris: target, tex, origTris, maps }));
const blender = process.env.SB_BLENDER || "C:\\Program Files\\Blender Foundation\\Blender 4.2\\blender.exe";
const outLog = execFileSync(blender, ["-b", "--python", path.join(HERE, "..", "blenderforge", "i3d_solidify.py"), "--", work], { encoding: "utf8", maxBuffer: 1 << 28 });
console.log(outLog.split(/\r?\n/).filter((l) => l.startsWith("[solidify")).join("\n"));
if (!fs.existsSync(path.join(work, "out.json"))) { console.error(outLog.slice(-3000)); throw new Error("Blender step failed"); }

// 3. new primitive into the same GLB
const rdA = (n, C) => { const b = fs.readFileSync(path.join(work, n)); return new C(b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength)); };
const oP = rdA("o_pos.f32", Float32Array), oN = rdA("o_nrm.f32", Float32Array), oUV = rdA("o_uv.f32", Float32Array), oI = rdA("o_idx.u32", Uint32Array), oJ = rdA("o_j.u16", Uint16Array), oW = rdA("o_w.f32", Float32Array);
const buf = doc.getRoot().listBuffers()[0];
const acc = (type, arr) => doc.createAccessor().setType(type).setArray(arr).setBuffer(buf);
for (const t of prim.listTargets()) prim.removeTarget(t);
for (const sem of prim.listSemantics()) prim.setAttribute(sem, null);
prim.setAttribute("POSITION", acc("VEC3", oP)).setAttribute("NORMAL", acc("VEC3", oN)).setAttribute("TEXCOORD_0", acc("VEC2", oUV))
  .setAttribute("JOINTS_0", acc("VEC4", Uint8Array.from(oJ))).setAttribute("WEIGHTS_0", acc("VEC4", oW));
prim.setIndices(acc("SCALAR", oP.length / 3 > 65535 ? oI : Uint16Array.from(oI)));
for (const m of doc.getRoot().listMeshes()) { m.setWeights([]); const ex = { ...(m.getExtras() || {}) }; delete ex.targetNames; m.setExtras(ex); }
await doc.transform(prune(), quantize({ pattern: /^(NORMAL|TEXCOORD_0)$/, quantizeNormal: 10, quantizeTexcoord: 12 }));
await io.write(dst, doc);
for (const name of Object.keys(maps)) {
  const im = PNG.sync.read(fs.readFileSync(path.join(work, `out_${name}.png`)));
  const ext = path.extname(maps[name]).toLowerCase(), out = path.join(outDir, `SB_Hero_${hero}_HD_${name}${ext}`);
  if (ext === ".jpg") fs.writeFileSync(out, jpeg.encode({ data: im.data, width: im.width, height: im.height }, 88).data);
  else fs.writeFileSync(out, PNG.sync.write(im));
}
const res = JSON.parse(fs.readFileSync(path.join(work, "out.json"), "utf8"));
console.log(`${hero} (${rarity}): ${origTris} -> ${res.tris} triangles (band top ${BAND_TOP[rarity]}), ${res.verts} vertices, voxel ${(voxel * 1000).toFixed(1)} mm, ${(res.texelReliable * 100).toFixed(1)}% of texels from the source paint, maps: ${res.maps.join(", ")} -> ${dst}`);
fs.rmSync(work, { recursive: true, force: true });
