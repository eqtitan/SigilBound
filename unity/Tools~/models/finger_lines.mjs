// Draw finger lines on a generated closed fist (an image-to-3D fist is often a smooth mitt). Free, in texture space:
// every texel's bind-pose point is known, so the lines run round the fist in 3D and cross texture seams cleanly.
//   node finger_lines.mjs HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg --x 0.775 [--under 0.755] [--umax 0.667] [--width 0.0022] [--dark 0.42]
// For a T-pose fist: the fingers are stacked along z (front to back). --x: where the fingers start on the back of the hand
// (|x| in metres), --under: on the palm side; --umax: atlas share that holds the body (accessories beside it are left alone).
import fs from "node:fs";
import jpeg from "jpeg-js";
import { loadAll } from "./solid_check.mjs";
const a = process.argv.slice(2), opt = (k, d) => { const i = a.indexOf(k); return i >= 0 ? +a[i + 1] : d; };
const X = opt("--x", 0.775), UN = opt("--under", X - 0.02), UMAX = opt("--umax", 1), WID = opt("--width", 0.0022), DARK = opt("--dark", 0.42);
const h = loadAll(a[0]), im = jpeg.decode(fs.readFileSync(a[1]), { useTArray: true, maxMemoryUsageInMB: 1024 }), { width: W, height: H, data: D } = im;
const { P, UV, I } = h, sm = (t) => { t = Math.max(0, Math.min(1, t)); return t * t * (3 - 2 * t); };
const handW = (v) => { let s = 0; for (let k = 0; k < 4; k++) if (/^hand_|^(thumb|index|middle|ring|pinky)/.test(h.names[h.joints[h.J[v * 4 + k]]])) s += h.W[v * 4 + k]; return s; };
const on = (v) => UV[v * 2] < UMAX && Math.abs(P[v * 3]) > UN - 0.03 && handW(v) > 0.3;
const box = { 1: [9, -9, 9, -9], "-1": [9, -9, 9, -9] };
for (let v = 0; v < h.nv; v++) if (on(v) && Math.abs(P[v * 3]) > X) { const b = box[Math.sign(P[v * 3])]; b[0] = Math.min(b[0], P[v * 3 + 2]); b[1] = Math.max(b[1], P[v * 3 + 2]); b[2] = Math.min(b[2], P[v * 3 + 1]); b[3] = Math.max(b[3], P[v * 3 + 1]); }
const F = new Float32Array(W * H).fill(1); let n = 0;
for (let f = 0; f < I.length; f += 3) {
  const t = [I[f], I[f + 1], I[f + 2]]; if (!t.every(on)) continue;
  const u = t.map((v) => [UV[v * 2] * W, UV[v * 2 + 1] * H]), d = (u[1][0] - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (u[1][1] - u[0][1]); if (!d) continue;
  for (let y = Math.floor(Math.min(...u.map((q) => q[1]))) - 1; y <= Math.max(...u.map((q) => q[1])) + 1; y++) for (let x = Math.floor(Math.min(...u.map((q) => q[0]))) - 1; x <= Math.max(...u.map((q) => q[0])) + 1; x++) {
    if (x < 0 || y < 0 || x >= W || y >= H) continue;
    const px = x + .5 - u[0][0], py = y + .5 - u[0][1], b = (px * (u[2][1] - u[0][1]) - py * (u[2][0] - u[0][0])) / d, c = (py * (u[1][0] - u[0][0]) - px * (u[1][1] - u[0][1])) / d, o = 1 - b - c;
    const e = 1.2 / Math.sqrt(Math.abs(d)); if (b < -e || c < -e || o < -e) continue;                                 // one texel of gutter too
    const p = [0, 1, 2].map((k) => o * P[t[0] * 3 + k] + b * P[t[1] * 3 + k] + c * P[t[2] * 3 + k]), q = box[Math.sign(p[0])], ax = Math.abs(p[0]);
    const up = sm((p[1] - q[2]) / (q[3] - q[2])), from = UN + (X - UN) * up, on1 = sm((ax - from) / 0.012); if (!on1) continue;
    const w = (q[1] - q[0]) / 4, z = (p[2] - q[0]) / w, k = Math.min(3, Math.max(1, Math.round(z))), dz = (z - k) * w;
    const line = Math.exp(-dz * dz / (2 * WID * WID)), round = 0.06 * (1 - Math.cos((z - Math.floor(z)) * 2 * Math.PI)) / 2;   // a little light on each finger
    F[y * W + x] = 1 + on1 * (round - DARK * line); n++;
  }
}
for (let i = 0; i < W * H; i++) if (F[i] !== 1) { const s = F[i]; D[i * 4] = Math.min(255, D[i * 4] * (s < 1 ? 1 - (1 - s) * .8 : s)); D[i * 4 + 1] = Math.min(255, D[i * 4 + 1] * s); D[i * 4 + 2] = Math.min(255, D[i * 4 + 2] * s); }
fs.writeFileSync(a[2], jpeg.encode(im, 95).data); console.log(`finger lines: ${n} texels, fist z ${box[-1].slice(0, 2).map((x) => x.toFixed(3))} / ${box[1].slice(0, 2).map((x) => x.toFixed(3))}`);
