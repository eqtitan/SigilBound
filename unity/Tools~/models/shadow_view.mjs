// A hero as the BATTLE light draws it, offline: the hero shader's colour path plus the sun's real shadow map. The hero page
// ignores shadows (SigilCharacterPainted: studio light sets the shadow term to 1), so a self-shadow shows in battle only.
//
//   node shadow_view.mjs OUT.png HERO.glb[@ALBEDO.jpg] [more] [--clip NAME] [--u 0.3] [--az 0] [--el 4] [--zoom 7] [--cy 1.68]
//        [--sun PITCH,YAW ...] [--texel 0.008] [--bias 1] [--nbias 1] [--mode lit,shadow,albedo,skin,facing,flat] [--casters] [--box x0,y0,z0,x1,y1,z1]
//   --sun   Unity Euler angles of the light relative to a hero who faces +z (several: one column each)
//   --az    Unity camera azimuth, as in the clip tour (0 front, 50 left, -50 right, 55 battle front, -125 battle back)
//   --soft u0,v0,u1,v1,share: lift that share of the shadow inside a UV rect (shader _SoftShade, faded by the vertex colour's alpha: soft_fade.py)
//   --texel shadow map texel in metres (Medium, first cascade, close camera: about 0.008); biases as URP's asset
//   --tid PREFIX  also writes the triangle drawn at each pixel (int32, one file per picture)
//   --dusk  the clip tour's dusk light and the game's painterly ramp, which cuts soft shading into steps. A thin dark streak
//             on a smooth face is most likely a face shadow: look with --texel 0.002 and a high sun, e.g. --sun 68,112 (L506)
//   --edge N  strength of the game's edge light in lit pictures (default 0.45, 0 = off). A pale patch that comes and goes with it is a
//             surface direction turned away (L484)
//   --calmmark  the edge light keeps only the share in the mesh colour's blue (HeroModels.CalmMarkOf at 0, calm_mark.py)
//   --shape NAME  a face shape fully on (Blink, JawOpen, Smile, Frown): the shapes carry no directions of their own (L485)
//             several with weights: Blink,JawOpen:0.15 is the game's Dead face
//   --bones 2  move each point with its two strongest bones, as Low quality does: look at a Low model with it, or a fold that needs three
//             bones looks whole here and juts out in the game (Ansel's hip, L525)
//   --lift N   the battle lift on dark paint (midtone and dark lift), N = the share kept on cloth marked by dark_cloth.py (ClothLiftOf; 1 = none
//             marked). Without it dark cloth looks far darker here than in the game (L487)
//   --dark N, --mid N   with --lift: the hero's DarkLiftOf and MidLiftOf rows; --calm u0,v0,u1,v1,keep: his CalmEdgeOf row (glTF UV)
//   --mat      also draws the metal highlight and the glow from <HERO>_mat.png (R metal, G smoothness) and <HERO>_glow.png beside the
//             albedo. A pale hard-edged blotch on dark plate that goes away without it is the metal map, not the paint (L517)
//   --casters  lists, for shadowed face points turned to the sun inside --box, which mesh part casts the shadow
import fs from "fs";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { loadHero, skin, skinWorld } from "./tear_check.mjs";

