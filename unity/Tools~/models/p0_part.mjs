// P0 Solidify for a RAW image-to-3D part (docs/sigilbound/art/HERO_PIPELINE.md), run right after fal_trellis.py and
// before i3d_prep.py. Same Blender step as solidify.mjs (blenderforge/i3d_solidify.py: voxel remesh to one closed
// surface, cavities and chips dropped, decimate, new padded UVs, texel re-bake with the unpainted areas inpainted),
// but for a part with no skin yet: a body, a cape, a weapon straight out of TRELLIS, its texture embedded.
// solid_fill.mjs is skipped (it cuts loops by moving part, which needs bones); the voxel remesh closes open backs and
// slits (fist/forearm) up to about 1.6 voxels wide, and solid_check's rule then says what is still see-through.
//
//   node p0_part.mjs IN.glb [OUT.glb] [--hero ID] [--tris N] [--tex 2048] [--voxel M (default extent/450)] [--sheet OUT.png] [--remesh] [--yaw DEG]
//     a part that already passes the gate keeps its own mesh and texture (decimated only); --remesh forces the full step
//     IN     unity/Tools~/artgen/sources/<id>/<id>_<part>.glb (raw TRELLIS)
//     OUT    default: <IN dir>/p0/<same name>.glb, same name pattern, so i3d_prep.py reads it like the raw file
//     --hero rarity band for the triangle target (default: the <id> in the file name); a body gets the band top
//            minus room for props (x0.8), a prop or cape --tris (default 2500)
//     --sheet the solid_check views of the result (see-through MAGENTA, open edges yellow)
// Prints one line to grep:  P0 <part> PASS|FAIL see=<worst view %> open=<cm> tris=<n>
// PASS = worst view under 0.3 % see-through and no open edge longer than 1 cm in total (P0 gate, HERO_PIPELINE.md).
// Exit code 0 on PASS, 1 on FAIL, 2 on an error.
// Blender: SB_BLENDER or "C:\Program Files\Blender Foundation\Blender 4.2\blender.exe" (its python has numpy).
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { Document, NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { renderView, openCm, VIEWS } from "./solid_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const BAND_TOP = { Common: 12000, Rare: 15000, Epic: 19000, Legendary: 24000, Mythical: 30000 };
export const SEE_PASS = 0.3, OPEN_PASS = 1;

function rarityOf(id) {
  const gd = fs.readFileSync(path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "GameData.cs"), "utf8");
  const m = gd.match(new RegExp(`Id = "${id}", Name = "[^"]*", Rarity = Rarity\\.(\\w+)`)) || gd.match(new RegExp(`\\bH\\("${id}", "[^"]*", Rarity\\.(\\w+)`));
  return m ? m[1] : null;
}

// parse "<id>_<part>[_vN|_hq].glb" -> { id, part }
export function partName(file) {
  const base = path.basename(file, ".glb");
  const m = base.match(/^([a-z]+)_(.+)$/);
  return m ? { id: m[1], part: m[2] } : { id: base, part: base };
}

// the largest primitive's arrays and its base colour image (embedded) as { bytes, mime }
async function readPart(io, file) {
  const doc = await io.read(file);
  const prims = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives());
  if (!prims.length) throw new Error("no mesh in " + file);
  // bake each node's world matrix into its primitive and merge them all (TRELLIS gives one, accessory files may not)
  const Ps = [], UVs = [], Is = []; let base = 0, img = null;
  for (const node of doc.getRoot().listNodes()) {
    const mesh = node.getMesh(); if (!mesh) continue;
    const M = node.getWorldMatrix();
    for (const pr of mesh.listPrimitives()) {
      const pa = pr.getAttribute("POSITION"), n = pa.getCount(), el = [0, 0, 0];
      const P = new Float32Array(n * 3);
      for (let i = 0; i < n; i++) {
        pa.getElement(i, el);
        for (let r = 0; r < 3; r++) P[i * 3 + r] = M[r] * el[0] + M[4 + r] * el[1] + M[8 + r] * el[2] + M[12 + r];
      }
      const ua = pr.getAttribute("TEXCOORD_0"), UV = new Float32Array(n * 2), e2 = [0, 0];
      if (ua) for (let i = 0; i < n; i++) { ua.getElement(i, e2); UV[i * 2] = e2[0]; UV[i * 2 + 1] = e2[1]; }
      const ia = pr.getIndices(), I = ia ? Uint32Array.from(ia.getArray()) : Uint32Array.from({ length: n }, (_, i) => i);
      Ps.push(P); UVs.push(UV); Is.push(I.map((x) => x + base)); base += n;
      const t = pr.getMaterial()?.getBaseColorTexture();
      if (t && !img) img = { bytes: t.getImage(), mime: t.getMimeType() };
    }
  }
  const cat = (arrs, C) => { const out = new C(arrs.reduce((s, a) => s + a.length, 0)); let o = 0; for (const a of arrs) { out.set(a, o); o += a.length; } return out; };
  return { P: cat(Ps, Float32Array), UV: cat(UVs, Float32Array), I: cat(Is, Uint32Array), img };
}

