// Tuck the covered layer of a kit hero back under the clothes (roster check, 2026-12-26).
// The kit bases keep the whole body under the outfit: skin, trousers and boots a few millimetres below a tunic, or bare
// legs inside a floor-length gown. The layers do not share weights, so in motion the lower one pokes out through the
// upper one: dark wedges on a gown's hip, pale shards on a trouser leg (L173). Taking the piece out leaves hollows;
// this keeps every triangle and only moves covered vertices in towards their bone, so nothing opens.
//   covered = a vertex whose outward ray meets ANOTHER piece of the model in the rest pose (within REACH), on triangles
//             that no camera round the hero sees in the rest pose
//   shown   = pixels of wholly covered triangles that win the depth test in posed frames (game's back-face culling)
//
//   node tuck_under.mjs measure HERO ...              shown pixels per hero (worst frame, mean), nothing written
//   node tuck_under.mjs fix [--out DIR] HERO ...      moves the vertices, keeps the smallest pull that clears the frames
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2), mode = args.shift(), oi = args.indexOf("--out"), OUT = oi >= 0 ? args.splice(oi, 2)[1] : path.join(HERE, "heroes_hd");
const dbg = args.includes("--where"); const heroes = args.filter((a) => !a.startsWith("--"));
const FULL = +(process.env.FULL || 40) / 1000;   // FULL=26 limits how much fuller the skirt may hang (mm)
const S = 420, REACH = 0.45, SKIP = /^(sb_|head|neck|hand|thumb|index|middle|ring|pinky|jaw|eye|weapon|prop)/i, LEG = /^(thigh|calf|foot|ball|meta)/;
const VIEWS = [[55, 33], [-125, 33], [20, 8], [-160, 8], [90, 10], [-90, 10]];
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

