// Do a hero's shoulder and hip joints sit inside the limb they turn? (hero pipeline P2; docs/sigilbound/art/HERO_PIPELINE.md)
// A joint read off a sleeve or a tunic lands on the cloth: Wynn's and Seraphine's hips sat 13 cm ahead, Wynn's shoulders
// 6 cm high, and no weight painting can hide the stretching that follows. Measured on the bind pose: the limb is cut across
// at 25, 40 and 55 percent of its first bone; the line through the cuts' centres is carried back to the joint.
//   node joint_place.mjs HERO|FILE.glb ... [--json]
// Prints, per hero, the larger side: how far the shoulder joint is above / below and ahead / behind the arm's line, the same
// for the hip and the thigh's line (ahead / behind), and the collarbone's slope from the chest to the shoulder (down is minus).
// WARN when the hip is more than 5 cm ahead or behind, the shoulder more than 4.5 cm above or below, or the collarbone
// steeper than 25 degrees. Calibrated 2026-12-11: known bad hips 7.6 and 10.1 cm, their repaired rigs 0.3, Ysolde 2.7; known bad
// shoulders 4.6 and 5.5 cm, repaired -0.1 and 3.8, Ysolde -3.7. Wide sleeves, cloaks and giant gauntlets skew it: look before moving a joint.
import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadAll } from "./solid_check.mjs"; import { skin } from "./tear_check.mjs";
export const warn = (r) => [Math.abs(r.hipFwd ?? 0) > 5 && 'HIP', Math.abs(r.shoulderUp ?? 0) > 4.5 && 'SHOULDER', (r.collarSlope ?? 0) < -25 && 'COLLARBONE'].filter(Boolean).map((x) => 'WARN ' + x).join(' ') || 'ok';
const HERE = path.dirname(fileURLToPath(import.meta.url)), args = process.argv.slice(2).filter((a) => !a.startsWith("--"));
const sub = (a, b) => a.map((x, i) => x - b[i]), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.hypot(...a);
export function place(file) {
  const h = loadAll(file), r = skin(h, null, 0), P = r.pos, at = (v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]];
  const jp = (n) => { const i = h.names.indexOf(n); if (i < 0) return null; const m = r.world[i]; return [m[12], m[13], m[14]]; };
  const own = (v, re) => { let w = 0; for (let k = 0; k < 4; k++) if (re.test(h.names[h.joints[h.J[v * 4 + k]]])) w += h.W[v * 4 + k]; return w; };
  const unit = Math.max(0.3, r.world[h.headIdx]?.[13] ?? 1.6) / 1.6, res = {};
  const line = (bone, next, re) => {
    const O = jp(bone), E = jp(next); if (!O || !E) return null; const L = len(sub(E, O)), d = sub(E, O).map((x) => x / L), C = [];
    for (const t of [0.25, 0.4, 0.55]) { const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9]; let n = 0;
      for (let v = 0; v < h.nv; v++) { if (h.UV[v * 2] > 2 / 3) continue; const q = sub(at(v), O); if (Math.abs(dot(q, d) - t * L) > 0.03 * unit || own(v, re) < 0.5) continue; n++; for (let k = 0; k < 3; k++) { mn[k] = Math.min(mn[k], q[k] - d[k] * t * L); mx[k] = Math.max(mx[k], q[k] - d[k] * t * L); } }
      if (n >= 6) C.push([t, ...mn.map((x, k) => (x + mx[k]) / 2)]); }
    if (C.length < 2) return null; const tm = C.reduce((a, c) => a + c[0], 0) / C.length;   // offset of the limb's centre from the bone, carried back to the joint (slope halved: a thigh tapers)
    const tt = C.reduce((a, c) => a + (c[0] - tm) ** 2, 0); return [0, 1, 2].map((k) => { const m = C.reduce((a, c) => a + c[k + 1], 0) / C.length, s = C.reduce((a, c) => a + (c[0] - tm) * c[k + 1], 0) / tt; return -(m - 0.5 * s * tm) * 100 / unit; });
  };
  for (const s of "lr") { const a = line("upperarm_" + s, "lowerarm_" + s, new RegExp("^(upperarm|lowerarm)_" + s)), t = line("thigh_" + s, "calf_" + s, new RegExp("^(thigh|calf)_" + s)), c = jp("clavicle_" + s), u = jp("upperarm_" + s);
    const big = (k, v) => { if (v != null && Number.isFinite(v) && !(Math.abs(res[k] ?? 0) >= Math.abs(v))) res[k] = Math.round(v * 10) / 10; };
    if (a) { big("shoulderUp", a[1]); big("shoulderFwd", a[2]); } if (t) big("hipFwd", t[2]);
    if (c && u) big("collarSlope", Math.atan2(u[1] - c[1], Math.hypot(u[0] - c[0], u[2] - c[2])) * 180 / Math.PI); }
  return res;
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) for (const a of args) {
  const f = a.endsWith(".glb") ? path.resolve(a) : path.join(HERE, "heroes_hd", `SB_Hero_${a}_HD.glb`);
  try { const r = place(f); if (process.argv.includes("--json")) console.log(JSON.stringify({ hero: a, ...r })); else console.log(`${a.slice(-40).padEnd(40)} shoulder up ${r.shoulderUp} cm, ahead ${r.shoulderFwd} cm | hip ahead ${r.hipFwd} cm | collarbone ${r.collarSlope} deg  ${warn(r)}`); } catch (e) { console.log(a, "not measured:", e.message.slice(0, 80)); }
}
