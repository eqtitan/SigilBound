// AAA+ maps for a high-detail hero (MODEL_STANDARD section 9 "Maps", PLAN step 154): writes the source maps that
// prepare-models.mjs encodes to KTX2 (L075):
//   SB_Hero_<id>_HD_ao.jpg      ambient occlusion baked from the hero's own mesh (bind pose): for every texel of the
//                               UV atlas, the share of a cosine hemisphere of rays that hit the mesh within 14% of
//                               its size; baked at 512 px, written at 256 (AO is soft). It ships as its own ETC1S map
//                               (~18 KB a hero): packed into the UASTC mask's G channel it cost ~150 KB a hero (8x).
//                               The shader multiplies it with the mask's G on ambient, fill and metal reflection.
//   SB_Hero_<id>_HD_normal.jpg  a tangent-space normal map. Kit heroes already have one baked by Blender from the
//                               high-detail kit (ubc.py), and it is kept. Heroes without one (image-to-3D) get one
//                               derived from the albedo: a high-pass of its brightness inside the UV islands (so no
//                               chart edge or background fill turns into a ridge) as a height, its slopes as the
//                               normal, padded past the island edges. 512 px (half the albedo: the detail comes from it), JPEG q88, marked "sb-tex-v1" like
//                               compress-textures.py output (ApkSizeTests).
// Tangent frame: the GLBs carry no TANGENT and glTFast makes none without a glTF material, so the hero shader builds
// the frame per pixel from the UV derivatives (SigilCharacterPainted.shader, "cotangent frame"): +X = +U, +Y = +V,
// the OpenGL convention Blender bakes in. The maps here follow it.
// Usage: node bake-maps.mjs <id> [id...] [--normal auto|derive|keep] [--strength S] [--rays N] [--ao-size N] [--force]
//   auto (default): derive a normal map only where none exists; derive: replace it; keep: AO only.
// The committed GLB is only read. Re-run after a hero's mesh or UVs change (the AO belongs to that mesh).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { flatShare, SOUP_SHARE } from "./weld-hd.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const DIR = path.join(HERE, "heroes_hd");
export const NORMAL_SIZE = 512, AO_SIZE = 512, AO_OUT = 256, AO_REACH = 0.14, AO_RAYS = 40, NORMAL_STRENGTH = 12, PAD = 8;
const MARK = Buffer.from("sb-tex-v1", "ascii");

// ---------- images ----------
export function decodeImage(buf) {
  const b = Buffer.from(buf);
  if (b[0] === 0xff && b[1] === 0xd8) { const r = jpeg.decode(b, { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 }); return { width: r.width, height: r.height, data: r.data }; }
  const p = PNG.sync.read(b); return { width: p.width, height: p.height, data: p.data };
}
// JPEG with the "sb-tex-v1" comment right after SOI (what compress-textures.py writes; ApkSizeTests checks it).
export function encodeJpegMarked(img, quality) {
  const raw = jpeg.encode({ width: img.width, height: img.height, data: Buffer.from(img.data) }, quality).data;
  const com = Buffer.alloc(4 + MARK.length);
  com[0] = 0xff; com[1] = 0xfe; com.writeUInt16BE(MARK.length + 2, 2); MARK.copy(com, 4);
  return Buffer.concat([raw.subarray(0, 2), com, raw.subarray(2)]);
}

