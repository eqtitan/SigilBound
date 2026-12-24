// Tear detector, offline (PLAN step 136). Poses a hero GLB with the shared clips the way the game does (legacy rig path:
// clip channels bound by node path, RigExtras' rest fix D*q / T1 + D*(p - T0) on bones whose rest differs from the
// clip library's skeleton, a digitigrade hero's own leg clips on its leg bones) at the clip-check tour's six frames, and
// measures every frame with the same rules as the smoke tour's SBTEAR lines (Core/Rig/TearCheck.cs; keep them equal):
//   stretch - triangles with an edge more than 3x its bind length (after the frame's median edge scale): torn or
//             stretched skin between bones. Reported as torn area (cm2 at a 1.6 m head height) and share of triangles.
//   loose   - pieces (position-welded islands) that touch another piece in the bind pose (3 cm) but are more than 6 cm from
//             every other piece in the frame: torn fragments on the wrong bone flying off.
//   still   - pieces that do not move (< 2 cm) while the body moves more than 30 cm: geometry on a bone no clip moves
//             (a pole on neutral_bone standing through a lying hero).
//   floor   - share of the mesh more than 3 cm under the floor, and the deepest point (props or bodies through the floor).
//             The game's ground clamp (RigProfiles GroundClamp) is not simulated: clamped heroes report floor as "info".
// Numbers find candidates; a frame is judged by looking at it (L008). Read only; nothing is written unless --json.
//
//   node tear_check.mjs [--all] [--frames N] [--json OUT] [--quiet] HERO|FILE.glb ...
//     HERO          heroes_hd/SB_Hero_<HERO>_HD.glb (a FILE.glb path names the hero by its file: SB_Hero_<id>_HD or <id>@tag.glb)
//     --all         every clip in ubc_anims.glb (default: the clip-check set, ClipTour.ClipsFor, from `dotnet run -- clipcheck`
//                   when clipcheck.txt exists next to this script, else the 13 common battle clips)
//     --frames N    frames per clip (default 6, the tour's 0.08 .. 0.9)
import fs from "node:fs";
import zlib from "node:zlib";
import path from "node:path";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const T = {
  stretchRatio: 3, stretchMinEdge: 0.02,          // a torn triangle: an edge > 3x its bind length and > 2 cm long
  attach: 0.03, loose: 0.06, minPiece: 8,         // pieces of >= 8 welded vertices: touching within 3 cm, loose past 6 cm
  stillBody: 0.30, stillMove: 0.02, under: 0.03,  // still: < 2 cm while the mesh moved 30 cm (median); under the floor: 3 cm
  areaGrow: 1.25, areaPlus: 50, vertsPlus: 8, sunkPlus: 25, holesGrow: 1.1, holesPlus: 20,   // margins over the accepted line
};
const PILOT = [0.08, 0.24, 0.4, 0.56, 0.72, 0.9];
const COMMON = "Idle_Loop Sword_Idle Walk_Loop Jog_Fwd_Loop Sword_Attack Spell_Simple_Shoot Spell_Simple_Enter Hit_Chest Hit_Kneel Hit_Head Death01 Defeat_Slump Idle_Talking_Loop".split(" ");

// ---------- GLB reading (plain glTF 2.0 binary, float or normalized integer accessors) ----------
// a shipped NAME.glbz (prepare-models: gzip of "SBZ1" + region table + GLB with byte-transposed buffers, Core/ModelPack.cs)
function unpack(d) {
  if (d.toString("ascii", 0, 4) !== "SBZ1") return d;
  const n = d.readInt32LE(8), head = 12 + n * 12, glb = Buffer.from(d.subarray(head));
  for (let r = 0; r < n; r++) {
    const off = d.readInt32LE(12 + r * 12), len = d.readInt32LE(16 + r * 12), stride = d.readInt32LE(20 + r * 12), count = len / stride;
    for (let k = 0; k < stride; k++) for (let i = 0, src = head + off + k * count, dst = off + k; i < count; i++, dst += stride) glb[dst] = d[src + i];
  }
  return glb;
}
export function readGlb(file) {
  let b = fs.readFileSync(file);
  if (file.endsWith(".glbz")) b = unpack(zlib.gunzipSync(b));
  const jl = b.readUInt32LE(12);
  const j = JSON.parse(b.subarray(20, 20 + jl).toString());
  const bin = b.subarray(20 + jl + 8);
  const N = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4, MAT4: 16 };
  const C = { 5120: [1, "readInt8", 127], 5121: [1, "readUInt8", 255], 5122: [2, "readInt16LE", 32767], 5123: [2, "readUInt16LE", 65535], 5125: [4, "readUInt32LE", 0], 5126: [4, "readFloatLE", 0] };
  j.acc = (i) => {
    const a = j.accessors[i], n = N[a.type], [sz, fn, max] = C[a.componentType];
    if (a.sparse) {   // face shapes: only the moved points are stored
      const sp = a.sparse, at = (e) => (j.bufferViews[e.bufferView].byteOffset || 0) + (e.byteOffset || 0), [is, ifn] = C[sp.indices.componentType], io = at(sp.indices), vo = at(sp.values);
      const out = new Float64Array(a.count * n); for (let k = 0; k < sp.count; k++) { const v = bin[ifn](io + k * is); for (let c = 0; c < n; c++) out[v * n + c] = bin[fn](vo + (k * n + c) * sz); }
      out.n = n; return out;
    }
    const bv = j.bufferViews[a.bufferView];
    const off = (bv.byteOffset || 0) + (a.byteOffset || 0), stride = bv.byteStride || n * sz;
    const out = new Float64Array(a.count * n);
    for (let k = 0; k < a.count; k++) for (let c = 0; c < n; c++) {
      let v = bin[fn](off + k * stride + c * sz);
      if (a.normalized && max) v = Math.max(v / max, -1);
      out[k * n + c] = v;
    }
    out.n = n; return out;
  };
  return j;
}

