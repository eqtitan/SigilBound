// Give the bare patches in a sleeve or glove the colour of the cloth round them (roster check, 2026-12-26).
// Many kit heroes were joined from two bodies, a bare limb and the same limb dressed. The join kept triangles of both in
// one surface, so sleeves carry jagged patches of skin (Nyx, Vesper, Briar, Wynn) and gloves are mottled.
//   patch = skin-coloured triangles (the face's colour) on an arm or hand with cloth facing the same way within NEAR,
//           joined into one surface that is at least a third such triangles; a truly bare arm or hand is left alone
// Only the texture coordinates of those triangles change (a vertex shared with the cloth is doubled): no shape, weight or image.
//
//   node cloth_patches.mjs [--dry] [--out DIR] HERO ...
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import jpeg from "jpeg-js";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url)), args = process.argv.slice(2), oi = args.indexOf("--out");
const OUT = oi >= 0 ? args.splice(oi, 2)[1] : path.join(HERE, "heroes_hd"), dry = args.includes("--dry"), heroes = args.filter((a) => !a.startsWith("--"));
const LIMB = /^(upperarm|lowerarm|hand|thumb|index|middle|ring|pinky)/, HAND = /^(hand|thumb|index|middle|ring|pinky)/, NEAR = 0.022;
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.hypot(...a);
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const med = (a) => a.slice().sort((x, y) => x - y)[a.length >> 1];

