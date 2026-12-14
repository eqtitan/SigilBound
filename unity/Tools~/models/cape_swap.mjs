// Give a hero a separate cape over its fused one (gear physics, Vorgrim 2026-12-13, L304).
// The image-to-3D cape was one welded skin with the back and the tail: chained, it tore into strips in the roll however it
// was selected. So the fused cape is folded away instead of cut: every corner of it away from where it joins the body (and
// off the tail) moves onto its nearest join point with that body corner's weights (COLLAPSE), so its triangles shrink to
// slivers along the join, under the new cape, and no edge opens. Tried before (review 2026-12-13): removing it opened 9 m of
// edges the tear check counts; squashing it still let it move through the new cloth with the hips (a black patch mid-back);
// letting it ride the cape's chains (RIDE, COLLAPSE=0) stretched its join into long black needles in the roll. The new cape is
// a sheet cut to the approved cape image's outline (blenderforge/cape_sheet.py), draped a little out from the body down to
// the ankle (CAPE_HEM), two skins (outside: the image; underside: the image darkened) closed by a rim, on the cape chains
// physics_rig made, whose joints are moved onto the sheet and spread evenly from the root to the hem. It shares no corner
// with the body, so it swings without tearing. Everything is written as a flat-shaded soup like the hero, so weld-hd.mjs still
// welds it and makes its LODs.
// Weights: the two nearest chains by x, the two nearest joints along each by height; into the upper back bone above the
// chain roots. Texture: every map is padded on the right by a quarter (old texels stay pixel-exact, u scaled by 0.8); the
// cape lives in that column. Normal map flat there, ao white, glow from the ember pixels.
// Usage: node cape_swap.mjs PRE.glb CHAINED.glb MASK.json SHEET.json CAPE_IMAGE.png TEXDIR OUTDIR HERO
//   PRE = the hero before physics_rig (its weights come back on the fused cape), CHAINED = physics_rig --part cape output
//   (same vertices, plus the chain joints), MASK = the fused cape's vertex indices.
import fs from "node:fs";
import path from "node:path";
import { NodeIO } from "@gltf-transform/core";
import sharp from "sharp";

const [preFile, src, maskFile, sheetFile, imgFile, texDir, outDir, hero] = process.argv.slice(2);
const CAPE = { top: +(process.env.CAPE_TOP ?? 1.32), hem: +(process.env.CAPE_HEM ?? 0.12), width: 0.85 };                     // metres, rest pose
const RIGID = "spine_03", BLEND = 0.06, Y_CUT = +(process.env.Y_CUT ?? -1), GAP = 0.03, UNDER_OFF = 0.006, DARK = 0.42;
const PADF = 0.25, US = 1 / (1 + PADF), C0 = US;                         // the new column: u in [C0, 1]
const RA = [C0, 0.0, 1.0, 0.56], RB = [C0, 0.58, C0 + (1 - C0) * 0.5, 0.86]; // outside / underside rects (u0, v0, u1, v1)
const NOT_BACK = /upperarm|lowerarm|forearm|hand|clavicle|thumb|index|middle|ring|pinky|weapon|sword|prop/i;
const io = new NodeIO();
const pre = await io.read(preFile), doc = await io.read(src);
const root = doc.getRoot();
const joints = root.listSkins()[0].listJoints(), J = joints.map((j) => j.getName());
const preJ = pre.getRoot().listSkins()[0].listJoints().map((j) => J.indexOf(j.getName()));
const prim = root.listMeshes()[0].listPrimitives()[0], pp = pre.getRoot().listMeshes()[0].listPrimitives()[0];
const A = Object.fromEntries(prim.listSemantics().map((s) => [s, prim.getAttribute(s)]));
const I = prim.getIndices().getArray(), nv = A.POSITION.getCount();
if (pp.getAttribute("POSITION").getCount() !== nv) throw new Error("PRE and CHAINED differ in vertex count");
const t4 = [0, 0, 0, 0], w4 = [0, 0, 0, 0], t3 = [0, 0, 0], t2 = [0, 0];
const inMask = new Uint8Array(nv); for (const i of JSON.parse(fs.readFileSync(maskFile, "utf8"))) inMask[i] = 1;
const tailW = (i) => { A.JOINTS_0.getElement(i, t4); A.WEIGHTS_0.getElement(i, w4); let c = 0; for (let k = 0; k < 4; k++) if (J[t4[k]] && J[t4[k]].startsWith("sb_3")) c += w4[k]; return c; };
const pos = (i) => { A.POSITION.getElement(i, t3); return [t3[0], t3[1], t3[2]]; };
const cl = (x) => Math.min(1, Math.max(0, x));
const inRect = (r, fx, fy, inset = 0.004) => [r[0] + inset + cl(fx) * (r[2] - r[0] - 2 * inset), r[1] + inset + cl(fy) * (r[3] - r[1] - 2 * inset)];