// solid_check's see-through rule on an unskinned mesh: worst view %, open cm, and the views for a sheet
export function checkMesh(P, I, UV, opts = {}) {
  const nv = P.length / 3;
  let minY = 1e9, maxY = -1e9; for (let i = 1; i < P.length; i += 3) { if (P[i] < minY) minY = P[i]; if (P[i] > maxY) maxY = P[i]; }
  // solid_check scales its 2 cm depth rule and the open length to a 1.6 m head height; a part is scaled by its
  // own height against a 1.85 m hero (i3d_prep's size) unless the caller knows better
  const unit = opts.unit || Math.max(0.05, (maxY - minY) / 1.85);
  const h = { P: Float64Array.from(P), I, UV: Float64Array.from(UV), onTex: new Uint8Array(nv).fill(1), nv, unit };
  const open = +openCm(h, h.P, unit, !!opts.edges).toFixed(1);
  const per = {}, cells = [], S = opts.size || 192;
  for (const v of Object.keys(VIEWS)) {
    const r = renderView(h, h.P, opts.alb || null, v, S, !!opts.sheet, false, null);
    per[v] = r.sil ? +(100 * r.see / r.sil).toFixed(2) : 0;
    if (opts.sheet) cells.push({ v, r });
  }
  const [worstView, worst] = Object.entries(per).sort((a, b) => b[1] - a[1])[0];
  return { worst, worstView, per, open, cells, S };
}

function decodeImage(bytes, mime) {
  if (/png/.test(mime)) { const im = PNG.sync.read(Buffer.from(bytes)); return { w: im.width, h: im.height, d: im.data }; }
  const im = jpeg.decode(Buffer.from(bytes), { useTArray: true, maxMemoryUsageInMB: 1024 });
  return { w: im.width, h: im.height, d: im.data };
}

function writeSheet(cells, S, out) {
  const img = new PNG({ width: cells.length * S, height: S }); img.data.fill(255);
  cells.forEach(({ r }, c) => { for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const o = (y * img.width + c * S + x) * 4, q = (y * S + x) * 3; img.data[o] = r.rgb[q]; img.data[o + 1] = r.rgb[q + 1]; img.data[o + 2] = r.rgb[q + 2]; img.data[o + 3] = 255; } });
  fs.writeFileSync(out, PNG.sync.write(img));
}

