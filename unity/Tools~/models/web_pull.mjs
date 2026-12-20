// Pulls loose webs of skin off a regenerated hero's hands and forearms (hero pipeline, P3). An image-to-3D body stands with
// its arms down, so a thumb or cuff can be fused to the hip plate. When the arms go up to the T-pose the fused points stay
// half way and the skin between them becomes long blades under the hand (Stormbearer, both hands). Their mark is clear:
// points far out along the arm that still carry a share of a trunk or leg bone. They are relaxed onto the skin around
// them (the web shrinks to a patch), and take their bones from it. Mesh points and UVs stay; nothing is deleted.
//   node web_pull.mjs IN.glb OUT.glb [--share 0.1] [--out 0.4] [--rounds 400]
//   --share   trunk or leg weight that marks a point        --out   only points further than this from the middle, metres
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadAll } from "./solid_check.mjs";
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? +argv[i + 1] : d; };
const [src, dst] = argv, SH = opt("--share", 0.1), OUT = opt("--out", 0.4), R = opt("--rounds", 400), h = loadAll(src);
const nm = (v, k) => h.names[h.joints[h.J[v * 4 + k]]], arm = /^(lowerarm|hand|index|middle|ring|pinky|thumb)_/, trunk = /^(pelvis|spine|thigh|calf)/;
const id = new Map(), g = []; for (let v = 0; v < h.nv; v++) { const k = [0, 1, 2].map((i) => Math.round(h.P[v * 3 + i] * 5000)).join(); if (!id.has(k)) id.set(k, id.size); g[v] = id.get(k); }
const n = id.size, N = Array.from({ length: n }, () => new Set()), P = [], rep = [], T = new Float32Array(n), A = new Float32Array(n);
for (let v = 0; v < h.nv; v++) { const i = g[v]; P[i] = [h.P[v * 3], h.P[v * 3 + 1], h.P[v * 3 + 2]]; rep[i] = v; let t = 0, a = 0; for (let k = 0; k < 4; k++) { if (trunk.test(nm(v, k))) t += h.W[v * 4 + k]; if (arm.test(nm(v, k))) a += h.W[v * 4 + k]; } T[i] = Math.max(T[i], t); A[i] = Math.max(A[i], a); }
for (let t = 0; t < h.I.length; t += 3) { const a = [0, 1, 2].map((i) => g[h.I[t + i]]); for (const x of a) for (const y of a) if (x !== y) N[x].add(y); }
const web = new Set(); for (let i = 0; i < n; i++) if (T[i] > SH && A[i] > 0.2 && Math.abs(P[i][0]) > OUT && N[i].size) web.add(i);
if (!web.size) { console.log("web_pull: no webs"); if (dst && dst !== src) { const io = new NodeIO().registerExtensions(ALL_EXTENSIONS); await io.write(dst, await io.read(src)); } process.exit(0); }
const P0 = P.map((p) => [...p]), from = new Map();
for (let r = 0; r < R; r++) for (const i of web) { const q = [...N[i]]; P[i] = [0, 1, 2].map((k) => q.reduce((s, j) => s + P[j][k], 0) / q.length); }
// bones from the nearest point of the sound skin around the web, where the web point ended up
const rim = new Set(); for (const i of web) for (const j of N[i]) if (!web.has(j)) rim.add(j);
for (const i of web) { let b = 1e9; for (const j of rim) { const d = Math.hypot(...P[i].map((x, k) => x - P[j][k])); if (d < b) { b = d; from.set(i, j); } } }
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const AP = prim.getAttribute("POSITION"), AJ = prim.getAttribute("JOINTS_0"), AW = prim.getAttribute("WEIGHTS_0"), NR = prim.getAttribute("NORMAL"), e = [0, 0, 0, 0];
if (AP.getCount() !== h.nv) { console.error("several primitives: run before the mesh is split"); process.exit(2); }
// normals of the web and the ring around it, from the new shape
const ring = new Set(web); for (const i of web) for (const j of N[i]) ring.add(j); const acc = new Map([...ring].map((i) => [i, [0, 0, 0]]));
for (let t = 0; t < h.I.length; t += 3) { const a = [0, 1, 2].map((i) => g[h.I[t + i]]); if (!a.some((i) => ring.has(i))) continue; const u = [0, 1, 2].map((k) => P[a[1]][k] - P[a[0]][k]), w = [0, 1, 2].map((k) => P[a[2]][k] - P[a[0]][k]), c = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]]; for (const i of a) { const s = acc.get(i); if (s) for (let k = 0; k < 3; k++) s[k] += c[k]; } }
for (let v = 0; v < h.nv; v++) { const i = g[v]; if (NR && ring.has(i)) { const s = acc.get(i), l = Math.hypot(...s); if (l > 1e-12) NR.setElement(v, s.map((x) => x / l)); } if (!web.has(i)) continue; AP.setElement(v, P[i]); const f = from.get(i); if (f != null) { AJ.setElement(v, AJ.getElement(rep[f], e)); AW.setElement(v, AW.getElement(rep[f], e)); } }
await io.write(dst, doc);
const mv = [...web].map((i) => Math.hypot(...P[i].map((x, k) => x - P0[i][k]))); console.log(`web_pull: ${web.size} points pulled in, furthest ${(Math.max(...mv) * 100).toFixed(1)} cm`);
