// Give low-detail parts of a hero more texture space without touching its mesh: the UV charts that hold the named
// bones' faces are scaled to a target texel density (each chart on its own, so they come out even) and shelf-packed into
// the atlas's free space; every map (albedo, normal, AO, glow, mat) is copied triangle by triangle from the old place to
// the new one, so all maps stay aligned and the look is unchanged (no new detail: paint it after, project_paint.mjs).
// Positions, normals, skin, morph targets and vertex order stay, so tear lines, face rig and chains still fit.
// Charts: triangles joined by shared vertex indices, or by corners with the same position and UV (soups). A chart moves when any of its
// triangles has all three corners' dominant bones matching --bones (prefixes, comma-separated).
//   node uv_regrow.mjs HERO OUT_DIR --bones sb_2 [--below TEXELS_PER_CM] [--density auto|TEXELS_PER_CM] [--pad 3] [--smooth N]
//     --box x0,x1,y0,y1,z0,z1   also move every chart with a face centred in that bind-pose box (metres)
//     --below D   also move every chart under D texels/cm (measured at the albedo's size): low-detail parts on body bones
// Writes OUT_DIR/SB_Hero_<id>_HD.glb and every SB_Hero_<id>_HD_<map> beside it; copy them into heroes_hd when reviewed.
// Then: compress-textures rule (albedo q82, normal 768 q88, sb-tex-v1), prepare-models, tests.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const vals = new Set(["--bones", "--density", "--pad", "--smooth", "--below", "--box"].map((k) => opt(k)).filter(Boolean));
const [hero, outDir] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
const prefixes = opt("--bones", "sb_2").split(","), pad = +opt("--pad", 3);
const dir = path.join(HERE, "heroes_hd"), src = path.join(dir, `SB_Hero_${hero}_HD.glb`);
fs.mkdirSync(outDir, { recursive: true });

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const get = (sem, n) => { const a = prim.getAttribute(sem), cnt = a.getCount(), out = new Float64Array(cnt * n), el = new Array(n).fill(0); for (let i = 0; i < cnt; i++) { a.getElement(i, el); out.set(el, i * n); } return out; };
const P = get("POSITION", 3), UV = get("TEXCOORD_0", 2), J = get("JOINTS_0", 4), W = get("WEIGHTS_0", 4);
const I = Uint32Array.from(prim.getIndices().getArray()), nv = P.length / 3, nt = I.length / 3;
const skin = doc.getRoot().listSkins()[0], joints = skin.listJoints().map((n) => n.getName());
const boneOf = (v) => { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (W[v * 4 + k] > bw) { bw = W[v * 4 + k]; bj = J[v * 4 + k]; } return joints[bj] || ""; };
const hit = (v) => prefixes.some((p) => boneOf(v).startsWith(p));

