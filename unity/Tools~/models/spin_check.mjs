// Does a spin ever whip backwards? Reads the clip file and follows the hips' turn about the vertical, key by key.
// Why: an interpolated quaternion takes the short way round, so a turn keyed 180 degrees apart (or with a sign flip between
// keys) can run backwards for a few frames. The pose strip looks fine; the cape balloons (gear-physics, 2026-12-11).
//   node spin_check.mjs [ubc_anims.glb] [--clips A,B] [--all]
// Lists clips whose hips turn more than 120 degrees one way and, inside that turn, more than 15 degrees back, or that
// step more than 75 degrees in one key. Exit code 1 when any does. --all prints every clip's total turn.
import fs from "node:fs";
const argv = process.argv.slice(2), opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const file = argv[0] && argv[0].endsWith(".glb") ? argv[0] : "ubc_anims.glb", only = opt("--clips")?.split(",");
const b = fs.readFileSync(file), jl = b.readUInt32LE(12), j = JSON.parse(b.subarray(20, 20 + jl)), bin = 28 + jl;
const read = (i, n) => { const a = j.accessors[i], v = j.bufferViews[a.bufferView], st = v.byteStride || 4 * n, o = bin + (v.byteOffset || 0) + (a.byteOffset || 0);
  if (a.componentType !== 5126) throw new Error("accessor is not float"); return Array.from({ length: a.count }, (_, k) => Array.from({ length: n }, (_, c) => b.readFloatLE(o + k * st + c * 4))); };
const mul = (a, c) => [a[3]*c[0]+a[0]*c[3]+a[1]*c[2]-a[2]*c[1], a[3]*c[1]-a[0]*c[2]+a[1]*c[3]+a[2]*c[0], a[3]*c[2]+a[0]*c[1]-a[1]*c[0]+a[2]*c[3], a[3]*c[3]-a[0]*c[0]-a[1]*c[1]-a[2]*c[2]];
const rot = (q, v) => { const p = mul(mul(q, [...v, 0]), [-q[0], -q[1], -q[2], q[3]]); return [p[0], p[1], p[2]]; };
const hip = j.nodes.findIndex((n) => /^(pelvis|Hips)$/i.test(n.name)), up = j.nodes.map(() => -1); j.nodes.forEach((n, i) => (n.children || []).forEach((c) => (up[c] = i)));
const chain = []; for (let n = up[hip]; n >= 0; n = up[n]) chain.unshift(n);
// the hips' side axis (thigh to thigh) in the hips' own space: it lies flat, so its bearing is the turn
const kid = (n) => j.nodes[j.nodes[hip].children.find((c) => j.nodes[c].name === n)].translation, tl = kid("thigh_l"), tr = kid("thigh_r"), side = tl.map((x, i) => x - tr[i]);
let bad = 0;
for (const a of j.animations) {
  if (only && !only.includes(a.name)) continue;
  const ch = (n) => { const c = a.channels.find((x) => x.target.node === n && x.target.path === "rotation"); return c ? { t: read(a.samplers[c.sampler].input, 1).map((x) => x[0]), q: read(a.samplers[c.sampler].output, 4) } : null; };
  const h = ch(hip); if (!h || h.q.length < 2) continue;
  const at = (n, t) => { const c = ch2.get(n); if (!c) return j.nodes[n].rotation || [0, 0, 0, 1]; let k = c.t.findIndex((x) => x >= t - 1e-5); return c.q[k < 0 ? c.q.length - 1 : k]; };
  const ch2 = new Map(chain.map((n) => [n, ch(n)]));
  let yaw = [], flat = 1;
  h.q.forEach((q, k) => { let p = [0, 0, 0, 1]; for (const n of chain) p = mul(p, at(n, h.t[k])); const s = rot(mul(p, q), side), l = Math.hypot(...s); flat = Math.min(flat, Math.hypot(s[0], s[2]) / l); yaw.push(Math.atan2(s[0], s[2]) * 180 / Math.PI); });
  let sum = 0, acc = [0], step = 0, sAt = 0;
  for (let k = 1; k < yaw.length; k++) { let d = yaw[k] - yaw[k - 1]; d -= 360 * Math.round(d / 360); if (Math.abs(d) > Math.abs(step)) { step = d; sAt = h.t[k]; } acc.push(sum += d); }
  // widest one-way run, and the largest move against it between its two ends
  let best = [0, 0, 0]; for (const s of [1, -1]) { let lo = 0; for (let k = 0; k < acc.length; k++) { if (s * acc[k] < s * acc[lo]) lo = k; if (s * (acc[k] - acc[lo]) > Math.abs(best[0])) best = [s * (s * (acc[k] - acc[lo])), lo, k]; } }
  const s = Math.sign(best[0]) || 1; let back = 0, peak = -1e9, bAt = 0; for (let k = best[1]; k <= best[2]; k++) { peak = Math.max(peak, s * acc[k]); if (peak - s * acc[k] > back) { back = peak - s * acc[k]; bAt = h.t[k]; } }
  // a turn undone straight after (a whip the other way) leaves a small total: also compare the two directions' runs
  let un = 0; for (const [x, y] of [[1, -1]]) { let lo = 0, hi = 0, r1 = 0, r2 = 0; for (let k = 0; k < acc.length; k++) { if (acc[k] < acc[lo]) lo = k; if (acc[k] > acc[hi]) hi = k; r1 = Math.max(r1, acc[k] - acc[lo]); r2 = Math.max(r2, acc[hi] - acc[k]); } un = Math.min(r1, r2); }
  const upright = flat > 0.5, flag = upright && ((Math.abs(best[0]) > 120 && (back > 15 || un > 90)) || Math.abs(step) > 75);
  if (flag) bad++;
  if (flag || argv.includes("--all")) console.log(`${flag ? "REVERSES" : "ok"} ${a.name}: net ${acc.at(-1).toFixed(0)}, widest turn ${best[0].toFixed(0)} deg, back ${Math.max(back, un).toFixed(0)}, largest step ${step.toFixed(0)} at ${sAt.toFixed(2)} s${upright ? "" : " (lies down: not judged)"}`);
}
console.log(bad ? `${bad} clip(s) turn backwards or too fast` : "no clip turns backwards");
process.exit(bad ? 1 : 0);