// ---------- mesh ----------
// All triangle primitives of the hero in mesh space (bind pose), with corner UVs and a shading normal per corner:
// the stored normal, or for a flat-shaded soup (image-to-3D) the area-weighted average over corners at one position.
// apart: bone names whose triangles (a strapped-on shield) neither shade nor are shaded by the rest in the AO bake: in the
// bind pose Brega's wheel lay over his pauldron and baked a hard black patch that stayed when the arm moved away.
export async function readHero(file, apart = []) {
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(file);
  const P = [], N = [], U = [], I = [], A = [];
  const names = (doc.getRoot().listSkins()[0]?.listJoints() || []).map((j) => j.getName());
  let base = 0;
  for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) {
    if (prim.getMode() !== 4) continue;
    const pos = prim.getAttribute("POSITION"), uv = prim.getAttribute("TEXCOORD_0"), nrm = prim.getAttribute("NORMAL"), ind = prim.getIndices(), jt = prim.getAttribute("JOINTS_0"), wt = prim.getAttribute("WEIGHTS_0"), j4 = [0, 0, 0, 0], w4 = [0, 0, 0, 0];
    if (!pos || !uv || !ind) continue;
    const n = pos.getCount(), e3 = [0, 0, 0], e2 = [0, 0];
    const soup = flatShare(prim) >= SOUP_SHARE;
    for (let i = 0; i < n; i++) { pos.getElement(i, e3); P.push(e3[0], e3[1], e3[2]); uv.getElement(i, e2); U.push(e2[0], e2[1]); if (nrm && !soup) { nrm.getElement(i, e3); N.push(e3[0], e3[1], e3[2]); } else N.push(0, 0, 0);
      if (apart.length && jt && wt) { jt.getElement(i, j4); wt.getElement(i, w4); A.push(apart.includes(names[j4[w4.indexOf(Math.max(...w4))]]) ? 1 : 0); } else A.push(0); }
    const idx = ind.getArray();
    for (let k = 0; k < idx.length; k++) I.push(idx[k] + base);
    if (soup || !nrm) smoothNormals(P, N, idx, base, n);
    base += n;
  }
  return { pos: Float32Array.from(P), nrm: Float32Array.from(N), uv: Float32Array.from(U), idx: Uint32Array.from(I), apart: A.includes(1) ? Uint8Array.from(A) : null };
}
function smoothNormals(P, N, idx, base, n) {
  const key = (i) => `${Math.round(P[i * 3] * 1e4)},${Math.round(P[i * 3 + 1] * 1e4)},${Math.round(P[i * 3 + 2] * 1e4)}`;
  const acc = new Map();
  for (let t = 0; t < idx.length; t += 3) {
    const a = idx[t] + base, b = idx[t + 1] + base, c = idx[t + 2] + base;
    const f = faceNormal(P, a, b, c, false);
    for (const v of [a, b, c]) { const k = key(v); const s = acc.get(k) || [0, 0, 0]; s[0] += f[0]; s[1] += f[1]; s[2] += f[2]; acc.set(k, s); }
  }
  for (let i = base; i < base + n; i++) { const s = acc.get(key(i)); if (!s) continue; const l = Math.hypot(...s) || 1; N[i * 3] = s[0] / l; N[i * 3 + 1] = s[1] / l; N[i * 3 + 2] = s[2] / l; }
}
function faceNormal(P, a, b, c, unit = true) {
  const ux = P[b * 3] - P[a * 3], uy = P[b * 3 + 1] - P[a * 3 + 1], uz = P[b * 3 + 2] - P[a * 3 + 2];
  const vx = P[c * 3] - P[a * 3], vy = P[c * 3 + 1] - P[a * 3 + 1], vz = P[c * 3 + 2] - P[a * 3 + 2];
  const n = [uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx];
  if (!unit) return n;
  const l = Math.hypot(...n) || 1; return [n[0] / l, n[1] / l, n[2] / l];
}

