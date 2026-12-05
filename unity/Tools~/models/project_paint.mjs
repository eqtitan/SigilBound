// Projection paint (close-up texture detail for an image-to-3D hero, keeping its mesh, UVs and look).
// The atlas TRELLIS bakes is soft (Ashmira: 2048 maps added nothing, hero-shading 2026-12-05). This tool:
//   render  ortho close-ups of the hero's bind pose, unlit albedo, plus each view's camera (VIEW.json), as the input for
//           an image model that repaints the same picture sharper (same outline, pose and colours, flat light)
//   bake    projects the repainted pictures back onto the hero's OWN UVs at --size (default 2048): every texel's 3D
//           point is projected into each view, kept where that view sees it (depth test) and faces it, weighted by
//           facing^2 and a feather at the picture's border. Only DETAIL above --radius texels comes from the picture
//           (picture - blur(picture) + blur(render)), so the hero's palette and large-scale look stay the shipped
//           ones whatever the model's colour drift. Pictures are registered onto the render first (block matching),
//           and a picture gives nothing where its broad colour or its hue disagrees with the model (a lock of hair
//           painted where the model has skin). Writes the --size master (PNG + JPEG) and SB_Hero_<id>_HD_albedo.jpg at
//           the shipped albedo's size (area filter), ready to replace the one in heroes_hd.
//   node project_paint.mjs render HERO OUT_DIR VIEW=az,el,cx,cy,cz,half[,px] ...
//   node project_paint.mjs bake HERO OUT_DIR VIEW=painted.png[@weight[@bone,bone[@radius[@gain[@solo]]]]][@hue=70][@smooth=bil] ...  (bones are prefixes;
//       feather=F: fade the view out over F of its width at the picture's border (default 0.08; wider blends it into
//       the next view instead of ending in a straight line);
//       basehue=a,b: paint only where the model's own colour has a hue in a..b (cloth, never the skin next to it);
//       hue=N: reject paint whose hue is more than N degrees from the model's (default 70); smooth=bil: the model's
//       broad colour is taken edge-preserving (blocks cleaned, no bleed across a colour border);
//       solo: only those bones' faces are drawn and occlude in that view, e.g. a cape behind a tail) [--size 2048] [--radius 6] [--gain 1]
//   node project_paint.mjs fixcolour HERO OUT_DIR --bones sb_30 [--de 60] [--near JOINT:R] [--from PREFIXES]
//       texels far from the median colour (of --from, default the same faces) take it; --near keeps faces within R m of a joint
//   node project_paint.mjs denoise HERO OUT_DIR --bones Head --hue 20,60 [--radius 2] [--sigma 22] [--minsat 0.25] [--maxsat 1]   bilateral on a hue and saturation range
//   fixcolour --colour R,G,B sets the target colour instead of a median
//   node project_paint.mjs inpaint HERO OUT_DIR --bones Head --box x0,x1,y0,y1,z0,z1 [--minsat 0.3] [--minv 0.12] [--maxv 2] [--grow 0] [--badhue a,b]
//       dull or off-hue texels of the faces centred in the box take the nearest good texel's colour
//   --glb FILE      use this GLB instead of heroes_hd's (e.g. a uv_regrow.mjs output)
//   --albedo FILE   use this albedo instead of heroes_hd's (render a preview of a baked result into another OUT_DIR)
// Read-only on the repo: everything is written to OUT_DIR. Review the result on the hero page close-up (real build).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { skin } from "./tear_check.mjs";
import { loadAll, loadAlbedo } from "./solid_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

export function cameraOf(az, el, ctr, half, W, H) {
  const a = az * Math.PI / 180, e = el * Math.PI / 180;
  const fwd = [-Math.sin(a) * Math.cos(e), -Math.sin(e), -Math.cos(a) * Math.cos(e)];
  const right = [Math.cos(a), 0, -Math.sin(a)];
  const up = [fwd[1] * right[2] - fwd[2] * right[1], fwd[2] * right[0] - fwd[0] * right[2], fwd[0] * right[1] - fwd[1] * right[0]].map((x) => -x);
  const scl = W / (2 * half);
  const proj = (p) => { const d = [p[0] - ctr[0], p[1] - ctr[1], p[2] - ctr[2]]; return [W / 2 + dot(d, right) * scl, H / 2 - dot(d, up) * scl, dot(d, fwd)]; };
  return { fwd, proj, W, H, az, el, ctr, half };
}

// front-face raster (the game culls back faces): depth, triangle id, UV per pixel
export function raster(h, P, cam, keep) {
  const { W, H, proj, fwd } = cam;
  const pv = new Float64Array(h.nv * 3);
  for (let v = 0; v < h.nv; v++) { const q = proj([P[v * 3], P[v * 3 + 1], P[v * 3 + 2]]); pv.set(q, v * 3); }
  const zf = new Float64Array(W * H).fill(Infinity), id = new Int32Array(W * H).fill(-1), uv = new Float32Array(W * H * 2);
  const I = h.I;
  for (let t = 0; t < I.length; t += 3) {
    const A = I[t], B = I[t + 1], C = I[t + 2];
    if (keep && !keep(A, B, C)) continue;
    const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
    if (dot(n, fwd) >= 0) continue;
    const ax = pv[A * 3], ay = pv[A * 3 + 1], az = pv[A * 3 + 2], bx = pv[B * 3], by = pv[B * 3 + 1], bz = pv[B * 3 + 2], cx = pv[C * 3], cy = pv[C * 3 + 1], cz = pv[C * 3 + 2];
    const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-12) continue;
    const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx))), x1 = Math.min(W - 1, Math.ceil(Math.max(ax, bx, cx)));
    const y0 = Math.max(0, Math.floor(Math.min(ay, by, cy))), y1 = Math.min(H - 1, Math.ceil(Math.max(ay, by, cy)));
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const px = x + 0.5, py = y + 0.5;
      const l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, l3 = 1 - l1 - l2;
      if (l1 < 0 || l2 < 0 || l3 < 0) continue;
      const z = l1 * az + l2 * bz + l3 * cz, o = y * W + x;
      if (z >= zf[o]) continue;
      zf[o] = z; id[o] = t / 3;
      uv[o * 2] = l1 * h.UV[A * 2] + l2 * h.UV[B * 2] + l3 * h.UV[C * 2]; uv[o * 2 + 1] = l1 * h.UV[A * 2 + 1] + l2 * h.UV[B * 2 + 1] + l3 * h.UV[C * 2 + 1];
    }
  }
  return { zf, id, uv };
}

