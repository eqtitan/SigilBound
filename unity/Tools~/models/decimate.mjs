// Decimate one region of a hero (owner 2026-12-04, Azura: "smooth the gown and decimate small hidden parts (inner layers,
// boot detail) to land at 24k or under"). The triangles whose three corners are dominated by the plan's bones are simplified
// with meshoptimizer on their own index list, with the region's border locked, so nothing outside the region moves and no
// crack opens where it meets the rest. Vertices stay (some unused), so every vertex-index tool still fits; densify.mjs and
// this tool can run in either order. UV seams inside the region count as borders and stay too.
//
//   node decimate.mjs HERO [IN.glb] [OUT.glb]
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptSimplifier } from "meshoptimizer";

const PLAN = {
  // her legs and boots: under the gown (Legendary band, densify.mjs refines the gown with what this frees)
  azura: [
    { bones: ["thigh", "calf", "foot", "ball"], ratio: 0.45, error: 0.02 },
    // the gown's inside face (the cloth is solidified: its inner layer faces the legs and only shows from below)
    { bones: ["pelvis"], inward: true, ratio: 0.3, error: 0.03 },
  ],
};

const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
const plan = PLAN[hero];
if (!plan) { console.error(`no plan for ${hero}; heroes: ${Object.keys(PLAN).join(" ")}`); process.exit(1); }
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
await MeshoptSimplifier.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const root = doc.getRoot();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
const nv = P.getCount(), pos = new Float32Array(nv * 3), e3 = [0, 0, 0], ej = [0, 0, 0, 0], ew = [0, 0, 0, 0];
for (let i = 0; i < nv; i++) { P.getElement(i, e3); pos.set(e3, 3 * i); }
const dom = new Int32Array(nv);
for (let i = 0; i < nv; i++) { J.getElement(i, ej); W.getElement(i, ew); let k = 0; for (let q = 1; q < 4; q++) if (ew[q] > ew[k]) k = q; dom[i] = ej[k]; }
let idx = Array.from(prim.getIndices().getArray());
const nt0 = idx.length / 3;
for (const r of [].concat(plan)) {
  const want = new Set(jn.map((n, i) => (r.bones.some((b) => n.startsWith(b)) ? i : -1)).filter((i) => i >= 0));
  // inward: the face normal points toward the body's vertical axis (x = z = 0): the inside of a skirt or gown
  const inward = (v) => {
    const a = [0, 1, 2].map((k) => pos[3 * v[1] + k] - pos[3 * v[0] + k]), b = [0, 1, 2].map((k) => pos[3 * v[2] + k] - pos[3 * v[0] + k]);
    const n = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
    const cx = (pos[3 * v[0]] + pos[3 * v[1]] + pos[3 * v[2]]) / 3, cz = (pos[3 * v[0] + 2] + pos[3 * v[1] + 2] + pos[3 * v[2] + 2]) / 3;
    return n[0] * cx + n[2] * cz < 0;
  };
  const region = [], rest = [], nt = idx.length / 3;
  for (let t = 0; t < nt; t++) {
    const v = [idx[3 * t], idx[3 * t + 1], idx[3 * t + 2]];
    (v.every((i) => want.has(dom[i])) && (!r.inward || inward(v)) ? region : rest).push(...v);
  }
  const target = Math.floor(region.length / 3 * r.ratio) * 3;
  const [out, err] = MeshoptSimplifier.simplify(Uint32Array.from(region), pos, 3, target, r.error, ["LockBorder"]);
  idx = rest.concat(Array.from(out));
  console.log(`${hero}: region ${r.bones.join("/")}${r.inward ? " (inward faces)" : ""} ${region.length / 3} -> ${out.length / 3} triangles (target ${target / 3}, error ${err.toFixed(4)})`);
}
prim.getIndices().setArray(nv > 65535 ? Uint32Array.from(idx) : Uint16Array.from(idx));
await io.write(dst, doc);
console.log(`${hero}: ${nt0} -> ${idx.length / 3} triangles; wrote ${dst}`);