function layers(h) {
  const { P, I, nv } = h, nt = I.length / 3, rep = new Int32Array(nv), key = new Map();
  for (let i = 0; i < nv; i++) { const k = `${Math.round(P[i * 3] * 1e4)},${Math.round(P[i * 3 + 1] * 1e4)},${Math.round(P[i * 3 + 2] * 1e4)}`; if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); }
  const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < nt; t++) { const a = find(rep[I[3 * t]]); par[find(rep[I[3 * t + 1]])] = a; par[find(rep[I[3 * t + 2]])] = a; }
  const comp = Int32Array.from({ length: nv }, (_, i) => find(rep[i])), bone = new Array(nv);
  for (let i = 0; i < nv; i++) { let k = 0; for (let q = 1; q < 4; q++) if (h.W[i * 4 + q] > h.W[i * 4 + k]) k = q; bone[i] = h.names[h.joints[h.J[i * 4 + k]]] || ""; }
  const N = new Float64Array(nv * 3), size = new Map();
  for (let t = 0; t < nt; t++) {
    const [a, b, c] = [I[3 * t], I[3 * t + 1], I[3 * t + 2]], p = (i) => [P[i * 3], P[i * 3 + 1], P[i * 3 + 2]], n = cross(sub(p(b), p(a)), sub(p(c), p(a)));
    size.set(comp[a], (size.get(comp[a]) || 0) + 1);
    for (const i of [a, b, c]) for (let k = 0; k < 3; k++) N[rep[i] * 3 + k] += n[k];
  }
  // triangle grid (3 cm cells) for the outward rays
  const C = 0.03, grid = new Map(), cell = (x) => Math.floor(x / C), gk = (x, y, z) => (x + 512) * 1048576 + (y + 512) * 1024 + (z + 512);
  for (let t = 0; t < nt; t++) {
    const lo = [9, 9, 9], hi = [-9, -9, -9]; for (let q = 0; q < 3; q++) for (let k = 0; k < 3; k++) { const x = P[I[3 * t + q] * 3 + k]; lo[k] = Math.min(lo[k], x); hi[k] = Math.max(hi[k], x); }
    for (let x = cell(lo[0]); x <= cell(hi[0]); x++) for (let y = cell(lo[1]); y <= cell(hi[1]); y++) for (let z = cell(lo[2]); z <= cell(hi[2]); z++) { const k = gk(x, y, z); (grid.get(k) || grid.set(k, []).get(k)).push(t); }
  }
  const cover = new Map(), over = new Map(), gap = new Float32Array(nv).fill(Infinity), seen = new Int32Array(nt).fill(-1);
  for (let i = 0; i < nv; i++) {
    if (rep[i] !== i || SKIP.test(bone[i])) continue;
    const o = [P[i * 3], P[i * 3 + 1], P[i * 3 + 2]], l = Math.hypot(N[i * 3], N[i * 3 + 1], N[i * 3 + 2]); if (!l) continue;
    const d = [N[i * 3] / l, N[i * 3 + 1] / l, N[i * 3 + 2] / l], reach = LEG.test(bone[i]) || bone[i] === "pelvis" ? REACH : 0.05; let best = Infinity, by = -1;
    for (let s = 0; s <= reach && s < best + C; s += C / 2) {
      const L = grid.get(gk(cell(o[0] + d[0] * s), cell(o[1] + d[1] * s), cell(o[2] + d[2] * s))); if (!L) continue;
      for (const t of L) {
        if (seen[t] === i) continue; seen[t] = i; const a = I[3 * t]; if (comp[a] === comp[i] || size.get(comp[a]) < 40 || bone[a].startsWith("sb_")) continue;   // a cape or a swinging skirt moves away: no cover
        const pa = [P[a * 3], P[a * 3 + 1], P[a * 3 + 2]], q = (j) => [P[I[3 * t + j] * 3], P[I[3 * t + j] * 3 + 1], P[I[3 * t + j] * 3 + 2]], e1 = sub(q(1), pa), e2 = sub(q(2), pa);
        const n = cross(e1, e2); if (dot(n, d) <= 0) continue;   // the cover must face outwards too, or the camera looks through it
        const h1 = cross(d, e2), det = dot(e1, h1); if (Math.abs(det) < 1e-14) continue; const f = 1 / det, sv = sub(o, pa), u = f * dot(sv, h1); if (u < 0 || u > 1) continue;
        const qv = cross(sv, e1), v = f * dot(d, qv); if (v < 0 || u + v > 1) continue; const x = f * dot(e2, qv); if (x > 1e-5 && x < best && x <= reach) { best = x; by = comp[a]; }
      }
    }
    gap[i] = best; if (best > 0.05 && LEG.test(bone[i])) cover.set(by, (cover.get(by) || 0) + 1);
    if (best < Infinity) { const k = comp[i] + ">" + by; over.set(k, (over.get(k) || 0) + 1); }
  }
  for (let i = 0; i < nv; i++) gap[i] = gap[rep[i]];
  const under = new Uint8Array(nt); for (let t = 0; t < nt; t++) under[t] = gap[I[3 * t]] < Infinity && gap[I[3 * t + 1]] < Infinity && gap[I[3 * t + 2]] < Infinity ? 1 : 0;
  const skirts = new Set([...cover].filter(([, n]) => n > 150).map(([c]) => c));   // pieces that hang well clear of the legs: a gown's skirt
  for (let k = 0; k < 3; k++) for (const [p, n] of over) { const [a, b] = p.split(">").map(Number); if (n > 60 && skirts.has(a)) skirts.add(b); }   // and an overskirt on top of it
  return { rep, comp, bone, gap, under, skirts };
}