// ---------- math ----------
const qmul = (a, b) => [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]];
const qinv = (q) => [-q[0], -q[1], -q[2], q[3]];
function qrot(q, v) {
  const [x, y, z, w] = q, t = [2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])];
  return [v[0] + w * t[0] + (y * t[2] - z * t[1]), v[1] + w * t[1] + (z * t[0] - x * t[2]), v[2] + w * t[2] + (x * t[1] - y * t[0])];
}
const qangle = (a, b) => { const d = Math.abs(a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]); return 2 * Math.acos(Math.min(1, d)) * 180 / Math.PI; };
function slerp(a, b, t) {
  let d = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
  if (d < 0) { b = b.map((x) => -x); d = -d; }
  const r = a.map((x, i) => x + (b[i] - x) * t), l = Math.hypot(...r);
  return r.map((x) => x / l);
}
function trs(t, r, s) {   // column-major 4x4
  const [x, y, z, w] = r, m = new Float64Array(16);
  m[0] = (1 - 2 * (y * y + z * z)) * s[0]; m[1] = 2 * (x * y + z * w) * s[0]; m[2] = 2 * (x * z - y * w) * s[0];
  m[4] = 2 * (x * y - z * w) * s[1]; m[5] = (1 - 2 * (x * x + z * z)) * s[1]; m[6] = 2 * (y * z + x * w) * s[1];
  m[8] = 2 * (x * z + y * w) * s[2]; m[9] = 2 * (y * z - x * w) * s[2]; m[10] = (1 - 2 * (x * x + y * y)) * s[2];
  m[12] = t[0]; m[13] = t[1]; m[14] = t[2]; m[15] = 1; return m;
}
function mmul(a, b) {
  const o = new Float64Array(16);
  for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) o[c * 4 + r] = a[r] * b[c * 4] + a[4 + r] * b[c * 4 + 1] + a[8 + r] * b[c * 4 + 2] + a[12 + r] * b[c * 4 + 3];
  return o;
}
const nodeTrs = (n) => n.matrix ? null : { t: n.translation || [0, 0, 0], r: n.rotation || [0, 0, 0, 1], s: n.scale || [1, 1, 1] };

// ---------- skeletons and clips ----------
function paths(j) {
  const parent = {}; j.nodes.forEach((n, i) => (n.children || []).forEach((c) => (parent[c] = i)));
  const p = j.nodes.map((_, i) => { const parts = []; for (let k = i; k !== undefined; k = parent[k]) parts.unshift(j.nodes[k].name || ""); return parts; });
  return { parent, p };
}
function clipsOf(j, pathOf) {
  const out = {};
  for (const a of j.animations || []) {
    const ch = {}; let len = 0;
    for (const c of a.channels) {
      const s = a.samplers[c.sampler], ts = j.acc(s.input), vs = j.acc(s.output), n = vs.n;
      const key = pathOf(c.target.node); (ch[key] ??= {})[c.target.path] = { ts, vs, n, step: s.interpolation === "STEP" };
      len = Math.max(len, ts[ts.length - 1]);
    }
    out[a.name] = { ch, len };
  }
  return out;
}
function sample(c, t) {
  const { ts, vs, n } = c, last = ts.length - 1;
  const at = (k) => Array.from(vs.subarray(k * n, k * n + n));
  if (t <= ts[0]) return at(0);
  if (t >= ts[last]) return at(last);
  let k = 0; while (ts[k + 1] < t) k++;
  if (c.step) return at(k);
  const f = (t - ts[k]) / (ts[k + 1] - ts[k]);
  return n === 4 ? slerp(at(k), at(k + 1), f) : at(k).map((x, i) => x + (at(k + 1)[i] - x) * f);
}

let REF = null;
function ref() {
  if (REF) return REF;
  const j = readGlb(path.join(HERE, "ubc_anims.glb")), { p } = paths(j);
  // clip channels keyed by the path BELOW the glTF root node, as Unity's curve paths ("Armature/pelvis/...")
  const rel = (i) => p[i].join("/");
  const rest = {}; j.nodes.forEach((n, i) => { rest[n.name] = nodeTrs(n); });
  REF = { clips: clipsOf(j, rel), rest };
  return REF;
}

