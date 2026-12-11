// Gives the flat patches that i3d_rig closes holes with ("capped N holes") the colour of the surface beside them. A cap is one
// texel stretched over several triangles, taken from anywhere on the rim: a fur-brown one sat on Holt's steel cheek guard (2026-12-11).
//   node cap_colour.mjs HERO --box X0,X1,Y0,Y1,Z0,Z1 --like X,Y,Z      (rest pose, GLB metres; --like: a point on the right surface)
import path from "node:path"; import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const here = path.dirname(fileURLToPath(import.meta.url)), [hero, ...r] = process.argv.slice(2), o = (k) => r[r.indexOf("--" + k) + 1].split(",").map(Number);
const file = path.join(here, "heroes_hd", `SB_Hero_${hero}_HD.glb`), io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(file), b = o("box"), like = o("like");
let n = 0;
for (const p of doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives())) {
  const P = p.getAttribute("POSITION"), T = p.getAttribute("TEXCOORD_0"), I = p.getIndices().getArray(), g = (a, i) => a.getElement(i, []); let best = [9, null]; const caps = [];
  for (let t = 0; t < I.length; t += 3) {
    const q = [0, 1, 2].map((k) => g(P, I[t + k])), u = [0, 1, 2].map((k) => g(T, I[t + k])), c = [0, 1, 2].map((a) => (q[0][a] + q[1][a] + q[2][a]) / 3);
    const flat = Math.abs((u[1][0] - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (u[1][1] - u[0][1])) < 1e-9;
    if (flat) { if (c.every((v, a) => v >= b[a * 2] && v <= b[a * 2 + 1])) caps.push(t); continue; }
    const d = Math.hypot(c[0] - like[0], c[1] - like[1], c[2] - like[2]); if (d < best[0]) best = [d, [0, 1].map((a) => (u[0][a] + u[1][a] + u[2][a]) / 3)];
  }
  for (const t of caps) { for (let k = 0; k < 3; k++) T.setElement(I[t + k], best[1]); n++; }
}
if (!n) { console.error(`${hero}: no cap in the box`); process.exit(1); }
await io.write(file, doc); console.log(`${hero}: ${n} cap triangles take the colour at ${like}`);
