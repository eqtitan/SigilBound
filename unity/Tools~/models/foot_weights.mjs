// Foot weights for a regenerated (P0) hero body, per vertex (hero pipeline, P3; character-td pass on Odo 2026-12-05).
// i3d_rig's box rules put the whole foot on the foot bone; when the ankle joint sits in front of the shin column, a
// plantar-flexed foot (Hit_Kneel, Defeat_Slump) then swings the heel up behind the shin and reads as one long blade.
// This reweights ONLY the calf / foot / ball (toe) shares of each leg's own vertices below yTop: heel and shin follow
// the calf, the forefoot follows the foot over a smooth 8 cm gradient, the toes follow the toe bone over 4 cm. Other
// bones' shares and every vertex above yTop are untouched.
//   node foot_weights.mjs IN.glb OUT.glb [key=val ...]   keys: yTop yFade zh0 zh1 ya0 ya1 zt0 zt1 toe (model space, m)
//   then look at Hit_Kneel 0.3 and Defeat_Slump 0.4 from the battle cameras (solid_check.mjs --pose) before and after
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const [src, dst, ...kv] = process.argv.slice(2);
const o = { yTop: 0.22, yFade: 0.17, zh0: -0.17, zh1: -0.09, ya0: 0.10, ya1: 0.16, zt0: 0.084, zt1: 0.124, toe: 1 }; for (const a of kv) { const [k, v] = a.split("="); o[k] = +v; }
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src), root = doc.getRoot();
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
const ss = (x, a, b) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const p = [0, 0, 0], j = [0, 0, 0, 0], w = [0, 0, 0, 0]; const cnt = { touched: 0, skipped: 0 }, delta = {};
for (let i = 0; i < P.getCount(); i++) { P.getElement(i, p); if (p[1] > o.yTop) continue; J.getElement(i, j); W.getElement(i, w);
  const s = p[0] > 0 ? "l" : "r", ids = ["thigh_", "calf_", "foot_", "ball_"].map((b) => jn.indexOf(b + s));
  const m = new Map(); for (let q = 0; q < 4; q++) if (w[q] > 0) m.set(j[q], (m.get(j[q]) || 0) + w[q]);
  const L = (m.get(ids[1]) || 0) + (m.get(ids[2]) || 0) + (m.get(ids[3]) || 0); let own = L + (m.get(ids[0]) || 0);
  if (own < 0.98 || L < 0.5) { cnt.skipped++; continue; }   // not a foot/ankle vertex of this leg: leave alone
  const foot = ss(p[2], o.zh0, o.zh1) * (1 - ss(p[1], o.ya0, o.ya1)), b = o.toe ? ss(p[2], o.zt0, o.zt1) : 0;
  const mine = [1 - foot, foot * (1 - b), foot * b], k = 1 - ss(p[1], o.yFade, o.yTop);
  const old = [1, 2, 3].map((q) => (m.get(ids[q]) || 0) / L);
  const nw = mine.map((x, q) => L * (old[q] + (x - old[q]) * k));
  [1, 2, 3].forEach((q, n) => { const d = Math.abs(nw[n] - (m.get(ids[q]) || 0)); if (d > 0.02) delta[jn[ids[q]]] = (delta[jn[ids[q]]] || 0) + 1; m.set(ids[q], nw[n]); });
  let e = [...m.entries()].filter((x) => x[1] > 0.004).sort((a, c) => c[1] - a[1]).slice(0, 4); const t = e.reduce((a, c) => a + c[1], 0);
  while (e.length < 4) e.push([e[0][0], 0]);
  J.setElement(i, e.map((x) => x[0])); W.setElement(i, e.map((x) => x[1] / t)); cnt.touched++; }
await io.write(dst, doc); console.log(JSON.stringify(o), cnt, "verts changed >2% per bone:", delta);
