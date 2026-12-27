// Give Kharra whole arms again (Legendary repair, 2026-12-26).
// His generated model was cut from one fused mesh: the right forearm was missing, so the hand floated beside him, and shreds
// of the left arm hung on his flank and thigh. This takes both arms and the shreds off and builds arms of boulders round a
// lava core, as his portrait shows: the huge arm on his right, a smaller stone arm on his left. Every boulder is rigid on one
// bone, so nothing can stretch or tear; the core is skinned across the elbow and wrist.
// The boulders use one painted tile (stone in the middle, glowing rim), painted by stone_tile.py into atlas space the old arms leave free.
//
//   node stone_arms.mjs cut  IN.glb OUT.glb                  only the cut (stone_tile.py finds the free atlas space from it)
//   node stone_arms.mjs make IN.glb OUT.glb TILE.json        the cut and the new arms
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero, skin } from "./tear_check.mjs";

const [mode, src, out, tileFile] = process.argv.slice(2);
const h = loadHero(src), world = skin(h, null, 0).world, bones = h.joints.map((j) => h.names[j]);
const at = (n) => world[h.names.indexOf(n)].slice(12, 15), J = (n) => { const j = bones.indexOf(n); if (j < 0) throw new Error("no bone " + n); return j; };
const ARM = /^(upperarm|lowerarm|hand|thumb|index|middle|ring|pinky)/;
const main = (i) => { let k = 0; for (let q = 1; q < 4; q++) if (h.W[i * 4 + q] > h.W[i * 4 + k]) k = q; return bones[h.J[i * 4 + k]]; };

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes()[0].listPrimitives()[0], I = prim.getIndices(), idx = I.getArray(), nv = h.nv, keep = [];
if (prim.getAttribute("POSITION").getCount() !== nv) throw new Error("vertex count");
const shred = (i) => {   // outside the trunk's own outline, on the sides where the arms were fused to it
  const x = h.P[i * 3], y = h.P[i * 3 + 1], a = Math.abs(x);
  if (ARM.test(main(i))) return true;
  if (x > 0) return (y > 0.58 && y < 0.8 && a > 0.225) || (y >= 0.8 && y < 1.0 && a > 0.235) || (y >= 1.0 && y < 1.08 && a > 0.27) || (y >= 1.08 && y < 1.4 && (a > 0.25 || (a > 0.15 && main(i) === "clavicle_l" && y < 1.38))) || (a > 0.15 && y > 1.06 && main(i) === "thigh_l");
  return y > 1.2 && y < 1.4 && a > 0.285;
};
const body = []; for (let t = 0; t < idx.length; t += 3) if (![0, 1, 2].some((q) => shred(idx[t + q]))) body.push([idx[t], idx[t + 1], idx[t + 2]]);
{ // what is left hanging loose in small pieces goes too
  const key = new Map(), rep = Int32Array.from({ length: nv }, (_, i) => { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); return key.get(k); });
  const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (const t of body) { const a = find(rep[t[0]]); par[find(rep[t[1]])] = a; par[find(rep[t[2]])] = a; }
  const n = new Map(); for (const t of body) { const a = find(rep[t[0]]); n.set(a, (n.get(a) || 0) + 1); }
  for (const t of body) if (n.get(find(rep[t[0]])) > 60) keep.push(...t);
}

