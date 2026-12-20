// Finishing a built hero's worn parts on the finished GLB (float positions, one primitive), without touching joints or chains:
//   --shield DEG[,FRAC[,OUT]]  the left-arm shield is laid AGAINST the forearm: its face turns DEG degrees from straight out of the back
//                  of the arm toward the hero's front, its middle sits FRAC of the way elbow -> wrist, OUT metres off the arm.
//                  (Stormbearer's stood on its rim on top of the forearm: from most sides it floated beside him.)
//                  The shield's RIM plane is the reference (its grip loop sinks into the arm). --straps W adds two leather bands,
//                  W metres wide, that go round the forearm and end inside the shield's dish (empty straps read as a floating shield)
//   --cape-roll R  a rolled collar of the cape's own cloth, radius R, along the cape's cut top edge, with a gold clasp at each end
//   --cape-up Y,W[,GAP]  the cape's top edge is carried up to Y metres over the middle W metres either side and laid on the armour's
//                  back surface (GAP off it); only cape vertices above 1.3 m move, so chains and joints stay as they are
//   --cape-corner D  both top corners of the cape D metres further back, so a swinging upper arm stays under it (cape_poke.mjs measures it)
//   --hair X,K,D   head vertices further out than X metres are drawn in to K of their overhang and down D of it (a stiff side tuft)
//   --hips Y       body vertices below Y metres lose any share of the arm bones (a hip plate tugged outward by a lifted spear)
//   --lift JSON    texture: [{"bones":["clavicle_l"],"box":[x0,x1,y0,y1,z0,z1],"below":LUM,"to":[r,g,b]}]: texels darker than LUM take the colour
//   node wear_fix.mjs IN.glb IN_albedo.jpg OUT.glb OUT_albedo.jpg [options]
import fs from "node:fs";
import jpeg from "jpeg-js";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
const a = process.argv.slice(2), opt = (k) => { const i = a.indexOf(k); return i >= 0 ? a[i + 1] : null; }, nums = (s) => s.split(",").map(Number);
const h = loadAll(a[0]), world = skin(h, null, 0).world, jp = (n) => { const m = world[h.names.indexOf(n)]; return [m[12], m[13], m[14]]; };
const im = jpeg.decode(fs.readFileSync(a[1]), { useTArray: true, maxMemoryUsageInMB: 1024 }), { width: W, height: H, data: D } = im;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(a[0]);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const PA = prim.getAttribute("POSITION"), NA = prim.getAttribute("NORMAL"); if (PA.getCount() !== h.nv) throw new Error("several primitives: run before the mesh is split");
const dot = (p, q) => p[0] * q[0] + p[1] * q[1] + p[2] * q[2], add = (p, q, k = 1) => [p[0] + q[0] * k, p[1] + q[1] * k, p[2] + q[2] * k], sub = (p, q) => add(p, q, -1);
const unit = (p) => { const l = Math.hypot(...p) || 1; return p.map((x) => x / l); }, cross = (p, q) => [p[1] * q[2] - p[2] * q[1], p[2] * q[0] - p[0] * q[2], p[0] * q[1] - p[1] * q[0]];
const at = (v) => [h.P[v * 3], h.P[v * 3 + 1], h.P[v * 3 + 2]], uv = (v) => [h.UV[v * 2], h.UV[v * 2 + 1]], ACC = 0.667;
const top = (v) => { let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k; return h.names[h.joints[h.J[v * 4 + b]]]; };
const T = Array.from({ length: h.nv }, (_, v) => top(v)), med = (x) => x.sort((p, q) => p - q)[x.length >> 1], e = [0, 0, 0];
const add2 = { P: [], N: [], UV: [], src: [], I: [] };   // new vertices and triangles, appended at the end
const tri = (p, q, r) => { const b = h.nv, f = cross(sub(add2.P[q - b], add2.P[p - b]), sub(add2.P[r - b], add2.P[p - b])); dot(f, add2.N[p - b]) >= 0 ? add2.I.push(p, q, r) : add2.I.push(p, r, q); };
// a square of the atlas no triangle uses, painted for a new part: pen(u, v) gives the colour for u, v in -1..1. Returns (u, v) -> atlas UV
const used = new Uint8Array(W * H); for (let f = 0; f < h.I.length; f += 3) { const t = [0, 1, 2].map((k) => uv(h.I[f + k])), x = t.map((q) => q[0] * W), y = t.map((q) => q[1] * H);
  for (let b = Math.max(0, Math.floor(Math.min(...y))); b <= Math.min(H - 1, Math.max(...y)); b++) used.fill(1, b * W + Math.max(0, Math.floor(Math.min(...x))), b * W + Math.min(W - 1, Math.floor(Math.max(...x))) + 1); }
