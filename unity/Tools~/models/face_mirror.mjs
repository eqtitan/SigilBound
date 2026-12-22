// Mirror the good half of a hero's face onto a bad UV island (regen-a Ambrose, 2026-12-19). TRELLIS can bake one side of
// a head into a second, low-detail chart: on Ambrose the left half of his face (his left, +x) came out washed pink with
// a smeared eye and brown hair, and the chart border read as a hard diagonal seam over the forehead in every real-build
// clip. That chart also had ~1/8 of the good side's texel density, so first give it room with uv_grow.mjs (L476), then
// repaint it here. Mesh and UVs are read only; only the albedo texels of the bad chart change:
//   every texel of a bad-island face is taken back to its bind-pose 3D point p, mirrored across x = CX, and given the
//   colour of the nearest point on the good faces (the head faces not in the bad island) that faces the same way (normal
//   within ~60 degrees: no inner shell or eyelid underside), the y offset counting WY times so the colour comes from the
//   same height. Where the mirror image has no good face within MAXD (near the midline the mirror of a bad point is bad
//   too) the nearest good point to p itself is used when |x - CX| <= MIDX, so the chart border continues the colour just
//   across it; elsewhere the texel is kept. Gutter texels within PAD px of a bad face that no face covers take the
//   nearest painted colour (no old colour bleeds in through mip filtering).
//   node face_mirror.mjs islands HERO.glb ALBEDO --box x0,x1,y0,y1,z0,z1 [--png OUT.png]   list the head's UV islands
//   node face_mirror.mjs fix HERO.glb ALBEDO_IN ALBEDO_OUT --box ... --bad ISL[,ISL] [--fade YLO,YHI] [--only BOX] [--cx 0]
//       [--maxd 0.015] [--midx 0.03] [--wy 3] [--pad 2] [--debug]   (ALBEDO .jpg or .png; --debug paints mirrored texels
//       green and midline-nearest texels blue)
// ISL ids come from the islands listing (sorted by face count, stable for a given GLB). Box is bind-pose metres (y up, the
// hero faces +Z). Check the result under the game's colour path (hue from the mip-2 blur, SigilCharacterPainted kEvenLod)
// and on the hero page close-up (real build), not only unlit.
// Ambrose (2026-12-19), after uv_grow: fix ... --box -0.16,0.16,1.6,1.9,-0.2,0.25 --bad 1 --fade 1.662,1.69
import fs from "node:fs";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";

const args = process.argv.slice(2), opt = (k, d) => (args.includes(k) ? args[args.indexOf(k) + 1] : d);
const [cmd, glb, src, dst] = args;
const box = opt("--box", "-1,1,-1,9,-1,1").split(",").map(Number);
const MIDX = +opt("--midx", 0.03), CX = +opt("--cx", 0), MAXD = +opt("--maxd", 0.015), PAD = +opt("--pad", 2);
// --fade YLO,YHI: only the part of the bad island above YLO changes, fully from YHI up (a linear blend between), for a
// chart that is bad only in its upper half (Ambrose: eye, forehead and hair bad, mouth and jaw fine on the same chart)
const FADE = opt("--fade", null)?.split(",").map(Number) || null;
// --only x0,x1,y0,y1,z0,z1: bad-island faces outside this box are left alone (Ambrose: his collar shares the face chart)
const ONLY = opt("--only", null)?.split(",").map(Number) || null;
const fadeW = (y) => (FADE ? Math.max(0, Math.min(1, (y - FADE[0]) / (FADE[1] - FADE[0]))) : 1);

const h = loadAll(glb), P = skin(h, null, 0).pos, I = h.I, UV = h.UV;
const img = src.endsWith(".png") ? (({ width, height, data }) => ({ width, height, data }))(PNG.sync.read(fs.readFileSync(src)))
  : jpeg.decode(fs.readFileSync(src), { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 });
const { width: W, height: H, data } = img;
const orig = Uint8Array.from(data);

