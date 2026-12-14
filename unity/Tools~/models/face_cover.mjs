// How much of a hero's face is hidden by its own arms, hands and held props, by rendering it (lesson L248). Each frame is
// skinned like the game (tear_check.mjs), then the face's triangles are drawn into a small depth buffer twice: against
// the body without the arms, and with them. cover = the share of the face that the arms and props take away.
// face_clear.mjs is the quick version: a 9 cm disc at one exact angle. It passed a dagger lying across Ashmira's eyes.
//
//   node face_cover.mjs HERO|FILE.glb [--views r55,l55,r70,l70] [--min 15] [--hide BONE,..] [--json OUT] CLIP ...
//     r55 = the clip tour's front camera (the hero's front right), l55 = the other front quarter; elevation 33.
// Prints the frames (30 fps) above --min percent. Read only; a frame is judged by looking at it (L008).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url)), argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); if (i < 0) return d; const v = argv[i + 1]; argv.splice(i, 2); return v; };
const views = opt("--views", "r55,l55,r70,l70").split(","), min = +opt("--min", 15), json = opt("--json", null), hide = opt("--hide", "").split(",").filter(Boolean);
const [hero, ...clips] = argv;
if (!hero || !clips.length) { console.error("usage: node face_cover.mjs HERO|FILE.glb [--views r55,l55] [--min 15] CLIP ..."); process.exit(2); }
// every primitive of the skinned mesh in one (loadHero reads only the largest; some props are a primitive of their own)
function loadAll(file) {
  const h = loadHero(file), j = h.j, node = j.nodes.find((n) => n.mesh !== undefined && n.skin !== undefined);
  const prims = j.meshes[node.mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count);
  for (const pr of prims.slice(1)) {
    if (pr.attributes.JOINTS_0 === undefined) continue;
    const P = j.acc(pr.attributes.POSITION), n = P.length / 3, I = pr.indices !== undefined ? [...j.acc(pr.indices)] : [...Array(n).keys()], cat = (a, b) => { const o = new Float64Array(a.length + b.length); o.set(a); o.set(b, a.length); return o; };
    h.I = Uint32Array.from([...h.I, ...I.map((x) => x + h.nv)]); h.P = cat(h.P, P); h.J = cat(h.J, j.acc(pr.attributes.JOINTS_0)); h.W = cat(h.W, j.acc(pr.attributes.WEIGHTS_0)); h.nv += n;
  }
  return h;
}
const h = loadAll(hero.endsWith(".glb") ? path.resolve(hero) : path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`));
const lens = (() => { const b = fs.readFileSync(path.join(HERE, "ubc_anims.glb")), j = JSON.parse(b.subarray(20, 20 + b.readUInt32LE(12))); return Object.fromEntries(j.animations.map((a) => [a.name, Math.max(...a.samplers.map((s) => j.accessors[s.input].max[0]))])); })();

const top = new Int32Array(h.nv);   // each vertex's strongest bone
for (let v = 0; v < h.nv; v++) { let w = -1; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > w) { w = h.W[v * 4 + k]; top[v] = h.joints[h.J[v * 4 + k]]; } }
// an arm vertex: its bone is under an upper arm. By ancestry, not by name: Ashmira's two weapons have bones of their own
// (acc_form1 / acc_form2 under hand_r). The game shows one at a time, so --hide leaves the other out.
const isArm = h.names.map((_, i) => { for (let b = i; b !== undefined; b = h.parent[b]) if (/^upperarm_/.test(h.names[b])) return true; return false; });
const rest = skin(h, null, 0), R = rest.pos, hy = rest.world[h.headIdx][13], u = hy / 1.6;
let nose = null;                    // the foremost head vertex on the centre line, between chin and brow
for (let v = 0; v < h.nv; v++) { const x = R[v * 3], y = R[v * 3 + 1], z = R[v * 3 + 2]; if (top[v] === h.headIdx && Math.abs(x) < 0.015 * u && y > hy - 0.02 * u && y < hy + 0.14 * u && (!nose || z > nose[2])) nose = [x, y, z]; }
if (!nose) { console.error("no face found"); process.exit(1); }
const face = [], body = [], arm = [];
for (let t = 0; t < h.I.length; t += 3) {
  const T = [h.I[t], h.I[t + 1], h.I[t + 2]];
  if (T.some((v) => hide.includes(h.names[top[v]]))) continue;
  if (T.some((v) => isArm[top[v]])) { arm.push(T); continue; }
  const isFace = T.every((v) => top[v] === h.headIdx && Math.abs(R[v * 3]) < 0.06 * u && Math.abs(R[v * 3 + 1] - nose[1]) < 0.075 * u && R[v * 3 + 2] > nose[2] - 0.08 * u);
  (isFace ? face : body).push(T);
}
const N = 96, half = 0.14 * u, rows = [];
function draw(P, tris, c, ax, z) {  // nearest depth per pixel of a window around the face
  for (const T of tris) {
    const q = T.map((v) => { const p = [P[v * 3] - c[0], P[v * 3 + 1] - c[1], P[v * 3 + 2] - c[2]]; return ax.map((a) => a[0] * p[0] + a[1] * p[1] + a[2] * p[2]); });
    const s = q.map(([x, y, d]) => [(x / half + 1) * N / 2, (y / half + 1) * N / 2, d]), [A, B, C] = s;
    const x0 = Math.max(0, Math.floor(Math.min(A[0], B[0], C[0]))), x1 = Math.min(N - 1, Math.ceil(Math.max(A[0], B[0], C[0]))), y0 = Math.max(0, Math.floor(Math.min(A[1], B[1], C[1]))), y1 = Math.min(N - 1, Math.ceil(Math.max(A[1], B[1], C[1])));
    if (x0 > x1 || y0 > y1) continue;
    const den = (B[1] - C[1]) * (A[0] - C[0]) + (C[0] - B[0]) * (A[1] - C[1]); if (Math.abs(den) < 1e-12) continue;
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const px = x + 0.5, py = y + 0.5, a = ((B[1] - C[1]) * (px - C[0]) + (C[0] - B[0]) * (py - C[1])) / den, b = ((C[1] - A[1]) * (px - C[0]) + (A[0] - C[0]) * (py - C[1])) / den, g = 1 - a - b;
      if (a < 0 || b < 0 || g < 0) continue;
      const d = a * A[2] + b * B[2] + g * C[2]; if (d < z[y * N + x]) z[y * N + x] = d;
    }
  }
  return z;
}
const fv = [...new Set(face.flat())], blank = () => new Float64Array(N * N).fill(Infinity);
for (const clip of clips) {
  if (!lens[clip]) { console.error(`no clip ${clip}`); process.exit(1); }
  const F = Math.round(lens[clip] * 30), hit = {};
  for (let k = 0; k <= F; k++) {
    const P = skin(h, clip, k / F).pos, c = [0, 1, 2].map((i) => fv.reduce((s, v) => s + P[v * 3 + i], 0) / fv.length);
    for (const v of views) {
      const az = (v[0] === "r" ? -1 : 1) * +v.slice(1) * Math.PI / 180, el = 33 * Math.PI / 180, S = Math.sin, C = Math.cos;
      const fwd = [-S(az) * C(el), -S(el), -C(az) * C(el)], right = [C(az), 0, -S(az)], up = [-S(az) * S(el), C(el), -C(az) * S(el)], ax = [right, up, fwd];
      const zf = draw(P, face, c, ax, blank()), zb = draw(P, body, c, ax, blank()), za = draw(P, arm, c, ax, blank());
      let seen = 0, lost = 0;
      for (let o = 0; o < N * N; o++) if (zf[o] < zb[o]) { seen++; if (za[o] < zf[o]) lost++; }
      const area = seen * (2 * half / N) ** 2 / (u * u);
      if (area < 0.0025) continue;  // turned away: under 25 cm2 of face to see
      const s = 100 * lost / seen; if (s >= min) (hit[v] ??= []).push([k, Math.round(s)]);
    }
  }
  rows.push({ clip, frames: F, hit });
  console.log(`${clip} (0-${F}): ${Object.entries(hit).map(([v, a]) => `${v} ${a.map(([k, s]) => `f${k}=${s}%`).join(" ")}`).join(" | ") || "clear"}`);
}
if (json) fs.writeFileSync(json, JSON.stringify({ hero, nose, faceTris: face.length, rows }, null, 1));
