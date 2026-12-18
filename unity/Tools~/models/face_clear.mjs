// Face clearance from the battle cameras (hero action sets, ACTION_SETS.md; lesson L338): does a held prop or a hand pass in
// front of the hero's face as the clip tour's cameras see it? Real-build reviews failed clips for a blade, bell or staff
// crossing the face for one frame, while offline renders and 3-D distances passed them: what counts is the picture.
//
//   node face_clear.mjs HERO [--anims ubc_anims.glb] [--json OUT] [--side] [CLIP ...]     (default: the hero's own Sig_ clips)
//
// The prop is the hero's own geometry: vertices bound >= 90% to hand_r / hand_l and more than 12 cm from the hand joint.
// Each frame poses the hero's skeleton with the clip's rotations (and the pelvis translation), the legacy path of kit
// heroes (their rest matches the clip file's skeleton). The face is a disc at the Head joint + 9 cm up, radius 9 cm.
// For each camera (the clip tour's azimuth 55 and -125 plus the other front quarter -55, elevation 33), a vertex covers the face when it is nearer the camera
// than the face centre and its picture lands inside the disc; only cameras in front of the hero count (from behind, a
// prop over the head hides the back of the head, not the face). Reported per clip: the worst frame's share of prop vertices
// covering the face, and the closest picture distance. Read only.
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf(k); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
const animsFile = opt('--anims', 'ubc_anims.glb'), jsonOut = opt('--json', null);
const side = args.includes('--side'); if (side) args.splice(args.indexOf('--side'), 1);
const hero = args.shift(); const wantClips = args;
if (!hero) { console.error('usage: node face_clear.mjs HERO [--anims FILE] [--json OUT] [CLIP ...]'); process.exit(2); }

function readGlb(file) {
  const b = fs.readFileSync(file), jl = b.readUInt32LE(12), j = JSON.parse(b.subarray(20, 20 + jl).toString());
  const bin = b.subarray(20 + jl + 8);
  const acc = (i) => {
    const a = j.accessors[i], bv = j.bufferViews[a.bufferView];
    const n = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4, MAT4: 16 }[a.type];
    const comp = a.componentType, size = { 5126: 4, 5125: 4, 5123: 2, 5121: 1 }[comp];
    const off = (bv.byteOffset || 0) + (a.byteOffset || 0), stride = bv.byteStride || n * size, out = [];
    for (let k = 0; k < a.count; k++) {
      const v = [];
      for (let c = 0; c < n; c++) {
        const o = off + k * stride + c * size;
        let x = comp === 5126 ? bin.readFloatLE(o) : comp === 5125 ? bin.readUInt32LE(o) : comp === 5123 ? bin.readUInt16LE(o) : bin.readUInt8(o);
        if (a.normalized && comp === 5121) x /= 255; if (a.normalized && comp === 5123) x /= 65535;
        v.push(x);
      }
      out.push(n === 1 ? v[0] : v);
    }
    return out;
  };
  return { j, acc };
}
const qmul = ([ax, ay, az, aw], [bx, by, bz, bw]) => [aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz];
const qinv = ([x, y, z, w]) => [-x, -y, -z, w];
function qrot([x, y, z, w], v) {
  const t = [2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])];
  return [v[0] + w * t[0] + (y * t[2] - z * t[1]), v[1] + w * t[1] + (z * t[0] - x * t[2]), v[2] + w * t[2] + (x * t[1] - y * t[0])];
}
function slerp(a, b, t) {
  if (a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0) b = b.map((x) => -x);
  const r = a.map((x, i) => x + (b[i] - x) * t), l = Math.hypot(...r); return r.map((x) => x / l);
}
const sub = (a, b) => a.map((x, i) => x - b[i]), add = (a, b) => a.map((x, i) => x + b[i]), mul = (a, s) => a.map((x) => x * s);
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = (a) => Math.hypot(...a), nrm = (a) => mul(a, 1 / len(a));

// ---- the hero: skeleton rest, prop vertices (bind space -> hand-local), head joint
const here = path.dirname(fileURLToPath(import.meta.url));
const heroFile = fs.existsSync(hero) ? hero : path.join(here, 'heroes_hd', `SB_Hero_${hero}_HD.glb`);
const H = readGlb(heroFile), hj = H.j;
const hIdx = Object.fromEntries(hj.nodes.map((n, i) => [n.name, i]));
const hParent = {}; hj.nodes.forEach((n, i) => (n.children || []).forEach((c) => (hParent[c] = i)));
const skin = hj.skins[0], joints = skin.joints;
const restWorld = (ni) => { // the hero's rest (node TRS chain)
  const n = hj.nodes[ni], T = n.translation || [0, 0, 0], R = n.rotation || [0, 0, 0, 1];
  if (hParent[ni] === undefined) return { p: T, q: R };
  const P = restWorld(hParent[ni]); return { p: add(P.p, qrot(P.q, T)), q: qmul(P.q, R) };
};
const props = { hand_r: [], hand_l: [] };
for (const mesh of hj.meshes) for (const prim of mesh.primitives) {
  if (prim.attributes.JOINTS_0 === undefined) continue;
  const pos = H.acc(prim.attributes.POSITION), J = H.acc(prim.attributes.JOINTS_0), W = H.acc(prim.attributes.WEIGHTS_0);
  for (let v = 0; v < pos.length; v++) for (let k = 0; k < 4; k++) {
    const jn = hj.nodes[joints[J[v][k]]]?.name;
    if ((jn === 'hand_r' || jn === 'hand_l') && W[v][k] >= 0.9) props[jn].push(pos[v]);
  }
}
for (const h of ['hand_r', 'hand_l']) { // bind (mesh) space = rest world for these exports; keep only the prop (away from the fist)
  const rw = restWorld(hIdx[h]);
  props[h] = props[h].filter((p) => len(sub(p, rw.p)) > 0.12).map((p) => qrot(qinv(rw.q), sub(p, rw.p)));
  if (props[h].length > 600) props[h] = props[h].filter((_, i) => i % Math.ceil(props[h].length / 600) === 0);
}