// ---------- BVH (binary, median split on the longest axis) and occlusion rays ----------
function buildBvh(pos, idx) {
  const nt = idx.length / 3, cen = new Float32Array(nt * 3), lo = new Float32Array(nt * 3), hi = new Float32Array(nt * 3);
  for (let t = 0; t < nt; t++) for (let k = 0; k < 3; k++) {
    const a = pos[idx[t * 3] * 3 + k], b = pos[idx[t * 3 + 1] * 3 + k], c = pos[idx[t * 3 + 2] * 3 + k];
    lo[t * 3 + k] = Math.min(a, b, c); hi[t * 3 + k] = Math.max(a, b, c); cen[t * 3 + k] = (a + b + c) / 3;
  }
  const order = new Uint32Array(nt); for (let t = 0; t < nt; t++) order[t] = t;
  const nodes = []; // [minx,miny,minz,maxx,maxy,maxz, left|start, right|count, leaf]
  const build = (s, e) => {
    const box = [1e30, 1e30, 1e30, -1e30, -1e30, -1e30];
    for (let i = s; i < e; i++) { const t = order[i]; for (let k = 0; k < 3; k++) { box[k] = Math.min(box[k], lo[t * 3 + k]); box[3 + k] = Math.max(box[3 + k], hi[t * 3 + k]); } }
    const id = nodes.length; nodes.push(null);
    if (e - s <= 4) { nodes[id] = [...box, s, e - s, 1]; return id; }
    let ax = 0; const ext = [box[3] - box[0], box[4] - box[1], box[5] - box[2]]; if (ext[1] > ext[ax]) ax = 1; if (ext[2] > ext[ax]) ax = 2;
    const sub = Array.from(order.subarray(s, e)).sort((x, y) => cen[x * 3 + ax] - cen[y * 3 + ax]);
    order.set(sub, s);
    const m = (s + e) >> 1, l = build(s, m), r = build(m, e);
    nodes[id] = [...box, l, r, 0]; return id;
  };
  build(0, nt);
  const N = new Float32Array(nodes.length * 9); nodes.forEach((n, i) => N.set(n, i * 9));
  const tri = new Float32Array(nt * 9);
  for (let i = 0; i < nt; i++) { const t = order[i]; for (let c = 0; c < 3; c++) for (let k = 0; k < 3; k++) tri[i * 9 + c * 3 + k] = pos[idx[t * 3 + c] * 3 + k]; }
  return { nodes: N, tri };
}
const stack = new Int32Array(128);
// Distance to the nearest hit within tmax along (dx,dy,dz) from (ox,oy,oz), or -1.
function cast(bvh, ox, oy, oz, dx, dy, dz, tmax) {
  const { nodes, tri } = bvh;
  const ix = 1 / dx, iy = 1 / dy, iz = 1 / dz;
  let sp = 0, best = tmax; stack[sp++] = 0;
  while (sp) {
    const o = stack[--sp] * 9;
    let t0 = ((ix >= 0 ? nodes[o] : nodes[o + 3]) - ox) * ix, t1 = ((ix >= 0 ? nodes[o + 3] : nodes[o]) - ox) * ix;
    const y0 = ((iy >= 0 ? nodes[o + 1] : nodes[o + 4]) - oy) * iy, y1 = ((iy >= 0 ? nodes[o + 4] : nodes[o + 1]) - oy) * iy;
    if (y0 > t0) t0 = y0; if (y1 < t1) t1 = y1;
    const z0 = ((iz >= 0 ? nodes[o + 2] : nodes[o + 5]) - oz) * iz, z1 = ((iz >= 0 ? nodes[o + 5] : nodes[o + 2]) - oz) * iz;
    if (z0 > t0) t0 = z0; if (z1 < t1) t1 = z1;
    if (t0 > t1 || t1 < 0 || t0 > best) continue;
    if (nodes[o + 8]) {
      const s = nodes[o + 6], e = s + nodes[o + 7];
      for (let i = s; i < e; i++) {
        const q = i * 9;
        const e1x = tri[q + 3] - tri[q], e1y = tri[q + 4] - tri[q + 1], e1z = tri[q + 5] - tri[q + 2];
        const e2x = tri[q + 6] - tri[q], e2y = tri[q + 7] - tri[q + 1], e2z = tri[q + 8] - tri[q + 2];
        const px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x;
        const det = e1x * px + e1y * py + e1z * pz;
        if (det > -1e-12 && det < 1e-12) continue;
        const inv = 1 / det, sx = ox - tri[q], sy = oy - tri[q + 1], sz = oz - tri[q + 2];
        const u = (sx * px + sy * py + sz * pz) * inv; if (u < 0 || u > 1) continue;
        const qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x;
        const v = (dx * qx + dy * qy + dz * qz) * inv; if (v < 0 || u + v > 1) continue;
        const t = (e2x * qx + e2y * qy + e2z * qz) * inv;
        if (t > 0 && t < best) best = t;
      }
    } else { stack[sp++] = nodes[o + 6]; stack[sp++] = nodes[o + 7]; }
  }
  return best < tmax ? best : -1;
}

