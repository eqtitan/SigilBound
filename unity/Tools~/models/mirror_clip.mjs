// Left-handed versions of the shared clips (2026-12-05, Maelis first: her trident is in her left hand, as in her portrait, and the
// shared Spear_Thrust thrusts with the right). Mirrors a clip of ubc_anims.glb across the body's middle (glTF x) and adds it as
// <name>_L. Works in world space so the bones' own axes do not matter: for each bone, the partner's motion away from its rest
// pose (world rotation delta, and for the pelvis its offset) is mirrored and applied to this bone's own rest pose, then turned
// back into local channels. Needs a left/right symmetric rest pose (the library rig is).
//
//   node mirror_clip.mjs Spear_Thrust [--out ubc_anims.glb]     adds Spear_Thrust_L (replaces it if present)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2); const name = args[0]; const oi = args.indexOf("--out");
const FILE = path.join(HERE, "ubc_anims.glb"), OUT = oi >= 0 ? path.resolve(args[oi + 1]) : FILE;
if (!name) { console.error("usage: node mirror_clip.mjs <clip> [--out file]"); process.exit(2); }

// ---------- GLB in and out ----------
const buf = fs.readFileSync(FILE);
const jl = buf.readUInt32LE(12); const J = JSON.parse(buf.subarray(20, 20 + jl).toString());
const binStart = 20 + jl + 8, binLen = buf.readUInt32LE(20 + jl); let BIN = Buffer.from(buf.subarray(binStart, binStart + binLen));
const NC = { SCALAR: 1, VEC3: 3, VEC4: 4 };
function read(ai) {
  const a = J.accessors[ai], bv = J.bufferViews[a.bufferView], n = NC[a.type];
  if (a.componentType !== 5126) throw new Error("only float accessors: " + ai);
  const off = (bv.byteOffset || 0) + (a.byteOffset || 0), stride = bv.byteStride || n * 4, out = [];
  for (let k = 0; k < a.count; k++) { const v = []; for (let c = 0; c < n; c++) v.push(BIN.readFloatLE(off + k * stride + c * 4)); out.push(v); }
  return out;
}
function write(rows, type) {
  const n = NC[type], data = Buffer.alloc(rows.length * n * 4);
  rows.forEach((v, k) => v.forEach((x, c) => data.writeFloatLE(x, (k * n + c) * 4)));
  const pad = (4 - (BIN.length % 4)) % 4; BIN = Buffer.concat([BIN, Buffer.alloc(pad), data]);
  J.bufferViews.push({ buffer: 0, byteOffset: BIN.length - data.length, byteLength: data.length });
  const acc = { bufferView: J.bufferViews.length - 1, componentType: 5126, count: rows.length, type };
  if (type === "SCALAR") { acc.min = [Math.min(...rows.map((r) => r[0]))]; acc.max = [Math.max(...rows.map((r) => r[0]))]; }
  J.accessors.push(acc); return J.accessors.length - 1;
}

// ---------- maths (quaternions x,y,z,w) ----------
const qmul = (a, b) => [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]];
const qinv = (q) => [-q[0], -q[1], -q[2], q[3]];
const qnorm = (q) => { const l = Math.hypot(...q) || 1; return q.map((x) => x / l); };
const qrot = (q, v) => { const p = qmul(qmul(q, [v[0], v[1], v[2], 0]), qinv(q)); return [p[0], p[1], p[2]]; };
const mirQ = (q) => [q[0], -q[1], -q[2], q[3]];          // a rotation seen in the mirror x -> -x
const mirV = (v) => [-v[0], v[1], v[2]];
function slerp(a, b, t) { let d = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]; if (d < 0) { b = b.map((x) => -x); d = -d; } if (d > 0.9995) return qnorm(a.map((x, i) => x + (b[i] - x) * t)); const th = Math.acos(d), s = Math.sin(th); return a.map((x, i) => (x * Math.sin((1 - t) * th) + b[i] * Math.sin(t * th)) / s); }

// ---------- the rig ----------
const nodes = J.nodes, parent = []; nodes.forEach((n, i) => (n.children || []).forEach((c) => (parent[c] = i)));
const restT = nodes.map((n) => n.translation || [0, 0, 0]), restR = nodes.map((n) => n.rotation || [0, 0, 0, 1]);
const partnerName = (s) => /_l$/.test(s) ? s.replace(/_l$/, "_r") : /_r$/.test(s) ? s.replace(/_r$/, "_l") : s;
const byName = {}; nodes.forEach((n, i) => (byName[n.name] = i));
const partner = nodes.map((n, i) => byName[partnerName(n.name || "")] ?? i);
const order = []; { const seen = new Set(); const visit = (i) => { if (seen.has(i)) return; if (parent[i] !== undefined) visit(parent[i]); seen.add(i); order.push(i); }; nodes.forEach((_, i) => visit(i)); }
function world(localT, localR) {
  const wt = [], wr = [];
  for (const i of order) { const p = parent[i]; if (p === undefined) { wt[i] = localT[i]; wr[i] = localR[i]; } else { wr[i] = qnorm(qmul(wr[p], localR[i])); const o = qrot(wr[p], localT[i]); wt[i] = [wt[p][0] + o[0], wt[p][1] + o[1], wt[p][2] + o[2]]; } }
  return { wt, wr };
}
const REST = world(restT, restR);

