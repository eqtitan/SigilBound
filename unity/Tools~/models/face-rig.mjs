// Face rig for a high-detail hero (MODEL_STANDARD section 9 "Face", PLAN step 154 tool 2): adds four morph targets to the
// hero's GLB - Blink, JawOpen, Smile, Frown - that Client/FaceRig.cs drives (idle blinks every 3-6 s, a pained face on a
// hit, a cheer on victory, closed eyes on death).
// Morph targets, not face bones: a morph moves vertices in bind space BEFORE skinning, so every vertex keeps its skin
// weights. Face locks (face_lock.py, L033: the face takes the mean of its own weights) and every vertex-index tool stay
// valid, and kit and image-to-3D heads are handled alike: only the landmarks differ.
//   Blink    each eye's region squeezed vertically onto its lower-lid line (painted or modelled eyes alike vanish into the
//            lid), fading out over half an eye radius so the lid skin stretches down smoothly.
//   JawOpen  the lower face (below the mouth line, front half of the head, fading toward the ears and the neck) turned
//            down about a pivot behind the mouth: the lips part by stretching the lip texels.
//   Smile    mouth corners up and out; Frown: corners down, the lower lip a little up.
// Only the face surface moves: a vertex must be within FRONT_TOL of the frontmost surface seen from the front (a z-buffer
// of the head box), so visors, hoods, hair and helmets in front of a face, and the back of the head, are never touched.
// Landmarks live in face_rig.json (model space metres, the hero facing +Z as every hero does in its GLB):
//   { "<id>": { "eyes": [[xL, y], [xR, y]], "eye": [rx, ry], "mouth": [x, y], "mouthW": w, "chin": y } }
//   eyes: centre of each eye; eye: radii of one eye; mouth: centre of the lips' meeting line; mouthW: corner to corner;
//   lips (optional): true for modelled lips that touch: the split follows the mesh, not the height;
//   lips "mesh": lips joined only at the corners and inside the mouth: each point goes with the lip it is nearer to along the skin;
//   lids (optional): true for modelled lids over a separate eyeball (hand-built heads): the upper lid slides down over the ball to the
//   lower lid and takes its lash line along, instead of the whole eye being squeezed flat;
//   chin: lowest point of the chin; yaw (optional, degrees): turn about +Y that brings the face to +Z, for an image-to-3D
//   hero that faces elsewhere in its GLB (L048); the landmarks are read in that turned view. A hero with a closed helmet
//   gets { "none": "why" } and no morphs.
// Usage (from unity/Tools~/models):
//   node face-rig.mjs <id> --sheet OUT.png [--yaw DEG]  head close-up from the front with a 1 cm grid (5 cm lines brighter) and the
//                                            grid's model coordinates printed: read the landmarks off it
//   node face-rig.mjs <id> [--check OUT.png] adds (or replaces) the four targets in heroes_hd/SB_Hero_<id>_HD.glb; --check
//                                            renders neutral / Blink / JawOpen / Smile / Frown side by side to look at
// Run it after every other change to the hero's mesh (a re-rig or re-export drops the targets; model_audit.mjs reports
// "face rig" missing).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const DIR = path.join(HERE, "heroes_hd");
export const TABLE = path.join(HERE, "face_rig.json");
export const TARGETS = ["Blink", "JawOpen", "Smile", "Frown"];
const FRONT_TOL = 0.004, JAW_DEG = 9;

