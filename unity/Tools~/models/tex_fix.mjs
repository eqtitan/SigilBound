// Texture-space spot fixes for a regenerated hero (HERO_PIPELINE.md P0): the generator paints marks the portrait does not
// have - a grey emblem smudge on a robe's back, grey-white flecks inside dark hair - that no geometry step removes. Each
// rule picks texels by WHERE they sit on the model (bone weight and a box in the GLB's bind-pose metres: y up, the hero
// faces +Z) and by colour, and paints them with the median colour of the clean texels in the same place (or a fixed
// colour), so nothing outside the rule changes and the UVs stay as they are.
//   node tex_fix.mjs HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg RULES.json [--debug MASK.png]
// RULES.json: [{ "name": "...", "bones": ["spine_03"], "box": { "x": [-1, 1], "y": [0, 1], "z": [1.3, 1.5] },
//                "not": { "x": [...], "y": [...], "z": [...] },                         (optional: a box left out, e.g. the face)
//                "bad": { "satMax": 0.25, "lumMin": 40, "lumMax": 255 },               which texels are faults
//                "good": { "satMin": 0.35 },                                            which texels give the fill colour
//                "rgb": [r, g, b] (optional: fill with this instead), "shift": [r, g, b] (optional: multiply every texel of
//                the place by this, after the fill: a hair colour moved toward the card) }]
import fs from "node:fs";
import jpeg from "jpeg-js";
import { PNG } from "pngjs";
import { loadAll } from "./solid_check.mjs";

const argv = process.argv.slice(2);
const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const [glb, inJpg, outJpg, rulesFile] = argv;
const rules = JSON.parse(fs.readFileSync(rulesFile, "utf8"));
const h = loadAll(glb);
const im = jpeg.decode(fs.readFileSync(inJpg), { useTArray: true, maxMemoryUsageInMB: 1024 });
const { width: TW, height: TH, data: D } = im;
const N = TW * TH;

// texel -> bind-pose position and vertex index of the nearest corner (for bone weights), rasterised from the UV layout
const PX = new Float32Array(N * 3).fill(NaN), VI = new Int32Array(N).fill(-1);
for (let f = 0; f < h.I.length; f += 3) {
  const a = h.I[f], b = h.I[f + 1], c = h.I[f + 2];
  if (!h.onTex[a]) continue;
  const ax = h.UV[a * 2] * TW, ay = h.UV[a * 2 + 1] * TH, bx = h.UV[b * 2] * TW, by = h.UV[b * 2 + 1] * TH, cx = h.UV[c * 2] * TW, cy = h.UV[c * 2 + 1] * TH;
  const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-9) continue;
  const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx)) - 1), x1 = Math.min(TW - 1, Math.ceil(Math.max(ax, bx, cx)) + 1);
  const y0 = Math.max(0, Math.floor(Math.min(ay, by, cy)) - 1), y1 = Math.min(TH - 1, Math.ceil(Math.max(ay, by, cy)) + 1);
  const e = -0.75 / Math.sqrt(Math.abs(den));
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5;
    let u = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, v = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, w = 1 - u - v;
    if (u < e || v < e || w < e) continue;
    u = Math.max(0, u); v = Math.max(0, v); w = Math.max(0, w); const n = u + v + w; u /= n; v /= n; w /= n;
    const i = y * TW + x; if (VI[i] >= 0) continue;
    for (let k = 0; k < 3; k++) PX[i * 3 + k] = u * h.P[a * 3 + k] + v * h.P[b * 3 + k] + w * h.P[c * 3 + k];
    VI[i] = u >= v && u >= w ? a : v >= w ? b : c;
  }
}
const hsl = (i) => { const r = D[i * 4] / 255, g = D[i * 4 + 1] / 255, b = D[i * 4 + 2] / 255, mx = Math.max(r, g, b), mn = Math.min(r, g, b); return { s: mx === 0 ? 0 : (mx - mn) / mx, l: 0.299 * D[i * 4] + 0.587 * D[i * 4 + 1] + 0.114 * D[i * 4 + 2] }; };
const inBox = (i, bx) => bx && ["x", "y", "z"].every((k, n) => !bx[k] || (PX[i * 3 + n] >= bx[k][0] && PX[i * 3 + n] <= bx[k][1]));
const boneShare = (v, set) => { let s = 0; for (let k = 0; k < 4; k++) if (set.has(h.names[h.joints[h.J[v * 4 + k]]])) s += h.W[v * 4 + k]; return s; };
const out = Uint8Array.from(D), mask = new Uint8Array(N);
for (const r of rules) {
  const set = new Set(r.bones || []);
  const place = [];
  for (let i = 0; i < N; i++) {
    if (VI[i] < 0) continue;
    if (set.size && boneShare(VI[i], set) < 0.5) continue;
    if (r.box && !inBox(i, r.box)) continue;
    if (r.not && inBox(i, r.not)) continue;
    place.push(i);
  }
  const isBad = (i) => { const c = hsl(i), b = r.bad || {}; return c.s <= (b.satMax ?? 1) && c.l >= (b.lumMin ?? 0) && c.l <= (b.lumMax ?? 255); };
  const good = place.filter((i) => !isBad(i) && hsl(i).s >= ((r.good || {}).satMin ?? 0));
  const med = (k) => { const a = Float64Array.from(good.map((i) => D[i * 4 + k])).sort(); return a.length ? a[a.length >> 1] : 128; };
  const fill = r.rgb || [med(0), med(1), med(2)];
  let bad = 0;
  for (const i of place) {
    if (isBad(i)) { for (let k = 0; k < 3; k++) out[i * 4 + k] = fill[k]; mask[i] = 1; bad++; }
    if (r.shift) for (let k = 0; k < 3; k++) out[i * 4 + k] = Math.max(0, Math.min(255, Math.round(out[i * 4 + k] * r.shift[k])));
  }
  console.log(`tex_fix ${r.name}: ${place.length} texels in place, ${bad} painted with ${fill.map(Math.round).join("/")}${r.shift ? ", shift " + r.shift.join("/") : ""}`);
}
fs.writeFileSync(outJpg, jpeg.encode({ data: out, width: TW, height: TH }, 92).data);
if (opt("--debug")) {
  const png = new PNG({ width: TW, height: TH });
  for (let i = 0; i < N; i++) { const m = mask[i]; png.data[i * 4] = m ? 255 : D[i * 4] * 0.3; png.data[i * 4 + 1] = m ? 0 : D[i * 4 + 1] * 0.3; png.data[i * 4 + 2] = m ? 255 : D[i * 4 + 2] * 0.3; png.data[i * 4 + 3] = 255; }
  fs.writeFileSync(opt("--debug"), PNG.sync.write(png));
}
