// Close an open ring with a shallow dish, two-sided, as part of a rigid prop (Holt's ladle, review 2026-12-10: the generator
// made its bowl as a ring open at both ends, so the ground showed through it from below and on the hero page; his card has a
// deep round bowl). The dish is an ellipse of --ry x --rz at x = --x, its middle --depth further along x, with an inner and
// an outer face; it takes the joint and the texture colour of the prop's vertex nearest its rim.
//
//   node add_dish.mjs HERO --x X --y Y --z Z --ry R --rz R --depth D [--out FILE]      (rest pose, GLB metres)
import path from "node:path"; import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const here = path.dirname(fileURLToPath(import.meta.url)), [hero, ...r] = process.argv.slice(2);
const o = (k, d) => { const i = r.indexOf("--" + k); return i < 0 ? d : r[i + 1]; }, n = (k) => +o(k);
const file = path.join(here, "heroes_hd", `SB_Hero_${hero}_HD.glb`), io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
try { const m = await import("meshoptimizer"); io.registerDependencies({ "meshopt.decoder": m.MeshoptDecoder, "meshopt.encoder": m.MeshoptEncoder }); await m.MeshoptDecoder.ready; } catch {}
const doc = await io.read(file), prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const X = n("x"), Y = n("y"), Z = n("z"), RY = n("ry"), RZ = n("rz"), D = n("depth"), SEG = 20, RINGS = [1, 0.72, 0.4];
const pos = prim.getAttribute("POSITION"), v = [0, 0, 0]; let near = 0, best = 9;
for (let i = 0; i < pos.getCount(); i++) { pos.getElement(i, v); const d = Math.hypot(v[0] - X, v[1] - (Y + RY), v[2] - Z); if (d < best) { best = d; near = i; } }
const P = [], N = [], I = [], base = pos.getCount();
for (const side of [1, -1]) {   // 1: the face toward -D (inside), -1: toward +D (outside)
  const s0 = base + P.length, sg = Math.sign(D), off = side === 1 ? 0 : sg * 0.004;
  RINGS.forEach((k) => { for (let i = 0; i < SEG; i++) { const a = (i / SEG) * 2 * Math.PI, dx = D * (1 - k * k); P.push([X + dx + off, Y + RY * k * Math.cos(a), Z + RZ * k * Math.sin(a)]);
    const g = [1, (2 * D * k * Math.cos(a)) / RY, (2 * D * k * Math.sin(a)) / RZ], l = Math.hypot(...g) * -sg * side; N.push(g.map((c) => c / l)); } });
  const c = base + P.length; P.push([X + D + off, Y, Z]); N.push([-sg * side, 0, 0]);
  const tri = (a, b, d) => { const A = P[a - base], B = P[b - base], C = P[d - base], u = B.map((q, i) => q - A[i]), w = C.map((q, i) => q - A[i]), m = N[a - base];
    const f = (u[1] * w[2] - u[2] * w[1]) * m[0] + (u[2] * w[0] - u[0] * w[2]) * m[1] + (u[0] * w[1] - u[1] * w[0]) * m[2]; I.push(...(f > 0 ? [a, b, d] : [a, d, b])); };
  for (let q = 0; q < RINGS.length; q++) for (let i = 0; i < SEG; i++) { const a = s0 + q * SEG + i, b = s0 + q * SEG + ((i + 1) % SEG);
    if (q < RINGS.length - 1) { tri(a, b, a + SEG); tri(b, b + SEG, a + SEG); } else tri(a, b, c); }
}
// the two faces joined at the rim, so the dish is one closed piece (no open edge for the tear check)
const two = base + RINGS.length * SEG + 1; for (let i = 0; i < SEG; i++) { const k = (i + 1) % SEG, w = D < 0; I.push(...(w ? [base + i, two + i, base + k, base + k, two + i, two + k] : [base + i, base + k, two + i, base + k, two + k, two + i])); }
const grow = (acc, fn) => { const A = acc.getArray(), k = acc.getElementSize(), B = new A.constructor(A.length + P.length * k); B.set(A);
  acc.setArray(B); const e = new Array(k); for (let i = 0; i < P.length; i++) acc.setElement(base + i, fn(i, acc.getElement(near, e))); };
for (const s of prim.listSemantics()) grow(prim.getAttribute(s), s === "POSITION" ? (i) => P[i] : s === "NORMAL" ? (i) => N[i] : (_, e) => e);
for (const t of prim.listTargets()) for (const s of t.listSemantics()) grow(t.getAttribute(s), (_, e) => e.map(() => 0));
const ix = prim.getIndices(), J = [...ix.getArray(), ...I]; ix.setArray(base + P.length > 65535 ? new Uint32Array(J) : new Uint16Array(J));
await io.write(o("out", file), doc); console.log(`${hero}: dish of ${I.length / 3} triangles closes the ring at x ${X} (rim ${(best * 100).toFixed(1)} cm from the prop)`);
