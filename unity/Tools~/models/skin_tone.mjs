// Even out the painted skin on named bones of a regenerated hero (HERO_PIPELINE.md P0): an image-to-3D texture can
// carry marks the portrait does not have - small dark dots on the upper arms that read as extra nipples, and arm tops
// as pale as the chest (Odo's seventh review). This works in texture space, on skin-coloured texels only, with a
// strength equal to the vertices' weight on the named bones, so it fades out where the arm meets the trunk:
//   - small dark spots (darker than the skin around them, up to --spot texels) are replaced by the surrounding skin;
//   - texels lighter than the bones' median skin are pulled toward it (--pale, 0 = leave, 1 = flatten).
//   node skin_tone.mjs HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg --bones upperarm_l,upperarm_r [--pale 0.65] [--spot 2500] [--debug MASK.png]
import fs from "node:fs";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { loadAll } from "./solid_check.mjs";

const argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const [glb, inJpg, outJpg] = argv;
const bones = new Set(opt("--bones", "upperarm_l,upperarm_r").split(","));
const PALE = +opt("--pale", 0.65), SPOT = +opt("--spot", 2500), R = +opt("--radius", 28);

const h = loadAll(glb);
const im = jpeg.decode(fs.readFileSync(inJpg), { useTArray: true, maxMemoryUsageInMB: 1024 });
const { width: TW, height: TH, data: D } = im;

// per-vertex strength = weight on the named bones
const str = new Float32Array(h.nv);
for (let v = 0; v < h.nv; v++) { let s = 0; for (let k = 0; k < 4; k++) if (bones.has(h.names[h.joints[h.J[v * 4 + k]]])) s += h.W[v * 4 + k]; str[v] = s; }

// rasterise the strength into texture space
const S = new Float32Array(TW * TH);
for (let f = 0; f < h.I.length; f += 3) {
  const a = h.I[f], b = h.I[f + 1], c = h.I[f + 2];
  if (!h.onTex[a] || Math.max(str[a], str[b], str[c]) <= 0) continue;
  const ax = h.UV[a * 2] * TW, ay = h.UV[a * 2 + 1] * TH, bx = h.UV[b * 2] * TW, by = h.UV[b * 2 + 1] * TH, cx = h.UV[c * 2] * TW, cy = h.UV[c * 2 + 1] * TH;
  const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-9) continue;
  const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx)) - 1), x1 = Math.min(TW - 1, Math.ceil(Math.max(ax, bx, cx)) + 1);
  const y0 = Math.max(0, Math.floor(Math.min(ay, by, cy)) - 1), y1 = Math.min(TH - 1, Math.ceil(Math.max(ay, by, cy)) + 1);
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5;
    let u = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, v = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, w = 1 - u - v;
    const e = -0.75 / Math.sqrt(Math.abs(den));   // a small margin so chart borders are covered
    if (u < e || v < e || w < e) continue;
    u = Math.max(0, u); v = Math.max(0, v); w = Math.max(0, w); const n = u + v + w;
    const s = (u * str[a] + v * str[b] + w * str[c]) / n;
    if (s > S[y * TW + x]) S[y * TW + x] = s;
  }
}
const ramp = (x, a, b) => Math.min(1, Math.max(0, (x - a) / (b - a)));
const lum = (i) => 0.299 * D[i * 4] + 0.587 * D[i * 4 + 1] + 0.114 * D[i * 4 + 2];
// skin: warm, red over green over blue, not dark
const isSkin = (i) => { const r = D[i * 4], g = D[i * 4 + 1], b = D[i * 4 + 2]; return r > 105 && r > g + 18 && g > b + 6 && r - b > 40; };
const N = TW * TH, skin = new Uint8Array(N); const idx = [];
for (let i = 0; i < N; i++) if (S[i] > 0.15 && isSkin(i)) { skin[i] = 1; idx.push(i); }
if (idx.length < 500) { console.error(`skin_tone: only ${idx.length} skin texels on ${[...bones].join(",")}`); process.exit(1); }
const med = (arr) => { const s = Float64Array.from(arr).sort(); return s[s.length >> 1]; };
const M = [0, 1, 2].map((c) => med(idx.map((i) => D[i * 4 + c]))), Ml = 0.299 * M[0] + 0.587 * M[1] + 0.114 * M[2];