// charts
const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < nt; t++) { const a = find(I[t * 3]), b = find(I[t * 3 + 1]); par[b] = a; const c = find(I[t * 3 + 2]); par[c] = find(a); }
// image-to-3D GLBs are triangle soups (every triangle has its own corners): corners with the same position AND the
// same UV belong to one texture chart (prepare-models welds exactly those, weld-hd.mjs), so join them too
// (a flat one-texel triangle never joins that way: its corners all sit on one texel, so it would ride along unchanged)
const flatOnly = new Uint8Array(nv).fill(1);
for (let t = 0; t < nt; t++) { const [a, b, c] = [I[t * 3], I[t * 3 + 1], I[t * 3 + 2]], d = (p, q) => Math.abs(UV[p * 2] - UV[q * 2]) + Math.abs(UV[p * 2 + 1] - UV[q * 2 + 1]); if (!(d(a, b) < 1e-6 && d(b, c) < 1e-6)) { flatOnly[a] = flatOnly[b] = flatOnly[c] = 0; } }
{ const key = new Map(); for (let v = 0; v < nv; v++) { const k = (flatOnly[v] ? "f" : "") + `${P[v * 3]},${P[v * 3 + 1]},${P[v * 3 + 2]},${UV[v * 2]},${UV[v * 2 + 1]}`; if (key.has(k)) { const a = find(key.get(k)), b = find(v); if (a !== b) par[b] = a; } else key.set(k, v); } }
const charts = new Map();
for (let t = 0; t < nt; t++) { const r = find(I[t * 3]); if (!charts.has(r)) charts.set(r, { tris: [], sel: false }); const c = charts.get(r); c.tris.push(t); if (hit(I[t * 3]) && hit(I[t * 3 + 1]) && hit(I[t * 3 + 2])) c.sel = true; }
const below = +opt("--below", 0);
const ALB_W = (() => { const f = fs.readdirSync(dir).find((n) => n.startsWith(`SB_Hero_${hero}_HD_albedo.`)), b = fs.readFileSync(path.join(dir, f)); return f.endsWith(".png") ? PNG.sync.read(b).width : jpeg.decode(b, { useTArray: true, maxMemoryUsageInMB: 2048 }).width; })();
for (const c of charts.values()) if (!c.sel && below > 0) {   // --below D: also every chart under D texels/cm
  let ua = 0, wa = 0;
  for (const t of c.tris) { const [a, b, d] = [0, 1, 2].map((k) => [UV[I[t * 3 + k] * 2], UV[I[t * 3 + k] * 2 + 1]]); ua += Math.abs((b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])) / 2;
    const A = I[t * 3], B = I[t * 3 + 1], C = I[t * 3 + 2], e1 = [0, 1, 2].map((k) => P[B * 3 + k] - P[A * 3 + k]), e2 = [0, 1, 2].map((k) => P[C * 3 + k] - P[A * 3 + k]);
    wa += Math.hypot(e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]) / 2; }
  if (wa > 1e-14 && (ua <= 1e-10 || Math.sqrt(ua / wa) * ALB_W / 100 < below)) c.sel = true;   // one-texel (flat) charts count as 0   // density in texels/cm at the albedo's size
}
// --box x0,x1,y0,y1,z0,z1: also every chart with a triangle centred in that bind-pose box (a blocky painted area)
const box = opt("--box", null) ? opt("--box").split(",").map(Number) : null;
if (box) for (const c of charts.values()) if (!c.sel) for (const t of c.tris) { const m = [0, 1, 2].map((k) => (P[I[t * 3] * 3 + k] + P[I[t * 3 + 1] * 3 + k] + P[I[t * 3 + 2] * 3 + k]) / 3); if (m[0] >= box[0] && m[0] <= box[1] && m[1] >= box[2] && m[1] <= box[3] && m[2] >= box[4] && m[2] <= box[5]) { c.sel = true; break; } }
let moving = [...charts.values()].filter((c) => c.sel);
// a flat (one-texel) chart can wrap round a curved part: split it into near-flat pieces (region growing over shared
// positions, normals within 40 degrees of the piece's first face) so each lays out on its own plane without folding
{
  const fnorm = (t) => { const A = I[t * 3], B = I[t * 3 + 1], C = I[t * 3 + 2], e1 = [0, 1, 2].map((k) => P[B * 3 + k] - P[A * 3 + k]), e2 = [0, 1, 2].map((k) => P[C * 3 + k] - P[A * 3 + k]); const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], l = Math.hypot(...n) || 1; return n.map((x) => x / l); };
  const pk = (v) => `${P[v * 3]},${P[v * 3 + 1]},${P[v * 3 + 2]}`, out = [];
  for (const c of moving) {
    let ua = 0; for (const t of c.tris) { const [a, b, d] = [0, 1, 2].map((k) => [UV[I[t * 3 + k] * 2], UV[I[t * 3 + k] * 2 + 1]]); ua += Math.abs((b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])) / 2; }
    if (ua > 1e-9 || c.tris.length < 3) { out.push(c); continue; }
    const byPos = new Map(), byIdx = new Map(); for (const t of c.tris) for (let k = 0; k < 3; k++) { const key = pk(I[t * 3 + k]); if (!byPos.has(key)) byPos.set(key, []); byPos.get(key).push(t); const v = I[t * 3 + k]; if (!byIdx.has(v)) byIdx.set(v, []); byIdx.get(v).push(t); }
    const left = new Set(c.tris);
    while (left.size) {
      const seed = left.values().next().value, n0 = fnorm(seed), piece = [seed], q = [seed]; left.delete(seed);
      while (q.length) { const t = q.pop();
        // triangles sharing a vertex index must stay together (one vertex, one UV)
        for (let k = 0; k < 3; k++) for (const u of byIdx.get(I[t * 3 + k])) if (left.has(u)) { left.delete(u); piece.push(u); q.push(u); }
        for (let k = 0; k < 3; k++) for (const u of byPos.get(pk(I[t * 3 + k]))) { if (!left.has(u)) continue; const n = fnorm(u); if (n[0] * n0[0] + n[1] * n0[1] + n[2] * n0[2] < Math.cos(40 * Math.PI / 180)) continue; left.delete(u); piece.push(u); q.push(u); } }
      out.push({ tris: piece, sel: true });
    }
  }
  moving = out;
}
const tri2D = (t, k) => [UV[I[t * 3 + k] * 2], UV[I[t * 3 + k] * 2 + 1]];
for (const c of moving) {
  let mn = [9, 9], mx = [-9, -9], ua = 0, wa = 0; const vs = new Set();
  for (const t of c.tris) {
    const [a, b, d] = [0, 1, 2].map((k) => tri2D(t, k)); ua += Math.abs((b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])) / 2;
    const A = I[t * 3], B = I[t * 3 + 1], C = I[t * 3 + 2], e1 = [0, 1, 2].map((k) => P[B * 3 + k] - P[A * 3 + k]), e2 = [0, 1, 2].map((k) => P[C * 3 + k] - P[A * 3 + k]);
    wa += Math.hypot(e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]) / 2;
    for (let k = 0; k < 3; k++) { const v = I[t * 3 + k]; vs.add(v); for (let q = 0; q < 2; q++) { mn[q] = Math.min(mn[q], UV[v * 2 + q]); mx[q] = Math.max(mx[q], UV[v * 2 + q]); } }
  }
  c.src = UV;   // the UVs the chart is laid out from
  if (ua < 1e-9 && wa > 1e-14) {
    // a flat (one-texel) chart has no layout to scale: lay it out by projecting its faces onto their mean plane
    let n = [0, 0, 0];
    for (const t of c.tris) { const A = I[t * 3], B = I[t * 3 + 1], C = I[t * 3 + 2], e1 = [0, 1, 2].map((k) => P[B * 3 + k] - P[A * 3 + k]), e2 = [0, 1, 2].map((k) => P[C * 3 + k] - P[A * 3 + k]); n[0] += e1[1] * e2[2] - e1[2] * e2[1]; n[1] += e1[2] * e2[0] - e1[0] * e2[2]; n[2] += e1[0] * e2[1] - e1[1] * e2[0]; }
    const nl = Math.hypot(...n) || 1; n = n.map((x) => x / nl);
    const a0 = Math.abs(n[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0], bu = [n[1] * a0[2] - n[2] * a0[1], n[2] * a0[0] - n[0] * a0[2], n[0] * a0[1] - n[1] * a0[0]], bl = Math.hypot(...bu); const U1 = bu.map((x) => x / bl), V1 = [n[1] * U1[2] - n[2] * U1[1], n[2] * U1[0] - n[0] * U1[2], n[0] * U1[1] - n[1] * U1[0]];
    const T = new Map(); for (const v of vs) T.set(v, [P[v * 3] * U1[0] + P[v * 3 + 1] * U1[1] + P[v * 3 + 2] * U1[2], P[v * 3] * V1[0] + P[v * 3 + 1] * V1[1] + P[v * 3 + 2] * V1[2]]);
    mn = [9e9, 9e9]; mx = [-9e9, -9e9]; for (const p of T.values()) for (let q = 0; q < 2; q++) { mn[q] = Math.min(mn[q], p[q]); mx[q] = Math.max(mx[q], p[q]); }
    ua = wa;   // metres on both sides: the density formula then gives the plane's own scale
    c.planar = T;
  }
  Object.assign(c, { mn, mx, ua, wa, vs: [...vs] });
}