export function readImage(f) {
  const b = fs.readFileSync(f);
  if (b[0] === 0x89) { const im = PNG.sync.read(b); return { w: im.width, h: im.height, d: im.data }; }
  const im = jpeg.decode(b, { useTArray: true, maxMemoryUsageInMB: 2048 }); return { w: im.width, h: im.height, d: im.data };
}
export function writePng(f, w, h, rgb) {
  const p = new PNG({ width: w, height: h });
  for (let i = 0; i < w * h; i++) { p.data[i * 4] = rgb[i * 3]; p.data[i * 4 + 1] = rgb[i * 3 + 1]; p.data[i * 4 + 2] = rgb[i * 3 + 2]; p.data[i * 4 + 3] = 255; }
  fs.writeFileSync(f, PNG.sync.write(p));
}
// bilinear sample with wrap (UV) or clamp (pictures); returns floats
export function bilinear(img, x, y, wrap) {
  const { w, h, d } = img;
  x -= 0.5; y -= 0.5;
  let x0 = Math.floor(x), y0 = Math.floor(y); const fx = x - x0, fy = y - y0;
  const at = (xx, yy) => { if (wrap) { xx = ((xx % w) + w) % w; yy = ((yy % h) + h) % h; } else { xx = Math.max(0, Math.min(w - 1, xx)); yy = Math.max(0, Math.min(h - 1, yy)); } return (yy * w + xx) * 4; };
  const a = at(x0, y0), b = at(x0 + 1, y0), c = at(x0, y0 + 1), e = at(x0 + 1, y0 + 1), out = [0, 0, 0];
  for (let k = 0; k < 3; k++) out[k] = (d[a + k] * (1 - fx) + d[b + k] * fx) * (1 - fy) + (d[c + k] * (1 - fx) + d[e + k] * fx) * fy;
  return out;
}
// separable box blur x3 (close to a gaussian) on an RGB float image with a mask: blur(img*m)/blur(m)
function blurMasked(rgb, m, w, h, r) {
  const pass = (src, ch) => {
    const out = new Float32Array(src.length), tmp = new Float32Array(src.length);
    for (let y = 0; y < h; y++) { let acc = new Float64Array(ch); for (let x = -r; x <= r; x++) { const xx = Math.min(w - 1, Math.max(0, x)); for (let c = 0; c < ch; c++) acc[c] += src[(y * w + xx) * ch + c]; }
      for (let x = 0; x < w; x++) { for (let c = 0; c < ch; c++) tmp[(y * w + x) * ch + c] = acc[c] / (2 * r + 1); const xo = Math.max(0, x - r), xi = Math.min(w - 1, x + r + 1); for (let c = 0; c < ch; c++) acc[c] += src[(y * w + xi) * ch + c] - src[(y * w + xo) * ch + c]; } }
    for (let x = 0; x < w; x++) { let acc = new Float64Array(ch); for (let y = -r; y <= r; y++) { const yy = Math.min(h - 1, Math.max(0, y)); for (let c = 0; c < ch; c++) acc[c] += tmp[(yy * w + x) * ch + c]; }
      for (let y = 0; y < h; y++) { for (let c = 0; c < ch; c++) out[(y * w + x) * ch + c] = acc[c] / (2 * r + 1); const yo = Math.max(0, y - r), yi = Math.min(h - 1, y + r + 1); for (let c = 0; c < ch; c++) acc[c] += tmp[(yi * w + x) * ch + c] - tmp[(yo * w + x) * ch + c]; } }
    return out;
  };
  const pm = new Float32Array(w * h * 3); for (let i = 0; i < w * h; i++) for (let c = 0; c < 3; c++) pm[i * 3 + c] = rgb[i * 3 + c] * m[i];
  let a = pm, b = Float32Array.from(m);
  for (let k = 0; k < 3; k++) { a = pass(a, 3); b = pass(b, 1); }
  const out = new Float32Array(w * h * 3); for (let i = 0; i < w * h; i++) for (let c = 0; c < 3; c++) out[i * 3 + c] = b[i] > 1e-4 ? a[i * 3 + c] / b[i] : 0;
  return out;
}

