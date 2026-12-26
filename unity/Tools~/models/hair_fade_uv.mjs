// Hair-fade vertex data (owner 2026-12-05 approved the fine fade: "Keep now i like it the best"). The close-cropped hair
// layer from hair_cap.mjs (the last `hairCap` triangles of the hero's primitive, extras) is drawn by the hero shader with
// the shared tile unity/Assets/Resources/HairFadeTile.png, tinted per hero from unity/Assets/Resources/HairTint.txt.
// Data layout agreed with the hero-shading session (2026-12-05); every vertex carries it, zeros off the layer:
//   TEXCOORD_1 float2  tiled hair UV, 1.0 = one tile = 8 cm of scalp (stylised ~1 mm strands, visible up close): u round the head (cylindrical about the layer's
//                      axis; the seam is at the front of the crown, under the hair shell), v down the head (the tile's
//                      hairs point down);
//   TEXCOORD_2 unorm16 x = 0 off the layer, 0.25 + 0.75 x local fade on it (the fade runs over the 15 mm above the
//                      hairline, hair_cap.json line), y = 0. Not COLOR_0: main uses its G, B and A for cloth and face marks.
// The layer's vertices are its own (hair_cap appends them), so the flag never blends into the scalp.
//
//   node hair_fade_uv.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<hero>_HD.glb in place; run after hair_cap)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const TILE_M = 0.08, FADE_M = 0.015;   // 8 cm a tile (was 2 cm: 8.5 tile texels per pixel even in the face close-up, so the shader always took its far fallback; L168)
const HERE = path.dirname(fileURLToPath(import.meta.url));
const [hero, inArg, outArg] = process.argv.slice(2);
const cfg = JSON.parse(fs.readFileSync(path.join(HERE, "hair_cap.json"), "utf8"))[hero];
if (!cfg) { console.error(`no hairline for ${hero} in hair_cap.json`); process.exit(1); }
const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const ncap = (prim.getExtras() || {}).hairCap || 0;
if (!ncap) { console.error(`${hero}: no hair cap on the mesh (run hair_cap.mjs first)`); process.exit(1); }
const P = prim.getAttribute("POSITION"), nv = P.getCount(), idx = prim.getIndices().getArray(), nt = idx.length / 3;
const cap = new Set(); for (let t = nt - ncap; t < nt; t++) for (let k = 0; k < 3; k++) cap.add(idx[3 * t + k]);
const e = [0, 0, 0], pos = (i) => P.getElement(i, e).slice();
const L = cfg.line, lineY = (z) => { if (z <= L[0][0]) return L[0][1]; for (let k = 1; k < L.length; k++) if (z <= L[k][0]) { const t = (z - L[k - 1][0]) / (L[k][0] - L[k - 1][0]); return L[k - 1][1] + t * (L[k][1] - L[k - 1][1]); } return L[L.length - 1][1]; };
let cx = 0, cz = 0, ytop = -9; for (const i of cap) { const p = pos(i); cx += p[0]; cz += p[2]; ytop = Math.max(ytop, p[1]); } cx /= cap.size; cz /= cap.size;
const rs = [...cap].map((i) => { const p = pos(i); return Math.hypot(p[0] - cx, p[2] - cz); }).sort((a, b) => a - b), r = rs[rs.length >> 1];
// every open edge of the layer thins out too, not only the hairline: at the temples the layer is cut by its front limit
// (hair_cap maxZ/sideZ) and a full-density edge there read as a hard vertical line (Abel, Ivo preview)
const key = (i) => { const p = pos(i); return `${Math.round(p[0] * 1e4)},${Math.round(p[1] * 1e4)},${Math.round(p[2] * 1e4)}`; };
const ec = new Map(); for (let t = nt - ncap; t < nt; t++) for (let k = 0; k < 3; k++) { const a = key(idx[3 * t + k]), b = key(idx[3 * t + (k + 1) % 3]), kk = a < b ? a + "|" + b : b + "|" + a; ec.set(kk, (ec.get(kk) || 0) + 1); }
// only the FRONT limit thins out (the cut at hair_cap maxZ / sideZ by the temples). The layer's top edge runs under the hair shell:
// thinning from it too left the strip between shell and hairline at half density at best, so skin showed through up close
// (real build 47512841748, hairfade-abel-back: brown nape under white hair). The hairline itself fades by lineY below.
const frontLimit = (p) => p[2] >= (Math.abs(p[0]) > (cfg.sideX ?? 9) ? (cfg.sideZ ?? cfg.maxZ) : cfg.maxZ) - 0.015;
const edgePts = []; for (const [kk, n] of ec) if (n === 1) for (const s of kk.split("|")) { const q = s.split(",").map((v) => +v / 1e4); if (frontLimit(q)) edgePts.push(q); }
const edgeD = (p) => { let m = 9; for (const q of edgePts) m = Math.min(m, Math.hypot(p[0] - q[0], p[1] - q[1], p[2] - q[2])); return m; };
const EDGE_M = 0.012;
const uv1 = new Float32Array(nv * 2), col = new Uint16Array(nv * 2);
for (const i of cap) {
  const p = pos(i), th = Math.atan2(p[0] - cx, -(p[2] - cz));   // 0 at the back, +-pi at the front (under the shell)
  uv1[2 * i] = (th * r) / TILE_M; uv1[2 * i + 1] = (ytop - p[1]) / TILE_M;
  const f = Math.min(1, Math.max(0, (p[1] - lineY(p[2])) / FADE_M), edgeD(p) / EDGE_M);
  col[2 * i] = Math.round((0.25 + 0.75 * f) * 65535);
}
const buf = doc.getRoot().listBuffers()[0];
const a1 = prim.getAttribute("TEXCOORD_1") || doc.createAccessor().setBuffer(buf); a1.setType("VEC2").setArray(uv1).setNormalized(false);
const a2 = prim.getAttribute("TEXCOORD_2") || doc.createAccessor().setBuffer(buf); a2.setType("VEC2").setArray(col).setNormalized(true);
prim.setAttribute("TEXCOORD_1", a1).setAttribute("TEXCOORD_2", a2);
prim.setExtras({ ...(prim.getExtras() || {}), hairFade: 1 });
await io.write(dst, doc);
console.log(`${hero}: hair fade data on ${cap.size} layer vertices of ${nv} (radius ${r.toFixed(3)} m, tile ${TILE_M * 100} cm, fade ${FADE_M * 1000} mm); wrote ${dst}`);