// maps (all at their own resolution); the albedo's size is the packing grid
const maps = fs.readdirSync(dir).filter((f) => f.startsWith(`SB_Hero_${hero}_HD_`) && /\.(jpg|png)$/.test(f));
const readImg = (f) => { const b = fs.readFileSync(path.join(dir, f)); if (f.endsWith(".png")) { const im = PNG.sync.read(b); return { w: im.width, h: im.height, d: im.data, png: true }; } const im = jpeg.decode(b, { useTArray: true, maxMemoryUsageInMB: 2048 }); return { w: im.width, h: im.height, d: im.data, png: false }; };
const albF = maps.find((f) => f.includes("_albedo.")), R = readImg(albF).w;

// occupancy of everything that stays, dilated by pad
const occ = new Uint8Array(R * R), movingT = new Set(moving.flatMap((c) => c.tris));
const rasterTri = (pts, cb) => {
  const [a, b, c] = pts, x0 = Math.floor(Math.min(a[0], b[0], c[0])) - 1, x1 = Math.ceil(Math.max(a[0], b[0], c[0])) + 1, y0 = Math.floor(Math.min(a[1], b[1], c[1])) - 1, y1 = Math.ceil(Math.max(a[1], b[1], c[1])) + 1;
  const den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]);
  if (Math.abs(den) < 1e-6) { const x = Math.floor((a[0] + b[0] + c[0]) / 3), y = Math.floor((a[1] + b[1] + c[1]) / 3); for (let yy = y - 1; yy <= y + 1; yy++) for (let xx = x - 1; xx <= x + 1; xx++) cb(xx, yy, 1 / 3, 1 / 3, 1 / 3, true); return; }
  const m = 1.6 / Math.sqrt(Math.abs(den));
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5, l1 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den, l2 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den, l3 = 1 - l1 - l2;
    if (l1 < -m || l2 < -m || l3 < -m) continue;
    cb(x, y, l1, l2, l3, l1 >= 0 && l2 >= 0 && l3 >= 0);
  }
};
for (let t = 0; t < nt; t++) { if (movingT.has(t)) continue; rasterTri([0, 1, 2].map((k) => { const p = tri2D(t, k); return [p[0] * R, p[1] * R]; }), (x, y) => { for (let dy = -pad; dy <= pad; dy++) for (let dx = -pad; dx <= pad; dx++) { const X = x + dx, Y = y + dy; if (X >= 0 && Y >= 0 && X < R && Y < R) occ[Y * R + X] = 1; } }); }
const free0 = occ.reduce((s, v) => s + (v ? 0 : 1), 0);
console.log(`${hero}: ${moving.length} charts (${movingT.size} triangles) move; atlas ${R}px, ${(100 * free0 / (R * R)).toFixed(1)}% free after removing them`);

