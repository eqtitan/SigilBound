// P0 seam check (docs/sigilbound/art/HERO_PIPELINE.md): does a hero show a seam the player can see?
// Owner, 2026-12-05: patching the see-through heroes "left seams", so regenerated heroes must be solid AND seamless.
// solid_check finds what you can see THROUGH; this tool finds the LINES and SLABS a fix leaves on the surface.
// It poses the hero (first clip-check clip, the idle, at 30%), renders it the game's way (back faces culled, L035)
// from the game's cameras and measures what the player actually sees. Line metrics are on-screen pixels per
// silhouette size (100 * px / sqrt(silhouette px), so they do not change with --size); area metrics are % of the
// silhouette; every metric is the WORST view.
//   patch  GATED. Patch seams: an edge between new geometry (--before: the faces solid_fill or P0 appended; without
//          --before, flat one-texel faces) and the old textured skin, where the patch colour is >= 14 dE (CIE76) from
//          the skin 7 texels in. That is the seam the owner saw.
//   open   GATED. Cracks: open boundary edges on screen right next to a see-through pixel (a gap you see through). Hems
//          against the background and a single-layer sheet with reverse copies do not count.
//   paleNew GATED, needs --before. Generator grey on new geometry (L166): pixels of new faces whose texel is pale
//          (v > 0.55), washed out (s < 0.35) and flat (5x5 texels within 6 L*): the grey TRELLIS paints where it never saw.
//   bake   LOOK (amber, not gated). An edge on a UV-island border whose colour step right at the edge (2 texels in) is
//          10+ dE bigger than 7 texels in on both sides: gutter bleed or a mismatched bake. A designed colour border
//          (a belt on a shirt) is flat on both sides and does not count, but narrow painted details can.
//   pale   LOOK. The same grey test on all faces (flat pale cloth, hair and skin score too).
//   step   LOOK, with --p0 (a P0 rebuild: welded, new UV islands, one colour field baked onto them). Any edge on an
//          island border whose colour 0.6 texel in on each side (the same 3D point) steps >= 25/255 in a channel: a
//          continuous bake shows one colour there, so a step is a bake seam whatever the painted detail. Replaces "bake".
//   split  GATED with --p0, LOOK otherwise. Lighting seams (L170, the kit centre-neck line): a welded edge whose copies
//          carry normals 10-75 degrees apart at both ends on a smooth-shaded surface (faceted edges and creases over 75
//          degrees are left out). Kit heroes score high from smooth-shaded armour bevels and hair strands, so it is
//          only a "look" there; a P0 mesh is welded and should have none. This render is flat-lit, so a split is NOT
//          visible in the sheet: the purple marks show where the game light will draw a line.
// Run a P0 rebuild with --p0; run a patched hero (solid_fill) with --before ORIGINAL.glb so patch and paleNew see exactly
// what was added. --before pairs vertices by order, so on a remeshed GLB it is ignored and the hero is judged as --p0
// (the output says "remeshed"). The albedo beside a GLB outside heroes_hd is used by default (its own UV layout). Lines (SEAM_LINES) set 2026-12-05: all seven offline-filled S1 heroes (odo kharra nettle perpetua rook
// marrow caspian) are over, matching the reviewers' FAILs; tighten or loosen only after a reviewer looked at the sheet.
// Exit code 1 when any hero is over a line (for batch runners), else 0.
//
//   node seam_check.mjs [HERO|FILE.glb ...|all] [--before BEFORE.glb] [--sheet OUT.png] [--size N] [--json OUT]
//                       [--views a,b] [--pose C:u] [--rest] [--albedo FILE] [--p0] [--quiet]
//     all          every heroes_hd hero (about 4 minutes)
//     --p0         a P0 rebuild: gate step and split too
//     --sheet      two cells per view: the plain game render, then the marks: patch seams GREEN, bake/step seams ORANGE,
//                  normal splits PURPLE, cracks YELLOW, grey BLUE (new geometry only with --before), see-through
//                  MAGENTA; the bar under a pair is red when over a line
//     --albedo     albedo to use (default heroes_hd/SB_Hero_<id>_HD_albedo.jpg, so a filled copy elsewhere still works)
//   uvOverlap GATED with --p0: share of covered texels used by two or more triangles (line 0.1 %).
//   A GLB with no skin (a raw part from p0_part.mjs) is read as it is (largest primitive, its embedded albedo) and judged
//   as --p0.
//   import { checkSeams, SEAM_LINES } from "./seam_check.mjs" for batch tools: checkSeams(file, { before }) returns
//   { patch, open, paleNew, bake, step, split, pale, over: [...], look: [...], per: {view: {...}}, top: [worst seams] };
//   pass { p0: true } for a P0 rebuild. seamEdges(h, alb, isNew, { p0, normals: loadNormals(h) }) is the mesh-only part.
// Numbers only find candidates (L008): the reviewer's eye on the sheet decides.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { skin, readGlb } from "./tear_check.mjs";
import { loadAll, loadAlbedo, VIEWS } from "./solid_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const DIR = process.env.SB_HD_DIR || path.join(HERE, "heroes_hd");