// ---------- the hero ----------
export function loadHero(file) {
  const j = readGlb(file), { parent, p } = paths(j), R = ref();
  const skin = j.skins[0], joints = skin.joints, ibm = j.acc(skin.inverseBindMatrices);
  const meshNode = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined);
  // the largest primitive (piece_fix.mjs convention); every hero ships one
  const prims = j.meshes[j.nodes[meshNode].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count);
  const pr = prims[0];
  const P = j.acc(pr.attributes.POSITION), J = j.acc(pr.attributes.JOINTS_0), W = j.acc(pr.attributes.WEIGHTS_0);
  const I = pr.indices !== undefined ? Uint32Array.from(j.acc(pr.indices)) : Uint32Array.from({ length: P.length / 3 }, (_, i) => i);
  const names = j.nodes.map((n) => n.name || "");
  const digi = names.includes("meta_l") && names.includes("meta_r");
  const legBone = (n) => /^(thigh_|calf_|meta_|foot_|ball_)/.test(n);
  const rest = j.nodes.map(nodeTrs);
  const fix = {};
  j.nodes.forEach((n, i) => {
    const r = R.rest[n.name]; if (!r || !rest[i] || n.name === "Armature" || n.name === "root" || parent[i] === undefined) return;
    if (digi && legBone(n.name)) return;
    const h = rest[i];
    if (qangle(h.r, r.r) < 0.5 && Math.hypot(h.t[0] - r.t[0], h.t[1] - r.t[1], h.t[2] - r.t[2]) < 2e-3) return;
    fix[i] = { D: qmul(h.r, qinv(r.r)), T0: r.t, T1: h.t };
  });
  // a node binds a clip channel when its path (from below the scene root) matches; glTF root = the holder's child
  const rel = p.map((parts) => parts.join("/"));
  const own = clipsOf(j, (i) => rel[i]);   // a digitigrade hero's baked leg clips (same names as the shared ones)
  const headIdx = names.indexOf("Head");
  // spring-driven vertices (dominant joint an sb_ chain bone): the cape tour judges that cloth (SBCAPE); the game's
  // springs move it in frozen frames and offline it stays at rest, so it is left out of the stretch measure
  const spring = new Uint8Array(P.length / 3);
  for (let v = 0; v < spring.length; v++) { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (W[v * 4 + k] > bw) { bw = W[v * 4 + k]; bj = J[v * 4 + k]; } spring[v] = names[joints[bj]]?.startsWith("sb_") ? 1 : 0; }
  // forearm twist helpers (forearm_twist.mjs; the game's Client/ForearmTwist.cs): per side, the roll of lowerarm about the
  // wrist axis is taken off lowerarm, given to the hand and shared 1/3, 2/3 by lowerarm_twist_01/02
  const twist = {};
  for (const sd of ["l", "r"]) {
    const lo = names.indexOf("lowerarm_" + sd), ha = names.indexOf("hand_" + sd), t1 = names.indexOf("lowerarm_twist_01_" + sd), t2 = names.indexOf("lowerarm_twist_02_" + sd), rl = names.indexOf("lowerarm_roll_" + sd);
    if (lo < 0 || ha < 0 || t1 < 0 || t2 < 0) continue;
    const a = rest[ha].t, l = Math.hypot(a[0], a[1], a[2]) || 1;
    twist[sd] = { lo, ha, t1, t2, rl, r0: rest[lo].r, axis: [a[0] / l, a[1] / l, a[2] / l] };
  }
  return { j, file, names, parent, rest, fix, rel, own, digi, joints, ibm, P, J, W, I, headIdx, nv: P.length / 3, legBone, spring, twist };
}

