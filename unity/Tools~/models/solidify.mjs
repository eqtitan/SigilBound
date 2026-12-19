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
const vals = new Set(["--tris", "--tex", "--voxel", "--vote", "--parity"].map(opt).filter(Boolean));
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
// Interior fill: a voxel is INSIDE when rays along at least VOTE of the 26 grid directions meet the hero's surface
// within 60 cm. Everything enclosed becomes solid, so a slit the patches left open gets a solid floor instead of
// showing a hollow inside, and the remesh makes no inner wall. The gap between two limbs is open in most directions,
// so it stays empty (no webbing). The fill never contains a surface voxel, so it stays under the skin; its blocky
// faces only show in a slit, smoothed by the remesh.
{
  let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  for (let i = 0; i < P.length; i += 3) for (let c = 0; c < 3; c++) { if (P[i + c] < mn[c]) mn[c] = P[i + c]; if (P[i + c] > mx[c]) mx[c] = P[i + c]; }
  const v = voxel, pad = 2, n = [0, 1, 2].map((c) => Math.ceil((mx[c] - mn[c]) / v) + 2 * pad), [nx, ny, nz] = n, N = nx * ny * nz;
  const S = new Uint8Array(N), at = (x, y, z) => (z * ny + y) * nx + x;
  // limb of each surface voxel: 1 left leg, 2 right leg, 3 left arm, 4 right arm, 5 anything else. The fill must never
  // sit BETWEEN two limbs that share no joint (Kharra's first review: a sheet between her thighs under the loincloth)
  const G = new Uint8Array(N);
  const jn = doc.getRoot().listSkins()[0].listJoints().map((n) => n.getName());
  const limb = (name) => { const L = /_l$/.test(name), R = /_r$/.test(name); if (/^(thigh|calf|foot|ball|meta)/.test(name)) return L ? 1 : R ? 2 : 5; if (/^(upperarm|lowerarm|hand|index|middle|ring|pinky|thumb)/.test(name)) return L ? 3 : R ? 4 : 5; return 5; };
  const jl = jn.map(limb);
  const limbOf = (vtx) => { let b = 0; for (let q = 1; q < 4; q++) if (W[vtx * 4 + q] > W[vtx * 4 + b]) b = q; return jl[J[vtx * 4 + b]] || 5; };
  let curG = 5;
  const put = (p) => { const x = Math.floor((p[0] - mn[0]) / v) + pad, y = Math.floor((p[1] - mn[1]) / v) + pad, z = Math.floor((p[2] - mn[2]) / v) + pad; const k = at(x, y, z); S[k] = 1; G[k] = curG; };
  for (let t = 0; t < I.length; t += 3) {
    curG = limbOf(I[t]);
    const a = [P[I[t] * 3], P[I[t] * 3 + 1], P[I[t] * 3 + 2]], b = [P[I[t + 1] * 3], P[I[t + 1] * 3 + 1], P[I[t + 1] * 3 + 2]], c = [P[I[t + 2] * 3], P[I[t + 2] * 3 + 1], P[I[t + 2] * 3 + 2]];
    const L = Math.max(Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]), Math.hypot(c[0] - a[0], c[1] - a[1], c[2] - a[2]), Math.hypot(c[0] - b[0], c[1] - b[1], c[2] - b[2]));
    const k = Math.max(1, Math.ceil(L / (v * 0.45)));
    for (let i = 0; i <= k; i++) for (let j = 0; j <= k - i; j++) { const u = i / k, w = j / k, q = 1 - u - w; put([a[0] * q + b[0] * u + c[0] * w, a[1] * q + b[1] * u + c[1] * w, a[2] * q + b[2] * u + c[2] * w]); }
  }
  const count = new Uint8Array(N), dist = new Uint8Array(N), lab = new Uint8Array(N), VOTE = +(opt("--vote") || 23);
  const par = new Uint8Array(N), odd = new Uint8Array(N), PARITY = +(opt("--parity") || 17);
  for (let dz = -1; dz <= 1; dz++) for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
    if (!dx && !dy && !dz) continue;
    const R = Math.min(250, Math.round(0.6 / v / Math.hypot(dx, dy, dz)));
    dist.fill(0); par.fill(0);
    for (let zi = 0; zi < nz; zi++) { const z = dz > 0 ? nz - 1 - zi : zi, z2 = z + dz; if (z2 < 0 || z2 >= nz) continue;
      for (let yi = 0; yi < ny; yi++) { const y = dy > 0 ? ny - 1 - yi : yi, y2 = y + dy; if (y2 < 0 || y2 >= ny) continue;
        for (let xi = 0; xi < nx; xi++) { const x = dx > 0 ? nx - 1 - xi : xi, x2 = x + dx; if (x2 < 0 || x2 >= nx) continue;
          const q = at(x2, y2, z2), p = at(x, y, z);
          const d = S[q] ? 1 : dist[q] ? dist[q] + 1 : 0;
          if (d && d <= R) { dist[p] = d; count[p]++; }
          // parity of the surface layers crossed on the way out along this direction: odd = this voxel is inside
          const pr = S[q] && !S[p] ? par[q] ^ 1 : par[q]; par[p] = pr; if (pr) odd[p]++;
        } } }
  }
  const inside = new Uint8Array(N); let ni = 0;
  // INSIDE = enclosed (VOTE of 26 rays meet the surface) AND inside by parity (at least PARITY of 26 rays cross an odd
  // number of surface layers on the way out). The space between two legs, or between an arm and the body, crosses each
  // limb twice (even), so it stays empty and no sheet joins them; the inside of the torso stays solid right up to the
  // shoulders and hips. (The earlier limb-label rule emptied the torso near the limbs and left inner walls.)
  let between = 0;
  for (let p = 0; p < N; p++) if (!S[p] && count[p] >= VOTE) { if (odd[p] >= PARITY) inside[p] = 1; else between++; }
  console.log(`  ${between} enclosed voxels left empty (outside by parity: between parts)`);
  // keep only voxels with no empty neighbour (one voxel under the surface), then emit the faces that border non-fill
  const nb = [[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]];
  const keep = new Uint8Array(N);
  for (let z = 1; z < nz - 1; z++) for (let y = 1; y < ny - 1; y++) for (let x = 1; x < nx - 1; x++) {
    const p = at(x, y, z); if (!inside[p]) continue;
    keep[p] = 1; ni++;
    // the fill also takes the surface voxels it touches, so it overlaps the shell everywhere. With its edge only at the
    // inner face of the surface voxels, thin voids were left between fill and shell: a labyrinth of inner walls that
    // took half the texture and half the triangles (found on the regenerated Odo: 31 % of the skin lay off the source)
    for (const [a, b, c] of nb) { const q = at(x + a, y + b, z + c); if (S[q] && !keep[q]) { keep[q] = 2; } }
  }
  const bp = [], bi = [];
  const corner = (x, y, z) => [mn[0] + (x - pad) * v, mn[1] + (y - pad) * v, mn[2] + (z - pad) * v];
  const quad = (a, b, c, d) => { const k = bp.length / 3; for (const q of [a, b, c, d]) bp.push(...q); bi.push(k, k + 1, k + 2, k, k + 2, k + 3); };
  for (let z = 1; z < nz - 1; z++) for (let y = 1; y < ny - 1; y++) for (let x = 1; x < nx - 1; x++) {
    if (!keep[at(x, y, z)]) continue;
    const c = (i, j, k) => corner(x + i, y + j, z + k);
    if (!keep[at(x + 1, y, z)]) quad(c(1, 0, 0), c(1, 1, 0), c(1, 1, 1), c(1, 0, 1));
    if (!keep[at(x - 1, y, z)]) quad(c(0, 0, 0), c(0, 0, 1), c(0, 1, 1), c(0, 1, 0));
    if (!keep[at(x, y + 1, z)]) quad(c(0, 1, 0), c(0, 1, 1), c(1, 1, 1), c(1, 1, 0));
    if (!keep[at(x, y - 1, z)]) quad(c(0, 0, 0), c(1, 0, 0), c(1, 0, 1), c(0, 0, 1));
    if (!keep[at(x, y, z + 1)]) quad(c(0, 0, 1), c(1, 0, 1), c(1, 1, 1), c(0, 1, 1));
    if (!keep[at(x, y, z - 1)]) quad(c(0, 0, 0), c(0, 1, 0), c(1, 1, 0), c(1, 0, 0));
  }
  wr("fill_pos.f32", Float32Array.from(bp)); wr("fill_idx.u32", Uint32Array.from(bi));
  console.log(`interior fill: grid ${nx}x${ny}x${nz}, ${ni} solid voxels (${(ni * v * v * v * 1000).toFixed(1)} litres), ${bi.length / 3} fill faces, vote ${VOTE}/26`);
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
