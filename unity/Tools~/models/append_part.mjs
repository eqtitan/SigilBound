// Append a modelled part to a hero mesh at exact model-space coordinates, rigid on one bone (regen worker A, 2026-12-05).
// Why: accessory_attach seats an item by socket rules (head_top rests it ON the head, then piece_tilt moves every Head
// piece together), so a part that must sit at an exact place (Kaelith's tiara on her brow, under the eclipse ring that
// piece_tilt moves) has no socket. This appends the part's triangles to the hero's single primitive, bound 100% to BONE,
// and points its UVs at texels already in the hero's atlas: every vertex whose part-UV v lies in a band is given the atlas
// UV of the texel nearest that band's colour (picked in a flat 5x5 patch), so no new texture is needed.
//   node append_part.mjs HERO.glb ALBEDO.jpg PART.glb OUT.glb BONE [--inside ...] [--blend LOWBONE:Y0,Y1] "v0-v1=R,G,B" [...]
// PART.glb is in the hero's own space (glTF, y up, metres). Run it before face-rig (no morph targets are extended).
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import jpeg from "jpeg-js";
import fs from "node:fs";

const argv0 = process.argv.slice(2); let inside = null;
// --inside Y0,Y1,YT,RX,RZ: before appending, the hero's BONE-rigid vertices in the front half between heights Y0 and Y1
// are pulled inside the ellipse RX (sides) x RZ (front) (an old part the new one replaces: Kaelith's lumpy generated
// tiara behind her modelled one); above YT the ellipse narrows to 65% within 2 cm, following the skull
{ const i = argv0.indexOf("--inside"); if (i >= 0) { inside = argv0[i + 1].split(",").map(Number); argv0.splice(i, 2); } }
// --blend LOWBONE:Y0,Y1: part vertices above Y1 are on BONE, below Y0 on LOWBONE, linear between (a drape that hangs from
// the head and rests on the shoulders: Kaelith's veil, Head above the neck, spine_03 below)
let blend = null; { const i = argv0.indexOf("--blend"); if (i >= 0) { const [bn, r] = argv0[i + 1].split(":"); blend = { bn, y: r.split(",").map(Number) }; argv0.splice(i, 2); } }
const [heroF, albF, partF, outF, bone, ...bands] = argv0;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(heroF), part = await io.read(partF);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
if (prim.listTargets().length) throw new Error("hero has morph targets: append before face-rig");
const skin = doc.getRoot().listSkins()[0], ji = skin.listJoints().findIndex((n) => n.getName() === bone);
if (ji < 0) throw new Error(`no joint ${bone}`);
const jlo = blend ? skin.listJoints().findIndex((n) => n.getName() === blend.bn) : -1;
if (blend && jlo < 0) throw new Error(`no joint ${blend.bn}`);
const alb = jpeg.decode(fs.readFileSync(albF), { useTArray: true }), W = alb.width, H = alb.height;
// the atlas texel nearest each band colour, in a flat patch (so a wrong neighbour never bleeds in)
const pick = (rgb) => { let best = null, bd = Infinity;
  for (let y = 2; y < H - 2; y += 2) for (let x = 2; x < W - 2; x += 2) {
    let d = 0, vmin = 1e9, vmax = -1e9;
    for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) { const o = ((y + dy) * W + x + dx) * 4, s = alb.data[o] + alb.data[o + 1] + alb.data[o + 2]; vmin = Math.min(vmin, s); vmax = Math.max(vmax, s); }
    if (vmax - vmin > 24) continue;
    const o = (y * W + x) * 4; d = (alb.data[o] - rgb[0]) ** 2 + (alb.data[o + 1] - rgb[1]) ** 2 + (alb.data[o + 2] - rgb[2]) ** 2;
    if (d < bd) { bd = d; best = [(x + 0.5) / W, (y + 0.5) / H, alb.data[o], alb.data[o + 1], alb.data[o + 2]]; } }
  return best; };
