// Unbaked texels: a few triangles of an image-to-3D hero can map onto an empty (black) spot of the atlas, often with a
// near-zero UV area, so no texture paint reaches them and they show as a black tick (Juno's left temple: four reviews and
// every repaint missed it, because the projection and the texel fill both skip a triangle with no texel area). This gives
// every vertex whose texel is (near) black, inside an optional box, the UV of the nearest vertex whose texel is painted.
// Geometry, weights and every other UV stay as they are.
//   node uv_snap.mjs IN.glb ALBEDO.jpg OUT.glb [--lum 6] [--piece] [--box x0,x1,y0,y1,z0,z1]   (GLB metres: y up, the hero faces +Z)
//   --piece: whole separate pieces (a stud, a rivet) that are mostly black take ONE painted UV, the painted vertex nearest the
//   piece's centre: vertex by vertex their triangles stretched across the atlas and came out striped (Dorian's strap studs).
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
if (argv.includes("--piece")) {
  const I = prim.getIndices().getArray(), par = Int32Array.from({ length: n }, (_, i) => i), key = new Map();
  const root = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let v = 0; v < n; v++) { const k = [0, 1, 2].map((i) => Math.round(P[v * 3 + i] * 5000)).join(); if (key.has(k)) par[root(v)] = root(key.get(k)); else key.set(k, v); }
  for (let i = 0; i < I.length; i += 3) { par[root(I[i + 1])] = root(I[i]); par[root(I[i + 2])] = root(I[i]); }
  const black = new Set(bad), pieces = new Map();
  for (let v = 0; v < n; v++) { const q = root(v); (pieces.get(q) || pieces.set(q, []).get(q)).push(v); }
  for (const c of pieces.values()) {
    if (!c.every(inBox) || c.filter((v) => black.has(v)).length <= c.length / 2) continue;
    const own = new Set(c), m = [0, 1, 2].map((i) => c.reduce((a, v) => a + P[v * 3 + i], 0) / c.length);
    let best = -1, bd = 1e9;
    for (const g of good) { if (own.has(g) || lum(g) <= LUM * 4) continue; const d = Math.hypot(P[g * 3] - m[0], P[g * 3 + 1] - m[1], P[g * 3 + 2] - m[2]); if (d < bd) { bd = d; best = g; } }
    if (best < 0 || bd > 0.06) continue;
    const u = [UV[best * 2], UV[best * 2 + 1]]; for (const v of c) { UV[v * 2] = u[0]; UV[v * 2 + 1] = u[1]; moved++; }
  }
} else for (const v of bad) {
  let best = -1, bd = 1e9;
  for (const g of good) {
    const d = (P[v * 3] - P[g * 3]) ** 2 + (P[v * 3 + 1] - P[g * 3 + 1]) ** 2 + (P[v * 3 + 2] - P[g * 3 + 2]) ** 2;
    if (d < bd && lum(g) > LUM * 4) { bd = d; best = g; }
  }
  if (best >= 0 && bd < 0.03 * 0.03) { UV[v * 2] = UV[best * 2]; UV[v * 2 + 1] = UV[best * 2 + 1]; moved++; }
}
UVa.setArray(scale === 1 ? Float32Array.from(UV) : raw.constructor.from(UV, (x) => Math.round(Math.min(1, Math.max(0, x)) * scale)));
await io.write(dst, doc);
console.log(`uv_snap: ${bad.length} vertices on black texels${box ? " in the box" : ""}, ${moved} took the UV of a painted neighbour`);
