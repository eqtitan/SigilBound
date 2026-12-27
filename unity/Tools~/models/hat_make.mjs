// Give a hero the hat from the portrait (2026-12-26). The kit heroes shared one straw hat, one cap and one skullcap in different
// colours. Takes the old hat off the head and builds a new one from hats.json: a crown (rings with a radius and a height, and a bend
// for a crooked tip) and a brim whose width and lift change round the head (tricorne, sou'wester, helmet). Rigid on the Head bone.
// Hair that would stand inside the new crown goes. hat_tile.py paints the hat into the atlas space the old one leaves free.
//
//   node hat_make.mjs cut  ID IN.glb OUT.glb
//   node hat_make.mjs make ID IN.glb OUT.glb TILE.json
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero } from "./tear_check.mjs";

const [mode, id, src, out, tileFile] = process.argv.slice(2);
const S = JSON.parse(fs.readFileSync(new URL("./hats.json", import.meta.url), "utf8"))[id]; if (!S) throw new Error("no hat for " + id);
const h = loadHero(src), bones = h.joints.map((j) => h.names[j]), BONE = bones.indexOf("Head"), nv = h.nv;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes()[0].listPrimitives()[0], I = prim.getIndices(), idx = I.getArray(), keep = [];
if (prim.getAttribute("POSITION").getCount() !== nv) throw new Error("vertex count");

const key = new Map(), rep = Int32Array.from({ length: nv }, (_, i) => { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); return key.get(k); });
const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]); par[find(rep[idx[t + 1]])] = a; par[find(rep[idx[t + 2]])] = a; }
const pc = new Map();
for (let i = 0; i < nv; i++) {
  const r = find(rep[i]), p = pc.get(r) || { n: 0, rigid: true, lo: [9, 9, 9], hi: [-9, -9, -9] }; pc.set(r, p); p.n++;
  for (let k = 0; k < 4; k++) if (h.W[i * 4 + k] > 0.02 && h.J[i * 4 + k] !== BONE) p.rigid = false;
  for (let k = 0; k < 3; k++) { const v = h.P[i * 3 + k]; p.lo[k] = Math.min(p.lo[k], v); p.hi[k] = Math.max(p.hi[k], v); }
}
// the old hat: loose pieces on the head that start above the eyes and span the head, or stand out in front of it (a lamp, a badge)
const isHat = (p) => {
  if (S.tail && p.rigid && p.hi[2] < -0.08 && p.lo[1] > 1.5) return true;                // a ponytail the portrait does not have
  const wide = p.hi[0] - p.lo[0], [x0, y0, z0] = p.lo, [x1, y1] = p.hi;
  if (S.veil && wide > 0.3 && y0 > 1.3 && y1 > 1.7) return true;                       // a veil hangs on the neck and back too
  if (!p.rigid || y1 < 1.725 || y0 < 1.66) return false;
  if (wide > 0.3 || (y0 > 1.695 && (wide > 0.15 || (y1 > 1.755 && z0 > 0.1)))) return true;
  return !!S.trim && (y0 > 1.745 || y1 > Math.max(S.trim, 1.83) || (y0 > 1.72 && (x0 > 0.08 || x1 < -0.08)));   // feathers, crests and leaves of the old hat
};
const gone = new Set(); for (const [r, p] of pc) if (isHat(p)) gone.add(r);
const Y = S.y ?? 1.762, tilt = S.tilt ?? 0.12, ZC = S.z ?? -0.016, RX = S.rx ?? 0.1, RZ = S.rz ?? 0.123, base = (z) => Y + tilt * (z - ZC);   // the hat sits a little back
const inside = (i) => { if (!S.crown) return false; const x = h.P[i * 3], y = h.P[i * 3 + 1], z = h.P[i * 3 + 2]; return h.J[i * 4] === BONE && y > base(z) + 0.012 && Math.hypot(x / RX, (z - ZC) / RZ) < 1.25; };
let hair = 0;
for (let t = 0; t < idx.length; t += 3) { const v = [idx[t], idx[t + 1], idx[t + 2]], p = pc.get(find(rep[v[0]])); if (gone.has(find(rep[v[0]]))) continue; if (v.every(inside) && p.hi[1] < 1.85) { hair++; continue; } keep.push(...v); }
console.log(`${id}: old hat ${gone.size} pieces, ${(idx.length - keep.length) / 3 - hair} triangles; ${hair} triangles of hair and scalp under the hat`);