const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : d; };
const valued = ["--clip", "--u", "--az", "--el", "--zoom", "--cy", "--sun", "--texel", "--bias", "--nbias", "--mode", "--box", "--size", "--tid", "--soft", "--edge", "--shape", "--bones", "--lift", "--glowcolor", "--dark", "--mid", "--calm"];
const pos = args.filter((a, i) => !a.startsWith("--") && !valued.includes(args[i - 1]));
const [out, ...specs] = pos;
const S = +opt("--size", 480), clip = opt("--clip", null), U = +opt("--u", 0.3), zoom = +opt("--zoom", 7), cyA = +opt("--cy", 1.68);
const suns = opt("--sun", "44,35").split(";").map((s) => s.split(",").map(Number));
const azs = opt("--az", "0").split(",").map(Number), el = +opt("--el", 4) * Math.PI / 180;
const TEX = +opt("--texel", 0.008), BIAS = +opt("--bias", 1), NBIAS = +opt("--nbias", 1), modes = opt("--mode", "lit").split(",");
const LIFT = opt("--lift", null) === null ? null : +opt("--lift", 1);
const box = opt("--box", null)?.split(",").map(Number);
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const norm = (v) => { const l = Math.hypot(...v) || 1; return v.map((x) => x / l); };
const ss = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const lin = (b) => { b /= 255; return b <= 0.04045 ? b / 12.92 : Math.pow((b + 0.055) / 1.055, 2.4); };
const srgb = (c) => 255 * Math.min(1, Math.max(0, c <= 0.0031308 ? c * 12.92 : 1.055 * Math.pow(c, 1 / 2.4) - 0.055));

