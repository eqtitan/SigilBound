// Closes the open root of a procedural tail (blenderforge/accessory_attach.py --tail, chain sb_30) in a shipped hero GLB.
// accessory_attach capped the root with two coincident faces (one each way); they do not survive the build's clean-up, so the
// tube ended in an open ring and a strike that swung the cape aside showed a cut tube end (Vorgrim, real build 49205441454,
// Sword_Attack back 3/4). This adds a shallow closed dome over the first ring, pointing into the body: 8 flat triangles
// that copy the ring's own texture, joints and weights, so the end moves with the tail and reads as tail skin.
//
//   node tail_cap.mjs HERO_OR_GLB [OUT.glb] [--check]     (--check: report the open ring only, write nothing; exit 1 if open)
//
// The ring is found by geometry, not by name: the open edges (used by one triangle, compared by position) among vertices
// weighted to sb_30_0, nearest the chain root. Nothing else in the mesh is touched. Normalized accessors are copied raw
// (gltf-transform's setElement would write floats into them unscaled, L305).
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const DOME = 0.35;   // apex height over the ring, as a share of the ring's radius

export async function capTail(file, out, check = false) {
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(file), root = doc.getRoot();
  const skin = root.listSkins()[0]; if (!skin) throw new Error("no skin");
  const joints = skin.listJoints(), j0 = joints.findIndex((n) => n.getName() === "sb_30_0"), j1 = joints.findIndex((n) => n.getName() === "sb_30_1");
  if (j0 < 0 || j1 < 0) throw new Error("no tail chain sb_30");
  const p0 = joints[j0].getWorldTranslation(), p1 = joints[j1].getWorldTranslation();
  const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], len = (a) => Math.hypot(a[0], a[1], a[2]), mul = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
  const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], nrm = (a) => mul(a, 1 / Math.max(1e-12, len(a)));
  const dir = nrm(sub(p1, p0));   // down the tail
  for (const mesh of root.listMeshes()) for (const prim of mesh.listPrimitives()) {
    const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0"), I = prim.getIndices();
    if (!P || !J || !W || !I) continue;
    const pa = P.getArray(), ja = J.getArray(), wa = W.getArray(), ia = I.getArray(), nv = P.getCount();
    const onRoot = (v) => { for (let c = 0; c < 4; c++) if (ja[v * 4 + c] === j0 && wa[v * 4 + c] > 0) return true; return false; };
    const pos = (v) => [pa[v * 3], pa[v * 3 + 1], pa[v * 3 + 2]], key = (v) => `${Math.round(pa[v * 3] * 1e4)},${Math.round(pa[v * 3 + 1] * 1e4)},${Math.round(pa[v * 3 + 2] * 1e4)}`;
    const edges = new Map();
    for (let t = 0; t < ia.length; t += 3) {
      const v = [ia[t], ia[t + 1], ia[t + 2]]; if (!(onRoot(v[0]) || onRoot(v[1]) || onRoot(v[2]))) continue;   // any corner: with all three, the line where the root bone's weights end looked open (L515)
      const k = v.map(key); if (k[0] === k[1] || k[1] === k[2] || k[0] === k[2]) continue;
      for (let e = 0; e < 3; e++) { const a = k[e], b = k[(e + 1) % 3], id = a < b ? a + "|" + b : b + "|" + a; const x = edges.get(id) || { n: 0, a: v[e], b: v[(e + 1) % 3] }; x.n++; edges.set(id, x); }
    }
    const ring = new Map();   // position key -> a vertex there, for open edges within 20 cm of the chain root
    for (const x of edges.values()) if (x.n === 1 && onRoot(x.a) && onRoot(x.b)) for (const v of [x.a, x.b]) if (len(sub(pos(v), p0)) < 0.2) ring.set(key(v), v);
    if (ring.size < 3) continue;
    const rv = [...ring.values()], ctr = mul(rv.reduce((s, v) => add(s, pos(v)), [0, 0, 0]), 1 / rv.length);
    const rad = rv.reduce((s, v) => s + len(sub(pos(v), ctr)), 0) / rv.length;
    console.log(`${path.basename(file)}: open tail root ring, ${rv.length} corners, radius ${(rad * 100).toFixed(1)} cm, ${(len(sub(ctr, p0)) * 100).toFixed(1)} cm from sb_30_0`);
    if (check) return { open: rv.length };
    // order the ring round the tail's axis, then a fan to an apex pushed back up the axis (into the body)
    const u = nrm(sub(pos(rv[0]), ctr)), w = cross(dir, u);
    rv.sort((a, b) => Math.atan2(dot(sub(pos(a), ctr), w), dot(sub(pos(a), ctr), u)) - Math.atan2(dot(sub(pos(b), ctr), w), dot(sub(pos(b), ctr), u)));
    const apex = add(ctr, mul(dir, -DOME * rad)), n = rv.length, addV = n * 3;
    const grow = (acc) => { const a = acc.getArray(), sz = acc.getElementSize(), b = new a.constructor(a.length + addV * sz); b.set(a); return { a: b, sz }; };
    const sems = prim.listSemantics(), grown = sems.map((s) => grow(prim.getAttribute(s)));
    const copy = (g, from, to) => { for (let c = 0; c < g.sz; c++) g.a[to * g.sz + c] = g.a[from * g.sz + c]; };
    const ib = new (nv + addV > 65535 ? Uint32Array : ia.constructor)(ia.length + addV); ib.set(ia);
    for (let s = 0; s < n; s++) {
      const a = rv[s], b = rv[(s + 1) % n];
      // counter-clockwise seen from outside the tube end (from up the axis): the normal points away from the tail
      let tri = [a, b, a], fn = nrm(cross(sub(pos(b), pos(a)), sub(apex, pos(a)))); let flip = dot(fn, dir) > 0; if (flip) fn = mul(fn, -1);
      const base = nv + s * 3, order = flip ? [1, 0, 2] : [0, 1, 2];
      sems.forEach((sem, k) => {
        const g = grown[k]; tri.forEach((src, c) => copy(g, src, base + c));   // every attribute from the ring (the apex: corner a's)
        if (sem === "POSITION") for (let c = 0; c < 3; c++) g.a[(base + 2) * 3 + c] = apex[c];
        if (sem === "NORMAL") { const acc = prim.getAttribute(sem), q = acc.getNormalized() ? (g.a instanceof Int8Array ? 127 : g.a instanceof Int16Array ? 32767 : 1) : 1; for (let v = 0; v < 3; v++) for (let c = 0; c < 3; c++) g.a[(base + v) * 3 + c] = q === 1 ? fn[c] : Math.round(fn[c] * q); }
      });
      for (let c = 0; c < 3; c++) ib[ia.length + s * 3 + c] = base + order[c];
    }
    sems.forEach((sem, k) => prim.getAttribute(sem).setArray(grown[k].a)); I.setArray(ib);
    await io.write(out || file, doc);
    console.log(`  capped: +${n} triangles, +${addV} vertices -> ${out || file}`);
    return { open: rv.length, capped: n };
  }
  console.log(`${path.basename(file)}: tail root closed`);
  return { open: 0 };
}

if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) {
  const a = process.argv.slice(2).filter((x) => !x.startsWith("--")), check = process.argv.includes("--check");
  if (!a.length) { console.error("usage: node tail_cap.mjs HERO_OR_GLB [OUT.glb] [--check]"); process.exit(2); }
  const file = a[0].endsWith(".glb") ? a[0] : path.join(HERE, "heroes_hd", `SB_Hero_${a[0]}_HD.glb`);
  const r = await capTail(file, a[1], check);
  if (check && r.open) process.exit(1);
}