// the surrounding skin: a box blur of the skin texels only (two passes, summed-area tables)
function field() {
  const sat = [0, 1, 2, 3].map(() => new Float64Array((TW + 1) * (TH + 1)));
  for (let y = 0; y < TH; y++) for (let x = 0; x < TW; x++) {
    const i = y * TW + x, k = (y + 1) * (TW + 1) + x + 1, on = skin[i] && lum(i) > Ml - 22;   // leave the dark marks out of the average
    for (let c = 0; c < 4; c++) sat[c][k] = (on ? (c < 3 ? D[i * 4 + c] : 1) : 0) + sat[c][k - 1] + sat[c][k - TW - 1] - sat[c][k - TW - 2];
  }
  return (x, y) => {
    const x0 = Math.max(0, x - R), x1 = Math.min(TW, x + R + 1), y0 = Math.max(0, y - R), y1 = Math.min(TH, y + R + 1);
    const q = (c) => sat[c][y1 * (TW + 1) + x1] - sat[c][y0 * (TW + 1) + x1] - sat[c][y1 * (TW + 1) + x0] + sat[c][y0 * (TW + 1) + x0];
    const n = q(3); return n < 12 ? M : [q(0) / n, q(1) / n, q(2) / n];
  };
}
const F = field();

// dark spots: skin-mask texels (any colour: a painted dot is brown) clearly darker than the skin around them, small
const dark = new Uint8Array(N);
for (let i = 0; i < N; i++) {
  if (S[i] <= 0.15) continue;
  const r = D[i * 4], g = D[i * 4 + 1], b = D[i * 4 + 2];
  if (!(r > g && g >= b - 4 && r > 70)) continue;                     // warm only: never cloth, strap or bracer
  const f = F(i % TW, (i / TW) | 0), fl = 0.299 * f[0] + 0.587 * f[1] + 0.114 * f[2];
  if (lum(i) < fl - 20) dark[i] = 1;
}
const comp = new Int32Array(N).fill(-1); let spots = 0, spotTexels = 0; const fix = new Uint8Array(N);
for (let s = 0; s < N; s++) {
  if (!dark[s] || comp[s] >= 0) continue;
  const q = [s]; comp[s] = s; let touchesNonSkin = 0;
  for (let k = 0; k < q.length; k++) {
    const i = q[k], x = i % TW, y = (i / TW) | 0;
    for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
      const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= TW || ny >= TH) continue;
      const n = ny * TW + nx;
      if (dark[n]) { if (comp[n] < 0) { comp[n] = s; q.push(n); } }
      else if (!skin[n]) touchesNonSkin++;
    }
  }
  // a mark that sits inside skin (a dot), not the shadow line where skin meets cloth or a chart border
  if (q.length <= SPOT && q.length >= 6 && touchesNonSkin < q.length * 0.25) { spots++; spotTexels += q.length; for (const i of q) fix[i] = 1; }
}
// grow the fix by 3 texels so the soft rim of each dot goes too
for (let pass = 0; pass < 3; pass++) {
  const g = Uint8Array.from(fix);
  for (let y = 1; y < TH - 1; y++) for (let x = 1; x < TW - 1; x++) { const i = y * TW + x; if (!fix[i] && S[i] > 0.15 && (fix[i - 1] || fix[i + 1] || fix[i - TW] || fix[i + TW])) g[i] = 1; }
  fix.set(g);
}

let pale = 0; const out = Uint8Array.from(D);
for (let i = 0; i < N; i++) {
  if (S[i] <= 0.15) continue;
  const k = ramp(S[i], 0.15, 0.6); let c = [D[i * 4], D[i * 4 + 1], D[i * 4 + 2]];
  if (fix[i]) { const f = F(i % TW, (i / TW) | 0); c = c.map((v, n) => v + (f[n] - v) * k); }
  const l = 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2];
  if ((skin[i] || fix[i]) && l > Ml + 4 && PALE > 0) {
    // lighter than the arm's own skin: toward the median colour, keeping a share of the light
    const tl = Ml + (l - Ml) * (1 - PALE), t = M.map((v) => v * tl / Ml), a = k * ramp(l, Ml + 4, Ml + 16);
    c = c.map((v, n) => v + (t[n] - v) * a); pale++;
  }
  for (let n = 0; n < 3; n++) out[i * 4 + n] = Math.max(0, Math.min(255, Math.round(c[n])));
}
fs.writeFileSync(outJpg, jpeg.encode({ data: out, width: TW, height: TH }, 92).data);
if (opt("--debug")) {
  const png = new PNG({ width: TW, height: TH });
  for (let i = 0; i < N; i++) { const s = S[i] > 0.15 ? 1 : 0.25; png.data[i * 4] = fix[i] ? 255 : D[i * 4] * s; png.data[i * 4 + 1] = fix[i] ? 0 : D[i * 4 + 1] * s; png.data[i * 4 + 2] = fix[i] ? 255 : D[i * 4 + 2] * s; png.data[i * 4 + 3] = 255; }
  fs.writeFileSync(opt("--debug"), PNG.sync.write(png));
}
console.log(`skin_tone: ${[...bones].join(",")} - ${idx.length} skin texels, median ${M.map(Math.round).join("/")}, ${spots} dark spots (${spotTexels} texels) painted out, ${pale} light texels toned`);