const add = { POSITION: [], NORMAL: [], TEXCOORD_0: [], JOINTS_0: [], WEIGHTS_0: [] };
if (mode === "make" && S.crown) {
  const T = JSON.parse(fs.readFileSync(tileFile, "utf8")), M = S.around ?? 28;   // T.hat [u, v, w, h]: u round the head (front in the middle, mirrored), v 0..0.4 brim from the edge in, 0.4..1 crown up
  const [hu, hv, hw, hh] = T.hat, sheet = (rows, uv, flip) => {   // rows of points round the head; smooth, closed round
    const V = [], F = []; for (const [q, row] of rows.entries()) row.forEach((p, i) => V.push({ p, uv: uv(q, i), n: [0, 0, 0] })); const C = rows[0].length;
    for (let q = 0; q + 1 < rows.length; q++) for (let i = 0; i + 1 < C; i++) { const A = q * C + i, B = A + 1, D = A + C, E = D + 1; F.push([A, B, E], [A, E, D]); }
    if (flip) F.forEach((f) => f.reverse());
    const sum = new Map(), k = (p) => p.map((x) => Math.round(x * 1e5)).join(), good = [];
    for (const f of F) { const [a, b, c] = f.map((i) => V[i].p), e = b.map((x, i) => x - a[i]), g = c.map((x, i) => x - a[i]), n = [e[1] * g[2] - e[2] * g[1], e[2] * g[0] - e[0] * g[2], e[0] * g[1] - e[1] * g[0]]; if (Math.hypot(...n) < 1e-9) continue; good.push(f); for (const i of f) { const s = sum.get(k(V[i].p)) || [0, 0, 0]; sum.set(k(V[i].p), s.map((x, q) => x + n[q])); } }
    const b0 = nv + add.POSITION.length / 3; for (const v of V) { const n = sum.get(k(v.p)) || [0, 1, 0], l = Math.hypot(...n) || 1; add.POSITION.push(...v.p); add.NORMAL.push(...n.map((x) => x / l)); add.TEXCOORD_0.push(...v.uv); add.JOINTS_0.push(BONE, 0, 0, 0); add.WEIGHTS_0.push(1, 0, 0, 0); }
    for (const f of good) keep.push(...f.map((i) => b0 + i));
  };
  const ang = Array.from({ length: M + 1 }, (_, i) => -Math.PI + 2 * Math.PI * i / M), U = (i) => hu + hw * (1 - Math.abs(ang[i]) / Math.PI);
  const at = (a, r, y, dx = 0, dz = 0) => { const x = RX * r * Math.sin(a), z = ZC + RZ * r * Math.cos(a); return [x + dx, base(z) + y, z + dz]; };
  // crown: [radius, height, sideways, back] from the brim up
  const crown = S.crown, len = [0]; for (let i = 1; i < crown.length; i++) len.push(len[i - 1] + Math.hypot((crown[i][0] - crown[i - 1][0]) * 0.11, crown[i][1] - crown[i - 1][1]));
  const lobes = S.ribs ?? 0;
  sheet(crown.map(([r, y, dx, dz]) => ang.map((a) => at(a, r * (1 + lobes * (Math.abs(Math.cos(a * 4)) - 0.6)), y, dx, dz))), (q, i) => [U(i), hv + hh * (0.4 + 0.6 * len[q] / len[len.length - 1])]);
  // brim: width and lift round the head. kind says how
  const B = S.brim, up = (a) => (1 + Math.cos(3 * a)) / 2, back = (a) => (1 - Math.cos(a)) / 2, face = (a) => Math.min(1, Math.max(0, (Math.abs(a) - 0.72) / 0.22));
  const brim = (a, t) => {   // t 0 at the crown, 1 at the edge -> [metres out, metres up]
    if (B.kind === "tricorne") {   // the two front points sit out at the sides (80 degrees), short and turned up: the battle camera looks at the hero from there, and a flat point hides the whole face
      const q = Math.abs(a), P = 1.4, u = up(q < P ? q * 1.0472 / P : 1.0472 + (q - P) * 2.0944 / (Math.PI - P)) ** 0.8, fr = 1 - back(a) ** 2, w = B.w * (1 - 0.4 * fr);
      return [w * t * (1 - u) + B.w * u * 0.3 * Math.sin(Math.min(1, t * 1.4) * 1.57), u * B.lift * t ** 1.15 + (0.045 * fr - 0.012) * t * (1 - u)]; }
    if (B.kind === "drop") return [(B.w + (B.back ?? 0) * back(a) ** 1.5) * t, -(B.drop + (B.dropback ?? 0) * back(a)) * t ** 1.4];
    if (B.kind === "helmet") return [0.004 + 0.006 * t, -(0.018 + B.drop * face(a)) * t];
    return [B.w * t, (B.lift ?? 0) * t * t + (B.wave ?? 0) * Math.cos(2 * a + (B.turn ?? 0)) * t * t];
  };
  const steps = B.kind === "tricorne" ? [0, 0.2, 0.45, 0.72, 1] : B.kind === "helmet" ? [0, 0.3, 0.65, 1] : [0, 0.33, 0.68, 1], r0 = crown[0][0], y0 = crown[0][1], th = B.thick ?? 0.005;
  const row = (t, d) => ang.map((a) => { const [o, y] = brim(a, t), p = at(a, r0, y0); return [p[0] + Math.sin(a) * o, p[1] + y + d, p[2] + Math.cos(a) * o]; }), vB = (t) => hv + hh * 0.4 * (1 - t);
  if (B.kind === "helmet") { const inn = (t) => ang.map((a) => { const [o, y] = brim(a, t), p = at(a, r0, y0); return [p[0] + Math.sin(a) * (o - th), p[1] + y, p[2] + Math.cos(a) * (o - th)]; }); sheet(steps.map((t) => row(t, 0)).reverse(), (q, i) => [U(i), vB(steps[steps.length - 1 - q])]); sheet([inn(1), row(1, 0)], (q, i) => [U(i), vB(1)], false); sheet(steps.map(inn).reverse(), (q, i) => [U(i), vB(steps[steps.length - 1 - q])], true); }
  else { sheet(steps.map((t) => row(t, 0)).reverse(), (q, i) => [U(i), vB(steps[steps.length - 1 - q])]); sheet([row(1, -th), row(1, 0)], (q, i) => [U(i), vB(1)]); sheet(steps.map((t) => row(t, -th)).reverse(), (q, i) => [U(i), vB(steps[steps.length - 1 - q])], true); }
  // extras: rods and balls in the flat colours of the tile
  const tube = (rings, spot, n = 8) => { const [u, v] = T[spot]; const A = Array.from({ length: n + 1 }, (_, i) => 2 * Math.PI * i / n); sheet(rings.map(([c, r]) => A.map((a) => [c[0] + Math.sin(a) * r, c[1], c[2] + Math.cos(a) * r])), () => [u, v]); };
  if (S.candles) { const { n, r, y, h: H } = S.candles, N = 24, A = Array.from({ length: N + 1 }, (_, i) => 2 * Math.PI * i / N), c = (a, q, dy) => { const p = at(a, 1, y); return [Math.sin(a) * q, p[1] + dy, ZC + Math.cos(a) * q]; };
    const hoop = [[r - 0.007, -0.006], [r + 0.007, -0.006], [r + 0.007, 0.008], [r - 0.007, 0.008], [r - 0.007, -0.006]]; sheet(hoop.map(([q, dy]) => A.map((a) => c(a, q, dy))), () => T.dark);
    for (let i = 0; i < n; i++) { const a = 2 * Math.PI * i / n, p = c(a, r, 0), k = H * (1 + 0.25 * Math.cos(i * 2.4) + (i === 0 ? 0.35 : 0)), q = (y) => [p[0], p[1] + y, p[2]]; tube([[q(0.004), 0.016], [q(0.012), 0.011], [q(k), 0.0095], [q(k + 0.002), 0]], "light", 7); tube([[q(k), 0], [q(k + 0.01), 0.0065], [q(k + 0.018), 0.0055], [q(k + 0.04), 0]], "glow", 6); }
    for (let i = 0; i < 4; i++) { const a = Math.PI / 4 + i * Math.PI / 2, p = at(a, 0.98, 0.012), q = c(a, r, 0), s = 0.005; sheet([p, q].map((e) => [[-s, -s], [s, -s], [s, s], [-s, s], [-s, -s]].map(([m, w]) => [e[0] + Math.cos(a) * m, e[1] + w, e[2] - Math.sin(a) * m])), () => T.dark, false); } }
  if (S.lamp) { const [y, r] = S.lamp, p = at(0, crown[1][0], y), N = 12, A = Array.from({ length: N + 1 }, (_, i) => 2 * Math.PI * i / N), ring = (R, z) => A.map((a) => [Math.sin(a) * R, p[1] + Math.cos(a) * R, p[2] + z]);
    sheet([ring(r * 1.25, -0.02), ring(r * 1.25, 0.012), ring(r, 0.016)], () => T.dark, true); sheet([ring(r, 0.016), ring(r * 0.6, 0.023), ring(0, 0.026)], () => T.glow, true); }
  if (S.buckle) { const p = at(0, crown[0][0] * 0.985, crown[0][1] + S.buckle[0]), w = S.buckle[1], z = p[2] + 0.004; for (const [x, y, a, b] of [[0, w, w * 1.15, 0.004], [0, -w, w * 1.15, 0.004], [w, 0, 0.004, w], [-w, 0, 0.004, w]]) { const q = [[x - a, y - b], [x + a, y - b], [x + a, y + b], [x - a, y + b], [x - a, y - b]]; const f = (k, d) => q.map(([m, n]) => [m * k + x * (1 - k), p[1] + n * k + y * (1 - k), z + d]); sheet([f(1, -0.004), f(1, 0.004), f(0, 0.004)], () => T.light, false); } }
  // plumes and flames: a fan of curved, tapering strands that rise from the hat and curl over
  for (const f of S.plumes ?? []) { const a = (f.side ?? 0) * Math.PI / 180, o = at(a, f.on ?? 0.4, f.y), n = f.strands ?? 5, dir = ((f.to ?? 180) * Math.PI) / 180;
    for (let q = 0; q < n; q++) { const v = n > 1 ? q / (n - 1) - 0.5 : 0, L = f.len * (1 - 0.35 * Math.abs(v) - 0.12 * (q % 2)), R = f.rise * (1 + 0.25 * v), d = dir + v * (f.fan ?? 0.35), rows = [];
      for (let k = 0; k <= 7; k++) { const t = k / 7, out = L * t ** (f.lag ?? 1.3), y = R * Math.sin(Math.min(t * (f.curl ?? 2.3), 3.1)) + (f.sway ?? 0) * Math.sin(t * 7 + q * 2), r = k === 7 ? 0.0005 : f.r * (0.45 + 0.75 * Math.sin(Math.PI * Math.min(1, t * 0.9 + 0.12))); rows.push([[o[0] + Math.sin(d) * out, o[1] + y, o[2] + Math.cos(d) * out], r]); }
      tube(rows, q % 2 ? (f.spot2 ?? f.spot ?? "light") : (f.spot ?? "light"), 6); } }
  console.log(`${id}: new hat ${add.POSITION.length / 3} vertices`);
}
const more = add.POSITION.length / 3;
const grow = (acc, vals) => { const n = acc.getElementSize(), o = acc.getArray(), f = acc.getNormalized() ? { 1: o.constructor === Int8Array ? 127 : 255, 2: o.constructor === Int16Array ? 32767 : 65535 }[o.BYTES_PER_ELEMENT] : 1, b = new o.constructor(o.length + more * n); b.set(o); for (let i = 0; i < vals.length; i++) b[o.length + i] = f === 1 ? vals[i] : Math.round(vals[i] * f); acc.setArray(b); };
if (more) for (const s of prim.listSemantics()) { if (!add[s]) throw new Error(`${s} not handled`); grow(prim.getAttribute(s), add[s]); }
if (prim.listTargets().length) throw new Error("face shapes not handled");
const used = new Map(); for (const i of keep) if (!used.has(i)) used.set(i, used.size);
for (const s of prim.listSemantics()) { const a = prim.getAttribute(s), n = a.getElementSize(), o = a.getArray(), b = new o.constructor(used.size * n); for (const [i, j] of used) for (let k = 0; k < n; k++) b[j * n + k] = o[i * n + k]; a.setArray(b); }
I.setArray((used.size > 65535 ? Uint32Array : Uint16Array).from(keep.map((i) => used.get(i))));
await io.write(out, doc);
