// node tour_poses.mjs GLB OUT.bin CLIP:t,CLIP:t ...  -> float32 [n poses][nv*3] glTF-space skinned positions (+ header nv)
import fs from "node:fs";
const M = new URL("./", import.meta.url).href;
const { loadAll } = await import(M + "solid_check.mjs");
const { skin } = await import(M + "tear_check.mjs");
const [file, out, ...specs] = process.argv.slice(2);
const h = loadAll(file); const bufs = [];
for (const s of specs) { const [c, t] = s.split(":"); bufs.push(Float32Array.from(skin(h, c, +t).pos.slice(0, h.nv * 3))); }
const hdr = new Int32Array([h.nv, bufs.length, h.I.length / 3, h.mainTris]);
fs.writeFileSync(out, Buffer.concat([Buffer.from(hdr.buffer), ...bufs.map(b => Buffer.from(b.buffer)), Buffer.from(Int32Array.from(h.I).buffer), Buffer.from(Float32Array.from(h.UV.slice(0, h.nv * 2)).buffer)]));
console.log("nv", h.nv, "poses", bufs.length, "tris", h.I.length / 3, "main", h.mainTris);