export function decodeImage(buf) {
  const b = Buffer.from(buf);
  if (b[0] === 0xff && b[1] === 0xd8) { const r = jpeg.decode(b, { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 }); return { width: r.width, height: r.height, data: r.data }; }
  const p = PNG.sync.read(b); return { width: p.width, height: p.height, data: p.data };
}
const smooth = (e0, e1, x) => { const t = Math.min(1, Math.max(0, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); };

// ---------- front z-buffer of the head box ----------
function frontDepth(pos, idx, box, res) {
  const [x0, y0, x1, y1] = box, W = Math.ceil((x1 - x0) / res), H = Math.ceil((y1 - y0) / res), z = new Float32Array(W * H).fill(-1e9);
  for (let t = 0; t < idx.length; t += 3) {
    const a = idx[t], b = idx[t + 1], c = idx[t + 2];
    const ax = (pos[a * 3] - x0) / res, ay = (pos[a * 3 + 1] - y0) / res, bx = (pos[b * 3] - x0) / res, by = (pos[b * 3 + 1] - y0) / res, cx = (pos[c * 3] - x0) / res, cy = (pos[c * 3 + 1] - y0) / res;
    const area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay); if (Math.abs(area) < 1e-9) continue;
    for (let y = Math.max(0, Math.floor(Math.min(ay, by, cy))); y <= Math.min(H - 1, Math.ceil(Math.max(ay, by, cy))); y++)
      for (let x = Math.max(0, Math.floor(Math.min(ax, bx, cx))); x <= Math.min(W - 1, Math.ceil(Math.max(ax, bx, cx))); x++) {
        const px = x + 0.5, py = y + 0.5, w0 = ((bx - px) * (cy - py) - (cx - px) * (by - py)) / area, w1 = ((cx - px) * (ay - py) - (ax - px) * (cy - py)) / area, w2 = 1 - w0 - w1;
        if (w0 < -0.02 || w1 < -0.02 || w2 < -0.02) continue;
        const d = w0 * pos[a * 3 + 2] + w1 * pos[b * 3 + 2] + w2 * pos[c * 3 + 2], i = y * W + x;
        if (d > z[i]) z[i] = d;
      }
  }
  return { z, W, H, at: (x, y) => { const i = Math.floor((y - y0) / res), j = Math.floor((x - x0) / res); return i < 0 || j < 0 || i >= H || j >= W ? -1e9 : z[i * W + j]; } };
}

