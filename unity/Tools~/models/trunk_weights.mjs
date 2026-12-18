// One even twist for a big belly (hero pipeline, P3; Odo, real build 47978874580: in Sword_Attack the belly sheared into
// smeared folds and the waist pinched). i3d_rig's box rules gave the belly FRONT to the spine bones while the flanks and
// back kept their heat weights, so in a twisting swing neighbouring skin turned by different amounts at the same height.
// Here every trunk vertex shares its trunk weight (pelvis, spine_01..03) by HEIGHT only, the same all the way round;
// shares of other bones (arms, thighs, neck) stay, except that the arms' and thighs' grip on the trunk can be eased.
//   node trunk_weights.mjs IN.glb OUT.glb [--k 1] [--low Y] [--high Y] [--spread 1] [--arm A] [--thigh T]
//   --k       how much of the new sharing to take (0..1)      --low/--high  heights where it fades in and out (metres)
//   --spread  how far each bone's share overlaps the next (1 = to the neighbouring bone, 1.5 softer)
//   --arm A   upper-arm share on the trunk below the armpit is multiplied by A, fading over 12 cm (default 1 = unchanged)
//   --thigh T the same for the thighs on the belly above the hip joints (default 1)
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? +argv[i + 1] : d; };
const [src, dst] = argv, h = loadAll(src), world = skin(h, null, 0).world, jy = (n) => world[h.names.indexOf(n)][13];
const ss = (x, a, b) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const B = ["pelvis", "spine_01", "spine_02", "spine_03"], y0 = B.map(jy), top = jy("neck_01");
// each bone's centre: half way to the next joint (the pelvis at its own joint)
const c = [y0[0], (y0[1] + y0[2]) / 2, (y0[2] + y0[3]) / 2, y0[3] + (top - y0[3]) * 0.4];
const K = opt("--k", 1), LOW = opt("--low", y0[0] - 0.04), HIGH = opt("--high", c[3]), SP = opt("--spread", 1), ARM = opt("--arm", 1), TH = opt("--thigh", 1);
const armY = jy("upperarm_r"), hipY = jy("thigh_r");
const share = (y) => { const w = c.map((m, i) => { const lo = i ? c[i - 1] : -1e9, hi = i < 3 ? c[i + 1] : 1e9;
    const d = y < m ? (m - y) / ((m - lo) * SP) : (y - m) / ((hi - m) * SP); return (i === 0 && y < m) || (i === 3 && y > m) ? 1 : Math.max(0, 1 - d); }); const t = w.reduce((a, b) => a + b, 0); return w.map((x) => x / t); };
const doc = await new NodeIO().registerExtensions(ALL_EXTENSIONS).read(src), io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const jn = doc.getRoot().listSkins()[0].listJoints().map((n) => n.getName()), id = B.map((b) => jn.indexOf(b));
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0"), UV = prim.getAttribute("TEXCOORD_0");
const p = [0, 0, 0], j = [0, 0, 0, 0], w = [0, 0, 0, 0]; let n = 0, moved = 0;
for (let i = 0; i < P.getCount(); i++) {
  P.getElement(i, p); J.getElement(i, j); W.getElement(i, w);
  const m = new Map(); for (let q = 0; q < 4; q++) if (w[q] > 0) m.set(j[q], (m.get(j[q]) || 0) + w[q]);
  let T = id.reduce((a, b) => a + (m.get(b) || 0), 0); if (T < 0.05 || T === 1 && m.size === 1 && UV && UV.getElement(i, [0, 0])[0] > 0.667) continue;   // not trunk, or a rigid accessory on it
  let freed = 0; for (const [b, x] of [...m]) { const nm = jn[b];
    const f = /^(upperarm|lowerarm)/.test(nm) ? 1 - (1 - ARM) * ss(armY - p[1], 0.06, 0.18) : /^(thigh|calf)/.test(nm) ? 1 - (1 - TH) * ss(p[1] - hipY, 0.02, 0.14) : 1;
    if (f < 1) { m.set(b, x * f); freed += x * (1 - f); } }
  T += freed; const k = K * ss(p[1], LOW - 0.06, LOW + 0.06) * (1 - ss(p[1], HIGH, HIGH + 0.12)), s = share(p[1]);
  const old = id.map((b) => (m.get(b) || 0)), so = old.reduce((a, b) => a + b, 0) || 1; let d = 0;
  id.forEach((b, q) => { const nw = T * (old[q] / so * (1 - k) + s[q] * k); d += Math.abs(nw - old[q]); m.set(b, nw); }); n++; if (d > 0.04) moved++;
  const e = [...m.entries()].filter((x) => x[1] > 0.004).sort((a, b) => b[1] - a[1]).slice(0, 4), t = e.reduce((a, b) => a + b[1], 0); while (e.length < 4) e.push([e[0][0], 0]);
  J.setElement(i, e.map((x) => x[0])); W.setElement(i, e.map((x) => x[1] / t));
}
await io.write(dst, doc); console.log(`trunk_weights: ${n} trunk vertices, ${moved} changed; bone centres ${c.map((x) => x.toFixed(2)).join(" ")}`);
