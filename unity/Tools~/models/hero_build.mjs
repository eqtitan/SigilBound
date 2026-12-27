// Build a hero by hand from the free base bodies and armour parts (CC0, godot/models/ubc) plus shapes made in code (2026-12-27).
// Made for heroes whose image-to-3D shell is broken beyond repair (one fused skin, BASE_BODY_PLAN section 1): the body, the armour
// and every prop are separate pieces here, the body keeps its rigger-made weights, and the paint is worked out per texel from the
// place on the hero, so nothing is generated and nothing costs money.
//
//   node hero_build.mjs ID OUT_PREFIX     writes OUT_PREFIX.glb + _albedo.jpg _glow.png _mat.png (then bake-maps.mjs)
//
// builds/ID.mjs exports donor (the shipped hero whose skeleton, and cape chains if any, are used), build(B) and paint per piece.
import fs from "node:fs";
import sharp from "sharp";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptSimplifier } from "meshoptimizer";
import { loadHero, skin } from "./tear_check.mjs";

export const { sin, cos, PI, abs, min, max, hypot, sqrt, floor, atan2 } = Math;
export const clamp = (x, a = 0, b = 1) => min(b, max(a, x)), mix = (a, b, t) => a + (b - a) * t, step = (a, b, x) => { const t = clamp((x - a) / (b - a)); return t * t * (3 - 2 * t); };
export const add = (a, b, k = 1) => [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k], sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
export const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], len = (a) => hypot(...a), unit = (a) => { const l = len(a) || 1; return a.map((x) => x / l); };
export const mixc = (a, b, t) => [0, 1, 2].map((k) => mix(a[k], b[k], clamp(t)));
const hash = (x, y, z) => { let h = Math.imul(x, 374761393) ^ Math.imul(y, 668265263) ^ Math.imul(z, 2147483647 ^ 0x5bd1e995); h = Math.imul(h ^ (h >>> 13), 1274126177); return ((h ^ (h >>> 16)) >>> 0) / 4294967295; };
export const noise = (x, y, z = 0) => { const X = floor(x), Y = floor(y), Z = floor(z), f = (t) => t * t * (3 - 2 * t), u = f(x - X), v = f(y - Y), w = f(z - Z); let r = 0; for (let i = 0; i < 8; i++) { const a = i & 1, b = (i >> 1) & 1, c = i >> 2; r += hash(X + a, Y + b, Z + c) * (a ? u : 1 - u) * (b ? v : 1 - v) * (c ? w : 1 - w); } return r; };
export const fbm = (x, y, z, o = 4) => { let s = 0, a = 0.5, n = 0; for (let i = 0; i < o; i++) { s += a * noise(x, y, z); n += a; a /= 2; x = x * 2.03 + 7; y = y * 2.03 + 3; z = z * 2.03 + 5; } return s / n; };
export const rng = (s) => () => { s = Math.imul(s ^ (s >>> 15), 2246822519) + 0x9e3779b9 | 0; return ((s ^ (s >>> 13)) >>> 0) / 4294967296; };
// a smooth path through points
export const spline = (P, n) => { const o = [], K = P.length - 1; for (let i = 0; i <= n; i++) { const t = i / n * K, k = min(K - 1, floor(t)), u = t - k, g = (q) => P[clamp(q, 0, K)], [a, b, c, d] = [g(k - 1), g(k), g(k + 1), g(k + 2)]; o.push(b.map((_, q) => 0.5 * (2 * b[q] + (c[q] - a[q]) * u + (2 * a[q] - 5 * b[q] + 4 * c[q] - d[q]) * u * u + (3 * b[q] - a[q] - 3 * c[q] + d[q]) * u ** 3))); } return o; };