const add = { POSITION: [], NORMAL: [], TEXCOORD_0: [], JOINTS_0: [], WEIGHTS_0: [] };
if (mode === "make") {
  const T = JSON.parse(fs.readFileSync(tileFile, "utf8"));   // { stone: [u, v, size], lava: [u, v, size] } in 0..1
  let seed = 7; const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], sc = (a, k) => a.map((x) => x * k), plus = (a, b) => a.map((x, i) => x + b[i]), minus = (a, b) => a.map((x, i) => x - b[i]);
  const cr = (u, v) => [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]], un = (v) => sc(v, 1 / (Math.hypot(...v) || 1));
  const frame = (z) => { const x = un(cr(Math.abs(z[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0], z)); return [x, cr(z, x)]; };
  // sphere of 80 or 320 triangles
  const sphere = (n) => {
    const p = (1 + Math.sqrt(5)) / 2; let V = [[-1, p, 0], [1, p, 0], [-1, -p, 0], [1, -p, 0], [0, -1, p], [0, 1, p], [0, -1, -p], [0, 1, -p], [p, 0, -1], [p, 0, 1], [-p, 0, -1], [-p, 0, 1]].map(un);
    let F = [[0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11], [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8], [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9], [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]];
    for (let s = 0; s < n; s++) { const m = new Map(), mid = (a, b) => { const k = a < b ? a * 1e4 + b : b * 1e4 + a; if (!m.has(k)) { m.set(k, V.length); V.push(un(plus(V[a], V[b]))); } return m.get(k); }; F = F.flatMap(([a, b, c]) => { const x = mid(a, b), y = mid(b, c), z = mid(c, a); return [[a, x, z], [b, y, x], [c, z, y], [x, y, z]]; }); }
    return { V, F };
  };
  const S = [sphere(1), sphere(2)];
  const vert = (p, n, uv, js, ws) => { add.POSITION.push(...p); add.NORMAL.push(...n); add.TEXCOORD_0.push(...uv); add.JOINTS_0.push(...js); add.WEIGHTS_0.push(...ws); return nv + add.POSITION.length / 3 - 1; };
  // a boulder: a sphere cut flat by random planes, stretched to `size` along (outward, along, across)
  const rock = (c, outward, along, size, bone, fine = 0) => {
    const o = un(outward), l = un(minus(along, sc(o, dot(along, o)))), k = cr(o, l), planes = [];
    for (let q = 0; q < (fine ? 15 : 11); q++) { const z = 1 - 2 * (q + 0.5) / (fine ? 15 : 11) + (rnd() - 0.5) * 0.12, a = q * 2.39996 + rnd() * 0.7, r = Math.sqrt(Math.max(0, 1 - z * z)); planes.push([un([z, r * Math.cos(a), r * Math.sin(a)]), 0.74 + rnd() * 0.16]); }
    const { V, F } = S[fine], spin = rnd() * 6.28;
    const pos = V.map((v) => { let r = 1; for (const [n, d] of planes) { const e = dot(n, v); if (e > 0) r = Math.min(r, d / e); } const w = [v[0] * r * size[0], v[1] * r * size[1], v[2] * r * size[2]]; return [0, 1, 2].map((q) => c[q] + o[q] * w[0] + l[q] * w[1] + k[q] * w[2]); });
    const N = V.map(() => [0, 0, 0]), fn = F.map(([a, b, d]) => cr(minus(pos[b], pos[a]), minus(pos[d], pos[a])));
    F.forEach((f, i) => f.forEach((v) => { N[v] = plus(N[v], fn[i]); }));
    const cut = V.map((v) => { const th = Math.acos(Math.max(-1, Math.min(1, v[0]))) / Math.PI, ph = Math.atan2(v[2], v[1]) + spin, [u0, v0, s] = T.stone; return [u0 + s * (0.5 + 0.49 * th * Math.cos(ph)), v0 + s * (0.5 + 0.49 * th * Math.sin(ph))]; });
    const id = V.map((_, v) => vert(pos[v], un(N[v]), cut[v], [J(bone), 0, 0, 0], [1, 0, 0, 0])); for (const f of F) keep.push(...f.map((v) => id[v]));
  };
  // a lava tube through points [p, radius, bone, bone2, share of bone2]
  const core = (pts) => {
    const M = 10, base = [], z = un(minus(pts[pts.length - 1][0], pts[0][0])), [x, y] = frame(z), [u0, v0, s] = T.lava;
    pts.forEach(([p, r, b1, b2, w], q) => { base.push([]); for (let i = 0; i < M; i++) { const a = i / M * 2 * Math.PI, n = plus(sc(x, Math.cos(a)), sc(y, Math.sin(a))); base[q].push(vert(plus(p, sc(n, r)), n, [u0 + s * (0.5 + 0.4 * Math.cos(a)), v0 + s * (0.5 + 0.4 * Math.sin(a))], [J(b1), J(b2 || b1), 0, 0], [1 - (w || 0), w || 0, 0, 0])); } });
    for (let q = 0; q + 1 < base.length; q++) for (let i = 0; i < M; i++) { const n = (i + 1) % M; keep.push(base[q][i], base[q][n], base[q + 1][n], base[q][i], base[q + 1][n], base[q + 1][i]); }
  };
  // rings of boulders round a bone: s = place along it, r = ring radius, n = how many, size
  const ring = (a, b, s, r, n, size, bone, turn, fine) => { const d = minus(b, a), z = un(d), [x, y] = frame(z), c = plus(a, sc(d, s)); for (let i = 0; i < n; i++) { const w = turn + i / n * 2 * Math.PI + (rnd() - 0.5) * 0.15, o = plus(sc(x, Math.cos(w)), sc(y, Math.sin(w))), k = 0.85 + rnd() * 0.15; rock(plus(plus(c, sc(o, r)), sc(z, (rnd() - 0.5) * 0.02)), o, z, sc(size, k), bone, fine); } };

  for (const [q, big] of [["r", 1], ["l", 0]]) {
    const A = at("upperarm_" + q), B = at("lowerarm_" + q), H = at("hand_" + q), sx = Math.sign(A[0]), X = [sx, 0, 0], k = big ? 1 : 0.72;
    const P = (x, y, z) => [x[0] * 1, x[1] + (y || 0), x[2] + (z || 0)], go = (p, d) => [p[0] + sx * d, p[1], p[2]];
    core([[go(A, -0.1), 0.05, "clavicle_" + q], [go(A, 0.02), 0.085 * k, "upperarm_" + q], [go(B, -0.05), 0.08 * k, "upperarm_" + q], [B, 0.082 * k, "upperarm_" + q, "lowerarm_" + q, 0.5], [go(B, 0.05), 0.09 * k, "lowerarm_" + q], [go(H, -0.03), 0.09 * k, "lowerarm_" + q, "hand_" + q, 0.3], [go(H, 0.03), 0.085 * k, "hand_" + q], [go(H, 0.16 * k), 0.07 * k, "hand_" + q]]);
    // shoulder: one great slab on top, smaller stones under it
    rock(P(go(A, 0.02), 0.07 * k, 0), [sx * 0.45, 1, 0], X, big ? [0.13, 0.2, 0.18] : [0.085, 0.135, 0.13], "clavicle_" + q, 1);
    rock(P(go(A, 0.02), -0.03, 0.09 * k), [0, -0.2, 1], X, sc([0.085, 0.13, 0.11], k), "upperarm_" + q);
    rock(P(go(A, 0.02), -0.03, -0.09 * k), [0, -0.2, -1], X, sc([0.085, 0.13, 0.11], k), "upperarm_" + q);
    ring(A, B, 0.62, 0.068 * k, 5, sc([0.055, 0.095, 0.07], k), "upperarm_" + q, 0.4);
    rock(P(B, 0, -0.08 * k), [0, 0, -1], X, sc([0.055, 0.075, 0.07], k), "lowerarm_" + q);   // elbow
    ring(B, H, 0.32, 0.085 * k, 5, sc([0.07, 0.1, 0.085], k), "lowerarm_" + q, 0.9);
    ring(B, H, 0.78, 0.1 * k, 6, sc([0.07, 0.095, 0.085], k), "lowerarm_" + q, 0.2);
    // fist: a block for the back of the hand, four curled fingers in two rows, a thumb across them
    const F = big ? 1 : 0.66, f0 = go(H, 0.1 * F);
    rock(P(f0, 0.045 * F, 0), [0, 1, 0], X, sc([0.075, 0.125, 0.14], F), "hand_" + q, 1);
    for (let i = 0; i < 4; i++) {
      const z = (0.105 - i * 0.07) * F, s = i === 0 || i === 3 ? 0.92 : 1;
      rock(P(go(H, 0.215 * F), 0.0, z), X, [0, 1, 0], sc([0.055, 0.075, 0.042], F * s), "hand_" + q);
      rock(P(go(H, 0.15 * F), -0.078 * F, z), [0, -1, 0], X, sc([0.045, 0.07, 0.042], F * s), "hand_" + q);
    }
    rock(P(go(H, 0.09 * F), -0.035 * F, 0.13 * F), [0, -0.3, 1], X, sc([0.05, 0.095, 0.055], F), "hand_" + q);
    rock(P(go(H, 0.04 * F), -0.05 * F, -0.02), [0, -1, 0], X, sc([0.055, 0.07, 0.09], F), "hand_" + q);
  }
  // his left flank, where the arm was torn off the body: stone plates over the gap
  for (const [x, y, z, s, b] of [
    [0.2, 1.33, -0.09, [0.07, 0.095, 0.1], "spine_03"], [0.21, 1.31, 0.05, [0.06, 0.085, 0.07], "spine_03"], [0.195, 1.2, -0.08, [0.07, 0.08, 0.095], "spine_02"],
    [0.2, 1.19, 0.05, [0.055, 0.075, 0.07], "spine_02"], [0.185, 1.11, -0.04, [0.065, 0.06, 0.1], "spine_01"], [0.172, 0.71, 0.03, [0.05, 0.11, 0.085], "thigh_l"], [0.185, 0.84, 0.02, [0.05, 0.08, 0.08], "thigh_l"],
  ]) rock([x, y, z], [1, 0.1, z < 0 ? -0.35 : 0.15], [0, 1, 0], s, b);
}
// The file on main is a flat triangle soup, which prepare-models.mjs only welds and smooths (weld-hd.mjs) while nearly every
// triangle is flat: the new ones are written the same way, or the whole body would ship faceted and without a proper LOD1.
{ const old = structuredClone(add); for (const k in add) add[k] = []; let n = nv;
  for (let t = 0; t < keep.length; t += 3) {
    if (keep[t] < nv) continue; const v = [0, 1, 2].map((q) => keep[t + q] - nv), p = v.map((i) => old.POSITION.slice(i * 3, i * 3 + 3)), e = p.slice(1).map((x) => x.map((c, k) => c - p[0][k]));
    const f = [e[0][1] * e[1][2] - e[0][2] * e[1][1], e[0][2] * e[1][0] - e[0][0] * e[1][2], e[0][0] * e[1][1] - e[0][1] * e[1][0]], l = Math.hypot(...f) || 1;
    v.forEach((i, q) => { add.POSITION.push(...p[q]); add.NORMAL.push(...f.map((c) => c / l)); add.TEXCOORD_0.push(...old.TEXCOORD_0.slice(i * 2, i * 2 + 2)); add.JOINTS_0.push(...old.JOINTS_0.slice(i * 4, i * 4 + 4)); add.WEIGHTS_0.push(...old.WEIGHTS_0.slice(i * 4, i * 4 + 4)); keep[t + q] = n++; });
  } }