for (const id of heroes) {
  const file = path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`), h = loadHero(file), { P, I, nv, j } = h, nt = I.length / 3;
  const mn = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined), pr = j.meshes[j.nodes[mn].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count)[0];
  const uv = j.acc(pr.attributes.TEXCOORD_0), im = jpeg.decode(fs.readFileSync(file.replace(/\.glb$/, "_albedo.jpg")), { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 });
  const at = (v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]], bone = (v) => { let k = 0; for (let q = 1; q < 4; q++) if (h.W[v * 4 + q] > h.W[v * 4 + k]) k = q; return h.names[h.joints[h.J[v * 4 + k]]] || ""; };
  const key = new Map(), rep = new Int32Array(nv); for (let i = 0; i < nv; i++) { const k = [0, 1, 2].map((q) => Math.round(P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
  const world = skin(h, null, 0).world, bp = (n) => { const i = h.names.indexOf(n); return i < 0 ? null : [world[i][12], world[i][13], world[i][14]]; };
  const px = (u, v) => { const x = Math.min(im.width - 1, Math.floor((u - Math.floor(u)) * im.width)), y = Math.min(im.height - 1, Math.floor((v - Math.floor(v)) * im.height)), k = (y * im.width + x) * 4; return [im.data[k], im.data[k + 1], im.data[k + 2]]; };
  const B = Array.from({ length: nv }, (_, v) => bone(v)), T = new Array(nt), head = bp("Head"), face = [];
  for (let t = 0; t < nt; t++) {
    const q = [I[3 * t], I[3 * t + 1], I[3 * t + 2]], p = q.map(at), c = [0, 1, 2].map((k) => (p[0][k] + p[1][k] + p[2][k]) / 3), n = cross(sub(p[1], p[0]), sub(p[2], p[0])), l = len(n) || 1;
    const s = [[1 / 3, 1 / 3], [0.6, 0.2], [0.2, 0.6], [0.2, 0.2]].map(([a, b]) => { const w = [a, b, 1 - a - b]; return px(w.reduce((x, y, i) => x + y * uv[q[i] * 2], 0), w.reduce((x, y, i) => x + y * uv[q[i] * 2 + 1], 0)); });
    T[t] = { q, p, c, n: n.map((x) => x / l), rgb: [0, 1, 2].map((k) => med(s.map((x) => x[k]))), b: B[q[0]], area: l / 2 };
    if (T[t].b === "Head" && Math.abs(c[0] - head[0]) < 0.05 && c[1] > head[1] && c[1] < head[1] + 0.09 && c[2] > head[2] + 0.04 && T[t].n[2] > 0.3) face.push(T[t].rgb);
  }
  if (face.length < 20) { console.log(`${id}: no face colour`); continue; }
  const F = [0, 1, 2].map((k) => med(face.map((x) => x[k]))), sum = (c) => c[0] + c[1] + c[2] + 1, chroma = (c) => c.map((x) => x / sum(c)), Fc = chroma(F);
  const isSkin = (c) => { const r = sum(c) / sum(F), d = chroma(c); return r > 0.6 && r < 1.7 && Math.hypot(d[0] - Fc[0], d[1] - Fc[1], d[2] - Fc[2]) < 0.055; };
  // only the body's own arms (a piece with a thumb and a forearm): not a wooden shield
  const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; }, has = new Map();
  for (const t of T) { const a = find(rep[t.q[0]]); par[find(rep[t.q[1]])] = a; par[find(rep[t.q[2]])] = a; }
  for (const t of T) { const c = find(rep[t.q[0]]); (has.get(c) || has.set(c, new Set()).get(c)).add(t.b); }
  const body = (t) => { const b = has.get(find(rep[t.q[0]])); return [...b].some((x) => /^thumb/.test(x)) && [...b].some((x) => /^lowerarm/.test(x)); };
  const limb = T.map((t, i) => i).filter((i) => LIMB.test(T[i].b) && body(T[i])), sk = new Uint8Array(nt); for (const i of limb) sk[i] = isSkin(T[i].rgb) ? 1 : 0;
  // cloth triangles in a 2.5 cm grid
  const C = 0.025, grid = new Map(), cell = (x) => Math.floor(x / C) + 512, gk = (x, y, z) => x * 1048576 + y * 1024 + z;
  for (const i of limb) if (!sk[i]) { const lo = [0, 1, 2].map((k) => cell(Math.min(...T[i].p.map((p) => p[k])))), hi = [0, 1, 2].map((k) => cell(Math.max(...T[i].p.map((p) => p[k])))); for (let x = lo[0]; x <= hi[0]; x++) for (let y = lo[1]; y <= hi[1]; y++) for (let z = lo[2]; z <= hi[2]; z++) { const k = gk(x, y, z); (grid.get(k) || grid.set(k, []).get(k)).push(i); } }
  // signed distance from o along d to a cloth triangle that faces the same way: + cloth lies outside, - cloth lies inside
  const cloth = (o, d) => {
    let best = Infinity; const seen = new Set();
    for (let s = -NEAR; s <= NEAR + 1e-9; s += NEAR / 2) for (const i of grid.get(gk(...[0, 1, 2].map((k) => cell(o[k] + d[k] * s)))) || []) {
      if (seen.has(i)) continue; seen.add(i); const t = T[i]; if (dot(t.n, d) < 0.35) continue; const e1 = sub(t.p[1], t.p[0]), e2 = sub(t.p[2], t.p[0]), h1 = cross(d, e2), det = dot(e1, h1); if (Math.abs(det) < 1e-14) continue;
      const f = 1 / det, sv = sub(o, t.p[0]), u = f * dot(sv, h1); if (u < -0.02 || u > 1.02) continue; const qv = cross(sv, e1), v = f * dot(d, qv); if (v < -0.02 || u + v > 1.02) continue; const x = f * dot(e2, qv); if (Math.abs(x) <= NEAR && Math.abs(x) < Math.abs(best)) best = x;
    }
    return best;
  };
  const sheet = limb.filter((i) => sk[i] && cloth(T[i].c, T[i].n) !== Infinity), on = new Set(sheet);
  // the sheet is a surface, so a skin triangle between two of its triangles belongs to it as well
  const vt = new Map(); for (const i of limb) if (sk[i]) for (const v of T[i].q) (vt.get(rep[v]) || vt.set(rep[v], []).get(rep[v])).push(i);
  const grp = new Int32Array(nt).fill(-1), G = []; for (const i of limb) if (sk[i] && grp[i] < 0) { const g = { t: [], a: 0, s: 0 }, st = [i]; grp[i] = G.length; while (st.length) { const x = st.pop(); g.t.push(x); g.a += T[x].area; if (on.has(x)) g.s += T[x].area; for (const v of T[x].q) for (const y of vt.get(rep[v])) if (grp[y] < 0) { grp[y] = G.length; st.push(y); } } G.push(g); }
  for (const g of G) if (g.s > 0.35 * g.a) for (const i of g.t) on.add(i);
  const total = limb.filter((i) => sk[i]).reduce((a, i) => a + T[i].area, 0), got = [...on].reduce((a, i) => a + T[i].area, 0), arm = (r) => ([...on].filter((i) => r.test(T[i].b)).reduce((a, i) => a + T[i].area, 0) * 1e4).toFixed(0);
  if (process.env.G) console.log(G.filter((g) => g.a > 2e-3).map((g) => `${(g.a * 1e4).toFixed(0)}cm2 sheet ${(g.s / g.a).toFixed(2)} ${T[g.t[0]].b}`).join("; "));
  console.log(`${id}: skin on the limbs ${(total * 1e4).toFixed(0)} cm2, in a sheet with cloth ${(got * 1e4).toFixed(0)} cm2 (arms ${arm(/arm/)}, hands ${arm(HAND)}), face ${F}`);
  if (dry || !on.size) continue;
  // each patch (triangles joined by their vertices in the file) takes a small, even spot of the cloth it lies in
  const isl = new Map(), patch = []; const byV = new Map(); for (const i of on) for (const v of T[i].q) (byV.get(v) || byV.set(v, []).get(v)).push(i);
  for (const i of on) if (!isl.has(i)) { const p = [], st = [i]; isl.set(i, 1); while (st.length) { const x = st.pop(); p.push(x); for (const v of T[x].q) for (const y of byV.get(v)) if (!isl.has(y)) { isl.set(y, 1); st.push(y); } } patch.push(p); }
  const held = new Set(); for (let t = 0; t < nt; t++) if (!on.has(t)) for (const v of T[t].q) held.add(v);
  const spread = (i) => { const q = T[i].q, c = [0, 1].map((k) => (uv[q[0] * 2 + k] + uv[q[1] * 2 + k] + uv[q[2] * 2 + k]) / 3), d = 6 / im.width, s = [[0, 0], [d, 0], [-d, 0], [0, d], [0, -d], [d, d], [-d, -d]].map(([x, y]) => px(c[0] + x, c[1] + y)), m = [0, 1, 2].map((k) => med(s.map((x) => x[k]))); return { c, m, e: Math.max(...s.map((x) => Math.hypot(x[0] - m[0], x[1] - m[1], x[2] - m[2]))) }; };
  const newUv = new Map(); let left = 0;
  for (const p of patch) {
    const near = new Map(); for (const i of p) for (const o of [T[i].c, ...T[i].p]) for (const x of [-1, 0, 1]) for (const y of [-1, 0, 1]) for (const z of [-1, 0, 1]) for (const t of grid.get(gk(cell(o[0]) + x, cell(o[1]) + y, cell(o[2]) + z)) || []) if (T[t].b.split("_")[0] === T[i].b.split("_")[0]) near.set(t, (near.get(t) || 0) + 1);
    const c = [...near.keys()].map((t) => ({ t, ...spread(t) })); if (!c.length) { left += p.length; continue; }
    const w = c.map((x) => T[x.t].area), mid = [0, 1, 2].map((k) => { const o = c.map((x, i) => [x.m[k], w[i]]).sort((a, b) => a[0] - b[0]); let s = w.reduce((a, b) => a + b, 0) / 2; for (const [v, q] of o) { s -= q; if (s <= 0) return v; } return o[0][0]; });
    const best = c.sort((x, y) => (Math.hypot(...sub(x.m, mid)) + x.e) - (Math.hypot(...sub(y.m, mid)) + y.e))[0];
    const vs = [...new Set(p.flatMap((i) => T[i].q))], lo = [0, 1].map((k) => Math.min(...vs.map((v) => uv[v * 2 + k]))), hi = [0, 1].map((k) => Math.max(...vs.map((v) => uv[v * 2 + k]))), z = Math.min(1, (8 / im.width) / Math.max(hi[0] - lo[0], hi[1] - lo[1], 1e-9));
    for (const v of vs) newUv.set(v, [0, 1].map((k) => best.c[k] + (uv[v * 2 + k] - (lo[k] + hi[k]) / 2) * z));
  }
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(file), prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0], A = prim.getAttribute("TEXCOORD_0");
  if (A.getCount() !== nv) throw new Error(`${id}: vertex count`);
  // a vertex a patch shares with the cloth is doubled, so the cloth keeps its own coordinates; triangle order stays
  const twin = new Map(); for (const v of newUv.keys()) if (held.has(v)) twin.set(v, nv + twin.size);
  if (twin.size) {
    const idx = prim.getIndices(), a = idx.getArray().slice(); for (const t of on) for (let q = 0; q < 3; q++) if (twin.has(a[3 * t + q])) a[3 * t + q] = twin.get(a[3 * t + q]);
    idx.setArray(nv + twin.size > 65535 ? Uint32Array.from(a) : a);
    const done = new Set(), grow = (acc) => { if (done.has(acc)) return; done.add(acc); const n = acc.getElementSize(), o = acc.getArray(), b = new o.constructor(o.length + twin.size * n); b.set(o); for (const [v, w] of twin) for (let k = 0; k < n; k++) b[w * n + k] = o[v * n + k]; acc.setArray(b); };
    for (const x of [prim, ...prim.listTargets()]) for (const acc of x.listAttributes()) grow(acc);
  }
  for (const [v, x] of newUv) A.setElement(twin.get(v) ?? v, x);
  fs.mkdirSync(OUT, { recursive: true }); await io.write(path.join(OUT, `SB_Hero_${id}_HD.glb`), doc); console.log(`${id}: ${patch.length} patches, ${newUv.size} vertices, ${twin.size} doubled, ${left} triangles without cloth near`);
}