// world matrices of every node for clip `name` at normalized time u (null clip = rest)
// Core/Rig/FallPose.cs (mirror): in the clips a turn names (by the start of their name; "Death" when it names none) a listed
// hero's bone turns by a set angle over a part of the clip; turns on one bone multiply.
let FALLS = null;
export function falls() {
  if (FALLS) return FALLS;
  const f = path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "Rig", "FallPose.cs"), num = "\\s*(-?[\\d.]+)f?\\s*";
  const re = new RegExp(`new FallTurn\\("(\\w+)",\\s*"(\\w+)",${Array(8).fill(num).join(",")}(?:,\\s*"(\\w+)")?\\)`, "g");
  return (FALLS = fs.existsSync(f) ? [...fs.readFileSync(f, "utf8").matchAll(re)].map((m) => ({ hero: m[1], bone: m[2], axis: [+m[3], +m[4], +m[5]], deg: +m[6], at: m.slice(7, 11).map(Number), clip: m[11] || "Death" })) : []);
}
const smooth = (a, b, x) => { const t = b <= a ? (x >= a ? 1 : 0) : Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
function fallTurn(h, bone, clip, u) {
  if (!clip) return null;
  const id = (path.basename(h.file).match(/^SB_Hero_(.+)_HD/) || [])[1];
  let q = null;
  for (const w of falls()) {
    if (w.hero !== id || w.bone !== bone || !clip.startsWith(w.clip)) continue;
    const a = w.deg * smooth(w.at[0], w.at[1], u) * (1 - smooth(w.at[2], w.at[3], u)) * Math.PI / 360, l = Math.hypot(...w.axis);
    const t = [...w.axis.map((x) => x / l * Math.sin(a)), Math.cos(a)]; q = q ? qmul(q, t) : t;
  }
  return q;
}

// how far a clip moves a bone, in the hero's own rest (Client/RigExtras.cs): turned with the bone's rest, but in the shared clips that lay a
// hero down the hips travel as the clip has them (Core/Rig/BodyFloor.LayingClip, L534)
const travel = (f, t, bone, clip) => { const d = [t[0] - f.T0[0], t[1] - f.T0[1], t[2] - f.T0[2]]; return bone === "pelvis" && /^(Death01|Defeat_Slump)/.test(clip) ? d : qrot(f.D, d); };
export function poseWorld(h, name, u) {
  const R = ref(), clip = name ? R.clips[name] : null, own = name && h.digi ? h.own[name] : null;
  const t = clip ? u * clip.len : 0, world = new Array(h.j.nodes.length);
  const order = []; const seen = new Set();
  const visit = (i) => { if (seen.has(i)) return; if (h.parent[i] !== undefined) visit(h.parent[i]); seen.add(i); order.push(i); };
  h.j.nodes.forEach((_, i) => visit(i));
  for (const i of order) {
    const n = h.j.nodes[i];
    let local;
    if (n.matrix) local = Float64Array.from(n.matrix);
    else {
      let { t: tt, r, s } = h.rest[i];
      const ch = clip && clip.ch[h.rel[i]], oc = own && h.legBone(n.name) ? own.ch[h.rel[i]] : null;
      const src = oc || ch;
      if (src) {
        const wrote = !!(src.rotation || src.translation);
        if (src.rotation) r = sample(src.rotation, oc ? u * own.len : t);
        if (src.translation) tt = sample(src.translation, oc ? u * own.len : t);
        if (src.scale) s = sample(src.scale, oc ? u * own.len : t);
        const f = h.fix[i];
        if (f && wrote && !oc) { r = qmul(f.D, r); const d = travel(f, tt, n.name, name); tt = [f.T1[0] + d[0], f.T1[1] + d[1], f.T1[2] + d[2]]; }
      }
      const ft = fallTurn(h, n.name, name, u); if (ft) r = qmul(r, ft);
      for (const sd in h.twist) {   // same order of work as ForearmTwist.LateUpdate
        const tw = h.twist[sd];
        if (i === tw.lo) {
          const qr = qmul(qinv(tw.r0), r), a = tw.axis, d = qr[0] * a[0] + qr[1] * a[1] + qr[2] * a[2];
          let q = [a[0] * d, a[1] * d, a[2] * d, qr[3]]; const n = Math.hypot(...q) || 1; q = q.map((x) => x / n);
          if (q[3] < 0) q = q.map((x) => -x);
          tw.cur = q; r = qmul(tw.r0, qmul(qr, qinv(q)));
        } else if (i === tw.ha && tw.cur) { r = qmul(tw.cur, r); tt = qrot(tw.cur, tt); }
        else if (i === tw.rl && tw.cur) r = tw.cur;   // rigid items on the forearm keep the whole roll
        else if ((i === tw.t1 || i === tw.t2) && tw.cur) {
          const f = i === tw.t1 ? 1 / 3 : 2 / 3, q = tw.cur, sn = Math.hypot(q[0], q[1], q[2]), ang = 2 * Math.atan2(sn, q[3]);
          const k = sn > 1e-9 ? Math.sin(f * ang / 2) / sn : 0; r = [q[0] * k, q[1] * k, q[2] * k, Math.cos(f * ang / 2)];
        }
      }
      local = trs(tt, r, s);
    }
    world[i] = h.parent[i] !== undefined ? mmul(world[h.parent[i]], local) : local;
  }
  return world;
}

// world matrices for a crossfade (HumanoidRig's mixer): layers [{ name, u, w }], each node's local pose the weighted
// blend of the layers' samples (rotations sign-aligned and normalised); the game tour's play-through (L303)
export function poseMix(h, layers) {
  if (layers.length === 1) return poseWorld(h, layers[0].name, layers[0].u);
  const ws = layers.map((l) => poseLocal(h, l.name, l.u)), tot = layers.reduce((a, l) => a + l.w, 0) || 1;
  const world = new Array(h.j.nodes.length);
  for (const i of order(h)) {
    const n = h.j.nodes[i]; let local;
    if (n.matrix) local = Float64Array.from(n.matrix);
    else {
      const t = [0, 0, 0], s = [0, 0, 0], r = [0, 0, 0, 0], r0 = ws[0][i].r;
      layers.forEach((l, k) => {
        const p = ws[k][i], w = l.w / tot, sg = (p.r[0] * r0[0] + p.r[1] * r0[1] + p.r[2] * r0[2] + p.r[3] * r0[3]) < 0 ? -1 : 1;
        for (let c = 0; c < 3; c++) { t[c] += w * p.t[c]; s[c] += w * p.s[c]; }
        for (let c = 0; c < 4; c++) r[c] += w * sg * p.r[c];
      });
      const m = Math.hypot(...r) || 1; local = trs(t, r.map((x) => x / m), s);
    }
    world[i] = h.parent[i] !== undefined ? mmul(world[h.parent[i]], local) : local;
  }
  return world;
}
function order(h) {
  if (h._order) return h._order;
  const o = [], seen = new Set(), visit = (i) => { if (seen.has(i)) return; if (h.parent[i] !== undefined) visit(h.parent[i]); seen.add(i); o.push(i); };
  h.j.nodes.forEach((_, i) => visit(i)); return (h._order = o);
}
function poseLocal(h, name, u) {
  const R = ref(), clip = name ? R.clips[name] : null, own = name && h.digi ? h.own[name] : null, t = clip ? u * clip.len : 0;
  return h.j.nodes.map((n, i) => {
    if (n.matrix || !h.rest[i]) return null;
    let { t: tt, r, s } = h.rest[i];
    const ch = clip && clip.ch[h.rel[i]], oc = own && h.legBone(n.name) ? own.ch[h.rel[i]] : null, src = oc || ch;
    if (src) {
      const wrote = !!(src.rotation || src.translation);
      if (src.rotation) r = sample(src.rotation, oc ? u * own.len : t);
      if (src.translation) tt = sample(src.translation, oc ? u * own.len : t);
      if (src.scale) s = sample(src.scale, oc ? u * own.len : t);
      const f = h.fix[i];
      if (f && wrote && !oc) { r = qmul(f.D, r); const d = travel(f, tt, n.name, name); tt = [f.T1[0] + d[0], f.T1[1] + d[1], f.T1[2] + d[2]]; }
    }
    return { t: tt, r, s: s || [1, 1, 1] };
  });
}

export function skin(h, name, u) { const world = poseWorld(h, name, u); return { pos: skinWorld(h, world), world }; }
// the skinned vertices for given node matrices (leg_check.mjs: poses exported from Unity, or after the leg rule)
export function skinWorld(h, world) {
  const jm = h.joints.map((ji, k) => mmul(world[ji], h.ibm.subarray(k * 16, k * 16 + 16)));
  const out = new Float64Array(h.nv * 3), P = h.P, J = h.J, W = h.W;
  for (let v = 0; v < h.nv; v++) {
    const x = P[v * 3], y = P[v * 3 + 1], z = P[v * 3 + 2]; let ox = 0, oy = 0, oz = 0;
    for (let k = 0; k < 4; k++) {
      const w = W[v * 4 + k]; if (w <= 0) continue;
      const m = jm[J[v * 4 + k]];
      ox += w * (m[0] * x + m[4] * y + m[8] * z + m[12]); oy += w * (m[1] * x + m[5] * y + m[9] * z + m[13]); oz += w * (m[2] * x + m[6] * y + m[10] * z + m[14]);
    }
    out[v * 3] = ox; out[v * 3 + 1] = oy; out[v * 3 + 2] = oz;
  }
  return out;
}

// ---------- the measure (mirror of Core/Rig/TearCheck.cs; keep the two equal) ----------
export function prepare(bind, tris, unit, spring) {
  const nv = bind.length / 3, weld = new Int32Array(nv), map = new Map(); let nw = 0;
  const q = (x) => Math.round(x / 1e-4);
  for (let v = 0; v < nv; v++) {
    const k = q(bind[v * 3]) + "," + q(bind[v * 3 + 1]) + "," + q(bind[v * 3 + 2]);
    let id = map.get(k); if (id === undefined) { id = nw++; map.set(k, id); } weld[v] = id;
  }
  const rep = new Int32Array(nw).fill(-1); for (let v = 0; v < nv; v++) if (rep[weld[v]] < 0) rep[weld[v]] = v;
  const up = Int32Array.from({ length: nw }, (_, i) => i);
  const find = (a) => { while (up[a] !== a) { up[a] = up[up[a]]; a = up[a]; } return a; };
  for (let t = 0; t < tris.length; t += 3) {
    const a = find(weld[tris[t]]), b = find(weld[tris[t + 1]]); up[b] = a;
    const c = find(weld[tris[t + 2]]); up[c] = find(a);
  }
  const pid = new Int32Array(nw), idOf = new Map(); const size = [];
  for (let w = 0; w < nw; w++) { const r = find(w); let id = idOf.get(r); if (id === undefined) { id = size.length; idOf.set(r, id); size.push(0); } pid[w] = id; size[id]++; }
  let main = 0; for (let i = 1; i < size.length; i++) if (size[i] > size[main]) main = i;
  const bl = new Float64Array(tris.length);
  for (let t = 0; t < tris.length; t += 3) for (let e = 0; e < 3; e++) bl[t + e] = dist(bind, tris[t + e], tris[t + (e + 1) % 3]);
  const skip = new Uint8Array(tris.length / 3);
  if (spring) for (let t = 0; t < tris.length; t += 3) if (spring[tris[t]] || spring[tris[t + 1]] || spring[tris[t + 2]]) skip[t / 3] = 1;
  // a face on the same three welded corners as an earlier one (the reverse copy that makes a single-layer cape or a P1
  // patch two-sided, solid_fill.mjs) is the same surface: measured once (Core/Rig/TearCheck.cs does the same)
  const seenTri = new Set();
  for (let t = 0; t < tris.length; t += 3) { const k = [weld[tris[t]], weld[tris[t + 1]], weld[tris[t + 2]]].sort((x, y) => x - y).join(","); if (seenTri.has(k)) skip[t / 3] = 1; else seenTri.add(k); }
  const m = { nv, nw, weld, rep, pid, size, main, tris, bind, bl, unit, skip };
  const wb = new Float64Array(nw * 3); for (let w = 0; w < nw; w++) for (let c = 0; c < 3; c++) wb[w * 3 + c] = bind[rep[w] * 3 + c];
  m.wbind = wb;
  m.attached = touching(m, wb, T.attach * unit);
  // static: pieces already apart in the bind pose (a claw left hanging beside the hip; also halos, by design)
  m.floatVerts = 0; for (let p = 0; p < size.length; p++) if (!m.attached[p]) m.floatVerts += size[p];
  // static: open boundary length (holes the rig left, missing surfaces), welded edges used by one triangle only
  const ec = new Map();
  for (let t = 0; t < tris.length; t += 3) for (let e = 0; e < 3; e++) {
    let a = weld[tris[t + e]], b = weld[tris[t + (e + 1) % 3]]; if (a === b) continue; if (a > b) [a, b] = [b, a];
    const k = a * 4194304 + b; ec.set(k, (ec.get(k) || 0) + 1);
  }
  let holes = 0;
  for (const [k, n] of ec) if (n === 1) { const a = Math.floor(k / 4194304), b = k % 4194304; holes += Math.hypot(wb[a * 3] - wb[b * 3], wb[a * 3 + 1] - wb[b * 3 + 1], wb[a * 3 + 2] - wb[b * 3 + 2]); }
  m.holes = holes / unit * 100;   // cm at a 1.6 m head height
  return m;
}
const dist = (p, a, b) => Math.hypot(p[a * 3] - p[b * 3], p[a * 3 + 1] - p[b * 3 + 1], p[a * 3 + 2] - p[b * 3 + 2]);

// per piece: does any of its welded vertices have a vertex of another piece within r? (the main piece and pieces under
// minPiece welded vertices count as touching)
function touching(m, wp, r) {
  const cell = (x) => Math.floor(x / r), grid = new Map();
  for (let w = 0; w < m.nw; w++) {
    const k = cell(wp[w * 3]) + "," + cell(wp[w * 3 + 1]) + "," + cell(wp[w * 3 + 2]);
    let l = grid.get(k); if (!l) grid.set(k, (l = [])); l.push(w);
  }
  const byPiece = m.size.map(() => []); for (let w = 0; w < m.nw; w++) byPiece[m.pid[w]].push(w);
  const res = m.size.map(() => false), r2 = r * r;
  for (let p = 0; p < m.size.length; p++) {
    if (p === m.main || m.size[p] < T.minPiece) { res[p] = true; continue; }
    outer: for (const w of byPiece[p]) {
      const cx = cell(wp[w * 3]), cy = cell(wp[w * 3 + 1]), cz = cell(wp[w * 3 + 2]);
      for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) for (let dz = -1; dz <= 1; dz++) {
        const l = grid.get((cx + dx) + "," + (cy + dy) + "," + (cz + dz)); if (!l) continue;
        for (const o of l) {
          if (m.pid[o] === p) continue;
          const ex = wp[o * 3] - wp[w * 3], ey = wp[o * 3 + 1] - wp[w * 3 + 1], ez = wp[o * 3 + 2] - wp[w * 3 + 2];
          if (ex * ex + ey * ey + ez * ez < r2) { res[p] = true; break outer; }
        }
      }
    }
  }
  return res;
}