// ---------- UV charts ----------
// Triangles whose UV area is far out of line with their size in 3D (more than 16x the hero's median texels per
// square metre) are generator garbage: thin hidden slivers whose UVs fan across the whole atlas (Odo: 47 triangles
// covering 1.45 atlases). They are left out of every bake. The rest are split into charts (UV-connected pieces), so a
// slope is never measured across two charts that touch in the atlas.
const chartCache = new WeakMap();
export function charts(hero) {
  if (chartCache.has(hero)) return chartCache.get(hero);
  const { pos, uv, idx } = hero, nt = idx.length / 3, ratio = new Float64Array(nt);
  for (let t = 0; t < nt; t++) {
    const a = idx[t * 3], b = idx[t * 3 + 1], c = idx[t * 3 + 2];
    const ua = Math.abs((uv[b * 2] - uv[a * 2]) * (uv[c * 2 + 1] - uv[a * 2 + 1]) - (uv[c * 2] - uv[a * 2]) * (uv[b * 2 + 1] - uv[a * 2 + 1]));
    ratio[t] = ua / (Math.hypot(...faceNormal(pos, a, b, c, false)) + 1e-12);
  }
  const med = Float64Array.from(ratio).sort()[nt >> 1], ok = new Uint8Array(nt);
  let dropped = 0; for (let t = 0; t < nt; t++) { ok[t] = ratio[t] <= 16 * med ? 1 : 0; if (!ok[t]) dropped++; }
  const key = new Map(), rep = new Int32Array(uv.length / 2);
  for (let i = 0; i < rep.length; i++) { const k = Math.round(uv[i * 2] * 1e5) + "," + Math.round(uv[i * 2 + 1] * 1e5); if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
  const par = Int32Array.from({ length: rep.length }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < nt; t++) if (ok[t]) { const a = find(rep[idx[t * 3]]); par[find(rep[idx[t * 3 + 1]])] = a; par[find(rep[idx[t * 3 + 2]])] = a; }
  const chartOf = new Int32Array(nt); for (let t = 0; t < nt; t++) chartOf[t] = find(rep[idx[t * 3]]);
  const r = { ok, dropped, chartOf };
  chartCache.set(hero, r); return r;
}

// ---------- UV raster ----------
// Calls fn(texel, b0, b1, b2, tri) for every texel centre inside each triangle's UV footprint. Texel rows follow the
// source image (row 0 = top = v 1: glTF UVs are v-down, so row = v * size).
function rasterUv(hero, size, fn) {
  const { uv, idx } = hero, ok = charts(hero).ok;
  for (let t = 0; t < idx.length / 3; t++) {
    if (!ok[t]) continue;
    const a = idx[t * 3], b = idx[t * 3 + 1], c = idx[t * 3 + 2];
    const ax = uv[a * 2] * size, ay = uv[a * 2 + 1] * size, bx = uv[b * 2] * size, by = uv[b * 2 + 1] * size, cx = uv[c * 2] * size, cy = uv[c * 2 + 1] * size;
    const area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
    if (Math.abs(area) < 1e-12) continue;
    const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx))), x1 = Math.min(size - 1, Math.ceil(Math.max(ax, bx, cx)));
    const y0 = Math.max(0, Math.floor(Math.min(ay, by, cy))), y1 = Math.min(size - 1, Math.ceil(Math.max(ay, by, cy)));
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const px = x + 0.5, py = y + 0.5;
      const w0 = ((bx - px) * (cy - py) - (cx - px) * (by - py)) / area;
      const w1 = ((cx - px) * (ay - py) - (ax - px) * (cy - py)) / area;
      const w2 = 1 - w0 - w1;
      if (w0 < -1e-4 || w1 < -1e-4 || w2 < -1e-4) continue;
      fn(y * size + x, w0, w1, w2, t);
    }
  }
}
// Spreads covered texels outward ring by ring (PAD rings) so mip levels and bilinear taps at island edges see the
// island's own values, not the background.
function dilate(vals, chans, cov, size, rings) {
  let cur = cov.slice();
  for (let r = 0; r < rings; r++) {
    const next = cur.slice();
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const i = y * size + x; if (cur[i]) continue;
      const s = new Float64Array(chans); let n = 0;
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [-1, -1], [1, -1], [-1, 1]]) {
        const xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= size || yy >= size) continue;
        const j = yy * size + xx; if (!cur[j]) continue;
        for (let c = 0; c < chans; c++) s[c] += vals[j * chans + c]; n++;
      }
      if (n) { for (let c = 0; c < chans; c++) vals[i * chans + c] = s[c] / n; next[i] = 1; }
    }
    cur = next;
  }
  return cur;
}