// integral image for O(1) rectangle-free tests
function pack(d) {
  const o = Uint8Array.from(occ), place = [];
  const sorted = moving.map((c) => { const s = d * 100 * Math.sqrt(c.wa / Math.max(c.ua, 1e-12)) / R; return { c, s, w: Math.ceil((c.mx[0] - c.mn[0]) * s * R) + 2 * pad + 1, h: Math.ceil((c.mx[1] - c.mn[1]) * s * R) + 2 * pad + 1 }; }).sort((a, b) => b.h - a.h || b.w - a.w);
  const free = (x, y, w, h) => { if (x + w > R || y + h > R) return false; for (let yy = y; yy < y + h; yy++) { const row = yy * R; for (let xx = x; xx < x + w; xx++) if (o[row + xx]) return false; } return true; };
  let cx = 0, cy = 0, shelf = 0;
  for (const it of sorted) {
    let placed = false;
    while (cy < R) {
      if (shelf === 0) shelf = it.h;
      if (cx + it.w > R) { cx = 0; cy += shelf; shelf = it.h; continue; }
      if (cy + it.h > R) break;
      if (free(cx, cy, it.w, it.h)) { place.push({ ...it, x: cx, y: cy }); for (let yy = cy; yy < cy + it.h; yy++) o.fill(1, yy * R + cx, yy * R + cx + it.w); cx += it.w; placed = true; break; }
      cx += 2;
    }
    if (!placed) return null;
  }
  return place;
}
let d = opt("--density", "auto"), place = null;
if (d === "auto") { let lo = 0.5, hi = 12; for (let k = 0; k < 14; k++) { const mid = (lo + hi) / 2, p = pack(mid); if (p) { lo = mid; place = p; } else hi = mid; } d = lo; }
else { d = +d; place = pack(d); if (!place) { console.error("does not fit at", d); process.exit(1); } }
const oldD = moving.reduce((s, c) => s + Math.sqrt(c.ua / c.wa) * R / 100 * c.wa, 0) / moving.reduce((s, c) => s + c.wa, 0);
console.log(`density ${oldD.toFixed(2)} -> ${d.toFixed(2)} texels/cm (x${(d / oldD).toFixed(2)})`);

