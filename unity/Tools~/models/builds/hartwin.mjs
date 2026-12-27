// Hartwin Sunhorn: a stag in white and gold plate, as on his card. Knight armour from the free library, his head, antlers, bells, halo
// and hammer made here, the cape and its chains from Lucan.
import { sin, cos, PI, abs, min, max, clamp, mix, mixc, step, add, sub, unit, cross, dot, len, noise, fbm, spline, rng } from "../hero_build.mjs";
export const donor = "lucan", size = 1536;
const K = "modular-outfits-fantasy/", MAPS = [K + "T_Knight_BaseColor", K + "T_Knight_2_BaseColor"];
const lum = (c) => c[0] * 0.3 + c[1] * 0.59 + c[2] * 0.11;
const gold = (l) => ({ c: l < 0.5 ? mixc([74, 44, 14], [186, 128, 42], l * 2) : mixc([186, 128, 42], [255, 224, 138], l * 2 - 1), m: 150, g: 150 });
const white = (l) => ({ c: l < 0.5 ? mixc([96, 88, 80], [206, 198, 186], l * 2) : mixc([206, 198, 186], [255, 252, 244], l * 2 - 1), m: 60, g: 130 });
// the sun of his order, drawn round a point: 1 on the disc and the rays
const sun = (x, y, r) => { const d = Math.hypot(x, y) / r, a = Math.atan2(y, x), k = abs(((a / (2 * PI) * 12) % 1 + 1) % 1 - 0.5) * 2; return d < 0.42 ? (d > 0.33 && d < 0.37 ? 0.4 : 1) : d < 0.5 ? 0 : d < 0.62 + 0.38 * (k > 0.5 ? 1 : 0.55) && k < 1 - (d - 0.5) * 0.9 && k > (d - 0.5) * 0.8 ? 1 : 0; };
const plate = (o = {}) => (q) => {
  const a = q.tex(MAPS[0]), b = q.tex(MAPS[1]), metal = b[0] - b[2] > 60 && Math.max(...a) - Math.min(...a) < 48, l = clamp((lum(a) - 70) / 150);
  if (!metal) { const k = clamp(lum(a) / 120); if (abs(q.p[0]) < 0.40 && abs(q.p[0]) > 0.215 && q.p[1] > 1.2) { const u = q.uv[0] * 300, v = q.uv[1] * 300, m = abs(sin(u + (Math.floor(v / PI) % 2) * PI / 2)) * abs(sin(v)); return { c: mixc([34, 32, 34], [150, 146, 146], m * (0.5 + k * 0.6)), m: 110, g: 120 }; } const n = fbm(q.p[0] * 90, q.p[1] * 90, q.p[2] * 90, 2); return { c: mixc([30, 24, 22], [88, 66, 52], k * 0.7 + n * 0.3), m: 0, g: 50 }; }
  const small = q.chart.area ?? (q.chart.area = q.chart.w * q.chart.h);
  let r = small < (o.small ?? 0.0022) || q.edge < (o.rim ?? 0.0075) ? gold(l * 0.8 + 0.12) : white(l * 0.75 + 0.25);
  if (q.edge > 0.0075 && q.edge < 0.0092 && small >= 0.0022) r = { ...r, c: r.c.map((x) => x * 0.62) };
  const nz = fbm(q.p[0] * 22 + 3, q.p[1] * 22, abs(q.p[2]) * 22, 2), scroll = abs(((nz * 5) % 1) - 0.5) < 0.085 && q.edge > 0.012 && q.edge < 0.034 && small >= 0.0022; if (scroll) r = gold(l * 0.7 + 0.1);
  if (o.sun) for (const [c, R, ax, ay] of o.sun) { const d = sub(q.p, c); if (len(d) < R * 1.4 && dot(q.n, cross(ax, ay)) > 0.3) { const v = sun(dot(d, ax), dot(d, ay), R); if (v > 0) r = gold(0.35 + 0.5 * v * (0.6 + l * 0.6)); } }
  return r;
};
const metalPaint = (f, amt = 0.25) => (q) => { const n = fbm(q.p[0] * 60, q.p[1] * 60, q.p[2] * 60, 3), up = q.n[1] * 0.18; return f(clamp(0.5 + up + (n - 0.5) * amt * 2)); };
const fur = (q) => {
  const [x, y, z] = q.p, st = fbm(x * 190, y * 38, z * 60, 3), big = fbm(x * 18, y * 14, z * 18, 2);
  let c = mixc([84, 60, 40], [160, 118, 80], st * 0.75 + big * 0.35 - 0.05);
  c = mixc(c, [198, 160, 118], step(0.02, 0.09, z) * step(1.72, 1.56, y) * 0.35);                              // pale throat
  c = mixc(c, [58, 36, 24], step(1.66, 1.50, y) * (0.35 + 0.5 * st));                                            // dark ruff
  if (z > 0.09) { c = mixc(c, [72, 44, 28], step(0.030, 0.0, abs(x)) * step(1.765, 1.80, y) * 0.55); c = mixc(c, [206, 176, 140], step(0.19, 0.225, z) * step(1.765, 1.735, y) * 0.8); }
  const e = Math.hypot((abs(x) - 0.060) * 0.6, y - 1.812, (z - 0.092) * 0.8); c = mixc(c, [40, 24, 18], step(0.023, 0.014, e)); c = mixc(c, [186, 142, 100], step(0.010, 0.003, abs(e - 0.028)) * 0.25);
  const nose = step(1.757, 1.763, y - (z - 0.25) * 0.4 + abs(x) * 0.25) * step(0.228, 0.236, z + (y - 1.76) * 0.5) * step(0.029, 0.025, abs(x)); c = mixc(c, [70, 44, 36], step(0.0035, 0.001, abs(y - 1.728 + (0.25 - z) * 0.12)) * step(0.15, 0.17, z) * 0.8); if (z > 0.2) c = mixc(c, [8, 6, 8], step(0.0085, 0.006, Math.hypot(abs(x) - 0.017, (y - 1.766) * 1.3)) * nose); c = mixc(c, [26, 20, 22], nose);
  return { c, m: 0, g: mix(26, 150, nose) };
};
export async function build(B) {
  const wide = (k) => (p) => { const f = step(0.95, 1.15, p[1]) * step(1.62, 1.5, p[1]); return [p[0] * (1 + (k - 1) * f), p[1], mix(p[2], (p[2] + 0.02) * (1 + (k - 1) * 0.8) - 0.02, f)]; };
  const chestSun = [[0, 1.40, 0.165], 0.085, [1, 0, 0], [0, 1, 0]];
  B.part("arms", K + "Male_Knight_Arms", { tris: 4600, maps: MAPS, tex: "knight", paint: plate(), density: 0.95 });
  B.part("chest", K + "Male_Knight_Body_Armor", { tris: 3900, maps: MAPS, tex: "knight", paint: plate({ sun: [chestSun] }), edit: wide(1.07), density: 1.25 });
  B.part("legs", K + "Male_Knight_Legs_Armor", { tris: 2300, maps: MAPS, tex: "knight", paint: plate() });
  B.part("feet", K + "Male_Knight_Feet_Armor", { tris: 700, maps: MAPS, tex: "knight", paint: plate(), keep: (c) => c[1] > 0.105 });
  const sh = B.joint("upperarm_l"), grow = (p) => { const s = p[0] < 0 ? -1 : 1, c = [s * (sh[0] + 0.01), sh[1] + 0.02, sh[2]]; return add(c, sub(p, c).map((x, k) => x * [1.08, 1.18, 1.2][k])).map((x, k) => x + (k === 1 ? 0.006 : 0)); };
  B.part("pauldrons", K + "Male_Knight_Acc_Pauldron_Round", { tris: 1400, lined: 0.005, maps: MAPS, tex: "knight", edit: grow, paint: plate({ sun: [[[0.29, 1.56, 0.03], 0.05, [1, 0, 0], unit([0, 0.7, -0.7])], [[-0.29, 1.56, 0.03], 0.05, [1, 0, 0], unit([0, 0.7, -0.7])]] }), density: 1.25 });
  const G = metalPaint(gold), S3 = { spine_03: 1 }, HD = { Head: 1 };
  for (const s of [1, -1]) B.lathe("bosses", [s * 0.155, 1.475, 0.105], [s * 0.35, 0.12, 1], [[-0.012, 0], [-0.012, 0.036], [0.006, 0.036], [0.012, 0.031], [0.008, 0.026], [0.012, 0.012], [0.017, 0]], 14, S3, G);

  // cape
  B.fromDonor("cape", (c) => [...c.bones].some((b) => b.startsWith("sb_")), { edit: (p) => [p[0] * mix(1, 1.32, step(1.5, 1.15, p[1])), p[1], p[2] - 0.012 * step(1.55, 1.3, p[1])], density: 0.85, fold: 0.3, paint: (q) => { const [x, y, z] = q.p, f = 0.5 + 0.5 * sin(x * 58 + sin(y * 5) * 1.2), n = fbm(x * 70, y * 70, z * 70, 2), l = 0.55 + 0.3 * f + 0.2 * (n - 0.5); return q.edge < 0.02 ? { ...gold(l * 0.8), m: 40, g: 70 } : q.edge < 0.024 ? { c: [120, 92, 60] } : { c: mixc([150, 138, 122], [250, 244, 230], l), g: 34 }; } });

  // hip plates and a short tabard over the bare cloth at the waist
  const legw = (k, side) => (p, t) => { const m = k * step(0, 0.7, t), l = side ?? step(-0.05, 0.05, p[0]); return { pelvis: 1 - m, thigh_l: m * l, thigh_r: m * (1 - l) }; };
  const hang = (name, a0, a1, y0, y1, r, n, shape, w, paint, o) => { const row = (t, k) => Array.from({ length: n + 1 }, (_, i) => { const s = i / n * 2 - 1, a = mix(a0, a1, (s * shape(t) + 1) / 2), R = r + 0.035 * t + k; return [sin(a) * R * 1.12, mix(y0, y1, t) + 0.0, cos(a) * R - 0.02]; }), T = [0, 0.2, 0.45, 0.7, 0.88, 1]; const tt = (t) => T[Math.round(t * 5)]; B.sheet(name, [...T.map((t) => row(t, 0)), ...T.slice().reverse().map((t) => row(t, -0.007)), row(0, 0)], (p, s) => w(p, clamp((y0 - p[1]) / (y0 - y1))), paint, o); };
  const plateP = (q) => q.edge < 0.010 ? metalPaint(gold)(q) : metalPaint(white, 0.12)(q);
  for (const s of [1, -1]) for (const [c, y1] of [[0.62, 0.80], [1.45, 0.83]]) hang("tassets", s * c - 0.36, s * c + 0.36, 1.045, y1, 0.158, 5, (t) => 1 - 0.75 * max(0, t - 0.6) / 0.4, legw(0.75, s > 0 ? 1 : 0), plateP, { density: 1, flip: true });
  hang("tabard", -0.40, 0.40, 1.05, 0.50, 0.166, 4, (t) => 1 - 0.95 * max(0, t - 0.8) / 0.2, legw(0.6), (q) => { const n = fbm(q.p[0] * 60, q.p[1] * 50, 1, 3); if (q.edge < 0.009) return metalPaint(gold)(q); return q.n[2] > 0.3 && sun(q.p[0], q.p[1] - 0.85, 0.045) > 0 ? { ...gold(0.6), m: 60 } : abs(((fbm(abs(q.p[0]) * 24, q.p[1] * 17, 6, 2) * 6) % 1) - 0.5) < 0.12 ? { ...gold(0.5), m: 60 } : q.edge > 0.014 && q.edge < 0.022 ? { c: [128, 150, 168], g: 40 } : { c: mixc([188, 176, 156], [250, 243, 228], n * 0.7 + 0.3), g: 34 }; }, { density: 1.1, flip: true });

  // hooves with a fringe of fur
  for (const s of [1, -1]) { const S = s > 0 ? "l" : "r", x0 = s * 0.091, fw = (p) => { const b = step(0.02, 0.07, p[2]), c = step(0.09, 0.16, p[1]); return { ["ball_" + S]: b * (1 - c), ["foot_" + S]: (1 - b) * (1 - c), ["calf_" + S]: c }; };
    B.sheet("fetlock", [[0.21, -0.075, 0.02, 0.02], [0.20, -0.075, 0.066, 0.07], [0.15, -0.065, 0.074, 0.084], [0.10, -0.035, 0.076, 0.110], [0.065, -0.012, 0.076, 0.122], [0.045, -0.005, 0.06, 0.10], [0.045, -0.005, 0, 0]].map(([y, z, rx, rz], q) => Array.from({ length: 19 }, (_, i) => { const a = 2 * PI * i / 18, j = q === 4 || q === 1 ? (i % 2 ? 0.016 : -0.012) : 0; return [x0 + sin(a) * rx, y + (q === 1 ? -j : -j), z + cos(a) * rz]; })), fw, (q) => { const n = fbm(q.p[0] * 170, q.p[1] * 40, q.p[2] * 170, 3); return { c: mixc([104, 78, 56], [190, 150, 112], n), g: 24 }; }, { density: 0.9 });
    for (const t of [1, -1]) { const cx = x0 + t * 0.036; B.sheet("hooves", [[0.095, 0.03, 0.02, 0.03], [0.085, 0.030, 0.032, 0.066], [0.045, 0.042, 0.037, 0.088], [0.006, 0.050, 0.040, 0.105], [0.000, 0.050, 0.036, 0.098], [0.0, 0.05, 0, 0]].map(([y, z, rx, rz]) => Array.from({ length: 13 }, (_, i) => { const a = 2 * PI * i / 12, k = max(0, cos(a)); return [cx + sin(a) * rx * (1 - 0.35 * k * k) - t * 0.006 * k, y + 0.002, z + cos(a) * rz]; })), fw, (q) => { const n = fbm(q.p[0] * 60, q.p[1] * 200, q.p[2] * 60, 3); return { c: mixc([62, 48, 40], [138, 110, 88], n * 0.8 + q.n[1] * 0.2), g: 120 }; }, { density: 0.9 }); }
  }
  // belt with a sun buckle
  const beltR = [[1.052, 0], [1.054, 0.006], [1.094, 0.006], [1.096, 0]].map(([y, k]) => Array.from({ length: 25 }, (_, i) => { const a = 2 * PI * i / 24; return [sin(a) * (0.176 + k), y, cos(a) * (0.142 + k) + 0.004]; }));
  B.sheet("belt", beltR, { spine_01: 0.6, pelvis: 0.4 }, (q) => { const a = Math.atan2(q.p[0], q.p[2]) * 24 / (2 * PI), st = Math.hypot((a - Math.round(a)) * 0.045, q.p[1] - 1.074) < 0.007; if (st) return gold(0.7); const n = fbm(q.p[0] * 80, q.p[1] * 80, q.p[2] * 80, 2); return { c: mixc([44, 28, 20], [92, 62, 42], n * 0.8 + (q.edge > 0.006 ? 0.1 : -0.2)), g: 90 }; }, { flip: false, face: "out", density: 1 });
  B.lathe("bosses", [0, 1.074, 0.150], [0, 0, 1], [[-0.01, 0], [-0.01, 0.040], [0.006, 0.040], [0.010, 0.028], [0.008, 0.024], [0.016, 0.014], [0.018, 0]], 8, { spine_01: 0.6, pelvis: 0.4 }, G, { density: 1.2 });

  // neck and head
  const ring = (o, d, rx, ry, n = 14) => { const t = unit(d), x = [1, 0, 0], y = cross(t, x); return Array.from({ length: n + 1 }, (_, i) => { const a = 2 * PI * i / n; return add(add(o, x, cos(a) * rx), y, sin(a) * ry); }); };
  const nw = (p) => { const a = step(1.50, 1.56, p[1]), b = step(1.60, 1.70, p[1]); return { spine_03: 1 - a, neck_01: a * (1 - b), Head: b }; };
  B.sheet("neck", [[1.43, -0.02, 0.02, 0.02], [1.46, -0.02, 0.118, 0.118], [1.52, -0.018, 0.128, 0.13], [1.58, -0.012, 0.122, 0.13], [1.64, -0.006, 0.106, 0.12], [1.70, 0, 0.09, 0.105], [1.76, 0, 0.079, 0.088], [1.80, 0, 0.02, 0.02]].map(([y, z, rx, rz], q) => ring([0, y, z], [0, 1, 0.1], rx, rz, 18).map((p, i) => { const k = 1 + 0.05 * sin(i * 2 * PI / 18 * 6 + q * 2.4) * (q > 1 && q < 6 ? 1 : 0); return [p[0] * k, p[1], z + (p[2] - z) * k]; })), nw, fur, { density: 1.3 });
  B.sheet("gorget", [[1.435, 0.128, 0.128], [1.475, 0.147, 0.150], [1.512, 0.150, 0.154], [1.520, 0.143, 0.146], [1.49, 0.132, 0.134]].map(([y, rx, rz]) => ring([0, y, -0.016], [0, 1, 0.22], rx, rz, 20)), { spine_03: 1 }, G, { density: 0.8 });
  const HP = [[1.812, -0.088, 0.002, 0.002], [1.814, -0.082, 0.040, 0.040], [1.818, -0.055, 0.069, 0.066], [1.820, -0.01, 0.080, 0.077], [1.817, 0.035, 0.080, 0.080], [1.806, 0.075, 0.072, 0.079], [1.792, 0.112, 0.059, 0.070], [1.778, 0.148, 0.049, 0.059], [1.766, 0.184, 0.045, 0.053], [1.757, 0.214, 0.046, 0.051], [1.751, 0.238, 0.044, 0.047], [1.748, 0.254, 0.034, 0.037], [1.747, 0.262, 0.002, 0.002]];
  B.sheet("head", HP.map(([y, z, rx, ry]) => ring([0, y, z], [0, -0.22, 1], rx, ry, 16)), HD, fur, { density: 2 });
  for (const s of [1, -1]) {
    B.lathe("eyes", [s * 0.057, 1.824, 0.086], [s * 0.9, 0.1, 0.42], [[-0.012, 0], [-0.008, 0.0135], [0, 0.0172], [0.007, 0.011], [0.0115, 0.0045], [0.0125, 0]], 10, HD, (q) => { const d = dot(sub(q.p, [s * 0.057, 1.824, 0.086]), unit([s * 0.9, 0.1, 0.42])), hi = len(sub(q.p, [s * 0.068, 1.8305, 0.0945])); return { c: hi < 0.0042 ? [255, 246, 226] : d > 0.0095 ? [16, 9, 8] : mixc([44, 22, 12], [120, 64, 26], clamp(d / 0.0095)), g: 210 }; }, { density: 2 });
    B.tube("brow", spline([[s * 0.034, 1.838, 0.118], [s * 0.056, 1.8475, 0.098], [s * 0.074, 1.852, 0.062]], 5), (t) => 0.0105 * sin(PI * clamp(t, 0.08, 0.92)), 6, HD, fur, { density: 1.4 });
    // ear: a cupped leaf standing out to the side
    const e0 = [s * 0.062, 1.842, -0.02], ed = unit([s * 1, 0.16, -0.12]), ew = unit([0, 0.86, 0.35]), en = cross(ed, ew).map((x) => x * s);
    const earRow = (t, w, k) => Array.from({ length: 7 }, (_, i) => { const a = -1 + i / 3; return add(add(add(e0, ed, t * 0.155), ew, a * w), en, (a * a - 0.45) * w * 0.75 + k); });
    const ES = [[0, 0.016], [0.18, 0.030], [0.42, 0.038], [0.68, 0.031], [0.88, 0.016], [1, 0.001]];
    for (const k of [1, -1]) B.sheet("ears", ES.map(([t, w]) => earRow(t, w, k * 0.003)), HD, (q) => { const st = fbm(q.p[0] * 60, q.p[1] * 190, q.p[2] * 90, 3); const inn = k > 0 && abs(q.a - 0.5) < 0.36 && q.s < 0.9; return { c: inn ? mixc([196, 150, 120], [236, 204, 172], st) : mixc([96, 70, 48], [164, 122, 84], st), g: 26 }; }, { flip: (k > 0) === (s > 0), density: 1.2 });
    // antlers
    const beam = spline([[s * 0.030, 1.862, 0.000], [s * 0.085, 1.905, -0.012], [s * 0.19, 1.935, -0.03], [s * 0.30, 1.985, -0.04], [s * 0.385, 2.08, -0.035], [s * 0.405, 2.19, -0.015], [s * 0.365, 2.275, 0.01]], 16), horn = (P, r0, r1, n = 7) => B.tube("antlers", P, (t) => mix(r0, r1, t ** 0.8), n, HD, (q) => { const g = gold(clamp(0.42 + q.n[1] * 0.2 + (fbm(q.uv[0] * 160, q.uv[1] * 26, 3, 3) - 0.5) * 0.9)); return { ...g, m: 120, g: 130 }; }, { density: 0.95 });
    horn(beam, 0.029, 0.005, 8);
    for (const [P, r] of [[[[s * 0.075, 1.898, -0.01], [s * 0.088, 1.96, 0.02], [s * 0.072, 2.03, 0.035], [s * 0.045, 2.075, 0.03]], 0.019], [[[s * 0.175, 1.930, -0.028], [s * 0.205, 2.0, -0.02], [s * 0.20, 2.08, -0.005], [s * 0.165, 2.145, 0.0]], 0.019], [[[s * 0.285, 1.975, -0.04], [s * 0.305, 2.05, -0.05], [s * 0.29, 2.13, -0.05], [s * 0.255, 2.195, -0.04]], 0.013], [[[s * 0.375, 2.06, -0.036], [s * 0.45, 2.10, -0.03], [s * 0.495, 2.17, -0.02]], 0.016], [[[s * 0.045, 1.872, 0.0], [s * 0.055, 1.885, 0.05], [s * 0.05, 1.925, 0.09]], 0.0155]]) horn(spline(P, 6), r, 0.0025, 6);
    for (const x of [0.175, 0.275]) { const y = x < 0.2 ? 1.908 : 1.945, z = x < 0.2 ? -0.027 : -0.038; B.lathe("bells", [s * x, y, z], [0, -1, 0], [[-0.02, 0], [-0.018, 0.0035], [0.012, 0.0035], [0.014, 0.012], [0.03, 0.0185], [0.05, 0.0215], [0.062, 0.030], [0.066, 0.0295], [0.064, 0.022], [0.058, 0.006], [0.072, 0.0075], [0.078, 0]], 9, HD, G, { density: 1.1 }); }
  }
  // sun halo behind the head
  const hc = [0, 1.955, -0.135], HR = 0.205, lit = (q) => ({ c: [255, 226, 130], m: 0, g: 90, e: [92, 70, 26] }), HN = 30;
  B.sheet("halo", Array.from({ length: 6 }, (_, k) => { const b = -2 * PI * k / 5; return Array.from({ length: HN + 1 }, (_, i) => { const a = 2 * PI * i / HN; return [hc[0] + cos(a) * (HR + cos(b) * 0.0085), hc[1] + sin(a) * (HR + cos(b) * 0.0085), hc[2] + sin(b) * 0.007]; }); }), HD, lit, { density: 0.45 });
  for (let i = 0; i < 12; i++) { const a = 2 * PI * (i + 0.5) / 12, d = [cos(a), sin(a), 0]; B.lathe("halo", add(hc, d, HR + 0.006), d, [[0, 0], [0.0005, 0.011], [i % 2 ? 0.045 : 0.075, 0]], 4, HD, lit, { density: 0.45 }); }

  // hammer: haft through the right fist, head across it
  // tilted out on a long haft: a straight or short grip put the hammer head in his face in the run and when he talks
  const hd = unit([-0.90, 0.05, 1]), g0 = [-0.765, 1.421, -0.085], at = (t) => add(g0, hd, t), HA = { hand_r: 1 }, bx = unit(cross(hd, [0, 1, 0])), ax = cross(bx, hd);
  const steel = metalPaint((l) => ({ c: mixc([58, 60, 68], [176, 180, 190], l), m: 150, g: 140 }));
  B.lathe("haft", g0, hd, [[-0.36, 0], [-0.359, 0.014], [0.68, 0.014], [0.681, 0]], 9, HA, steel, { density: 0.7 });
  for (const [t, L, r] of [[-0.4, 0.06, 0.024], [-0.13, 0.035, 0.0195], [0.10, 0.035, 0.0195], [0.54, 0.07, 0.026]]) B.lathe("fittings", at(t), hd, [[0, 0], [0.001, r * 0.8], [L * 0.2, r], [L * 0.8, r], [L - 0.001, r * 0.8], [L, 0]], 9, HA, G);
  const c = at(0.74), hw = 0.095, faceSun = (q) => { const d = sub(q.p, c), u = dot(d, bx), v = dot(d, hd), side = abs(dot(q.n, ax)) > 0.7, r = metalPaint(white, 0.12)(q); if (abs(u) > 0.16) return r; if (side && sun(u, v, 0.082) > 0) { const m = gold(0.72); return { ...m, e: [44, 30, 8] }; } return q.edge < 0.008 ? gold(0.55) : r; };
  B.block("hammer", c, [ax.map((x) => x * 0.078), hd.map((x) => x * hw), bx.map((x) => x * 0.150)], HA, faceSun, { density: 1.15 });
  for (const s of [1, -1]) { B.block("hammer", add(c, bx, s * 0.157), [ax.map((x) => x * 0.091), hd.map((x) => x * (hw + 0.014)), bx.map((x) => x * 0.022)], HA, G, { density: 0.8, bevel: 0.35 }); B.block("hammer", add(c, bx, s * 0.193), [ax.map((x) => x * 0.082), hd.map((x) => x * (hw + 0.004)), bx.map((x) => x * 0.03)], HA, metalPaint(white, 0.12), { density: 0.9, bevel: 0.45 }); }
  B.lathe("fittings", at(0.855), hd, [[-0.01, 0], [-0.009, 0.03], [0.012, 0.026], [0.05, 0]], 8, HA, G);
}