// ---------- the clip ----------
const anim = J.animations.find((a) => a.name === name || a.name.split("|").pop() === name);
if (!anim) { console.error("no clip " + name); process.exit(1); }
const chans = anim.channels.map((c) => ({ node: c.target.node, path: c.target.path, s: anim.samplers[c.sampler] }));
// the full timeline: the input with the most keys (constant bones carry 2-key tracks)
const timesAcc = chans.map((c) => c.s.input).sort((x, y) => J.accessors[y].count - J.accessors[x].count)[0], times = read(timesAcc).map((r) => r[0]);
const track = {}; for (const c of chans) { if (c.path === "scale") continue; track[c.node + ":" + c.path] = { t: read(c.s.input).map((r) => r[0]), v: read(c.s.output), step: c.s.interpolation === "STEP" }; }
function sample(tr, t, isQ) {
  const ts = tr.t; if (t <= ts[0]) return tr.v[0]; if (t >= ts[ts.length - 1]) return tr.v[ts.length - 1];
  let k = 0; while (ts[k + 1] < t) k++; if (tr.step) return tr.v[k];
  const f = (t - ts[k]) / (ts[k + 1] - ts[k]); return isQ ? slerp(tr.v[k], tr.v[k + 1], f) : tr.v[k].map((x, i) => x + (tr.v[k + 1][i] - x) * f);
}
const rotNodes = chans.filter((c) => c.path === "rotation").map((c) => c.node), trNodes = chans.filter((c) => c.path === "translation").map((c) => c.node);
// bones whose translation really moves during the clip (the pelvis; a constant track only repeats the rest offset)
const moving = new Set(trNodes.filter((i) => track[i + ":translation"].v.some((v) => Math.hypot(v[0] - restT[i][0], v[1] - restT[i][1], v[2] - restT[i][2]) > 1e-4)));
const outR = {}, outT = {}; rotNodes.forEach((i) => (outR[i] = [])); trNodes.forEach((i) => (outT[i] = []));
for (const t of times) {
  const lt = restT.map((x, i) => track[i + ":translation"] ? sample(track[i + ":translation"], t, false) : x);
  const lr = restR.map((x, i) => track[i + ":rotation"] ? qnorm(sample(track[i + ":rotation"], t, true)) : x);
  const W = world(lt, lr);
  // mirrored world pose: each bone takes its partner's delta from rest, mirrored; positions follow the mirrored parents, except
  // translated bones (the pelvis), whose world offset from rest is mirrored too
  const nwr = [], nwt = [];
  for (const i of order) {
    const m = partner[i];
    const d = qmul(W.wr[m], qinv(REST.wr[m]));                 // partner's world rotation away from rest
    nwr[i] = qnorm(qmul(mirQ(d), REST.wr[i]));
    const p = parent[i];
    if (moving.has(i) || moving.has(partner[i])) { const off = [W.wt[m][0] - REST.wt[m][0], W.wt[m][1] - REST.wt[m][1], W.wt[m][2] - REST.wt[m][2]]; const mo = mirV(off); nwt[i] = [REST.wt[i][0] + mo[0], REST.wt[i][1] + mo[1], REST.wt[i][2] + mo[2]]; }
    else if (p === undefined) nwt[i] = W.wt[i];
    else { const o = qrot(nwr[p], restT[i]); nwt[i] = [nwt[p][0] + o[0], nwt[p][1] + o[1], nwt[p][2] + o[2]]; }
  }
  for (const i of rotNodes) { const p = parent[i]; outR[i].push(p === undefined ? nwr[i] : qnorm(qmul(qinv(nwr[p]), nwr[i]))); }
  for (const i of trNodes) { const p = parent[i]; if (p === undefined) { outT[i].push(nwt[i]); continue; } const d = [nwt[i][0] - nwt[p][0], nwt[i][1] - nwt[p][1], nwt[i][2] - nwt[p][2]]; outT[i].push(qrot(qinv(nwr[p]), d)); }
}
// keep quaternions continuous (no sign flips between keys)
for (const i of rotNodes) for (let k = 1; k < outR[i].length; k++) { const a = outR[i][k - 1], b = outR[i][k]; if (a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0) outR[i][k] = b.map((x) => -x); }

// ---------- add <name>_L ----------
const newName = (anim.name.includes("|") ? anim.name.replace(/[^|]+$/, "") : "") + name + "_L";
J.animations = J.animations.filter((a) => a.name !== newName);
const na = { name: newName, channels: [], samplers: [] };
for (const i of rotNodes) { na.samplers.push({ input: timesAcc, output: write(outR[i], "VEC4"), interpolation: "LINEAR" }); na.channels.push({ sampler: na.samplers.length - 1, target: { node: i, path: "rotation" } }); }
for (const i of trNodes) { na.samplers.push({ input: timesAcc, output: write(outT[i], "VEC3"), interpolation: "LINEAR" }); na.channels.push({ sampler: na.samplers.length - 1, target: { node: i, path: "translation" } }); }
J.animations.push(na);
J.buffers[0].byteLength = BIN.length;
let js = Buffer.from(JSON.stringify(J)); js = Buffer.concat([js, Buffer.alloc((4 - (js.length % 4)) % 4, 0x20)]);
const bp = Buffer.concat([BIN, Buffer.alloc((4 - (BIN.length % 4)) % 4)]);
const head = Buffer.alloc(12); head.writeUInt32LE(0x46546c67, 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(12 + 8 + js.length + 8 + bp.length, 8);
const jh = Buffer.alloc(8); jh.writeUInt32LE(js.length, 0); jh.writeUInt32LE(0x4e4f534a, 4);
const bh = Buffer.alloc(8); bh.writeUInt32LE(bp.length, 0); bh.writeUInt32LE(0x004e4942, 4);
fs.writeFileSync(OUT, Buffer.concat([head, jh, js, bh, bp]));
console.log(`added ${newName}: ${rotNodes.length} rotation and ${trNodes.length} translation channels, ${times.length} keys -> ${path.relative(process.cwd(), OUT)}`);