// ---------- AO ----------
export function bakeAo(hero, { size = AO_SIZE, rays = AO_RAYS, reach = AO_REACH } = {}) {
  const { pos, nrm, idx } = hero;
  let lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9];
  for (let i = 0; i < pos.length; i += 3) for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], pos[i + k]); hi[k] = Math.max(hi[k], pos[i + k]); }
  const extent = Math.max(hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]), tmax = reach * extent, eps = 2e-4 * extent;
  const of = (v) => { const o = []; for (let t = 0; t < idx.length; t += 3) if (hero.apart[idx[t]] === v) o.push(idx[t], idx[t + 1], idx[t + 2]); return buildBvh(pos, Uint32Array.from(o)); };
  const bvhs = hero.apart ? [of(0), of(1)] : null, whole = bvhs ? null : buildBvh(pos, idx);
  // Fixed ray set (a Fibonacci hemisphere, cosine-weighted), turned per texel by a hashed angle so neighbours
  // sample different directions and the 1-texel blur below evens the noise out.
  const dirs = [];
  for (let k = 0; k < rays; k++) { const u = (k + 0.5) / rays, r = Math.sqrt(u), phi = k * 2.399963229728653; dirs.push([r * Math.cos(phi), r * Math.sin(phi), Math.sqrt(1 - u)]); }
  const sum = new Float64Array(size * size), cnt = new Float64Array(size * size);
  rasterUv(hero, size, (texel, w0, w1, w2, t) => {
    const a = idx[t * 3], b = idx[t * 3 + 1], c = idx[t * 3 + 2], bvh = bvhs ? bvhs[hero.apart[a]] : whole;
    const fn = faceNormal(pos, a, b, c);
    let nx = nrm[a * 3] * w0 + nrm[b * 3] * w1 + nrm[c * 3] * w2, ny = nrm[a * 3 + 1] * w0 + nrm[b * 3 + 1] * w1 + nrm[c * 3 + 1] * w2, nz = nrm[a * 3 + 2] * w0 + nrm[b * 3 + 2] * w1 + nrm[c * 3 + 2] * w2;
    let l = Math.hypot(nx, ny, nz); if (l < 1e-6) { [nx, ny, nz] = fn; l = 1; } nx /= l; ny /= l; nz /= l;
    if (nx * fn[0] + ny * fn[1] + nz * fn[2] < 0) { fn[0] = -fn[0]; fn[1] = -fn[1]; fn[2] = -fn[2]; } // winding vs normal
    const ox = pos[a * 3] * w0 + pos[b * 3] * w1 + pos[c * 3] * w2 + fn[0] * eps;
    const oy = pos[a * 3 + 1] * w0 + pos[b * 3 + 1] * w1 + pos[c * 3 + 1] * w2 + fn[1] * eps;
    const oz = pos[a * 3 + 2] * w0 + pos[b * 3 + 2] * w1 + pos[c * 3 + 2] * w2 + fn[2] * eps;
    // basis around the shading normal
    let tx = Math.abs(nx) < 0.9 ? 1 : 0, ty = tx ? 0 : 1, tz = 0;
    let bx = ny * tz - nz * ty, by = nz * tx - nx * tz, bz = nx * ty - ny * tx; l = Math.hypot(bx, by, bz); bx /= l; by /= l; bz /= l;
    tx = by * nz - bz * ny; ty = bz * nx - bx * nz; tz = bx * ny - by * nx;
    const rot = ((texel * 2654435761) >>> 0) / 4294967296 * Math.PI * 2, cr = Math.cos(rot), sr = Math.sin(rot);
    let occ = 0, used = 0;
    for (const [x0, y0, z] of dirs) {
      const x = x0 * cr - y0 * sr, y = x0 * sr + y0 * cr;
      const dx = tx * x + bx * y + nx * z, dy = ty * x + by * y + ny * z, dz = tz * x + bz * y + nz * z;
      if (dx * fn[0] + dy * fn[1] + dz * fn[2] <= 0) continue; // below the face itself
      used++;
      const h = cast(bvh, ox, oy, oz, dx, dy, dz, tmax);
      if (h >= 0) occ += 1 - (h / tmax) * (h / tmax); // near hits count fully, far ones fade out
    }
    if (used) { sum[texel] += 1 - occ / used; cnt[texel]++; }
  });
  const cov = new Uint8Array(size * size), ao = new Float64Array(size * size);
  for (let i = 0; i < ao.length; i++) if (cnt[i]) { ao[i] = sum[i] / cnt[i]; cov[i] = 1; }
  const covered = cov.reduce((s, x) => s + x, 0);
  // 3x3 blur inside the islands (ray noise), then pad
  const bl = ao.slice();
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    const i = y * size + x; if (!cov[i]) continue; let s = 0, n = 0;
    for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) { const xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= size || yy >= size) continue; const j = yy * size + xx; if (cov[j]) { s += ao[j]; n++; } }
    bl[i] = s / n;
  }
  const fill = dilate(bl, 1, cov, size, PAD);
  let mean = 0; for (let i = 0; i < bl.length; i++) if (cov[i]) mean += bl[i]; mean /= Math.max(1, covered);
  const os = Math.min(size, AO_OUT), f = size / os, img = { width: os, height: os, data: new Uint8Array(os * os * 4) };
  for (let y = 0; y < os; y++) for (let x = 0; x < os; x++) {
    let s = 0, n = 0;
    for (let yy = y * f; yy < (y + 1) * f; yy++) for (let xx = x * f; xx < (x + 1) * f; xx++) { const i = yy * size + xx; s += fill[i] ? Math.max(0, Math.min(1, bl[i])) : 1; n++; }
    const v = Math.round(255 * s / n); img.data.set([v, v, v, 255], (y * os + x) * 4);
  }
  return { img, mean, coverage: covered / (size * size), triangles: idx.length / 3, dropped: charts(hero).dropped };
}

