// Give a hero the shield from the portrait (2026-12-26). The kit heroes all carried the same plank board, whatever their portrait showed.
// Takes the old shield off the left forearm and builds a new one: outline, size and curve from shields.json, with a raised rim, a real
// thickness and a back. It is rigid on the forearm bone, so it cannot stretch. shield_tile.py paints it from the portrait into the
// atlas space the old shield leaves free.
//
//   node shield_make.mjs cut  ID IN.glb OUT.glb              only takes the old shield off (shield_tile.py finds the free space from it)
//   node shield_make.mjs make ID IN.glb OUT.glb TILE.json    takes it off and builds the new one
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero } from "./tear_check.mjs";

const [mode, id, src, out, tileFile] = process.argv.slice(2);
const S = JSON.parse(fs.readFileSync(new URL("./shields.json", import.meta.url), "utf8"))[id]; if (!S) throw new Error("no shield for " + id);
const h = loadHero(src), bones = h.joints.map((j) => h.names[j]), BONE = bones.indexOf("lowerarm_l"), nv = h.nv;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes()[0].listPrimitives()[0], I = prim.getIndices(), idx = I.getArray(), keep = [];
if (prim.getAttribute("POSITION").getCount() !== nv) throw new Error("vertex count");

// the old shield: loose pieces rigid on the left forearm that lie outside the arm (the arm's own outside is at 1.53 m or lower)
const key = new Map(), rep = Int32Array.from({ length: nv }, (_, i) => { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); return key.get(k); });
const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]); par[find(rep[idx[t + 1]])] = a; par[find(rep[idx[t + 2]])] = a; }
const pc = new Map();
for (let i = 0; i < nv; i++) {
  const r = find(rep[i]), p = pc.get(r) || { n: 0, rigid: true, lo: [9, 9, 9], hi: [-9, -9, -9], c: [0, 0, 0] }; pc.set(r, p); p.n++;
  for (let k = 0; k < 4; k++) if (h.W[i * 4 + k] > 0.02 && h.J[i * 4 + k] !== BONE) p.rigid = false;
  for (let k = 0; k < 3; k++) { const v = h.P[i * 3 + k]; p.lo[k] = Math.min(p.lo[k], v); p.hi[k] = Math.max(p.hi[k], v); p.c[k] += v; }
}
const CUT = S.cut ?? 1.475, gone = new Set(), box = { lo: [9, 9, 9], hi: [-9, -9, -9] };
for (const [r, p] of pc) if (p.rigid && p.c[1] / p.n > CUT) { gone.add(r); for (let k = 0; k < 3; k++) { box.lo[k] = Math.min(box.lo[k], p.lo[k]); box.hi[k] = Math.max(box.hi[k], p.hi[k]); } }
for (let t = 0; t < idx.length; t += 3) if (!gone.has(find(rep[idx[t]]))) keep.push(idx[t], idx[t + 1], idx[t + 2]);
console.log(`${id}: old shield ${gone.size} pieces, ${(idx.length - keep.length) / 3} triangles, x ${box.lo[0].toFixed(2)}..${box.hi[0].toFixed(2)} y ${box.lo[1].toFixed(2)}..${box.hi[1].toFixed(2)} z ${box.lo[2].toFixed(2)}..${box.hi[2].toFixed(2)}`);