export const SEAM_T = { dE: 14, samples: 5, near: 2, far: 7, sharper: 10, rawStep: 25, edge: 0.6, splitMin: 10, splitMax: 75, paleS: 0.35, paleV: 0.55, paleFlat: 6, depthTol: 0.015 };
// P0 gate lines (worst view), see the header
export const SEAM_LINES = { patch: 3, open: 5, paleNew: 0.3, split: 3, uvOverlap: 0.1 };
export const SEAM_P0_ONLY = ["split", "uvOverlap"];   // gated with --p0 only
// step is "look" for now (hero-solids, 2026-12-05): the reviewers' verdicts on P0 heroes set its line
export const SEAM_LOOK = { bake: 25, pale: 3, step: 4 };   // info only: amber, the reviewer looks (designed colour borders can score)
export const GAME_VIEWS = Object.keys(VIEWS).filter((v) => v !== "under");

// ---------- colour ----------
const lin = (c) => { c /= 255; return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4; };
const LIN = Float64Array.from({ length: 256 }, (_, i) => lin(i));
function lab(r, g, b) {
  const R = LIN[r], G = LIN[g], B = LIN[b];
  const f = (t) => t > 0.008856 ? Math.cbrt(t) : 7.787 * t + 16 / 116;
  const x = f((0.4124 * R + 0.3576 * G + 0.1805 * B) / 0.95047), y = f(0.2126 * R + 0.7152 * G + 0.0722 * B), z = f((0.0193 * R + 0.1192 * G + 0.9505 * B) / 1.08883);
  return [116 * y - 16, 500 * (x - y), 200 * (y - z)];
}
const dE = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
function texel(alb, u, v) {
  const tx = Math.min(alb.w - 1, Math.max(0, Math.floor((u - Math.floor(u)) * alb.w))), ty = Math.min(alb.h - 1, Math.max(0, Math.floor((v - Math.floor(v)) * alb.h)));
  const q = (ty * alb.w + tx) * 4; return [alb.d[q], alb.d[q + 1], alb.d[q + 2]];
}
// generator grey (L166): TRELLIS paints what it never saw one flat, pale, washed-out colour. A texel counts when it is
// pale (HSV v > paleV), washed out (s < paleS) and FLAT: the 5x5 texels round it (2-texel steps) vary by under
// paleFlat in L* (real pale cloth or skin has weave, folds and shading painted in).
function isPale(alb, u, v) {
  const c = texel(alb, u, v), mx = Math.max(...c), mn = Math.min(...c);
  if (!(mx / 255 > SEAM_T.paleV && (mx - mn) / Math.max(1, mx) < SEAM_T.paleS)) return false;
  let lo = 1e9, hi = -1e9; const tx = 2 / alb.w, ty = 2 / alb.h;
  for (let j = -2; j <= 2; j++) for (let i = -2; i <= 2; i++) { const L = lab(...texel(alb, u + i * tx, v + j * ty))[0]; if (L < lo) lo = L; if (L > hi) hi = L; }
  return hi - lo < SEAM_T.paleFlat;
}

function readAlbedo(file) {
  if (file.endsWith(".png")) { const im = PNG.sync.read(fs.readFileSync(file)); return { w: im.width, h: im.height, d: im.data }; }
  const im = jpeg.decode(fs.readFileSync(file), { useTArray: true, maxMemoryUsageInMB: 1024 }); return { w: im.width, h: im.height, d: im.data };
}
function clipFor(id) {
  const f = path.join(HERE, "clipcheck.txt");
  if (!fs.existsSync(f)) return null;
  const line = fs.readFileSync(f, "utf8").split(/\r?\n/).find((l) => l.split(" ")[0] === id);
  return line ? line.split(" ")[1] : "Idle_Loop";
}
const idOf = (file) => { const base = path.basename(file, ".glb"); return (base.match(/^SB_Hero_(.+)_HD$/) || [])[1] || base.split("@")[0]; };

// ---------- mesh analysis: welded edges, UV breaks, colour steps ----------
// A colour step at a UV break is a SEAM only when it is not the texture's own design (a belt on a shirt is a step too):
//   bake seam   the step right at the edge is clearly bigger than the step a few texels in on each side (a line of
//               wrong colour along the island border: gutter bleed, a mismatched bake): dE(near) >= dE(far) + 8 and
//               dE(near) >= 14.
//   patch seam  one face is NEW geometry (--before) or a flat one-texel patch, the other old textured skin, and the
//               patch's colour is >= 14 dE from the skin a few texels in from the edge.
// isNew(t) says whether triangle t is new geometry.
// vertex normals in loadAll's order (largest primitive first, then the other skinned ones); zero where a primitive has none
export function loadNormals(h) {
  if (h.noSkin) { const N = new Float64Array(h.nv * 3); if (h.prim.attributes.NORMAL !== undefined) N.set(h.j.acc(h.prim.attributes.NORMAL).subarray(0, h.nv * 3)); return N; }
  const j = h.j, meshNode = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined);
  const prims = j.meshes[j.nodes[meshNode].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count);
  const N = new Float64Array(h.nv * 3); let base = 0;
  prims.forEach((pr, i) => {
    if (i > 0 && pr.attributes.JOINTS_0 === undefined) return;
    const n = j.accessors[pr.attributes.POSITION].count;
    if (pr.attributes.NORMAL !== undefined) N.set(j.acc(pr.attributes.NORMAL).subarray(0, n * 3), base * 3);
    base += n;
  });
  return N;
}