// ---------- normal from albedo ----------
export function deriveNormal(hero, albedo, { size = NORMAL_SIZE, strength = NORMAL_STRENGTH } = {}) {
  if (albedo.width !== albedo.height) albedo = squared(albedo); // Gloam's 2048x1024 atlas: UVs are normalised, so a square resample lines up
  const W = albedo.width, H = albedo.height;
  const cov = new Uint8Array(W * H), chart = new Int32Array(W * H).fill(-1), { chartOf } = charts(hero);
  rasterUv(hero, W, (texel, w0, w1, w2, t) => { cov[texel] = 1; chart[texel] = chartOf[t]; });
  dilateMask(cov, W, 1, chart); // texels the island edge only grazes
  const L = new Float32Array(W * H);
  for (let i = 0; i < W * H; i++) L[i] = (albedo.data[i * 4] * 0.299 + albedo.data[i * 4 + 1] * 0.587 + albedo.data[i * 4 + 2] * 0.114) / 255;
  // height = brightness minus its island-local mean (normalised box blur: only texels of the islands count)
  const r = Math.max(2, Math.round(W / 128)), low = boxMasked(L, cov, W, r), fine = boxMasked(L, cov, W, 1);
  const h = new Float32Array(W * H); for (let i = 0; i < h.length; i++) h[i] = cov[i] ? fine[i] - low[i] : 0;
  const scale = strength * W / 1024; // slopes per texel of a 1024 map
  const nmap = new Float32Array(W * H * 3);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const i = y * W + x; if (!cov[i]) continue;
    const at = (xx, yy) => { xx = Math.min(W - 1, Math.max(0, xx)); yy = Math.min(H - 1, Math.max(0, yy)); const j = yy * W + xx; return cov[j] && chart[j] === chart[i] ? h[j] : h[i]; };
    const gx = (at(x + 1, y - 1) + 2 * at(x + 1, y) + at(x + 1, y + 1) - at(x - 1, y - 1) - 2 * at(x - 1, y) - at(x - 1, y + 1)) / 8;
    const gy = (at(x - 1, y + 1) + 2 * at(x, y + 1) + at(x + 1, y + 1) - at(x - 1, y - 1) - 2 * at(x, y - 1) - at(x + 1, y - 1)) / 8;
    // u grows with x; v grows upward while image rows grow downward: n = (-dh/du, -dh/dv, 1) = (-gx, +gy, 1)
    let nx = -gx * scale, ny = gy * scale, nz = 1; const l = Math.hypot(nx, ny, nz);
    nmap[i * 3] = nx / l; nmap[i * 3 + 1] = ny / l; nmap[i * 3 + 2] = nz / l;
  }
  // down to the shipped size (box), pad, flat elsewhere
  const f = W / size, out = new Float32Array(size * size * 3), oc = new Uint8Array(size * size);
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    let s0 = 0, s1 = 0, s2 = 0, n = 0;
    for (let yy = Math.floor(y * f); yy < Math.floor((y + 1) * f); yy++) for (let xx = Math.floor(x * f); xx < Math.floor((x + 1) * f); xx++) { const j = yy * W + xx; if (!cov[j]) continue; s0 += nmap[j * 3]; s1 += nmap[j * 3 + 1]; s2 += nmap[j * 3 + 2]; n++; }
    const o = y * size + x; if (!n) continue;
    const l = Math.hypot(s0, s1, s2) || 1; out[o * 3] = s0 / l; out[o * 3 + 1] = s1 / l; out[o * 3 + 2] = s2 / l; oc[o] = 1;
  }
  const filled = dilate(out, 3, oc, size, PAD);
  const img = { width: size, height: size, data: new Uint8Array(size * size * 4) };
  let tilt = 0, nt = 0;
  for (let i = 0; i < size * size; i++) {
    const v = filled[i] ? [out[i * 3], out[i * 3 + 1], out[i * 3 + 2]] : [0, 0, 1];
    const l = Math.hypot(...v) || 1;
    img.data.set([Math.round((v[0] / l * 0.5 + 0.5) * 255), Math.round((v[1] / l * 0.5 + 0.5) * 255), Math.round((v[2] / l * 0.5 + 0.5) * 255), 255], i * 4);
    if (oc[i]) { tilt += Math.acos(Math.min(1, v[2] / l)); nt++; }
  }
  return { img, meanTiltDeg: nt ? tilt / nt * 180 / Math.PI : 0, coverage: nt / (size * size) };
}
// Nearest-texel resample of a non-square image to a square of its larger side.
function squared(im) {
  const S = Math.max(im.width, im.height), out = new Uint8Array(S * S * 4);
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const sx = Math.floor(x * im.width / S), sy = Math.floor(y * im.height / S);
    out.set(im.data.subarray((sy * im.width + sx) * 4, (sy * im.width + sx) * 4 + 4), (y * S + x) * 4);
  }
  return { width: S, height: S, data: out };
}
function dilateMask(m, W, rings, chart) {
  for (let r = 0; r < rings; r++) {
    const c = m.slice();
    for (let y = 0; y < W; y++) for (let x = 0; x < W; x++) {
      const i = y * W + x; if (c[i]) continue;
      for (const j of [x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1, y > 0 ? i - W : -1, y < W - 1 ? i + W : -1]) if (j >= 0 && c[j]) { m[i] = 1; if (chart) chart[i] = chart[j]; break; }
    }
  }
}
// Box blur of v over the covered texels only (separable sums of v*m and m).
function boxMasked(v, m, W, r) {
  const pass = (src, horiz) => {
    const out = new Float32Array(src.length);
    for (let a = 0; a < W; a++) {
      let s = 0;
      for (let k = -r; k <= r; k++) { const b = Math.min(W - 1, Math.max(0, k)); s += src[horiz ? a * W + b : b * W + a]; }
      for (let b = 0; b < W; b++) {
        out[horiz ? a * W + b : b * W + a] = s;
        const add = Math.min(W - 1, b + r + 1), rem = Math.max(0, b - r);
        s += src[horiz ? a * W + add : add * W + a] - src[horiz ? a * W + rem : rem * W + a];
      }
    }
    return out;
  };
  const vm = new Float32Array(v.length), mm = new Float32Array(v.length);
  for (let i = 0; i < v.length; i++) { vm[i] = v[i] * m[i]; mm[i] = m[i]; }
  const a = pass(pass(vm, true), false), b = pass(pass(mm, true), false), out = new Float32Array(v.length);
  for (let i = 0; i < v.length; i++) out[i] = b[i] > 0 ? a[i] / b[i] : v[i];
  return out;
}