// new UVs (charts never share vertices with one another)
const NUV = Float64Array.from(UV);
for (const p of place) for (const v of p.c.vs) { const o = p.c.planar ? p.c.planar.get(v) : [UV[v * 2], UV[v * 2 + 1]]; NUV[v * 2] = (p.x + pad + 0.5) / R + (o[0] - p.c.mn[0]) * p.s; NUV[v * 2 + 1] = (p.y + pad + 0.5) / R + (o[1] - p.c.mn[1]) * p.s; }

// --smooth N: the moved charts' old texels are often only 1-2 per chart (blocks, gutter grey), so copying keeps the
// blocks. Instead give them a clean base: per welded vertex the median of the colours its triangles show, smoothed N
// times over the surface (3D neighbours), interpolated over each new triangle; normals flat, AO the same way, glow copied.
const smoothN = +opt("--smooth", 0);
let vcol = null;
if (smoothN > 0) {
  const key = new Map(), rep = new Int32Array(nv);
  for (let v = 0; v < nv; v++) { const k = `${Math.round(P[v * 3] * 1e4)},${Math.round(P[v * 3 + 1] * 1e4)},${Math.round(P[v * 3 + 2] * 1e4)}`; if (!key.has(k)) key.set(k, v); rep[v] = key.get(k); }
  vcol = {};
  for (const f of maps.filter((f) => /_(albedo|ao)./.test(f))) {
    const im = readImg(f), w = im.w, h = im.h, samples = new Map(), nb = new Map();
    for (const t of movingT) {
      const vs = [I[t * 3], I[t * 3 + 1], I[t * 3 + 2]];
      for (const [b1, b2, b3] of [[0.6, 0.2, 0.2], [0.2, 0.6, 0.2], [0.2, 0.2, 0.6], [1 / 3, 1 / 3, 1 / 3]]) {
        const u = b1 * UV[vs[0] * 2] + b2 * UV[vs[1] * 2] + b3 * UV[vs[2] * 2], v = b1 * UV[vs[0] * 2 + 1] + b2 * UV[vs[1] * 2 + 1] + b3 * UV[vs[2] * 2 + 1];
        const x = Math.min(w - 1, Math.max(0, Math.floor(u * w))), y = Math.min(h - 1, Math.max(0, Math.floor(v * h))), q = (y * w + x) * 4, c = [im.d[q], im.d[q + 1], im.d[q + 2]];
        for (const vv of vs) { const r = rep[vv]; if (!samples.has(r)) samples.set(r, []); samples.get(r).push(c); }
      }
      for (let k = 0; k < 3; k++) { const a = rep[vs[k]], b = rep[vs[(k + 1) % 3]]; if (!nb.has(a)) nb.set(a, new Set()); if (!nb.has(b)) nb.set(b, new Set()); nb.get(a).add(b); nb.get(b).add(a); }
    }
    let col = new Map();
    for (const [r, cs] of samples) { const m = [0, 1, 2].map((k) => { const a = cs.map((c) => c[k]).sort((x, y) => x - y); return a[a.length >> 1]; }); col.set(r, m); }
    for (let it = 0; it < smoothN; it++) { const nx = new Map(); for (const [r, c] of col) { let s0 = c.map((x) => x * 2), n = 2; for (const o of nb.get(r) || []) { const oc = col.get(o); if (oc) { for (let k = 0; k < 3; k++) s0[k] += oc[k]; n++; } } nx.set(r, s0.map((x) => x / n)); } col = nx; }
    let miss = 0; for (const t of movingT) for (let k = 0; k < 3; k++) if (!col.has(rep[I[t * 3 + k]])) miss++; console.log("smooth", f, "vertices without colour", miss);
    vcol[f] = (v) => col.get(rep[v]) || [128, 128, 128];
  }
}