// ---- the clips
const A = readGlb(path.isAbsolute(animsFile) ? animsFile : path.join(here, animsFile)), aj = A.j;
const aNames = aj.nodes.map((n) => n.name);
const cap = hero.charAt(0).toUpperCase() + hero.slice(1);
const clips = aj.animations.filter((a) => wantClips.length ? wantClips.includes(a.name) : a.name.startsWith(`Sig_${cap}_`));
// --side adds the battle's side cameras (azimuth 90 and -90): a fist pumping at chest height in a jog carried a blade
// through the face from the side only (Zephyrine's rebuild, battle_l/battle_r frames)
// -55 is the hero's other front quarter: battles show both sides, the clip tour shoots only 55 (lesson L242 on claude/ashmira-final)
const camDefs = [[55, 33], [-125, 33], [-55, 33], ...(side ? [[90, 33], [-90, 33]] : [])];
const cams = camDefs.map(([az, el]) => { const a = az * Math.PI / 180, e = el * Math.PI / 180; return nrm([-Math.sin(a) * Math.cos(e), Math.sin(e), Math.cos(a) * Math.cos(e)]); });
const camName = ['front', 'back', 'front-2', 'side-l', 'side-r'];
const rows = [];
for (const a of clips) {
  const chans = {}; let L = 0;
  for (const c of a.channels) {
    const s = a.samplers[c.sampler], ts = A.acc(s.input), vs = A.acc(s.output); L = Math.max(L, ts[ts.length - 1]);
    const name = aNames[c.target.node]; (chans[name] ??= {})[c.target.path] = { ts, vs, rot: c.target.path === 'rotation' };
  }
  const sample = (ch, t) => {
    const { ts, vs } = ch; if (t <= ts[0]) return vs[0]; if (t >= ts[ts.length - 1]) return vs[vs.length - 1];
    let k = 0; while (ts[k + 1] < t) k++; const f = (t - ts[k]) / (ts[k + 1] - ts[k]);
    return ch.rot ? slerp(vs[k], vs[k + 1], f) : vs[k].map((x, i) => x + (vs[k + 1][i] - x) * f);
  };
  const world = (ni, t, memo) => {
    if (memo[ni]) return memo[ni];
    const n = hj.nodes[ni], ch = chans[n.name] || {};
    const T = n.name === 'pelvis' && ch.translation ? sample(ch.translation, t) : n.translation || [0, 0, 0];
    const R = ch.rotation ? sample(ch.rotation, t) : n.rotation || [0, 0, 0, 1];
    const r = hParent[ni] === undefined ? { p: T, q: R } : (() => { const P = world(hParent[ni], t, memo); return { p: add(P.p, qrot(P.q, T)), q: qmul(P.q, R) }; })();
    return (memo[ni] = r);
  };
  let worst = { share: 0, dist: 9, frame: 0, cam: 'front', side: '-' };
  const N = Math.round(L * 30);
  for (let k = 0; k <= N; k++) {
    const t = k / 30, memo = {};
    const face = add(world(hIdx.Head, t, memo).p, [0, 0.09, 0]);
    for (const h of ['hand_r', 'hand_l']) {
      if (!props[h].length) continue;
      const w = world(hIdx[h], t, memo), pts = props[h].map((p) => add(w.p, qrot(w.q, p)));
      cams.forEach((v, ci) => {
        if (v[2] < -0.01) return;   // a camera behind the hero sees the back of the head, not the face
        let cover = 0, minD = 9;
        for (const p of pts) {
          const d = sub(p, face), depth = dot(d, v); if (depth <= 0.03) continue;
          const lat = len(sub(d, mul(v, depth))); if (lat < minD) minD = lat; if (lat < 0.09) cover++;
        }
        const share = cover / pts.length;
        if (share > worst.share || (share === worst.share && minD < worst.dist)) worst = { share, dist: minD, frame: k, cam: camName[ci], side: h.slice(-1) };
      });
    }
  }
  rows.push({ clip: a.name, frames: N + 1, ...worst });
}
const propN = `props r=${props.hand_r.length} l=${props.hand_l.length}`;
console.log(`FACE ${hero} (${propN}; share = prop vertices over the face disc from a tour camera, worst frame)`);
for (const r of rows) console.log(`  ${r.clip.padEnd(32)} cover=${(r.share * 100).toFixed(1).padStart(5)}%  closest=${r.dist.toFixed(2)} m  frame ${r.frame}/${r.frames - 1} ${r.cam} hand_${r.side}`);
if (jsonOut) fs.writeFileSync(jsonOut, JSON.stringify({ hero, props: { r: props.hand_r.length, l: props.hand_l.length }, rows }, null, 1));