// 1) the fused cape: back on its old weights; its free-hanging lower part removed
const PJ = pp.getAttribute("JOINTS_0"), PW = pp.getAttribute("WEIGHTS_0"), restored = new Set();
const keep = [];
let removed = 0, kept = 0;
for (let t = 0; t < I.length; t += 3) {
  const tri = [I[t], I[t + 1], I[t + 2]];
  if (!tri.every((i) => inMask[i])) { keep.push(tri); continue; }
  const cy = tri.reduce((s, i) => s + pos(i)[1], 0) / 3;
  if (cy < Y_CUT && tri.every((i) => tailW(i) < 0.5)) { removed++; continue; }
  keep.push(tri); kept++; tri.forEach((i) => restored.add(i));
}
for (const i of restored) { PJ.getElement(i, t4); PW.getElement(i, w4); A.JOINTS_0.setElement(i, t4.map((j) => preJ[j])); A.WEIGHTS_0.setElement(i, w4); }

// the fused cape is bulky (a hand's width off the back at the hem): squashed toward its own inner side (SQUASH of its
// thickness kept) so the new cape cannot sink into it. Every vertex at a moved position moves the same way, the body's
// corners at the seams included, so no seam opens.
const SQUASH = +(process.env.SQUASH ?? 0.3), SC = 0.03, pkey = (p) => p.map((x) => Math.round(x * 1e4)).join(",");
const inner = new Map(), ckey = (x, y) => `${Math.floor(x / SC)},${Math.floor(y / SC)}`, maskPos = new Set();
for (let i = 0; i < nv; i++) if (inMask[i]) { const p = pos(i); if (p[1] > CAPE.top - 0.02) continue; maskPos.add(pkey(p)); const k = ckey(p[0], p[1]); if (!inner.has(k) || inner.get(k) < p[2]) inner.set(k, p[2]); }
const innerZ = (x, y) => { let z = -Infinity; for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) { const v = inner.get(ckey(x + dx * SC, y + dy * SC)); if (v !== undefined) z = Math.max(z, v); } return z; };
let squashed = 0; const movedV = new Uint8Array(nv);
const tailPos = new Set(); for (let i = 0; i < nv; i++) if (tailW(i) >= 0.3) tailPos.add(pkey(pos(i))); // the tail keeps its own shape and weights
for (let i = 0; i < nv; i++) { const p = pos(i); if (!maskPos.has(pkey(p)) || tailPos.has(pkey(p))) continue; const zi = innerZ(p[0], p[1]); if (!(zi > p[2])) continue;
  A.POSITION.setElement(i, [p[0], p[1], zi + (p[2] - zi) * SQUASH]); squashed++; movedV[i] = 1; }
{ // triangles with a moved corner take their new face normal (the soup keeps flat normals: weld-hd.mjs tells a soup by them)
  for (let t = 0; t < I.length; t += 3) { const tri = [I[t], I[t + 1], I[t + 2]]; if (!tri.some((i) => movedV[i])) continue;
    const [a, b, c] = tri.map(pos), u = b.map((x, k) => x - a[k]), v = c.map((x, k) => x - a[k]);
    const n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]], l = Math.hypot(...n);
    const NA = A.NORMAL.getArray(), q = A.NORMAL.getNormalized() ? { Int8Array: 127, Int16Array: 32767 }[NA.constructor.name] : 0; // setElement writes no normalized ints
    if (l > 1e-12) for (const i of tri) NA.set(n.map((x) => (q ? Math.round((x / l) * q) : x / l)), i * 3); } }