const UBC = new URL("../../../godot/models/ubc/", import.meta.url);
class Builder {
  constructor(donorFile) {
    this.h = loadHero(donorFile); this.bones = this.h.joints.map((j) => this.h.names[j]); this.world = skin(this.h, null, 0).world; this.pieces = []; this.tex = {};
  }
  joint(n) { const w = this.world[this.h.names.indexOf(n)]; return [w[12], w[13], w[14]]; }
  bi(n) { const i = this.bones.indexOf(n); if (i < 0) throw new Error("no bone " + n); return i; }
  // a piece: V [{p, uv, w: {bone: weight}, n?}], F [[a, b, c]], paint(ctx) -> {c, m, g, e}; density = texels against the others
  piece(name, V, F, o) { const q = { name, V, F, density: 1, ...o }; this.pieces.push(q); return q; }
  // a part of the free library. keep(tri centre, verts), edit(p) moves points, tris = how many to keep
  part(name, file, o = {}) {
    const J = JSON.parse(fs.readFileSync(new URL(file + ".gltf", UBC), "utf8")), bin = J.buffers.map((b) => fs.readFileSync(new URL(file.replace(/[^/]+$/, "") + b.uri, UBC)));
    const CT = { 5126: [Float32Array, 4, 1], 5123: [Uint16Array, 2, 65535], 5121: [Uint8Array, 1, 255], 5125: [Uint32Array, 4, 1] }, NC = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 };
    const acc = (i) => { const a = J.accessors[i], v = J.bufferViews[a.bufferView], [T, s, d] = CT[a.componentType], c = NC[a.type], o0 = (v.byteOffset || 0) + (a.byteOffset || 0), st = v.byteStride || c * s, r = new Float64Array(a.count * c), b = bin[v.buffer], dv = new DataView(b.buffer, b.byteOffset); const g = { 5126: "getFloat32", 5123: "getUint16", 5121: "getUint8", 5125: "getUint32" }[a.componentType]; for (let k = 0; k < a.count; k++) for (let q = 0; q < c; q++) r[k * c + q] = dv[g](o0 + k * st + q * s, true) / (a.normalized ? d : 1); return r; };
    const jn = J.skins[0].joints.map((j) => J.nodes[j].name);
    for (const [mi, m] of J.meshes.entries()) for (const p of m.primitives) {
      if (o.mesh !== undefined && o.mesh !== mi) continue;
      const A = p.attributes, P = acc(A.POSITION), N = acc(A.NORMAL), U = acc(A.TEXCOORD_0), JI = acc(A.JOINTS_0), W = acc(A.WEIGHTS_0), I = acc(p.indices), V = [];
      for (let i = 0; i < P.length / 3; i++) { const w = {}; for (let k = 0; k < 4; k++) if (W[i * 4 + k] > 0.001) { const b = jn[JI[i * 4 + k]]; w[b] = (w[b] || 0) + W[i * 4 + k]; } V.push({ p: [P[i * 3], P[i * 3 + 1], P[i * 3 + 2]], n: [N[i * 3], N[i * 3 + 1], N[i * 3 + 2]], uv: [U[i * 2], U[i * 2 + 1]], w }); }
      let F = []; for (let t = 0; t < I.length; t += 3) F.push([I[t], I[t + 1], I[t + 2]]);
      this.mesh(name, V, F, o);
    }
  }
  // a loose piece of the donor (its cape on chains)
  fromDonor(name, pick, o = {}) {
    const h = this.h, uv = h.j.acc(h.j.meshes[h.j.nodes.find((n) => n.mesh !== undefined && n.skin !== undefined).mesh].primitives[0].attributes.TEXCOORD_0), nrm = h.j.acc(h.j.meshes[0].primitives[0].attributes.NORMAL);
    const V = []; for (let i = 0; i < h.nv; i++) { const w = {}; for (let k = 0; k < 4; k++) if (h.W[i * 4 + k] > 0.001) w[this.bones[h.J[i * 4 + k]]] = (w[this.bones[h.J[i * 4 + k]]] || 0) + h.W[i * 4 + k]; V.push({ p: [h.P[i * 3], h.P[i * 3 + 1], h.P[i * 3 + 2]], n: [nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]], uv: [uv[i * 2], uv[i * 2 + 1]], w }); }
    const F = []; for (let t = 0; t < h.I.length; t += 3) F.push([h.I[t], h.I[t + 1], h.I[t + 2]]);
    const g = groups(V, F, true), G = new Map(); F.forEach((f) => { const r = g(f[0]); if (!G.has(r)) G.set(r, []); G.get(r).push(f); });
    const out = []; for (const fs_ of G.values()) { const vs = [...new Set(fs_.flat())].map((i) => V[i]), lo = [0, 1, 2].map((k) => min(...vs.map((v) => v.p[k]))), hi = [0, 1, 2].map((k) => max(...vs.map((v) => v.p[k]))), bn = new Set(vs.flatMap((v) => Object.keys(v.w))); if (pick({ n: fs_.length, lo, hi, bones: bn })) out.push(...fs_); }
    this.mesh(name, V, out, o);
  }
  mesh(name, V, F, o) {
    if (o.keep) F = F.filter((f) => o.keep([0, 1, 2].map((k) => (V[f[0]].p[k] + V[f[1]].p[k] + V[f[2]].p[k]) / 3), f.map((i) => V[i])));
    const map = new Map(), W = []; F = F.map((f) => f.map((i) => { if (!map.has(i)) { map.set(i, W.length); W.push(V[i]); } return map.get(i); })); V = W;
    if (o.tris && F.length > o.tris) {
      const pos = new Float32Array(V.flatMap((v) => v.p)), at = new Float32Array(V.flatMap((v) => [...v.n, ...v.uv.map((x) => x * 4)]));
      const [I] = MeshoptSimplifier.simplifyWithAttributes(new Uint32Array(F.flat()), pos, 3, at, 5, [0.3, 0.3, 0.3, 0.6, 0.6], null, o.tris * 3, 0.05, []);
      F = []; for (let t = 0; t < I.length; t += 3) F.push([I[t], I[t + 1], I[t + 2]]);
      const m2 = new Map(), W2 = []; F = F.map((f) => f.map((i) => { if (!m2.has(i)) { m2.set(i, W2.length); W2.push(V[i]); } return m2.get(i); })); V = W2;
    }
    if (o.edit) for (const v of V) v.p = o.edit(v.p, v);
    if (o.lined) {   // a one-sided plate gets an inside, a little further in, on the same paint
      const n = V.length, IN = V.map((v) => ({ ...v, p: add(v.p, v.n, -o.lined), n: v.n.map((x) => -x) })); F = F.concat(F.map((f) => [f[0] + n, f[2] + n, f[1] + n])); V = V.concat(IN);
    }
    return this.piece(name, V.map((v) => ({ ...v, w: o.weights ? o.weights(v.p, v.w) : v.w })), F, { ...o, keepNormals: !o.edit });
  }
  // rows of points, each row the same count, joined into a sheet; closed: every row is a ring. uv in metres unless given
  sheet(name, rows, w, paint, o = {}) {
    const C = rows[0].length, V = [], F = [], L = [0]; for (let q = 1; q < rows.length; q++) L.push(L[q - 1] + rows[q].reduce((s, p, i) => s + len(sub(p, rows[q - 1][i])), 0) / C);
    const girth = max(...rows.map((r) => r.reduce((s, p, i) => s + (i ? len(sub(p, r[i - 1])) : 0), 0))) || 0.001;
    rows.forEach((r, q) => r.forEach((p, i) => V.push({ p, uv: o.uv ? o.uv(q / (rows.length - 1), i / (C - 1)) : [i / (C - 1) * girth, L[q]], s: q / (rows.length - 1), a: i / (C - 1), w: typeof w === "function" ? w(p, q / (rows.length - 1), i / (C - 1)) : w })));
    for (let q = 0; q + 1 < rows.length; q++) for (let i = 0; i + 1 < C; i++) { const A = q * C + i, B = A + 1, D = A + C, E = D + 1; F.push([A, B, E], [A, E, D]); }
    let flip = o.flip;   // face: a direction the sheet looks, or "out" for a closed shape
    if (o.face) { let k = 0; const c = o.face === "out" ? V.reduce((s, v) => add(s, v.p, 1 / V.length), [0, 0, 0]) : null; for (const f of F) { const [a, b, d] = f.map((i) => V[i].p), n = cross(sub(b, a), sub(d, a)); k += dot(n, c ? sub(a, c) : o.face); } flip = k < 0; }
    if (flip) F.forEach((f) => f.reverse());
    return this.piece(name, V, F, { ...o, paint });
  }
  // a tube along points with a radius at each; ends run to nothing, so it is closed. squash flattens it along `side`
  tube(name, P, R, n, w, paint, o = {}) {
    const rad = typeof R === "function" ? P.map((_, i) => R(i / (P.length - 1))) : R; let up = o.up || [0.13, 0.2, 1]; const rows = [], T = P.map((_, i) => unit(sub(P[min(P.length - 1, i + 1)], P[max(0, i - 1)])));
    P.forEach((p, i) => { let x = unit(cross(up, T[i])); const y = cross(T[i], x); up = y; rows.push(Array.from({ length: n + 1 }, (_, k) => { const a = 2 * PI * k / n; return add(add(p, x, cos(a) * rad[i]), y, sin(a) * rad[i] * (o.squash ?? 1)); })); });
    const e = P.length - 1; if (rad[0] > 1e-6) rows.unshift(rows[0].map(() => add(P[0], T[0], -rad[0] * (o.cap ?? 0.15)))); if (rad[e] > 1e-6) rows.push(rows[0].map(() => add(P[e], T[e], rad[e] * (o.cap ?? 0.15))));
    return this.sheet(name, rows, w, paint, o);
  }
  // rings round an axis: prof [[along, radius]], closed when it starts and ends at radius 0
  lathe(name, o, dir, prof, n, w, paint, opt = {}) { const d = unit(dir), x = unit(cross(abs(d[1]) > 0.9 ? [1, 0, 0] : [0, 1, 0], d)), y = cross(d, x); return this.sheet(name, prof.map(([c, r]) => Array.from({ length: n + 1 }, (_, k) => { const a = 2 * PI * k / n; return add(add(add(o, d, c), x, cos(a) * r * (opt.sx ?? 1)), y, sin(a) * r * (opt.sy ?? 1)); })), w, paint, opt); }
  // a leaf with a front and a back: from o along dir, the face towards nrm, bowed by curl
  leaf(name, o, dir, nrm, L, W, w, paint, opt = {}) {
    const d = unit(dir), x = unit(cross(d, nrm)), n = cross(x, d), S = opt.shape || [[0, 0.12], [0.3, 0.85], [0.6, 1], [0.85, 0.5], [1, 0.02]], c = opt.curl ?? 0.15, fold = opt.fold ?? 0.12;
    const row = (t, r, k) => [-1, 0, 1].map((s) => add(add(add(o, d, t * L), x, s * r * W / 2), n, (c * t * t + fold * (abs(s) - 0.5) * r * W / L) * L + k));
    for (const k of [1, -1]) this.sheet(name, S.map(([t, r]) => row(t, r, k * 0.0012)), w, paint, { ...opt, flip: k < 0, share: opt.share || name, uv: (s, a) => [a * 0.05 * (opt.tex ?? 1), S[Math.round(s * (S.length - 1))][0] * 0.08 * (opt.tex ?? 1)] });
  }
  // six-sided block with cut edges: centre, three half axes
  block(name, c, ax, w, paint, o = {}) {
    const [X, Y, Z] = ax, b = o.bevel ?? 0.12, pt = (x, y, z) => add(add(add(c, X, x), Y, y), Z, z), l = ax.map(len);
    const oct = (z, k) => { const bx = b * min(...l) / l[0], by = b * min(...l) / l[1], q = [[1 - bx, 1], [-1 + bx, 1], [-1, 1 - by], [-1, -1 + by], [-1 + bx, -1], [1 - bx, -1], [1, -1 + by], [1, 1 - by], [1 - bx, 1]]; return q.map(([x, y]) => pt(x * k, y * k, z)); };
    const bz = b * min(...l) / l[2], kk = 1 - b * min(...l) / max(l[0], l[1]); const rows = [oct(-1, 0), oct(-1, kk), oct(-1 + bz, 1), oct(1 - bz, 1), oct(1, kk), oct(1, 0)];
    for (let q = 0; q + 1 < rows.length; q++) this.sheet(name, [rows[q], rows[q + 1]], w, paint, { ...o, flat: true, flip: dot(cross(X, Y), Z) < 0 });
  }
  // weights of the nearest point of a piece already made
  near(name) { const V = this.pieces.filter((q) => q.name === name).flatMap((q) => q.V); return (p) => { let b = 9, r; for (const v of V) { const d = (v.p[0] - p[0]) ** 2 + (v.p[1] - p[1]) ** 2 + (v.p[2] - p[2]) ** 2; if (d < b) { b = d; r = v; } } return r.w; }; }
  // where a ray from outside first meets a piece
  hit(name, o, d) { let best = Infinity, n; for (const q of this.pieces) if (q.name === name) for (const f of q.F) { const [a, b, c] = f.map((i) => q.V[i].p), e = sub(b, a), g = sub(c, a), h = cross(d, g), k = dot(e, h); if (abs(k) < 1e-12) continue; const s = sub(o, a), u = dot(s, h) / k; if (u < 0 || u > 1) continue; const r = cross(s, e), v = dot(d, r) / k; if (v < 0 || u + v > 1) continue; const t = dot(g, r) / k; if (t > 0 && t < best) { best = t; n = unit(cross(e, g)); } } return best < Infinity ? { p: add(o, d, best), n } : null; }
}
function groups(V, F, byPos) { const par = V.map((_, i) => i), f = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; }; if (byPos) { const m = new Map(); V.forEach((v, i) => { const k = v.p.map((x) => Math.round(x * 1e4)).join(); if (m.has(k)) par[f(i)] = f(m.get(k)); else m.set(k, i); }); } for (const [a, b, c] of F) { par[f(b)] = f(a); par[f(c)] = f(a); } return f; }