// Modelled lids: which point of a mesh belongs to a free-standing eyeball, and the opening of each eye read off the front view
// (per 1 mm column the lowest and highest y where the ball is the frontmost surface).
function lidMap(pos, idx, L, s) {
  const n = pos.length / 3, first = new Map(), up = new Int32Array(n);
  for (let i = 0; i < n; i++) { const k = `${Math.round(pos[i * 3] * 1e5)},${Math.round(pos[i * 3 + 1] * 1e5)},${Math.round(pos[i * 3 + 2] * 1e5)}`; if (!first.has(k)) first.set(k, i); up[i] = first.get(k); }
  const root = (i) => { while (up[i] !== i) i = up[i] = up[up[i]]; return i; };
  for (let t = 0; t < idx.length; t += 3) { const a = root(idx[t]); up[root(idx[t + 1])] = a; up[root(idx[t + 2])] = a; }
  const eyes = L.eyes.map((e) => {
    const [rx, ry] = L.eye, box = new Map();
    for (let i = 0; i < n; i++) { const k = root(i); let b = box.get(k); if (!b) box.set(k, b = [1e9, 1e9, 1e9, -1e9, -1e9, -1e9]); for (let c = 0; c < 3; c++) { b[c] = Math.min(b[c], pos[i * 3 + c]); b[c + 3] = Math.max(b[c + 3], pos[i * 3 + c]); } }
    // the ball: a piece no wider than 1.5 eyes round the landmark and about as tall as it is wide (lashes are a flat strip)
    let ball = -1, best = 0;
    for (const [k, b] of box) { const w = b[3] - b[0], h = b[4] - b[1]; if (b[0] > e[0] - 1.5 * rx && b[3] < e[0] + 1.5 * rx && b[1] < e[1] && b[4] > e[1] && h > 0.6 * w && h > best && h < 6 * ry) { best = h; ball = k; } }
    if (ball < 0) throw new Error("lids: no separate eyeball at " + e);
    const ballIdx = [], rest = []; for (let t = 0; t < idx.length; t += 3) (root(idx[t]) === ball ? ballIdx : rest).push(idx[t], idx[t + 1], idx[t + 2]);
    const area = [e[0] - 1.6 * rx, e[1] - 3 * ry, e[0] + 1.6 * rx, e[1] + 3 * ry], fb = frontDepth(pos, ballIdx, area, 0.0005), fr = frontDepth(pos, rest, area, 0.0005), step = 0.001, lo = [], hi = [];
    for (let x = area[0]; x < area[2]; x += step) { let a = 1e9, b = -1e9; for (let y = area[1]; y < area[3]; y += 0.0005) { const z = fb.at(x, y); if (z > -1e8 && z > fr.at(x, y)) { a = Math.min(a, y); b = Math.max(b, y); } } lo.push(a); hi.push(b); }
    const open = lo.map((v, i) => i).filter((i) => hi[i] >= lo[i]), i0 = open[0], i1 = open[open.length - 1];
    const line = (A, x) => { const u = (x - area[0]) / step, k = Math.min(i1, Math.max(i0, Math.floor(u))), m = Math.min(i1, k + 1), f = Math.min(1, Math.max(0, u - k)); let v = 0, w = 0; for (let d = -2; d <= 2; d++) { const q = Math.min(i1, Math.max(i0, k + d)), q1 = Math.min(i1, q + 1), g = 3 - Math.abs(d); if (hi[q] < lo[q] || hi[q1] < lo[q1]) continue; v += g * (A[q] * (1 - f) + A[q1] * f); w += g; } return w ? v / w : A[k]; };
    const x0 = area[0] + i0 * step, x1 = area[0] + i1 * step;
    return { ball, area, fb, lo: (x) => line(lo, x), hi: (x) => line(hi, x), share: (x) => smooth(x0 - 0.0035 * s, x0 + 0.002 * s, x) * (1 - smooth(x1 - 0.002 * s, x1 + 0.0035 * s, x)) };
  });
  const H = 0.0105 * s, LASH = 0.0025 * s;   // skin above the opening that stretches with the lid (below the painted brow); the lash line keeps its width
  return (i) => {
    const x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2];
    for (const e of eyes) {
      if (root(i) === e.ball) return [0, 0, -0.004 * s];                    // the ball sinks a little so the closing lid never cuts it
      if (x < e.area[0] || x > e.area[2] || z < e.fb.at(Math.min(Math.max(x, e.area[0] + 0.3 * (e.area[2] - e.area[0])), e.area[2] - 0.3 * (e.area[2] - e.area[0])), (e.area[1] + e.area[3]) / 2) - 0.03 * s) continue;
      const lo = e.lo(x), hi = e.hi(x), f = e.share(x); if (f <= 0 || y < (lo + hi) / 2 || y > hi + H) continue;
      const to = Math.max(lo, y - (hi - lo) * (1 - Math.max(0, y - hi - LASH) / (H - LASH))), d = (to - y) * f, front = e.fb.at(x, y + d);
      return [0, d, front > -1e8 ? Math.max(0, front - 0.0025 * s - z) * f : 0];
    }
    return null;
  };
}

// Lips "mesh": distance along the skin from under the nose minus the distance from the chin side, so > 0 on the lower lip.
function lipWalk(pos, idx, mx, my, s, fd) {
  const n = pos.length / 3, ids = new Map(), id = new Int32Array(n), P = [];
  for (let i = 0; i < n; i++) { const k = `${Math.round(pos[i * 3] * 1e5)},${Math.round(pos[i * 3 + 1] * 1e5)},${Math.round(pos[i * 3 + 2] * 1e5)}`; if (!ids.has(k)) { ids.set(k, P.length); P.push(i); } id[i] = ids.get(k); }
  const near = P.map((i) => Math.abs(pos[i * 3] - mx) < 0.06 * s && Math.abs(pos[i * 3 + 1] - my) < 0.045 * s && pos[i * 3 + 2] > fd.at(mx, my) - 0.07 * s), adj = P.map(() => []);
  const D = (a, b) => Math.hypot(pos[P[a] * 3] - pos[P[b] * 3], pos[P[a] * 3 + 1] - pos[P[b] * 3 + 1], pos[P[a] * 3 + 2] - pos[P[b] * 3 + 2]);
  for (let t = 0; t < idx.length; t += 3) for (let k = 0; k < 3; k++) { const a = id[idx[t + k]], b = id[idx[t + (k + 1) % 3]]; if (a !== b && near[a] && near[b]) { adj[a].push(b); adj[b].push(a); } }
  const walk = (y) => {
    const d = new Float64Array(P.length).fill(1e9), todo = new Set(); let a = -1, best = 1e9;
    for (let k = 0; k < P.length; k++) if (near[k] && adj[k].length) { const q = Math.hypot(pos[P[k] * 3] - mx, pos[P[k] * 3 + 1] - y, pos[P[k] * 3 + 2] - fd.at(mx, y)); if (q < best) { best = q; a = k; } }
    d[a] = 0; todo.add(a);
    while (todo.size) { let c = -1; for (const k of todo) if (c < 0 || d[k] < d[c]) c = k; todo.delete(c); for (const m of adj[c]) { const q = d[c] + D(c, m); if (q < d[m]) { d[m] = q; todo.add(m); } } }
    return d;
  };
  const up = walk(my + 0.011 * s), low = walk(my - 0.018 * s);
  return (i) => (low[id[i]] > 1e8 ? null : up[id[i]] - low[id[i]] + 0.007 * s);   // + the two starts' uneven distance to the lip line
}