const B = bands.map((s) => { const [r, c] = s.split("="); const [v0, v1] = r.split("-").map(Number); const rgb = c.split(",").map(Number); const p = pick(rgb);
  console.log(`[append] band v ${v0}-${v1} -> atlas ${p[0].toFixed(4)},${p[1].toFixed(4)} rgb ${p.slice(2).join(",")} (wanted ${rgb.join(",")})`); return { v0, v1, uv: p }; });
const pp = part.getRoot().listMeshes().flatMap((m) => m.listPrimitives());
const get = (a, n) => (a ? Array.from(a.getArray()) : new Array(n).fill(0));
let P = get(prim.getAttribute("POSITION")), N = get(prim.getAttribute("NORMAL")), T = get(prim.getAttribute("TEXCOORD_0"));
let J = get(prim.getAttribute("JOINTS_0")), Wt = get(prim.getAttribute("WEIGHTS_0")), I = Array.from(prim.getIndices().getArray());
if (inside) {
  const [y0, y1, yt, rx, rz] = inside; let moved = 0;
  for (let v = 0; v < P.length / 3; v++) {
    if (J[v * 4] !== ji || Wt[v * 4] < 0.9) continue;
    const x = P[v * 3], y = P[v * 3 + 1], z = P[v * 3 + 2]; if (y < y0 || y > y1 || z < -0.02) continue;
    const f = y <= yt ? 1 : 1 - 0.35 * Math.min(1, (y - yt) / 0.02), a = rx * f, c = rz * f, e = Math.hypot(x / a, z / c);   // to the skull's narrowing within 2 cm above the band
    if (e > 1) { P[v * 3] = x / e; P[v * 3 + 2] = z / e; moved++; }
  }
  console.log(`[append] ${moved} ${bone} vertices pulled inside the new part`);
}
let added = 0, tris = 0;
for (const q of pp) {
  const qp = q.getAttribute("POSITION").getArray(), qn = q.getAttribute("NORMAL").getArray(), qt = q.getAttribute("TEXCOORD_0").getArray(), qi = q.getIndices().getArray();
  const base = P.length / 3, n = qp.length / 3;
  for (let v = 0; v < n; v++) {
    P.push(qp[v * 3], qp[v * 3 + 1], qp[v * 3 + 2]); N.push(qn[v * 3], qn[v * 3 + 1], qn[v * 3 + 2]);
    const vv = qt[v * 2 + 1], b = B.find((k) => vv >= k.v0 && vv <= k.v1) || B[0]; T.push(b.uv[0], b.uv[1]);
    if (blend) { const y = qp[v * 3 + 1], t = Math.max(0, Math.min(1, (y - blend.y[0]) / (blend.y[1] - blend.y[0])));
      if (t >= 1) { J.push(ji, 0, 0, 0); Wt.push(1, 0, 0, 0); } else if (t <= 0) { J.push(jlo, 0, 0, 0); Wt.push(1, 0, 0, 0); } else { J.push(ji, jlo, 0, 0); Wt.push(t, 1 - t, 0, 0); } }
    else { J.push(ji, 0, 0, 0); Wt.push(1, 0, 0, 0); }
  }
  for (const k of qi) I.push(base + k); added += n; tris += qi.length / 3;
}
const setA = (name, arr, Ctor) => prim.getAttribute(name).setArray(new Ctor(arr));
setA("POSITION", P, Float32Array); setA("NORMAL", N, Float32Array); setA("TEXCOORD_0", T, Float32Array);
const jA = prim.getAttribute("JOINTS_0"); jA.setArray(new (jA.getArray().constructor)(J)); setA("WEIGHTS_0", Wt, Float32Array);
const iA = prim.getIndices(); iA.setArray(P.length / 3 > 65535 ? new Uint32Array(I) : new (iA.getArray().constructor)(I));
await io.write(outF, doc);
console.log(`[append] ${added} vertices, ${tris} triangles on ${bone} -> ${outF}`);
