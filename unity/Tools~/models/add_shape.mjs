// A clean round part on a hero where the generator made a lump (Holt, reviews 2026-12-11): a deep round bowl for a ladle whose
// generated head was a flat ring with a wedge under it, or a loop handle (torus) on a helmet. Closed, smooth, one piece; it takes
// the joint and the texture colour of the hero's vertex nearest --like (or the shape's own centre).
//
//   node add_shape.mjs HERO bowl --at X,Y,Z --radius R --depth D [--wall 0.007] [--thick K] [--cut AXIS,VALUE --within R2]   [--uv U,V]  (opens toward +x, D > 0 deep toward -x)
//        --cut z,0.262: first removes the old head: triangles of the same joint past that plane, within R2 of --at
//   node add_shape.mjs HERO ring --at X,Y,Z --radius R --tube T --normal 0,0,1 [--like X,Y,Z]                        (rest pose, GLB metres)
import path from "node:path"; import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const here = path.dirname(fileURLToPath(import.meta.url)), [hero, shape, ...r] = process.argv.slice(2);
const o = (k, d) => { const i = r.indexOf("--" + k); return i < 0 ? d : r[i + 1]; }, n = (k, d) => +o(k, d), v3 = (k, d) => (o(k) ? o(k).split(",").map(Number) : d);
const file = path.join(here, "heroes_hd", `SB_Hero_${hero}_HD.glb`), io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
try { const m = await import("meshoptimizer"); io.registerDependencies({ "meshopt.decoder": m.MeshoptDecoder, "meshopt.encoder": m.MeshoptEncoder }); await m.MeshoptDecoder.ready; } catch {}
const doc = await io.read(file), prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const at = v3("at"), R = n("radius"), pos = prim.getAttribute("POSITION"), count = pos.getCount(), ix = prim.getIndices(); let old = [...ix.getArray()], cut = 0; 
const J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0"), dom = (i) => { const j = J.getElement(i, []), w = W.getElement(i, []); let k = 0; for (let q = 1; q < 4; q++) if (w[q] > w[k]) k = q; return j[k]; };
const P0 = (i) => pos.getElement(i, []), dist = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
if (o("cut")) {
  const [ax, val] = o("cut").split(","), a = "xyz".indexOf(ax), far = n("within", 0.25), past = (i) => { const p = P0(i); return p[a] > +val && dist(p, at) < far; };
  // the old head's joint: the one that has every vertex nearest the centre (a prop is rigid on one joint)
  let b = 9, jt = -1; for (let i = 0; i < count; i++) { const d = dist(P0(i), at); if (d < b) { b = d; jt = dom(i); } }
  const keep = [], span = []; for (let t = 0; t < old.length; t += 3) { const f = old.slice(t, t + 3); if (!f.every((i) => dom(i) === jt) || !f.some(past)) { keep.push(...f); continue; }
    if (f.every(past)) { cut++; continue; } span.push(f); }
  // a handle's long triangles reach across the plane: they stay, their far corners drawn in to a stub at the plane round --like
  const L = v3("like", at), g = n("stub", 0.011), moved = new Map(); for (const f of span) { for (const i of f) if (past(i)) moved.set(i, P0(i)); keep.push(...f); }
  for (const [i, p] of moved) pos.setElement(i, p.map((c, q) => (q === a ? +val - 0.001 : L[q] + Math.max(-g, Math.min(g, c - L[q])))));
  // the stub's open end closed with a fan (it sits inside the bowl's wall, but an open edge is an open edge)
  const key = (i) => P0(i).map((c) => Math.round(c * 1e5)).join(), ed = new Map(), kept = new Set(keep);
  for (let t = 0; t < keep.length; t += 3) for (let q = 0; q < 3; q++) { const x = keep[t + q], y = keep[t + ((q + 1) % 3)], k = [key(x), key(y)].sort().join("|"), h = ed.get(k); h ? h.n++ : ed.set(k, { n: 1, x, y }); }
  const open = [...ed.values()].filter((h) => h.n === 1 && key(h.x) !== key(h.y) && [h.x, h.y].every((i) => dist(P0(i), L) < 0.12 && P0(i)[a] > +val - 0.03));
  if (open.length > 2) { const hub = open[0].x; for (const h of open) if (key(h.x) !== key(hub) && key(h.y) !== key(hub)) keep.push(h.y, h.x, hub); }
  old = keep;
  // --thick K: the rod it hangs on, K times as thick about the line through --like along the cut's axis
  if (o("thick")) {
    const up = new Map(), find = (k) => { while (up.get(k) !== k) k = up.get(k); return k; }, K = n("thick"); for (const i of kept) up.set(key(i), key(i));
    for (let t = 0; t < old.length; t += 3) { const f = [0, 1, 2].map((q) => find(key(old[t + q]))); up.set(f[1], f[0]); up.set(find(f[2]), f[0]); }
    const root = moved.size ? find(key([...moved.keys()][0])) : null, rod = [...kept].filter((i) => find(key(i)) === root), q0 = rod.map(P0);
    rod.forEach((i, m) => pos.setElement(i, q0[m].map((c, q) => (q === a ? c : L[q] + (c - L[q]) * K)))); console.log(`${hero}: rod of ${rod.length} vertices x${K} thick, ${open.length} open edges capped`);
  }
}
const like = v3("like", at), used = new Set(old); let near = 0, best = 9; for (const i of used) { const d = dist(P0(i), like); if (d < best) { best = d; near = i; } }
const P = [], N = [], I = [], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], unit = (a) => { const l = Math.hypot(...a) || 1; return a.map((c) => c / l); };
const grid = (nu, nv, f) => {   // a closed-in-u surface; f(u 0..nu-1, v 0..nv-1) -> [point, normal]; wound to its normals
  const s = P.length; for (let v = 0; v < nv; v++) for (let u = 0; u < nu; u++) { const [p, m] = f(u, v); P.push(p); N.push(unit(m)); } return s; };