// dense registration of the painted picture onto the render: normalised cross-correlation of blurred luminance in
// blocks on a grid (search +-S px), outliers dropped, the shift field smoothed and interpolated; returns the warped picture
export function register(pic, ren, m, W, H, grid = 48, search = 40) {
  const lum = (img) => { const L = new Float32Array(W * H); for (let i = 0; i < W * H; i++) L[i] = 0.3 * img[i * 3] + 0.59 * img[i * 3 + 1] + 0.11 * img[i * 3 + 2]; return L; };
  const ones = new Float32Array(W * H).fill(1);
  const bl = (L) => { const t = new Float32Array(W * H * 3); for (let i = 0; i < W * H; i++) t[i * 3] = t[i * 3 + 1] = t[i * 3 + 2] = L[i]; const b = blurMasked(t, ones, W, H, 2); const o = new Float32Array(W * H); for (let i = 0; i < W * H; i++) o[i] = b[i * 3]; return o; };
  const A = bl(lum(ren)), B = bl(lum(pic)), half = grid, nx = Math.ceil(W / grid) + 1, ny = Math.ceil(H / grid) + 1;
  const dx = new Float32Array(nx * ny), dy = new Float32Array(nx * ny), ok = new Uint8Array(nx * ny);
  for (let gy = 0; gy < ny; gy++) for (let gx = 0; gx < nx; gx++) {
    const cx = Math.min(W - 1, gx * grid), cy = Math.min(H - 1, gy * grid);
    let msum = 0, mean = 0, n = 0;
    for (let y = cy - half; y < cy + half; y += 2) for (let x = cx - half; x < cx + half; x += 2) { if (x < 0 || y < 0 || x >= W || y >= H) continue; msum += m[y * W + x]; mean += A[y * W + x]; n++; }
    if (n === 0 || msum / n < 0.5) continue;
    mean /= n; let va = 0; for (let y = cy - half; y < cy + half; y += 2) for (let x = cx - half; x < cx + half; x += 2) { if (x < 0 || y < 0 || x >= W || y >= H) continue; const d = A[y * W + x] - mean; va += d * d; }
    if (va / n < 20) continue;   // flat block: nothing to lock onto
    let best = -2, bx = 0, by = 0;
    for (let sy = -search; sy <= search; sy += 2) for (let sx = -search; sx <= search; sx += 2) {
      let sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0, k = 0;
      for (let y = cy - half; y < cy + half; y += 4) for (let x = cx - half; x < cx + half; x += 4) {
        const X = x + sx, Y = y + sy; if (x < 0 || y < 0 || x >= W || y >= H || X < 0 || Y < 0 || X >= W || Y >= H) continue;
        const a = A[y * W + x], b = B[Y * W + X]; sa += a; sb += b; saa += a * a; sbb += b * b; sab += a * b; k++;
      }
      if (k < 16) continue;
      const cov = sab - sa * sb / k, v1 = saa - sa * sa / k, v2 = sbb - sb * sb / k, ncc = cov / Math.sqrt(Math.max(1e-6, v1 * v2));
      if (ncc > best) { best = ncc; bx = sx; by = sy; }
    }
    if (best > 0.5) { const q = gy * nx + gx; dx[q] = bx; dy[q] = by; ok[q] = 1; }
  }
  // fill and smooth: median of the known neighbours, then repeated averaging (unknown cells take their neighbours)
  const med = (arr) => { const a = arr.slice().sort((x, y) => x - y); return a[a.length >> 1]; };
  const ox = Float32Array.from(dx), oy = Float32Array.from(dy);
  for (let gy = 0; gy < ny; gy++) for (let gx = 0; gx < nx; gx++) { const q = gy * nx + gx; if (!ok[q]) continue; const nb = []; for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) { const X = gx + i, Y = gy + j; if (X >= 0 && Y >= 0 && X < nx && Y < ny && ok[Y * nx + X]) nb.push(Y * nx + X); } ox[q] = med(nb.map((p) => dx[p])); oy[q] = med(nb.map((p) => dy[p])); }
  let fx = ox, fy = oy, known = Uint8Array.from(ok);
  for (let it = 0; it < 30; it++) { const nx2 = new Float32Array(nx * ny), ny2 = new Float32Array(nx * ny), k2 = new Uint8Array(nx * ny);
    for (let gy = 0; gy < ny; gy++) for (let gx = 0; gx < nx; gx++) { let sx = 0, sy = 0, c = 0; for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) { const X = gx + i, Y = gy + j; if (X >= 0 && Y >= 0 && X < nx && Y < ny && known[Y * nx + X]) { const w = i === 0 && j === 0 ? 2 : 1; sx += fx[Y * nx + X] * w; sy += fy[Y * nx + X] * w; c += w; } } const q = gy * nx + gx; if (c) { nx2[q] = sx / c; ny2[q] = sy / c; k2[q] = 1; } }
    fx = nx2; fy = ny2; known = k2; }
  const out = new Float32Array(W * H * 3), img = { w: W, h: H, d: new Float32Array(W * H * 4) };
  for (let i = 0; i < W * H; i++) for (let k = 0; k < 3; k++) img.d[i * 4 + k] = pic[i * 3 + k];
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const gxf = x / grid, gyf = y / grid, x0 = Math.min(nx - 2, Math.floor(gxf)), y0 = Math.min(ny - 2, Math.floor(gyf)), tx = gxf - x0, ty = gyf - y0;
    const at = (a) => (a[y0 * nx + x0] * (1 - tx) + a[y0 * nx + x0 + 1] * tx) * (1 - ty) + (a[(y0 + 1) * nx + x0] * (1 - tx) + a[(y0 + 1) * nx + x0 + 1] * tx) * ty;
    const c = bilinear(img, x + 0.5 + at(fx), y + 0.5 + at(fy), false); out.set(c, (y * W + x) * 3);
  }
  const used = ok.reduce((a, b) => a + b, 0); let mx = 0; for (let q = 0; q < nx * ny; q++) mx = Math.max(mx, Math.hypot(fx[q], fy[q]));
  return { out, blocks: used, maxShift: mx };
}

let ALBEDO = null, GLB = null, COLOUR = null, MINSAT = 0.25, MAXSAT = 1;
// edge-preserving smoothing (colour-weighted), for "smooth=bil": cleans blocks without bleeding one colour into the next
function bilateral(rgb, m, W, H, r, sigma) {
  const out = new Float32Array(W * H * 3), st = Math.max(1, Math.round(r / 6));
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const o = y * W + x; if (!m[o]) continue; const c0 = [rgb[o * 3], rgb[o * 3 + 1], rgb[o * 3 + 2]]; let a = [0, 0, 0], ws = 0;
    for (let dy = -r; dy <= r; dy += st) for (let dx = -r; dx <= r; dx += st) { const X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= W || Y >= H) continue; const q = Y * W + X; if (!m[q]) continue; const d2 = (rgb[q * 3] - c0[0]) ** 2 + (rgb[q * 3 + 1] - c0[1]) ** 2 + (rgb[q * 3 + 2] - c0[2]) ** 2; const w = Math.exp(-(dx * dx + dy * dy) / (2 * (r / 2) ** 2) - d2 / (2 * sigma * sigma)); for (let k = 0; k < 3; k++) a[k] += rgb[q * 3 + k] * w; ws += w; }
    for (let k = 0; k < 3; k++) out[o * 3 + k] = a[k] / ws;
  }
  return out;
}