const patch = (n, pen) => { const m = n + 16; for (let y = H - m; y >= 0; y -= 8) for (let x = W - m; x >= 0; x -= 8) { let free = true; for (let b = y; b < y + m && free; b++) for (let c = x; c < x + m; c++) if (used[b * W + c]) { free = false; break; } if (!free) continue;
  for (let b = y; b < y + m; b++) for (let c = x; c < x + m; c++) { const i = b * W + c, q = (v) => Math.max(-1, Math.min(1, (v - 7.5) / (n - 1) * 2 - 1)), col = pen(q(c - x), q(b - y)); used[i] = 1; for (let k = 0; k < 3; k++) D[i * 4 + k] = col[k]; }
  return (u, v) => [(x + 8 + (u + 1) / 2 * (n - 1) + 0.5) / W, (y + 8 + (v + 1) / 2 * (n - 1) + 0.5) / H]; } throw new Error("no free square on the atlas"); };
const noise = (u, v) => { const t = Math.sin(u * 91.7 + v * 47.3) * 43758.5; return t - Math.floor(t); };
const lum = (i) => 0.3 * D[i * 4] + 0.59 * D[i * 4 + 1] + 0.11 * D[i * 4 + 2], texel = (p) => Math.min(H - 1, Math.floor(p[1] * H)) * W + Math.min(W - 1, Math.floor(p[0] * W));