function readMap(file) {   // a PNG map, 0..1, bilinear is not needed: nearest texel
  if (!fs.existsSync(file)) return null; const p = PNG.sync.read(fs.readFileSync(file));
  return (u, v, k) => p.data[(Math.min(p.height - 1, Math.floor((v - Math.floor(v)) * p.height)) * p.width + Math.min(p.width - 1, Math.floor((u - Math.floor(u)) * p.width))) * 4 + k] / 255;
}
const DARK = +opt("--dark", 1), MID = +opt("--mid", 1), calm = opt("--calm", null)?.split(",").map(Number);
const MAT = args.includes("--mat"), GLOWC = opt("--glowcolor", "1,0.144,0.0103").split(",").map(Number);   // linear element colour (flame #ff6a1a)
function readTex(file) {
  const d = jpeg.decode(fs.readFileSync(file), { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 }), w = d.width, h = d.height;
  const px = new Float32Array(w * h * 3); for (let i = 0; i < w * h; i++) for (let k = 0; k < 3; k++) px[i * 3 + k] = lin(d.data[i * 4 + k]);
  const bw = w >> 2, bh = h >> 2, bl = new Float32Array(bw * bh * 3);   // mip 2
  for (let y = 0; y < bh * 4; y++) for (let x = 0; x < bw * 4; x++) for (let k = 0; k < 3; k++) bl[((y >> 2) * bw + (x >> 2)) * 3 + k] += px[(y * w + x) * 3 + k] / 16;
  const at = (p, W, H, u, v, k) => {   // bilinear
    const x = (u - Math.floor(u)) * W - 0.5, y = (v - Math.floor(v)) * H - 0.5, x0 = Math.floor(x), y0 = Math.floor(y), fx = x - x0, fy = y - y0;
    const g = (a, b) => p[(Math.min(H - 1, Math.max(0, b)) * W + Math.min(W - 1, Math.max(0, a))) * 3 + k];
    return (g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx) * (1 - fy) + (g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx) * fy;
  };
  return { sharp: (u, v) => [0, 1, 2].map((k) => at(px, w, h, u, v, k)), blur: (u, v) => [0, 1, 2].map((k) => at(bl, bw, bh, u, v, k)) };
}
// welded parts (by position), so a caster can be named
function parts(h) {
  const id = new Map(), w = new Int32Array(h.nv), par = [];
  for (let v = 0; v < h.nv; v++) { const k = [0, 1, 2].map((c) => Math.round(h.P[v * 3 + c] * 1e5)).join(); if (!id.has(k)) { id.set(k, par.length); par.push(par.length); } w[v] = id.get(k); }
  const f = (a) => { while (par[a] !== a) a = par[a] = par[par[a]]; return a; };
  for (let t = 0; t < h.I.length; t += 3) { par[f(w[h.I[t]])] = f(w[h.I[t + 1]]); par[f(w[h.I[t + 1]])] = f(w[h.I[t + 2]]); }
  return (t) => f(w[h.I[t * 3]]);
}
function shapeOn(h, name) {   // move the mesh into one face shape at full strength
  if (!name) return;
  const j = h.j, mn = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined), me = j.meshes[j.nodes[mn].mesh], pr = me.primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count)[0];
  for (const part of name.split(",")) {
    const [nm, w] = part.split(":"), i = (me.extras?.targetNames || []).indexOf(nm); if (i < 0) throw new Error("no face shape " + nm);
    const d = j.acc(pr.targets[i].POSITION); h.P = Float64Array.from(h.P, (x, k) => x + d[k] * (w === undefined ? 1 : +w));
  }
}
function skinNormals(h, world, P) {   // the mesh's own normals, skinned
  const j = h.j, mn = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined);
  const pr = j.meshes[j.nodes[mn].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count)[0];
  const N = j.acc(pr.attributes.NORMAL), keep = h.P, q = Float64Array.from(keep, (x, i) => x + N[i] * 1e-3);
  h.P = q; const Q = skinWorld(h, world); h.P = keep;
  return { uv: j.acc(pr.attributes.TEXCOORD_0), fade: pr.attributes.COLOR_0 === undefined ? null : j.acc(pr.attributes.COLOR_0), N: Float64Array.from(Q, (x, i) => (x - P[i]) * 1e3) };
}
function shadowMap(h, P, N, L, k) {   // k: metres per mesh unit
  const tex = TEX / k, a = norm(cross([0, 1, 0], L)), b = cross(L, a), R = 1024, soft = 2.5;
  const D = new Float32Array(R * R).fill(-Infinity), T = new Int32Array(R * R).fill(-1), c = [P[h.I[0] * 3], 1.4, 0];
  const V = new Array(h.nv);
  for (let v = 0; v < h.nv; v++) {
    const n = norm([N[v * 3], N[v * 3 + 1], N[v * 3 + 2]]), inv = 1 - Math.min(1, Math.max(0, dot(n, L)));
    const p = [0, 1, 2].map((m) => P[v * 3 + m] - L[m] * BIAS * tex * soft - n[m] * inv * NBIAS * tex * soft - c[m]);
    V[v] = [dot(p, a) / tex + R / 2, dot(p, b) / tex + R / 2, dot(p, L)];
  }
  for (let t = 0; t < h.I.length; t += 3) {
    const A = V[h.I[t]], B = V[h.I[t + 1]], C = V[h.I[t + 2]], den = (B[1] - C[1]) * (A[0] - C[0]) + (C[0] - B[0]) * (A[1] - C[1]);
    if (den <= 1e-12) continue;   // back faces are culled in the shadow pass too
    for (let y = Math.max(0, Math.ceil(Math.min(A[1], B[1], C[1]) - 0.5)); y <= Math.min(R - 1, Math.max(A[1], B[1], C[1]) - 0.5); y++)
      for (let x = Math.max(0, Math.ceil(Math.min(A[0], B[0], C[0]) - 0.5)); x <= Math.min(R - 1, Math.max(A[0], B[0], C[0]) - 0.5); x++) {
        const l1 = ((B[1] - C[1]) * (x + 0.5 - C[0]) + (C[0] - B[0]) * (y + 0.5 - C[1])) / den, l2 = ((C[1] - A[1]) * (x + 0.5 - C[0]) + (A[0] - C[0]) * (y + 0.5 - C[1])) / den, l3 = 1 - l1 - l2;
        if (l1 < 0 || l2 < 0 || l3 < 0) continue;
        const z = l1 * A[2] + l2 * B[2] + l3 * C[2]; if (z > D[y * R + x]) { D[y * R + x] = z; T[y * R + x] = t / 3; }
      }
  }
  return (p) => {   // 5 x 5 tent, as URP's soft shadows
    const q = [0, 1, 2].map((m) => p[m] - c[m]), x = dot(q, a) / tex + R / 2, y = dot(q, b) / tex + R / 2, z = dot(q, L); let s = 0, w = 0, best = -1, bw = 0;
    for (let yy = Math.floor(y) - 2; yy <= Math.floor(y) + 2; yy++) for (let xx = Math.floor(x) - 2; xx <= Math.floor(x) + 2; xx++) {
      const k = Math.max(0, 2.5 - Math.abs(xx + 0.5 - x)) * Math.max(0, 2.5 - Math.abs(yy + 0.5 - y)); if (k <= 0 || xx < 0 || yy < 0 || xx >= R || yy >= R) continue;
      w += k; if (D[yy * R + xx] <= z) s += k; else if (k > bw) { bw = k; best = T[yy * R + xx]; }
    }
    return [w ? s / w : 1, best];
  };
}
function fewBones(h, n) {   // the game's Low quality moves each point with its two strongest bones only (Quality.cs skinWeights)
  if (n >= 4) return;
  for (let v = 0; v < h.W.length / 4; v++) { const o = [0, 1, 2, 3].sort((a, b) => h.W[v * 4 + b] - h.W[v * 4 + a]); let t = 0; o.forEach((k, i) => { if (i < n) t += h.W[v * 4 + k]; else h.W[v * 4 + k] = 0; }); for (let k = 0; k < 4; k++) h.W[v * 4 + k] /= t || 1; }
}
const MARK = args.includes("--calmmark"); const EDGE = +opt("--edge", 0.45);   // strength of the edge light in lit pictures; 0 = the paint and sun alone
const soft = opt("--soft", null)?.split(",").map(Number);   // u0,v0,u1,v1,share in glTF UV: HeroModels.SoftShadeOf
const cols = []; for (const s of suns) for (const a of azs) for (const m of modes) cols.push([s, a, m]);
const W = cols.length * S, img = new PNG({ width: W, height: specs.length * S });
specs.forEach((spec, row) => {
  const [file, alb] = spec.split("@"), h = loadHero(file), _ = shapeOn(h, opt("--shape", null)), _b = fewBones(h, +opt("--bones", 4)), T = readTex(alb || file.replace(/\.glb$/, "_albedo.jpg")), base = (alb || file).replace(/(_albedo\.jpg|\.glb)$/, ""), mMat = MAT ? readMap(base + "_mat.png") : null, mGlow = MAT ? readMap(base + "_glow.png") : null;
  const { pos: P, world } = skin(h, clip, U), { uv, N, fade } = skinNormals(h, world, P), k = 1.85 / (skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6), part = parts(h);
  const hd = world[h.headIdx], look = clip ? [hd[12], hd[13] + (cyA - (skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6)), hd[14]] : [0, cyA, 0];
  cols.forEach(([[pitch, yaw], azU, mode], ci) => {
    const pr = pitch * Math.PI / 180, yr = yaw * Math.PI / 180, L = [Math.sin(yr) * Math.cos(pr), Math.sin(pr), -Math.cos(yr) * Math.cos(pr)];   // toward the light, x mirrored from Unity
    const sh = shadowMap(h, P, N, L, k), az = -azU * Math.PI / 180;
    const fwd = [-Math.sin(az) * Math.cos(el), -Math.sin(el), -Math.cos(az) * Math.cos(el)], right = norm(cross(fwd, [0, 1, 0])), up = cross(right, fwd);
    const scl = S / 2.3 * zoom, zb = new Float64Array(S * S).fill(Infinity), sv = new Array(h.nv), who = new Map();
    for (let v = 0; v < h.nv; v++) { const p = [0, 1, 2].map((m) => P[v * 3 + m] - look[m]); sv[v] = [S / 2 + dot(p, right) * scl, S / 2 - dot(p, up) * scl, dot(p, fwd)]; }
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const o = ((row * S + y) * W + ci * S + x) * 4; img.data[o] = 74; img.data[o + 1] = 52; img.data[o + 2] = 52; img.data[o + 3] = 255; }
    const tidF = opt("--tid", null), tid = new Int32Array(S * S).fill(-1);
    for (let t = 0; t < h.I.length; t += 3) {
      const [A, B, C] = [h.I[t], h.I[t + 1], h.I[t + 2]], a = sv[A], b = sv[B], c = sv[C], den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]);
      if (den >= -1e-9) continue;
      for (let y = Math.max(0, Math.floor(Math.min(a[1], b[1], c[1]))); y <= Math.min(S - 1, Math.ceil(Math.max(a[1], b[1], c[1]))); y++) for (let x = Math.max(0, Math.floor(Math.min(a[0], b[0], c[0]))); x <= Math.min(S - 1, Math.ceil(Math.max(a[0], b[0], c[0]))); x++) {
        const l1 = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / den, l2 = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / den, l3 = 1 - l1 - l2;
        if (l1 < 0 || l2 < 0 || l3 < 0) continue; const z = l1 * a[2] + l2 * b[2] + l3 * c[2]; if (z >= zb[y * S + x]) continue; zb[y * S + x] = z; if (tidF) tid[y * S + x] = t / 3;
        const mix = (X, m, s) => l1 * X[A * s + m] + l2 * X[B * s + m] + l3 * X[C * s + m], p = [0, 1, 2].map((m) => mix(P, m, 3)), n = norm([0, 1, 2].map((m) => mix(N, m, 3)));
        const u = mix(uv, 0, 2), v = mix(uv, 1, 2), al0 = T.sharp(u, v), bl = T.blur(u, v), lm = (q) => 0.2126 * q[0] + 0.7152 * q[1] + 0.0722 * q[2];
        const ev = bl.map((q) => q * lm(al0) / Math.max(lm(bl), 1e-4)), g = ev.map((q) => Math.sqrt(Math.min(1, q))), mx = Math.max(...g), mn = Math.min(...g), d = mx - mn, sat = d / (mx + 1e-5);
        let hue = d < 1e-5 ? 0 : mx === g[0] ? ((g[1] - g[2]) / d) / 6 : mx === g[1] ? (2 + (g[2] - g[0]) / d) / 6 : (4 + (g[0] - g[1]) / d) / 6; hue = Math.abs(hue - Math.round(hue));
        const sk = (1 - ss(0.06, 0.10, hue)) * ss(0.18, 0.28, sat) * (1 - ss(0.62, 0.75, sat)) * ss(0.38, 0.5, mx);
        const ck0 = LIFT === null ? 1 : fade ? LIFT + (1 - LIFT) * mix(fade, 1, 4) : 1, ck = ck0 * DARK;
        if (LIFT !== null) { const l = Math.max(lm(al0), 1e-4), lt = l + 0.17 * ck0 * MID * Math.min(1, Math.max(0, 1 - l / 0.25)) * 0.25, ls = Math.min(lt / l, 3), up = 1 + ck * (1 - ss(0.012, 0.07, lt)) * (Math.min(2.8, Math.max(1, 0.05 / lt)) - 1); for (let m = 0; m < 3; m++) al0[m] = (al0[m] * ls + lt - l * ls) * up; }
        const [s1, cast] = sh(p), s0 = soft && u >= soft[0] && u <= soft[2] && v >= soft[1] && v <= soft[3] ? s1 + (1 - s1) * soft[4] * (fade ? mix(fade, 3, 4) : 1) : s1, atten = 1 - 0.82 * (1 - s0), ndl = dot(n, L), w0 = Math.min(1, Math.max(0, (ndl + 0.35) / 1.35)), wr = args.includes("--dusk") ? 0.65 * w0 + 0.35 * (0.05 + 0.45 * ss(0.03, 0.17, w0) + 0.42 * ss(0.42, 0.6, w0) + 0.08 * ss(0.86, 0.98, w0)) : w0, sw = Math.min(1, Math.max(0, (ndl + 0.5) / 1.5));
        if (args.includes("--casters") && s0 < 0.5 && ndl > 0.1 && cast >= 0 && (!box || p.every((q, m) => q > box[m] && q < box[m + 3]))) { const id = part(cast); const e = who.get(id) || [0, [0, 0, 0]]; e[0]++; for (let m = 0; m < 3; m++) e[1][m] += (P[h.I[cast * 3] * 3 + m] - e[1][m]) / e[0]; who.set(id, e); }
        const dusk = args.includes("--dusk"), Lc = dusk ? [1.7, 1.0, 0.57] : [1.7, 1.55, 1.3], amb = dusk ? [0.24, 0.13, 0.14] : [0.42, 0.36, 0.42], o = ((row * S + y) * W + ci * S + x) * 4;
        const nv = Math.min(1, Math.max(0, -dot(n, fwd))), dkE = ck * (1 - ss(0.02, 0.09, lm(al0))) * ss(0.45, 0.85, 1 - nv), br = 1 - 0.7 * Math.min(1, lm(al0) * 1.5);   // the game's two edge lights: they take no baked shade and no shadow
        const eK = EDGE * 0.6 * ss(0.45, 0.95, 1 - nv) * Math.min(1, Math.max(0, ndl + 0.35)), eR = EDGE > 0 ? 0.35 * ss(0.55, 0.93, 1 - nv) * (0.4 + 0.6 * Math.min(1, Math.max(0, n[1] + 0.4))) * (1 + 2.2 * dkE) * br : 0, cm = calm && u >= calm[0] && u <= calm[2] && v >= calm[1] && v <= calm[3] ? 1 + (calm[4] - 1) * ss(0.2, 0.6, 1 - nv) : MARK && fade ? 1 + (mix(fade, 2, 4) - 1) * ss(0.2, 0.6, 1 - nv) : 1, edge = [0.62, 0.5, 1].map((q, m) => (Lc[m] * eK + q * eR) * cm);
        const mt = mMat ? mMat(u, v, 0) : 0, hv = norm([0, 1, 2].map((m) => L[m] - fwd[m])), nh = Math.min(1, Math.max(0, dot(n, hv))), smM = Math.max(mMat ? mMat(u, v, 1) * 0.5 : 0, 0.55);
        const specM = ss(0.3, 0.55, Math.pow(nh, 2 ** (2 + smM * 5))) * 2 * Math.min(1, Math.max(0, ndl * 4)) * atten, gl = mGlow ? Math.min(1, mGlow(u, v, 0) * 2) * 2.2 : 0;   // shader: kMetalSpec, kMetalLift; HdMaterial's glow gain
        const metal = [0, 1, 2].map((m) => (al0[m] * 0.4 + Math.sqrt(Math.min(1, al0[m])) * 0.6) * mt * Lc[m] * specM + gl * GLOWC[m]);
        for (let m = 0; m < 3; m++) {
          const cl = mode === "albedo" ? al0[m] : mode === "shadow" ? s0 : mode === "skin" ? sk : mode === "facing" ? Math.max(0, -dot(n, fwd)) : mode === "flat" ? Math.max(0, -dot(norm(cross([0, 1, 2].map((q) => P[B * 3 + q] - P[A * 3 + q]), [0, 1, 2].map((q) => P[C * 3 + q] - P[A * 3 + q]))), fwd)) : al0[m] * (1 - mt * 0.85) * Lc[m] * wr * atten + metal[m] + sk * al0[m] * Lc[m] * [0.5, 0.2, 0.1][m] * Math.max(0, sw - Math.max(0, ndl)) * 3 * atten + al0[m] * amb[m] + edge[m];
          img.data[o + m] = mode === "shadow" || mode === "skin" || mode === "facing" || mode === "flat" ? 255 * cl : srgb(cl);
        }
      }
    }
    if (tidF) fs.writeFileSync(`${tidF}_${row}_${ci}.i32`, Buffer.from(tid.buffer));
    if (args.includes("--casters")) console.log(`${file.split("/").pop()} sun ${pitch},${yaw} az ${azU}: ` + [...who].sort((a, b) => b[1][0] - a[1][0]).slice(0, 6).map(([i, e]) => `part ${i} ${e[0]} px at ${e[1].map((q) => q.toFixed(2))}`).join("; "));
  });
});
fs.writeFileSync(out, PNG.sync.write(img)); console.log("wrote " + out);