function load(hero) {
  const h = loadAll(GLB || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`));
  const P = skin(h, null, 0).pos;
  const alb = ALBEDO ? readImage(ALBEDO) : loadAlbedo(hero);
  return { h, P, alb };
}
const parseView = (s) => { const i = s.indexOf("="); return { name: s.slice(0, i), rest: s.slice(i + 1) }; };

function render(hero, out, views) {
  const { h, P, alb } = load(hero);
  fs.mkdirSync(out, { recursive: true });
  for (const { name, rest } of views) {
    const [az, el, cx, cy, cz, half, px] = rest.split(",").map(Number);
    const W = px || 1024, H = W, cam = cameraOf(az, el, [cx, cy, cz], half, W, H), r = raster(h, P, cam);
    const rgb = new Uint8Array(W * H * 3).fill(200);
    for (let o = 0; o < W * H; o++) { if (r.id[o] < 0) continue; const c = bilinear({ ...alb, w: alb.w, h: alb.h }, r.uv[o * 2] * alb.w, r.uv[o * 2 + 1] * alb.h, true); for (let k = 0; k < 3; k++) rgb[o * 3 + k] = Math.round(c[k]); }
    writePng(path.join(out, `${name}.png`), W, H, rgb);
    fs.writeFileSync(path.join(out, `${name}.json`), JSON.stringify({ az, el, ctr: [cx, cy, cz], half, W, H }));
    console.log("wrote", name, W);
  }
}

function bake(hero, out, views, size, radius0, gain0) {
  const { h, P, alb } = load(hero);
  const N = size, acc = new Float32Array(N * N * 3), wsum = new Float32Array(N * N);
  // the shipped albedo up-sampled to N (bilinear, wrap) is the base
  const base = new Float32Array(N * N * 3);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { const c = bilinear(alb, (x + 0.5) * alb.w / N, (y + 0.5) * alb.h / N, true); base.set(c, (y * N + x) * 3); }
  // texels inside some triangle; padding texels outside every triangle take a view's paint at full weight (small charts
  // otherwise show their borders as a grid of base-colour lines)
  const insideAny = new Uint8Array(N * N);
  for (let t = 0; t < h.I.length; t += 3) {
    const p = [0, 1, 2].map((k) => [h.UV[h.I[t + k] * 2] * N, h.UV[h.I[t + k] * 2 + 1] * N]);
    const den = (p[1][1] - p[2][1]) * (p[0][0] - p[2][0]) + (p[2][0] - p[1][0]) * (p[0][1] - p[2][1]); if (Math.abs(den) < 1e-9) continue;
    const x0 = Math.floor(Math.min(p[0][0], p[1][0], p[2][0])), x1 = Math.ceil(Math.max(p[0][0], p[1][0], p[2][0])), y0 = Math.floor(Math.min(p[0][1], p[1][1], p[2][1])), y1 = Math.ceil(Math.max(p[0][1], p[1][1], p[2][1]));
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) { const px = x + 0.5, py = y + 0.5, l1 = ((p[1][1] - p[2][1]) * (px - p[2][0]) + (p[2][0] - p[1][0]) * (py - p[2][1])) / den, l2 = ((p[2][1] - p[0][1]) * (px - p[2][0]) + (p[0][0] - p[2][0]) * (py - p[2][1])) / den; if (l1 >= 0 && l2 >= 0 && 1 - l1 - l2 >= 0) insideAny[(((y % N) + N) % N) * N + (((x % N) + N) % N)] = 1; }
  }
  for (const { name, rest } of views) {
    const meta = JSON.parse(fs.readFileSync(path.join(out, `${name}.json`), "utf8"));
    const cam = cameraOf(meta.az, meta.el, meta.ctr, meta.half, meta.W, meta.H);
    const parts = rest.split("@"), kv = Object.fromEntries(parts.filter((p) => p.includes("=")).map((p) => p.split("="))), pos = parts.filter((p) => !p.includes("="));
    const [picFile, vw, bl, vr, vg, vsolo] = pos, solo = vsolo === "solo" || kv.solo === "1", hueMax = kv.hue ? +kv.hue : 70, bil = kv.smooth === "bil", baseHue = kv.basehue ? kv.basehue.split(",").map(Number) : null, featherW = kv.feather ? +kv.feather : 0.08, viewWeight = vw ? +vw : 1, bones = bl ? bl.split(",") : null, radius = vr ? +vr : radius0, gain = vg ? +vg : gain0;
    const boneOf = (v) => { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; } return h.names[h.joints[bj]]; };
    // "@solo": a view limited to some bones sees only those bones' faces: nothing else hides them (a tail in front of a cape),
    // and its reference render is drawn from them alone (the painted picture leaves the rest out too)
    const keep = bones && solo ? (a, b, c) => [a, b, c].every((v) => bones.some((p) => boneOf(v).startsWith(p))) : null;
    const r = raster(h, P, cam, keep);
    const src = { d: new Uint8ClampedArray(meta.W * meta.H * 4) };
    for (let o = 0; o < meta.W * meta.H; o++) { if (r.id[o] < 0) { src.d.fill(200, o * 4, o * 4 + 3); continue; } const c = bilinear(alb, r.uv[o * 2] * alb.w, r.uv[o * 2 + 1] * alb.h, true); for (let k = 0; k < 3; k++) src.d[o * 4 + k] = c[k]; }
    const pic0 = readImage(picFile);
    // the painted picture resampled to the render's size; detail = painted - blur(painted) + blur(render) on the mask
    const W = meta.W, H = meta.H, pic = new Float32Array(W * H * 3), ren = new Float32Array(W * H * 3), m = new Float32Array(W * H);
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const o = y * W + x; const c = bilinear(pic0, (x + 0.5) * pic0.w / W, (y + 0.5) * pic0.h / H, false); pic.set(c, o * 3); for (let k = 0; k < 3; k++) ren[o * 3 + k] = src.d[o * 4 + k]; m[o] = r.id[o] >= 0 ? 1 : 0; }
    const rg = register(pic, ren, m, W, H); pic.set(rg.out);
    console.log(name, "registration blocks", rg.blocks, "largest shift", rg.maxShift.toFixed(1), "px");
    const bp = blurMasked(pic, m, W, H, radius), br = bil ? bilateral(ren, m, W, H, radius, 28) : blurMasked(ren, m, W, H, radius);
    const det = new Float32Array(W * H * 3);
    for (let i = 0; i < W * H * 3; i++) det[i] = br[i] + gain * (pic[i] - bp[i]);
    // agreement: where the painted picture's broad colour is far from the render's (a horn painted where the model has
    // hair), take nothing from it: weight 1 under 12 dE76-ish RGB distance, 0 past 40
    const bp2 = blurMasked(pic, m, W, H, radius * 3), br2 = blurMasked(ren, m, W, H, radius * 3), agree = new Float32Array(W * H);
    // and by hue: a painted hair-lock tip lying on the model's skin (blue on red) is small and lost in the broad blur.
    // Both saturated and hues more than 70 degrees apart (blur 2 px): take nothing there, grown by 8 px (its painted outline too).
    const bp3 = blurMasked(pic, m, W, H, 2), br3 = blurMasked(ren, m, W, H, 2);
    const hsv = (r, g, b) => { const mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn; let h = 0; if (d > 0) h = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; return [h * 60, mx ? d / mx : 0, mx / 255]; };
    const bad = new Uint8Array(W * H);
    for (let i = 0; i < W * H; i++) {
      const d = Math.hypot(bp2[i * 3] - br2[i * 3], bp2[i * 3 + 1] - br2[i * 3 + 1], bp2[i * 3 + 2] - br2[i * 3 + 2]);
      agree[i] = Math.max(0, Math.min(1, (60 - d) / 40));
      const p = hsv(bp3[i * 3], bp3[i * 3 + 1], bp3[i * 3 + 2]), q = hsv(br3[i * 3], br3[i * 3 + 1], br3[i * 3 + 2]);
      let dh = Math.abs(p[0] - q[0]); dh = Math.min(dh, 360 - dh);
      if (p[1] > 0.35 && q[1] > 0.35 && p[2] > 0.2 && q[2] > 0.2 && dh > hueMax) bad[i] = 1;
    }
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { let hit = false; for (let j = -8; j <= 8 && !hit; j++) for (let k = -8; k <= 8; k++) { const X = x + k, Y = y + j; if (X >= 0 && Y >= 0 && X < W && Y < H && bad[Y * W + X]) { hit = true; break; } } if (hit) agree[y * W + x] = 0; }
    writePng(path.join(out, `${name}_warped.png`), W, H, Uint8Array.from({ length: W * H * 3 }, (_, i) => Math.max(0, Math.min(255, Math.round(pic[i])))));
    writePng(path.join(out, `${name}_agree.png`), W, H, Uint8Array.from({ length: W * H * 3 }, (_, i) => Math.round(255 * agree[Math.floor(i / 3)])));
    const detImg = { w: W, h: H, d: new Uint8ClampedArray(W * H * 4) };
    for (let i = 0; i < W * H; i++) for (let k = 0; k < 3; k++) detImg.d[i * 4 + k] = det[i * 3 + k];
    writePng(path.join(out, `${name}_detail.png`), W, H, Uint8Array.from({ length: W * H * 3 }, (_, i) => Math.max(0, Math.min(255, Math.round(det[i])))));
    // UV-space raster: every texel of every triangle, its 3D point projected into this view
    const I = h.I; let used = 0;
    for (let t = 0; t < I.length; t += 3) {
      const A = I[t], B = I[t + 1], C = I[t + 2];
      const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
      const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], nl = Math.hypot(...n);
      if (nl < 1e-14) continue;
      const facing = -dot(n, cam.fwd) / nl; if (facing <= 0.15) continue;
      if (bones && ![A, B, C].every((v) => bones.some((p) => boneOf(v).startsWith(p)))) continue;   // this view paints only these bones' faces (prefixes)
      const pa = cam.proj([P[A * 3], P[A * 3 + 1], P[A * 3 + 2]]), pb = cam.proj([P[B * 3], P[B * 3 + 1], P[B * 3 + 2]]), pc = cam.proj([P[C * 3], P[C * 3 + 1], P[C * 3 + 2]]);
      if (Math.max(pa[0], pb[0], pc[0]) < 0 || Math.min(pa[0], pb[0], pc[0]) > W || Math.max(pa[1], pb[1], pc[1]) < 0 || Math.min(pa[1], pb[1], pc[1]) > H) continue;
      const ua = [h.UV[A * 2] * N, h.UV[A * 2 + 1] * N], ub = [h.UV[B * 2] * N, h.UV[B * 2 + 1] * N], uc = [h.UV[C * 2] * N, h.UV[C * 2 + 1] * N];
      const den = (ub[1] - uc[1]) * (ua[0] - uc[0]) + (uc[0] - ub[0]) * (ua[1] - uc[1]); if (Math.abs(den) < 1e-9) continue;
      const x0 = Math.floor(Math.min(ua[0], ub[0], uc[0])) - 1, x1 = Math.ceil(Math.max(ua[0], ub[0], uc[0])) + 1, y0 = Math.floor(Math.min(ua[1], ub[1], uc[1])) - 1, y1 = Math.ceil(Math.max(ua[1], ub[1], uc[1])) + 1;
      const pad = 1.0 / Math.sqrt(Math.abs(den));   // ~1 texel of padding in barycentric units
      const wf = viewWeight * facing ** 4;   // the view that faces a texel best dominates (less ghosting between paints)
      for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
        const px = x + 0.5, py = y + 0.5;
        let l1 = ((ub[1] - uc[1]) * (px - uc[0]) + (uc[0] - ub[0]) * (py - uc[1])) / den, l2 = ((uc[1] - ua[1]) * (px - uc[0]) + (ua[0] - uc[0]) * (py - uc[1])) / den, l3 = 1 - l1 - l2;
        if (l1 < -pad || l2 < -pad || l3 < -pad) continue;
        const inside = l1 >= 0 && l2 >= 0 && l3 >= 0;
        l1 = Math.max(0, l1); l2 = Math.max(0, l2); l3 = Math.max(0, l3); const s = l1 + l2 + l3; l1 /= s; l2 /= s; l3 /= s;
        const sx = l1 * pa[0] + l2 * pb[0] + l3 * pc[0], sy = l1 * pa[1] + l2 * pb[1] + l3 * pc[1], sz = l1 * pa[2] + l2 * pb[2] + l3 * pc[2];
        if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
        const o = Math.floor(sy) * W + Math.floor(sx);
        if (r.zf[o] === Infinity || sz > r.zf[o] + 0.004) continue;   // hidden in this view
        const edge = Math.min(sx, sy, W - sx, H - sy) / (featherW * W), feather = Math.min(1, edge);
        const tx = ((x % N) + N) % N, ty = ((y % N) + N) % N, q = ty * N + tx;
        if (baseHue) { const hh = hsvOf(ren[o * 3], ren[o * 3 + 1], ren[o * 3 + 2]); if (!(hh[0] >= baseHue[0] && hh[0] <= baseHue[1] && hh[1] > 0.12)) continue; }   // only where the model's own colour is in range
        const wgt = wf * feather * feather * (inside ? 1 : insideAny[q] ? 0.02 : 1) * agree[o];
        if (wgt <= 0) continue;
        const c = bilinear(detImg, sx, sy, false);
        acc[q * 3] += c[0] * wgt; acc[q * 3 + 1] += c[1] * wgt; acc[q * 3 + 2] += c[2] * wgt; wsum[q] += wgt; used++;
      }
    }
    console.log(name, "texel samples", used);
  }
  const outRgb = new Uint8Array(N * N * 3), cover = new Uint8Array(N * N * 3);
  for (let q = 0; q < N * N; q++) {
    const w = wsum[q], a = Math.min(1, w / 0.35);   // full replacement where a view faces the texel well, a soft blend at grazing angles
    for (let k = 0; k < 3; k++) { const p = w > 0 ? acc[q * 3 + k] / w : base[q * 3 + k]; outRgb[q * 3 + k] = Math.max(0, Math.min(255, Math.round(base[q * 3 + k] * (1 - a) + p * a))); }
    cover[q * 3] = cover[q * 3 + 1] = cover[q * 3 + 2] = Math.round(255 * a);
  }
  writePng(path.join(out, `SB_Hero_${hero}_HD_albedo_${N}.png`), N, N, outRgb);
  writePng(path.join(out, `coverage_${N}.png`), N, N, cover);
  // the shipping copy at the shipped albedo's own size (area filter), as the JPEG heroes_hd uses
  // (the shipped albedo need not be square: Ashmira's is 1536x1024)
  const M = alb.w, MH = alb.h, sh = new Uint8Array(M * MH * 4), f = N / M, fy = N / MH;
  for (let y = 0; y < MH; y++) for (let x = 0; x < M; x++) {
    const x0 = x * f, x1 = (x + 1) * f, y0 = y * fy, y1 = (y + 1) * fy, acc3 = [0, 0, 0]; let wt = 0;
    for (let yy = Math.floor(y0); yy < Math.ceil(y1); yy++) for (let xx = Math.floor(x0); xx < Math.ceil(x1); xx++) {
      const w = (Math.min(x1, xx + 1) - Math.max(x0, xx)) * (Math.min(y1, yy + 1) - Math.max(y0, yy)); if (w <= 0) continue;
      for (let k = 0; k < 3; k++) acc3[k] += outRgb[(yy * N + xx) * 3 + k] * w; wt += w;
    }
    // a texel no view painted keeps the shipped texel exactly (no resampling softness)
    let cv = 0; for (let yy = Math.floor(y0); yy < Math.ceil(y1); yy++) for (let xx = Math.floor(x0); xx < Math.ceil(x1); xx++) cv = Math.max(cv, cover[(yy * N + xx) * 3]);
    if (cv === 0) { const q = (y * M + x) * 4; for (let k = 0; k < 3; k++) sh[q + k] = alb.d[q + k]; }
    else for (let k = 0; k < 3; k++) sh[(y * M + x) * 4 + k] = Math.round(acc3[k] / wt);
    sh[(y * M + x) * 4 + 3] = 255;
  }
  fs.writeFileSync(path.join(out, `SB_Hero_${hero}_HD_albedo.jpg`), jpeg.encode({ data: sh, width: M, height: MH }, 92).data);
  fs.writeFileSync(path.join(out, `SB_Hero_${hero}_HD_albedo_${N}.jpg`), jpeg.encode({ data: (() => { const d = new Uint8Array(N * N * 4); for (let i = 0; i < N * N; i++) { d[i * 4] = outRgb[i * 3]; d[i * 4 + 1] = outRgb[i * 3 + 1]; d[i * 4 + 2] = outRgb[i * 3 + 2]; d[i * 4 + 3] = 255; } return d; })(), width: N, height: N }, 92).data);
  console.log("wrote", out);
}

// texels of the faces whose three corners' dominant bones match one of the prefixes (UV raster at the albedo size)
function texelsOf(h, alb, prefixes, filter) {
  const boneOf = (v) => { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; } return h.names[h.joints[bj]] || ""; };
  const hit = (v) => prefixes.some((p) => boneOf(v).startsWith(p)), out = new Set(), w = alb.w, H = alb.h, I = h.I;
  for (let t = 0; t < I.length; t += 3) {
    const vs = [I[t], I[t + 1], I[t + 2]]; if (!vs.every(hit)) continue; if (filter && !filter(vs)) continue;
    const p = vs.map((v) => [h.UV[v * 2] * w, h.UV[v * 2 + 1] * H]);
    const x0 = Math.floor(Math.min(p[0][0], p[1][0], p[2][0])) - 1, x1 = Math.ceil(Math.max(p[0][0], p[1][0], p[2][0])) + 1, y0 = Math.floor(Math.min(p[0][1], p[1][1], p[2][1])) - 1, y1 = Math.ceil(Math.max(p[0][1], p[1][1], p[2][1])) + 1;
    const den = (p[1][1] - p[2][1]) * (p[0][0] - p[2][0]) + (p[2][0] - p[1][0]) * (p[0][1] - p[2][1]);
    if (Math.abs(den) < 1e-6) { const x = Math.floor((p[0][0] + p[1][0] + p[2][0]) / 3), y = Math.floor((p[0][1] + p[1][1] + p[2][1]) / 3); for (let yy = y - 1; yy <= y + 1; yy++) for (let xx = x - 1; xx <= x + 1; xx++) if (xx >= 0 && yy >= 0 && xx < w && yy < H) out.add(yy * w + xx); continue; }
    const m = 1.5 / Math.sqrt(Math.abs(den));
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) { if (x < 0 || y < 0 || x >= w || y >= H) continue; const px = x + 0.5, py = y + 0.5, l1 = ((p[1][1] - p[2][1]) * (px - p[2][0]) + (p[2][0] - p[1][0]) * (py - p[2][1])) / den, l2 = ((p[2][1] - p[0][1]) * (px - p[2][0]) + (p[0][0] - p[2][0]) * (py - p[2][1])) / den; if (l1 >= -m && l2 >= -m && 1 - l1 - l2 >= -m) out.add(y * w + x); }
  }
  return out;
}
const hsvOf = (r, g, b) => { const mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn; let hh = 0; if (d > 0) hh = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; return [(hh * 60 + 360) % 360, mx ? d / mx : 0, mx / 255]; };
function writeAlbedo(out, hero, alb) { const d = new Uint8Array(alb.w * alb.h * 4); for (let i = 0; i < alb.w * alb.h; i++) { d[i * 4] = alb.d[i * 4]; d[i * 4 + 1] = alb.d[i * 4 + 1]; d[i * 4 + 2] = alb.d[i * 4 + 2]; d[i * 4 + 3] = 255; } fs.mkdirSync(out, { recursive: true }); fs.writeFileSync(path.join(out, `SB_Hero_${hero}_HD_albedo.jpg`), jpeg.encode({ data: d, width: alb.w, height: alb.h }, 95).data); }

// fixcolour: texels of --bones far (> --de RGB distance) from those texels' median colour take the median (a grey plug on a red tail)
function fixcolour(hero, out, prefixes, de, near, from) {
  const { h, P, alb } = load(hero);
  // --near JOINT:R keeps only faces within R m of that joint (bind pose); --from PREFIXES takes the colour from that group
  let filt = null;
  if (near) { const [jn, rr] = near.split(":"), ji = h.names.indexOf(jn), wm = skin(h, null, 0).world[ji], c = [wm[12], wm[13], wm[14]]; filt = (vs) => vs.every((v) => Math.hypot(P[v * 3] - c[0], P[v * 3 + 1] - c[1], P[v * 3 + 2] - c[2]) < +rr); }
  const T = texelsOf(h, alb, prefixes, filt), S = from ? texelsOf(h, alb, from) : T, cs = [...S].map((o) => [alb.d[o * 4], alb.d[o * 4 + 1], alb.d[o * 4 + 2]]);
  const med = COLOUR ? COLOUR : [0, 1, 2].map((k) => { const a = cs.map((c) => c[k]).sort((x, y) => x - y); return a[a.length >> 1]; });
  let n = 0; for (const o of T) { const c = [alb.d[o * 4], alb.d[o * 4 + 1], alb.d[o * 4 + 2]]; if (Math.hypot(c[0] - med[0], c[1] - med[1], c[2] - med[2]) > de) { for (let k = 0; k < 3; k++) alb.d[o * 4 + k] = med[k]; n++; } }
  writeAlbedo(out, hero, alb); console.log(`fixcolour: ${T.size} texels of ${prefixes}, median ${med}, ${n} recoloured`);
}
// denoise: an edge-preserving (bilateral) filter over the texels of --bones whose hue is in --hue a,b with saturation > 0.25
function denoise(hero, out, prefixes, hue, radius, sigma) {
  const { h, alb } = load(hero), w = alb.w, src = Uint8ClampedArray.from(alb.d);
  const T = [...texelsOf(h, alb, prefixes)].filter((o) => { const q = hsvOf(src[o * 4], src[o * 4 + 1], src[o * 4 + 2]); return q[0] >= hue[0] && q[0] <= hue[1] && q[1] > MINSAT && q[1] <= MAXSAT && q[2] > 0.15; }), inT = new Set(T);
  for (const o of T) { const x = o % w, y = (o - x) / w; let acc = [0, 0, 0], ws = 0; const c0 = [src[o * 4], src[o * 4 + 1], src[o * 4 + 2]];
    for (let dy = -radius; dy <= radius; dy++) for (let dx = -radius; dx <= radius; dx++) { const q = (y + dy) * w + x + dx; if (!inT.has(q)) continue; const c = [src[q * 4], src[q * 4 + 1], src[q * 4 + 2]], d2 = (c[0] - c0[0]) ** 2 + (c[1] - c0[1]) ** 2 + (c[2] - c0[2]) ** 2; const wt = Math.exp(-(dx * dx + dy * dy) / (2 * radius * radius) - d2 / (2 * sigma * sigma)); for (let k = 0; k < 3; k++) acc[k] += c[k] * wt; ws += wt; }
    for (let k = 0; k < 3; k++) alb.d[o * 4 + k] = acc[k] / ws; }
  writeAlbedo(out, hero, alb); console.log(`denoise: ${T.length} texels of ${prefixes} in hue ${hue}`);
}

// inpaint: in the faces of --bones whose centre lies in the bind-pose --box, texels that are dull (saturation < --minsat
// or value < --minv) or in a --badhue range take the colour of the nearest good texel of the same faces (grown in texture
// space), then one light smoothing pass over the replaced texels. For generator-mottled bits next to clean paint (a horn
// stub beside the face, a pale lump inside a horn curl, dark slits in hair-lock tips).
function inpaint(hero, out, prefixes, box, minsat, minv, badhue, maxv = 2, grow = 0) {
  const { h, P, alb } = load(hero), w = alb.w;
  const filt = (vs) => { const c = [0, 1, 2].map((k) => (P[vs[0] * 3 + k] + P[vs[1] * 3 + k] + P[vs[2] * 3 + k]) / 3); return c[0] >= box[0] && c[0] <= box[1] && c[1] >= box[2] && c[1] <= box[3] && c[2] >= box[4] && c[2] <= box[5]; };
  const T = texelsOf(h, alb, prefixes, filt), d = alb.d;
  const isBad = (o) => { const q = hsvOf(d[o * 4], d[o * 4 + 1], d[o * 4 + 2]); return q[1] < minsat || q[2] < minv || q[2] > maxv || (badhue && q[0] >= badhue[0] && q[0] <= badhue[1]); };
  const bad = new Set([...T].filter(isBad));
  // --grow N: the bad set takes N texels of halo with it (a white speck's soft rim on a dark glove)
  for (let g = 0; g < grow; g++) { const add = []; for (const o of bad) { const x = o % w, y = (o - x) / w; for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const q = (y + dy) * w + x + dx; if (T.has(q) && !bad.has(q)) add.push(q); } } for (const q of add) bad.add(q); }
  const done = new Set([...T].filter((o) => !bad.has(o)));
  let front = [...done], filled = 0;
  while (front.length && filled < bad.size) {
    const nx = [];
    for (const o of front) { const x = o % w, y = (o - x) / w; for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const q = (y + dy) * w + x + dx; if (!bad.has(q) || done.has(q)) continue; for (let k = 0; k < 3; k++) d[q * 4 + k] = d[o * 4 + k]; done.add(q); nx.push(q); filled++; } }
    front = nx;
  }
  const good = [...T].filter((o) => !bad.has(o)), med = [0, 1, 2].map((k) => { const a = good.map((o) => d[o * 4 + k]).sort((x, y) => x - y); return a.length ? a[a.length >> 1] : 128; });
  let left = 0; for (const o of bad) if (!done.has(o)) { for (let k = 0; k < 3; k++) d[o * 4 + k] = med[k]; left++; }
  const src = Uint8ClampedArray.from(d);
  for (const o of bad) { const x = o % w, y = (o - x) / w; const a = [0, 0, 0]; let n = 0; for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) { const q = (y + dy) * w + x + dx; if (!T.has(q)) continue; for (let k = 0; k < 3; k++) a[k] += src[q * 4 + k]; n++; } if (n) for (let k = 0; k < 3; k++) d[o * 4 + k] = a[k] / n; }
  writeAlbedo(out, hero, alb); console.log(`inpaint: ${T.size} texels in the box, ${bad.size} replaced (${left} from the median ${med})`);
}

const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
ALBEDO = opt("--albedo", null); GLB = opt("--glb", null); MINSAT = +opt("--minsat", 0.25); MAXSAT = +opt("--maxsat", 1); COLOUR = opt("--colour", null) ? opt("--colour").split(",").map(Number) : null;
const vals = new Set(["--size", "--radius", "--gain", "--albedo", "--glb", "--bones", "--de", "--hue", "--sigma", "--near", "--from", "--colour", "--minsat", "--maxsat", "--box", "--minv", "--badhue", "--maxv", "--grow"].map((k) => opt(k)).filter(Boolean));
const pos = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [cmd, hero, out, ...vs] = pos;
  if (cmd === "render") render(hero, out, vs.map(parseView));
  else if (cmd === "bake") bake(hero, out, vs.map(parseView), +opt("--size", 2048), +opt("--radius", 6), +opt("--gain", 1));
  else if (cmd === "fixcolour") fixcolour(hero, out, opt("--bones", "sb_30").split(","), +opt("--de", 60), opt("--near", null), opt("--from", null) ? opt("--from").split(",") : null);
  else if (cmd === "inpaint") inpaint(hero, out, opt("--bones", "Head").split(","), opt("--box").split(",").map(Number), +opt("--minsat", 0.3), +opt("--minv", 0.12), opt("--badhue", null) ? opt("--badhue").split(",").map(Number) : null, +opt("--maxv", 2), +opt("--grow", 0));
  else if (cmd === "denoise") denoise(hero, out, opt("--bones", "Head").split(","), opt("--hue", "20,60").split(",").map(Number), +opt("--radius", 2), +opt("--sigma", 22));
  else console.log("node project_paint.mjs render|bake|fixcolour|denoise HERO OUT_DIR ... (see the header)");
}
