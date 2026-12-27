// Which part of a hero's atlas belongs to a cape, a hood or a thing in the hand (2026-12-26): writes the triangles with their place on
// the body, so cloth_dress.py can paint them by where they are (folds, hem, leaves, fur) and not by the scattered atlas islands.
//
//   node cloth_dress.mjs ID IN.glb PARTS.json      (rules: cloth_dress.json)
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero } from "./tear_check.mjs";

const [id, src, out] = process.argv.slice(2), S = JSON.parse(fs.readFileSync(new URL("./cloth_dress.json", import.meta.url), "utf8"))[id];
const h = loadHero(src), nv = h.nv, bones = h.joints.map((j) => h.names[j]), doc = await new NodeIO().registerExtensions(ALL_EXTENSIONS).read(src);
const prim = doc.getRoot().listMeshes()[0].listPrimitives()[0], idx = prim.getIndices().getArray(), U = prim.getAttribute("TEXCOORD_0"), N = prim.getAttribute("NORMAL");
const key = new Map(), rep = Int32Array.from({ length: nv }, (_, i) => { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); return key.get(k); });
const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]); par[find(rep[idx[t + 1]])] = a; par[find(rep[idx[t + 2]])] = a; }
const pc = new Map();
for (let i = 0; i < nv; i++) { const r = find(rep[i]), p = pc.get(r) || { n: 0, b: new Set(), lo: [9, 9, 9], hi: [-9, -9, -9], t: [] }; pc.set(r, p); p.n++; for (let k = 0; k < 4; k++) if (h.W[i * 4 + k] > 0.02) p.b.add(bones[h.J[i * 4 + k]]); for (let k = 0; k < 3; k++) { p.lo[k] = Math.min(p.lo[k], h.P[i * 3 + k]); p.hi[k] = Math.max(p.hi[k], h.P[i * 3 + k]); } }
const r4 = (x) => Math.round(x * 1e5) / 1e5, parts = S.map(() => []), other = [];
for (let t = 0; t < idx.length; t += 3) { const p = pc.get(find(rep[idx[t]])), v = [0, 1, 2].map((k) => idx[t + k]), row = v.flatMap((i) => [...U.getElement(i, []), h.P[i * 3], h.P[i * 3 + 1], h.P[i * 3 + 2], N.getElement(i, [])[2]].map(r4));
  const k = S.findIndex((s) => p.n >= (s.min ?? 20) && [...p.b].some((b) => new RegExp(s.bone).test(b)) && (!s.only || [...p.b].every((b) => new RegExp(s.only).test(b))) && p.hi[1] - p.lo[1] >= (s.tall ?? 0) && p.hi[0] - p.lo[0] >= (s.wide ?? 0) && p.hi[1] - p.lo[1] <= (s.low ?? 9));
  if (k >= 0) parts[k].push(row); else other.push(row.filter((_, q) => q % 6 < 2)); }
console.log(id, parts.map((p, k) => `${S[k].as} ${p.length}`).join(", ")); fs.writeFileSync(out, JSON.stringify({ parts, other }));
