// How far does the arm or shoulder armour come through the fixed top of a cape? For every clip (20 frames) both are put in the chest's
// (spine_03) frame, the cape's top strip becomes a height field there, and the deepest body point BEHIND it is reported, with its place.
// Springs are not simulated: only the strip above MINY metres is judged, which the game holds to the chest (lesson L259; read only).
//   node cape_poke.mjs HERO.glb MINY CLIP [CLIP ...]      cape = accessory atlas half (u > 0.667) on spine_03, clavicles and sb_2x chains
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
const [file, miny, ...clips] = process.argv.slice(2); if (!clips.length) { console.error("usage: node cape_poke.mjs HERO.glb MINY CLIP [CLIP ...]"); process.exit(2); }
const h = loadAll(file), T = (v) => { let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k; return h.names[h.joints[h.J[v * 4 + b]]]; };
const sp = h.names.indexOf("spine_03"), cape = new Uint8Array(h.nv), body = [];
for (let v = 0; v < h.nv; v++) { const n = T(v), y = h.P[v * 3 + 1]; if (h.UV[v * 2] > 0.667) { if (/^(spine_03|clavicle_[lr]|sb_2\d_\d)$/.test(n) && y > +miny) cape[v] = 1; } else if (/^(upperarm|lowerarm|clavicle)_/.test(n)) body.push(v); }
const bind = skin(h, null, 0).world[sp], ap = (m, p) => [0, 1, 2].map((i) => m[i] * p[0] + m[4 + i] * p[1] + m[8 + i] * p[2] + m[12 + i]);
const inv = (m, p) => { const d = [p[0] - m[12], p[1] - m[13], p[2] - m[14]], s = m[0] ** 2 + m[1] ** 2 + m[2] ** 2; return [0, 1, 2].map((i) => (m[i * 4] * d[0] + m[i * 4 + 1] * d[1] + m[i * 4 + 2] * d[2]) / s); };
const G = 0.005, nx = 161, ny = 121, Y = +miny - 0.02, tris = []; for (let f = 0; f < h.I.length; f += 3) { const t = [h.I[f], h.I[f + 1], h.I[f + 2]]; if (t.every((v) => cape[v])) tris.push(t); }
let worst = 0; for (const c of clips) { let w = [0, 0, 0, 0, ""]; for (let k = 0; k < 20; k++) { const s = skin(h, c, (k + 0.5) / 20), P = (v) => ap(bind, inv(s.world[sp], [s.pos[v * 3], s.pos[v * 3 + 1], s.pos[v * 3 + 2]])), Z = new Float64Array(nx * ny).fill(9);
  for (const t of tris) { const p = t.map(P), d = (p[1][0] - p[0][0]) * (p[2][1] - p[0][1]) - (p[2][0] - p[0][0]) * (p[1][1] - p[0][1]); if (Math.abs(d) < 1e-9) continue; const r = (i) => [Math.min(...p.map((q) => q[i])), Math.max(...p.map((q) => q[i]))], [x0, x1] = r(0), [y0, y1] = r(1);
    for (let j = Math.max(0, Math.ceil((y0 - Y) / G)); j < ny && Y + j * G <= y1; j++) for (let i = Math.max(0, Math.ceil(x0 / G) + 80); i < nx && (i - 80) * G <= x1; i++) { const qx = (i - 80) * G - p[0][0], qy = Y + j * G - p[0][1], b = (qx * (p[2][1] - p[0][1]) - qy * (p[2][0] - p[0][0])) / d, e = (qy * (p[1][0] - p[0][0]) - qx * (p[1][1] - p[0][1])) / d; if (b < 0 || e < 0 || b + e > 1) continue; Z[j * nx + i] = Math.min(Z[j * nx + i], p[0][2] + b * (p[1][2] - p[0][2]) + e * (p[2][2] - p[0][2])); } }
  for (const v of body) { const p = P(v), i = Math.round(p[0] / G) + 80, j = Math.round((p[1] - Y) / G); if (i < 0 || j < 0 || i >= nx || j >= ny) continue; const z = Z[j * nx + i]; if (z < 5 && z - p[2] > w[0]) w = [z - p[2], p[0], p[1], k, T(v)]; } }
  worst = Math.max(worst, w[0]); console.log(`${c.padEnd(30)} ${(w[0] * 100).toFixed(1)} cm through${w[0] ? ` at x ${w[1].toFixed(2)} y ${w[2].toFixed(2)} (${w[4]}, frame ${w[3]}/20)` : ""}`); }
console.log(`worst ${(worst * 100).toFixed(1)} cm`);
