// Saskia Emberbark: a woman of living bark with embers in the cracks, as on her card. The body and its weights are the free library's
// female base body; roots, crown, leaves, halberd and bark shield are made here.
import { sin, cos, PI, abs, min, max, clamp, mix, mixc, step, add, sub, unit, cross, dot, len, noise, fbm, spline, rng } from "../hero_build.mjs";
export const donor = "wren", glow = 0.34;   // the game brightens glow maps a lot
const EMBER = [255, 126, 34];
// bark: long ridges along the limb, dark cracks, embers in some of them (hot 0..1 says how many)
const bark = (p, along, hot = 0.4, light = 1, k = 1) => {
  const f = [0, 1, 2].map((q) => p[q] * mix(74, 9, abs(along[q])) * k), w = fbm(p[0] * 9, p[1] * 9, p[2] * 9, 2) * 5;
  const a = fbm(f[0] + w, f[1] + w, f[2] + w, 3), r = 1 - abs(2 * a - 1), fine = fbm(p[0] * 210, p[1] * 210, p[2] * 210, 2), big = fbm(p[0] * 11 + 9, p[1] * 11, p[2] * 11, 2);
  const crack = step(0.80, 0.97, r); let c = mixc([60, 36, 23], [158, 102, 64], clamp((1 - r) * 1.25 + (fine - 0.5) * 0.7 + (big - 0.5) * 0.5)).map((x) => x * light); c = mixc(c, [22, 12, 9], crack * 0.9);
  const e = crack * step(0.72 - hot * 0.42, 0.90 - hot * 0.42, big); return { c: mixc(c, [255, 142, 48], e), e: EMBER.map((x) => x * e * 0.34), g: mix(34, 80, e), m: 0 };
};
const axis = (p) => (abs(p[0]) > 0.19 && p[1] > 1.25 ? [1, 0.1, 0] : [0.12, 1, 0]);
const skinP = (q) => {
  const [x, y, z] = q.p, head = step(1.49, 1.53, y); let r = bark(q.p, axis(q.p), 0.30 + 0.25 * step(0.25, 0.05, abs(y - 1.12)), 0.9);
  if (head > 0) {   // the face: smooth pale wood, fine grain, dark round the eyes, thin embers at the temples
    const g = fbm(x * 95, y * 20, z * 95, 3), s = mixc([104, 64, 42], [160, 108, 72], g); const ey = Math.hypot((abs(x) - 0.031) * 0.85, y - 1.652); let c = mixc(s, [44, 24, 18], step(0.026, 0.012, ey) * step(0.03, 0.05, z) * 0.85);
    c = mixc(c, [92, 44, 34], step(0.024, 0.016, abs(x)) * step(0.0095, 0.005, abs(y - 1.588)) * step(0.05, 0.07, z) * 0.8);
    const f = step(0.0, 0.03, z) * step(0.072, 0.052, abs(x)), t = step(1.695, 1.715, y) + (1 - f); const m = clamp(head * (1 - clamp(t)));
    r = { c: mixc(r.c, c, m), e: r.e.map((v) => v * (1 - m)), g: mix(r.g, 56, m), m: 0 };
  }
  return r;
};
const leafP = (kind) => (q) => {
  const s = q.s, a = abs(q.a - 0.5) * 2, vein = step(0.10, 0.02, a) + 0.6 * step(0.12, 0.02, abs(((s * 7 - a * 1.6) % 1 + 1) % 1 - 0.5)), n = fbm(q.p[0] * 70, q.p[1] * 70, q.p[2] * 70, 2);
  if (kind === "fire") { const c = mixc([232, 92, 24], [255, 190, 84], n * 0.8 + vein * 0.3 - s * 0.15); return { c, e: mixc([84, 26, 5], [120, 58, 14], n + vein * 0.3), g: 60 }; }
  const c = mixc(mixc(...(kind === "brown" ? [[62, 40, 24], [122, 80, 46]] : [[40, 46, 20], [92, 94, 42]]), n), [140, 128, 70], vein * 0.35), tip = clamp(step(0.55, 1, s) + step(0.8, 1, a) * 0.5 + (n - 0.5) * 0.4);
  return { c: mixc(c, [128, 58, 24], tip * 0.85), e: [0, 0, 0], g: 10 };
};
export async function build(B) {
  const U = "universal-base-characters/Regular_Female_FullBody", R = rng(11), rr = (a, b) => a + (b - a) * R();
  B.part("body", U, { mesh: 2, tris: 6300, paint: skinP, density: 1 });
  B.part("eyes", U, { mesh: 1, tris: 200, paint: (q) => { const d = Math.hypot(abs(q.p[0]) - 0.031, q.p[1] - 1.652); return { c: mixc([255, 246, 210], [255, 160, 60], step(0.003, 0.012, d)), e: [150, 92, 34], g: 120 }; }, density: 0.7 });
  const near = B.near("body"), HD = { Head: 1 };
  // a root laid on the body: f(t) -> [point on the inner axis, direction outwards]
  const root = (f, n, r, sides = 5, lift = 0.35, hot = 0.05) => { const P = []; for (let i = 0; i <= n; i++) { const [o, d] = f(i / n), u = unit(d), h = B.hit("body", add(o, u, 0.6), u.map((x) => -x)); if (h && len(sub(h.p, o)) < 0.24 && (o[1] > 0.85 || abs(o[0]) < 0.05 || h.p[0] * o[0] > 0)) P.push(add(h.p, u, r * lift)); } if (P.length < 4) return; const S = spline(P, n + 2); B.tube("roots", S, (t) => r * (0.35 + 0.65 * sin(PI * clamp(t * 0.94 + 0.03))) * (0.9 + 0.2 * noise(t * 9, r * 900)), sides, near, (q) => { const l = bark([q.uv[0] * 1.1, q.uv[1], q.p[0] * 0.3], [0, 1, 0], hot, 1.15, 1.2); return l; }, { density: 0.8, up: [0, 0, 1] }); };
  const T0 = (y) => [0, y, mix(-0.02, -0.03, step(1.1, 1.4, y))];
  for (const s of [1, -1]) {
    for (let i = 0; i < 9; i++) { const a0 = -2.2 + i * 0.5, y1 = 1.42 - 0.012 * i; root((t) => { const a = s * (a0 + 1.7 * t + 0.12 * sin(t * 7 + i)); return [T0(mix(0.955, y1, t ** (i % 2 ? 0.85 : 1.1))), [sin(a), 0, cos(a)]]; }, 11, rr(0.014, 0.021), 4, 0.12); }
    for (let i = 0; i < 4; i++) { const a0 = i * 1.57 + 0.4; root((t) => { const a = a0 + s * 2.3 * t; return [[s * mix(0.17, 0.60, t), 1.418, -0.057], [0, cos(a), sin(a)]]; }, 9, rr(0.010, 0.015), 4, 0.15); }
    for (let i = 0; i < 4; i++) { const a0 = i * 1.57 + 1; root((t) => { const a = a0 + s * 2.0 * t; return [[s * 0.111, mix(0.16, 0.80, t), mix(-0.06, -0.05, t)], [sin(a), 0, cos(a)]]; }, 9, rr(0.012, 0.018), 4, 0.15); }
    for (let i = 0; i < 2; i++) root((t) => { const a = s * (0.5 + i * 1.4 + 0.6 * t); return [[0, mix(1.38, 1.50, t), -0.045], [sin(a), 0.0, cos(a)]]; }, 5, 0.009);
  }
  const twigP = (q) => bark([q.uv[0], q.uv[1], q.p[2] * 0.2], [0, 1, 0], 0.32, 0.92, 1.1), fire = leafP("fire");
  const leafAt = (name, p, d, w, L, kind = fire) => { const n = unit([rr(-0.5, 0.5), rr(0, 0.5), rr(0.5, 1)]); B.leaf(name, p, d, n, L, L * 0.56, w, kind, { curl: rr(-0.1, 0.25), density: 0.75, share: name + (R() < 0.5 ? "A" : "B"), shape: [[0, 0.15], [0.35, 1], [0.7, 0.72], [1, 0.02]] }); };
  // crown: roots over the skull that rise and branch
  const C = [0, 1.665, -0.018], skull = (a, y, k = 1) => { const c = clamp((y - 1.665) / 0.115), w = Math.sqrt(max(0, 1 - c * c)); return [sin(a) * 0.082 * w * k, y, C[2] + cos(a) * 0.098 * w * k]; };
  const N = 15; for (let i = 0; i < N; i++) {
    const a = 2 * PI * (i + 0.5) / N, front = cos(a) > 0.55, side = abs(sin(a)), y0 = front ? 1.715 + 0.030 * (1 - (1 - cos(a)) * 4.4) + 0.004 : cos(a) > 0 ? 1.70 : 1.63, h = rr(0.14, 0.2) + side * 0.03, sp = 0.085 + 0.12 * side + rr(0, 0.03), d = [sin(a), 0, cos(a)], z = C[2] - 0.02;
    const curl = (i % 2 ? 1 : -1) * rr(0.02, 0.05), lo = i % 3 === 0 ? 0.62 : 1;
    const P = spline([skull(a, y0, 0.99), skull(a, 1.735, 1.0), skull(a, 1.765, 1.14), [d[0] * 0.084, 1.812, z + d[2] * 0.068], [d[0] * sp * 1.15, 1.815 + h * 0.42 * lo, z + d[2] * sp * 0.75], [d[0] * sp * 1.75 + curl, 1.815 + h * 0.62 * lo, z + d[2] * sp * 0.95 + curl * 0.5], [d[0] * sp * 1.9 - curl * 0.6, 1.815 + h * 0.98 * lo, z + d[2] * sp]], 11);
    B.tube("crown", P, (t) => mix(0.024, 0.005, t ** 1.1) * (t < 0.08 ? 0.25 : 1), 5, HD, twigP, { density: 0.9 });
    for (let k = 0; k < 2; k++) { const q = P[k ? 8 : 6], dd = unit([d[0] * 0.9 + rr(-0.7, 0.7), rr(0.1, 0.8), d[2] * 0.7 + rr(-0.5, 0.5)]), L = rr(0.06, 0.105), e = add(add(q, dd, L), [0, 1, 0], L * 0.35); B.tube("crown", [q, add(q, dd, L * 0.55), e], [0.0075, 0.0055, 0.0025], 4, HD, twigP, { density: 0.7 }); leafAt("fireleaf", e, unit(add(dd, [0, 1, 0], 0.5)), HD, rr(0.045, 0.062)); if (k) leafAt("fireleaf", add(q, dd, L * 0.55), unit(add(dd, [0, 1, 0], -0.4)), HD, rr(0.036, 0.05)); }
    leafAt("fireleaf", P[11], unit([d[0] * 0.5, 1, d[2] * 0.4]), HD, rr(0.05, 0.068));
  }
  const flame = (q) => { const t = clamp((q.p[1] - 1.79) / 0.17); return { c: mixc([255, 236, 150], [255, 110, 26], t), e: mixc([150, 104, 44], [110, 34, 6], t), g: 60 }; };
  for (const [x, z, h, r] of [[0, 0, 0.17, 0.034], [0.034, -0.02, 0.12, 0.024], [-0.032, -0.03, 0.135, 0.024], [0.004, 0.036, 0.11, 0.022]]) B.tube("flame", spline([[x * 0.8, 1.775, -0.03 + z], [x, 1.80, -0.03 + z], [x * 1.3 + 0.008, 1.785 + h * 0.6, -0.035 + z], [x * 1.1 - 0.006, 1.785 + h, -0.03 + z]], 6), (t) => r * sin(PI * clamp(t * 0.8 + 0.16)) * (1 - t * 0.55), 6, HD, flame, { density: 0.7 });
  for (const s of [1, -1]) {
    B.tube("ears", [[s * 0.066, 1.640, 0.008], [s * 0.092, 1.662, -0.002], [s * 0.118, 1.700, -0.018], [s * 0.136, 1.742, -0.034]], [0.014, 0.016, 0.010, 0.0015], 5, HD, skinP, { squash: 0.5, density: 1 });
    // shoulder branches
    const w = { ["upperarm_" + (s > 0 ? "l" : "r")]: 0.65, ["clavicle_" + (s > 0 ? "l" : "r")]: 0.35 };
    for (let i = 0; i < 6; i++) { const a = -0.9 + i * 0.36, o = [s * (0.145 + 0.012 * i), 1.452, -0.055 + 0.02 * sin(i * 2)], d = unit([s * (0.45 + 0.13 * i), 0.95 - 0.10 * i, sin(a * 2) * 0.55]), L = rr(0.12, 0.17); const P = spline([add(o, d, -0.02), add(o, d, L * 0.4), add(add(o, d, L * 0.75), [0, 1, 0], 0.012), add(add(o, d, L), [0, 1, 0], 0.035)], 5); B.tube("shoulders", P, (t) => mix(0.0135, 0.003, t), 5, w, twigP, { density: 0.8 }); leafAt("fireleaf", P[5], unit(add(d, [0, 1, 0], 0.4)), w, rr(0.05, 0.066)); leafAt("fireleaf", P[3], unit(add(d, [rr(-1, 1), 0.2, rr(-1, 1)], 0.8)), w, rr(0.042, 0.056)); }
  }
  // leaf skirt in three rows, following the thighs a little less than the legs themselves
  // one leaf goes with one place on the hips, or its two edges would be pulled apart by the two legs
  const legw = (cx) => (p) => { const m = 0.72 * step(0.95, 0.66, p[1]), l = step(-0.10, 0.10, cx); return { pelvis: 1 - m, thigh_l: m * l, thigh_r: m * (1 - l) }; }, green = leafP("green"), brown = leafP("brown");
  [[0.80, 18, 0.24, 0.52, 0.22], [0.875, 18, 0.21, 0.50, 0.18], [0.965, 17, 0.19, 0.46, 0.15]].forEach(([y, n, L, , out], k) => { for (let i = 0; i < n; i++) { const a = 2 * PI * (i + k * 0.5) / n, d = [sin(a), 0, cos(a)], h = B.hit("body", [d[0] * 0.6, max(y, 0.9), -0.045 + d[2] * 0.6], [-d[0], 0, -d[2]]), rad = h ? Math.hypot(h.p[0], h.p[2] + 0.045) : 0.15, o = [d[0] * (rad + 0.010 + (2 - k) * 0.012), y + rr(-0.01, 0.01), -0.045 + d[2] * (rad + 0.010 + (2 - k) * 0.012)], l = L * rr(0.9, 1.12); B.leaf("skirt", o, unit([d[0] * out, -1, d[2] * out]), d, l, 0.092 * rr(0.95, 1.15), legw(d[0] * 0.17), (i + k) % 3 === 1 ? brown : green, { curl: rr(0.0, 0.12), density: 0.95, share: "skirt" + (i % 3) + k + ((i + k) % 3 === 1) }); } });
  for (let k = 0; k < 2; k++) root((t) => { const a = 2 * PI * t + k; return [[0, 0.972 + 0.014 * sin(a * 3 + k * 2), -0.045], [sin(a), 0, cos(a)]]; }, 20, 0.0125, 5, 0.9);

  // halberd in the right fist
  const hd = unit([-0.35, 0, 0.937]), g0 = [-0.712, 1.389, -0.03], at = (t) => add(g0, hd, t), HA = { hand_r: 1 }, up = [0, 1, 0], bx = unit(cross(up, hd)).map((x) => (x)), side = bx[0] < 0 ? bx : bx.map((x) => -x);
  const iron = (o = 0.5) => (q) => { const n = fbm(q.p[0] * 80, q.p[1] * 80, q.p[2] * 80, 3), ed = step(0.012, 0.002, q.edge); return { c: mixc(mixc([64, 52, 46], [142, 120, 104], n * 0.8 + q.n[1] * 0.1 + o * 0.2), [214, 200, 184], ed * 0.8), m: 140, g: 120 }; };
  B.lathe("shaft", g0, hd, [[-0.62, 0], [-0.60, 0.012], [-0.58, 0.016], [-0.55, 0.0125], [0.98, 0.0125], [0.985, 0]], 8, HA, (q) => { const n = fbm(q.uv[0] * 160, q.uv[1] * 14, 2, 3); return { c: mixc([58, 44, 38], [124, 98, 82], n), m: 60, g: 90 }; }, { density: 0.75 });
  for (const [t, L, r] of [[0.70, 0.05, 0.02], [0.99, 0.05, 0.02]]) B.lathe("iron", at(t), hd, [[-0.001, 0], [0, r * 0.8], [L * 0.25, r], [L * 0.75, r], [L, r * 0.8], [L + 0.001, 0]], 8, HA, iron(), { density: 0.7 });
  B.lathe("iron", at(1.03), hd, [[0, 0], [0.002, 0.012], [0.03, 0.02], [0.17, 0]], 4, HA, iron(1), { density: 0.8 });
  const blade = (c, r0, r1, a0, a1, th, n) => { const rows = []; for (let i = 0; i <= n; i++) { const t = i / n, a = mix(a0, a1, t), k = sin(PI * clamp(t, 0.02, 0.98)), o = r1, inn = mix(r1 - 0.006, r0, k ** 0.6), mid = mix(inn, o, 0.45), P = (r, z) => add(add(add(c, side, cos(a) * r), hd, sin(a) * r), up, z), h = th * (0.25 + 0.75 * k); rows.push([P(o, 0), P(mid, h), P(inn, h * 0.7), P(inn, -h * 0.7), P(mid, -h), P(o, 0)]); } B.sheet("blade", rows, HA, iron(1), { face: "out", density: 1 }); };
  blade(add(at(0.86), side, 0.005), 0.07, 0.255, -1.35, 1.35, 0.012, 14);
  B.block("blade", add(at(0.86), side, 0.055), [side.map((x) => x * 0.055), hd.map((x) => x * 0.035), up.map((x) => x * 0.009)], HA, iron(), { density: 0.8 });
  B.tube("blade", spline([add(at(0.86), side, 0.0), add(at(0.875), side, -0.06), add(at(0.85), side, -0.115), add(at(0.79), side, -0.145)], 6), (t) => mix(0.022, 0.003, t), 4, HA, iron(1), { squash: 0.45, density: 0.8 });

  // bark shield on the left forearm, its edges burning
  const g = 25 * PI / 180, Nn = [0, cos(g), sin(g)], sd = [0, -sin(g), cos(g)], UU = [-1, 0, 0], RR = sd.map((x) => -x), cen = add([0.53, 1.42, -0.05], Nn, 0.105), LA = { lowerarm_l: 1 };
  const OUT = [[0.05, 0.80], [-0.10, 1.0], [-0.24, 0.70], [-0.42, 0.88], [-0.55, 0.52], [-0.80, 0.62], [-0.84, 0.25], [-1.0, 0.08], [-0.86, -0.18], [-0.90, -0.42], [-0.62, -0.62], [-0.44, -0.90], [-0.26, -0.80], [-0.04, -1.0], [0.18, -0.82], [0.44, -0.86], [0.60, -0.55], [0.84, -0.46], [0.86, -0.12], [1.0, 0.14], [0.80, 0.34], [0.84, 0.66], [0.52, 0.62], [0.36, 0.94], [0.20, 0.68], [0.05, 0.80]];
  const hw = 0.25, hh = 0.42, pt = ([x, y], k, z) => add(add(add(cen, RR, x * k * hw), UU, y * k * hh), Nn, z - 0.045 * (x * k) ** 2), bump = (i, q) => 0.012 * (noise(i * 1.7, q * 3.1, 4) - 0.35);
  // planks of bark: long dark splits, a few of them still burning, and a rim on fire
  const shP = (back) => (q) => { const d = sub(q.p, cen), x = dot(d, RR), y = dot(d, UU), w = 0.018 * (fbm(x * 14, y * 7, 1, 3) - 0.5) + 0.05 * x * y, u = (x + w * 2) / 0.072, id = Math.floor(u), f = abs(u - id - 0.5) * 2, st = fbm(x * 130, y * 13, id * 3.7, 4), fl = fbm(x * 26, y * 9, id * 5.1, 3);
    let c = mixc([52, 32, 22], [150, 100, 66], st * 0.9 + (fl - 0.5) * 0.9 - 0.12 + noise(id * 1.9, 3, 1) * 0.2).map((v) => v * (back ? 0.65 : 1)); const sp = max(step(0.86, 0.97, f), step(0.055, 0.02, abs(fl - 0.44)) * 0.9); c = mixc(c, [20, 11, 8], sp * 0.92);
    const n = fbm(q.p[0] * 40, q.p[1] * 40, q.p[2] * 40, 3), hot = back ? 0 : sp * step(0.60, 0.72, fbm(x * 9, y * 6, 8, 2) + step(0.10, 0.02, q.edge) * 0.16), b = back ? 0 : step(0.020, 0.003, q.edge + (n - 0.5) * 0.03), e = max(hot, b);
    return { c: mixc(c, mixc([255, 104, 22], [255, 204, 108], n), e), e: [120, 52, 12].map((v) => v * e), g: mix(30, 80, e) }; };
  const K = [[0.001, 0.034], [0.35, 0.036], [0.7, 0.026], [1, 0.010]], uvp = (off) => (s, a) => { const i = Math.round(a * (OUT.length - 1)), k = K[Math.round(s * (K.length - 1))][0]; return [OUT[i][0] * k * hw + off, OUT[i][1] * k * hh]; };
  B.sheet("shield", K.map(([k, z], q) => OUT.map((o, i) => pt(o, k, z + (q === 1 || q === 2 ? bump(i % 25, q) * 1.6 : 0)))), LA, shP(false), { face: Nn, uv: uvp(0), density: 1.15 });
  B.sheet("shield", K.map(([k]) => OUT.map((o) => pt(o, k, -0.012))), LA, shP(true), { face: Nn.map((x) => -x), uv: uvp(0), density: 0.6 });
  B.sheet("shield", [OUT.map((o) => pt(o, 1, 0.010)), OUT.map((o) => pt(o, 1, -0.012))], LA, (q) => { const n = fbm(q.p[0] * 60, q.p[1] * 60, q.p[2] * 60, 2); return { c: mixc([210, 74, 18], [255, 176, 74], n), e: [96, 38, 8], g: 40 }; }, { face: "out", density: 0.7 });
  for (const x of [-0.08, 0.06]) B.sheet("shield", Array.from({ length: 6 }, (_, i) => { const a = PI * i / 5, c = add([0.53 + x, 1.418, -0.057], [0, 0, 0]); return [[-0.012, 0], [0.012, 0], [0.012, 0.006], [-0.012, 0.006], [-0.012, 0]].map(([u, v]) => add(add(add(c, [1, 0, 0], u), sd, cos(a) * (0.052 + v)), Nn, -sin(a) * (0.052 + v) + 0.0)); }).concat([]), LA, (q) => bark(q.p, [0, 0, 1], 0, 0.6), { face: "out", density: 0.6 });
}