// ---------- the morphs ----------
// Returns { deltas: [Float32Array x4], moved: [count x4] } for the vertices of one primitive (pos in model space).
export function buildMorphs(pos, idx, L) {
  const n = pos.length / 3, [eL, eR] = L.eyes, [rx, ry] = L.eye, [mx, my] = L.mouth, mw = L.mouthW, chin = L.chin;
  const faceW = Math.abs(eR[0] - eL[0]) * 2.2, s = faceW / 0.14;   // scale of the face against a 14 cm reference face
  const midX = (eL[0] + eR[0]) / 2, top = Math.max(eL[1], eR[1]) + 3 * ry;
  const box = [midX - faceW, chin - 0.04 * s, midX + faceW, top + 0.02];
  const fd = frontDepth(pos, idx, box, 0.0015);
  // vertex normals (area-weighted, by position) to keep back-facing vertices out
  const nz = new Float32Array(n);
  for (let t = 0; t < idx.length; t += 3) {
    const a = idx[t], b = idx[t + 1], c = idx[t + 2];
    const ux = pos[b * 3] - pos[a * 3], uy = pos[b * 3 + 1] - pos[a * 3 + 1], vx = pos[c * 3] - pos[a * 3], vy = pos[c * 3 + 1] - pos[a * 3 + 1];
    const z = ux * vy - uy * vx; nz[a] += z; nz[b] += z; nz[c] += z;
  }
  // copies of one point (texture or crease splits) share their normal, or one moves and the other stays and the skin cracks (Bastian's mouth corners)
  const at = new Map(), key = (i) => `${Math.round(pos[i * 3] * 1e5)},${Math.round(pos[i * 3 + 1] * 1e5)},${Math.round(pos[i * 3 + 2] * 1e5)}`;
  for (let i = 0; i < n; i++) at.set(key(i), (at.get(key(i)) || 0) + nz[i]);
  for (let i = 0; i < n; i++) nz[i] = at.get(key(i));
  // lips: true (Bastian): modelled lips that touch, their points almost on top of each other. A point there belongs to the lip its
  // own faces lie on (above or below it), and both lips follow the corners, whatever the front test says.
  const lipSide = new Float32Array(n), lipN = new Float32Array(n);
  const walk = L.lips === "mesh" ? lipWalk(pos, idx, mx, my, s, fd) : null;
  if (L.lips && !walk) for (let t = 0; t < idx.length; t += 3) { const c = (pos[idx[t] * 3 + 1] + pos[idx[t + 1] * 3 + 1] + pos[idx[t + 2] * 3 + 1]) / 3; for (let k = 0; k < 3; k++) { lipSide[idx[t + k]] += c - pos[idx[t + k] * 3 + 1]; lipN[idx[t + k]]++; } }
  const deltas = TARGETS.map(() => new Float32Array(n * 3)), moved = [0, 0, 0, 0];
  const lids = L.lids ? lidMap(pos, idx, L, s) : null;
  const jawPivot = [mx, my + 0.012 * s, fd.at(mx, my) - 0.06 * s], th = JAW_DEG * Math.PI / 180;
  for (let i = 0; i < n; i++) {
    const x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2];
    if (x < box[0] || x > box[2] || y < box[1] || y > box[3]) continue;
    const ld = lids && lids(i); if (ld) { for (let c = 0; c < 3; c++) deltas[0][i * 3 + c] = ld[c]; moved[0]++; }
    const front = fd.at(x, y); const by = walk && Math.abs(x - mx) < 0.75 * mw && Math.abs(y - my) < 0.017 * s && z > fd.at(mx, my) - 0.05 * s ? walk(i) : null;
    const lip = by !== null || L.lips && lipN[i] > 0 && Math.abs(x - mx) < 0.62 * mw && Math.abs(y - my) < 0.0045 * s && z > fd.at(mx, my) - 0.03 * s;
    if (!lip && (front < -1e8 || z < front - FRONT_TOL * s || nz[i] < 0)) continue;
    // Blink: squeeze onto the lower-lid line of the nearer eye
    if (!lids) for (const e of [eL, eR]) {
      const dx = (x - e[0]) / rx, dy = (y - e[1]) / ry, r = Math.hypot(dx, dy);
      const f = 1 - smooth(1.0, 1.5, r); if (f <= 0) continue;
      const lid = e[1] - 0.35 * ry, d = (lid - y) * f;
      if (Math.abs(d) > 1e-6) { deltas[0][i * 3 + 1] += d; moved[0]++; }
    }
    // JawOpen: lower face turned down about the pivot
    const below = by !== null ? smooth(-0.004 * s, 0.004 * s, by) : lip ? (lipSide[i] < 0 ? 1 - smooth(0.30 * mw, 0.49 * mw, Math.abs(x - mx)) : 0) : smooth(my + 0.0015 * s, my - 0.008 * s, y);      // 0 at the lips' line, 1 just under it
    const neck = 1 - smooth(chin + 0.012 * s, chin - 0.05 * s, y);  // fades out from the chin down the neck (no fold)
    const [js0, js1] = L.jawSide || [0.03, 0.075];   // optional per hero: a jaw that meets a hood or collar close to the mouth (Nettle)
    const side = 1 - smooth(js0 * s, js1 * s, Math.abs(x - mx));   // fades toward the jaw corners and ears
    const wj = below * neck * side;
    if (wj > 0) {
      const py = y - jawPivot[1], pz = z - jawPivot[2], a = th * wj;
      const ny = py * Math.cos(a) - pz * Math.sin(a), nzz = py * Math.sin(a) + pz * Math.cos(a);
      deltas[1][i * 3 + 1] = ny - py; deltas[1][i * 3 + 2] = nzz - pz; moved[1]++;
    }
    // Smile / Frown: mouth corners
    for (const sgn of [-1, 1]) {
      const cx = mx + sgn * mw / 2, d = Math.hypot((x - cx) / (0.5 * mw), (y - my) / (0.35 * mw));
      const f = 1 - smooth(0.2, 1.0, d); if (f <= 0) continue;
      deltas[2][i * 3] += sgn * 0.003 * s * f; deltas[2][i * 3 + 1] += 0.0045 * s * f; moved[2]++;
      deltas[3][i * 3 + 1] -= 0.004 * s * f; deltas[3][i * 3] -= sgn * 0.001 * s * f; moved[3]++;
    }
    const dl = Math.hypot((x - mx) / (0.3 * mw), (y - (my - 0.004 * s)) / (0.12 * mw));
    const fl = 1 - smooth(0.3, 1.0, dl); if (fl > 0) deltas[3][i * 3 + 1] += 0.0015 * s * fl;
  }
  return { deltas, moved, box };
}

