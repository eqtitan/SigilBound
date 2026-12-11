// Close a hollow end of a generated prop (hero pipeline P0 props): image-to-3D gives a sawn club end, a bottle mouth or a
// pipe end as a deep cup, and with the hero shader's dark-cavity shading the cup reads as a black hole in battle (Odo's
// club, real build 47591744519: its thick end was a 10 cm deep cup). This finds the prop's long axis, takes the end's
// rim height (mean axial height of the outer ring), lifts every inner vertex that sits below the rim up to it - a flat
// sawn face - and paints the texels of the triangles it moved with the rim's own wood colour, lightened (end grain is
// lighter than bark), keeping the texels' own light/dark variation. Run it on the unrigged prop GLB (p0_part output),
// before accessory_attach.
//   node cup_fill.mjs IN.glb OUT.glb [--end max|min|both] [--inner 0.6] [--lift 1.35] [--region 0.12]
//     --inner: vertices nearer the axis than this share of the rim radius count as the cup floor/wall
//     --region: the end region, as a share of the prop's length
import fs from "node:fs";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const [src, dst] = argv;
const END = opt("--end", "both"), INNER = +opt("--inner", 0.6), LIFT = +opt("--lift", 1.35), REGION = +opt("--region", 0.12);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives())
  .sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const Pa = prim.getAttribute("POSITION"), P = Float64Array.from(Pa.getArray()), n = P.length / 3;
const UVa = prim.getAttribute("TEXCOORD_0"), I = prim.getIndices().getArray();

// long axis: power iteration on the covariance
const c = [0, 1, 2].map((k) => { let s = 0; for (let v = 0; v < n; v++) s += P[v * 3 + k]; return s / n; });
let a = [0.3, 0.5, 0.8];
for (let it = 0; it < 40; it++) {
  const m = [0, 0, 0];
  for (let v = 0; v < n; v++) { const d = [0, 1, 2].map((k) => P[v * 3 + k] - c[k]), t = d[0] * a[0] + d[1] * a[1] + d[2] * a[2]; for (let k = 0; k < 3; k++) m[k] += t * d[k]; }
  const l = Math.hypot(...m); a = m.map((x) => x / l);
}
const T = new Float64Array(n), R = new Float64Array(n);
for (let v = 0; v < n; v++) {
  const d = [0, 1, 2].map((k) => P[v * 3 + k] - c[k]), t = d[0] * a[0] + d[1] * a[1] + d[2] * a[2];
  T[v] = t; R[v] = Math.hypot(d[0] - t * a[0], d[1] - t * a[1], d[2] - t * a[2]);
}
let tmin = Infinity, tmax = -Infinity; for (let v = 0; v < n; v++) { tmin = Math.min(tmin, T[v]); tmax = Math.max(tmax, T[v]); }
const len = tmax - tmin, moved = new Uint8Array(n);
const report = [];
for (const sgn of END === "both" ? [1, -1] : END === "min" ? [-1] : [1]) {
  const edge = sgn > 0 ? tmax : tmin, inEnd = (v) => (edge - T[v]) * sgn < len * REGION;
  const ends = []; for (let v = 0; v < n; v++) if (inEnd(v)) ends.push(v);
  const rs = ends.map((v) => R[v]).sort((x, y) => x - y), rimR = rs[Math.floor(rs.length * 0.9)] || 0;
  const rim = ends.filter((v) => R[v] >= rimR * INNER);
  const rimT = rim.reduce((s, v) => s + T[v], 0) / Math.max(1, rim.length);
  let k = 0, deepest = 0;
  for (const v of ends) {
    if (R[v] >= rimR * INNER) continue;
    const below = (rimT - T[v]) * sgn; if (below <= 0.005) continue;
    deepest = Math.max(deepest, below);
    for (let q = 0; q < 3; q++) P[v * 3 + q] += a[q] * below * sgn;
    moved[v] = 1; k++;
  }
  report.push(`${sgn > 0 ? "max" : "min"} end: rim radius ${(rimR * 100).toFixed(1)} cm, ${k} cup vertices lifted (deepest ${(deepest * 100).toFixed(1)} cm)`);
}
Pa.setArray(Float32Array.from(P));