// copy every map triangle by triangle: new place sampled from the old place (bilinear, in the original copy)
for (const f of maps) {
  const im = readImg(f), w = im.w, h = im.h, src0 = Uint8ClampedArray.from(im.d), out = im.d;
  const samp = (u, v, k) => { const x = u * w - 0.5, y = v * h - 0.5, x0 = Math.floor(x), y0 = Math.floor(y), fx = x - x0, fy = y - y0; const at = (xx, yy) => src0[(((yy % h) + h) % h * w + ((xx % w) + w) % w) * 4 + k]; return (at(x0, y0) * (1 - fx) + at(x0 + 1, y0) * fx) * (1 - fy) + (at(x0, y0 + 1) * (1 - fx) + at(x0 + 1, y0 + 1) * fx) * fy; };
  for (const t of movingT) {
    const vs = [I[t * 3], I[t * 3 + 1], I[t * 3 + 2]];
    rasterTri(vs.map((v) => [NUV[v * 2] * w, NUV[v * 2 + 1] * h]), (x, y, l1, l2, l3) => {
      if (x < 0 || y < 0 || x >= w || y >= h) return;
      const a = Math.max(0, l1), b = Math.max(0, l2), c = Math.max(0, l3), s = a + b + c;
      const u = (a * UV[vs[0] * 2] + b * UV[vs[1] * 2] + c * UV[vs[2] * 2]) / s, v = (a * UV[vs[0] * 2 + 1] + b * UV[vs[1] * 2 + 1] + c * UV[vs[2] * 2 + 1]) / s;
      const q = (y * w + x) * 4;
      if (smoothN > 0 && vcol[f]) { const cA = vcol[f](vs[0]), cB = vcol[f](vs[1]), cC = vcol[f](vs[2]); for (let k = 0; k < 3; k++) out[q + k] = (a * cA[k] + b * cB[k] + c * cC[k]) / s; out[q + 3] = 255; }
      else if (smoothN > 0 && /_normal./.test(f)) { out[q] = 128; out[q + 1] = 128; out[q + 2] = 255; out[q + 3] = 255; }
      else for (let k = 0; k < 4; k++) out[q + k] = samp(u, v, k);
    });
  }
  const dst = path.join(outDir, f);
  if (im.png) { const p = new PNG({ width: w, height: h }); p.data = Buffer.from(out); fs.writeFileSync(dst, PNG.sync.write(p)); }
  else fs.writeFileSync(dst, jpeg.encode({ data: out, width: w, height: h }, 95).data);
  console.log("map", f, w);
}

// write the GLB with the new TEXCOORD_0 (same accessor type: normalized unsigned short)
const uvAcc = prim.getAttribute("TEXCOORD_0"), q = new Uint16Array(nv * 2);
for (let i = 0; i < nv * 2; i++) q[i] = Math.max(0, Math.min(65535, Math.round(NUV[i] * 65535)));
uvAcc.setArray(q).setNormalized(true);
await io.write(path.join(outDir, `SB_Hero_${hero}_HD.glb`), doc);
console.log("wrote", outDir);