// ---------- GLB ----------
export async function readDoc(id) {
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const file = path.join(DIR, `SB_Hero_${id}_HD.glb`);
  return { io, file, doc: await io.read(file) };
}
export function facePrims(doc) {
  return doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives().map((p) => ({ mesh: m, prim: p }))).filter(({ prim }) => prim.getMode() === 4 && prim.getAttribute("POSITION"));
}
export function hasFaceRig(doc) {
  return doc.getRoot().listMeshes().some((m) => { const names = (m.getExtras() || {}).targetNames || []; return TARGETS.every((t) => names.includes(t)); });
}
// Turns positions (or deltas) about +Y by deg: the face-forward view the landmarks are read in.
export function yawed(a, deg) {
  if (!deg) return a;
  const r = deg * Math.PI / 180, c = Math.cos(r), s = Math.sin(r), out = new Float32Array(a.length);
  for (let i = 0; i < a.length; i += 3) { out[i] = a[i] * c + a[i + 2] * s; out[i + 1] = a[i + 1]; out[i + 2] = -a[i] * s + a[i + 2] * c; }
  return out;
}
function arrays(prim) {
  const P = prim.getAttribute("POSITION"), n = P.getCount(), pos = new Float32Array(n * 3), e = [0, 0, 0];
  for (let i = 0; i < n; i++) { P.getElement(i, e); pos.set(e, i * 3); }
  const U = prim.getAttribute("TEXCOORD_0"), uv = new Float32Array(n * 2), e2 = [0, 0];
  if (U) for (let i = 0; i < n; i++) { U.getElement(i, e2); uv.set(e2, i * 2); }
  return { pos, uv, idx: Uint32Array.from(prim.getIndices().getArray()) };
}

