// Remove a listed set of triangles from a hero's main primitive (index list only: vertex order, weights, UVs, morph
// targets and the order of the remaining triangles stay, so face locks, hair layers and chains still fit).
// The list comes from a selector that says WHY those triangles (e.g. blenderforge/back_hair_select.py).
//   node drop_tris.mjs IN.glb LIST.json [OUT.glb]
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const [src, list, dst] = process.argv.slice(2);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const I = prim.getIndices(), idx = I.getArray(), nt = idx.length / 3, drop = new Set(JSON.parse(fs.readFileSync(list, "utf8")));
const cap = (prim.getExtras() || {}).hairCap || 0;
for (const t of drop) if (t < 0 || t >= nt - cap) throw new Error(`triangle ${t} is outside the body's triangles (0..${nt - cap - 1})`);
const keep = []; for (let t = 0; t < nt; t++) if (!drop.has(t)) keep.push(idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]);
I.setArray(new idx.constructor(keep));
await io.write(dst || src, doc);
console.log(`${src}: ${drop.size} triangles removed, ${nt} -> ${keep.length / 3}`);