export async function p0Part(inFile, outFile, o = {}) {
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const { id, part } = partName(inFile);
  const hero = o.hero || id;
  const src = await readPart(io, inFile);
  if (!src.img) throw new Error("no embedded base colour texture in " + inFile);
  const origTris = src.I.length / 3;
  const isBody = /^body/.test(part);
  const rarity = rarityOf(hero);
  const target = o.tris || (isBody ? Math.round((BAND_TOP[rarity] || 12000) * 0.8) : 2500);
  let minY = 1e9, maxY = -1e9, ext = 0;
  for (let c = 0; c < 3; c++) { let lo = 1e9, hi = -1e9; for (let i = c; i < src.P.length; i += 3) { lo = Math.min(lo, src.P[i]); hi = Math.max(hi, src.P[i]); } ext = Math.max(ext, hi - lo); if (c === 1) { minY = lo; maxY = hi; } }
  // ext/450 (about 2.2 mm on a TRELLIS body): at ext/280 the remesh bridged the gap between Wynn's tunic hem and his
  // trousers, and the bridge faces baked as dark blotches on the tunic front (regen worker A, 2026-12-05)
  const voxel = o.voxel || +(ext / 450).toFixed(5);

  // Fast path: a fresh generation that is already solid keeps its own mesh and paint, only decimated to the target
  // (blenderforge/p0_decimate.py). The remesh + re-bake below served the triangle band, and on layered cloth it baked the
  // trousers behind Wynn's tunic flap onto the flap as dark shards. --remesh forces the full step.
  const blender = process.env.SB_BLENDER || "C:\\Program Files\\Blender Foundation\\Blender 4.2\\blender.exe";
  if (!o.remesh) {
    const raw = checkMesh(src.P, src.I, src.UV);
    if (raw.worst < SEE_PASS && raw.open <= OPEN_PASS) {
      fs.mkdirSync(path.dirname(outFile), { recursive: true });
      const log = execFileSync(blender, ["-b", "--python", path.join(HERE, "..", "blenderforge", "p0_decimate.py"), "--", path.resolve(inFile), path.resolve(outFile), String(target), String(o.yaw || 0)], { encoding: "utf8", maxBuffer: 1 << 28 });
      const steps = log.split(/\r?\n/).filter((l) => l.startsWith("[p0dec"));
      const out = await readPart(io, outFile);
      const chk = checkMesh(out.P, out.I, out.UV, o.sheet ? { sheet: true, edges: true, alb: out.img ? decodeImage(out.img.bytes, out.img.mime) : null } : {});
      if (o.sheet) writeSheet(chk.cells, chk.S, o.sheet);
      const pass = chk.worst < SEE_PASS && chk.open <= OPEN_PASS;
      return { id, part, hero, rarity, pass, see: chk.worst, seeView: chk.worstView, open: chk.open, tris: out.I.length / 3, origTris, target, voxel: 0, texelReliable: 1, out: outFile,
        steps: [`[p0 raw] the generator's mesh is already solid (see ${raw.worst}%, open ${raw.open} cm): kept with its own texture, decimated only`, ...steps],
        before: o.before ? raw : null, per: chk.per, mode: "raw" };
    }
  }

  const work = fs.mkdtempSync(path.join(os.tmpdir(), `p0part-${id}-${part}-`));
  try {
    const wr = (n, a) => fs.writeFileSync(path.join(work, n), Buffer.from(a.buffer, a.byteOffset, a.byteLength));
    const nv = src.P.length / 3;
    const J = new Uint16Array(nv * 4), W = new Float32Array(nv * 4); for (let i = 0; i < nv; i++) W[i * 4] = 1;   // no skin yet: all on joint 0
    wr("pos.f32", src.P); wr("idx.u32", src.I); wr("uv.f32", src.UV); wr("j.u16", J); wr("w.f32", W);
    const ext_ = /png/.test(src.img.mime) ? "png" : "jpg";
    const albIn = path.join(work, `albedo_in.${ext_}`); fs.writeFileSync(albIn, Buffer.from(src.img.bytes));
    const tex = o.tex || 2048;
    fs.writeFileSync(path.join(work, "in.json"), JSON.stringify({ voxel, targetTris: target, tex, origTris, maps: { albedo: albIn } }));
    const log = execFileSync(blender, ["-b", "--python", path.join(HERE, "..", "blenderforge", "i3d_solidify.py"), "--", work], { encoding: "utf8", maxBuffer: 1 << 28 });
    const steps = log.split(/\r?\n/).filter((l) => l.startsWith("[solidify"));
    if (!fs.existsSync(path.join(work, "out.json"))) throw new Error("Blender step failed:\n" + log.slice(-3000));
    const rdA = (n, C) => { const b = fs.readFileSync(path.join(work, n)); return new C(b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength)); };
    const oP = rdA("o_pos.f32", Float32Array), oN = rdA("o_nrm.f32", Float32Array), oUV = rdA("o_uv.f32", Float32Array), oI = rdA("o_idx.u32", Uint32Array);
    const res = JSON.parse(fs.readFileSync(path.join(work, "out.json"), "utf8"));

    // skin-free GLB, albedo embedded (i3d_prep.py imports it with Blender's glTF importer)
    const albPng = PNG.sync.read(fs.readFileSync(path.join(work, "out_albedo.png")));
    const jpg = jpeg.encode({ data: albPng.data, width: albPng.width, height: albPng.height }, 92).data;
    const doc = new Document(); const buf = doc.createBuffer();
    const acc = (type, arr) => doc.createAccessor().setType(type).setArray(arr).setBuffer(buf);
    const texture = doc.createTexture(`${id}_${part}_albedo`).setImage(new Uint8Array(jpg)).setMimeType("image/jpeg");
    const mat = doc.createMaterial(`${id}_${part}`).setBaseColorTexture(texture).setRoughnessFactor(0.8).setMetallicFactor(0);
    const prim = doc.createPrimitive().setAttribute("POSITION", acc("VEC3", oP)).setAttribute("NORMAL", acc("VEC3", oN))
      .setAttribute("TEXCOORD_0", acc("VEC2", oUV)).setIndices(acc("SCALAR", oI)).setMaterial(mat);
    const mesh = doc.createMesh(`${id}_${part}`).addPrimitive(prim);
    doc.createScene().addChild(doc.createNode(`${id}_${part}`).setMesh(mesh));
    fs.mkdirSync(path.dirname(outFile), { recursive: true });
    await io.write(outFile, doc);

    const chk = checkMesh(oP, oI, oUV, { sheet: !!o.sheet, edges: !!o.sheet, alb: o.sheet ? { w: albPng.width, h: albPng.height, d: albPng.data } : null });
    if (o.sheet) writeSheet(chk.cells, chk.S, o.sheet);
    const before = o.before ? checkMesh(src.P, src.I, src.UV) : null;
    const pass = chk.worst < SEE_PASS && chk.open <= OPEN_PASS;
    return { id, part, hero, rarity, pass, see: chk.worst, seeView: chk.worstView, open: chk.open, tris: res.tris, origTris, target, voxel, texelReliable: res.texelReliable, out: outFile, steps, before, per: chk.per };
  } finally {
    fs.rmSync(work, { recursive: true, force: true });
  }
}