// 2) the sheet in metres, then draped: each point GAP behind the furthest-back part of the body at or above it
const sheet = JSON.parse(fs.readFileSync(sheetFile, "utf8"));
let u0 = Infinity, u1 = -Infinity, v0 = Infinity, v1 = -Infinity;
for (const [u, v] of sheet.verts) { u0 = Math.min(u0, u); u1 = Math.max(u1, u); v0 = Math.min(v0, v); v1 = Math.max(v1, v); }
const sx = CAPE.width / (u1 - u0), sy = (CAPE.top - CAPE.hem) / (v1 - v0), uc = (u0 + u1) / 2;
const SP = sheet.verts.map(([u, v]) => [(uc - u) * sx, CAPE.top - (v - v0) * sy]); // seen from the back: the image's left is the hero's left (+x)
const BC = 0.03, cols = new Map(), ck = (x) => Math.floor(x / BC), rk = (y) => Math.floor(y / BC);
for (const tri of keep) for (const i of tri) {
  A.JOINTS_0.getElement(i, t4); A.WEIGHTS_0.getElement(i, w4);
  let top = 0; for (let k = 1; k < 4; k++) if (w4[k] > w4[top]) top = k;
  if (NOT_BACK.test(J[t4[top]] || "")) continue;
  const p = pos(i); if (p[1] > CAPE.top + 0.05 || p[1] < CAPE.hem - 0.05) continue;
  const key = `${ck(p[0])},${rk(p[1])}`; if (!cols.has(key) || cols.get(key) > p[2]) cols.set(key, p[2]);
}
const drapeZ = (x, y) => { // furthest back (min z) of the body within 2 cells of x, at heights from y up to the top
  let z = Infinity;
  for (let r = rk(y); r <= rk(CAPE.top + 0.05); r++) for (let dx = -2; dx <= 2; dx++) { const v = cols.get(`${ck(x) + dx},${r}`); if (v !== undefined) z = Math.min(z, v); }
  return z - GAP;
};
let Z = SP.map(([x, y]) => drapeZ(x, y));
const finite = Z.filter(Number.isFinite); const zFall = finite.length ? Math.min(...finite) : -0.3;
Z = Z.map((z) => (Number.isFinite(z) ? z : zFall));
const nb = Array.from({ length: SP.length }, () => new Set());
for (const t of sheet.tris) for (const a of t) for (const b of t) if (a !== b) nb[a].add(b);
const Zt = Z.slice(); // smooth the folds out of the drape, never forward of it
for (let pass = 0; pass < 8; pass++) { const o = Z.slice(); for (let i = 0; i < Z.length; i++) { let s = 0; for (const j of nb[i]) s += o[j]; if (nb[i].size) Z[i] = Math.min(Zt[i], s / nb[i].size); } }
const P = SP.map(([x, y], i) => [x, y, Z[i]]);

