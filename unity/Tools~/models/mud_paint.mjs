// Dried mud flecks on a hero's bare skin, painted into the albedo from 3D noise in the bind pose (no seams at UV borders).
//   node mud_paint.mjs HERO.glb ALBEDO.jpg OUT.jpg SPEC.json
// SPEC: { "colour": [r,g,b], "hue": [0,40], "minSat": 0.2, "areas": [ { "box": [x0,x1,y0,y1,z0,z1], "bones": "spine,hand",
//         "cover": 0.2, "size": 0.05, "strength": 0.6 } ] }   metres; cover = share of the area, fading to its edges;
// size = fleck size; only texels whose colour is in the hue range are painted (skin, not cloth or wraps).
import fs from "node:fs";
import jpeg from "jpeg-js";
import { loadAll } from "./solid_check.mjs";
const [glb, alb, out, specF] = process.argv.slice(2), spec = JSON.parse(fs.readFileSync(specF, "utf8")), h = loadAll(glb);
const im = jpeg.decode(fs.readFileSync(alb), { useTArray: true, maxMemoryUsageInMB: 2048 }), W = im.width, H = im.height;
const hash = (x, y, z) => { let n = Math.imul(x, 374761393) ^ Math.imul(y, 668265263) ^ Math.imul(z, 2147483647); n = Math.imul(n ^ (n >>> 13), 1274126177); return ((n ^ (n >>> 16)) >>> 0) / 4294967295; };
const sm = (t) => t * t * (3 - 2 * t), mix = (a, b, t) => a + (b - a) * t;
const noise = (p) => { const i = p.map(Math.floor), f = p.map((v, k) => sm(v - i[k])); const c = (a, b, d) => hash(i[0] + a, i[1] + b, i[2] + d);
  return mix(mix(mix(c(0, 0, 0), c(1, 0, 0), f[0]), mix(c(0, 1, 0), c(1, 1, 0), f[0]), f[1]), mix(mix(c(0, 0, 1), c(1, 0, 1), f[0]), mix(c(0, 1, 1), c(1, 1, 1), f[0]), f[1]), f[2]); };
const fbm = (p) => (noise(p) * 0.55 + noise(p.map((v) => v * 2.1 + 7)) * 0.3 + noise(p.map((v) => v * 4.7 + 3)) * 0.15);
const name = (v) => { let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k; return h.names[h.joints[h.J[v * 4 + b]]]; };
const done = new Uint8Array(W * H); let n = 0;
const areas = spec.areas.map((a) => ({ ...a, re: new RegExp("^(" + a.bones.split(",").join("|") + ")") }));
for (let t = 0; t < h.I.length; t += 3) {
  const v = [h.I[t], h.I[t + 1], h.I[t + 2]], nm = name(v[0]), A = areas.filter((a) => a.re.test(nm)); if (!A.length) continue;
  const u = v.map((i) => [h.UV[i * 2] * W, h.UV[i * 2 + 1] * H]); if (u.some((q) => q[0] > W * 0.667)) continue;
  const det = (u[1][0] - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (u[1][1] - u[0][1]); if (!det) continue;
  for (let y = Math.floor(Math.min(...u.map((q) => q[1]))) - 1; y <= Math.max(...u.map((q) => q[1])) + 1; y++) for (let x = Math.floor(Math.min(...u.map((q) => q[0]))) - 1; x <= Math.max(...u.map((q) => q[0])) + 1; x++) {
    if (x < 0 || y < 0 || x >= W || y >= H || done[y * W + x]) continue;
    const b1 = ((x + 0.5 - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (y + 0.5 - u[0][1])) / det, b2 = ((u[1][0] - u[0][0]) * (y + 0.5 - u[0][1]) - (x + 0.5 - u[0][0]) * (u[1][1] - u[0][1])) / det;
    const e = 0.08; if (b1 < -e || b2 < -e || b1 + b2 > 1 + e) continue;
    const p = [0, 1, 2].map((k) => h.P[v[0] * 3 + k] * (1 - b1 - b2) + h.P[v[1] * 3 + k] * b1 + h.P[v[2] * 3 + k] * b2); let m = 0;
    for (const a of A) { const q = a.box; let edge = 1; for (let k = 0; k < 3; k++) edge = Math.min(edge, (p[k] - q[k * 2]) / (a.fade || 0.08), (q[k * 2 + 1] - p[k]) / (a.fade || 0.08)); if (edge <= 0) continue;
      const th = 0.5 + (0.5 - a.cover) * 0.55, f = fbm(p.map((c) => c / a.size + 11)); m = Math.max(m, Math.max(0, Math.min(1, (f - th - (1 - Math.min(1, edge)) * 0.15) / 0.07)) * a.strength * (0.75 + 0.5 * noise(p.map((c) => c / 0.006)))); }
    if (m <= 0) continue;
    const i = (y * W + x) * 4, [r, g, b] = [im.data[i], im.data[i + 1], im.data[i + 2]], mx = Math.max(r, g, b), mn = Math.min(r, g, b), sat = mx ? (mx - mn) / mx : 0;
    const hue = mx === mn ? 0 : mx === r ? (60 * (g - b) / (mx - mn) + 360) % 360 : mx === g ? 120 + 60 * (b - r) / (mx - mn) : 240 + 60 * (r - g) / (mx - mn);
    if (sat < (spec.minSat ?? 0.2) || !((hue >= spec.hue[0] && hue <= spec.hue[1]) || hue - 360 >= spec.hue[0])) continue;
    done[y * W + x] = 1; n++; const k = Math.min(0.85, m), sh = 0.6 + 0.4 * mx / 255; [0, 1, 2].forEach((c) => { im.data[i + c] = Math.round(im.data[i + c] * (1 - k) + spec.colour[c] * sh * k); });
  }
}
fs.writeFileSync(out, jpeg.encode(im, 92).data); console.log(`mud_paint: ${n} texels (${(n / W / H * 100).toFixed(2)} % of the atlas)`);
