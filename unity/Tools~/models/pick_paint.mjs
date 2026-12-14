// Repaint the faces a reviewer points at (hero pipeline P4, regen worker A, 2026-12-05).
// A review names a fault by picture and pixel ("pale flap at his right temple, closeup/face.png 250,270"). A box in model
// space catches the wrong faces (Wynn: a box round that flap painted his forehead brown). This tool takes the SAME view
// the picture was rendered with (project_paint.mjs render, the VIEW.json beside the picture) and the pixel discs, finds
// the triangles seen inside them (front faces, nearest surface), and gives every texel of those triangles the target
// colour at the texel's own relative lightness, so a stray flap of mesh in the hair reads as a lock of hair.
//   node pick_paint.mjs HERO ALBEDO_IN ALBEDO_OUT --colour R,G,B VIEW=az,el,cx,cy,cz,half@x,y,r[@x,y,r ...] [VIEW=...]
//     x, y, r in pixels of a 1024 px render of that view. [--lo 0.7] [--hi 1.15] relative-lightness band kept.
//     [--vmax V]  only texels whose max channel is under V (0-255)
//     [--only pale|dark|skin|grey]  (grey: pale and near-grey, saturation under 0.2)  of the picked triangles' texels, change only the ones brighter than / darker than the
//     target colour, or the skin-toned ones (red well above blue, not dark), so paint already right is left alone
// Writes ALBEDO_OUT (JPEG q95); run compress-textures.py afterwards.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import jpeg from "jpeg-js";
import { skin } from "./tear_check.mjs";
import { loadAll } from "./solid_check.mjs";
import { cameraOf, raster, readImage } from "./project_paint.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const vals = new Set(["--colour", "--lo", "--hi", "--only", "--greysat", "--vmax"].map((k) => opt(k)).filter(Boolean));
const [hero, src, dst, ...views] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
const col = opt("--colour").split(",").map(Number), lo = +opt("--lo", 0.7), hi = +opt("--hi", 1.15), only = opt("--only", "");
const h = loadAll(path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`)), P = skin(h, null, 0).pos, alb = readImage(src);
const W = 1024, tris = new Set();
for (const v of views) {
  const [cam0, ...discs] = v.slice(v.indexOf("=") + 1).split("@");
  const [az, el, cx, cy, cz, half] = cam0.split(",").map(Number), r = raster(h, P, cameraOf(az, el, [cx, cy, cz], half, W, W));
  for (const d of discs) { const [x, y, rad] = d.split(",").map(Number);
    for (let yy = Math.max(0, y - rad); yy <= Math.min(W - 1, y + rad); yy++) for (let xx = Math.max(0, x - rad); xx <= Math.min(W - 1, x + rad); xx++)
      if ((xx - x) ** 2 + (yy - y) ** 2 <= rad * rad && r.id[yy * W + xx] >= 0) tris.add(r.id[yy * W + xx]); }
}
const cmax = Math.max(...col); let n = 0; const greySat = +opt("--greysat", 0.2); const vmaxAbs = +opt("--vmax", 0);   // --only grey: saturation limit
// --own-median: lightness relative to the median value of the picked texels themselves (soft shading kept on a dark patch)
const own = argv.includes("--own-median"); let ownMed = cmax;
if (own) { const vs = []; for (const t of tris) { const v0 = h.I[t * 3], o = (Math.min(alb.h - 1, Math.floor(h.UV[v0*2+1] * alb.h)) * alb.w + Math.min(alb.w - 1, Math.floor(h.UV[v0*2] * alb.w))) * 4; vs.push(Math.max(alb.d[o], alb.d[o+1], alb.d[o+2])); } vs.sort((x, y) => x - y); ownMed = vs[vs.length >> 1] || cmax; }
for (const t of tris) {
  const [A, B, C] = [h.I[t * 3], h.I[t * 3 + 1], h.I[t * 3 + 2]];
  const u = [A, B, C].map((v) => [h.UV[v * 2] * alb.w, h.UV[v * 2 + 1] * alb.h]);
  const x0 = Math.max(0, Math.floor(Math.min(...u.map((q) => q[0])) - 1)), x1 = Math.min(alb.w - 1, Math.ceil(Math.max(...u.map((q) => q[0])) + 1));
  const y0 = Math.max(0, Math.floor(Math.min(...u.map((q) => q[1])) - 1)), y1 = Math.min(alb.h - 1, Math.ceil(Math.max(...u.map((q) => q[1])) + 1));
  const den = (u[1][1] - u[2][1]) * (u[0][0] - u[2][0]) + (u[2][0] - u[1][0]) * (u[0][1] - u[2][1]); if (Math.abs(den) < 1e-9) continue;
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const px = x + 0.5, py = y + 0.5;
    const l1 = ((u[1][1] - u[2][1]) * (px - u[2][0]) + (u[2][0] - u[1][0]) * (py - u[2][1])) / den, l2 = ((u[2][1] - u[0][1]) * (px - u[2][0]) + (u[0][0] - u[2][0]) * (py - u[2][1])) / den;
    if (l1 < -0.15 || l2 < -0.15 || 1 - l1 - l2 < -0.15) continue;   // a little past the edges: no rim of the old colour
    const o = (y * alb.w + x) * 4, R = alb.d[o], G = alb.d[o + 1], Bl = alb.d[o + 2], v = Math.max(R, G, Bl);
    if (only === "pale" && v <= cmax * 1.25) continue;
    if (only === "dark" && v >= cmax * 0.7) continue;
    if (only === "skin" && !(R > Bl * 1.35 && v > 110)) continue;
    if (vmaxAbs && v >= vmaxAbs) continue;   // --vmax: only texels darker than this (Azura: the hair inside her pale crown, not the crown)
    if (only === "grey" && !(v > cmax * 1.25 && v - Math.min(R, G, Bl) < greySat * v)) continue;   // pale AND near-grey (Kaelith: grey hair tips beside a violet corset)
    const rel = Math.min(hi, Math.max(lo, v / (own ? ownMed : cmax)));
    for (let k = 0; k < 3; k++) alb.d[o + k] = Math.max(0, Math.min(255, Math.round(col[k] * rel)));
    n++;
  }
}
const rgba = Buffer.alloc(alb.w * alb.h * 4, 255);
for (let i = 0; i < alb.w * alb.h; i++) for (let k = 0; k < 3; k++) rgba[i * 4 + k] = alb.d[i * 4 + k];
fs.writeFileSync(dst, jpeg.encode({ data: rgba, width: alb.w, height: alb.h }, 95).data);
console.log(`[pick_paint] ${tris.size} triangles, ${n} texels -> ${col.join(",")}`);