// the chain joints onto the cape: physics_rig placed them on the old cape, up to 20 cm in front of the new one; cloth that
// far behind its bones swings like a board and lies under the floor when he lies down. Each joint keeps x, is spread evenly from
// the root down to the hem (the cape is longer than the old one) and takes the z of the sheet under it (mean of the nearest sheet points); its inverse bind matrix follows.
const inv4 = (m) => { // inverse of an affine column-major 4x4
  const [a, b, c, d, e, f, g, h, i] = [m[0], m[4], m[8], m[1], m[5], m[9], m[2], m[6], m[10]];
  const A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g, det = a * A + b * B + c * C;
  const r = [A, -(b * i - c * h), b * f - c * e, B, a * i - c * g, -(a * f - c * d), C, -(a * h - b * g), a * e - b * d].map((x) => x / det);
  const t = [m[12], m[13], m[14]], o = new Array(16).fill(0);
  for (let row = 0; row < 3; row++) { for (let col = 0; col < 3; col++) o[col * 4 + row] = r[row * 3 + col]; o[12 + row] = -(r[row * 3] * t[0] + r[row * 3 + 1] * t[1] + r[row * 3 + 2] * t[2]); }
  o[15] = 1; return o; };
const xf = (m, p) => [0, 1, 2].map((k) => m[k] * p[0] + m[4 + k] * p[1] + m[8 + k] * p[2] + m[12 + k]);
const sheetZ = (x, y) => { const d = P.map((p, i) => [(p[0] - x) ** 2 + (p[1] - y) ** 2, i]).sort((u, v) => u[0] - v[0]).slice(0, 6); return d.reduce((s, [, i]) => s + P[i][2], 0) / d.length + UNDER_OFF / 2; };
const ibm = root.listSkins()[0].getInverseBindMatrices(), ibmA = ibm.getArray();
let moved = 0, maxMove = 0;
for (let k = 20; k < 30; k++) for (let n = 0; ; n++) {
  const ix = J.indexOf(`sb_${k}_${n}`); if (ix < 0) break;
  const node = joints[ix], w = node.getWorldTranslation(), r0 = joints[J.indexOf(`sb_${k}_0`)].getWorldTranslation()[1];
  let nJ = 0; while (J.indexOf(`sb_${k}_${nJ}`) >= 0) nJ++;
  const y = r0 - (n * (r0 - CAPE.hem)) / nJ, target = [w[0], y, sheetZ(w[0], y)]; // spread evenly from the root to the hem
  const parent = node.getParentNode(), local = parent ? xf(inv4(parent.getWorldMatrix()), target) : target;
  node.setTranslation(local); maxMove = Math.max(maxMove, Math.hypot(target[1] - w[1], target[2] - w[2])); moved++;
}
for (let k = 20; k < 30; k++) for (let n = 0; ; n++) { const ix = J.indexOf(`sb_${k}_${n}`); if (ix < 0) break; ibmA.set(inv4(joints[ix].getWorldMatrix()), ix * 16); }
ibm.setArray(ibmA);

// chain weights: columns by root x, joints by height along each column
const chains = [];
for (let k = 20; k < 30; k++) { const js = []; for (let n = 0; ; n++) { const ix = J.indexOf(`sb_${k}_${n}`); if (ix < 0) break; js.push({ ix, p: joints[ix].getWorldTranslation() }); } if (js.length) chains.push(js); }
if (chains.length < 2) throw new Error("needs at least two cape chains (sb_2x) from physics_rig");
chains.sort((a, b) => a[0].p[0] - b[0].p[0]);
const along = (js, y) => { // tent weights over the joints, each leading the segment below it
  let s = js.length - 0.5;
  for (let n = 0; n < js.length - 1; n++) if (y >= js[n + 1].p[1]) { s = n + (js[n].p[1] - y) / (js[n].p[1] - js[n + 1].p[1]); break; }
  if (y > js[0].p[1]) s = 0;
  s = Math.min(js.length - 0.5, Math.max(0.5, s));
  const w = js.map((j, n) => Math.max(0, 1 - Math.abs(s - (n + 0.5)))), sum = w.reduce((a, b) => a + b, 0) || 1;
  return js.map((j, n) => [j.ix, w[n] / sum]).filter((e) => e[1] > 0);
};
const rj = J.indexOf(RIGID), xs = chains.map((c) => c[0].p[0]);
const weightsAt = ([x, y]) => {
  let a = 0; while (a < xs.length - 2 && x > xs[a + 1]) a++;
  const f = cl((x - xs[a]) / (xs[a + 1] - xs[a])), m = new Map(), add = (ix, w) => m.set(ix, (m.get(ix) || 0) + w);
  for (const [ix, w] of along(chains[a], y)) add(ix, w * (1 - f));
  for (const [ix, w] of along(chains[a + 1], y)) add(ix, w * f);
  const top = chains[a][0].p[1], r = cl((y - (top - BLEND)) / BLEND);
  for (const [ix, w] of m) m.set(ix, w * (1 - r)); if (r > 0) add(rj, r);
  const e = [...m].filter((q) => q[1] > 1e-4).sort((p, q) => q[1] - p[1]).slice(0, 4), s = e.reduce((q, p) => q + p[1], 0);
  while (e.length < 4) e.push([0, 0]);
  return { j: e.map((q) => q[0]), w: e.map((q) => q[1] / s) };
};

