// Give a rigid accessory its own bone (hero pipeline P2/P3, regen worker A, 2026-12-05).
// accessory_attach.py binds a rigid part 100% to a body bone (a quiver on spine_02, a falcon on spine_03). The game can
// then only move it by bending the body. With its own bone "acc_<name>", a child of that body bone with its head at the
// attach point, the client can swing or drop the part on its own (anim-polish's floor rule for lying clips: Wynn's
// quiver cut through the floor in Death01; same naming as Ashmira's acc_form bones). Nothing moves at rest: the new
// bone's bind matrix is taken from its parent's, so every clip plays exactly as before until something drives the bone.
//   node acc_bone.mjs IN.glb OUT.glb PARENT_BONE acc_NAME top|bottom|h:F|x,y,z
//     the part = the vertices textured from the atlas's right third (u > 2/3) and bound 100% to PARENT_BONE (piece_tilt's rule)
//     top / bottom / h:F: the bone's head at the centre of the part's slice at its top, its bottom or the fraction F of
//     its height (h:0.7 = a quiver's mouth, where the strap holds it); or a point in model space (y up)
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
// column-major 4x4 helpers (no gl-matrix in this tools folder)
const mul = (a, b) => { const o = new Array(16).fill(0); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
const tr = (t) => [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, t[0], t[1], t[2], 1];
const inv = (m) => {   // general inverse by Gauss-Jordan
  const a = []; for (let r = 0; r < 4; r++) { a.push([]); for (let c = 0; c < 4; c++) a[r].push(m[c * 4 + r]); for (let c = 0; c < 4; c++) a[r].push(r === c ? 1 : 0); }
  for (let i = 0; i < 4; i++) { let p = i; for (let r = i + 1; r < 4; r++) if (Math.abs(a[r][i]) > Math.abs(a[p][i])) p = r; [a[i], a[p]] = [a[p], a[i]];
    const d = a[i][i]; for (let c = 0; c < 8; c++) a[i][c] /= d;
    for (let r = 0; r < 4; r++) if (r !== i) { const f = a[r][i]; for (let c = 0; c < 8; c++) a[r][c] -= f * a[i][c]; } }
  const o = new Array(16); for (let r = 0; r < 4; r++) for (let c = 0; c < 4; c++) o[c * 4 + r] = a[r][4 + c]; return o; };

const [src, dst, parentName, name, at] = process.argv.slice(2);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const skin = root.listSkins()[0], joints = skin.listJoints(), jn = joints.map((n) => n.getName()), b = jn.indexOf(parentName);
if (b < 0) throw new Error("no bone " + parentName);
if (jn.includes(name)) throw new Error(name + " exists already");
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), UV = prim.getAttribute("TEXCOORD_0"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
const sel = [], p = [0, 0, 0], u = [0, 0], j = [0, 0, 0, 0], w = [0, 0, 0, 0];
for (let i = 0; i < P.getCount(); i++) { UV.getElement(i, u); J.getElement(i, j); W.getElement(i, w); let k = 0; for (let q = 1; q < 4; q++) if (w[q] > w[k]) k = q; if (u[0] > 0.667 && j[k] === b && w[k] > 0.99) sel.push(i); }
if (!sel.length) throw new Error("no accessory vertices on " + parentName);
let pt;
if (/^(top|bottom|h:)/.test(at)) {
  let lo = Infinity, hi = -Infinity; for (const i of sel) { P.getElement(i, p); lo = Math.min(lo, p[1]); hi = Math.max(hi, p[1]); }
  const yc = at === "top" ? hi - 0.015 : at === "bottom" ? lo + 0.015 : lo + (hi - lo) * +at.slice(2);
  pt = [0, 0, 0]; let n = 0;
  for (const i of sel) { P.getElement(i, p); if (Math.abs(p[1] - yc) < 0.02) { for (let q = 0; q < 3; q++) pt[q] += p[q]; n++; } }
  pt = pt.map((x) => x / n);
} else pt = at.split(",").map(Number);
// the new bone: world = a pure translation to the attach point (mesh space at bind), expressed under its parent
const parent = joints[b], ibm = skin.getInverseBindMatrices(), pIbm = new Array(16).fill(0); ibm.getElement(b, pIbm);
const pWorld = Array.from(parent.getWorldMatrix()), bindOff = mul(pWorld, pIbm);   // mesh space -> world at rest
const world = mul(bindOff, tr(pt)), local = mul(inv(pWorld), world);
const node = doc.createNode(name).setMatrix(local); parent.addChild(node); skin.addJoint(node);
const nIbm = tr(pt.map((x) => -x));                                               // inverse(world) * bindOff
const n0 = ibm.getCount(), arr = new Float32Array((n0 + 1) * 16); arr.set(ibm.getArray()); arr.set(nIbm, n0 * 16); ibm.setArray(arr);
const ni = skin.listJoints().length - 1;
for (const i of sel) { J.setElement(i, [ni, 0, 0, 0]); W.setElement(i, [1, 0, 0, 0]); }
await io.write(dst, doc);
console.log(`[acc_bone] ${name} under ${parentName} at ${pt.map((x) => x.toFixed(3)).join(",")}: ${sel.length} vertices, ${ni + 1} joints`);
