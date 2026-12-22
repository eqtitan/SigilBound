// node ao_face_ysolde.mjs HERO.glb AO_IN.jpg AO_OUT.jpg [reach=0.03] [u0=0.6667]
// Re-bakes Ysolde's AO with a short reach and uses it only on the face/neck UV strip (u >= u0, the v2.4 face island);
// the rest of the atlas keeps the shipped AO texel for texel. The shipped bake reaches 14% of her 2.1 m extent (30 cm,
// the T-pose chain sets the extent), so the hair mass and collar darkened her lower face from the mouth corner to the chin.
import fs from "node:fs";
import { readHero, bakeAo, decodeImage, encodeJpegMarked } from "./bake-maps.mjs";
const [glb, inp, out, r = "0.03", u0s = "0.6667"] = process.argv.slice(2);
const h = await readHero(glb), short = bakeAo(h, { reach: +r }).img, old = decodeImage(fs.readFileSync(inp));
if (old.width !== short.width || old.height !== short.height) throw new Error("size");
const W = old.width, u0 = +u0s, img = { width: W, height: old.height, data: Uint8Array.from(old.data) }; let n = 0;
for (let y = 0; y < old.height; y++) for (let x = 0; x < W; x++) { if ((x + 0.5) / W < u0) continue; const o = (y * W + x) * 4; img.data.set(short.data.subarray(o, o + 4), o); n++; }
fs.writeFileSync(out, encodeJpegMarked(img, 92)); console.log("replaced", n, "texels of", W * old.height, "reach", r);