async function main() {
  const argv = process.argv.slice(2);
  const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
  const vals = new Set(["--hero", "--tris", "--tex", "--voxel", "--sheet", "--json", "--yaw"].map(opt).filter(Boolean));
  const [inArg, outArg] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
  if (!inArg) { console.error("usage: node p0_part.mjs IN.glb [OUT.glb] [--hero ID] [--tris N] [--tex 2048] [--voxel M] [--sheet OUT.png] [--before]"); process.exit(2); }
  const out = outArg || path.join(path.dirname(inArg), "p0", path.basename(inArg));
  try {
    const r = await p0Part(inArg, out, { hero: opt("--hero"), tris: opt("--tris") ? +opt("--tris") : 0, tex: opt("--tex") ? +opt("--tex") : 0, voxel: opt("--voxel") ? +opt("--voxel") : 0, sheet: opt("--sheet"), before: argv.includes("--before"), remesh: argv.includes("--remesh"), yaw: opt("--yaw") ? +opt("--yaw") : 0 });
    for (const s of r.steps) console.log(s);
    if (r.before) console.log(`before: see=${r.before.worst}% (${r.before.worstView}) open=${r.before.open}cm tris=${r.origTris}`);
    console.log(`views: ${Object.entries(r.per).map(([k, v]) => `${k}:${v}`).join(" ")}  voxel ${(r.voxel * 1000).toFixed(2)} mm  ${(r.texelReliable * 100).toFixed(1)}% texels from the source paint  -> ${r.out}`);
    if (opt("--json")) fs.writeFileSync(opt("--json"), JSON.stringify(r, null, 1));
    console.log(`P0 ${r.part} ${r.pass ? "PASS" : "FAIL"} see=${r.see} open=${r.open} tris=${r.tris}`);
    process.exit(r.pass ? 0 : 1);
  } catch (e) {
    console.error(e.stack || e.message);
    console.log(`P0 ${partName(inArg).part} FAIL see=? open=? tris=? (error: ${String(e.message).split("\n")[0]})`);
    process.exit(2);
  }
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main();
