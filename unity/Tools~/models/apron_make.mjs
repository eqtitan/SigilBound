// Give a hero a real apron (2026-12-26). The kit heroes had one flat board floating in front of the thighs. Takes the board off and lays
// a new apron over the body: rays find the front of the clothes, the cloth sits a little in front of it and spans the gap between the
// legs, a strap goes over each shoulder and a band goes round the waist. It moves with what it lies on; the skirt follows both thighs.
// aprons.json says how long, how wide and how it is painted; apron_tile.py paints it into the atlas space the board leaves free.
//
//   node apron_make.mjs cut  ID IN.glb OUT.glb
//   node apron_make.mjs make ID IN.glb OUT.glb TILE.json
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero } from "./tear_check.mjs";

const [mode, id, src, out, tileFile] = process.argv.slice(2);
const S = JSON.parse(fs.readFileSync(new URL("./aprons.json", import.meta.url), "utf8"))[id]; if (!S) throw new Error("no apron for " + id);
const h = loadHero(src), bones = h.joints.map((j) => h.names[j]), nv = h.nv, B = (n) => bones.indexOf(n);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes()[0].listPrimitives()[0], I = prim.getIndices(), idx = I.getArray(), keep = [];
if (prim.getAttribute("POSITION").getCount() !== nv) throw new Error("vertex count");
if (prim.listTargets().length) throw new Error("face shapes not handled");
const key = new Map(), rep = Int32Array.from({ length: nv }, (_, i) => { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); return key.get(k); });
const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]); par[find(rep[idx[t + 1]])] = a; par[find(rep[idx[t + 2]])] = a; }
const pc = new Map();
for (let i = 0; i < nv; i++) { const r = find(rep[i]), p = pc.get(r) || { lo: [9, 9, 9], hi: [-9, -9, -9], hand: false }; pc.set(r, p); if (/hand|lowerarm|Head/.test(bones[h.J[i * 4]])) p.hand = true; for (let k = 0; k < 3; k++) { const v = h.P[i * 3 + k]; p.lo[k] = Math.min(p.lo[k], v); p.hi[k] = Math.max(p.hi[k], v); } }
// things that hang on the body as one stiff piece (a rope, a bag, a buckle) are not clothes: the apron lies under them
const stiff = new Map(); for (let i = 0; i < nv; i++) { const r = find(rep[i]), k = [0, 1, 2, 3].filter((q) => h.W[i * 4 + q] > 0.02).map((q) => h.J[i * 4 + q] + ":" + Math.round(h.W[i * 4 + q] * 20)).sort().join(); stiff.set(r, stiff.has(r) && stiff.get(r) !== k ? "" : k); }
// the board: a thin upright plate in front of the thighs; and the things aprons.json names by the box they stand in
const inBox = (p, b) => p.lo.every((v, k) => v >= b[k] - 1e-3) && p.hi.every((v, k) => v <= b[k + 3] + 1e-3);
const isOld = (p) => !p.hand && ((p.hi[2] - p.lo[2] < 0.03 && p.lo[2] > 0.1 && p.hi[1] - p.lo[1] > 0.3) || (S.off ?? []).some((b) => inBox(p, b)));
const gone = new Set(); for (const [r, p] of pc) if (isOld(p)) gone.add(r);
for (let t = 0; t < idx.length; t += 3) if (!gone.has(find(rep[idx[t]]))) keep.push(idx[t], idx[t + 1], idx[t + 2]);
console.log(`${id}: ${gone.size} old pieces, ${(idx.length - keep.length) / 3} triangles`);
const add = { POSITION: [], NORMAL: [], TEXCOORD_0: [], JOINTS_0: [], WEIGHTS_0: [] };
if (mode === "make") {
  const T = JSON.parse(fs.readFileSync(tileFile, "utf8")), body = [];
  for (let t = 0; t < keep.length; t += 3) if (!pc.get(find(rep[keep[t]])).hand && !stiff.get(find(rep[keep[t]]))) body.push([keep[t], keep[t + 1], keep[t + 2]]);
  const P = (i) => [h.P[i * 3], h.P[i * 3 + 1], h.P[i * 3 + 2]];
  const mix = (list) => { const m = new Map(); for (const [b, w] of list) if (w > 0) m.set(b, (m.get(b) || 0) + w); const a = [...m].sort((x, y) => y[1] - x[1]).slice(0, 4), s = a.reduce((q, x) => q + x[1], 0); while (a.length < 4) a.push([0, 0]); return a.map(([b, w]) => [b, w / s]); };
  // the farthest skin or cloth along a ray from outside; o origin, d direction, both unit axes free
  const cast = (o, d) => { let best = null;
    for (const [a, b, c] of body) { const A = P(a), e = P(b).map((x, k) => x - A[k]), f = P(c).map((x, k) => x - A[k]), q = [d[1] * f[2] - d[2] * f[1], d[2] * f[0] - d[0] * f[2], d[0] * f[1] - d[1] * f[0]], det = e[0] * q[0] + e[1] * q[1] + e[2] * q[2]; if (Math.abs(det) < 1e-12) continue;
      const s = o.map((x, k) => x - A[k]), u = (s[0] * q[0] + s[1] * q[1] + s[2] * q[2]) / det; if (u < 0 || u > 1) continue; const r = [s[1] * e[2] - s[2] * e[1], s[2] * e[0] - s[0] * e[2], s[0] * e[1] - s[1] * e[0]], v = (d[0] * r[0] + d[1] * r[1] + d[2] * r[2]) / det; if (v < 0 || u + v > 1) continue;
      const t = (f[0] * r[0] + f[1] * r[1] + f[2] * r[2]) / det; if (t > 0 && (!best || t < best.t)) best = { t, w: [[a, 1 - u - v], [b, u], [c, v]] }; }
    if (!best) return null; const w = []; for (const [i, k] of best.w) for (let q = 0; q < 4; q++) w.push([h.J[i * 4 + q], h.W[i * 4 + q] * k]);
    return { p: o.map((x, k) => x + d[k] * best.t), w: mix(w.map(([b, k]) => [/upperarm|clavicle|neck/.test(bones[b]) ? B("spine_03") : b, k])) }; };
  const sheet = (rows, uv, back) => { const V = [], F = [], C = rows[0].length;
    rows.forEach((row, q) => row.forEach((p, i) => V.push({ ...p, uv: uv(q, i) })));
    for (let q = 0; q + 1 < rows.length; q++) for (let i = 0; i + 1 < C; i++) { const a = q * C + i, b = a + 1, c = a + C, d = c + 1; F.push([a, c, b], [b, c, d]); }
    for (const flip of back ? [false, true] : [false]) { const f2 = flip ? F.map((f) => [f[0], f[2], f[1]]) : F, sum = new Map(), k = (p) => p.map((x) => Math.round(x * 1e5)).join(), good = [];
      for (const f of f2) { const [a, b, c] = f.map((i) => V[i].p), e = b.map((x, i) => x - a[i]), g = c.map((x, i) => x - a[i]), n = [e[1] * g[2] - e[2] * g[1], e[2] * g[0] - e[0] * g[2], e[0] * g[1] - e[1] * g[0]]; if (Math.hypot(...n) < 1e-9) continue; good.push(f); for (const i of f) { const s = sum.get(k(V[i].p)) || [0, 0, 0]; sum.set(k(V[i].p), s.map((x, q) => x + n[q])); } }
      const b0 = nv + add.POSITION.length / 3; for (const v of V) { const n = sum.get(k(v.p)) || [0, 0, 1], l = Math.hypot(...n) || 1; add.POSITION.push(...v.p); add.NORMAL.push(...n.map((x) => x / l)); add.TEXCOORD_0.push(...v.uv); add.JOINTS_0.push(...v.w.map((x) => x[0])); add.WEIGHTS_0.push(...v.w.map((x) => x[1])); }
      for (const f of good) keep.push(...f.map((i) => b0 + i)); } };
  const { top = 1.38, waist = 1.07, hem = 0.56, bib = 0.1, hip = 0.15, wide = 0.2, gap = 0.014 } = S, M = S.across ?? 12, ys = [];
  for (let q = 0; q < 6; q++) ys.push(top + (waist - top) * q / 5); for (let q = 1; q <= 9; q++) ys.push(waist + (hem - waist) * q / 9);
  const W = (y) => y > waist ? bib + (hip - bib) * ((top - y) / (top - waist)) ** 1.6 : hip + (wide - hip) * Math.min(1, (waist - y) / (waist - hem)) ** 0.8;
  const [tu, tv, tw, th] = T.cloth, rows = []; let last = null;
  const front = (x, y) => { const c = cast([x, y, 0.6], [0, 0, -1]); return c && c.p[2] > -0.06 ? c : null; }, chest = [];   // the bib is stretched from the chest to the belly
  for (let i = 0; i <= M; i++) { const z = ys.slice(0, 6).map((y) => front((2 * i / M - 1) * W(y), y)?.p[2] ?? -0.02); chest.push(z.map((v, q) => { let m = v; for (let a = 0; a <= q; a++) for (let b = q; b < 6; b++) if (b > a) m = Math.max(m, z[a] + (z[b] - z[a]) * (q - a) / (b - a)); return m; })); }
  for (const y of ys) {
    const xs = Array.from({ length: M + 1 }, (_, i) => (2 * i / M - 1) * W(y)), hit = xs.map((x) => front(x, y)), qy = ys.indexOf(y);
    let z = hit.map((c, i) => Math.max(c ? c.p[2] : -0.02, qy < 6 ? chest[i][qy] : -9));
    z = z.map((v, i) => { let m = v; for (let a = 0; a <= i; a++) for (let b = i; b <= M; b++) if (b > a) m = Math.max(m, z[a] + (z[b] - z[a]) * (i - a) / (b - a)); return m; });   // stretched over hollows
    if (last && y < waist) z = z.map((v, i) => Math.max(v, last[i] - 0.004));                    // the skirt hangs, it does not cling
    last = z; const k = y >= waist ? 0 : Math.min(1, (waist - y) / (waist - hem));
    rows.push(xs.map((x, i) => { const s = Math.min(1, Math.max(0, x / 0.16 + 0.5)), sm = s * s * (3 - 2 * s), g = gap + 0.022 * k + (k > 0 ? 0.007 * k * Math.cos(i * 2.1) : 0);
      const skirt = [[B("pelvis"), 1 - 0.82 * Math.min(1, k * 1.7)], [B("thigh_l"), 0.82 * Math.min(1, k * 1.7) * sm], [B("thigh_r"), 0.82 * Math.min(1, k * 1.7) * (1 - sm)]];
      const near = hit.map((c, j) => [c, Math.abs(j - i)]).filter(([c]) => c).sort((a, b) => a[1] - b[1])[0], own = near ? near[0].w : [[B("pelvis"), 1]], m = Math.min(1, k * 4); return { p: [x, y, z[i] + g], w: k > 0 ? mix([...own.map(([b, w]) => [b, w * (1 - m)]), ...skirt.map(([b, w]) => [b, w * m])]) : own }; }));
  }
  sheet(rows, (q, i) => [tu + tw * i / M, tv + th * (top - ys[q]) / (top - hem)], true);
  // shoulder straps: up the chest, over the shoulder, down the back to the waist band
  for (const sx of [-1, 1]) { const line = [], x0 = sx * (bib - 0.012), hw = 0.013, put = (x, c, n) => c && line.push([-hw, hw].map((e) => ({ p: [x + e, c.p[1] + n[1] * 0.008, c.p[2] + n[2] * 0.008], w: c.w })));
    for (const y of [top - 0.02, top + 0.03, top + 0.07]) put(x0, cast([x0, y, 0.6], [0, 0, -1]), [0, 0, 1]);
    let ridge = top + 0.13; for (const z of [0.02, -0.03, -0.08]) { const c = [1, 0.93, 1.07, 0.86, 1.14].map((f) => cast([x0 * f, 2.2, z], [0, -1, 0])).find((q) => q && q.p[1] > top + 0.05 && q.p[1] < top + 0.24);   // some shirts are open under the shoulder piece
      if (c) ridge = c.p[1]; put(x0, c ?? { p: [x0, ridge - 0.012, z], w: [[B("spine_03"), 1], [0, 0], [0, 0], [0, 0]] }, [0, 1, 0]); }
    for (let q = 0; q < 6; q++) { const x = x0 * (1 - 0.45 * q / 5), y = top + 0.04 + (waist - top - 0.04) * q / 5; put(x, cast([x, y, -0.6], [0, 0, 1]), [0, 0, -1]); }
    if (S.straps !== false) sheet(line, (q, i) => [T.trim[0] + T.trim[2] * i, T.trim[1] + T.trim[3] * (q % 2)], true); }
  const N = 28, band = [0.016, -0.016].map((e) => Array.from({ length: N + 1 }, (_, i) => { const a = 2 * Math.PI * i / N, d = [Math.sin(a), 0, Math.cos(a)], c = cast([d[0] * 0.8, waist + e, d[2] * 0.8], [-d[0], 0, -d[2]]); return { p: [c.p[0] + d[0] * (gap + 0.007), waist + e, c.p[2] + d[2] * (gap + 0.007)], w: c.w }; }));
  sheet(band, (q, i) => [T.trim[0] + T.trim[2] * q, T.trim[1] + T.trim[3] * (i % 2)], true);
  console.log(`${id}: apron ${add.POSITION.length / 3} vertices`);
}
const more = add.POSITION.length / 3;
const grow = (acc, vals) => { const n = acc.getElementSize(), o = acc.getArray(), f = acc.getNormalized() ? { 1: o.constructor === Int8Array ? 127 : 255, 2: o.constructor === Int16Array ? 32767 : 65535 }[o.BYTES_PER_ELEMENT] : 1, b = new o.constructor(o.length + more * n); b.set(o); for (let i = 0; i < vals.length; i++) b[o.length + i] = f === 1 ? vals[i] : Math.round(vals[i] * f); if (f !== 1 && n === 4 && acc === prim.getAttribute("WEIGHTS_0")) for (let i = o.length; i < b.length; i += 4) b[i] += f - b[i] - b[i + 1] - b[i + 2] - b[i + 3]; acc.setArray(b); };
if (more) for (const s of prim.listSemantics()) { if (!add[s]) throw new Error(`${s} not handled`); grow(prim.getAttribute(s), add[s]); }
const used = new Map(); for (const i of keep) if (!used.has(i)) used.set(i, used.size);
for (const s of prim.listSemantics()) { const a = prim.getAttribute(s), n = a.getElementSize(), o = a.getArray(), b = new o.constructor(used.size * n); for (const [i, j] of used) for (let k = 0; k < n; k++) b[j * n + k] = o[i * n + k]; a.setArray(b); }
I.setArray((used.size > 65535 ? Uint32Array : Uint16Array).from(keep.map((i) => used.get(i))));
await io.write(out, doc);