if (opt("--shield")) {
  const [deg, frac = 0.6, out = 0.008] = nums(opt("--shield")), S = [], arm = [];
  for (let v = 0; v < h.nv; v++) if (T[v] === "lowerarm_l") (uv(v)[0] > ACC ? S : arm).push(v);
  const E = jp("lowerarm_l"), X = unit(sub(jp("hand_l"), E)), L = Math.hypot(...sub(jp("hand_l"), E)), r = deg * Math.PI / 180;
  let up = [0, 1, 0]; up = unit(sub(up, X.map((x) => x * dot(up, X)))); let fw = cross(X, up); if (fw[2] < 0) fw = fw.map((x) => -x);
  const n = unit(add(up.map((x) => x * Math.cos(r)), fw, Math.sin(r))), side = cross(n, X);
  const mid = [0, 1].map((k) => (Math.min(...S.map((v) => at(v)[k])) + Math.max(...S.map((v) => at(v)[k]))) / 2);
  const rimV = S.filter((v) => Math.hypot(at(v)[0] - mid[0], at(v)[1] - mid[1]) > 0.28).map((v) => at(v)[2]).sort((p, q) => p - q), back = rimV[Math.floor(rimV.length * 0.05)];
  const C = add(E, X, L * frac), near = arm.filter((v) => Math.abs(dot(sub(at(v), C), X)) < 0.09), surf = Math.max(...near.map((v) => dot(sub(at(v), C), n)));
  const O = add(C, n, surf + out), turn = (p) => add(add(X.map((x) => x * p[0]), side, -p[1] * (dot(side, up) < 0 ? 1 : -1)), n, p[2]);
  const flip = dot(cross(turn([1, 0, 0]), turn([0, 1, 0])), n) < 0 ? -1 : 1;   // a rotation, never a mirror
  for (const v of S) { const p = at(v); PA.setElement(v, add(O, turn([flip * (p[0] - mid[0]), p[1] - mid[1], p[2] - back]))); NA.getElement(v, e); NA.setElement(v, unit(turn([flip * e[0], e[1], e[2]]))); }
  if (opt("--straps")) {
    const w = +opt("--straps") / 2, th = 0.006;
    const lv = patch(32, (u, v) => { const e = Math.abs(v), st = e > 0.62 && e < 0.78 && Math.abs(((u + 1) * 4) % 1 - 0.5) < 0.28, k = (e > 0.88 ? 0.62 : 1.06 - 0.2 * e) * (0.92 + 0.16 * noise(u, v)); return st ? [176, 148, 108] : [98 * k, 62 * k, 42 * k]; });   // brown leather, burnished edges, a stitched seam
    for (const off of [-0.06, 0.05]) {
      const B = add(C, X, off), sl = arm.filter((v) => Math.abs(dot(sub(at(v), B), X)) < 0.028).map((v) => { const q = sub(at(v), B); return [dot(q, n), dot(q, side)]; });
      const lo = Math.min(...sl.map((q) => q[0])), hi = Math.max(...sl.map((q) => q[0])), sa = Math.min(...sl.map((q) => q[1])), sb = Math.max(...sl.map((q) => q[1])), c0 = (lo + hi) / 2, c1 = (sa + sb) / 2, path = [], dirs = [];
      const sup = (d) => Math.max(...sl.map((q) => (q[0] - c0) * d[0] + (q[1] - c1) * d[1])), top = surf + out + 0.06;   // inside the dish
      for (let k = 0; k <= 18; k++) { const g = (38 + 284 * k / 18) * Math.PI / 180, d = [Math.cos(g), Math.sin(g)], e1 = 0.02, d1 = [Math.cos(g + e1), Math.sin(g + e1)], r0 = sup(d) + 0.003, r1 = (sup(d1) - sup(d)) / e1;   // the hull's touching point
        path.push([c0 + d[0] * r0 - d[1] * r1, c1 + d[1] * r0 + d[0] * r1]); dirs.push(d); }
      path.unshift([top, path[0][1]]); dirs.unshift([0, 1]); path.push([top, path.at(-1)[1]]); dirs.push([0, -1]);
      const rows = path.map((q, i) => { const d = add(n.map((x) => x * dirs[i][0]), side, dirs[i][1]), c = add(add(B, n, q[0]), side, q[1]), P = (o, t) => add(add(c, d, o), X, t), m = d.map((x) => -x), Xm = X.map((x) => -x);
        return [[P(th, -w), d], [P(th, w), d], [P(0, -w), m], [P(0, w), m], [P(0, w), X], [P(th, w), X], [P(0, -w), Xm], [P(th, -w), Xm]]; });
      const b = h.nv + add2.P.length;
      rows.forEach((R, i) => R.forEach(([p, d], k) => { add2.P.push(p); add2.N.push(d); add2.UV.push(lv(i % 2 ? 1 : -1, k < 4 ? (k % 2 ? 1 : -1) : 0.95)); add2.src.push(S[0]); }));
      for (let i = 0; i + 1 < rows.length; i++) for (let f = 0; f < 8; f += 2) { const p = b + i * 8 + f; tri(p, p + 8, p + 1); tri(p + 8, p + 9, p + 1); }
      for (const i of [0, rows.length - 1]) { const c = h.nv + add2.P.length; for (const k of [0, 1, 2, 3]) { add2.P.push(rows[i][k][0]); add2.N.push(n); add2.UV.push(lv(0, 0)); add2.src.push(S[0]); } tri(c, c + 1, c + 2); tri(c + 1, c + 3, c + 2); }
    }
    console.log(`[wear] straps: leather patch at ${lv(0, 0).map((q) => q.toFixed(3))}`);
  }
  console.log(`[wear] shield: ${S.length} vertices, ${deg} deg to the front, ${(surf * 100).toFixed(1)} cm off the bone, back plane z ${back.toFixed(3)}, mirror ${flip < 0}`);
}
if (opt("--hips")) {
  const y = +opt("--hips"), WA = prim.getAttribute("WEIGHTS_0"), q = [0, 0, 0, 0]; let n = 0;
  for (let v = 0; v < h.nv; v++) { if (uv(v)[0] > ACC || at(v)[1] > y || /arm_|hand_/.test(T[v])) continue; WA.getElement(v, q); let off = 0; const keep = q.map((w, k) => { const arm = /^(upperarm|lowerarm|hand|thumb|index|middle|ring|pinky)_/.test(h.names[h.joints[h.J[v * 4 + k]]]); if (arm) off += w; return arm ? 0 : w; });
    if (off < 1e-4) continue; const t = keep.reduce((x, w) => x + w, 0); WA.setElement(v, keep.map((w) => w / t)); n++; }
  console.log(`[wear] hips: ${n} vertices under ${y} m let go of the arms`);
}
if (opt("--hair")) {
  const [X, K, DR] = nums(opt("--hair")); let n = 0;
  for (let v = 0; v < h.nv; v++) { if (T[v] !== "Head" || uv(v)[0] > ACC) continue; const p = at(v), o = Math.abs(p[0]) - X; if (o <= 0) continue; const w = Math.min(1, o / 0.03), q = o * (1 - w * (1 - K)); PA.setElement(v, [Math.sign(p[0]) * (X + q), p[1] - o * DR * w, p[2]]); n++; }
  console.log(`[wear] hair: ${n} vertices drawn in`);
}
if (opt("--cape-up")) {
  const [top1, wide, gap = 0.012] = nums(opt("--cape-up")), cape = [], Y0 = 1.3, G = 0.005, nx = 121, ny = 81, gx = (i) => (i - 60) * G, gy = (j) => Y0 - 0.05 + j * G;
  for (let v = 0; v < h.nv; v++) if (uv(v)[0] > ACC && /^(spine_03|clavicle_[lr]|sb_2\d_\d)$/.test(T[v]) && at(v)[1] > Y0) cape.push(v);
  let Z = new Float64Array(nx * ny).fill(9);                 // the body's back as a height field: the rearmost z over a 5 mm grid (no hair)
  for (let f = 0; f < h.I.length; f += 3) { const t = [h.I[f], h.I[f + 1], h.I[f + 2]]; if (t.some((v) => uv(v)[0] > ACC || T[v] === "Head" || /lowerarm_|hand_/.test(T[v]))) continue; const p = t.map(at), d = (p[1][0] - p[0][0]) * (p[2][1] - p[0][1]) - (p[2][0] - p[0][0]) * (p[1][1] - p[0][1]); if (Math.abs(d) < 1e-9) continue;
    const r = (k) => [Math.min(...p.map((q) => q[k])), Math.max(...p.map((q) => q[k]))], [x0, x1] = r(0), [y0, y1] = r(1);
    for (let j = Math.max(0, Math.ceil((y0 - gy(0)) / G)); j < ny && gy(j) <= y1; j++) for (let i = Math.max(0, Math.ceil(x0 / G) + 60); i < nx && gx(i) <= x1; i++) { const qx = gx(i) - p[0][0], qy = gy(j) - p[0][1], b = (qx * (p[2][1] - p[0][1]) - qy * (p[2][0] - p[0][0])) / d, c = (qy * (p[1][0] - p[0][0]) - qx * (p[1][1] - p[0][1])) / d; if (b < 0 || c < 0 || b + c > 1) continue; const z = p[0][2] + b * (p[1][2] - p[0][2]) + c * (p[2][2] - p[0][2]); if (z < Z[j * nx + i]) Z[j * nx + i] = z; } }
  const near = (F, n) => F.map((z, q) => { const j = (q / nx) | 0, i = q % nx; let m = 9; for (let b = -n; b <= n; b++) for (let c = -n; c <= n; c++) { const J = j + b, I = i + c; if (J >= 0 && J < ny && I >= 0 && I < nx) m = Math.min(m, F[J * nx + I]); } return m; });   // cloth bridges the dips
  const mean = (F, n) => F.map((z, q) => { const j = (q / nx) | 0, i = q % nx; let m = 0, k = 0; for (let b = -n; b <= n; b++) for (let c = -n; c <= n; c++) { const J = j + b, I = i + c; if (J >= 0 && J < ny && I >= 0 && I < nx && F[J * nx + I] < 5) { m += F[J * nx + I]; k++; } } return k ? m / k : 9; });
  Z = mean(near(Z, 4), 3); const back = (x, y) => Z[Math.max(0, Math.min(ny - 1, Math.round((y - gy(0)) / G))) * nx + Math.max(0, Math.min(nx - 1, Math.round(x / G) + 60))];
  const ss = (x, a, b) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }, ye = Math.max(...cape.map((v) => at(v)[1])), mid = (x) => { const q = cape.filter((v) => Math.abs(at(v)[0] - x) < 0.025 && at(v)[1] > ye - 0.05).map((v) => at(v)[2]); return q.length ? med(q) : 0; }, M = new Map();
  for (const v of cape) { const p = at(v), k = Math.round(p[0] / 0.02); if (!M.has(k)) M.set(k, mid(k * 0.02)); }
  let up = 0; for (const v of cape) { const p = at(v), t = ss(p[1], Y0, ye), y = p[1] + (top1 - ye) * t * (1 - ss(Math.abs(p[0]), wide, wide + 0.12)), b = back(p[0], y), m0 = M.get(Math.round(p[0] / 0.02)), on = Math.min(b < 5 ? b - gap : m0, -0.06), side = ss(Math.abs(p[0]), wide, wide + 0.06), tz = on + (Math.min(on, m0) - on) * side, z = p[2] + (tz - M.get(Math.round(p[0] / 0.02))) * ss(p[1], Y0 + 0.05, ye - 0.02);
    PA.setElement(v, [p[0], y, z]); h.P[v * 3 + 1] = y; h.P[v * 3 + 2] = z; up++; }
  console.log(`[wear] cape-up: ${up} vertices, top edge ${ye.toFixed(3)} -> ${top1} m over ${(wide * 200).toFixed(0)} cm; nothing under ${Y0} m moved`);
}
if (opt("--cape-corner")) {
  const D = +opt("--cape-corner"), ss = (x, a, b) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }; let n = 0;
  for (let v = 0; v < h.nv; v++) { if (!(uv(v)[0] > ACC && /^(spine_03|clavicle_[lr]|sb_2\d_\d)$/.test(T[v]))) continue; const p = at(v), k = ss(Math.abs(p[0]), 0.1, 0.19) * ss(p[1], 0.95, 1.2); if (!k) continue; PA.setElement(v, [p[0], p[1], p[2] - D * k]); h.P[v * 3 + 2] = p[2] - D * k; n++; }
  console.log(`[wear] cape-corner: ${n} vertices, both top corners ${(D * 100).toFixed(1)} cm further off the back (check: cape_poke.mjs)`);
}
if (opt("--cape-roll")) {
  const R = +opt("--cape-roll"), cape = []; for (let v = 0; v < h.nv; v++) if (uv(v)[0] > ACC && /^(spine_03|clavicle_[lr]|sb_2\d_\d)$/.test(T[v])) cape.push(v);
  const x1 = Math.max(...cape.filter((v) => at(v)[1] > 1.3).map((v) => at(v)[0])) - 0.012, n = 28, m = 10, base = h.nv, t0 = add2.P.length;
  const edge = (x) => { let b = -1, s = 9; for (const v of cape) { const p = at(v), d = Math.abs(p[0] - x) * 4 - p[1]; if (d < s) { s = d; b = v; } } return b; };
  const C = [], src = []; for (let i = 0; i <= n; i++) { const x = -x1 + 2 * x1 * i / n, v = edge(x); src.push(v); C.push([x, at(v)[1], at(v)[2]]); }
  for (let it = 0; it < 3; it++) for (let i = 1; i < n; i++) for (const k of [1, 2]) C[i][k] = (C[i - 1][k] + 2 * C[i][k] + C[i + 1][k]) / 4;
  const us = cape.map((v) => uv(v)), u0 = Math.min(...us.map((q) => q[0])), u1 = Math.max(...us.map((q) => q[0])), v0 = Math.min(...us.map((q) => q[1])), v1 = Math.max(...us.map((q) => q[1]));
  for (let i = 0; i <= n; i++) {
    const t = unit(sub(C[Math.min(n, i + 1)], C[Math.max(0, i - 1)])), up = unit(sub([0, 1, 0], t.map((q) => q * t[1]))), bk = cross(t, up), end = Math.min(i, n - i) / 3, r0 = R * (0.72 + 0.28 * Math.min(1, end)) * (1 + 0.10 * Math.sin(i * 2.1) + 0.06 * Math.sin(i * 4.7));
    for (let k = 0; k <= m; k++) { const g = 2 * Math.PI * k / m, r = r0 * (1 + 0.09 * Math.sin(3 * g + i * 0.35)), d = add(up.map((q) => q * Math.cos(g)), bk, Math.sin(g));   // a slow twist: gathered cloth
      add2.P.push(add(add(C[i], [0, -0.35 * R, 0]), d, r)); add2.N.push(d); add2.UV.push([u0 + (u1 - u0) * (0.08 + 0.84 * k / m), v0 + (v1 - v0) * (0.25 + 0.3 * i / n)]); add2.src.push(src[i]); }
  }
  const id = (i, k) => base + t0 + i * (m + 1) + k;
  for (let i = 0; i < n; i++) for (let k = 0; k < m; k++) { tri(id(i, k), id(i + 1, k), id(i, k + 1)); tri(id(i + 1, k), id(i + 1, k + 1), id(i, k + 1)); }
  for (const i of [0, n]) { const c = base + add2.P.length, t = [i ? 1 : -1, 0, 0]; add2.P.push(add(C[i], [0, -0.35 * R, 0])); add2.N.push(t); add2.UV.push(add2.UV[id(i, 0) - base]); add2.src.push(src[i]);
    for (let k = 0; k <= m; k++) { add2.P.push(add2.P[id(i, k) - base]); add2.N.push(t); add2.UV.push(add2.UV[id(i, k) - base]); add2.src.push(src[i]); } for (let k = 0; k < m; k++) tri(c, c + 1 + k, c + 2 + k); }
  const gb = patch(40, (u, v) => { const q = Math.hypot(u, v), g = Math.atan2(v, u), lit = 0.5 - 0.5 * (u * 0.5 + v) / Math.max(q, 0.3);
    const k = q > 0.9 ? 0.72 : q > 0.72 ? 1.08 : q > 0.5 ? 0.42 + 0.3 * (Math.sin(g * 5 + q * 9) > 0.2 ? 1 : 0) : 0.8 + 0.45 * (1 - q / 0.5); return [206, 158, 62].map((c) => Math.min(250, c * k * (0.82 + 0.36 * lit))); });   // gold: rim, a dark groove with a swirl like his shield's, boss
  for (const i of [0, n]) {       // a domed clasp over each end: rim, bevel, boss
    const s = i ? 1 : -1, nr = unit([s * 0.55, 0.35, -0.75]), ax = unit(cross([0, 1, 0], nr)), ay = cross(nr, ax), c = add(add(C[i], [0, -0.35 * R, 0]), nr, R * 0.95), b = h.nv + add2.P.length, RR = R * 1.25, gp = (d, q) => gb(dot(d, ax) * q, dot(d, ay) * q);
    const rings = [[0, -0.6], [1, -0.6], [1, -0.6], [1, 0.1], [0.9, 0.3], [0.74, 0.3], [0.66, 0.12], [0.5, 0.12], [0.42, 0.4], [0.22, 0.58], [0, 0.62]], tilt = [0, 0, 1, 0.9, 0.5, -0.7, -0.5, 0.5, 0.9, 0.5, 0];   // raised rim, groove, boss
    rings.forEach(([q, z], j) => { for (let k = 0; k <= 14; k++) { const g = 2 * Math.PI * k / 14, d = add(ax.map((x) => x * Math.cos(g)), ay, Math.sin(g)); add2.P.push(add(add(c, d, RR * q), nr, RR * z)); add2.N.push(j < 2 ? nr.map((x) => -x) : unit(add(nr, d, tilt[j]))); add2.UV.push(gp(d, q)); add2.src.push(src[i]); } });
    for (let j = 0; j < rings.length - 1; j++) for (let k = 0; k < 14; k++) { const p = b + j * 15 + k; if (j === 1) continue; tri(p + 15, p, p + 16); if (j === 0) continue; tri(p, p + 16, p + 1); }   // the first ring closes the back
  }
  console.log(`[wear] cape roll: ${add2.P.length} vertices, ${add2.I.length / 3} triangles, half width ${x1.toFixed(3)} m, gold patch at ${gb(0, 0).map((q) => q.toFixed(3))}`);
}
if (add2.P.length) {
  const grow = (acc, rows) => { const s = acc.getElementSize(), o = acc.getArray(), z = new o.constructor(o.length + rows.length * s); z.set(o); rows.forEach((r, i) => { for (let k = 0; k < s; k++) z[o.length + i * s + k] = r ? r[k] : 0; }); acc.setArray(z); };
  const row = (acc) => add2.src.map((v) => { const s = acc.getElementSize(), o = acc.getArray(); return Array.from(o.slice(v * s, v * s + s)); });
  for (const s of prim.listSemantics()) { const A = prim.getAttribute(s); grow(A, s === "POSITION" ? add2.P : s === "NORMAL" ? add2.N.map((q) => A.getNormalized() ? q.map((x) => Math.round(x * 32767)) : q) : s === "TEXCOORD_0" ? add2.UV.map((q) => A.getNormalized() ? q.map((x) => Math.round(x * 65535)) : q) : row(A)); }
  for (const t of prim.listTargets()) for (const s of t.listSemantics()) grow(t.getAttribute(s), add2.P.map(() => null));
  const I = prim.getIndices(), o = I.getArray(), z = new Uint32Array(o.length + add2.I.length); z.set(o); z.set(add2.I, o.length); I.setArray(z);
}
for (const L of opt("--lift") ? JSON.parse(opt("--lift")) : []) {
  let n = 0; const done = new Uint8Array(W * H), inb = (p) => [0, 1, 2].every((k) => p[k] >= L.box[k * 2] && p[k] <= L.box[k * 2 + 1]);
  for (let f = 0; f < h.I.length; f += 3) { const t = [h.I[f], h.I[f + 1], h.I[f + 2]]; if (!t.some((v) => L.bones.includes(T[v])) || !t.every((v) => uv(v)[0] < ACC && inb(at(v)))) continue;
    const u = t.map((v) => [uv(v)[0] * W, uv(v)[1] * H]), d = (u[1][0] - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (u[1][1] - u[0][1]); if (!d) continue; const g = 1.3 / Math.sqrt(Math.abs(d));
    for (let y = Math.max(0, Math.floor(Math.min(...u.map((q) => q[1]))) - 1); y <= Math.min(H - 1, Math.max(...u.map((q) => q[1])) + 1); y++) for (let x = Math.max(0, Math.floor(Math.min(...u.map((q) => q[0]))) - 1); x <= Math.min(W - 1, Math.max(...u.map((q) => q[0])) + 1); x++) {
      const px = x + .5 - u[0][0], py = y + .5 - u[0][1], b = (px * (u[2][1] - u[0][1]) - py * (u[2][0] - u[0][0])) / d, c = (py * (u[1][0] - u[0][0]) - px * (u[1][1] - u[0][1])) / d; if (b < -g || c < -g || b + c > 1 + g) continue;
      const i = y * W + x; if (done[i]) continue; done[i] = 1; const l = lum(i), w = Math.max(0, Math.min(1, (L.below - l) / (L.below * 0.35))); if (!w) continue; const s = 0.8 + 0.4 * l / L.below;
      for (let k = 0; k < 3; k++) D[i * 4 + k] = D[i * 4 + k] * (1 - w) + L.to[k] * s * w; n++; } }
  console.log(`[wear] lift ${L.bones}: ${n} texels`);
}
await io.write(a[2], doc); fs.writeFileSync(a[3], jpeg.encode(im, 82).data);