const add = { POSITION: [], NORMAL: [], TEXCOORD_0: [], JOINTS_0: [], WEIGHTS_0: [] };
if (mode === "make") {
  const T = JSON.parse(fs.readFileSync(tileFile, "utf8"));   // front [u, v, w, h], back [u, v, w, h], edge [u, v] in 0..1
  // outline in shield units: x to the right, y up, -1..1 both ways; the spec gives it in portrait pixels, for a part when the shield is mirrored
  const [x0, y0, x1, y1] = S.box, mx = S.sym.includes("x"), my = S.sym.includes("y");
  const unit = ([px, py]) => [mx ? (px - x1) / (x1 - x0) : (px - x0) / (x1 - x0) * 2 - 1, my ? (y1 - py) / (y1 - y0) : 1 - (py - y0) / (y1 - y0) * 2];
  let part = S.outline ? S.outline.map(unit) : [];
  if (S.round) { const n = 9; part = []; for (let i = 0; i <= n; i++) { const a = Math.PI / 2 * (1 + i / n); part.push([Math.cos(a), Math.sin(a)]); } }
  const flipY = (l) => l.concat(l.slice(0, -1).reverse().map(([x, y]) => [x, -y])), flipX = (l) => l.concat(l.slice(1, -1).reverse().map(([x, y]) => [-x, y]));
  if (my || S.round) part = flipY(part); if (mx || S.round) part = flipX(part);
  // the outline runs anticlockwise seen from the front (top, left, bottom, right)
  const line = []; part.forEach((p, i) => { const q = part[(i + 1) % part.length], l = Math.hypot((q[0] - p[0]) * S.size[0], (q[1] - p[1]) * S.size[1]) / 2, n = Math.max(1, Math.round(l / 0.09)); for (let k = 0; k < n; k++) line.push([p[0] + (q[0] - p[0]) * k / n, p[1] + (q[1] - p[1]) * k / n]); });
  const hw = S.size[0] / 2, hh = S.size[1] / 2, N = line.length, rim = S.rim ?? 0.03, up = S.rise ?? 0.014, th = S.thick ?? 0.022;
  const [fu, fv, fw, fh] = T.front, uvF = ([x, y]) => [fu + fw * (mx ? 1 - Math.abs(x) : (x + 1) / 2), fv + fh * (my ? 1 - Math.abs(y) : (1 - y) / 2)];
  const [bu, bv, bw, bh] = T.back, uvB = ([x, y]) => [bu + bw * (x + 1) / 2, bv + bh * (1 - y) / 2];
  // place on the arm: at rest the arm points along +x with the back of the arm up. turn 0 = the shield's top towards the hand
  // `face` turns it round the forearm from straight out of the back of the arm (0) towards the hero's front (90)
  const a = (S.turn ?? 180) * Math.PI / 180, g = (S.face ?? 25) * Math.PI / 180, Nn = [0, Math.cos(g), Math.sin(g)], side = [0, -Math.sin(g), Math.cos(g)];
  const U = [Math.cos(a), side[1] * Math.sin(a), side[2] * Math.sin(a)], R = [-Math.sin(a), side[1] * Math.cos(a), side[2] * Math.cos(a)];
  const AX = [S.at ?? 0.7, 1.46, -0.055], C = AX.map((v, k) => v + Nn[k] * (S.off ?? 0.115));
  const bend = (x) => -(S.bend ?? 0.05) * x * x, dish = (x, y) => -(S.dish ?? 0) * (x * x + y * y);
  const place = ([x, y], z) => { const d = z + bend(x) + dish(x, y); return [0, 1, 2].map((k) => C[k] + R[k] * x * hw + U[k] * y * hh + Nn[k] * d); };
  const inner = (p, w) => { const l = Math.hypot(p[0] * hw, p[1] * hh), f = Math.max(0, 1 - w / l); return [p[0] * f, p[1] * f]; };
  const group = (rings, uv, close) => {   // rings of N points [xy, z], smooth inside the group
    const V = [], F = []; rings.forEach((r) => r.forEach(([p, z, t]) => V.push({ p: place(p, z), uv: t || uv(p), n: [0, 0, 0] })));
    for (let q = 0; q + 1 < rings.length; q++) for (let i = 0; i < N; i++) { const j = (i + 1) % N, A = q * N + i, B = q * N + j, D = A + N, E = B + N; F.push([A, D, E], [A, E, B]); }
    if (close) { const c = V.length; V.push({ p: place([0, 0], close[0]), uv: uv([0, 0]), n: [0, 0, 0] }); for (let i = 0; i < N; i++) F.push([c, i, (i + 1) % N]); if (close[1]) F.forEach((f) => f.reverse()); }
    for (const [A, B, D] of F) { const e = [0, 1, 2].map((k) => V[B].p[k] - V[A].p[k]), g = [0, 1, 2].map((k) => V[D].p[k] - V[A].p[k]), n = [e[1] * g[2] - e[2] * g[1], e[2] * g[0] - e[0] * g[2], e[0] * g[1] - e[1] * g[0]]; for (const i of [A, B, D]) V[i].n = V[i].n.map((x, k) => x + n[k]); }
    const b = nv + add.POSITION.length / 3;
    for (const v of V) { const l = Math.hypot(...v.n) || 1; add.POSITION.push(...v.p); add.NORMAL.push(...v.n.map((x) => x / l)); add.TEXCOORD_0.push(...v.uv); add.JOINTS_0.push(BONE, 0, 0, 0); add.WEIGHTS_0.push(1, 0, 0, 0); }
    for (const f of F) keep.push(...f.map((i) => b + i));
  };
  const ring = (w, z, t) => line.map((p) => [inner(p, w), z, t]), scale = (f, z) => line.map((p) => { const q = inner(p, rim); return [[q[0] * f, q[1] * f], z]; }), boss = S.boss ?? 0;
  const bz = (f) => { const r = f * Math.min(hw, hh) / 0.085; return boss * Math.max(0, 1 - r * r); };
  group([scale(0.25, bz(0.25)), scale(0.6, 0), scale(1, 0)], uvF, [boss]);
  group([ring(rim, 0), ring(rim * 0.82, up), ring(rim * 0.25, up), ring(0, up * 0.4)], uvF);
  group([ring(0, up * 0.4, T.edge), ring(0, -th, T.edge)], uvF);
  { const back = [scale(1, -th), ring(0, -th)].reverse(); const V0 = back; group(V0, uvB); }
  group([scale(0.5, -th), scale(1, -th)].map((r) => r.slice()), uvB, [-th]);
  // the last group faces the front: turn it round to face the arm
  { const tri = (N * 2 + N) * 3, s = keep.length - tri; for (let t = s; t < keep.length; t += 3) [keep[t + 1], keep[t + 2]] = [keep[t + 2], keep[t + 1]]; const n = N * 2 + 1, o = add.NORMAL.length - n * 3; for (let i = o; i < add.NORMAL.length; i++) add.NORMAL[i] *= -1; }
  // two leather straps from the back of the shield round the forearm
  for (const sx of [-0.09, 0.09]) {
    const M = 10, V = [], at = (n, z) => [0, 1, 2].map((k) => AX[k] + Nn[k] * n + side[k] * z);
    for (let i = 0; i <= M; i++) { const w = Math.PI * i / M, y = -Math.sin(w), z = Math.cos(w), end = i === 0 || i === M; V.push([at(end ? (S.off ?? 0.115) - th : y * 0.066, z * 0.072), at(y, z).map((v, k) => v - AX[k])]); }
    for (const f of [1, -1]) {   // both sides, each with its own points: a one-sided strap vanishes from inside, shared points have no normal
      const b = nv + add.POSITION.length / 3; for (const [p, n] of V) for (const e of [-0.017, 0.017]) { add.POSITION.push(p[0] + (S.strapx ?? -0.1) + sx + e, p[1], p[2]); add.NORMAL.push(...n.map((v) => v * f)); add.TEXCOORD_0.push(...T.strap); add.JOINTS_0.push(BONE, 0, 0, 0); add.WEIGHTS_0.push(1, 0, 0, 0); }
      for (let i = 0; i < M; i++) { const q = b + i * 2; if (f > 0) keep.push(q, q + 1, q + 3, q, q + 3, q + 2); else keep.push(q, q + 3, q + 1, q, q + 2, q + 3); }
    }
  }
  console.log(`${id}: new shield ${add.POSITION.length / 3} vertices, ${(keep.length - (idx.length - 0)) / 3 | 0} triangles more than before in all`);
}
const more = add.POSITION.length / 3;
const grow = (acc, vals) => { const n = acc.getElementSize(), o = acc.getArray(), f = acc.getNormalized() ? { 1: o.constructor === Int8Array ? 127 : 255, 2: o.constructor === Int16Array ? 32767 : 65535 }[o.BYTES_PER_ELEMENT] : 1, b = new o.constructor(o.length + more * n); b.set(o); for (let i = 0; i < vals.length; i++) b[o.length + i] = f === 1 ? vals[i] : Math.round(vals[i] * f); acc.setArray(b); };
if (more) for (const s of prim.listSemantics()) { if (!add[s]) throw new Error(`${s} not handled`); grow(prim.getAttribute(s), add[s]); }
if (prim.listTargets().length) throw new Error("face shapes not handled");
const used = new Map(); for (const i of keep) if (!used.has(i)) used.set(i, used.size);
for (const s of prim.listSemantics()) { const a = prim.getAttribute(s), n = a.getElementSize(), o = a.getArray(), b = new o.constructor(used.size * n); for (const [i, j] of used) for (let k = 0; k < n; k++) b[j * n + k] = o[i * n + k]; a.setArray(b); }
I.setArray((used.size > 65535 ? Uint32Array : Uint16Array).from(keep.map((i) => used.get(i))));
await io.write(out, doc);