// head faces: main primitive (the textured one), centroid inside the box
const cen = (t, c) => (P[I[3 * t] * 3 + c] + P[I[3 * t + 1] * 3 + c] + P[I[3 * t + 2] * 3 + c]) / 3;
const head = [];
for (let t = 0; t < h.mainTris; t++) {
  const x = cen(t, 0), y = cen(t, 1), z = cen(t, 2);
  if (x >= box[0] && x <= box[1] && y >= box[2] && y <= box[3] && z >= box[4] && z <= box[5]) head.push(t);
}
// UV islands: faces sharing a vertex index share its UV (vertices are split at UV seams)
const par = new Map(), find = (a) => { while (par.get(a) !== a) { par.set(a, par.get(par.get(a))); a = par.get(a); } return a; };
for (const t of head) for (let k = 0; k < 3; k++) if (!par.has(I[3 * t + k])) par.set(I[3 * t + k], I[3 * t + k]);
for (const t of head) { const r = find(I[3 * t]); for (let k = 1; k < 3; k++) { const s = find(I[3 * t + k]); if (s !== r) par.set(s, r); } }
const groups = new Map();
for (const t of head) { const r = find(I[3 * t]); (groups.get(r) || groups.set(r, []).get(r)).push(t); }
const islands = [...groups.values()].sort((a, b) => b.length - a.length || a[0] - b[0]);
const islandOf = new Map(); islands.forEach((fs_, i) => fs_.forEach((t) => islandOf.set(t, i)));

const tx = (t, k) => UV[2 * I[3 * t + k]] * W, ty = (t, k) => UV[2 * I[3 * t + k] + 1] * H;
// calls cb(texelIndex, l0, l1, l2) for texel centres inside face t's UV footprint (grow > 0: within grow px, no bary)
function texels(t, grow, cb) {
  const xs = [0, 1, 2].map((k) => tx(t, k)), ys = [0, 1, 2].map((k) => ty(t, k));
  const x0 = Math.max(0, Math.floor(Math.min(...xs) - grow)), x1 = Math.min(W - 1, Math.ceil(Math.max(...xs) + grow));
  const y0 = Math.max(0, Math.floor(Math.min(...ys) - grow)), y1 = Math.min(H - 1, Math.ceil(Math.max(...ys) + grow));
  const d = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2]);
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5;
    if (grow > 0) {
      let m = 1e9;
      for (const [p, q] of [[0, 1], [1, 2], [2, 0]]) {
        const ex = xs[q] - xs[p], ey = ys[q] - ys[p], l2 = ex * ex + ey * ey || 1e-12;
        const s = Math.max(0, Math.min(1, ((px - xs[p]) * ex + (py - ys[p]) * ey) / l2));
        m = Math.min(m, Math.hypot(px - xs[p] - s * ex, py - ys[p] - s * ey));
      }
      if (m <= grow) cb(y * W + x, -1, -1, -1);
      continue;
    }
    if (Math.abs(d) < 1e-9) continue;
    const l0 = ((ys[1] - ys[2]) * (px - xs[2]) + (xs[2] - xs[1]) * (py - ys[2])) / d;
    const l1 = ((ys[2] - ys[0]) * (px - xs[2]) + (xs[0] - xs[2]) * (py - ys[2])) / d, l2 = 1 - l0 - l1;
    if (l0 >= 0 && l1 >= 0 && l2 >= 0) cb(y * W + x, l0, l1, l2);
  }
}

if (cmd === "islands") {
  islands.forEach((f, i) => {
    const m = [0, 1, 2].map((c) => f.reduce((s, t) => s + cen(t, c), 0) / f.length);
    let us = 0, vs = 0; for (const t of f) { us += (tx(t, 0) + tx(t, 1) + tx(t, 2)) / 3; vs += (ty(t, 0) + ty(t, 1) + ty(t, 2)) / 3; }
    console.log(`island ${i}: ${f.length} faces, 3D centre ${m.map((v) => v.toFixed(3)).join(",")}, atlas px ${(us / f.length).toFixed(0)},${(vs / f.length).toFixed(0)}`);
  });
  const out = opt("--png", null);
  if (out) {   // the atlas with each island tinted (island i: hue i*67)
    const rgb = Buffer.from(orig);
    islands.forEach((f, i) => { const hue = (i * 67) % 360, c = [0, 120, 240].map((o) => 128 + 127 * Math.cos((hue - o) * Math.PI / 180));
      for (const t of f) texels(t, 0, (o) => { for (let k = 0; k < 3; k++) rgb[4 * o + k] = (rgb[4 * o + k] + c[k]) >> 1; }); });
    const png = new PNG({ width: W, height: H }); png.data = rgb; fs.writeFileSync(out, PNG.sync.write(png));
  }
  process.exit(0);
}
if (cmd !== "fix") { console.log("node face_mirror.mjs islands|fix ... (see the header)"); process.exit(1); }