// ---------- CLI ----------
export function mapFile(id, map) {
  for (const ext of ["jpg", "png"]) { const p = path.join(DIR, `SB_Hero_${id}_HD_${map}.${ext}`); if (fs.existsSync(p)) return p; }
  return null;
}
async function main() {
  const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
  const flags = new Set(["--normal", "--strength", "--rays", "--ao-size", "--apart"]);
  const ids = argv.filter((a, i) => !a.startsWith("--") && !flags.has(argv[i - 1]));
  if (!ids.length) { console.log("usage: node bake-maps.mjs <id> [id...] [--normal auto|derive|keep] [--strength S] [--rays N] [--ao-size N] [--apart BONE,BONE] [--force]"); process.exit(1); }
  const mode = opt("--normal", "auto"), strength = +opt("--strength", NORMAL_STRENGTH), rays = +opt("--rays", AO_RAYS), aoSize = +opt("--ao-size", AO_SIZE);
  const force = argv.includes("--force");
  for (const id of ids) {
    const glb = path.join(DIR, `SB_Hero_${id}_HD.glb`);
    if (!fs.existsSync(glb)) { console.log(`${id}: no ${path.basename(glb)}`); process.exitCode = 1; continue; }
    const t0 = Date.now(), hero = await readHero(glb, opt("--apart", "").split(",").filter(Boolean)), notes = [];
    const aoPath = path.join(DIR, `SB_Hero_${id}_HD_ao.jpg`);
    if (force || !fs.existsSync(aoPath)) {
      const ao = bakeAo(hero, { size: aoSize, rays });
      fs.writeFileSync(aoPath, encodeJpegMarked(ao.img, 92));
      notes.push(`AO ${ao.img.width}px (baked at ${aoSize}) mean ${ao.mean.toFixed(2)} on ${(ao.coverage * 100).toFixed(0)}% of the atlas, ${(fs.statSync(aoPath).size / 1024).toFixed(0)} KB`);
    } else notes.push("AO kept (--force to re-bake)");
    const nPath = mapFile(id, "normal");
    if (mode === "derive" || (mode === "auto" && !nPath)) {
      const alb = mapFile(id, "albedo");
      if (!alb) notes.push("no albedo: normal map skipped");
      else {
        const nm = deriveNormal(hero, decodeImage(fs.readFileSync(alb)), { strength });
        const dst = path.join(DIR, `SB_Hero_${id}_HD_normal.jpg`);
        if (nPath && nPath !== dst) fs.rmSync(nPath);
        fs.writeFileSync(dst, encodeJpegMarked(nm.img, 88));
        notes.push(`normal derived from the albedo (mean tilt ${nm.meanTiltDeg.toFixed(1)} deg, strength ${strength}), ${(fs.statSync(dst).size / 1024).toFixed(0)} KB`);
      }
    } else notes.push(nPath ? "normal kept (baked)" : "no normal map (--normal keep)");
    console.log(`${id}: ${notes.join("; ")} [${((Date.now() - t0) / 1000).toFixed(1)} s, ${hero.idx.length / 3} triangles]`);
  }
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
