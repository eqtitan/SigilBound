// Trims a committed high-detail hero to its rarity's triangle band (owner decision 2026-12-03, MODEL_STANDARD 5a,
// rarity_bands.json) in place: meshoptimizer simplification of the hero's mesh, the same simplifier prepare-models uses
// for LOD1, with every vertex attribute kept (skin joints and weights, UVs, normals) and the face-rig morph targets
// compacted with the vertices. Bones, spring chains (sb_*), the skin and the materials are untouched, so every clip,
// face lock and physics chain still fits. Used for heroes a must-fix touches (2026-12-03); the poly-audit batches can
// use it for the rest.
//
//   node decimate-hd.mjs HERO TARGET_TRIS [--error 0.02]      (heroes_hd/SB_Hero_<HERO>_HD.glb, in place)
//
// Afterwards: node tear_check.mjs HERO (judge it against its line), node bake-maps.mjs HERO --force (the AO bake reads
// the mesh), and look at the hero in the clip sweep: a 25% trim of a kit hero is within what LOD1 (42%) already shows.
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { simplify, prune } from "@gltf-transform/functions";
import { MeshoptSimplifier } from "meshoptimizer";

const here = path.dirname(fileURLToPath(import.meta.url));
const [hero, target, ...rest] = process.argv.slice(2);
if (!hero || !target) { console.error("usage: node decimate-hd.mjs HERO TARGET_TRIS [--error E]"); process.exit(2); }
const error = rest.includes("--error") ? +rest[rest.indexOf("--error") + 1] : 0.02;
const file = path.join(here, "heroes_hd", `SB_Hero_${hero}_HD.glb`);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
await MeshoptSimplifier.ready;
const doc = await io.read(file);
const tris = () => doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).reduce((s, p) => s + (p.getIndices() ? p.getIndices().getCount() : p.getAttribute("POSITION").getCount()) / 3, 0);
const before = tris();
if (before <= +target) { console.log(`${hero}: ${before} triangles, already at or under ${target}`); process.exit(0); }
// one pass at the ratio, then nudge: the simplifier stops early when the error limit is reached
let ratio = +target / before;
for (let pass = 0; pass < 4 && tris() > +target * 1.005; pass++) {
  await doc.transform(simplify({ simplifier: MeshoptSimplifier, ratio: Math.min(1, ratio), error: error * (pass + 1), lockBorder: false }));
  ratio = +target / tris();
}
await doc.transform(prune({ keepAttributes: true, keepLeaves: true }));
await io.write(file, doc);
const morphs = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).reduce((s, p) => s + p.listTargets().length, 0);
console.log(`${hero}: ${before} -> ${tris()} triangles (target ${target}), morph targets kept: ${morphs}`);