// ---------- review renders ----------
function render(pos, uv, idx, albedo, box, scale, deltas = null, k = 1) {
  const [x0, y0, x1, y1] = box, W = Math.ceil((x1 - x0) * scale), H = Math.ceil((y1 - y0) * scale);
  const P = deltas ? pos.map((v, i) => v + deltas[i] * k) : pos;
  const zb = new Float32Array(W * H).fill(-1e9), img = new Uint8Array(W * H * 4);
  for (let i = 0; i < W * H; i++) img.set([30, 30, 34, 255], i * 4);
  const L = [-0.3, 0.5, 0.8], ll = Math.hypot(...L);
  for (let t = 0; t < idx.length; t += 3) {
    const v = [idx[t], idx[t + 1], idx[t + 2]], q = v.map((j) => [(P[j * 3] - x0) * scale, (y1 - P[j * 3 + 1]) * scale, P[j * 3 + 2]]);
    const area = (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (q[1][1] - q[0][1]); if (Math.abs(area) < 1e-9) continue;
    const e1 = [0, 1, 2].map((c) => P[v[1] * 3 + c] - P[v[0] * 3 + c]), e2 = [0, 1, 2].map((c) => P[v[2] * 3 + c] - P[v[0] * 3 + c]);
    const fn = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], fl = Math.hypot(...fn) || 1;
    const lam = 0.45 + 0.6 * Math.abs((fn[0] * L[0] + fn[1] * L[1] + fn[2] * L[2]) / fl / ll);
    for (let y = Math.max(0, Math.floor(Math.min(q[0][1], q[1][1], q[2][1]))); y <= Math.min(H - 1, Math.ceil(Math.max(q[0][1], q[1][1], q[2][1]))); y++)
      for (let x = Math.max(0, Math.floor(Math.min(q[0][0], q[1][0], q[2][0]))); x <= Math.min(W - 1, Math.ceil(Math.max(q[0][0], q[1][0], q[2][0]))); x++) {
        const px = x + 0.5, py = y + 0.5;
        const w0 = ((q[1][0] - px) * (q[2][1] - py) - (q[2][0] - px) * (q[1][1] - py)) / area, w1 = ((q[2][0] - px) * (q[0][1] - py) - (q[0][0] - px) * (q[2][1] - py)) / area, w2 = 1 - w0 - w1;
        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
        const zz = w0 * q[0][2] + w1 * q[1][2] + w2 * q[2][2], o = y * W + x; if (zz <= zb[o]) continue; zb[o] = zz;
        let c = [200, 200, 200];
        if (albedo) {
          const u = w0 * uv[v[0] * 2] + w1 * uv[v[1] * 2] + w2 * uv[v[2] * 2], vv = w0 * uv[v[0] * 2 + 1] + w1 * uv[v[1] * 2 + 1] + w2 * uv[v[2] * 2 + 1];
          const tx = Math.min(albedo.width - 1, Math.max(0, Math.floor(u * albedo.width))), ty = Math.min(albedo.height - 1, Math.max(0, Math.floor(vv * albedo.height))), ti = (ty * albedo.width + tx) * 4;
          c = [albedo.data[ti], albedo.data[ti + 1], albedo.data[ti + 2]];
        }
        img.set([Math.min(255, c[0] * lam), Math.min(255, c[1] * lam), Math.min(255, c[2] * lam), 255], o * 4);
      }
  }
  return { width: W, height: H, data: img };
}
function grid(im, box, scale) {
  const [x0, , , y1] = box;
  for (let y = 0; y < im.height; y++) for (let x = 0; x < im.width; x++) {
    const mxv = x0 + (x + 0.5) / scale, myv = y1 - (y + 0.5) / scale, cm = (v) => Math.abs(v * 100 - Math.round(v * 100)) < 50 / scale, c5 = (v) => Math.abs(v * 20 - Math.round(v * 20)) < 20 / scale;
    const o = (y * im.width + x) * 4;
    if (c5(mxv) || c5(myv)) { im.data[o] = 255; im.data[o + 1] = 230; im.data[o + 2] = 0; }
    else if (cm(mxv) || cm(myv)) { im.data[o] = Math.round(im.data[o] * 0.5 + 60); im.data[o + 1] = Math.round(im.data[o + 1] * 0.5 + 110); im.data[o + 2] = Math.round(im.data[o + 2] * 0.5 + 60); }
  }
}
function mark(im, box, scale, x, y, col) {
  const px = Math.round((x - box[0]) * scale), py = Math.round((box[3] - y) * scale);
  for (let d = -6; d <= 6; d++) for (const [a, b] of [[px + d, py], [px, py + d]]) if (a >= 0 && b >= 0 && a < im.width && b < im.height) im.data.set([...col, 255], (b * im.width + a) * 4);
}
function savePng(im, out) { const p = new PNG({ width: im.width, height: im.height }); p.data = Buffer.from(im.data); fs.writeFileSync(out, PNG.sync.write(p)); }
function side(ims) {
  const W = ims.reduce((s, m) => s + m.width + 4, 0), H = Math.max(...ims.map((m) => m.height)), out = { width: W, height: H, data: new Uint8Array(W * H * 4) };
  let ox = 0; for (const m of ims) { for (let y = 0; y < m.height; y++) out.data.set(m.data.subarray(y * m.width * 4, (y + 1) * m.width * 4), (y * W + ox) * 4); ox += m.width + 4; }
  return out;
}
function albedoOf(id) { for (const e of ["jpg", "png"]) { const p = path.join(DIR, `SB_Hero_${id}_HD_albedo.${e}`); if (fs.existsSync(p)) return decodeImage(fs.readFileSync(p)); } return null; }
function headBox(doc, prim, pos, yaw) {
  const skin = doc.getRoot().listSkins()[0], names = skin ? skin.listJoints().map((j) => j.getName()) : [];
  const hk = names.indexOf("Head"), J = prim.getAttribute("JOINTS_0"), Wt = prim.getAttribute("WEIGHTS_0");
  let lo = [1e9, 1e9], hi = [-1e9, -1e9]; const j = [0, 0, 0, 0], w = [0, 0, 0, 0];
  for (let i = 0; i < pos.length / 3; i++) { if (!J) break; J.getElement(i, j); Wt.getElement(i, w); let hw = 0; for (let q = 0; q < 4; q++) if (j[q] === hk) hw += w[q]; if (hw < 0.3) continue; for (let k = 0; k < 2; k++) { lo[k] = Math.min(lo[k], pos[i * 3 + k]); hi[k] = Math.max(hi[k], pos[i * 3 + k]); } }
  const pad = yaw ? 0.06 : 0.02; // a turned head box is wider than the face
  return [lo[0] - pad, lo[1] - 0.05, hi[0] + pad, hi[1] + 0.01];
}

