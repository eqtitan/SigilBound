// cape-thin.mjs - thin a painted, two-sided cape that is one loose piece (accessory_attach.py: Augustin) so its hero fits his
// triangle band (L464). Sheet capes from cape_sheet.py use blenderforge/cape_lighten.py instead.
// The cape is one cloth surface drawn twice (each triangle also exists with the opposite winding). One side is simplified with its
// normals, UVs and bone weights as attributes, and the other side gets exactly the
// same triangles reversed, so the two never part. Kept vertices keep their exact values; the body is not touched.
// A kit cape (ubc.py make_cape: Clemence) is a closed shell instead: with --shell the whole piece is simplified in one go, its open
// borders locked, and written back indexed as it came.
// Usage: node cape-thin.mjs IN.glb OUT.glb CAPE_TRIS [--shell]
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptSimplifier } from "meshoptimizer";

const [inp, outp, capeTris, mode] = process.argv.slice(2), shell = mode === "--shell";
await MeshoptSimplifier.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(inp), root = doc.getRoot();
const prim = root.listMeshes()[0].listPrimitives()[0]; const targets = prim.listTargets();   // face shapes: their rows follow the kept vertices
const at = Object.fromEntries(["POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"].map((s) => [s, prim.getAttribute(s)]));
const nv = at.POSITION.getCount(), idx = new Uint32Array(prim.getIndices().getArray()), nt = idx.length / 3;
const get = (s) => { const a = at[s], n = a.getElementSize(), o = new Float32Array(nv * n), e = []; for (let i = 0; i < nv; i++) { a.getElement(i, e); for (let k = 0; k < n; k++) o[i * n + k] = e[k]; } return o; };
const P = get("POSITION"), N = get("NORMAL"), T = get("TEXCOORD_0"), J = get("JOINTS_0"), W = get("WEIGHTS_0");
const joints = root.listSkins()[0].listJoints().map((n) => n.getName()), chain = joints.map((n) => /^sb_2\d_\d+$/.test(n));
// weld by position, then the loose piece that carries the cape chains
const id = new Int32Array(nv), key = new Map();
for (let v = 0; v < nv; v++) { const k = `${P[v * 3]},${P[v * 3 + 1]},${P[v * 3 + 2]}`; if (!key.has(k)) key.set(k, key.size); id[v] = key.get(k); }
const par = Int32Array.from({ length: key.size }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < nt; t++) for (const c of [1, 2]) par[find(id[idx[t * 3 + c]])] = find(id[idx[t * 3]]);
const share = (v) => { let s = 0; for (let k = 0; k < 4; k++) if (chain[J[v * 4 + k]]) s += W[v * 4 + k]; return s; };
const vote = new Map(); for (let t = 0; t < nt; t++) if (share(idx[t * 3]) > 0.5) { const r = find(id[idx[t * 3]]); vote.set(r, (vote.get(r) || 0) + 1); }
const piece = [...vote].sort((a, b) => b[1] - a[1])[0][0], cape = [], body = [];
for (let t = 0; t < nt; t++) (find(id[idx[t * 3]]) === piece ? cape : body).push(t);
if (cape.length > nt / 2) throw new Error("the cape is joined to the body");
const used = chain.map((c, k) => (c ? k : -1)).filter((k) => k >= 0), na = 5 + Math.min(used.length, 25), attr = new Float32Array(nv * na);
for (let v = 0; v < nv; v++) { attr.set([N[v * 3], N[v * 3 + 1], N[v * 3 + 2], T[v * 2], T[v * 2 + 1]], v * na); for (let k = 0; k < 4; k++) { const q = used.indexOf(J[v * 4 + k]); if (q >= 0 && q < 25) attr[v * na + 5 + q] += W[v * 4 + k]; } }
const wts = [0.4, 0.4, 0.4, 1, 1, ...Array(na - 5).fill(0.15)];
// only the given triangles' vertices go in: meshopt locks a position that other, unused vertices share
function thin(ia, target, flags) {
  const list = [...new Set(ia)], at2 = new Map(list.map((v, i) => [v, i])), pa = Float32Array.from(list.flatMap((v) => [...P.subarray(v * 3, v * 3 + 3)])), aa = Float32Array.from(list.flatMap((v) => [...attr.subarray(v * na, v * na + na)]));
  const [res, err] = MeshoptSimplifier.simplifyWithAttributes(ia.map((v) => at2.get(v)), pa, 3, aa, na, wts, null, target, 0.05, flags);
  if (res.length > target * 1.02) throw new Error(`stopped at ${res.length / 3} of ${target / 3} triangles`);
  return [res.map((i) => list[i]), err];
}
async function save(src, F, fn) {
  const nw = src.length;
  const accs = [...new Set([prim, ...targets].flatMap((q) => q.listSemantics().map((s) => q.getAttribute(s))))];
  for (const acc of accs) { const x = acc.getArray(), n = acc.getElementSize(), o = new x.constructor(nw * n); src.forEach((v, i) => { for (let k = 0; k < n; k++) o[i * n + k] = x[v * n + k] ?? 0; }); acc.setArray(o); }   // ?? 0: a tool that appended cape vertices may have left the face shapes short
  fn.forEach((n, i) => { if (n) at.NORMAL.setElement(i, n); });
  prim.getIndices().setArray(nw > 65535 ? Uint32Array.from(F) : Uint16Array.from(F)); 
  // the cape tools used to leave the mesh they replaced in the file (Stormbearer carried 2.2 MB of it): drop data nothing uses
  for (const x of root.listAccessors()) if (x.listParents().every((q) => q === root)) x.dispose();
  await io.write(outp, doc);
}
if (shell) {
  const [out, err] = thin(Uint32Array.from(cape.flatMap((t) => [idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]])), Math.floor(+capeTris) * 3, ["LockBorder"]);
  const F0 = [...body.flatMap((t) => [idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]]), ...out], src = [...new Set(F0)].sort((a, b) => a - b), m = new Map(src.map((v, i) => [v, i]));
  await save(src, F0.map((v) => m.get(v)), []);
  console.log(`cape-thin (shell): cape ${cape.length} -> ${out.length / 3} triangles, hero ${nt} -> ${F0.length / 3}, error ${(err * 100).toFixed(2)}% of the cape's size, vertices ${nv} -> ${src.length}`); process.exit(0);
}
// split into the two sides: pair each triangle with its reverse, then flood each side across shared edges of the same winding
const tri = (t) => [id[idx[t * 3]], id[idx[t * 3 + 1]], id[idx[t * 3 + 2]]];
const canon = (a) => { const i = a.indexOf(Math.min(...a)); return `${a[i]},${a[(i + 1) % 3]},${a[(i + 2) % 3]}`; };
const byKey = new Map(cape.map((t) => [canon(tri(t)), t])), mate = new Map();
for (const t of cape) { const m = byKey.get(canon(tri(t).reverse())); if (m === undefined) throw new Error("a cape triangle has no reverse side"); mate.set(t, m); }
const edge = new Map(); for (const t of cape) { const a = tri(t); for (let c = 0; c < 3; c++) { const k = `${a[c]},${a[(c + 1) % 3]}`; if (!edge.has(k)) edge.set(k, []); edge.get(k).push(t); } }
const nrmT = (t) => { const [a, b, c] = [0, 1, 2].map((k) => idx[t * 3 + k] * 3), u = [0, 1, 2].map((k) => P[b + k] - P[a + k]), v = [0, 1, 2].map((k) => P[c + k] - P[a + k]); return [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]; };
const side = new Map();   // on a sheet, a triangle's neighbour of the same side holds the shared edge reversed and is not its own mate
const seedList = [...cape].sort((a, b) => Math.hypot(...nrmT(b)) - Math.hypot(...nrmT(a)));
for (const s0 of seedList) {
  if (side.has(s0)) continue; const n = nrmT(s0), st = [s0]; const lab = n[2] < 0 ? 0 : 1; side.set(s0, lab); side.set(mate.get(s0), 1 - lab);
  while (st.length) { const t = st.pop(), a = tri(t); for (let c = 0; c < 3; c++) for (const u of edge.get(`${a[(c + 1) % 3]},${a[c]}`) || []) if (u !== mate.get(t) && !side.has(u)) { side.set(u, side.get(t)); side.set(mate.get(u), 1 - side.get(t)); st.push(u); } }
}
const A = cape.filter((t) => side.get(t) === 0), B = cape.filter((t) => side.get(t) === 1); if (A.length !== B.length) throw new Error(`sides differ: ${A.length} and ${B.length}`);
// weld side A by position + UV (its normals are averaged later by the weld in prepare-models), so the simplifier sees one surface
const rep = new Map(), weld = (v) => { const k = `${id[v]},${Math.round(T[v * 2] * 4096)},${Math.round(T[v * 2 + 1] * 4096)}`; if (!rep.has(k)) rep.set(k, v); return rep.get(k); };
const ia = Uint32Array.from(A.flatMap((t) => [0, 1, 2].map((c) => weld(idx[t * 3 + c]))));
const [out, err] = thin(ia, Math.floor(capeTris / 2) * 3, []);
// the other side: the same triangles reversed, each corner the side-B vertex at that place (at a UV seam, the ones lying closest together)
const bAt = new Map(); for (const t of B) for (let c = 0; c < 3; c++) { const v = idx[t * 3 + c]; if (!bAt.has(id[v])) bAt.set(id[v], new Set()); bAt.get(id[v]).add(v); }
const uvd = (a, b) => Math.hypot(T[a * 2] - T[b * 2], T[a * 2 + 1] - T[b * 2 + 1]), ob = [], pickB = new Map();
const cand = (p) => { if (!pickB.has(p)) { const s = new Map(); for (const v of bAt.get(p)) { const k = `${Math.round(T[v * 2] * 4096)},${Math.round(T[v * 2 + 1] * 4096)}`; if (!s.has(k)) s.set(k, v); } pickB.set(p, [...s.values()]); } return pickB.get(p); };
let far = 0;
for (let i = 0; i < out.length; i += 3) {
  const c = [out[i + 2], out[i + 1], out[i]].map((v) => cand(id[v])); let best = Infinity, w = null;
  for (const x of c[0]) for (const y of c[1]) for (const z of c[2]) { const d = uvd(x, y) + uvd(y, z) + uvd(z, x); if (d < best) { best = d; w = [x, y, z]; } }
  far = Math.max(far, best); ob.push(...w);
}
// Written back as a flat soup (each triangle its own three vertices and the face's normal), as the rest of the hero is committed:
// weld-hd.mjs smooths a hero only when 90% of him is soup, so an indexed cape would leave his whole body flat-shaded in the game.
const src = [], fn = [], cF = [...out, ...ob], keep = new Uint8Array(nv);
for (const t of body) for (let c = 0; c < 3; c++) keep[idx[t * 3 + c]] = 1;
const remap = new Int32Array(nv).fill(-1); for (let v = 0; v < nv; v++) if (keep[v]) { remap[v] = src.length; src.push(v); fn.push(null); }
const F = body.flatMap((t) => [0, 1, 2].map((c) => remap[idx[t * 3 + c]]));
for (let i = 0; i < cF.length; i += 3) {
  const [a, b, c] = [0, 1, 2].map((k) => cF[i + k] * 3), u = [0, 1, 2].map((k) => P[b + k] - P[a + k]), w = [0, 1, 2].map((k) => P[c + k] - P[a + k]);
  const n = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]], l = Math.hypot(...n); if (!(l > 0)) throw new Error("a flat triangle");
  for (let k = 0; k < 3; k++) { F.push(src.length); src.push(cF[i + k]); fn.push(n.map((x) => x / l)); }
}
await save(src, F, fn);
console.log(`cape-thin: cape ${cape.length} -> ${(out.length + ob.length) / 3} triangles, hero ${nt} -> ${F.length / 3}, error ${(err * 100).toFixed(2)}% of the cape's size, vertices ${nv} -> ${src.length}, longest UV triangle on the far side ${far.toFixed(3)}`);