// smooth normals inside each piece (faces weighted by area, a crease above 60 degrees stays sharp); flat pieces keep hard edges
function normals(q) {
  if (q.keepNormals) return;
  const fn = q.F.map((f) => { const [a, b, c] = f.map((i) => q.V[i].p); return cross(sub(b, a), sub(c, a)); }), at = new Map(), k = (p) => p.map((x) => Math.round(x * 1e5)).join();
  q.F.forEach((f, t) => f.forEach((i) => { const s = k(q.V[i].p); if (!at.has(s)) at.set(s, []); at.get(s).push(t); }));
  const V = [], seen = new Map(); q.F = q.F.map((f, t) => f.map((i) => { let n = fn[t]; if (!q.flat) { n = [0, 0, 0]; const u = unit(fn[t]); for (const o of at.get(k(q.V[i].p))) if (dot(unit(fn[o]), u) > 0.5) n = add(n, fn[o]); } n = unit(n); const s = i + "|" + n.map((x) => Math.round(x * 50)).join(); if (!seen.has(s)) { seen.set(s, V.length); V.push({ ...q.V[i], n }); } return seen.get(s); })); q.V = V;
}

function charts(pieces) {
  const out = [], shared = new Map();
  for (const q of pieces) {
    q.F = q.F.filter((f) => { const [a, b, c] = f.map((i) => q.V[i].p); return len(cross(sub(b, a), sub(c, a))) > 1e-10; });
    const um = new Map(), par = [], f = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; }, id = q.V.map((v) => { const k = v.p.map((x) => Math.round(x * 1e5)).join() + "|" + v.uv.map((x) => Math.round(x * 1e5)).join(); if (!um.has(k)) { um.set(k, par.length); par.push(par.length); } return um.get(k); });
    for (const t of q.F) { par[f(id[t[1]])] = f(id[t[0]]); par[f(id[t[2]])] = f(id[t[0]]); }
    const G = new Map(); q.F.forEach((t) => { const r = f(id[t[0]]); if (!G.has(r)) G.set(r, []); G.get(r).push(t); });
    for (const F of G.values()) {
      let a3 = 0, a2 = 0; for (const t of F) { const [A, B, C] = t.map((i) => q.V[i]); a3 += len(cross(sub(B.p, A.p), sub(C.p, A.p))) / 2; a2 += abs((B.uv[0] - A.uv[0]) * (C.uv[1] - A.uv[1]) - (B.uv[1] - A.uv[1]) * (C.uv[0] - A.uv[0])) / 2; }
      const vs = [...new Set(F.flat())], us = vs.map((i) => q.V[i].uv), lo = [0, 1].map((k) => min(...us.map((u) => u[k]))), hi = [0, 1].map((k) => max(...us.map((u) => u[k]))), k = sqrt(a3 / max(a2, 1e-9)) * q.density;
      const key = q.share ? q.share + "|" + F.length : q.tex ? q.tex + "|" + [...lo, ...hi].map((x) => Math.round(x * 300)).join() : null;
      const c = { q, F, lo, w: (hi[0] - lo[0]) * k, h: (hi[1] - lo[1]) * k, k };
      if (key && shared.has(key)) { const m = shared.get(key); c.of = m; c.k = m.k; c.w = m.w; c.h = m.h; } else { if (key) shared.set(key, c); }
      out.push(c);
    }
  }
  return out;
}
function pack(cs, N) {   // shelves on a skyline; the largest scale that fits
  const own = cs.filter((c) => !c.of).sort((a, b) => b.h - a.h), pad = 4;
  const tryAt = (s) => { const sky = new Int32Array(N); for (const c of own) { let w = Math.ceil(c.w * s) + pad, h = Math.ceil(c.h * s) + pad, best = null; if (w > N || h > N) return false; for (let x = 0; x + w <= N; x += 2) { let y = 0; for (let i = x; i < x + w; i++) if (sky[i] > y) y = sky[i]; if (y + h <= N && (!best || y < best[1])) best = [x, y]; } if (!best) return false; c.x = best[0] + pad / 2; c.y = best[1] + pad / 2; for (let i = best[0]; i < best[0] + w; i++) sky[i] = best[1] + h; } return true; };
  let lo = 10, hi = 4000; for (let i = 0; i < 18; i++) { const m = (lo + hi) / 2; if (tryAt(m)) lo = m; else hi = m; } tryAt(lo); return lo;
}

