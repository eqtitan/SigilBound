// Tilt a rigid accessory that accessory_attach.py placed (hero pipeline, P2): turns the vertices of the accessory
// (the ones textured from the atlas's right third, u > 2/3, and bound 100 % to BONE) about their own centre, around the
// front-back axis, and shifts them. Used for Odo's club: the "back" socket stands it upright along the spine, half
// hidden by his hood; his portrait has it slung diagonally over the shoulder.
//   node piece_tilt.mjs IN.glb OUT.glb BONE DEGREES [dx dy dz [THICK]]   (metres in the model's own space: y up, z front-back)
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const argvAll = process.argv.slice(2), flag = (k) => { const i = argvAll.indexOf(k); return i >= 0 ? argvAll[i + 1] : null; };
// --to BONE   rebind the accessory to another bone (a calmer one: the chest bone swings a club into the head)
// --cap-wood  faces of the accessory's upper end that face up (a club's sawn end) take one pale wood texel of its own
//             bark instead of their paint (TRELLIS filled Odo's sawn end with moss green: it read as a gem)
const flagVals = new Set(["--to"].map(flag).filter(Boolean));
const [src, dst, bone, degS, dx = "0", dy = "0", dz = "0", thick = "1"] = argvAll.filter((a) => !a.startsWith("--") && !flagVals.has(a));
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName()), b = jn.indexOf(bone);
if (b < 0) throw new Error("no bone " + bone);
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), N = prim.getAttribute("NORMAL"), UV = prim.getAttribute("TEXCOORD_0"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
const sel = [], p = [0, 0, 0], u = [0, 0], j = [0, 0, 0, 0], w = [0, 0, 0, 0];
for (let i = 0; i < P.getCount(); i++) { UV.getElement(i, u); J.getElement(i, j); W.getElement(i, w); let k = 0; for (let q = 1; q < 4; q++) if (w[q] > w[k]) k = q; if (u[0] > 0.667 && j[k] === b && w[k] > 0.99) sel.push(i); }
const c = [0, 0, 0]; for (const i of sel) { P.getElement(i, p); for (let q = 0; q < 3; q++) c[q] += p[q] / sel.length; }
if (argvAll.includes("--cap-wood")) {
  const fsm = await import("node:fs"), pathm = await import("node:path"), jpeg = (await import("jpeg-js")).default;
  const albF = src.replace(/.glb$/, "_albedo.jpg"), im = jpeg.decode(fsm.readFileSync(albF), { useTArray: true });
  // palest brown texel of the accessory's own texture: hue 15-45 degrees, some saturation, 90th percentile of value
  const cand = [];
  for (const i of sel) { UV.getElement(i, u); const x = Math.min(im.width - 1, Math.floor(u[0] * im.width)), y = Math.min(im.height - 1, Math.floor(u[1] * im.height)), q = (y * im.width + x) * 4;
    const r = im.data[q] / 255, g = im.data[q + 1] / 255, bl = im.data[q + 2] / 255, mx = Math.max(r, g, bl), mn = Math.min(r, g, bl);
    if (mx - mn < 0.08 || !(r >= g && g >= bl)) continue;   // brown: red >= green >= blue
    cand.push({ v: mx, uv: [u[0], u[1]] }); }
  cand.sort((a, b2) => a.v - b2.v);
  const wood = cand.length ? cand[Math.floor(cand.length * 0.9)].uv : null;
  let top = -1e9; for (const i of sel) { P.getElement(i, p); if (p[1] > top) top = p[1]; }
  let n = 0; const selSet = new Set(sel), idx = prim.getIndices().getArray(), nn = [0, 0, 0];
  if (wood && N) for (let t = 0; t < idx.length; t += 3) {
    const tri = [idx[t], idx[t + 1], idx[t + 2]]; if (!tri.every((v) => selSet.has(v))) continue;
    let up = 0, hi = 0; for (const v of tri) { N.getElement(v, nn); up += nn[1] / 3; P.getElement(v, p); hi += p[1] / 3; }
    if (up > 0.55 && hi > top - 0.16) { for (const v of tri) UV.setElement(v, wood); n++; }
  }
  console.log(`cap-wood: ${n} faces of the upper end set to a pale wood texel`);
}
const to = flag("--to");
if (to) { const nb = jn.indexOf(to); if (nb < 0) throw new Error("no bone " + to); for (const i of sel) { J.setElement(i, [nb, 0, 0, 0]); W.setElement(i, [1, 0, 0, 0]); } console.log(`rebound ${sel.length} vertices to ${to}`); }
const a = +degS * Math.PI / 180, ca = Math.cos(a), sa = Math.sin(a);
for (const i of sel) {
  // THICK widens the piece across its upright axis first (a TRELLIS club comes out slimmer than the portrait's log)
  P.getElement(i, p); const x = (p[0] - c[0]) * +thick, y = p[1] - c[1], z = c[2] + (p[2] - c[2]) * +thick;
  P.setElement(i, [c[0] + x * ca - y * sa + +dx, c[1] + x * sa + y * ca + +dy, z + +dz]);
  if (N) { N.getElement(i, p); N.setElement(i, [p[0] * ca - p[1] * sa, p[0] * sa + p[1] * ca, p[2]]); }
}
await io.write(dst, doc);
console.log(`tilted ${sel.length} vertices on ${bone} by ${degS} deg about ${c.map((x) => x.toFixed(2))}, shift ${dx} ${dy} ${dz}`);