export function seamEdges(h, alb, isNew = () => false, o = {}) {
  const nv = h.nv, rep = new Int32Array(nv), km = new Map();
  for (let v = 0; v < nv; v++) { const k = `${Math.round(h.P[v * 3] * 1e4)},${Math.round(h.P[v * 3 + 1] * 1e4)},${Math.round(h.P[v * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, v); rep[v] = km.get(k); }
  const em = new Map(), I = h.I, seenTri = new Set();
  for (let t = 0; t < I.length; t += 3) {
    const vs = [I[t], I[t + 1], I[t + 2]], rs = vs.map((v) => rep[v]);
    if (rs[0] === rs[1] || rs[1] === rs[2] || rs[0] === rs[2]) continue;
    // a reverse copy (solid_fill's back side of a single-layer sheet) shows the same texels as the face it mirrors and
    // would make every edge of the sheet non-manifold: keep the first face of each welded corner set only
    const tk = rs.slice().sort((x, y) => x - y).join(","); const dup = seenTri.has(tk); seenTri.add(tk);
    for (let e = 0; e < 3; e++) {
      const a = rs[e], b = rs[(e + 1) % 3], k = a < b ? a * 4194304 + b : b * 4194304 + a;
      const lo = a < b ? vs[e] : vs[(e + 1) % 3], hi = a < b ? vs[(e + 1) % 3] : vs[e], op = vs[(e + 2) % 3];
      let L = em.get(k); if (!L) em.set(k, L = []); L.n = (L.n || 0) + 1; if (!dup) L.push([t / 3, lo, hi, op]);
    }
  }
  const flatUV = (t) => { const [x, y, z] = [I[t * 3], I[t * 3 + 1], I[t * 3 + 2]]; const d = (p, q) => Math.abs(h.UV[p * 2] - h.UV[q * 2]) + Math.abs(h.UV[p * 2 + 1] - h.UV[q * 2 + 1]); return d(x, y) < 1e-6 && d(y, z) < 1e-6; };
  const patch = (t) => isNew(t) || flatUV(t);
  const open = [], seams = [], splits = []; const tx = 1 / (alb ? alb.w : 1024);
  const sideColour = (lo, hi, op, f, texels) => {
    const u = h.UV[lo * 2] + (h.UV[hi * 2] - h.UV[lo * 2]) * f, v = h.UV[lo * 2 + 1] + (h.UV[hi * 2 + 1] - h.UV[lo * 2 + 1]) * f;
    const du = h.UV[op * 2] - u, dv = h.UV[op * 2 + 1] - v, dl = Math.hypot(du, dv);
    if (dl < 1e-9) return lab(...texel(alb, u, v));
    const s = Math.min(texels * tx, dl * 0.6) / dl; return lab(...texel(alb, u + du * s, v + dv * s));
  };
  const sideRGB = (lo, hi, op, f, texels) => {
    const u = h.UV[lo * 2] + (h.UV[hi * 2] - h.UV[lo * 2]) * f, v = h.UV[lo * 2 + 1] + (h.UV[hi * 2 + 1] - h.UV[lo * 2 + 1]) * f;
    const du = h.UV[op * 2] - u, dv = h.UV[op * 2 + 1] - v, dl = Math.hypot(du, dv);
    if (dl < 1e-9) return texel(alb, u, v);
    const s = Math.min(texels * tx, dl * 0.6) / dl; return texel(alb, u + du * s, v + dv * s);
  };
  const N = o.normals, nAng = (x, y) => { const ax = N[x * 3], ay = N[x * 3 + 1], az = N[x * 3 + 2], bx = N[y * 3], by = N[y * 3 + 1], bz = N[y * 3 + 2]; const la = Math.hypot(ax, ay, az), lb = Math.hypot(bx, by, bz); if (la < 1e-6 || lb < 1e-6) return 0; return Math.acos(Math.max(-1, Math.min(1, (ax * bx + ay * by + az * bz) / (la * lb)))) * 180 / Math.PI; };
  const fn = (t) => { const A = I[t * 3], B = I[t * 3 + 1], C = I[t * 3 + 2], P = h.P; const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]]; return [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]; };
  const fold = (t1, t2) => { const a = fn(t1), b = fn(t2), la = Math.hypot(...a), lb = Math.hypot(...b); if (la < 1e-14 || lb < 1e-14) return 180; return Math.acos(Math.max(-1, Math.min(1, (a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) / (la * lb)))) * 180 / Math.PI; };
  const flatAt = (t, v) => { const n = fn(t), l = Math.hypot(...n), x = N[v * 3], y = N[v * 3 + 1], z = N[v * 3 + 2], lv = Math.hypot(x, y, z); if (l < 1e-14 || lv < 1e-6) return true; return (n[0] * x + n[1] * y + n[2] * z) / (l * lv) > Math.cos(2 * Math.PI / 180); };
  const med = (a) => { a.sort((x, y) => x - y); return a[a.length >> 1]; };
  for (const [k, L] of em) {
    const a = Math.floor(k / 4194304), b = k % 4194304;
    if (L.n === 1) { open.push({ a, b, f: [L[0][0]] }); continue; }
    if (L.length !== 2) continue;
    const [[f1, lo1, hi1, op1], [f2, lo2, hi2, op2]] = L;
    // lighting seam (L170): the welded copies at BOTH ends carry normals 10-75 degrees apart (wider is a designed hard
    // edge) on a surface that is smooth-shaded there (the kit neck's mirrored halves, the head/neck join). A faceted
    // edge (each copy's normal is its own face's normal) and a crease (the faces fold more than splitMax) do not count.
    if (N) {
      const s1 = nAng(lo1, lo2), s2 = nAng(hi1, hi2), m = Math.min(s1, s2);
      if (m >= SEAM_T.splitMin && Math.max(s1, s2) <= SEAM_T.splitMax && fold(f1, f2) <= SEAM_T.splitMax && !(flatAt(f1, lo1) && flatAt(f1, hi1) && flatAt(f2, lo2) && flatAt(f2, hi2))) splits.push({ a, b, f: [f1, f2], dE: m, kind: "split", lo: lo1 });
    }
    if (!alb || !h.onTex[lo1] || !h.onTex[lo2]) continue;
    const brk = (x, y) => Math.abs(h.UV[x * 2] - h.UV[y * 2]) > 1e-4 || Math.abs(h.UV[x * 2 + 1] - h.UV[y * 2 + 1]) > 1e-4;
    if (!brk(lo1, lo2) && !brk(hi1, hi2)) continue;
    const p1 = patch(f1), p2 = patch(f2);
    const near = [], far = [], pm = [], raw = [];
    for (let s = 0; s < SEAM_T.samples; s++) {
      const f = (s + 0.5) / SEAM_T.samples;
      const n1 = sideColour(lo1, hi1, op1, f, SEAM_T.near), n2 = sideColour(lo2, hi2, op2, f, SEAM_T.near);
      const g1 = sideColour(lo1, hi1, op1, f, SEAM_T.far), g2 = sideColour(lo2, hi2, op2, f, SEAM_T.far);
      near.push(dE(n1, n2)); far.push(dE(g1, g2));
      if (o.p0) { const c1 = sideRGB(lo1, hi1, op1, f, SEAM_T.edge), c2 = sideRGB(lo2, hi2, op2, f, SEAM_T.edge); raw.push(Math.max(Math.abs(c1[0] - c2[0]), Math.abs(c1[1] - c2[1]), Math.abs(c1[2] - c2[2]))); }
      if (p1 !== p2) pm.push(p1 ? dE(n1, g2) : dE(n2, g1));
    }
    const dn = med(near), df = med(far);
    let kind = null, d = 0;
    if (p1 !== p2 && med(pm) >= SEAM_T.dE) { kind = "patch"; d = med(pm); }
    // a P0 rebuild bakes one continuous colour field onto NEW islands, so any step across an island border is an
    // artifact (hero-solids, 2026-12-05): raw sampled-colour step >= 25/255 in any channel, sampled 0.6 texel in from the
    // border on each side (the same 3D point: a continuous bake shows the same colour there whatever the painted detail;
    // 2 texels in, a lava crack running along the border scored on Kharra though nothing was visible)
    else if (o.p0 && med(raw) >= SEAM_T.rawStep) { kind = "step"; d = dn; }
    else if (!o.p0 && dn >= SEAM_T.dE && dn >= df + SEAM_T.sharper) { kind = "bake"; d = dn; }
    if (kind) seams.push({ a, b, f: [f1, f2], dE: d, kind, lo: lo1 });
  }
  return { open, seams, splits };
}

// ---------- rendering: the culled (game) view with a triangle-id buffer ----------
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const LDIR = (() => { const l = [0.35, 0.8, 0.5], n = Math.hypot(...l); return l.map((x) => x / n); })();
function camera(view, P, nv, S) {
  const [azd, eld] = VIEWS[view] || view;
  const az = azd * Math.PI / 180, el = eld * Math.PI / 180;
  const fwd = [-Math.sin(az) * Math.cos(el), -Math.sin(el), -Math.cos(az) * Math.cos(el)];
  const right = [Math.cos(az), 0, -Math.sin(az)];
  const up = [fwd[1] * right[2] - fwd[2] * right[1], fwd[2] * right[0] - fwd[0] * right[2], fwd[0] * right[1] - fwd[1] * right[0]].map((x) => -x);
  let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  for (let v = 0; v < nv; v++) for (let c = 0; c < 3; c++) { const x = P[v * 3 + c]; if (x < mn[c]) mn[c] = x; if (x > mx[c]) mx[c] = x; }
  const ctr = [(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2], rad = Math.hypot(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]) / 2;
  const scl = S / (2.1 * rad);
  const proj = (p) => { const d = [p[0] - ctr[0], p[1] - ctr[1], p[2] - ctr[2]]; return [S / 2 + dot(d, right) * scl, S / 2 - dot(d, up) * scl, dot(d, fwd)]; };
  return { fwd, proj };
}

function renderGame(h, P, alb, view, S, wantRgb) {
  const { fwd, proj } = camera(view, P, h.nv, S);
  const pv = new Float64Array(h.nv * 3);
  for (let v = 0; v < h.nv; v++) { const q = proj([P[v * 3], P[v * 3 + 1], P[v * 3 + 2]]); pv[v * 3] = q[0]; pv[v * 3 + 1] = q[1]; pv[v * 3 + 2] = q[2]; }
  const zf = new Float64Array(S * S).fill(Infinity), id = new Int32Array(S * S).fill(-1), za = new Float64Array(S * S).fill(Infinity);
  const uvb = new Float32Array(S * S * 2), shade = wantRgb ? new Float32Array(S * S) : null;
  const I = h.I;
  for (let t = 0; t < I.length; t += 3) {
    const A = I[t], B = I[t + 1], C = I[t + 2];
    const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], nl = Math.hypot(...n);
    if (nl < 1e-14) continue;
    const back = dot(n, fwd) > 0;
    const ax = pv[A * 3], ay = pv[A * 3 + 1], az = pv[A * 3 + 2], bx = pv[B * 3], by = pv[B * 3 + 1], bz = pv[B * 3 + 2], cx = pv[C * 3], cy = pv[C * 3 + 1], cz = pv[C * 3 + 2];
    const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-12) continue;
    const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx))), x1 = Math.min(S - 1, Math.ceil(Math.max(ax, bx, cx)));
    const y0 = Math.max(0, Math.floor(Math.min(ay, by, cy))), y1 = Math.min(S - 1, Math.ceil(Math.max(ay, by, cy)));
    const sh = 0.45 + 0.55 * Math.max(0, dot(n, LDIR) / nl);
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const px = x + 0.5, py = y + 0.5;
      const l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, l3 = 1 - l1 - l2;
      if (l1 < 0 || l2 < 0 || l3 < 0) continue;
      const z = l1 * az + l2 * bz + l3 * cz, o = y * S + x;
      if (z < za[o]) za[o] = z;
      if (back || z >= zf[o]) continue;
      zf[o] = z; id[o] = t / 3;
      uvb[o * 2] = l1 * h.UV[A * 2] + l2 * h.UV[B * 2] + l3 * h.UV[C * 2]; uvb[o * 2 + 1] = l1 * h.UV[A * 2 + 1] + l2 * h.UV[B * 2 + 1] + l3 * h.UV[C * 2 + 1];
      if (shade) shade[o] = sh;
    }
  }
  return { S, pv, zf, za, id, uvb, shade };
}

// pixels an edge covers on screen, depth-tested against the culled render (or owned by one of its faces)
function drawEdge(r, a, b, faces, tol, mark, val) {
  const { S, pv, zf, id } = r;
  const x0 = pv[a * 3], y0 = pv[a * 3 + 1], z0 = pv[a * 3 + 2], x1 = pv[b * 3], y1 = pv[b * 3 + 1], z1 = pv[b * 3 + 2];
  const n = Math.max(1, Math.ceil(Math.hypot(x1 - x0, y1 - y0)));
  let on = 0;
  for (let k = 0; k <= n; k++) {
    const f = k / n, x = Math.floor(x0 + (x1 - x0) * f), y = Math.floor(y0 + (y1 - y0) * f), z = z0 + (z1 - z0) * f;
    if (x < 0 || y < 0 || x >= S || y >= S) continue;
    const o = y * S + x;
    if (zf[o] === Infinity) continue;
    if (!(faces.includes(id[o]) || Math.abs(z - zf[o]) <= tol)) continue;
    on++; if (mark[o] < val) mark[o] = val;
  }
  return on;
}

// the albedo beside a GLB outside heroes_hd (a solidified copy has its own UV layout), else heroes_hd's by id
export function albedoFor(file, id) {
  const dir = path.dirname(path.resolve(file));
  if (dir !== path.resolve(DIR)) for (const ext of [".jpg", ".png"]) { const f = path.join(dir, `SB_Hero_${id}_HD_albedo${ext}`); if (fs.existsSync(f)) return f; }
  return null;
}

// a raw part (p0_part.mjs output: no skin yet): the largest primitive in its bind shape, one dummy bone, the albedo
// taken from its own material's embedded image
export function loadPart(file) {
  const j = readGlb(file);
  const prims = j.meshes.flatMap((m) => m.primitives).sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count), pr = prims[0];
  const P = j.acc(pr.attributes.POSITION), nv = P.length / 3;
  const I = pr.indices !== undefined ? Uint32Array.from(j.acc(pr.indices)) : Uint32Array.from({ length: nv }, (_, i) => i);
  const UV = pr.attributes.TEXCOORD_0 !== undefined ? j.acc(pr.attributes.TEXCOORD_0) : new Float64Array(nv * 2);
  const W = new Float64Array(nv * 4); for (let v = 0; v < nv; v++) W[v * 4] = 1;
  const h = { j, P, I, UV, nv, onTex: new Uint8Array(nv).fill(1), J: new Float64Array(nv * 4), W, names: ["part"], joints: [0], headIdx: -1, noSkin: true, prim: pr };
  // embedded base colour image
  try {
    const tex = j.materials?.[pr.material]?.pbrMetallicRoughness?.baseColorTexture; const img = tex !== undefined ? j.images[j.textures[tex.index].source] : null;
    if (img && img.bufferView !== undefined) {
      const b = fs.readFileSync(file), jl = b.readUInt32LE(12), bin = b.subarray(20 + jl + 8), bv = j.bufferViews[img.bufferView], data = bin.subarray(bv.byteOffset || 0, (bv.byteOffset || 0) + bv.byteLength);
      if (data[0] === 0x89) { const im = PNG.sync.read(Buffer.from(data)); h.albedo = { w: im.width, h: im.height, d: im.data }; }
      else { const im = jpeg.decode(data, { useTArray: true, maxMemoryUsageInMB: 2048 }); h.albedo = { w: im.width, h: im.height, d: im.data }; }
    }
  } catch { /* no embedded albedo */ }
  return h;
}

// UV overlap: share of covered texels (at R x R) claimed by two or more triangles. A remeshed P0 layout can overlap small
// triangles, and paint baked there lands on both (Kettle: hair as black shards on the face, 0.4%). Reverse copies (same
// corners) and one-texel faces are skipped.
export function uvOverlap(h, R = 1024) {
  const cnt = new Uint8Array(R * R), seen = new Set(), I = h.I;
  for (let t = 0; t < I.length; t += 3) {
    const k = [I[t], I[t + 1], I[t + 2]].map((v) => `${h.UV[v * 2].toFixed(5)},${h.UV[v * 2 + 1].toFixed(5)}`).sort().join("|"); if (seen.has(k)) continue; seen.add(k);
    const p = [0, 1, 2].map((c) => [h.UV[I[t + c] * 2] * R, h.UV[I[t + c] * 2 + 1] * R]);
    const den = (p[1][1] - p[2][1]) * (p[0][0] - p[2][0]) + (p[2][0] - p[1][0]) * (p[0][1] - p[2][1]); if (Math.abs(den) < 1e-6) continue;
    const x0 = Math.floor(Math.min(p[0][0], p[1][0], p[2][0])), x1 = Math.ceil(Math.max(p[0][0], p[1][0], p[2][0])), y0 = Math.floor(Math.min(p[0][1], p[1][1], p[2][1])), y1 = Math.ceil(Math.max(p[0][1], p[1][1], p[2][1]));
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) { const px = x + 0.5, py = y + 0.5, l1 = ((p[1][1] - p[2][1]) * (px - p[2][0]) + (p[2][0] - p[1][0]) * (py - p[2][1])) / den, l2 = ((p[2][1] - p[0][1]) * (px - p[2][0]) + (p[0][0] - p[2][0]) * (py - p[2][1])) / den; if (l1 < 0 || l2 < 0 || 1 - l1 - l2 < 0) continue; const X = ((x % R) + R) % R, Y = ((y % R) + R) % R, o = Y * R + X; if (cnt[o] < 255) cnt[o]++; }
  }
  let cov = 0, two = 0; for (const c of cnt) { if (c) cov++; if (c > 1) two++; }
  return cov ? +(100 * two / cov).toFixed(3) : 0;
}

export function checkSeams(file, opts = {}) {
  opts = { ...opts };
  const id = opts.id || idOf(file);
  if (!opts.albedo) opts.albedo = albedoFor(file, id);
  const skinned = readGlb(file).skins?.length > 0, h = skinned ? loadAll(file) : loadPart(file);
  const clip = opts.rest ? null : opts.clip || clipFor(id);
  let P, restHead = 1.6;
  if (h.noSkin) { P = h.P; let mn = 1e9, mx = -1e9; for (let v = 0; v < h.nv; v++) { mn = Math.min(mn, P[v * 3 + 1]); mx = Math.max(mx, P[v * 3 + 1]); } restHead = Math.max(0.3, (mx - mn) * 0.86); opts.p0 = true; }
  else { try { P = skin(h, clip, opts.u ?? 0.3).pos; } catch { P = skin(h, null, 0).pos; } restHead = skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6; }
  const unit = Math.max(0.3, restHead) / 1.6;
  const alb = opts.albedo ? readAlbedo(opts.albedo) : h.albedo || loadAlbedo(id);
  // new geometry = main-primitive vertices past the BEFORE model's main-primitive count (solid_fill appends)
  let newFrom = Infinity;
  const mainNv = (() => { let n = 0; while (n < h.nv && h.onTex[n]) n++; return n; })();
  // --before pairs vertices by order (solid_fill keeps the old ones first). A remeshed GLB (P0 solidify) has none of the
  // old vertices, so --before would call arbitrary faces "new": detect that, ignore --before and judge it as a P0 rebuild
  let remeshed = false;
  if (opts.before) {
    const hb = loadAll(opts.before); let nb = 0; while (nb < hb.nv && hb.onTex[nb]) nb++;
    let same = 0, tried = 0; const step = Math.max(1, Math.floor(nb / 200)), n = Math.min(nb, mainNv);
    for (let v = 0; v < n; v += step) { tried++; if (Math.abs(hb.P[v * 3] - h.P[v * 3]) + Math.abs(hb.P[v * 3 + 1] - h.P[v * 3 + 1]) + Math.abs(hb.P[v * 3 + 2] - h.P[v * 3 + 2]) < 1e-4) same++; }
    if (nb > mainNv || same < 0.9 * tried) { remeshed = true; opts.before = null; opts.p0 = true; }
    else newFrom = nb;
  }
  const isNewTri = (t) => { for (let c = 0; c < 3; c++) { const v = h.I[t * 3 + c]; if (v >= newFrom && v < mainNv) return true; } return false; };
  const { open, seams, splits } = seamEdges(h, alb, isNewTri, { p0: !!opts.p0, normals: loadNormals(h) });
  const S = opts.size || 256, views = opts.views || GAME_VIEWS, tol = SEAM_T.depthTol * unit;
  const per = {}, cells = [], edgeHits = new Map();
  for (const v of views) {
    const r = renderGame(h, P, alb, v, S, !!opts.sheet);
    let sil = 0, pale = 0, paleNew = 0;
    const mark = new Uint8Array(S * S);   // 1 open, 2 bake (or P0 step) seam, 3 patch seam, 4 pale, 5 normal split
    for (let o = 0; o < S * S; o++) {
      if (r.za[o] === Infinity) continue; sil++;
      const t = r.id[o]; if (t < 0 || !alb || !h.onTex[h.I[t * 3]]) continue;
      if (isPale(alb, r.uvb[o * 2], r.uvb[o * 2 + 1])) { pale++; if (isNewTri(t)) { paleNew++; mark[o] = 4; } else if (!opts.before) mark[o] = 4; }
    }
    let openPx = 0, bakePx = 0, patchPx = 0, splitPx = 0;
    for (const e of open) drawEdge(r, e.a, e.b, e.f, tol, mark, 1);
    for (const e of seams) { const on = drawEdge(r, e.a, e.b, e.f, tol, mark, e.kind === "patch" ? 3 : 2); if (on) edgeHits.set(e, (edgeHits.get(e) || 0) + on); }
    for (const e of splits) { const on = drawEdge(r, e.a, e.b, e.f, tol, mark, 5); if (on) edgeHits.set(e, (edgeHits.get(e) || 0) + on); }
    // a crack is an open edge the player can see through: count open-edge pixels next to a see-through pixel
    const seeAt = (o) => r.za[o] < Infinity && (r.zf[o] === Infinity || r.zf[o] - r.za[o] > 0.02 * unit);
    const nearSee = (o) => { const x = o % S, y = (o - x) / S; for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) { const X = x + dx, Y = y + dy; if (X >= 0 && Y >= 0 && X < S && Y < S && seeAt(Y * S + X)) return true; } return false; };
    for (let o = 0; o < S * S; o++) if (mark[o] === 1 && !nearSee(o)) mark[o] = 0;
    for (let o = 0; o < S * S; o++) { if (mark[o] === 1) openPx++; else if (mark[o] === 2) bakePx++; else if (mark[o] === 3) patchPx++; else if (mark[o] === 5) splitPx++; }
    const pm = (x) => sil ? +(100 * x / Math.sqrt(sil)).toFixed(1) : 0, pc = (x) => sil ? +(100 * x / sil).toFixed(2) : 0;
    per[v] = { patch: pm(patchPx), bake: opts.p0 ? null : pm(bakePx), step: opts.p0 ? pm(bakePx) : null, split: pm(splitPx), open: pm(openPx), pale: pc(pale), paleNew: opts.before ? pc(paleNew) : null };
    if (opts.sheet) cells.push({ v, r, mark });
  }
  const uvo = uvOverlap(h);
  const worst = (k) => { if (k === "uvOverlap") return ["atlas", uvo]; let best = [null, -1]; for (const [v, m] of Object.entries(per)) if (m[k] !== null && m[k] > best[1]) best = [v, m[k]]; return best; };
  const W = { patch: worst("patch"), bake: worst("bake"), step: worst("step"), split: worst("split"), open: worst("open"), pale: worst("pale"), paleNew: opts.before ? worst("paleNew") : [null, null] };
  // P0 mode gates the island-border step and the normal split; on shipped heroes they are "look" (kit atlases and
  // designed hard edges score too)
  const gated = (k) => !SEAM_P0_ONLY.includes(k) || opts.p0;
  W.uvOverlap = worst("uvOverlap");
  const look = [...Object.keys(SEAM_LOOK), ...SEAM_P0_ONLY.filter((k) => !opts.p0)].filter((k) => W[k] && W[k][1] !== null && W[k][1] > (SEAM_LOOK[k] ?? SEAM_LINES[k]));
  const over = Object.keys(SEAM_LINES).filter(gated).filter((k) => W[k][1] !== null && W[k][1] > SEAM_LINES[k]);
  // the worst on-screen seams, with the bone they sit on, so a builder can find them
  const boneOf = (v) => { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; } return h.names[h.joints[bj]] || "?"; };
  const top = [...edgeHits].sort((x, y) => y[0].dE * y[1] - x[0].dE * x[1]).slice(0, 6).map(([e, px]) => ({ kind: e.kind, bone: boneOf(e.lo), dE: Math.round(e.dE), px, cm: Math.round(Math.hypot(h.P[e.a * 3] - h.P[e.b * 3], h.P[e.a * 3 + 1] - h.P[e.b * 3 + 1], h.P[e.a * 3 + 2] - h.P[e.b * 3 + 2]) / unit * 100) }));
  return { id, p0: !!opts.p0, remeshed, uvOverlap: W.uvOverlap[1], patch: W.patch[1], patchView: W.patch[0], bake: W.bake[1], bakeView: W.bake[0], step: W.step[1], stepView: W.step[0], split: W.split[1], splitView: W.split[0], open: W.open[1], openView: W.open[0], pale: W.pale[1], paleView: W.pale[0], paleNew: W.paleNew[1], over, look, before: !!opts.before, per, top, nSeamEdges: seams.length, nPatchSeams: seams.filter((e) => e.kind === "patch").length, nOpenEdges: open.length, albedoFile: opts.albedo || null, cells, S, alb: !!alb };
}

// one row per hero, two cells per view: the plain game render, then the same with the marks on top (so the reviewer can
// judge whether a marked line is visible at all); a bar under each pair (green within all lines, red over)
export function writeSeamSheet(results, out, albFor) {
  const S = results[0].S, cols = results[0].cells.length, bar = 6;
  const img = new PNG({ width: 2 * cols * S, height: results.length * (S + bar) });
  img.data.fill(255);
  const MC = { 1: [255, 230, 0], 2: [255, 140, 0], 3: [0, 230, 0], 4: [0, 110, 255], 5: [170, 0, 255] };
  results.forEach((res, row) => {
    const alb = albFor(res);
    res.cells.forEach(({ v, r, mark }, c) => {
      const ox = 2 * c * S, oy = row * (S + bar);
      for (let half = 0; half < 2; half++) for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
        const o = y * S + x, q = ((oy + y) * img.width + ox + half * S + x) * 4;
        let col = [255, 255, 255];
        if (r.zf[o] < Infinity) {
          let base = [190, 190, 190]; const t = r.id[o];
          if (alb && t >= 0) base = texel(alb, r.uvb[o * 2], r.uvb[o * 2 + 1]);
          col = base.map((b) => Math.min(255, b * r.shade[o] + 20));
        } else if (r.za[o] < Infinity) col = [255, 0, 220];   // see-through (solid_check's magenta), for context
        if (half && mark[o]) col = MC[mark[o]];
        img.data[q] = col[0]; img.data[q + 1] = col[1]; img.data[q + 2] = col[2]; img.data[q + 3] = 255;
      }
      const m = res.per[v], bad = Object.keys(SEAM_LINES).some((k) => (!SEAM_P0_ONLY.includes(k) || res.p0) && m[k] !== null && m[k] !== undefined && m[k] > SEAM_LINES[k]);
      for (let y = 0; y < bar; y++) for (let x = 0; x < 2 * S; x++) { const q = ((oy + S + y) * img.width + ox + x) * 4; const cc = bad ? [220, 30, 30] : [40, 170, 60]; img.data[q] = cc[0]; img.data[q + 1] = cc[1]; img.data[q + 2] = cc[2]; img.data[q + 3] = 255; }
      for (let x = 0; x < 2 * S; x++) { const q = (oy * img.width + ox + x) * 4; img.data[q] = img.data[q + 1] = img.data[q + 2] = 210; }
      for (let y = 0; y < S; y++) { const q = ((oy + y) * img.width + ox) * 4; img.data[q] = img.data[q + 1] = img.data[q + 2] = 210; }
    });
  });
  fs.writeFileSync(out, PNG.sync.write(img));
}

function main() {
  const argv = process.argv.slice(2);
  const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
  const flagVals = new Set(["--sheet", "--size", "--json", "--views", "--pose", "--before", "--albedo"].map(opt).filter(Boolean));
  const names = argv.filter((a) => !a.startsWith("--") && !flagVals.has(a));
  let files;
  if (!names.length || names.includes("all")) files = fs.readdirSync(DIR).filter((n) => /^SB_Hero_[a-z]+_HD\.glb$/.test(n) && n !== "SB_Hero_titan_HD.glb").map((n) => path.join(DIR, n));
  else files = names.map((n) => n.endsWith(".glb") ? n : path.join(DIR, `SB_Hero_${n}_HD.glb`));
  const opts = { sheet: !!opt("--sheet"), size: opt("--size") ? +opt("--size") : 256, rest: argv.includes("--rest"), clip: opt("--pose") ? opt("--pose").split(":")[0] : null, u: opt("--pose") ? +(opt("--pose").split(":")[1] ?? 0.3) : undefined, views: opt("--views") ? opt("--views").split(",") : null, before: opt("--before"), albedo: opt("--albedo"), p0: argv.includes("--p0") };
  const res = [];
  for (const f of files) {
    try { const r = checkSeams(f, opts); res.push(r); if (!opts.sheet) r.cells = []; }
    catch (e) { console.error(path.basename(f), "ERROR", e.message); }
  }
  res.sort((a, b) => (b.over.length - a.over.length) || (b.patch - a.patch) || (b.bake - a.bake));
  for (const r of res) {
    console.log(`${r.id.padEnd(12)} ${r.over.length ? "OVER " : "ok   "} patch=${r.patch.toFixed(1).padStart(5)} (${(r.patchView || "-").padEnd(8)}) ${r.p0 ? "step" : "bake"}=${(r.p0 ? r.step : r.bake).toFixed(1).padStart(5)} split=${r.split.toFixed(1).padStart(5)} uvOverlap=${r.uvOverlap.toFixed(2)}% open=${r.open.toFixed(1).padStart(5)} pale=${r.pale.toFixed(2).padStart(5)}%` + (r.paleNew !== null ? ` paleNew=${r.paleNew.toFixed(2)}%` : "") + (r.alb ? "" : " (no albedo: seam/pale skipped)") + (r.over.length ? `  over: ${r.over.join(",")}` : "") + (r.look.length ? `  look: ${r.look.join(",")}` : "") + (r.remeshed ? "  (remeshed: --before ignored, judged as --p0)" : r.before || r.p0 ? "" : "  (no --before: patch = flat-UV faces only, paleNew not measured)"));
    if (!argv.includes("--quiet") && r.top.length) console.log("    worst seams: " + r.top.map((t) => `${t.kind} ${t.bone} dE${t.dE} ${t.px}px ${t.cm}cm`).join(" | "));
  }
  if (opt("--json")) fs.writeFileSync(opt("--json"), JSON.stringify(res.map(({ cells, ...r }) => r), null, 1));
  if (opts.sheet && res.length) { writeSeamSheet(res, opt("--sheet"), (r) => { const a = opts.albedo || r.albedoFile; return a ? readAlbedo(a) : loadAlbedo(r.id); }); console.log("wrote", opt("--sheet")); }
  process.exitCode = res.some((r) => r.over.length) ? 1 : 0;
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main();