const bad = new Set(opt("--bad", "").split(",").filter(Boolean).map(Number));
const inOnly = (t) => !ONLY || [0, 1, 2].every((c) => cen(t, c) >= ONLY[2 * c] && cen(t, c) <= ONLY[2 * c + 1]);
const badFaces = islands.filter((_, i) => bad.has(i)).flat().filter(inOnly), goodFaces = head.filter((t) => !bad.has(islandOf.get(t)));
// grid over good faces for nearest-point queries
const CELL = 0.02, grid = new Map(), cell = (v) => Math.floor(v / CELL);
for (const t of goodFaces) {
  const lo = [0, 1, 2].map((c) => cell(Math.min(P[I[3 * t] * 3 + c], P[I[3 * t + 1] * 3 + c], P[I[3 * t + 2] * 3 + c])));
  const hi = [0, 1, 2].map((c) => cell(Math.max(P[I[3 * t] * 3 + c], P[I[3 * t + 1] * 3 + c], P[I[3 * t + 2] * 3 + c])));
  for (let a = lo[0]; a <= hi[0]; a++) for (let b = lo[1]; b <= hi[1]; b++) for (let c = lo[2]; c <= hi[2]; c++) {
    const k = `${a},${b},${c}`; (grid.get(k) || grid.set(k, []).get(k)).push(t);
  }
}
const vtx = (v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]];
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
// closest point on triangle abc to p (Ericson, Real-Time Collision Detection 5.1.5): barycentric weights
function closest(p, a, b, c) {
  const ab = sub(b, a), ac = sub(c, a), ap = sub(p, a), d1 = dot(ab, ap), d2 = dot(ac, ap);
  if (d1 <= 0 && d2 <= 0) return [1, 0, 0];
  const bp = sub(p, b), d3 = dot(ab, bp), d4 = dot(ac, bp);
  if (d3 >= 0 && d4 <= d3) return [0, 1, 0];
  const vc = d1 * d4 - d3 * d2;
  if (vc <= 0 && d1 >= 0 && d3 <= 0) { const v = d1 / (d1 - d3); return [1 - v, v, 0]; }
  const cp = sub(p, c), d5 = dot(ab, cp), d6 = dot(ac, cp);
  if (d6 >= 0 && d5 <= d6) return [0, 0, 1];
  const vb = d5 * d2 - d1 * d6;
  if (vb <= 0 && d2 >= 0 && d6 <= 0) { const w = d2 / (d2 - d6); return [1 - w, 0, w]; }
  const va = d3 * d6 - d5 * d4;
  if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { const w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); return [0, 1 - w, w]; }
  const den = 1 / (va + vb + vc), v = vb * den, w = vc * den; return [1 - v - w, v, w];
}
const fnorm = (t) => { const A = vtx(I[3 * t]), e1 = sub(vtx(I[3 * t + 1]), A), e2 = sub(vtx(I[3 * t + 2]), A);
  const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], l = Math.hypot(...n) || 1; return n.map((x) => x / l); };
