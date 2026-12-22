// Removes triangles that lie exactly on another triangle of the same mesh (same three points, same way round, same skin weights):
// a part exported twice. The game draws with ZTest LEqual, so of two equal triangles the LAST one drawn is seen; the earlier copy goes
// and the picture stays the same (L515). Then unused vertices are dropped, face shapes included.
//   cd unity/Tools~/models && node ../blenderforge/drop_doubles.mjs SRC.glb DST.glb      (then node repack-glb.mjs as usual)
import { createRequire } from "node:module"; import path from "node:path"; import { pathToFileURL } from "node:url";
const req = createRequire(path.resolve("prepare-models.mjs")), load = (m) => import(pathToFileURL(req.resolve(m)).href);
const { NodeIO } = await load("@gltf-transform/core"), { ALL_EXTENSIONS } = await load("@gltf-transform/extensions"), { compactPrimitive } = await load("@gltf-transform/functions");
const [,, src, dst] = process.argv, io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
for (const mesh of doc.getRoot().listMeshes()) for (const p of mesh.listPrimitives()) {
  const P = p.getAttribute("POSITION"), J = p.getAttribute("JOINTS_0"), W = p.getAttribute("WEIGHTS_0"), I = p.getIndices().getArray(), n = P.getCount(), key = [];
  const skin = (i) => { const j = J.getElement(i, []), w = W.getElement(i, []); return j.map((x, k) => [x, w[k]]).filter((x) => x[1] > 0.01).sort((a, b) => a[0] - b[0]); };
  for (let i = 0; i < n; i++) key.push(P.getElement(i, []).map((x) => x.toFixed(4)).join());
  const last = new Map(), drop = new Set(); let other = 0;
  for (let t = 0; t < I.length; t += 3) {
    const v = [I[t], I[t + 1], I[t + 2]], k = v.map((x) => key[x]); if (new Set(k).size < 3) continue;
    const r = k.indexOf(k.slice().sort()[0]), o = [v[r], v[(r + 1) % 3], v[(r + 2) % 3]], s = o.map((x) => key[x]).join("|"), was = last.get(s);
    if (was) {
      const same = o.every((x, m) => { const a = skin(x), b = new Map(skin(was.o[m])); return a.length === b.size && a.every(([j, w]) => Math.abs((b.get(j) ?? 9) - w) < 0.03); });
      if (same) drop.add(was.t); else { other++; continue; }
    }
    last.set(s, { t, o });
  }
  const out = []; for (let t = 0; t < I.length; t += 3) if (!drop.has(t)) out.push(I[t], I[t + 1], I[t + 2]);
  p.getIndices().setArray(new I.constructor(out)); compactPrimitive(p);
  console.log(`${mesh.getName()}: ${I.length / 3} -> ${out.length / 3} triangles, ${n} -> ${p.getAttribute("POSITION").getCount()} vertices; ${other} doubles kept (other skin weights)`);
}
await io.write(dst, doc);
