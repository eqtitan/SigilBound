// Texture-space spot fixes for a regenerated hero (HERO_PIPELINE.md P0): the generator paints marks the portrait does not
// have - a grey emblem smudge on a robe's back, grey-white flecks inside dark hair - that no geometry step removes. Each
// rule picks texels by WHERE they sit on the model (bone weight and a box in the GLB's bind-pose metres: y up, the hero
// faces +Z) and by colour, and paints them with the median colour of the clean texels in the same place (or a fixed
// colour), so nothing outside the rule changes and the UVs stay as they are.
//   node tex_fix.mjs HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg RULES.json [--debug MASK.png]
// RULES.json: [{ "name": "...", "bones": ["spine_03"], "box": { "x": [-1, 1], "y": [0, 1], "z": [1.3, 1.5] },
//                "not": { "x": [...], "y": [...], "z": [...] },                         (optional: a box left out, e.g. the face)
//                "bad": { "satMax": 0.25, "lumMin": 40, "lumMax": 255, "hueMin": 0, "hueMax": 45 },  which texels are faults
//                "good": { "satMin": 0.35 },                                            which texels give the fill colour
//                "rgb": [r, g, b] (optional: fill with this instead), "shift": [r, g, b] (optional: multiply every texel of
//                the place by this, after the fill: a hair colour moved toward the card),
//                "fill": "inpaint" (optional: the marked texels take the colours of the clean texels AROUND them, spread in by
//                repeated averaging, so cloth shading and folds carry on through the hole; Juno round 2: one median colour
//                left a flat dark rectangle on her back), "grow": n (mark n more texels round each mark: its soft rim) }]
//                "fill": "match", "ref": { "bones": [...], "bad": {...} } (optional: the marked texels are scaled channel by channel so
//                they take the ref texels' median colour at their own brightness: Odo's cream chest warmed to his orange arms, every
//                shade and mark kept; "ramp": S fades the change out toward saturation S)
// "bad" may also be a list of such conditions: a texel matching ANY of them is a fault (a light oval with dark strokes in it).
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
const hsl = (i) => { const r = D[i * 4] / 255, g = D[i * 4 + 1] / 255, b = D[i * 4 + 2] / 255, mx = Math.max(r, g, b), mn = Math.min(r, g, b), c = mx - mn;
  const h = c === 0 ? 0 : mx === r ? 60 * (((g - b) / c + 6) % 6) : mx === g ? 60 * ((b - r) / c + 2) : 60 * ((r - g) / c + 4);
  return { s: mx === 0 ? 0 : c / mx, h, l: 0.299 * D[i * 4] + 0.587 * D[i * 4 + 1] + 0.114 * D[i * 4 + 2] }; };
