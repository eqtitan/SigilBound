// The shoulder wrap of a cape, built from the hero's own body (no generation): Ashmira's card shows a band over the collarbones
// between two gold clasps and cloth over both shoulders and the outer upper arms; the generated cape was a sheet on her back.
// A ring of columns runs from a neckline curve to a hem curve (bind space, left side given, right side mirrored), is drawn
// taut over the body and the cape's own top, stays OFF m outside both, and takes the weights of what it lies on, so it follows
// the arms like skin and the cape's first joints like cloth. Two layers (outer, inner) with closed edges, one material.
// The texture is painted into an unused block of the atlas: folds in the cape's own colours, a gold patch for the clasps.
//   node shoulder_cape.mjs HERO [IN.glb OUT.glb ALBEDO_IN.jpg ALBEDO_OUT.png]     (heroes_hd/ in place by default)
// Run after the last albedo step (it writes JPEG q84 itself: jpeg-js keeps the sb-tex-v1 mark, so compress-textures.py skips it), before forearm_twist.mjs and bake-maps.mjs.
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import jpeg from "jpeg-js"; import { PNG } from "pngjs";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const HERE = path.dirname(fileURLToPath(import.meta.url)), [id, IN, OUT, AIN, AOUT] = process.argv.slice(2), HD = path.join(HERE, "heroes_hd");
const CFG = {
  ashmira: {
    // neckline and hem, front centre -> left shoulder -> back centre: [x, y, z] (front = +z)
    neck: [[0, 1.480, .095], [.040, 1.484, .084], [.062, 1.490, .068], [.066, 1.500, .050], [.066, 1.506, .038], [.066, 1.510, .028], [.066, 1.512, .018], [.064, 1.512, .004], [.058, 1.508, -.015], [.040, 1.500, -.040], [0, 1.494, -.055]],
    hem: [[0, 1.440, .120], [.048, 1.434, .118], [.088, 1.418, .118], [.140, 1.385, .122], [.195, 1.372, .112], [.250, 1.392, .108], [.290, 1.450, .055], [.275, 1.400, -.012], [.215, 1.335, -.085], [.120, 1.285, -.150], [0, 1.262, -.175]],
    clasp: { col: 2, row: 0.55, r: 0.021 },
    cape: [1024, 0, 1536, 512], cloth: [1030, 774, 1440, 1018], gold: [1450, 780, 1526, 856],   // atlas px: the cape's image, the free block
  },
}[id];
if (!CFG) throw Error("no shoulder wrap for " + id);
const OFF = 0.011, THICK = 0.005, FOLD = 0.0035, HC = 28, NR = 11, NC = HC * 2;
const src = IN || path.join(HD, `SB_Hero_${id}_HD.glb`), dst = OUT || src, albIn = AIN || path.join(HD, `SB_Hero_${id}_HD_albedo.jpg`), albOut = AOUT || albIn;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const att = (s) => prim.getAttribute(s), nv = att("POSITION").getCount(), el = (s) => { const a = att(s); return Array.from({ length: nv }, (_, i) => a.getElement(i, [])); };
const P = el("POSITION"), N = el("NORMAL"), UV = el("TEXCOORD_0"), J = el("JOINTS_0"), W = el("WEIGHTS_0"), idx = prim.getIndices().getArray();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const img = jpeg.decode(fs.readFileSync(albIn), { maxMemoryUsageInMB: 2048 }), AW = img.width, AH = img.height, px = (u, v) => { const i = (Math.min(AH - 1, (v * AH) | 0) * AW + Math.min(AW - 1, (u * AW) | 0)) * 4; return [img.data[i], img.data[i + 1], img.data[i + 2]]; };
if (UV.some(([u, v]) => u * 1536 > CFG.cloth[0] && v * 1024 > CFG.cloth[1])) { console.log(`${id}: has a shoulder wrap already`); process.exit(0); }
const add = (a, b, s = 1) => [a[0] + b[0] * s, a[1] + b[1] * s, a[2] + b[2] * s], sub = (a, b) => add(a, b, -1), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], len = (a) => Math.hypot(...a), norm = (a) => { const l = len(a) || 1; return a.map((x) => x / l); };
// what it lies on: skin and suit round the shoulders, and the outer side of the cape's top; not hair, hands or the face
const inCape = (v) => UV[v][0] * 1536 > CFG.cape[0] && UV[v][1] * 1024 < CFG.cape[3];
const tris = [];
for (let t = 0; t < idx.length; t += 3) {
  const f = [idx[t], idx[t + 1], idx[t + 2]], c = [0, 1, 2].map((r) => (P[f[0]][r] + P[f[1]][r] + P[f[2]][r]) / 3);
  if (c[1] < 1.15 || c[1] > 1.56 || Math.abs(c[0]) > 0.42) continue;
  const n = norm(cross(sub(P[f[1]], P[f[0]]), sub(P[f[2]], P[f[0]])));
  if (inCape(f[0])) { if (n[2] > 0.05) continue; tris.push({ f, n, cape: true }); continue; }
  if (UV[f[0]][0] * 1536 > 1024) continue;   // props
  const dom = f.some((v) => { let b = 0; for (let k = 1; k < 4; k++) if (W[v][k] > W[v][b]) b = k; return /^(Head|hand|thumb|index|lowerarm)/.test(jn[J[v][b]]); }); if (dom) continue;
  const [r, , b] = px((UV[f[0]][0] + UV[f[1]][0] + UV[f[2]][0]) / 3, (UV[f[0]][1] + UV[f[1]][1] + UV[f[2]][1]) / 3); if (c[1] > 1.43 && b > r * 0.8 || c[1] > 1.505 && Math.abs(c[0]) > 0.085) continue;   // blue hair on the shoulders
  tris.push({ f, n, cape: false });
}
const closest = (p, a, b, c) => {   // closest point on a triangle, as barycentric weights (Ericson)
  const ab = sub(b, a), ac = sub(c, a), ap = sub(p, a), d1 = dot(ab, ap), d2 = dot(ac, ap); if (d1 <= 0 && d2 <= 0) return [1, 0, 0];
  const bp = sub(p, b), d3 = dot(ab, bp), d4 = dot(ac, bp); if (d3 >= 0 && d4 <= d3) return [0, 1, 0];
  const vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) { const v = d1 / (d1 - d3); return [1 - v, v, 0]; }
  const cp = sub(p, c), d5 = dot(ab, cp), d6 = dot(ac, cp); if (d6 >= 0 && d5 <= d6) return [0, 0, 1];
  const vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) { const w = d2 / (d2 - d6); return [1 - w, 0, w]; }
  const va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { const w = (d4 - d3) / (d4 - d3 + (d5 - d6)); return [0, 1 - w, w]; }
  const q = 1 / (va + vb + vc); return [1 - vb * q - vc * q, vb * q, vc * q];
};
const near = (p, list = tris) => { let best = null, bd = Infinity; for (const t of list) { const [a, b, c] = t.f.map((v) => P[v]); if (Math.abs(a[0] - p[0]) > 0.16 || Math.abs(a[1] - p[1]) > 0.16) continue; const w = closest(p, a, b, c), q = add(add(a.map((x) => x * w[0]), b, w[1]), c, w[2]), d = len(sub(p, q)); if (d < bd) { bd = d; best = { t, w, q, d }; } } return best; };
const push = (p, off) => {   // outside the body AND outside the cape
  for (const cape of [false, true]) { const h = near(p, cape ? capeT : bodyT); if (!h) continue; const n = h.t.n, s = dot(sub(p, h.q), n); if (cape && (h.d > 0.12 || p[2] > -0.02)) continue; if (s < off && (s > -0.07)) p = add(p, n, off - s); }
  return p;
};
const bodyT = tris.filter((t) => !t.cape), capeT = tris.filter((t) => t.cape);
// columns: Catmull-Rom through the given curves, front centre (0) to back centre (HC), mirrored
const key = (c, x) => { const n = c.length - 1, i = Math.min(n - 1, Math.floor(x)), t = x - i, g = (k) => (k < 0 ? [-c[-k][0], c[-k][1], c[-k][2]] : k > n ? [-c[2 * n - k][0], c[2 * n - k][1], c[2 * n - k][2]] : c[k]); const [a, b, d, e] = [g(i - 1), g(i), g(i + 1), g(i + 2)]; return [0, 1, 2].map((r) => 0.5 * (2 * b[r] + (d[r] - a[r]) * t + (2 * a[r] - 5 * b[r] + 4 * d[r] - e[r]) * t * t + (3 * b[r] - a[r] - 3 * d[r] + e[r]) * t * t * t)); };
const K = CFG.neck.length - 1; let G = [];
for (let c = 0; c <= HC; c++) { const x = (c / HC) * K, a = key(CFG.neck, x), b = key(CFG.hem, x), col = []; const out = norm([b[0], 0.9 * Math.min(1, b[0] / 0.2), b[2] - 0.03]); for (let r = 0; r < NR; r++) { const s = r / (NR - 1); col.push(push(add(add(a.map((q) => q * (1 - s)), b, s), out, 0.10 * Math.sin(Math.PI * s)), OFF)); } G.push(col); }
const neck0 = G.map((col) => col[0]);
for (let it = 0; it < 160; it++) {
  const Q = G.map((col, c) => col.map((p, r) => {
    if (r === 0) return neck0[c];
    const L = c ? G[c - 1][r] : [-G[1][r][0], G[1][r][1], G[1][r][2]], R = c < HC ? G[c + 1][r] : [-G[HC - 1][r][0], G[HC - 1][r][1], G[HC - 1][r][2]];
    if (r === NR - 1) { const m = add(L, R).map((q) => q / 2); return add(p.map((q) => q * 0.92), m, 0.08); }   // the hem stays, only its kinks relax
    const m = [0, 1, 2].map((k) => (L[k] + R[k]) * 0.15 + (col[r - 1][k] + col[r + 1][k]) * 0.35); return add(p.map((q) => q * 0.4), m, 0.6);
  }));
  G = Q.map((col, c) => col.map((p, r) => { const q = r && (it % 4 === 3 || it > 150) ? push(p, OFF) : p; return c === 0 || c === HC ? [0, q[1], q[2]] : q; }));
}
// the ring: front centre, left side, back centre, right side
const ring = (c, r) => (c <= HC ? G[c][r] : [-G[NC - c][r][0], G[NC - c][r][1], G[NC - c][r][2]]), wrapC = (c) => (c + NC) % NC;
// folds: they run round the neck, gather at the clasps and die out at the hem
const claspC = (CFG.clasp.col / K) * HC, fold = (c, s) => { const h = c <= HC ? c : NC - c, x = h / HC, g = 1 - Math.exp(-(((h - claspC) / 2.2) ** 2)); return Math.sin(2 * Math.PI * (3.2 * s + 0.35 * Math.sin(Math.PI * x * 1.3) - 0.15)) * Math.sin(Math.PI * Math.min(1, s * 1.15 + 0.08)) * (0.45 + 0.55 * g); };
const nrm = (g) => Array.from({ length: NC }, (_, c) => Array.from({ length: NR }, (_, r) => norm(cross(sub(g(wrapC(c + 1), r), g(wrapC(c - 1), r)), sub(g(c, Math.min(NR - 1, r + 1)), g(c, Math.max(0, r - 1)))))));
let n0 = nrm(ring); const sign = dot(n0[(HC / 2) | 0][4], [0.2, 1, 0]) > 0 ? 1 : -1;
const O = Array.from({ length: NC }, (_, c) => Array.from({ length: NR }, (_, r) => add(ring(c, r), n0[c][r], sign * FOLD * (1 + fold(c, r / (NR - 1)))))), n1 = nrm((c, r) => O[c][r]).map((col) => col.map((n) => n.map((x) => x * sign)));
// weights: of the surface under each point, then relaxed over the cloth
const bar = (p) => { const back = p[2] < -0.04, h = near(p, back ? tris : bodyT), w = new Map(); h.t.f.forEach((v, k) => { for (let q = 0; q < 4; q++) if (W[v][q] > 0) w.set(J[v][q], (w.get(J[v][q]) || 0) + W[v][q] * h.w[k]); }); return w; };
let WG = O.map((col) => col.map(bar));
for (const [, m] of WG.flat().entries()) for (const j of [...m.keys()]) if (/^(Head|lowerarm|hand)/.test(jn[j])) { const t = jn.indexOf(/^Head/.test(jn[j]) ? "neck_01" : "upperarm_" + jn[j].slice(-1)); m.set(t, (m.get(t) || 0) + m.get(j)); m.delete(j); }
for (let it = 0; it < 6; it++) WG = WG.map((col, c) => col.map((m, r) => { const o = new Map(), acc = (q, f) => { for (const [j, x] of q) o.set(j, (o.get(j) || 0) + x * f); }; acc(m, 0.5); const nb = [WG[wrapC(c - 1)][r], WG[wrapC(c + 1)][r], WG[c][Math.max(0, r - 1)], WG[c][Math.min(NR - 1, r + 1)]]; nb.forEach((q) => acc(q, 0.125)); return o; }));
const top4 = (m) => { const t = [...m].sort((a, b) => b[1] - a[1]).slice(0, 4), s = t.reduce((a, [, x]) => a + x, 0); while (t.length < 4) t.push([0, 0]); return [t.map(([j]) => j), t.map(([, x]) => x / s)]; };
const V = { P: [], N: [], UV: [], J: [], W: [] }, F = [], vert = (p, n, uv, jw) => { V.P.push(p); V.N.push(n); V.UV.push(uv); V.J.push(jw[0]); V.W.push(jw[1]); return nv + V.P.length - 1; };
const [cx0, cy0, cx1, cy1] = CFG.cloth, uvc = (c, r) => { const h = c <= HC ? c / HC : (NC - c) / HC; return [(cx0 + 3 + h * (cx1 - cx0 - 6)) / 1536, (cy0 + 3 + (r / (NR - 1)) * (cy1 - cy0 - 6)) / 1024]; };
const face = (a, b, c, want) => { const q = (i) => (i < nv ? P[i] : V.P[i - nv]), n = cross(sub(q(b), q(a)), sub(q(c), q(a))); F.push(...(dot(n, want) >= 0 ? [a, b, c] : [a, c, b])); };
const outer = [], inner = [];
for (let c = 0; c < NC; c++) { outer.push([]); inner.push([]); for (let r = 0; r < NR; r++) { const w = top4(WG[c][r]), n = n1[c][r]; outer[c].push(vert(O[c][r], n, uvc(c, r), w)); inner[c].push(vert(add(O[c][r], n, -THICK), n.map((x) => -x), uvc(c, r), w)); } }
for (let c = 0; c < NC; c++) for (let r = 0; r < NR - 1; r++) { const d = wrapC(c + 1), n = n1[c][r]; face(outer[c][r], outer[d][r], outer[d][r + 1], n); face(outer[c][r], outer[d][r + 1], outer[c][r + 1], n); const m = n.map((x) => -x); face(inner[c][r], inner[d][r], inner[d][r + 1], m); face(inner[c][r], inner[d][r + 1], inner[c][r + 1], m); }
for (const r of [0, NR - 1]) for (let c = 0; c < NC; c++) { const d = wrapC(c + 1), w = sub(O[c][r], O[c][r ? r - 1 : 1]); face(outer[c][r], outer[d][r], inner[d][r], w); face(outer[c][r], inner[d][r], inner[c][r], w); }
// the clasps: oval domes, rigid on the weights of the spot they sit on
const [gx0, gy0, gx1, gy1] = CFG.gold, R = CFG.clasp.r;
for (const c of [Math.round(claspC), NC - Math.round(claspC)]) {
  const r = Math.round(CFG.clasp.row * (NR - 1)), n = n1[c][r], at = add(O[c][r], n, 0.001), up = norm(sub([0, 1, 0], n.map((x) => x * n[1]))), side = cross(up, n), w = top4(WG[c][r]);
  const S = 14, rings = [[1, 0], [0.92, 0.45], [0.62, 0.85], [0.0, 1]], id2 = rings.map(([a, h]) => Array.from({ length: a ? S : 1 }, (_, k) => { const t = (k / S) * 2 * Math.PI, e = [Math.cos(t) * a, Math.sin(t) * a], p = add(add(add(at, side, e[0] * R * 0.82), up, e[1] * R), n, h * R * 0.5 - 0.002), q = norm(add(add(n.map((x) => x * (0.25 + h)), side, e[0] * (1.1 - h * 0.6)), up, e[1] * (1.1 - h * 0.6))); return vert(p, q, [((gx0 + gx1) / 2 + e[0] * (gx1 - gx0) * 0.46) / 1536, ((gy0 + gy1) / 2 - e[1] * (gy1 - gy0) * 0.46) / 1024], w); }));
  for (let q = 0; q < 3; q++) for (let k = 0; k < S; k++) { const l = (k + 1) % S, A = id2[q], B = id2[q + 1]; if (B.length === 1) face(A[k], A[l], B[0], n); else { const o = sub(V.P[A[k] - nv], at); face(A[k], A[l], B[l], add(o, n, R)); face(A[k], B[l], B[k], add(o, n, R)); } }
}
// one vertex per corner with the face's normal, like the generated body: prepare-models.mjs (weld-hd.mjs) smooths and welds a hero only
// while at least 90% of the triangles are flat; 2604 smooth ones took her under it, so she shipped faceted and without a LOD1 (L251)
{ const Q = { P: [], N: [], UV: [], J: [], W: [] };
  for (let t = 0; t < F.length; t += 3) { const f = [F[t], F[t + 1], F[t + 2]].map((i) => i - nv), n = norm(cross(sub(V.P[f[1]], V.P[f[0]]), sub(V.P[f[2]], V.P[f[0]]))); f.forEach((i, k) => { for (const q of ["P", "UV", "J", "W"]) Q[q].push(V[q][i]); Q.N.push(n); F[t + k] = nv + Q.P.length - 1; }); }
  Object.assign(V, Q); }
