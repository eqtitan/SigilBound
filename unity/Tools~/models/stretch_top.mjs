// Make the upper part of one upright part taller, the base untouched: a crown whose prongs came out of image-to-3D too short (Aelira).
//   node stretch_top.mjs IN.glb OUT.glb --from 0.35 --by 1.7 [--flare 1.3]     (--flare: how much wider the top ends up, so prongs fan out; --from: share of the height where the stretch starts; +Y is up)
// Run it on the part after p0_part.mjs, before accessory_attach.py. Free; keeps the texture.
import { NodeIO } from "@gltf-transform/core";
const A = process.argv.slice(2), opt = (k, d) => { const i = A.indexOf(k); return i < 0 ? d : +A[i + 1]; }, from = opt("--from", 0.35), by = opt("--by", 1.5), flare = opt("--flare", 1);
const io = new NodeIO(), d = await io.read(A[0]), P = [], e = [0, 0, 0]; let lo = Infinity, hi = -Infinity; const b = [Infinity, -Infinity, Infinity, -Infinity];
for (const m of d.getRoot().listMeshes()) for (const p of m.listPrimitives()) P.push(p);
for (const p of P) { const a = p.getAttribute("POSITION"); for (let i = 0; i < a.getCount(); i++) { a.getElement(i, e); lo = Math.min(lo, e[1]); hi = Math.max(hi, e[1]); b[0] = Math.min(b[0], e[0]); b[1] = Math.max(b[1], e[0]); b[2] = Math.min(b[2], e[2]); b[3] = Math.max(b[3], e[2]); } }
const cx = (b[0] + b[1]) / 2, cz = (b[2] + b[3]) / 2;
const cut = lo + (hi - lo) * from;
for (const p of P) {
  const a = p.getAttribute("POSITION"), n = p.getAttribute("NORMAL"), v = [0, 0, 0];
  for (let i = 0; i < a.getCount(); i++) {
    a.getElement(i, e); if (e[1] <= cut) continue;
    const k = 1 + (flare - 1) * (e[1] - cut) / (hi - cut); e[0] = cx + (e[0] - cx) * k; e[2] = cz + (e[2] - cz) * k; e[1] = cut + (e[1] - cut) * by; a.setElement(i, e);
    if (n) { n.getElement(i, v); v[1] /= by; const l = Math.hypot(...v) || 1; n.setElement(i, v.map((x) => x / l)); }
  }
}
await io.write(A[1], d); console.log(`[stretch] height ${(hi - lo).toFixed(3)} -> ${(cut + (hi - cut) * by - lo).toFixed(3)}`);
