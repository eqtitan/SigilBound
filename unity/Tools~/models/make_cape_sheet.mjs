// a flat cape sheet (seen from behind, upright, +Y up, facing +Z), UV 0..1, textured with the swatch: the input for
// accessory_attach back:chain, which rebuilds the cloth on chains and maps --planar onto it
import fs from "node:fs";
import { Document, NodeIO } from "@gltf-transform/core";
const [png, out] = process.argv.slice(2);
const W = 0.9, H = 1.25, NX = 8, NY = 10, d = 0.004;
const P = [], UV = [], I = [];
for (const side of [0, 1]) for (let j = 0; j <= NY; j++) for (let i = 0; i <= NX; i++) {
  const u = i / NX, v = j / NY, w = W * (0.78 + 0.22 * v);       // a little wider at the hem
  P.push((u - 0.5) * w, H * (1 - v), side ? -d : d); UV.push(u, v);
}
const row = NX + 1, half = (NY + 1) * row;
for (let j = 0; j < NY; j++) for (let i = 0; i < NX; i++) {
  const a = j * row + i, b = a + 1, c = a + row, e = c + 1;
  I.push(a, c, b, b, c, e);                                   // front
  I.push(half + a, half + b, half + c, half + b, half + e, half + c);   // back
}
const doc = new Document(); const buf = doc.createBuffer();
const tex = doc.createTexture("cape").setImage(fs.readFileSync(png)).setMimeType("image/png");
const mat = doc.createMaterial("cape").setBaseColorTexture(tex).setDoubleSided(true);
const prim = doc.createPrimitive()
  .setAttribute("POSITION", doc.createAccessor().setType("VEC3").setArray(new Float32Array(P)).setBuffer(buf))
  .setAttribute("TEXCOORD_0", doc.createAccessor().setType("VEC2").setArray(new Float32Array(UV)).setBuffer(buf))
  .setIndices(doc.createAccessor().setType("SCALAR").setArray(new Uint32Array(I)).setBuffer(buf)).setMaterial(mat);
const mesh = doc.createMesh("cape").addPrimitive(prim);
doc.createScene().addChild(doc.createNode("cape").setMesh(mesh));
await new NodeIO().write(out, doc); console.log("cape sheet", P.length / 3, "verts");