// write: same attribute types as the model; morph targets stay zero on the new vertices
const ext = (a, rows) => { const A = a.getArray(), q = a.getNormalized() ? { Int16Array: 32767, Uint16Array: 65535, Uint8Array: 255, Int8Array: 127 }[A.constructor.name] : 0, f = rows.flat().map((x) => (q ? Math.round(x * q) : x)), o = new A.constructor(A.length + f.length); o.set(A); o.set(f, A.length); a.setArray(o); };
ext(att("POSITION"), V.P); ext(att("NORMAL"), V.N); ext(att("TEXCOORD_0"), V.UV); ext(att("JOINTS_0"), V.J); ext(att("WEIGHTS_0"), V.W);
for (const t of prim.listTargets()) for (const s of t.listSemantics()) ext(t.getAttribute(s), V.P.map(() => [0, 0, 0]));
const total = nv + V.P.length, IA = total > 65535 ? Uint32Array : idx.constructor, ni = new IA(idx.length + F.length); ni.set(idx); ni.set(F, idx.length); prim.getIndices().setArray(ni);
if (process.env.DBG) for (const c of [0, 7, 14, 18, 22, HC]) console.log(c, G[c].map((p) => p.map((x) => x.toFixed(3)).join(",")).join("  "));
await io.write(dst, doc);
// the texture: the cape's own dark, middle and light tones
const sc = AW / 1536, lum = []; for (let y = CFG.cape[1] + 120; y < CFG.cape[3] - 60; y += 3) for (let x = CFG.cape[0] + 130; x < CFG.cape[2] - 130; x += 3) { const q = px(x / 1536, y / 1024); lum.push([q[0] * 0.21 + q[1] * 0.72 + q[2] * 0.07, q]); }
lum.sort((a, b) => a[0] - b[0]); const tone = (f) => { const i = (f * (lum.length - 1)) | 0, s = lum.slice(Math.max(0, i - 40), i + 40); return [0, 1, 2].map((k) => s.reduce((a, q) => a + q[1][k], 0) / s.length); }, T = [tone(0.04), tone(0.5), tone(0.97)];
const set = (x, y, q) => { const i = (y * AW + x) * 4; for (let k = 0; k < 3; k++) img.data[i + k] = Math.max(0, Math.min(255, q[k])); }, mix = (a, b, t) => a.map((x, k) => x + (b[k] - x) * t);
for (let y = Math.round(768 * sc); y < AH; y++) for (let x = Math.round(1024 * sc); x < AW; x++) {
  const X = x / sc, Y = y / sc; if (X > cx1 + 4 && (Y < gy0 - 4 || Y > gy1 + 4)) { set(x, y, T[1]); continue; }
  if (X > cx1 + 4) { const a = (X - (gx0 + gx1) / 2) / ((gx1 - gx0) * 0.46), b = (Y - (gy0 + gy1) / 2) / ((gy1 - gy0) * 0.46), r = Math.hypot(a, b), l = Math.max(0, Math.min(1, 0.62 - 0.32 * a * 0.6 - 0.42 * b - 0.25 * Math.max(0, r - 0.55) + (r > 0.72 && r < 0.8 ? -0.13 : 0))); set(x, y, l < 0.5 ? mix([88, 56, 20], [196, 146, 62], l * 2) : mix([196, 146, 62], [250, 222, 150], l * 2 - 1)); continue; }
  const h = Math.max(0, Math.min(1, (X - cx0 - 3) / (cx1 - cx0 - 6))) * HC, s = Math.max(0, Math.min(1, (Y - cy0 - 3) / (cy1 - cy0 - 6))), f = fold(h, s), fine = 0.12 * Math.sin(2 * Math.PI * (7.3 * s + 0.2 * h)) * Math.sin(Math.PI * s);
  let l = 0.48 + 0.5 * f + fine - (s > 0.955 ? 0.25 : 0) - 0.18 * Math.exp(-(((h - claspC) / 1.6) ** 2)); l = Math.max(0, Math.min(1, l)); set(x, y, l < 0.5 ? mix(T[0], T[1], l * 2) : mix(T[1], T[2], l * 2 - 1));
}
// the undersides of the hair tips carry skin colour from the generator; against the cloth they read as red shards: outside the neck,
// above the shoulders, a red texel takes the hair's colour at its own brightness
let tips = 0;
for (let t = 0; t < idx.length; t += 3) {
  const f = [idx[t], idx[t + 1], idx[t + 2]]; if (UV[f[0]][0] * 1536 > 1024 || !f.every((v) => Math.abs(P[v][0]) > 0.072 && Math.abs(P[v][0]) < 0.3 && P[v][1] > 1.485 && P[v][1] < 1.6) || f.reduce((q, v) => q + Math.abs(P[v][0]), 0) < 0.25) continue;
  const q = f.map((v) => [UV[v][0] * AW, UV[v][1] * AH]), D = (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (q[1][1] - q[0][1]); if (!D) continue;
  for (let y = Math.floor(Math.min(...q.map((a) => a[1]))) - 1; y <= Math.max(...q.map((a) => a[1])) + 1; y++) for (let x = Math.floor(Math.min(...q.map((a) => a[0]))) - 1; x <= Math.max(...q.map((a) => a[0])) + 1; x++) {
    const X = x + 0.5 - q[0][0], Y = y + 0.5 - q[0][1], u = (X * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * Y) / D, v = ((q[1][0] - q[0][0]) * Y - X * (q[1][1] - q[0][1])) / D, e = 1.2 / Math.sqrt(Math.abs(D)); if (u < -e || v < -e || u + v > 1 + e) continue;
    const [r, g, b] = px((x + 0.5) / AW, (y + 0.5) / AH); if (r < b * 1.1) continue; const l = Math.max(0.6, Math.min(1.1, (r * 0.4 + g * 0.5 + b * 0.1) / 70)); set(x, y, [44 * l, 52 * l, 104 * l]); tips++;
  }
}
if (albOut.endsWith(".png")) { const p = new PNG({ width: AW, height: AH }); p.data = Buffer.from(img.data); fs.writeFileSync(albOut, PNG.sync.write(p)); } else fs.writeFileSync(albOut, jpeg.encode(img, 84).data);
console.log(`${id}: shoulder wrap ${F.length / 3} triangles, ${V.P.length} vertices (${total} in all), ${tips} hair-tip texels from skin to hair colour, clasps at ${O[Math.round(claspC)][Math.round(CFG.clasp.row * (NR - 1))].map((x) => x.toFixed(3)).join(" ")}`);