const more = add.POSITION.length / 3;
const grow = (acc, vals) => { const n = acc.getElementSize(), o = acc.getArray(), f = acc.getNormalized() ? { 1: o.constructor === Int8Array ? 127 : 255, 2: o.constructor === Int16Array ? 32767 : 65535 }[o.BYTES_PER_ELEMENT] : 1, b = new o.constructor(o.length + vals.length); b.set(o); vals.forEach((v, i) => { b[o.length + i] = o instanceof Float32Array ? v : Math.round(v * f); }); acc.setArray(b); };
if (more) for (const s of prim.listSemantics()) { if (!add[s]) throw new Error(`${s} not handled`); grow(prim.getAttribute(s), add[s]); }
if (prim.listTargets().length) throw new Error("face shapes not handled");
// drop the vertices no triangle uses any more
const used = new Map(); for (const i of keep) if (!used.has(i)) used.set(i, used.size);
for (const s of prim.listSemantics()) { const a = prim.getAttribute(s), n = a.getElementSize(), o = a.getArray(), b = new o.constructor(used.size * n); for (const [i, j] of used) for (let k = 0; k < n; k++) b[j * n + k] = o[i * n + k]; a.setArray(b); }
I.setArray((used.size > 65535 ? Uint32Array : Uint16Array).from(keep.map((i) => used.get(i))));
await io.write(out, doc);
console.log(`triangles ${idx.length / 3} -> ${keep.length / 3}, vertices ${nv} -> ${used.size}`);