function frames(h, id) {
  const line = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id);
  const clips = [...new Set([...(line ? line.trim().split(/\s+/).slice(1) : ["Idle_Loop", "Sword_Idle", "Sword_Attack", "Hit_Chest"]), "Idle_Loop"])].filter((c) => !/^(Death|Defeat|Lie|LieDown|Sit|Hit_Kneel)/.test(c));
  return clips.flatMap((c) => [0.05, 0.35, 0.65, 0.95].map((u) => [c, u]));
}
const buf = new Float32Array(S * S), own = new Int32Array(S * S);
function draw(h, P, az, el, under, count) {
  const a = az * Math.PI / 180, e = el * Math.PI / 180, F = [-Math.sin(a) * Math.cos(e), -Math.sin(e), -Math.cos(a) * Math.cos(e)], R = [Math.cos(a), 0, -Math.sin(a)], U = cross(R, F), scl = S / 2.3;
  buf.fill(Infinity); own.fill(-1); const X = new Float32Array(h.nv), Y = new Float32Array(h.nv), Z = new Float32Array(h.nv);
  for (let v = 0; v < h.nv; v++) { const p = [P[v * 3], P[v * 3 + 1] - 0.95, P[v * 3 + 2]]; X[v] = S / 2 + dot(p, R) * scl; Y[v] = S / 2 - dot(p, U) * scl; Z[v] = dot(p, F); }
  for (let t = 0; t < h.I.length; t += 3) {
    const i = h.I[t], j = h.I[t + 1], k = h.I[t + 2], den = (Y[j] - Y[k]) * (X[i] - X[k]) + (X[k] - X[j]) * (Y[i] - Y[k]); if (den >= -1e-9) continue;
    const x0 = Math.max(0, Math.ceil(Math.min(X[i], X[j], X[k]))), x1 = Math.min(S - 1, Math.floor(Math.max(X[i], X[j], X[k]))), y0 = Math.max(0, Math.ceil(Math.min(Y[i], Y[j], Y[k]))), y1 = Math.min(S - 1, Math.floor(Math.max(Y[i], Y[j], Y[k])));
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const l1 = ((Y[j] - Y[k]) * (x - X[k]) + (X[k] - X[j]) * (y - Y[k])) / den, l2 = ((Y[k] - Y[i]) * (x - X[k]) + (X[i] - X[k]) * (y - Y[k])) / den, l3 = 1 - l1 - l2; if (l1 < 0 || l2 < 0 || l3 < 0) continue;
      const z = l1 * Z[i] + l2 * Z[j] + l3 * Z[k], o = y * S + x; if (z < buf[o]) { buf[o] = z; own[o] = t / 3; }
    }
  }
  let n = 0; for (let o = 0; o < S * S; o++) if (own[o] >= 0 && under[own[o]]) { n++; if (count) count[own[o]]++; }
  return n;
}
function shown(h, L, fr, count) {
  let worst = 0, sum = 0, at = "";
  for (const [c, u] of fr) { const P = skin(h, c, u).pos; for (const [az, el] of VIEWS) { const n = draw(h, P, az, el, L.under, count); sum += n; if (n > worst) { worst = n; at = `${c}@${u}/${az}`; } } }
  return { worst, mean: sum / (fr.length * VIEWS.length), at };
}

