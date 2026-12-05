// Unbaked texels: a few triangles of an image-to-3D hero can map onto an empty (black) spot of the atlas, often with a
// near-zero UV area, so no texture paint reaches them and they show as a black tick (Juno's left temple: four reviews and
// every repaint missed it, because the projection and the texel fill both skip a triangle with no texel area). This gives
// every vertex whose texel is (near) black, inside an optional box, the UV of the nearest vertex whose texel is painted.
// Geometry, weights and every other UV stay as they are.
//   node uv_snap.mjs IN.glb ALBEDO.jpg OUT.glb [--lum 6] [--box x0,x1,y0,y1,z0,z1]   (GLB metres: y up, the hero faces +Z)
import fs from "node:fs";
import jpeg from "jpeg-js";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const [src, albedo, dst] = argv;
const LUM = +opt("--lum", 6), box = opt("--box", null)?.split(",").map(Number);
const im = jpeg.decode(fs.readFileSync(albedo), { useTArray: true, maxMemoryUsageInMB: 1024 });
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives())
  .sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION").getArray(), UVa = prim.getAttribute("TEXCOORD_0");
// compress-hd stores UVs as normalized integers: work in 0..1 floats and write back in the accessor's own type
const raw = UVa.getArray(), norm = UVa.getNormalized(), scale = !norm ? 1 : raw instanceof Uint16Array ? 65535 : raw instanceof Uint8Array ? 255 : 1;
const UV = Float64Array.from(raw, (x) => x / scale);
const n = P.length / 3;
const lum = (v) => {
  const x = Math.min(im.width - 1, Math.max(0, Math.floor(UV[v * 2] * im.width))), y = Math.min(im.height - 1, Math.max(0, Math.floor(UV[v * 2 + 1] * im.height)));
  const i = (y * im.width + x) * 4; return 0.299 * im.data[i] + 0.587 * im.data[i + 1] + 0.114 * im.data[i + 2];
};
const inBox = (v) => !box || (P[v * 3] >= box[0] && P[v * 3] <= box[1] && P[v * 3 + 1] >= box[2] && P[v * 3 + 1] <= box[3] && P[v * 3 + 2] >= box[4] && P[v * 3 + 2] <= box[5]);
const bad = [], good = [];
for (let v = 0; v < n; v++) (lum(v) <= LUM && inBox(v) ? bad : good).push(v);
let moved = 0;
for (const v of bad) {
  let best = -1, bd = 1e9;
  for (const g of good) {
    const d = (P[v * 3] - P[g * 3]) ** 2 + (P[v * 3 + 1] - P[g * 3 + 1]) ** 2 + (P[v * 3 + 2] - P[g * 3 + 2]) ** 2;
    if (d < bd && lum(g) > LUM * 4) { bd = d; best = g; }
  }
  if (best >= 0 && bd < 0.03 * 0.03) { UV[v * 2] = UV[best * 2]; UV[v * 2 + 1] = UV[best * 2 + 1]; moved++; }
}
UVa.setArray(scale === 1 ? Float32Array.from(UV) : raw.constructor.from(UV, (x) => Math.round(Math.min(1, Math.max(0, x)) * scale)));
await io.write(dst, doc);
console.log(`uv_snap: ${bad.length} vertices on black texels${box ? " in the box" : ""}, ${moved} took the UV of a painted neighbour within 3 cm`);