const face = (a, b, c) => { const A = P[a], u = P[b].map((q, i) => q - A[i]), w = P[c].map((q, i) => q - A[i]), m = cross(u, w), l = Math.hypot(...m); if (l < 1e-12) return; const s = N[a].map((q, i) => q + N[b][i] + N[c][i]);
  I.push(...(m[0] * s[0] + m[1] * s[1] + m[2] * s[2] > 0 ? [a, b, c] : [a, c, b])); };
if (shape === "bowl") {   // the lathe profile: pole outside -> lip -> pole inside, about the x axis
  const D = n("depth"), w = n("wall", 0.007), prof = [], K = 7;
  for (let k = 0; k <= K; k++) { const t = (k / K) * Math.PI / 2; prof.push([-D * Math.cos(t), R * Math.sin(t), -Math.cos(t) / D, Math.sin(t) / R]); }
  prof.push([w * 0.7, R - w * 0.2, 1, 0.8], [w * 0.7, R - w * 0.9, 1, -0.8]);
  for (let k = K; k >= 0; k--) { const t = (k / K) * Math.PI / 2; prof.push([-(D - w) * Math.cos(t), (R - w) * Math.sin(t), Math.cos(t) / D, -Math.sin(t) / R]); }
  const SEG = 24, s = grid(SEG, prof.length, (u, v) => { const a = (u / SEG) * 2 * Math.PI, [x, q, nx, nq] = prof[v]; return [[at[0] + x, at[1] + q * Math.cos(a), at[2] + q * Math.sin(a)], [nx, nq * Math.cos(a), nq * Math.sin(a)]]; });
  for (let v = 0; v + 1 < prof.length; v++) for (let u = 0; u < SEG; u++) { const a = s + v * SEG + u, b = s + v * SEG + ((u + 1) % SEG); face(a, b, a + SEG); face(b, b + SEG, a + SEG); }
} else if (shape === "ring") {
  const T = n("tube"), m = unit(v3("normal", [0, 0, 1])), e1 = unit(cross(Math.abs(m[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0], m)), e2 = cross(m, e1), U = 18, V = 8;
  const s = grid(U, V, (u, v) => { const a = (u / U) * 2 * Math.PI, b = (v / V) * 2 * Math.PI, d = e1.map((c, i) => c * Math.cos(a) + e2[i] * Math.sin(a)), q = d.map((c, i) => c * Math.cos(b) + m[i] * Math.sin(b)); return [at.map((c, i) => c + d[i] * R + q[i] * T), q]; });
  for (let v = 0; v < V; v++) for (let u = 0; u < U; u++) { const a = s + v * U + u, b = s + v * U + ((u + 1) % U), c = s + ((v + 1) % V) * U + u, d = s + ((v + 1) % V) * U + ((u + 1) % U); face(a, b, c); face(b, d, c); }
} else throw new Error("add_shape: bowl or ring");
const grow = (acc, fn) => { const A = acc.getArray(), k = acc.getElementSize(), B = new A.constructor(A.length + P.length * k); B.set(A); acc.setArray(B); const e = new Array(k); for (let i = 0; i < P.length; i++) acc.setElement(count + i, fn(i, acc.getElement(near, e))); };
for (const s of prim.listSemantics()) grow(prim.getAttribute(s), s === "POSITION" ? (i) => P[i] : s === "NORMAL" ? (i) => N[i] : s === "TEXCOORD_0" && o("uv") ? () => v3("uv") : (_, e) => e);
for (const t of prim.listTargets()) for (const s of t.listSemantics()) grow(t.getAttribute(s), (_, e) => e.map(() => 0));
const all = [...old, ...I.map((i) => i + count)]; ix.setArray(count + P.length > 65535 ? new Uint32Array(all) : new Uint16Array(all));
await io.write(o("out", file), doc); console.log(`${hero}: ${shape} of ${I.length / 3} triangles at [${at}]${cut ? `, ${cut} old triangles out` : ""}, coloured like a vertex ${(best * 100).toFixed(1)} cm away`);