for (const id of heroes) {
  const file = path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`), h = loadHero(file), L = layers(h), fr = frames(h, id), count = new Uint32Array(L.under.length);
  // a triangle that can be seen in the rest pose belongs to the outfit (a tunic behind a satchel): it is not a covered layer
  const seen0 = new Uint32Array(L.under.length), all = new Uint8Array(L.under.length).fill(1), rest = skin(h, null, 0).pos;
  for (const el of [-15, 10, 40, 75]) for (let az = 0; az < 360; az += 30) draw(h, rest, az, el, all, seen0);
  for (let t = 0; t < seen0.length; t++) if (seen0[t]) L.under[t] = 0;
  // a leg piece that is nearly all covered (the leftover hip-and-thigh skin, bare legs in a gown) is a covered layer as a whole,
  // also where it already shows in the rest pose
  const C = new Map(); for (let t = 0; t < seen0.length; t++) { const i = h.I[3 * t], c = L.comp[i], s = C.get(c) || C.set(c, { n: 0, cov: 0, leg: 0, px: 0, t: [] }).get(c); s.n++; s.px += seen0[t]; s.t.push(t); if (LEG.test(L.bone[i]) || L.bone[i] === "pelvis") s.leg++; for (let q = 0; q < 3; q++) if (L.gap[h.I[3 * t + q]] < Infinity) s.cov += 1 / 3; }
  const I0 = h.I; for (const s of C.values()) {
    if (s.n < 60 || s.leg < 0.9 * s.n || s.cov < 0.6 * s.n) continue;
    h.I = new Uint32Array(s.t.length * 3); s.t.forEach((t, k) => { for (let q = 0; q < 3; q++) h.I[3 * k + q] = I0[3 * t + q]; });
    let alone = 0; for (const el of [-15, 10, 40, 75]) for (let az = 0; az < 360; az += 30) alone += draw(h, rest, az, el, all); h.I = I0;
    if (s.px > 0.1 * alone) continue;
    L.skirts.delete(L.comp[I0[3 * s.t[0]]]);
    for (const t of s.t) { L.under[t] = 1; seen0[t] = 0; for (let q = 0; q < 3; q++) { const v = L.rep[I0[3 * t + q]]; if (L.gap[v] === Infinity) L.gap[v] = -0.004; } }
  }
  const free = new Uint8Array(h.nv).fill(1); for (let t = 0; t < seen0.length; t++) if (seen0[t]) for (let q = 0; q < 3; q++) free[L.rep[h.I[3 * t + q]]] = 0;
  const b = shown(h, L, fr, count), by = {}; count.forEach((n, t) => { if (n) { const k = L.bone[h.I[3 * t]].replace(/_[lr]$/, ""); by[k] = (by[k] || 0) + n; } });
  const top = Object.entries(by).sort((x, y) => y[1] - x[1]).slice(0, 4).map(([k, n]) => `${k} ${(n / fr.length / VIEWS.length).toFixed(1)}`).join(", ");
  if (mode === "measure") { console.log(`${id} worst ${b.worst} mean ${b.mean.toFixed(1)} at ${b.at} | ${top}`); continue; }
  // bone axis (rest pose): the point on the vertex's bone segment nearest to it
  const world = skin(h, null, 0).world, at = (n) => { const i = h.names.indexOf(n); return i < 0 ? null : [world[i][12], world[i][13], world[i][14]]; };
  const child = { thigh: "calf", calf: "foot", spine_01: "spine_02", spine_02: "spine_03", spine_03: "neck_01", upperarm: "lowerarm", lowerarm: "hand", foot: "ball" };
  const axis = (i, p) => {
    const m = L.bone[i].match(/^(.+?)(_[lr])?$/); let A = at(L.bone[i]); if (!A || !m) return null; if (L.bone[i] === "pelvis") return [0 + A[0], p[1], A[2]];
    const c = child[m[1].replace(/_twist_0\d|_roll/, "")], B = c && at(c + (m[2] || "")); if (!B) return A;
    if (/_twist|_roll/.test(L.bone[i])) A = at(m[1].replace(/_twist_0\d|_roll/, "") + (m[2] || "")) || A;
    const d = sub(B, A), t = Math.max(0, Math.min(1, dot(sub(p, A), d) / (dot(d, d) || 1))); return [A[0] + d[0] * t, A[1] + d[1] * t, A[2] + d[2] * t];
  };
  const nb = new Map(); for (let t = 0; t < h.I.length; t += 3) for (let q = 0; q < 3; q++) { const a = L.rep[h.I[t + q]], c = L.rep[h.I[t + (q + 1) % 3]]; (nb.get(a) || nb.set(a, new Set()).get(a)).add(c); (nb.get(c) || nb.set(c, new Set()).get(c)).add(a); }
  const P0 = h.P.slice(); let best = null;
  const sizes = new Map(); for (let i = 0; i < h.nv; i++) if (L.rep[i] === i) sizes.set(L.comp[i], (sizes.get(L.comp[i]) || 0) + 1);
  const ramp = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
  const hipY = at("thigh_l")[1], kneeY = at("calf_l")[1], mid = at("pelvis");
  for (const [clear, squeeze, full] of [[0.008, 0.8, 0.01], [0.014, 0.7, 0.018], [0.02, 0.6, 0.026], [0.028, 0.55, 0.034], [0.036, 0.5, 0.04]]) {
    const fuller = Math.min(full, FULL);
    // f = how far towards the bone axis (0 none, 1 onto it): enough for `clear` under a close layer, `squeeze` of the radius inside a skirt
    let f = new Float32Array(h.nv); const ax = new Array(h.nv);
    for (let i = 0; i < h.nv; i++) {
      if (L.rep[i] !== i || L.gap[i] === Infinity || !free[i]) continue; const p = [P0[i * 3], P0[i * 3 + 1], P0[i * 3 + 2]], a = axis(i, p); if (!a) continue; ax[i] = a; const r = Math.hypot(...sub(p, a)) || 1;
      f[i] = L.gap[i] > 0.05 ? 1 - squeeze : Math.min(0.5, Math.max(0, clear - L.gap[i]) / r);
    }
    for (let k = 0; k < 3; k++) { const g = f.slice(); for (const [i, s] of nb) if (ax[i]) { let m = 0; for (const j of s) m += f[j]; g[i] = Math.min(f[i], 0.4 * f[i] + 0.6 * m / s.size + 1e-9); if (k === 0) g[i] = f[i]; } f = g; }
    h.P = P0.slice(); for (let i = 0; i < h.nv; i++) { const r = L.rep[i]; if (!ax[r] || !f[r]) continue; for (let q = 0; q < 3; q++) h.P[i * 3 + q] = P0[i * 3 + q] + (ax[r][q] - P0[i * 3 + q]) * f[r]; }
    // a scrap of a dozen vertices goes only 2 cm, or it ends up hanging free inside the skirt (Liora's two at the hips)
    for (let i = 0; i < h.nv; i++) if ((sizes.get(L.comp[i]) || 0) <= 12) { const d = [0, 1, 2].map((q) => h.P[i * 3 + q] - P0[i * 3 + q]), l = Math.hypot(...d); if (l > 0.02) for (let q = 0; q < 3; q++) h.P[i * 3 + q] = P0[i * 3 + q] + d[q] * 0.02 / l; }
    // the skirt itself hangs a little fuller round the thighs, back to its own line at the waistband and at the hem
    if (L.skirts.size) for (let i = 0; i < h.nv; i++) {
      if (!L.skirts.has(L.comp[i])) continue; const y = P0[i * 3 + 1], w = fuller * ramp(hipY + 0.08, hipY - 0.03, y) * ramp(0, kneeY + 0.15, y); if (!w) continue;
      const dx = P0[i * 3] - mid[0], dz = P0[i * 3 + 2] - mid[2], r = Math.hypot(dx, dz) || 1; h.P[i * 3] += dx / r * w; h.P[i * 3 + 2] += dz / r * w;
    }
    const s = shown(h, L, fr); if (!best || s.mean < best.mean * 0.93) best = { ...s, P: h.P, clear, squeeze, fuller };
    if (s.mean < 1) break;
  }
  h.P = P0;
  console.log(`${id}: covered layer shown mean ${b.mean.toFixed(1)} -> ${best.mean.toFixed(1)} px, worst ${b.worst} -> ${best.worst} (${best.at}); clearance ${best.clear * 1000} mm, ${L.skirts.size ? `skirt ${best.fuller * 1000} mm fuller, legs in it ${best.squeeze}` : "no skirt"}`);
  if (best.mean > b.mean * 0.8) { console.log(`${id}: no real gain, file untouched`); continue; }
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(file);
  const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0], A = prim.getAttribute("POSITION");
  if (A.getCount() !== h.nv) throw new Error(`${id}: vertex count ${A.getCount()} != ${h.nv}`);
  const e = [0, 0, 0]; let moved = 0; for (let i = 0; i < h.nv; i++) { A.getElement(i, e); if (Math.abs(best.P[i * 3] - P0[i * 3]) + Math.abs(best.P[i * 3 + 1] - P0[i * 3 + 1]) + Math.abs(best.P[i * 3 + 2] - P0[i * 3 + 2]) > 1e-6) { moved++; A.setElement(i, [best.P[i * 3], best.P[i * 3 + 1], best.P[i * 3 + 2]]); } }
  fs.mkdirSync(OUT, { recursive: true }); await io.write(path.join(OUT, `SB_Hero_${id}_HD.glb`), doc); console.log(`${id}: moved ${moved} of ${h.nv} vertices`);
}
