// Lifts a hero's near-black cloth to a readable dark colour, texture only (no mesh, UV or map change). Asked for by the
// shading upgrade (#107): a coat at sRGB 20 stays black in any light; cloth needs about 45-60 for light to shape it.
// Folds stay darker and edges lighter than the body colour: the texture's own local contrast is kept and strengthened.
//   node cloth_lift.mjs HERO.glb ALBEDO.jpg OUT.jpg SPEC.json
// SPEC: { "target": [52,38,60], "from": 60, "to": 95, "radius": 14, "contrast": 1.1, "keepHue": 0.3,
//         "keep": [ { "bones": "Head", "box": [x0,x1,y0,y1,z0,z1] } ],              untouched (a crown)
//         "band": [ {bones, box} ], "bandV": [34, 46],       a sash by place: there only texels darker than this are lifted
//         "keepHueRange": [290, 20], "keepSat": 0.4, "keepMin": 45,                  untouched colours (a crimson sash)
//         "face": { "bones": "Head", "box": [...], "gain": 1.25, "minV": 60, "eyeGain": 1.2,
//                   "hair": 0.4, "hairFade": [1.38, 1.50] } }                   dark hair in the face box: this share of the lift,
//                   rising to the full lift over these heights so it runs into the collar without a line
// from/to: texels whose brightest channel is under `from` are lifted fully, over `to` not at all.
import fs from "node:fs";
import jpeg from "jpeg-js";
import { loadAll } from "./solid_check.mjs";
const [glb, alb, out, specF] = process.argv.slice(2), sp = JSON.parse(fs.readFileSync(specF, "utf8")), h = loadAll(glb);
const im = jpeg.decode(fs.readFileSync(alb), { useTArray: true, maxMemoryUsageInMB: 2048 }), W = im.width, H = im.height, D = im.data;
const ss = (x, a, b) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const top = (v) => { let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k; return h.names[h.joints[h.J[v * 4 + b]]]; };
// region per texel from the mesh: 1 cloth, 2 kept, 3 face, 4 band
const Y = new Float32Array(W * H), reg = new Uint8Array(W * H), sure = new Uint8Array(W * H), inBox = (p, q) => p[0] >= q[0] && p[0] <= q[1] && p[1] >= q[2] && p[1] <= q[3] && p[2] >= q[4] && p[2] <= q[5];
for (let t = 0; t < h.I.length; t += 3) {
  const v = [h.I[t], h.I[t + 1], h.I[t + 2]], u = v.map((i) => [h.UV[i * 2] * W, h.UV[i * 2 + 1] * H]), n = top(v[0]);
  const c = [0, 1, 2].map((k) => (h.P[v[0] * 3 + k] + h.P[v[1] * 3 + k] + h.P[v[2] * 3 + k]) / 3);
  const hit = (a) => new RegExp("^(" + a.bones.split(",").join("|") + ")").test(n) && inBox(c, a.box);
  const r = (sp.keep || []).some(hit) ? 2 : (sp.band || []).some(hit) ? 4 : sp.face && hit(sp.face) ? 3 : 1;
  const det = (u[1][0] - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (u[1][1] - u[0][1]); if (!det) continue;
  for (let y = Math.max(0, Math.floor(Math.min(...u.map((q) => q[1]))) - 2); y <= Math.min(H - 1, Math.max(...u.map((q) => q[1])) + 2); y++) for (let x = Math.max(0, Math.floor(Math.min(...u.map((q) => q[0]))) - 2); x <= Math.min(W - 1, Math.max(...u.map((q) => q[0])) + 2); x++) {
    const a = ((x + 0.5 - u[0][0]) * (u[2][1] - u[0][1]) - (u[2][0] - u[0][0]) * (y + 0.5 - u[0][1])) / det, b = ((u[1][0] - u[0][0]) * (y + 0.5 - u[0][1]) - (x + 0.5 - u[0][0]) * (u[1][1] - u[0][1])) / det;
    const inside = a >= 0 && b >= 0 && a + b <= 1, pad = 2 / Math.sqrt(Math.abs(det)); if (a < -pad || b < -pad || a + b > 1 + pad) continue;
    const i = y * W + x; if (sure[i] && (!inside || r === 1)) continue;   // two layers can share texels: the protected one wins
    if (inside || !reg[i]) Y[i] = h.P[v[0] * 3 + 1] * (1 - a - b) + h.P[v[1] * 3 + 1] * a + h.P[v[2] * 3 + 1] * b; if (inside || !reg[i]) reg[i] = r; if (inside) sure[i] = 1; } }
const L = new Float32Array(W * H), V = new Float32Array(W * H), w = new Float32Array(W * H);
const hue = (r, g, b) => { const M = Math.max(r, g, b), m = Math.min(r, g, b); return M === m ? 0 : M === r ? (60 * (g - b) / (M - m) + 360) % 360 : M === g ? 120 + 60 * (b - r) / (M - m) : 240 + 60 * (r - g) / (M - m); };
const [h0, h1] = sp.keepHueRange || [1, 0];
// hue and saturation are read from a smoothed colour (9 x 9): JPEG chroma blocks flipped single texels of Vex's sash
const boxBlur = (src, R) => { const go = (a, dx) => { const o = new Float32Array(W * H), N = dx ? H : W, M = dx ? W : H; for (let q = 0; q < N; q++) { const at = (p) => dx ? q * W + p : p * W + q; let s = 0; for (let p = -R; p < M; p++) { if (p + R < M) s += a[at(p + R)]; if (p - R - 1 >= 0) s -= a[at(p - R - 1)]; if (p >= 0) o[at(p)] = s; } } return o; }; return go(go(src, true), false); };
const on = Float32Array.from(reg, (x) => (x ? 1 : 0)), cnt = boxBlur(on, 4), [sR, sG, sB] = [0, 1, 2].map((c) => boxBlur(on.map((x, i) => x * D[i * 4 + c]), 4).map((x, i) => x / Math.max(1, cnt[i])));
for (let i = 0; i < W * H; i++) { const r = D[i * 4], g = D[i * 4 + 1], b = D[i * 4 + 2]; L[i] = 0.299 * r + 0.587 * g + 0.114 * b; V[i] = Math.max(r, g, b); if (reg[i] !== 1 && reg[i] !== 4 && !(reg[i] === 3 && sp.face.hair != null)) continue;
  let k = 1 - ss(V[i], sp.from, sp.to); if (sp.keepHueRange) { const mx = Math.max(sR[i], sG[i], sB[i]), u = hue(sR[i], sG[i], sB[i]), sat = mx > 8 ? (mx - Math.min(sR[i], sG[i], sB[i])) / mx : 0;
    const inH = h0 > h1 ? Math.max(ss(u, h0 - 6, h0 + 4), u <= h1 ? 1 : 0) : u >= h0 && u <= h1 ? 1 : 0; k *= 1 - inH * ss(sat, sp.keepSat - 0.08, sp.keepSat + 0.04) * ss(mx, sp.keepMin - 10, sp.keepMin + 5); } if (reg[i] === 4) k *= 1 - ss(Math.max(sR[i], sG[i], sB[i]), sp.bandV[0], sp.bandV[1]); if (reg[i] === 3) k *= sp.face.hair + (1 - sp.face.hair) * (1 - ss(Y[i], ...sp.face.hairFade)); w[i] = k; }
// masked blur of the luminance: the cloth's body tone around each texel
const blur = (src) => { const R = sp.radius, pass = (a, dx) => { const o = new Float32Array(W * H); const N = dx ? H : W, M = dx ? W : H; for (let q = 0; q < N; q++) { let s = 0; const at = (p) => dx ? q * W + p : p * W + q; for (let p = -R; p < M; p++) { if (p + R < M) s += a[at(p + R)]; if (p - R - 1 >= 0) s -= a[at(p - R - 1)]; if (p >= 0) o[at(p)] = s; } } return o; }; return pass(pass(src, true), false); };
const num = blur(L.map((x, i) => x * w[i])), den = blur(w), vals = []; for (let i = 0; i < W * H; i += 7) if (w[i] > 0.9) vals.push(L[i]); vals.sort((a, b) => a - b); const med = vals[vals.length >> 1], T = sp.target, TL = 0.299 * T[0] + 0.587 * T[1] + 0.114 * T[2];
const after = [[], [], []]; let nF = 0;
for (let i = 0; i < W * H; i++) { const o = i * 4;
  if (w[i] > 0.01) { const B = den[i] > 0.5 ? num[i] / den[i] : med, f = Math.max(0.55, Math.min(1.75, (1 + sp.contrast * (L[i] - B) / Math.max(B, 14)) * (1 + 0.35 * Math.max(-0.6, Math.min(1.2, (B - med) / med)))));
    for (let c = 0; c < 3; c++) { const own = D[o + c] / Math.max(L[i], 4) * TL, t = (T[c] * (1 - sp.keepHue) + own * sp.keepHue) * f; D[o + c] = Math.max(0, Math.min(255, Math.round(D[o + c] * (1 - w[i]) + Math.max(t, D[o + c] * 0.9) * w[i]))); if (w[i] > 0.9 && i % 7 === 0) after[c].push(D[o + c]); } }
  if (reg[i] === 3 && sp.face && w[i] < 0.5) { const eye = D[o] > 90 && D[o] > 1.5 * D[o + 1], g = 1 + ((eye ? sp.face.eyeGain : sp.face.gain) - 1) * ss(V[i], sp.face.minV - 25, sp.face.minV + 10); for (let c = 0; c < 3; c++) D[o + c] = Math.min(255, Math.round(D[o + c] * (eye && c ? Math.min(g, 1.05) : g))); nF++; } }
fs.writeFileSync(out, jpeg.encode(im, 92).data); const q = (a, p) => a.sort((x, y) => x - y)[Math.floor(a.length * p)];
console.log(`cloth_lift: body tone before (luminance) ${med.toFixed(0)}; after, sRGB median ${[0, 1, 2].map((c) => q(after[c], 0.5)).join(",")}, darkest tenth ${[0, 1, 2].map((c) => q(after[c], 0.1)).join(",")}, lightest tenth ${[0, 1, 2].map((c) => q(after[c], 0.9)).join(",")}; ${nF} face texels`);
