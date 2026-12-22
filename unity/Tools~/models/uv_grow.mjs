// Give an under-sized part of a UV chart its own bigger place in the atlas (regen-a Ambrose, 2026-12-19). TRELLIS packed
// the left half of Ambrose's face (his left, +x) into a long chart that runs down his coat, at about 1/8 of the texel
// density of the other half: the whole upper half-face had ~250 texels, so it read as a smear with a hard seam in every
// real-build clip, and no repaint of those few texels can hold an eye. This tool:
//   - selects the faces of the chart holding the face nearest --seed (bind-pose metres, y up, the hero faces +Z), whose
//     centroids lie inside --box;
//   - splits the vertices those faces share with the rest of the chart (copies of every attribute and morph target, so
//     skinning, the face rig and the shape are unchanged; the mesh only gains a UV seam along the selection border);
//   - scales the selection's UVs uniformly (no rotation or flip, so tangent frames and the normal map stay valid) to the
//     texel density of the chart nearest --match, and moves them into a free rectangle of the atlas (--margin px clear);
//   - re-bakes albedo, normal and AO into the new place by sampling each map at the old UVs of the same surface point
//     (gutter texels within --margin px of the new footprint too), so the hero looks exactly as before at this point.
// Then repaint the new, roomy chart (e.g. face_mirror.mjs). Writes OUT_DIR/SB_Hero_<id>_HD.glb and the three maps (PNG,
// for the caller to encode).
//   node uv_grow.mjs ID OUT_DIR --seed x,y,z --box x0,x1,y0,y1,z0,z1 --match x,y,z [--margin 4] [--gain 1] [--in DIR]
//       [--extend H]
// --in DIR reads SB_Hero_<id>_HD.glb and the maps (.png before .jpg) from DIR instead of heroes_hd (to chain two grows).
// --extend H first makes the atlas H px tall (albedo; normal and AO in proportion) with empty rows at the bottom: every
// chart's v is scaled by old/new height, so each surface point keeps its colour and its tangent directions, and the new
// strip is free room for the grown chart (a full kit atlas has no free rectangle; Bastian 2026-12-20, 1024 -> 1536).
// Ambrose (2026-12-19, L481): --seed 0.03,1.76,0.09 --box -0.1,0.1,1.6,1.9,-0.03,0.25 --match -0.04,1.76,0.09 -> 218 faces,
// 2.12 -> 15.38 px2/cm2 (x2.70), 168x176 px at 0,0, 23 vertices split; an unlit render matched the old one (max diff 35/765).
// Encode the PNGs as the shipped JPEGs (PIL quality 88, comment sb-tex-v1, same sizes) before prepare-models.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2), opt = (k, d) => (args.includes(k) ? args[args.indexOf(k) + 1] : d);
const [id, out] = args, num = (s) => s.split(",").map(Number);
const seed = num(opt("--seed", "0,0,0")), box = num(opt("--box", "-9,9,-9,9,-9,9")), match = num(opt("--match", "0,0,0"));
const MARGIN = +opt("--margin", 4), GAIN = +opt("--gain", 1);
const IN = opt("--in", path.join(HERE, "heroes_hd")), EXT = +opt("--extend", 0);
const src = (s) => { const f = path.join(IN, `SB_Hero_${id}_HD${s}`), png = f.replace(/\.jpg$/, ".png"); return s.endsWith(".jpg") && fs.existsSync(png) ? png : f; };

const h = loadAll(src(".glb")), P = skin(h, null, 0).pos, I = h.I, UV = h.UV, NT = h.mainTris;
const read = (f) => { const b = fs.readFileSync(f); if (f.endsWith(".png")) { const p = PNG.sync.read(b); return { w: p.width, h: p.height, d: p.data }; }
  const j = jpeg.decode(b, { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 }); return { w: j.width, h: j.height, d: j.data }; };