export function measure(m, posed, floorY) { return measureDetail(m, posed, floorY).r; }
export function measureDetail(m, posed, floorY) {
  const tornTri = new Uint8Array(m.tris.length / 3), loosePiece = new Set(), stillPiece = new Set();
  const u = m.unit, tris = m.tris, nt = tris.length / 3;
  // the frame's edge scale: median posed/bind ratio of a sample of edges (any uniform scale between the two spaces)
  const rs = []; for (let t = 0; t < tris.length; t += 21) if (m.bl[t] > 1e-4) rs.push(dist(posed, tris[t], tris[t + 1]) / m.bl[t]);
  rs.sort((a, b) => a - b); const scale = rs.length ? rs[rs.length >> 1] : 1;
  let torn = 0, area = 0;
  for (let t = 0; t < tris.length; t += 3) {
    if (m.skip[t / 3]) continue;
    let hit = false;
    for (let e = 0; e < 3 && !hit; e++) {
      const b = m.bl[t + e]; if (b < 1e-4) continue;
      const pl = dist(posed, tris[t + e], tris[t + (e + 1) % 3]) / scale;
      if (pl > T.stretchRatio * b && pl > T.stretchMinEdge * u) hit = true;
    }
    if (hit) {
      torn++; tornTri[t / 3] = 1;
      const a = tris[t], b = tris[t + 1], c = tris[t + 2];
      const ux = posed[b * 3] - posed[a * 3], uy = posed[b * 3 + 1] - posed[a * 3 + 1], uz = posed[b * 3 + 2] - posed[a * 3 + 2];
      const vx = posed[c * 3] - posed[a * 3], vy = posed[c * 3 + 1] - posed[a * 3 + 1], vz = posed[c * 3 + 2] - posed[a * 3 + 2];
      area += 0.5 * Math.hypot(uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx) / (scale * scale);
    }
  }
  const wp = new Float64Array(m.nw * 3); for (let w = 0; w < m.nw; w++) for (let c = 0; c < 3; c++) wp[w * 3 + c] = posed[m.rep[w] * 3 + c] / scale;
  // loose: touched another piece in the bind pose, now 6 cm from every other piece
  const near = touching(m, wp, T.loose * u);
  let looseVerts = 0;
  for (let p = 0; p < m.size.length; p++) if (m.attached[p] && !near[p]) { looseVerts += m.size[p]; loosePiece.add(p); }
  // still: a piece that kept its bind position while the mesh as a whole moved
  const disp = new Float64Array(m.nw), all = [];
  for (let w = 0; w < m.nw; w++) {
    disp[w] = Math.hypot(wp[w * 3] - m.wbind[w * 3], wp[w * 3 + 1] - m.wbind[w * 3 + 1], wp[w * 3 + 2] - m.wbind[w * 3 + 2]);
    if (w % 7 === 0) all.push(disp[w]);
  }
  all.sort((a, b) => a - b); const bodyMove = all.length ? all[all.length >> 1] : 0;
  let stillVerts = 0;
  if (bodyMove > T.stillBody * u) {
    const mx = new Float64Array(m.size.length); for (let w = 0; w < m.nw; w++) mx[m.pid[w]] = Math.max(mx[m.pid[w]], disp[w]);
    for (let p = 0; p < m.size.length; p++) if (p !== m.main && m.size[p] >= T.minPiece && mx[p] < T.stillMove * u) { stillVerts += m.size[p]; stillPiece.add(p); }
  }
  // floor
  let under = 0;
  for (let w = 0; w < m.nw; w++) if (posed[m.rep[w] * 3 + 1] < floorY - T.under * u) under++;
  const r = { area: area / (u * u) * 1e4, share: torn / nt, loose: looseVerts, still: stillVerts, sunk: under / m.nw * 100, scale, bodyMove: bodyMove / u };
  return { r, tornTri, loosePiece, stillPiece };
}