async function main() {
  const [id, out] = process.argv.slice(2), H = await import(`./builds/${id}.mjs`), N = H.size || 1024, src = new URL(`./heroes_hd/SB_Hero_${H.donor}_HD.glb`, import.meta.url);
  await MeshoptSimplifier.ready; const B = new Builder(src.pathname.replace(/^\/(\w:)/, "$1").replace(/%20/g, " ").replace(/%7E/gi, "~"));
  await H.build(B); B.pieces.forEach(normals); const cs = charts(B.pieces), s = pack(cs, N);
  const tex = {}; for (const q of B.pieces) for (const t of q.maps || []) if (!tex[t]) { const r = await sharp(decodeURIComponent(new URL(t + ".png", UBC).pathname).replace(/^\/(\w:)/, "$1")).removeAlpha().raw().toBuffer({ resolveWithObject: true }); tex[t] = { d: r.data, w: r.info.width, h: r.info.height }; }
  const sample = (t, u, v) => { const T = tex[t], x = clamp((u - floor(u)) * T.w - 0.5, 0, T.w - 1.001), y = clamp((v - floor(v)) * T.h - 0.5, 0, T.h - 1.001), X = floor(x), Y = floor(y), a = x - X, b = y - Y, g = (i, j, k) => T.d[(j * T.w + i) * 3 + k]; return [0, 1, 2].map((k) => mix(mix(g(X, Y, k), g(X + 1, Y, k), a), mix(g(X, Y + 1, k), g(X + 1, Y + 1, k), a), b)); };
  const col = Buffer.alloc(N * N * 3), glow = Buffer.alloc(N * N * 3), mat = Buffer.alloc(N * N * 3), cov = new Int32Array(N * N).fill(-1), info = new Array(N * N);
  cs.forEach((c, ci) => { const o = c.of || c; c.at = (uv) => [o.x + (uv[0] - c.lo[0]) * c.k * s, o.y + (uv[1] - c.lo[1]) * c.k * s]; if (c.of) return; for (const t of c.F) { const v = t.map((i) => c.q.V[i]), [a, b, d] = v.map((x) => c.at(x.uv)), D = (b[0] - a[0]) * (d[1] - a[1]) - (b[1] - a[1]) * (d[0] - a[0]); if (abs(D) < 1e-9) continue;
    for (let y = max(0, floor(min(a[1], b[1], d[1])) - 1); y <= min(N - 1, max(a[1], b[1], d[1]) + 1); y++) for (let x = max(0, floor(min(a[0], b[0], d[0])) - 1); x <= min(N - 1, max(a[0], b[0], d[0]) + 1); x++) { const px = x + 0.5, py = y + 0.5, l1 = ((px - a[0]) * (d[1] - a[1]) - (py - a[1]) * (d[0] - a[0])) / D, l2 = ((b[0] - a[0]) * (py - a[1]) - (b[1] - a[1]) * (px - a[0])) / D, l0 = 1 - l1 - l2, inn = min(l0, l1, l2), e = -0.7 / sqrt(abs(D)); if (inn < e) continue; const k = y * N + x; if (cov[k] >= 0 && inn < 0) continue; cov[k] = ci; info[k] = [v, l0, l1, l2]; } } });
  // how far each texel is from a real edge of its piece (an open rim or a fold), in texels; a seam in the paint of a smooth surface does not count
  const dist = new Float32Array(N * N).fill(1e6), pk = (p) => p.map((x) => Math.round(x * 1e4)).join();
  for (const q of B.pieces) q.edges = new Map(); for (const q of B.pieces) for (const f of q.F) { const P3 = f.map((i) => q.V[i].p), n = unit(cross(sub(P3[1], P3[0]), sub(P3[2], P3[0]))); for (let e = 0; e < 3; e++) { const a = pk(P3[e]), b = pk(P3[(e + 1) % 3]), k = a < b ? a + "/" + b : b + "/" + a; if (!q.edges.has(k)) q.edges.set(k, []); q.edges.get(k).push(n); } }
  cs.forEach((c, ci) => { if (c.of) return; for (const f of c.F) for (let e = 0; e < 3; e++) { const A = c.q.V[f[e]], C = c.q.V[f[(e + 1) % 3]], a = pk(A.p), b = pk(C.p), ns = c.q.edges.get(a < b ? a + "/" + b : b + "/" + a); if (ns.length > 1 && ns.every((n) => dot(n, ns[0]) > (c.q.fold ?? 0.55))) continue; const u = c.at(A.uv), v = c.at(C.uv), m = Math.ceil(hypot(u[0] - v[0], u[1] - v[1]) * 2) + 1; for (let t = 0; t <= m; t++) { const k = clamp(floor(mix(u[1], v[1], t / m)), 0, N - 1) * N + clamp(floor(mix(u[0], v[0], t / m)), 0, N - 1); if (cov[k] === ci) dist[k] = 0; } } });
  for (const pass of [0, 1, 0, 1]) for (let i = 0; i < N * N; i++) { const k = pass ? N * N - 1 - i : i, x = k % N, y = (k - x) / N; if (cov[k] < 0) continue; for (const [dx, dy, d] of [[-1, 0, 1], [0, -1, 1], [-1, -1, 1.414], [1, -1, 1.414]]) { const X = pass ? x - dx : x + dx, Y = pass ? y - dy : y + dy, o = Y * N + X; if (X < 0 || Y < 0 || X >= N || Y >= N || cov[o] !== cov[k]) continue; if (dist[o] + d < dist[k]) dist[k] = dist[o] + d; } }
  for (let k = 0; k < N * N; k++) { if (cov[k] < 0) continue; const c = cs[cov[k]], [v, l0, l1, l2] = info[k], g = (f) => { const a = f(v[0]), b = f(v[1]), d = f(v[2]); return Array.isArray(a) ? a.map((_, i) => a[i] * l0 + b[i] * l1 + d[i] * l2) : a * l0 + b * l1 + d * l2; };
    const uv = g((x) => x.uv), r = c.q.paint({ p: g((x) => x.p), n: unit(g((x) => x.n)), uv, s: g((x) => x.s ?? 0), a: g((x) => x.a ?? 0), edge: dist[k] / (s * c.q.density), px: dist[k], tex: (t) => sample(t, ...uv), chart: c });
    for (let q = 0; q < 3; q++) { col[k * 3 + q] = clamp(r.c[q], 0, 255); glow[k * 3 + q] = clamp((r.e || [0, 0, 0])[q] * (H.glow ?? 1), 0, 255); } mat[k * 3] = clamp(r.m ?? 0, 0, 255); mat[k * 3 + 1] = clamp(r.g ?? 40, 0, 255); }
  // spread the paint past the island edges, so small mips do not bleed
  for (let q = 0; q < 6; q++) { const add_ = []; for (let k = 0; k < N * N; k++) if (cov[k] < 0) { const x = k % N; for (const o of [x ? k - 1 : -1, x < N - 1 ? k + 1 : -1, k - N, k + N]) if (o >= 0 && o < N * N && cov[o] >= 0) { add_.push([k, o]); break; } } for (const [k, o] of add_) { cov[k] = cov[o]; for (const b of [col, glow, mat]) for (let i = 0; i < 3; i++) b[k * 3 + i] = b[o * 3 + i]; } }
  const img = (b) => sharp(b, { raw: { width: N, height: N, channels: 3 } });
  await img(col).jpeg({ quality: 88, chromaSubsampling: "4:4:4" }).toFile(out + "_albedo.jpg"); await img(glow).resize(N / 2).png({ palette: false }).toFile(out + "_glow.png"); await img(mat).resize(N / 2).png().toFile(out + "_mat.png");
  // the mesh
  const P = [], Nn = [], U = [], J = [], W = [], I = []; for (const c of cs) { const m = new Map(); for (const t of c.F) for (const i of t) { if (!m.has(i)) { m.set(i, P.length / 3); const v = c.q.V[i], a = c.at(v.uv); P.push(...v.p); Nn.push(...v.n); U.push(clamp(a[0] / N), clamp(a[1] / N)); const w = Object.entries(v.w).filter((x) => x[1] > 0.004).sort((x, y) => y[1] - x[1]).slice(0, 4), t0 = w.reduce((x, y) => x + y[1], 0); for (let k = 0; k < 4; k++) { J.push(w[k] ? B.bi(w[k][0]) : 0); W.push(w[k] ? w[k][1] / t0 : 0); } } I.push(m.get(i)); } }
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(B.h.file), mesh = doc.getRoot().listMeshes()[0], prim = mesh.listPrimitives()[0]; mesh.listPrimitives().slice(1).forEach((p) => p.dispose()); prim.listTargets().forEach((t) => t.dispose()); mesh.setWeights([]); mesh.setName("Body");
  const node = doc.getRoot().listNodes().find((n) => n.getMesh() === mesh); node.setName("SB_Hero_" + id);
  const set = (n, type, a) => { const old = prim.getAttribute(n), x = doc.createAccessor().setType(type).setArray(a).setBuffer(doc.getRoot().listBuffers()[0]); prim.setAttribute(n, x); old?.dispose(); };
  for (const n of prim.listSemantics()) if (!["POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"].includes(n)) prim.setAttribute(n, null);
  set("POSITION", "VEC3", new Float32Array(P)); set("NORMAL", "VEC3", new Float32Array(Nn)); set("TEXCOORD_0", "VEC2", new Float32Array(U)); set("JOINTS_0", "VEC4", new Uint8Array(J)); set("WEIGHTS_0", "VEC4", new Float32Array(W));
  const oi = prim.getIndices(); prim.setIndices(doc.createAccessor().setType("SCALAR").setArray(P.length / 3 > 65535 ? new Uint32Array(I) : new Uint16Array(I)).setBuffer(doc.getRoot().listBuffers()[0])); oi.dispose();
  await io.write(out + ".glb", doc);
  const by = {}; for (const q of B.pieces) by[q.name] = (by[q.name] || 0) + q.F.length;
  console.log(`${id}: ${I.length / 3} triangles, ${P.length / 3} vertices, ${cs.filter((c) => !c.of).length} islands, ${Math.round(s)} texels a metre; ` + Object.entries(by).map((x) => x.join(" ")).join(", "));
}
if (process.argv[1]?.endsWith("hero_build.mjs")) main().catch((e) => { console.error(e); process.exit(1); });   // no await: the build file imports this one
