// Take off the flakes that float beside a generated hero and give a weapon its broken shaft back (roster check, 2026-12-26).
// Image-to-3D heroes were cut from one fused mesh: scraps of cape, shaft or hand ended up on the head or a leg and hover
// beside the body, and a mace or staff lost the middle of its shaft.
//   drop  welded pieces to take off, named by their vertex count in the file on main (the run stops when one is missing)
//   rod   a plain round shaft from a to b (bind pose, metres), rigid on `bone`, coloured like the vertex nearest `paint`
// Triangle order, face shapes and the other vertices stay.
//
//   node flake_fix.mjs [--out DIR] HERO ...
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const FIX = JSON.parse(fs.readFileSync(path.join(HERE, "flake_fix.json"), "utf8"));
const args = process.argv.slice(2); let OUT = path.join(HERE, "heroes_hd");
if (args[0] === "--out") { OUT = path.resolve(args[1]); args.splice(0, 2); }

for (const id of args) {
  const cfg = FIX[id]; if (!cfg) throw new Error(`${id}: not in flake_fix.json`);
  const file = path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`), h = loadHero(file), nv = h.nv;
  const key = new Map(), rep = new Int32Array(nv); for (let i = 0; i < nv; i++) { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
  const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < h.I.length; t += 3) { const a = find(rep[h.I[t]]); par[find(rep[h.I[t + 1]])] = a; par[find(rep[h.I[t + 2]])] = a; }
  const size = new Map(); for (let i = 0; i < nv; i++) if (rep[i] === i) size.set(find(i), (size.get(find(i)) || 0) + 1);
  const off = new Set(); for (const n of cfg.drop || []) { const c = [...size].filter(([r, s]) => s === n && !off.has(r)); if (!c.length) throw new Error(`${id}: no piece of ${n} vertices, already fixed?`); off.add(c[0][0]); }

  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(file);
  const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0], I = prim.getIndices(), idx = I.getArray();
  if (prim.getAttribute("POSITION").getCount() !== nv) throw new Error(`${id}: vertex count`);
  const keep = []; for (let t = 0; t < idx.length; t += 3) if (!off.has(find(rep[idx[t]]))) keep.push(idx[t], idx[t + 1], idx[t + 2]);
  const add = { POSITION: [], NORMAL: [], TEXCOORD_0: [], JOINTS_0: [], WEIGHTS_0: [], TANGENT: [], COLOR_0: [] };
  const uv = prim.getAttribute("TEXCOORD_0"), J = h.names.length ? h.joints.map((j) => h.names[j]) : [];
  for (const r of cfg.rods || []) {
    const { a, b, bone, paint } = r, N = 12, d = [0, 1, 2].map((k) => b[k] - a[k]), len = Math.hypot(...d), z = d.map((x) => x / len), up = Math.abs(z[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0];
    const cr = (u, v) => [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]], un = (v) => { const l = Math.hypot(...v); return v.map((x) => x / l); }, x = un(cr(up, z)), y = cr(z, x);
    let n = 0, bd = 9; for (let i = 0; i < nv; i++) { const e = Math.hypot(h.P[i * 3] - paint[0], h.P[i * 3 + 1] - paint[1], h.P[i * 3 + 2] - paint[2]); if (e < bd) { bd = e; n = i; } }
    const c = uv.getElement(n, []), joint = J.indexOf(bone); if (joint < 0) throw new Error(`${id}: no bone ${bone}`);
    const rings = [[0, 0], [0, 1], [0.33, 1.04], [0.66, 0.98], [1, 1], [1, 0]], base = nv + add.POSITION.length / 3;
    for (const [s, k] of rings) for (let i = 0; i < N; i++) {
      const w = (i / N) * 2 * Math.PI, nn = [0, 1, 2].map((q) => x[q] * Math.cos(w) + y[q] * Math.sin(w)), out = k ? nn : z.map((v) => (s ? v : -v));
      add.POSITION.push(...[0, 1, 2].map((q) => a[q] + d[q] * s + nn[q] * r.radius * k)); add.NORMAL.push(...out); add.TANGENT.push(...(k ? z : x), 1); add.COLOR_0.push(1, 1, 1, 1);
      add.TEXCOORD_0.push(c[0] + Math.cos(w) * 0.0005, c[1] + s * 0.001); add.JOINTS_0.push(joint, 0, 0, 0); add.WEIGHTS_0.push(1, 0, 0, 0);
    }
    for (let q = 0; q + 1 < rings.length; q++) for (let i = 0; i < N; i++) { const p = base + q * N + i, o = base + q * N + (i + 1) % N; keep.push(p, o, o + N, p, o + N, p + N); }
  }
  const more = add.POSITION.length / 3;
  if (more) {
    const grow = (acc, vals) => { const n = acc.getElementSize(), o = acc.getArray(), f = acc.getNormalized() ? { 1: o.constructor === Int8Array ? 127 : 255, 2: o.constructor === Int16Array ? 32767 : 65535 }[o.BYTES_PER_ELEMENT] : 1, b = new o.constructor(o.length + more * n); b.set(o); if (vals) { const m = vals.length / more; for (let i = 0; i < more; i++) for (let k = 0; k < n; k++) b[o.length + i * n + k] = o instanceof Float32Array ? vals[i * m + k] : Math.round(vals[i * m + k] * f); } acc.setArray(b); };
    for (const s of prim.listSemantics()) { if (!add[s]) throw new Error(`${id}: ${s} not handled`); grow(prim.getAttribute(s), add[s]); }
    for (const t of prim.listTargets()) for (const a of t.listAttributes()) grow(a, null);
  }
  I.setArray(nv + more > 65535 ? Uint32Array.from(keep) : new idx.constructor(keep));
  fs.mkdirSync(OUT, { recursive: true }); await io.write(path.join(OUT, `SB_Hero_${id}_HD.glb`), doc);
  console.log(`${id}: ${off.size} pieces off, ${(cfg.rods || []).length} rods, triangles ${idx.length / 3} -> ${keep.length / 3}`);
}