// ---------- accepted values (docs/sigilbound/art/tear_baseline.txt, R42 rule: the number, not just the name) ----------
// A hero is over its accepted line when a measure grows past the margin; a hero with no line is measured against zeros.
export const KEYS = ["area", "loose", "still", "sunk", "float", "holes"];
export function over(m, b) {
  b = b || {}; const g = (k) => b[k] || 0, why = [];
  if (m.area > g("area") * T.areaGrow + T.areaPlus) why.push(`area ${m.area.toFixed(0)} > ${g("area")}cm2`);
  if (m.loose > g("loose") + T.vertsPlus) why.push(`loose ${m.loose} > ${g("loose")}v`);
  if (m.still > g("still") + T.vertsPlus) why.push(`still ${m.still} > ${g("still")}v`);
  if (m.sunk > g("sunk") + T.sunkPlus) why.push(`sunk ${m.sunk.toFixed(0)} > ${g("sunk")}%`);
  if (m.float > g("float") + T.vertsPlus) why.push(`float ${m.float} > ${g("float")}v`);
  if (m.holes > g("holes") * T.holesGrow + T.holesPlus) why.push(`holes ${m.holes.toFixed(0)} > ${g("holes")}cm`);
  return why;
}
export function readBaseline(file) {
  const out = {};
  if (!fs.existsSync(file)) return out;
  for (const raw of fs.readFileSync(file, "utf8").split(/\r?\n/)) {
    const line = raw.replace(/#.*/, "").trim(); if (!line) continue;
    const [id, ...kv] = line.split(/\s+/); const o = {};
    for (const p of kv) { const [k, v] = p.split("="); if (KEYS.includes(k)) o[k] = +v; }
    out[id] = o;
  }
  return out;
}
const fmt = (s) => `area=${Math.ceil(s.area)} loose=${s.loose} still=${s.still} sunk=${Math.ceil(s.sunk)} float=${s.float} holes=${Math.ceil(s.holes)}`;

// ---------- the clip list ----------
function clipList(id, all) {
  const R = ref();
  if (all) return Object.keys(R.clips).filter((c) => !c.includes("TPose"));
  const f = path.join(HERE, "clipcheck.txt");
  if (fs.existsSync(f)) {
    const line = fs.readFileSync(f, "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id);
    if (line) return line.trim().split(/\s+/).slice(1).filter((c) => R.clips[c]);
  }
  return COMMON.filter((c) => R.clips[c]);
}

export function checkHero(file, id, opts = {}) {
  const h = loadHero(file);
  // the unit: metres at a 1.6 m head height (the game scales every hero by its head bone)
  const restW = poseWorld(h, null, 0);
  const headY = h.headIdx >= 0 ? restW[h.headIdx][13] : 1.6;
  const unit = Math.max(0.3, headY) / 1.6;
  const m = prepare(h.P, h.I, unit, h.spring);
  const frames = opts.frames && opts.frames !== 6 ? Array.from({ length: opts.frames }, (_, k) => (k + 0.5) / opts.frames) : PILOT;
  const rows = [];
  for (const clip of clipList(id, opts.all)) frames.forEach((fu, k) => {
    const { pos } = skin(h, clip, fu);
    rows.push({ clip, k, ...measure(m, pos, 0) });
  });
  const mx = (k) => Math.max(0, ...rows.map((x) => x[k]));
  const sum = { area: mx("area"), loose: mx("loose"), still: mx("still"), sunk: mx("sunk"), float: m.floatVerts, holes: m.holes };
  return { id, file, unit, verts: h.nv, welded: m.nw, pieces: m.size.length, digi: h.digi, sum, rows };
}

function main() {
  const args = process.argv.slice(2);
  const opt = (n) => { const i = args.indexOf(n); return i >= 0 ? args[i + 1] : null; };
  const opts = { all: args.includes("--all"), quiet: args.includes("--quiet"), frames: opt("--frames") ? +opt("--frames") : 0 };
  const jsonOut = opt("--json"), write = args.includes("--write-baseline"), prepared = args.includes("--prepared");
  const baseFile = opt("--baseline") || path.join(HERE, "..", "..", "..", "docs", "sigilbound", "art", "tear_baseline.txt");
  const valued = new Set(["--frames", "--json", "--baseline"].map((n) => args.indexOf(n)).filter((i) => i >= 0).map((i) => i + 1));
  let heroes = args.filter((a, i) => !a.startsWith("--") && !valued.has(i));
  if (!heroes.length || heroes[0] === "all") heroes = fs.readdirSync(path.join(HERE, "heroes_hd")).map((f) => (f.match(/^SB_Hero_(.+)_HD\.glb$/) || [])[1]).filter(Boolean).sort();
  const base = readBaseline(baseFile);
  const clampSrc = path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "Rig", "RigProfiles.cs");
  const clamp = fs.existsSync(clampSrc) ? new Set(((fs.readFileSync(clampSrc, "utf8").match(/LegacyGroundClamp = new HashSet<string> \{([^}]*)\}/) || [])[1] || "").match(/[a-z_]+/g) || []) : new Set();
  if (fs.existsSync(clampSrc)) for (const x of (((fs.readFileSync(clampSrc, "utf8").match(/LegacyClampLying = new HashSet<string> \{([^}]*)\}/) || [])[1] || "").match(/[a-z_]+/g) || [])) clamp.add(x);   // the lying-only clamp too (L506)
  const all = []; let nOver = 0;
  for (const a of heroes) {
    const file = /.glbz?$/.test(a) ? a : prepared ? path.join(HERE, "..", "..", "Assets", "StreamingAssets", "Models", "heroes_hd", `SB_Hero_${a}_HD.glbz`) : path.join(HERE, "heroes_hd", `SB_Hero_${a}_HD.glb`);
    const name = path.basename(file).replace(/.glbz?$/, ""), id = (name.match(/^SB_Hero_(.+)_HD$/) || [])[1] || name.split("@")[0];
    const r = checkHero(file, id, opts);
    const why = over(r.sum, base[id]);
    // floor: the game's ground clamp lifts these heroes; offline they report the unclamped sink (information only)
    const why2 = clamp.has(id) ? why.filter((w) => !w.startsWith("sunk")) : why;
    if (why2.length) nOver++;
    console.log(`TEAR ${name} ${fmt(r.sum)} frames=${r.rows.length}${base[id] ? "" : " (no accepted line)"} ${why2.length ? "OVER " + why2.join(", ") : "ok"}${clamp.has(id) ? " (ground clamp: sunk not judged)" : ""}`);
    if (!opts.quiet && why2.length) {
      // the frames behind each measure that went over
      const b = base[id] || {};
      for (const x of r.rows) {
        const w = over({ ...x, float: 0, holes: 0 }, b).filter((s) => !(clamp.has(id) && s.startsWith("sunk")));
        if (w.length) console.log(`  ${x.clip} ${x.k}: area=${x.area.toFixed(0)} share=${(x.share * 100).toFixed(2)}% loose=${x.loose} still=${x.still} sunk=${x.sunk.toFixed(0)}% [${w.join(", ")}]`);
      }
    }
    all.push(r);
    if (write) base[id] = Object.fromEntries(KEYS.map((k) => [k, k === "area" || k === "sunk" || k === "holes" ? Math.ceil(r.sum[k]) : r.sum[k]]));
  }
  if (write) {
    const keep = fs.existsSync(baseFile) ? fs.readFileSync(baseFile, "utf8").split(/\r?\n/).filter((l) => l.startsWith("#")) : [];
    const head = keep.length ? keep : [
      "# Accepted tear measures per hero (PLAN step 136): the worst clip-check frame of each measure, written by",
      "# `node unity/Tools~/models/tear_check.mjs --prepared --write-baseline HERO ...` after the frames were LOOKED at and accepted.",
      "# The smoke tour's SBTEAR-HERO lines and tear_check.mjs fail a hero that grows past its line (Core/Rig/TearCheck.cs Over):",
      "# area (torn/stretched cm2 at a 1.6 m head height) x1.25 + 50, loose/still/float (welded vertices) + 8, sunk (% under the floor) + 25,",
      "# holes (open boundary cm) x1.1 + 20. Lower a line after a fix; never raise one without looking at the frames.",
    ];
    fs.writeFileSync(baseFile, head.join("\n") + "\n" + Object.keys(base).sort().map((id) => `${id} ${fmt(base[id])}`).join("\n") + "\n");
    console.log(`wrote ${Object.keys(base).length} lines to ${baseFile}`);
  }
  if (jsonOut) fs.writeFileSync(jsonOut, JSON.stringify(all));
  if (!write && nOver) { console.log(`${nOver} of ${heroes.length} over their accepted line`); process.exitCode = 1; }
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main();
