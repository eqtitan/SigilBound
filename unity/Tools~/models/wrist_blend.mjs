// Let a modelled fist's own wrist follow the forearm (regen worker A, 2026-12-11).
// Why: accessory_attach's fist_r/fist_l is rigid on the hand bone. Kaelith's fist has a wrist and a cuff that run up into
// her sleeve; rigid on the hand they swung off the sleeve's end whenever the wrist bent (Sig_Kaelith_ShadowOrb). Every
// vertex bound fully to the hand and lying BEHIND the wrist joint (toward the elbow, within R of the forearm's line) goes
// to the forearm, over a smooth ramp D metres long that starts at the joint.
//   node wrist_blend.mjs IN.glb OUT.glb r|l [--ramp 0.035] [--radius 0.07]
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero, skin } from "./tear_check.mjs";
const [inF, outF, s] = process.argv.slice(2), opt = (k, d) => { const i = process.argv.indexOf(k); return i >= 0 ? +process.argv[i + 1] : d; };
const D = opt("--ramp", 0.035), R = opt("--radius", 0.07), h = loadHero(inF), { pos, world } = skin(h, null, 0), at = (n) => { const w = world[h.names.indexOf(n)]; return [w[12], w[13], w[14]]; };
const H = at("hand_" + s), E = at("lowerarm_" + s), L = Math.hypot(...E.map((x, k) => x - H[k])), d = E.map((x, k) => (x - H[k]) / L), J = h.joints.map((j) => h.names[j]), jh = J.indexOf("hand_" + s), jf = J.indexOf("lowerarm_" + s);
const doc = await new NodeIO().registerExtensions(ALL_EXTENSIONS).read(inF);
const prim = doc.getRoot().listMeshes().flatMap((q) => q.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const ja = prim.getAttribute("JOINTS_0").getArray(), wa = Float32Array.from(h.W); let n = 0;
for (let v = 0; v < h.nv; v++) { let w = 0; for (let k = 0; k < 4; k++) if (h.J[v * 4 + k] === jh) w += h.W[v * 4 + k]; if (w < 0.999) continue;
  const q = [0, 1, 2].map((k) => pos[v * 3 + k] - H[k]), t = q[0] * d[0] + q[1] * d[1] + q[2] * d[2]; if (t <= 0 || Math.hypot(...q.map((x, k) => x - d[k] * t)) > R) continue;
  let u = Math.min(1, t / D); u = u * u * (3 - 2 * u); ja.set([jh, jf, 0, 0], v * 4); wa.set([1 - u, u, 0, 0], v * 4); n++; }
prim.getAttribute("JOINTS_0").setArray(ja); prim.getAttribute("WEIGHTS_0").setNormalized(false).setArray(wa);
await new NodeIO().registerExtensions(ALL_EXTENSIONS).write(outF, doc); console.log(`[wrist] ${n} vertices behind the ${s} wrist follow the forearm -> ${outF}`);