// the y offset counts WY times (--wy, default 3): a texel takes its colour from the same height (a forehead texel by the
// midline from the forehead beside it, not from the darker brow pinch a little lower that is nearer in 3D)
const WY = +opt("--wy", 3);
// nearest good face point to p whose face normal is within ~60 degrees of n (no inner shell, eyelid underside or hair cap
// lining is taken for the outside skin)
function nearest(p, reach, n) {   // { t, bary, d } over good faces within reach cells
  let best = null; const c0 = p.map(cell);
  for (let a = -reach; a <= reach; a++) for (let b = -reach; b <= reach; b++) for (let c = -reach; c <= reach; c++) {
    for (const t of grid.get(`${c0[0] + a},${c0[1] + b},${c0[2] + c}`) || []) {
      if (n && dot(fnorm(t), n) < 0.5) continue;
      const A = vtx(I[3 * t]), B = vtx(I[3 * t + 1]), C = vtx(I[3 * t + 2]), w = closest(p, A, B, C);
      const q = [0, 1, 2].map((k) => w[0] * A[k] + w[1] * B[k] + w[2] * C[k]), e = sub(p, q), d = Math.hypot(e[0], WY * e[1], e[2]);
      if (!best || d < best.d) best = { t, w, d };
    }
  }
  return best;
}
function sample(u, v) {   // bilinear on the ORIGINAL albedo, texel centres at +0.5
  const x = u * W - 0.5, y = v * H - 0.5, x0 = Math.max(0, Math.min(W - 1, Math.floor(x))), y0 = Math.max(0, Math.min(H - 1, Math.floor(y)));
  const x1 = Math.min(W - 1, x0 + 1), y1 = Math.min(H - 1, y0 + 1), fx = Math.min(1, Math.max(0, x - x0)), fy = Math.min(1, Math.max(0, y - y0));
  const o = [];
  for (let k = 0; k < 3; k++) {
    const g = (xx, yy) => orig[4 * (yy * W + xx) + k];
    o.push((g(x0, y0) * (1 - fx) + g(x1, y0) * fx) * (1 - fy) + (g(x0, y1) * (1 - fx) + g(x1, y1) * fx) * fy);
  }
  return o;
}
// texels covered by any face of the whole mesh (gutter fill must never touch them)
const used = new Uint8Array(W * H);
for (let t = 0; t < h.mainTris; t++) texels(t, 0, (o) => { used[o] = 1; });
const DEBUG = args.includes("--debug");   // --debug: mirrored texels green, midline nearest blue
let nMir = 0, nNear = 0, nMiss = 0, nPad = 0; const painted = new Uint8Array(W * H);
for (const t of badFaces) {
  const A = vtx(I[3 * t]), B = vtx(I[3 * t + 1]), C = vtx(I[3 * t + 2]), N = fnorm(t);
  const fill = (o, l0, l1, l2) => {
    const p = [0, 1, 2].map((k) => l0 * A[k] + l1 * B[k] + l2 * C[k]), w = fadeW(p[1]);
    if (w <= 0) return null;
    let hit = nearest([2 * CX - p[0], p[1], p[2]], 1, [-N[0], N[1], N[2]]), mirrored = !!hit && hit.d <= MAXD;
    if (mirrored) nMir++;
    else if (Math.abs(p[0] - CX) <= MIDX) { hit = nearest(p, 2, N); if (hit) nNear++; else { nMiss++; return null; } }
    else { nMiss++; return null; }   // no mirror image and away from the midline: keep the texel
    const u = hit.w[0] * UV[2 * I[3 * hit.t]] + hit.w[1] * UV[2 * I[3 * hit.t + 1]] + hit.w[2] * UV[2 * I[3 * hit.t + 2]];
    const v = hit.w[0] * UV[2 * I[3 * hit.t] + 1] + hit.w[1] * UV[2 * I[3 * hit.t + 1] + 1] + hit.w[2] * UV[2 * I[3 * hit.t + 2] + 1];
    if (DEBUG) return mirrored ? [0, 255, 0] : [0, 0, 255];
    return sample(u, v).map((c, k) => w * c + (1 - w) * orig[4 * o + k]);
  };
  texels(t, 0, (o, l0, l1, l2) => { const c = fill(o, l0, l1, l2); if (!c) return; for (let k = 0; k < 3; k++) data[4 * o + k] = Math.round(c[k]); painted[o] = 1; });
}
// gutter round the bad faces: nearest painted texel's colour (small search)
for (const t of badFaces) texels(t, PAD, (o) => {
  if (used[o] || painted[o] === 2) return;
  const x = o % W, y = (o / W) | 0; let best = -1, bd = 1e9;
  for (let dy = -PAD - 1; dy <= PAD + 1; dy++) for (let dx = -PAD - 1; dx <= PAD + 1; dx++) {
    const xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
    const q = yy * W + xx; if (painted[q] === 1 && dx * dx + dy * dy < bd) { bd = dx * dx + dy * dy; best = q; }
  }
  if (best < 0) return;
  for (let k = 0; k < 3; k++) data[4 * o + k] = data[4 * best + k];
  painted[o] = 2; nPad++;
});
if (dst.endsWith(".png")) { const png = new PNG({ width: W, height: H }); png.data = Buffer.from(data); fs.writeFileSync(dst, PNG.sync.write(png)); }
else fs.writeFileSync(dst, jpeg.encode({ width: W, height: H, data: Buffer.from(data) }, 95).data);
console.log(`face mirror: ${badFaces.length} bad faces (islands ${[...bad].join(",")}), ${goodFaces.length} good; texels mirrored ${nMir}, nearest ${nNear}, missed ${nMiss}, gutter ${nPad} -> ${dst}`);