// paint the moved triangles' texels: the rim's wood, lightened, with the texels' own variation kept
const tex = prim.getMaterial()?.getBaseColorTexture();
if (tex && moved.some((x) => x)) {
  const mime = tex.getMimeType(), buf = Buffer.from(tex.getImage());
  const im = mime === "image/png" ? PNG.sync.read(buf) : (() => { const j = jpeg.decode(buf, { useTArray: true, maxMemoryUsageInMB: 1024 }); return { width: j.width, height: j.height, data: j.data }; })();
  const { width: W, height: H, data: D } = im, UV = UVa.getArray();
  const tris = []; for (let f = 0; f < I.length; f += 3) if (moved[I[f]] || moved[I[f + 1]] || moved[I[f + 2]]) tris.push(f);
  const mark = new Uint8Array(W * H);
  for (const f of tris) {
    const [ax, ay, bx, by, cx, cy] = [I[f], I[f + 1], I[f + 2]].flatMap((v) => [UV[v * 2] * W, UV[v * 2 + 1] * H]);
    const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-9) continue;
    for (let y = Math.max(0, Math.floor(Math.min(ay, by, cy)) - 1); y <= Math.min(H - 1, Math.ceil(Math.max(ay, by, cy)) + 1); y++)
      for (let x = Math.max(0, Math.floor(Math.min(ax, bx, cx)) - 1); x <= Math.min(W - 1, Math.ceil(Math.max(ax, bx, cx)) + 1); x++) {
        const px = x + 0.5, py = y + 0.5, e = -1 / Math.sqrt(Math.abs(den));
        const u = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, w = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den;
        if (u >= e && w >= e && 1 - u - w >= e) mark[y * W + x] = 1;
      }
  }
  // the rim's wood: texels of the unmoved triangles at the end rims
  const rimCol = [[], [], []];
  for (let f = 0; f < I.length; f += 3) {
    const vs = [I[f], I[f + 1], I[f + 2]]; if (vs.some((v) => moved[v])) continue;
    if (!vs.every((v) => (tmax - T[v]) < len * REGION || (T[v] - tmin) < len * REGION)) continue;
    const x = Math.min(W - 1, Math.floor(vs.reduce((s, v) => s + UV[v * 2], 0) / 3 * W)), y = Math.min(H - 1, Math.floor(vs.reduce((s, v) => s + UV[v * 2 + 1], 0) / 3 * H));
    for (let q = 0; q < 3; q++) rimCol[q].push(D[(y * W + x) * 4 + q]);
  }
  const med = (arr) => arr.sort((x, y) => x - y)[arr.length >> 1] ?? 90;
  const base = rimCol.map((arr) => Math.min(255, med(arr) * LIFT));
  let lmax = 1; for (let i = 0; i < W * H; i++) if (mark[i]) lmax = Math.max(lmax, 0.299 * D[i * 4] + 0.587 * D[i * 4 + 1] + 0.114 * D[i * 4 + 2]);
  let painted = 0;
  for (let i = 0; i < W * H; i++) {
    if (!mark[i]) continue;
    const l = (0.299 * D[i * 4] + 0.587 * D[i * 4 + 1] + 0.114 * D[i * 4 + 2]) / lmax, k = 0.8 + 0.4 * l;
    for (let q = 0; q < 3; q++) D[i * 4 + q] = Math.max(0, Math.min(255, Math.round(base[q] * k)));
    painted++;
  }
  tex.setImage(mime === "image/png" ? PNG.sync.write({ width: W, height: H, data: D }) : Buffer.from(jpeg.encode({ width: W, height: H, data: D }, 92).data));
  report.push(`${painted} texels painted end grain ${base.map(Math.round).join("/")}`);
}
await io.write(dst, doc);
console.log(`cup_fill: ${report.join("; ")}`);
