// Tilt a rigid accessory that accessory_attach.py placed (hero pipeline, P2): turns the vertices of the accessory
// (the ones textured from the atlas's right third, u > 2/3, and bound 100 % to BONE) about their own centre, around the
// front-back axis, and shifts them. Used for Odo's club: the "back" socket stands it upright along the spine, half
// hidden by his hood; his portrait has it slung diagonally over the shoulder.
//   node piece_tilt.mjs IN.glb OUT.glb BONE DEGREES [dx dy dz [THICK]]   (metres in the model's own space: y up, z front-back)
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const [src, dst, bone, degS, dx = "0", dy = "0", dz = "0", thick = "1"] = process.argv.slice(2);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName()), b = jn.indexOf(bone);
if (b < 0) throw new Error("no bone " + bone);
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), N = prim.getAttribute("NORMAL"), UV = prim.getAttribute("TEXCOORD_0"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
const sel = [], p = [0, 0, 0], u = [0, 0], j = [0, 0, 0, 0], w = [0, 0, 0, 0];
for (let i = 0; i < P.getCount(); i++) { UV.getElement(i, u); J.getElement(i, j); W.getElement(i, w); let k = 0; for (let q = 1; q < 4; q++) if (w[q] > w[k]) k = q; if (u[0] > 0.667 && j[k] === b && w[k] > 0.99) sel.push(i); }
const c = [0, 0, 0]; for (const i of sel) { P.getElement(i, p); for (let q = 0; q < 3; q++) c[q] += p[q] / sel.length; }
const a = +degS * Math.PI / 180, ca = Math.cos(a), sa = Math.sin(a);
for (const i of sel) {
  // THICK widens the piece across its upright axis first (a TRELLIS club comes out slimmer than the portrait's log)
  P.getElement(i, p); const x = (p[0] - c[0]) * +thick, y = p[1] - c[1], z = c[2] + (p[2] - c[2]) * +thick;
  P.setElement(i, [c[0] + x * ca - y * sa + +dx, c[1] + x * sa + y * ca + +dy, z + +dz]);
  if (N) { N.getElement(i, p); N.setElement(i, [p[0] * ca - p[1] * sa, p[0] * sa + p[1] * ca, p[2]]); }
}
await io.write(dst, doc);
console.log(`tilted ${sel.length} vertices on ${bone} by ${degS} deg about ${c.map((x) => x.toFixed(2))}, shift ${dx} ${dy} ${dz}`);