const maps = { albedo: read(src("_albedo.jpg")), normal: read(src("_normal.jpg")), ao: read(src("_ao.jpg")) };
const AW = maps.albedo.w, AH0 = maps.albedo.h, AH = EXT > AH0 ? EXT : AH0;
if (AH !== AH0) {
  for (const [name, m] of Object.entries(maps)) {
    const nh = Math.round(m.h * AH / AH0), d = new Uint8Array(m.w * nh * 4), fill = name === "normal" ? [128, 128, 255] : name === "ao" ? [255, 255, 255] : [0, 0, 0];
    for (let o = 0; o < m.w * nh; o++) { d[4 * o] = fill[0]; d[4 * o + 1] = fill[1]; d[4 * o + 2] = fill[2]; d[4 * o + 3] = 255; }
    d.set(m.d.subarray(0, m.w * m.h * 4)); maps[name] = { w: m.w, h: nh, d };
  }
  for (let v = 0; v < h.nv; v++) UV[2 * v + 1] *= AH0 / AH;
}

// charts over the whole textured primitive (faces sharing a vertex index share its UV)
const par = Int32Array.from({ length: h.nv }, (_, i) => i), find = (a) => { while (par[a] !== a) { par[a] = par[par[a]]; a = par[a]; } return a; };
for (let t = 0; t < NT; t++) { const r = find(I[3 * t]); for (let k = 1; k < 3; k++) { const s = find(I[3 * t + k]); if (s !== r) par[s] = r; } }
const cen = (t) => [0, 1, 2].map((c) => (P[I[3 * t] * 3 + c] + P[I[3 * t + 1] * 3 + c] + P[I[3 * t + 2] * 3 + c]) / 3);
const nearestFace = (p) => { let b = -1, bd = 1e9; for (let t = 0; t < NT; t++) { const c = cen(t), d = Math.hypot(c[0] - p[0], c[1] - p[1], c[2] - p[2]); if (d < bd) { bd = d; b = t; } } return b; };
const chartOf = (t) => { const r = find(I[3 * t]), f = []; for (let u = 0; u < NT; u++) if (find(I[3 * u]) === r) f.push(u); return f; };
const inBox = (t) => { const c = cen(t); return c.every((v, k) => v >= box[2 * k] && v <= box[2 * k + 1]); };
const sel = chartOf(nearestFace(seed)).filter(inBox), selSet = new Set(sel), ref = chartOf(nearestFace(match));
// texel density (atlas px^2 per bind cm^2)
function density(faces) {
  let ua = 0, a3 = 0;
  for (const t of faces) {
    const [A, B, C] = [0, 1, 2].map((k) => I[3 * t + k]), ux = (v) => UV[2 * v] * AW, vy = (v) => UV[2 * v + 1] * AH;
    ua += Math.abs((ux(B) - ux(A)) * (vy(C) - vy(A)) - (ux(C) - ux(A)) * (vy(B) - vy(A))) / 2;
    const e1 = [0, 1, 2].map((c) => P[B * 3 + c] - P[A * 3 + c]), e2 = [0, 1, 2].map((c) => P[C * 3 + c] - P[A * 3 + c]);
    a3 += Math.hypot(e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]) / 2 * 1e4;
  }
  return ua / a3;
}
const dSel = density(sel), dRef = density(ref), S = Math.sqrt(dRef / dSel) * GAIN;
// selection's UV bbox (px) and the new footprint size
const sv = [...new Set(sel.flatMap((t) => [0, 1, 2].map((k) => I[3 * t + k])))];
let u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9;
for (const v of sv) { u0 = Math.min(u0, UV[2 * v] * AW); u1 = Math.max(u1, UV[2 * v] * AW); v0 = Math.min(v0, UV[2 * v + 1] * AH); v1 = Math.max(v1, UV[2 * v + 1] * AH); }
const RW = Math.ceil((u1 - u0) * S) + 2 * MARGIN + 2, RH = Math.ceil((v1 - v0) * S) + 2 * MARGIN + 2;