async function main() {
  const argv = process.argv.slice(2), opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
  const id = argv.find((a, i) => !a.startsWith("--") && !["--sheet", "--check", "--yaw"].includes(argv[i - 1]));
  if (!id) { console.log("usage: node face-rig.mjs <id> [--sheet OUT.png] [--check OUT.png]"); process.exit(1); }
  const { io, file, doc } = await readDoc(id);
  const prims = facePrims(doc), main = prims.sort((a, b) => b.prim.getAttribute("POSITION").getCount() - a.prim.getAttribute("POSITION").getCount())[0];
  const raw = arrays(main.prim), { uv, idx } = raw, albedo = albedoOf(id);
  const table = fs.existsSync(TABLE) ? JSON.parse(fs.readFileSync(TABLE, "utf8")) : {};
  const L = table[id], yaw = opt("--yaw") != null ? +opt("--yaw") : (L && L.yaw) || 0, pos = yawed(raw.pos, yaw);
  if (opt("--sheet")) {
    const box = headBox(doc, main.prim, pos, yaw), scale = 4000;   // 4 px per mm
    const im = render(pos, uv, idx, albedo, box, scale); grid(im, box, scale); savePng(im, opt("--sheet"));
    console.log(`${id}: sheet (yaw ${yaw}) ${im.width}x${im.height}, x ${box[0].toFixed(3)}..${box[2].toFixed(3)} m left to right, y ${box[3].toFixed(3)}..${box[1].toFixed(3)} m top to bottom; yellow lines every 5 cm, green every 1 cm`);
    return;
  }
  if (!L) { console.log(`${id}: no entry in face_rig.json (make a --sheet and add the landmarks)`); process.exitCode = 1; return; }
  if (L.none) { console.log(`${id}: no face rig (${L.none})`); return; }
  // drop old face targets on every primitive, then add the new ones to the face primitive (others get zero targets:
  // glTF wants the same target count on every primitive of a mesh)
  const { deltas, moved, box } = buildMorphs(pos, idx, L);
  for (const { mesh, prim } of facePrims(doc)) {
    for (const t of prim.listTargets()) { const accs = t.listAttributes(); prim.removeTarget(t); t.dispose(); for (const a of accs) if (!a.listParents().some((p) => p !== doc.getRoot())) a.dispose(); }
    const n = prim.getAttribute("POSITION").getCount();
    TARGETS.forEach((name, k) => {
      const arr = prim === main.prim ? yawed(deltas[k], -yaw) : new Float32Array(n * 3);
      const acc = doc.createAccessor(`${name}_${mesh.getName()}`).setType("VEC3").setArray(arr).setSparse(true).setBuffer(doc.getRoot().listBuffers()[0]);   // sparse: only moved vertices are stored (glTFast reads sparse targets)
      prim.addTarget(doc.createPrimitiveTarget(name).setAttribute("POSITION", acc));
    });
    mesh.setWeights(TARGETS.map(() => 0)).setExtras({ ...(mesh.getExtras() || {}), targetNames: TARGETS });
  }
  await io.write(file, doc);
  console.log(`${id}: face rig ${TARGETS.map((t, k) => `${t} ${moved[k]} vertices`).join(", ")} -> ${path.basename(file)}`);
  if (opt("--check")) {
    const scale = 3000, cb = [box[0] + 0.02, box[1], box[2] - 0.02, box[3]];
    const ims = [render(pos, uv, idx, albedo, cb, scale), ...deltas.map((d) => render(pos, uv, idx, albedo, cb, scale, d))];
    for (const e of L.eyes) mark(ims[0], cb, scale, e[0], e[1], [0, 255, 255]);
    mark(ims[0], cb, scale, L.mouth[0], L.mouth[1], [255, 0, 255]);
    savePng(side(ims), opt("--check"));
    console.log(`check sheet: neutral (landmarks marked), ${TARGETS.join(", ")} -> ${opt("--check")}`);
  }
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
