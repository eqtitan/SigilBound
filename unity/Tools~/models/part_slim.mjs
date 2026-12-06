// Slim the top of an upright prop toward its long axis (a spear head TRELLIS made fat and fish-shaped, Stormbearer 2026-12-05):
// vertices above FROM (fraction of the height, +Y up as generated) move toward the shaft axis by SCALE in X and Z, easing in
// over EASE of the height so the shaft and the blade still meet cleanly. UVs, texture and the rest of the mesh stay as they are.
//   node part_slim.mjs IN.glb OUT.glb FROM SCALE [EASE]
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const [src, dst, fromS, scaleS, easeS] = process.argv.slice(2);
const FROM = +fromS, SCALE = +scaleS, EASE = +(easeS ?? 0.05);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS); const doc = await io.read(src);
let lo = Infinity, hi = -Infinity, prims = [];
for (const m of doc.getRoot().listMeshes()) for (const p of m.listPrimitives()) { const a = p.getAttribute("POSITION"); prims.push(a); for (let i = 0; i < a.getCount(); i++) { const y = a.getElement(i, [])[1]; lo = Math.min(lo, y); hi = Math.max(hi, y); } }
// the shaft axis: mean x, z of the vertices in the middle third
let sx = 0, sz = 0, n = 0;
for (const a of prims) for (let i = 0; i < a.getCount(); i++) { const v = a.getElement(i, []); const f = (v[1] - lo) / (hi - lo); if (f > 0.33 && f < 0.66) { sx += v[0]; sz += v[2]; n++; } }
sx /= n; sz /= n; let moved = 0;
for (const a of prims) for (let i = 0; i < a.getCount(); i++) {
  const v = a.getElement(i, []); const f = (v[1] - lo) / (hi - lo); if (f < FROM) continue;
  const k = 1 + (SCALE - 1) * Math.min(1, (f - FROM) / EASE);
  a.setElement(i, [sx + (v[0] - sx) * k, v[1], sz + (v[2] - sz) * k]); moved++;
}
await io.write(dst, doc); console.log(`part_slim: ${moved} vertices above ${FROM} of the height moved toward the shaft by ${SCALE}`);