// the squashed under-layer rides the cape: below the cape's top it takes the cape's chain weights at its own (x, y),
// ramped in over RIDE so it stays behind the cloth in every pose instead of following the hips and thighs through it.
// Every corner at one position gets the same weights (no seam opens).
const RIDE = +(process.env.RIDE ?? 0.2), SEAM = +(process.env.SEAM ?? 0.12); let rode = 0;
// ...and in over SEAM from where the old cape joins the body (a corner shared with a body triangle): riding right up to
// that join stretched its triangles into long black needles in the roll (review 2026-12-13)
const seamPts = []; { const bodyPos = new Set(); for (let t = 0; t < I.length; t += 3) { const tri = [I[t], I[t + 1], I[t + 2]]; if (!tri.every((i) => inMask[i])) for (const i of tri) bodyPos.add(pkey(pos(i))); }
  const seen = new Set(); for (let i = 0; i < nv; i++) { if (!inMask[i]) continue; const p = pos(i), k = pkey(p); if (bodyPos.has(k) && !seen.has(k)) { seen.add(k); seamPts.push(p); } } }
const seamD = (p) => { let d = Infinity; for (const q of seamPts) d = Math.min(d, (p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 + (p[2] - q[2]) ** 2); return Math.sqrt(d); };
// COLLAPSE (default): every corner of the old cape away from the join (and off the tail) moves onto its nearest join point
// and takes that body corner's weights: its triangles shrink to slivers along the join, under the new cape, and no edge
// opens (removing them opened 9 m of edges; riding the cape stretched them into needles in the roll).
const COLLAPSE = (process.env.COLLAPSE ?? "1") !== "0"; let collapsed = 0;
if (COLLAPSE) { const seamW = new Map(); for (let i = 0; i < nv; i++) { if (inMask[i]) continue; const k = pkey(pos(i)); if (!seamW.has(k)) { A.JOINTS_0.getElement(i, t4); A.WEIGHTS_0.getElement(i, w4); seamW.set(k, [t4.slice(), w4.slice()]); } }
  const near = (p) => { let d = Infinity, b = null; for (const q of seamPts) { const e = (p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 + (p[2] - q[2]) ** 2; if (e < d) { d = e; b = q; } } return b; };
  for (let i = 0; i < nv; i++) { if (!movedV[i]) continue; const k = pkey(pos(i)); if (seamW.has(k)) continue; const q = near(pos(i)), w = seamW.get(pkey(q)); if (!w) continue;
    A.POSITION.setElement(i, q); A.JOINTS_0.setElement(i, w[0]); A.WEIGHTS_0.setElement(i, w[1]); collapsed++; } }
if (RIDE > 0 && !COLLAPSE) for (let i = 0; i < nv; i++) { if (!movedV[i]) continue; const p = pos(i), r = cl((CAPE.top - BLEND - p[1]) / RIDE) * cl(seamD(p) / SEAM); if (r <= 0) continue;
  A.JOINTS_0.getElement(i, t4); A.WEIGHTS_0.getElement(i, w4); const m = new Map();
  t4.forEach((j, k) => { if (w4[k] > 0) m.set(j, (m.get(j) || 0) + w4[k] * (1 - r)); });
  const c = weightsAt(p); c.j.forEach((j, k) => { if (c.w[k] > 0) m.set(j, (m.get(j) || 0) + c.w[k] * r); });
  const e = [...m].filter((q) => q[1] > 1e-4).sort((x, y) => y[1] - x[1]).slice(0, 4), sm = e.reduce((q, x) => q + x[1], 0);
  while (e.length < 4) e.push([0, 0]);
  A.JOINTS_0.setElement(i, e.map((q) => q[0])); A.WEIGHTS_0.setElement(i, e.map((q) => q[1] / sm)); rode++; }

// 3) two skins: outside (winding so the normal faces away from the body, -z) and underside (reversed, a few mm in)
const sub = (a, b) => a.map((x, k) => x - b[k]), cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
let flipOut = 0; for (const [a, b, c] of sheet.tris) flipOut += cross(sub(P[b], P[a]), sub(P[c], P[a]))[2];
const outT = sheet.tris.map(([a, b, c]) => (flipOut > 0 ? [a, c, b] : [a, b, c]));
const N = P.map(() => [0, 0, 0]);
for (const [a, b, c] of outT) { const n = cross(sub(P[b], P[a]), sub(P[c], P[a])); for (const i of [a, b, c]) for (let k = 0; k < 3; k++) N[i][k] += n[k]; }
for (const n of N) { const l = Math.hypot(...n) || 1; for (let k = 0; k < 3; k++) n[k] /= l; }
const newV = [];
// the image's opaque outline (its pixels are the sheet's coordinates)
const { data: ci, info: cinf } = await sharp(imgFile).ensureAlpha().raw().toBuffer({ resolveWithObject: true });
let ax0 = cinf.width, ax1 = 0, ay0 = cinf.height, ay1 = 0;
for (let y = 0; y < cinf.height; y++) for (let x = 0; x < cinf.width; x++) if (ci[(y * cinf.width + x) * 4 + 3] > 128) { ax0 = Math.min(ax0, x); ax1 = Math.max(ax1, x); ay0 = Math.min(ay0, y); ay1 = Math.max(ay1, y); }
if (Math.abs(ax1 - ax0 + 1 - (u1 - u0)) > 0.15 * (u1 - u0) || Math.abs(ay1 - ay0 + 1 - (v1 - v0)) > 0.15 * (v1 - v0)) console.warn( // cape_sheet.py OPEN 16 trims the thin hem points: up to ~12%
  "[cape_swap] the sheet and the image differ in extent; was the sheet cut from this image?");
const imgUV = (i) => [(sheet.verts[i][0] - ax0) / (ax1 - ax0 + 1), (sheet.verts[i][1] - ay0) / (ay1 - ay0 + 1)]; // by image pixel: an opened sheet is smaller than the image's outline
P.forEach((p, i) => { const [fx, fy] = imgUV(i); newV.push({ p, n: N[i], uv: inRect(RA, fx, fy), ...weightsAt(p) }); });
P.forEach((p, i) => { const [fx, fy] = imgUV(i); newV.push({ p: [p[0], p[1], p[2] + UNDER_OFF], n: N[i].map((x) => -x), uv: inRect(RB, fx, fy), ...weightsAt(p) }); });
const m = P.length, newT = [...outT.map((t) => t.map((i) => nv + i)), ...outT.map(([a, b, c]) => [nv + m + a, nv + m + c, nv + m + b])];
// the rim: the two skins stitched along the outline, so the cloth is closed (no open edge, no gap to see between them)
const edgeUse = new Map();
for (const [a, b, c] of outT) for (const [x, y] of [[a, b], [b, c], [c, a]]) { const k = x < y ? `${x},${y}` : `${y},${x}`; edgeUse.set(k, (edgeUse.get(k) || 0) + 1); }
let rim = 0;
for (const [a, b, c] of outT) for (const [x, y] of [[a, b], [b, c], [c, a]]) {
  if (edgeUse.get(x < y ? `${x},${y}` : `${y},${x}`) !== 1) continue;
  newT.push([nv + y, nv + x, nv + m + x], [nv + y, nv + m + x, nv + m + y]); rim++;
}

// 4) grown attributes; every old u into the left 80 %; the fused cape that stays takes the underside's texels, projected from the back
// the hero is a flat-shaded triangle soup (weld-hd.mjs welds and smooths the shipped copy only when at least 90 % of
// the triangles are): the cape is written the same way, three corners per triangle with the face normal
{ const sv = [];
  for (const t of newT) { const q = t.map((i) => newV[i - nv]), n = cross(sub(q[1].p, q[0].p), sub(q[2].p, q[0].p)), l = Math.hypot(...n) || 1;
    for (const v of q) sv.push({ ...v, n: n.map((x) => x / l) }); }
  newV.length = 0; newV.push(...sv); newT.length = 0; for (let k = 0; k < sv.length; k += 3) newT.push([nv + k, nv + k + 1, nv + k + 2]); }
const nt = nv + newV.length, idx = [];
for (const tri of keep) idx.push(...tri);
for (const tri of newT) idx.push(...tri);
const per = { POSITION: (v) => v.p, NORMAL: (v) => v.n, TEXCOORD_0: (v) => v.uv, JOINTS_0: (v) => v.j, WEIGHTS_0: (v) => v.w };
const MAXV = { Int8Array: 127, Uint8Array: 255, Int16Array: 32767, Uint16Array: 65535 };
for (const [s, acc] of Object.entries(A)) {
  const size = acc.getElementSize(), old = acc.getArray(), arr = new old.constructor(nt * size); arr.set(old);
  // normalized integer attributes (this hero: NORMAL int16, TEXCOORD_0 uint16) take values scaled to the type's range
  const q = acc.getNormalized() ? MAXV[old.constructor.name] : 0, enc = (v) => (q ? v.map((x) => Math.round(x * q)) : v);
  if (s === "TEXCOORD_0") {
    for (let i = 0; i < nv; i++) arr[i * 2] = Math.round(old[i * 2] * US);
    for (const i of restored) { const p = pos(i); if (p[1] > CAPE.top - 0.02) continue; arr.set(enc(inRect(RB, (CAPE.width / 2 - p[0]) / CAPE.width, (CAPE.top - p[1]) / (CAPE.top - CAPE.hem))), i * 2); }
  }
  newV.forEach((v, k) => arr.set(s === "JOINTS_0" ? v.j : enc(per[s](v)), (nv + k) * size));
  acc.setArray(arr);
}
prim.getIndices().setArray(nt > 65535 ? new Uint32Array(idx) : new Uint16Array(idx));

// 5) textures: each map padded on the right by a quarter, the cape painted into that column
fs.mkdirSync(outDir, { recursive: true });
const base = (s) => path.join(texDir, `SB_Hero_${hero}_HD_${s}`), out = (s) => path.join(outDir, `SB_Hero_${hero}_HD_${s}`);
const cw = ax1 - ax0 + 1, ch = ay1 - ay0 + 1, crop = Buffer.alloc(cw * ch * 3), rowAvg = [];
for (let y = 0; y < ch; y++) { let s = [0, 0, 0], n = 0; // transparent texels take their row's colour so the hem edges bleed cape
  for (let x = 0; x < cw; x++) { const o = ((y + ay0) * cinf.width + x + ax0) * 4; if (ci[o + 3] > 128) { s = s.map((v, k) => v + ci[o + k]); n++; } }
  const avg = n ? s.map((v) => v / n) : rowAvg[y - 1] || [20, 16, 16]; rowAvg.push(avg);
  for (let x = 0; x < cw; x++) { const o = ((y + ay0) * cinf.width + x + ax0) * 4, d = (y * cw + x) * 3; for (let k = 0; k < 3; k++) crop[d + k] = ci[o + 3] > 128 ? ci[o + k] : avg[k]; } }
const dark = Buffer.from(crop.map((v) => Math.round(v * DARK)));
const ember = (r, g, b) => r > 150 && r > g * 1.4 && r - b > 100; // the glowing sparks and hem
const glowCrop = Buffer.from(crop); for (let i = 0; i < cw * ch; i++) if (!ember(crop[i * 3], crop[i * 3 + 1], crop[i * 3 + 2])) glowCrop.set([0, 0, 0], i * 3);
const resized = (b, w, h) => sharp(b, { raw: { width: cw, height: ch, channels: 3 } }).resize(w, h, { fit: "fill" }).raw().toBuffer();
const paint = async (name, bg, fillA, fillB, keepSize) => {
  const img = sharp(base(name)).removeAlpha(), meta = await img.metadata(), W0 = meta.width, H = meta.height, W = Math.round(W0 * (1 + PADF));
  const old = await img.raw().toBuffer(), raw = Buffer.alloc(W * H * 3);
  for (let y = 0; y < H; y++) { old.copy(raw, y * W * 3, y * W0 * 3, (y + 1) * W0 * 3); for (let x = W0; x < W; x++) raw.set(bg, (y * W + x) * 3); }
  for (const [r, fill] of [[RA, fillA], [RB, fillB]]) {
    const x0 = Math.round(r[0] * W), y0 = Math.round(r[1] * H), w = Math.round(r[2] * W) - x0, h = Math.round(r[3] * H) - y0;
    if (!fill) continue; const patch = await fill(w, h);
    for (let y = 0; y < h; y++) patch.copy(raw, ((y0 + y) * W + x0) * 3, y * w * 3, (y + 1) * w * 3);
  }
  let o = sharp(raw, { raw: { width: W, height: H, channels: 3 } }); if (keepSize) o = sharp(await o.resize(W0, H, { fit: "fill" }).raw().toBuffer(), { raw: { width: W0, height: H, channels: 3 } }); // the AO map ships at its size (soft; u is scaled with the rest)

  const png = name.endsWith(".png") || /^(albedo|normal)\./.test(name); // albedo/normal: PNG for compress-textures.py
  await (png ? o.png() : o.jpeg({ quality: 95 })).toFile(out(name).replace(/\.jpg$/, png ? ".png" : ".jpg"));
  return [keepSize ? W0 : W, H];
};
const sizes = {};
sizes.albedo = await paint("albedo.jpg", rowAvg[Math.floor(ch * 0.3)].map((v) => Math.round(v * DARK)), (w, h) => resized(crop, w, h), (w, h) => resized(dark, w, h));
sizes.normal = await paint("normal.jpg", [128, 128, 255]);
sizes.ao = await paint("ao.jpg", [255, 255, 255], undefined, undefined, true);
sizes.glow = await paint("glow.png", [0, 0, 0], (w, h) => resized(glowCrop, w, h));
await io.write(path.join(outDir, `SB_Hero_${hero}_HD.glb`), doc);
const zr = [Math.min(...Z), Math.max(...Z)].map((z) => z.toFixed(2));
console.log(`[cape_swap] ${hero}: fused cape ${kept} triangles kept (${squashed} corners squashed to ${SQUASH}, ${rode} ride the cape, ${seamPts.length} seam points, ${collapsed} collapsed onto the join) (old weights, underside texels), ${removed} below the hips removed; new cape ${newT.length} triangles (two skins, ${rim} rim edges), ${newV.length} vertices, back z ${zr[0]}..${zr[1]}, ${moved} chain joints onto it (up to ${(maxMove * 100).toFixed(0)} cm); maps ${Object.entries(sizes).map(([k, [w, h]]) => `${k} ${w}x${h}`).join(", ")}`);
