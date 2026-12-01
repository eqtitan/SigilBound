// Measures where each attack clip really makes contact, for the animation standard's beat rules
// (docs/sigilbound/standards/ANIMATION_STANDARD.md section 1, review docs/sigilbound/reviews/2026-12-01-animation-gap.md).
//
//   node clip_contacts.mjs [ubc_anims.glb] [clip ...]
//
// Runs forward kinematics on the shared clip file at 60 fps and prints, per clip and hand:
//   peak   - the time of the fastest weapon-hand frame (the swing itself)
//   reach  - the time the hand is furthest from the pelvis horizontally (the extended blow)
//   contact- the reach frame that follows the peak (the strike lands at full extension, after the fastest frame)
// Times are seconds and normalized clip time at play speed 1. Read only; nothing is written.
import fs from 'fs';

const file = process.argv[2] && process.argv[2].endsWith('.glb') ? process.argv[2] : 'ubc_anims.glb';
const want = process.argv.slice(2).filter(a => !a.endsWith('.glb'));
const b = fs.readFileSync(file);
const jl = b.readUInt32LE(12);
const j = JSON.parse(b.subarray(20, 20 + jl).toString());
const bin = b.subarray(20 + jl + 8);

function acc(i) {
  const a = j.accessors[i], bv = j.bufferViews[a.bufferView];
  const n = { SCALAR: 1, VEC3: 3, VEC4: 4 }[a.type];
  const off = (bv.byteOffset || 0) + (a.byteOffset || 0), stride = bv.byteStride || n * 4, out = [];
  for (let k = 0; k < a.count; k++) {
    const v = [];
    for (let c = 0; c < n; c++) v.push(bin.readFloatLE(off + k * stride + c * 4));
    out.push(n === 1 ? v[0] : v);
  }
  return out;
}
const nodes = j.nodes, parent = {};
nodes.forEach((n, i) => (n.children || []).forEach(c => (parent[c] = i)));
const idx = Object.fromEntries(nodes.map((n, i) => [n.name, i]));
const qmul = ([ax, ay, az, aw], [bx, by, bz, bw]) => [aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz];
function qrot([x, y, z, w], v) {
  const t = [2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])];
  return [v[0] + w * t[0] + (y * t[2] - z * t[1]), v[1] + w * t[1] + (z * t[0] - x * t[2]), v[2] + w * t[2] + (x * t[1] - y * t[0])];
}
function slerp(a, b, t) {
  let d = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
  if (d < 0) b = b.map(x => -x);
  const r = a.map((x, i) => x + (b[i] - x) * t), l = Math.hypot(...r);
  return r.map(x => x / l);
}
function sample(ch, t) {
  const { ts, vs } = ch;
  if (t <= ts[0]) return vs[0];
  if (t >= ts[ts.length - 1]) return vs[vs.length - 1];
  let k = 0; while (ts[k + 1] < t) k++;
  const f = (t - ts[k]) / (ts[k + 1] - ts[k]);
  return ch.rot ? slerp(vs[k], vs[k + 1], f) : vs[k].map((x, i) => x + (vs[k + 1][i] - x) * f);
}

const pelvis = idx.pelvis ?? idx.hips ?? idx.Hips;
const rows = [];
for (const a of j.animations) {
  if (want.length && !want.includes(a.name)) continue;
  const chans = {}; let len = 0;
  for (const c of a.channels) {
    const s = a.samplers[c.sampler], ts = acc(s.input), vs = acc(s.output);
    len = Math.max(len, ts[ts.length - 1]);
    (chans[c.target.node] ??= {})[c.target.path] = { ts, vs, rot: c.target.path === 'rotation' };
  }
  const world = (ni, t) => {
    const n = nodes[ni], ch = chans[ni] || {};
    const T = ch.translation ? sample(ch.translation, t) : n.translation || [0, 0, 0];
    const R = ch.rotation ? sample(ch.rotation, t) : n.rotation || [0, 0, 0, 1];
    if (parent[ni] === undefined) return { p: T, q: R };
    const P = world(parent[ni], t), o = qrot(P.q, T);
    return { p: P.p.map((x, i) => x + o[i]), q: qmul(P.q, R) };
  };
  const N = Math.round(len * 60);
  for (const h of ['hand_r', 'hand_l']) {
    if (idx[h] === undefined) continue;
    const pos = [], reach = [];
    for (let k = 0; k <= N; k++) {
      const t = k / 60, p = world(idx[h], t).p, pr = world(pelvis, t).p;
      pos.push(p); reach.push(Math.hypot(p[0] - pr[0], p[2] - pr[2]));
    }
    let peak = 1, pv = 0;
    for (let k = 1; k <= N; k++) { const v = Math.hypot(...pos[k].map((x, i) => x - pos[k - 1][i])) * 60; if (v > pv) { pv = v; peak = k; } }
    let rk = 0; for (let k = 0; k <= N; k++) if (reach[k] > reach[rk]) rk = k;
    let ck = peak; while (ck < N && reach[ck + 1] >= reach[ck]) ck++;   // the extension that follows the fastest frame
    const f = k => `${(k / 60).toFixed(3)}s/${(k / 60 / len).toFixed(3)}`;
    rows.push(`${a.name.padEnd(20)} ${h} len=${len.toFixed(3)} peak=${f(peak)} (${pv.toFixed(1)}/s) reach=${f(rk)} contact=${f(ck)}`);
  }
}
console.log(rows.join('\n'));