// a condition may also limit the hue: hueMin / hueMax in degrees (0 red, 30 orange, 60 yellow, 120 green)
const hueOk = (c, b) => b.hueMin === undefined || (c.h >= b.hueMin && c.h <= b.hueMax);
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
  const conds = Array.isArray(r.bad) ? r.bad : [r.bad || {}];
  const isBad = (i) => { const c = hsl(i); return conds.some((b) => c.s <= (b.satMax ?? 1) && c.s >= (b.satMin ?? 0) && c.l >= (b.lumMin ?? 0) && c.l <= (b.lumMax ?? 255) && hueOk(c, b)); };
  const good = place.filter((i) => !isBad(i) && hsl(i).s >= ((r.good || {}).satMin ?? 0));
  const med = (k) => { const a = Float64Array.from(good.map((i) => D[i * 4 + k])).sort(); return a.length ? a[a.length >> 1] : 128; };
  const fill = r.rgb || [med(0), med(1), med(2)];
  let bad = 0;
  if (r.fill === "inpaint") {
    const inPlace = new Uint8Array(N); for (const i of place) inPlace[i] = 1;
    const m = new Uint8Array(N); for (const i of place) if (isBad(i)) m[i] = 1;
    for (let g = 0; g < (r.grow || 0); g++) {   // grow the marks inside the place: their soft rims go too
      const add = [];
      for (const i of place) if (!m[i]) { const x = i % TW, y = (i / TW) | 0; if ((x > 0 && m[i - 1]) || (x < TW - 1 && m[i + 1]) || (y > 0 && m[i - TW]) || (y < TH - 1 && m[i + TW])) add.push(i); }
      for (const i of add) m[i] = 1;
    }
    const todo = place.filter((i) => m[i]); bad = todo.length;
    const C = new Float32Array(N * 3), known = new Uint8Array(N);
    for (let i = 0; i < N; i++) if (VI[i] >= 0 && !m[i]) { known[i] = 1; for (let k = 0; k < 3; k++) C[i * 3 + k] = out[i * 4 + k]; }
    // onion peel: each pass fills the marked texels that touch known ones with the mean of those neighbours (8-way), so the
    // fill comes in from every side of the hole and keeps the surrounding gradient; never reads across empty atlas space
    let left = todo.slice(), pass = 0;
    while (left.length && pass < 4000) {
      pass++; const done = [], rest = [];
      for (const i of left) {
        const x = i % TW, y = (i / TW) | 0; let s0 = 0, s1 = 0, s2 = 0, n = 0;
        for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
          if (!dx && !dy) continue; const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= TW || ny >= TH) continue;
          const j = ny * TW + nx; if (!known[j]) continue; s0 += C[j * 3]; s1 += C[j * 3 + 1]; s2 += C[j * 3 + 2]; n++;
        }
        if (n >= 2 || (n && pass > 50)) done.push([i, s0 / n, s1 / n, s2 / n]); else rest.push(i);
      }
      if (!done.length) break;
      for (const [i, a, b, c] of done) { C[i * 3] = a; C[i * 3 + 1] = b; C[i * 3 + 2] = c; known[i] = 1; }
      left = rest;
    }
    // three smoothing passes inside the hole only, so the peel rings do not show
    for (let s = 0; s < 3; s++) for (const i of todo) {
      const x = i % TW, y = (i / TW) | 0; let s0 = 0, s1 = 0, s2 = 0, n = 0;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) { const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= TW || ny >= TH) continue; const j = ny * TW + nx; if (!known[j]) continue; s0 += C[j * 3]; s1 += C[j * 3 + 1]; s2 += C[j * 3 + 2]; n++; }
      if (n) { C[i * 3] = s0 / n; C[i * 3 + 1] = s1 / n; C[i * 3 + 2] = s2 / n; }
    }
    for (const i of todo) { for (let k = 0; k < 3; k++) out[i * 4 + k] = Math.max(0, Math.min(255, Math.round(C[i * 3 + k]))); mask[i] = 1; }
    if (left.length) console.log(`  ${left.length} marked texels had no clean neighbour and kept their colour`);
  } else if (r.fill === "match") {
    const rset = new Set(r.ref.bones), rc = Array.isArray(r.ref.bad) ? r.ref.bad : [r.ref.bad || {}];
    const rIs = (i) => { const c = hsl(i); return rc.some((b) => c.s <= (b.satMax ?? 1) && c.s >= (b.satMin ?? 0) && c.l >= (b.lumMin ?? 0) && c.l <= (b.lumMax ?? 255) && hueOk(c, b)); };
    const ref = []; for (let i = 0; i < N; i++) if (VI[i] >= 0 && boneShare(VI[i], rset) >= 0.5 && rIs(i)) ref.push(i);
    const todo = place.filter(isBad); bad = todo.length;
    const md = (arr, k) => { const a = Float64Array.from(arr.map((i) => D[i * 4 + k])).sort(); return a.length ? a[a.length >> 1] : 1; };
    // luminance kept, colour taken from the ref median: every shade, fold and mark stays, only the hue and saturation move
    const rm = [0, 1, 2].map((k) => md(ref, k)), rl = 0.299 * rm[0] + 0.587 * rm[1] + 0.114 * rm[2];
    // "ramp": S: the full scale on the palest texels, fading to none at saturation S, so no edge forms between matched and kept skin
    const ramp = r.ramp ?? 0;
    for (const i of todo) {
      const w = ramp ? Math.min(1, Math.max(0, (ramp - hsl(i).s) / 0.2)) : 1, l = hsl(i).l;
      for (let k = 0; k < 3; k++) { const tg = rm[k] * l / Math.max(1, rl); out[i * 4 + k] = Math.max(0, Math.min(255, Math.round(D[i * 4 + k] + (tg - D[i * 4 + k]) * w))); }
      mask[i] = 1;
    }
    console.log("  match: ref colour " + rm.map(Math.round).join("/") + " from " + ref.length + " ref texels");
  } else for (const i of place) if (isBad(i)) { for (let k = 0; k < 3; k++) out[i * 4 + k] = fill[k]; mask[i] = 1; bad++; }
  if (r.shift) for (const i of place) for (let k = 0; k < 3; k++) out[i * 4 + k] = Math.max(0, Math.min(255, Math.round(out[i * 4 + k] * r.shift[k])));
  console.log(`tex_fix ${r.name}: ${place.length} texels in place, ${bad} ${r.fill === "inpaint" ? "filled from their surroundings" : r.fill === "match" ? "colour-matched" : "painted with " + fill.map(Math.round).join("/")}${r.shift ? ", shift " + r.shift.join("/") : ""}`);
}
fs.writeFileSync(outJpg, jpeg.encode({ data: out, width: TW, height: TH }, 92).data);
if (opt("--debug")) {
  const png = new PNG({ width: TW, height: TH });
  for (let i = 0; i < N; i++) { const m = mask[i]; png.data[i * 4] = m ? 255 : D[i * 4] * 0.3; png.data[i * 4 + 1] = m ? 0 : D[i * 4 + 1] * 0.3; png.data[i * 4 + 2] = m ? 255 : D[i * 4 + 2] * 0.3; png.data[i * 4 + 3] = 255; }
  fs.writeFileSync(opt("--debug"), PNG.sync.write(png));
}