// rasteriser over a face's UV footprint in a map of size W x H; cb(texel, l0, l1, l2, inside)
function texels(uvs, W, H, grow, cb) {
  const xs = uvs.map((q) => q[0] * W), ys = uvs.map((q) => q[1] * H);
  const d = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2]); if (Math.abs(d) < 1e-12) return;
  const x0 = Math.max(0, Math.floor(Math.min(...xs) - grow)), x1 = Math.min(W - 1, Math.ceil(Math.max(...xs) + grow));
  const y0 = Math.max(0, Math.floor(Math.min(...ys) - grow)), y1 = Math.min(H - 1, Math.ceil(Math.max(...ys) + grow));
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5;
    let l0 = ((ys[1] - ys[2]) * (px - xs[2]) + (xs[2] - xs[1]) * (py - ys[2])) / d, l1 = ((ys[2] - ys[0]) * (px - xs[2]) + (xs[0] - xs[2]) * (py - ys[2])) / d, l2 = 1 - l0 - l1;
    const inside = l0 >= 0 && l1 >= 0 && l2 >= 0;
    if (!inside) {
      if (grow <= 0) continue;
      // distance to the footprint in px; clamp the weights onto the triangle for the colour
      let m = 1e9;
      for (const [p, q] of [[0, 1], [1, 2], [2, 0]]) { const ex = xs[q] - xs[p], ey = ys[q] - ys[p], ll = ex * ex + ey * ey || 1e-12, s = Math.max(0, Math.min(1, ((px - xs[p]) * ex + (py - ys[p]) * ey) / ll)); m = Math.min(m, Math.hypot(px - xs[p] - s * ex, py - ys[p] - s * ey)); }
      if (m > grow) continue;
      l0 = Math.max(0, l0); l1 = Math.max(0, l1); l2 = Math.max(0, l2); const sm = l0 + l1 + l2 || 1; l0 /= sm; l1 /= sm; l2 /= sm;
    }
    cb(y * W + x, l0, l1, l2, inside);
  }
}
// free rectangle: texels no face covers (grown by MARGIN), summed-area table, first fit scanning rows
const used = new Uint8Array(AW * AH);
for (let t = 0; t < NT; t++) texels([0, 1, 2].map((k) => [UV[2 * I[3 * t + k]], UV[2 * I[3 * t + k] + 1]]), AW, AH, MARGIN, (o) => { used[o] = 1; });
const sat = new Int32Array((AW + 1) * (AH + 1));
for (let y = 0; y < AH; y++) for (let x = 0; x < AW; x++) sat[(y + 1) * (AW + 1) + x + 1] = used[y * AW + x] + sat[y * (AW + 1) + x + 1] + sat[(y + 1) * (AW + 1) + x] - sat[y * (AW + 1) + x];
const busy = (x, y, w, hh) => sat[(y + hh) * (AW + 1) + x + w] - sat[y * (AW + 1) + x + w] - sat[(y + hh) * (AW + 1) + x] + sat[y * (AW + 1) + x];
let rx = -1, ry = -1;
for (let y = 0; y + RH <= AH && rx < 0; y += 2) for (let x = 0; x + RW <= AW; x += 2) if (!busy(x, y, RW, RH)) { rx = x; ry = y; break; }
if (rx < 0) { console.log(`no free ${RW}x${RH} px rectangle in the atlas (scale ${S.toFixed(2)}); try --gain < 1`); process.exit(1); }
const newUV = (v) => [((UV[2 * v] * AW - u0) * S + rx + MARGIN + 1) / AW, ((UV[2 * v + 1] * AH - v0) * S + ry + MARGIN + 1) / AH];

// split: a selected vertex also used by an unselected face gets a copy for the selection
const usedOutside = new Uint8Array(h.nv);
for (let t = 0; t < NT; t++) if (!selSet.has(t)) for (let k = 0; k < 3; k++) usedOutside[I[3 * t + k]] = 1;
const dupOf = new Map(); let nv = h.nv;
for (const v of sv) if (usedOutside[v]) dupOf.set(v, nv++);

// re-bake each map into the new footprint from the old UVs of the same point
const baked = {};
for (const [name, m] of Object.entries(maps)) {
  const d = Uint8Array.from(m.d), prio = new Uint8Array(m.w * m.h), grow = Math.max(1, MARGIN * m.w / AW);
  const sample = (u, v, k) => { const x = u * m.w - 0.5, y = v * m.h - 0.5, x0 = Math.max(0, Math.min(m.w - 1, Math.floor(x))), y0 = Math.max(0, Math.min(m.h - 1, Math.floor(y)));
    const x1 = Math.min(m.w - 1, x0 + 1), y1 = Math.min(m.h - 1, y0 + 1), fx = Math.max(0, Math.min(1, x - x0)), fy = Math.max(0, Math.min(1, y - y0)), g = (a, b) => m.d[4 * (b * m.w + a) + k];
    return (g(x0, y0) * (1 - fx) + g(x1, y0) * fx) * (1 - fy) + (g(x0, y1) * (1 - fx) + g(x1, y1) * fx) * fy; };
  for (const t of sel) {
    const vs = [0, 1, 2].map((k) => I[3 * t + k]), olds = vs.map((v) => [UV[2 * v], UV[2 * v + 1]]);
    texels(vs.map(newUV), m.w, m.h, grow, (o, l0, l1, l2, inside) => {
      const p = inside ? 2 : 1; if (prio[o] >= p) return; prio[o] = p;
      const u = l0 * olds[0][0] + l1 * olds[1][0] + l2 * olds[2][0], v = l0 * olds[0][1] + l1 * olds[1][1] + l2 * olds[2][1];
      for (let k = 0; k < 3; k++) d[4 * o + k] = Math.round(sample(u, v, k));
    });
  }
  baked[name] = { w: m.w, h: m.h, d };
}

// write the GLB: copies appended to every vertex attribute and morph target, selected faces re-pointed, new UVs
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src(".glb"));
const prim = doc.getRoot().listMeshes().flatMap((mm) => mm.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
if (prim.getAttribute("POSITION").getCount() !== h.nv) throw new Error("primitive/vertex mismatch");
const grow = (acc) => { const a = acc.getArray(), n = acc.getElementSize(), b = new a.constructor(nv * n); b.set(a);
  for (const [v, c] of dupOf) for (let k = 0; k < n; k++) b[c * n + k] = a[v * n + k]; acc.setArray(b); };
for (const s of prim.listSemantics()) grow(prim.getAttribute(s));
for (const tg of prim.listTargets()) for (const s of tg.listSemantics()) grow(tg.getAttribute(s));
const tc = prim.getAttribute("TEXCOORD_0");
if (AH !== AH0) for (let v = 0; v < h.nv; v++) { const q = tc.getElement(v, []); tc.setElement(v, [q[0], q[1] * AH0 / AH]); }
for (const [v, c] of dupOf) tc.setElement(c, tc.getElement(v, []));
for (const v of sv) { const q = newUV(v); tc.setElement(dupOf.get(v) ?? v, q); }
const ind = prim.getIndices(), ia = ind.getArray(), ib = nv > 65535 ? Uint32Array.from(ia) : ia.slice();
for (const t of sel) for (let k = 0; k < 3; k++) { const c = dupOf.get(ib[3 * t + k]); if (c !== undefined) ib[3 * t + k] = c; }
ind.setArray(ib);
fs.mkdirSync(out, { recursive: true });
await io.write(path.join(out, `SB_Hero_${id}_HD.glb`), doc);
for (const [name, m] of Object.entries(baked)) {
  const png = new PNG({ width: m.w, height: m.h }); png.data = Buffer.from(m.d); fs.writeFileSync(path.join(out, `SB_Hero_${id}_HD_${name}.png`), PNG.sync.write(png));
}
console.log(`uv grow ${id}: ${sel.length} faces (density ${dSel.toFixed(2)} px2/cm2 -> ${(dSel * S * S).toFixed(2)}, match ${dRef.toFixed(2)}), scale ${S.toFixed(2)}, ` +
  `${RW}x${RH} px at ${rx},${ry}; ${dupOf.size} vertices split (${h.nv} -> ${nv}) -> ${out}`);
