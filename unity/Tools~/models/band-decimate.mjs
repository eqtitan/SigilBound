// Rarity-band decimation (MODEL_STANDARD 5a, POLY_BUDGET_AUDIT.md fix batches). prepare-models runs it on the shipped copy
// of every hero listed in rarity_bands.json "decimate", after the snap and the weld (so image-to-3D soups can simplify
// too), and before the LOD1/LOD2 are built from the result. The committed GLBs never change: dropping a hero from the
// list restores its full mesh.
// How: meshoptimizer's simplifier with the normals as attributes, seams kept (its default: no Permissive flag, the
// same as LOD1/LOD2), aiming at the band's top times "trim" (default 0.98, so the result lands inside the band).
// It only removes vertices: every kept vertex keeps its exact position, UV, normal, skin weights and morph-target
// deltas, so the maps, the rig and the face rig stay valid. Vertices a morph target moves (face-rig.mjs: Blink,
// JawOpen, Smile, Frown) are locked, so the face keeps every vertex it animates; so are spring-chain cloth, small or
// thin loose pieces and open borders (see SMALL_VERTS and the sb_ lock below). Unused vertices are then dropped from
// every attribute and morph target.
// Usage (check one hero without prepare-models): node band-decimate.mjs IN.glb OUT.glb TARGET_TRIS
import { fileURLToPath } from "node:url";
import { MeshoptSimplifier } from "meshoptimizer";

// Relative to the mesh's size; stepped up until the target is reached. A hero that can't reach it by 0.02 under the locks
// below is skipped (left whole), never forced (batch 1 review: a trim must not tear, L167).
const ERRORS = [0.005, 0.01, 0.02];
// Small or thin loose pieces (straps, beads, rings, studs, spars) are locked whole: under SMALL_VERTS welded vertices, or
// smaller than SMALL_EXTENT of the hero's size. Open borders are locked too (meshopt LockBorder): a sleeve or hem keeps
// its exact outline, so the tear detector's "holes" (open edge length) cannot change.
const SMALL_VERTS = 150, SMALL_EXTENT = 0.04;

// Returns the counts and remap (old vertex -> new, -1 dropped).
export async function decimateDoc(doc, targetTris) {
  await MeshoptSimplifier.ready;
  const meshes = doc.getRoot().listMeshes();
  if (meshes.length !== 1 || meshes[0].listPrimitives().length !== 1) return { why: "not one mesh with one primitive" };
  const prim = meshes[0].listPrimitives()[0], pos = prim.getAttribute("POSITION"), ind = prim.getIndices();
  if (prim.getMode() !== 4 || !pos || !ind || pos.getComponentType() !== 5126) return { why: "not an indexed float triangle mesh" };
  const idx = new Uint32Array(ind.getArray()), nv = pos.getCount(), before = idx.length / 3;
  const target = Math.floor(targetTris) * 3;
  if (idx.length <= target) return { why: "already under the target", before, after: before };

  // Normals as attributes (unit vectors; weight 0.5 keeps creases and silhouettes without fighting the target).
  const nrm = prim.getAttribute("NORMAL"), attr = new Float32Array(nv * 3);
  if (nrm) { const el = []; for (let i = 0; i < nv; i++) { nrm.getElement(i, el); attr[i * 3] = el[0]; attr[i * 3 + 1] = el[1]; attr[i * 3 + 2] = el[2]; } }
  const lock = new Uint8Array(nv); let locked = 0;
  for (const t of prim.listTargets()) {
    const d = t.getAttribute("POSITION"); if (!d) continue;
    const el = [];
    for (let i = 0; i < nv; i++) { d.getElement(i, el); if (!lock[i] && Math.abs(el[0]) + Math.abs(el[1]) + Math.abs(el[2]) > 1e-7) { lock[i] = 1; locked++; } }
  }
  const p = pos.getArray();
  // Spring-chain cloth (capes, soft wings: any weight on an sb_ bone) only moves in the game, where offline checks can't
  // see it stretch: never trimmed.
  const skinJ = doc.getRoot().listSkins()[0]?.listJoints().map((n) => n.getName()) || [];
  const J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
  if (J && W) { const j = [], w = []; for (let i = 0; i < nv; i++) { J.getElement(i, j); W.getElement(i, w); for (let k = 0; k < 4; k++) if (w[k] > 0 && (skinJ[j[k]] || "").startsWith("sb_")) { lock[i] = 1; break; } } }
  const small = lockSmallPieces(p, idx, nv, lock); locked = lock.reduce((a, b) => a + b, 0);
  let out = null, used = 0;
  for (const err of ERRORS) {
    used = err;
    [out] = MeshoptSimplifier.simplifyWithAttributes(idx, p, 3, attr, 3, nrm ? [0.5, 0.5, 0.5] : [], locked ? lock : null, target, err, ["LockBorder"]);
    if (out.length <= target * 1.01) break;
  }
  if (!out || out.length < 3 || out.length >= idx.length) return { why: "the simplifier removed nothing", before, after: before };
  if (out.length > target * 1.02) return { why: `skipped: ${out.length / 3} triangles at error ${used} with seams, borders and ${small} small pieces locked`, before, after: before };

  // Compact: keep the used vertices in their original order (ascending, so LOD files' deltas stay small).
  const keep = new Uint8Array(nv); for (const i of out) keep[i] = 1;
  const remap = new Int32Array(nv).fill(-1); let nw = 0;
  for (let i = 0; i < nv; i++) if (keep[i]) remap[i] = nw++;
  const accs = [...prim.listSemantics().map((s) => prim.getAttribute(s)), ...prim.listTargets().flatMap((t) => t.listSemantics().map((s) => t.getAttribute(s)))];
  for (const acc of new Set(accs)) {
    const a = acc.getArray(), n = acc.getElementSize(), o = new a.constructor(nw * n);
    for (let i = 0; i < nv; i++) if (keep[i]) for (let k = 0; k < n; k++) o[remap[i] * n + k] = a[i * n + k];
    acc.setArray(o);
  }
  const ni = new Uint32Array(out.length); for (let c = 0; c < out.length; c++) ni[c] = remap[out[c]];
  ind.setArray(nw > 65535 ? ni : Uint16Array.from(ni));
  return { before, after: out.length / 3, verts: [nv, nw], locked, error: used, remap };
}

// Locks every vertex of the small or thin pieces (pieces = triangles joined through shared positions). Returns how many.
function lockSmallPieces(p, idx, nv, lock) {
  const id = new Int32Array(nv), key = new Map();
  for (let v = 0; v < nv; v++) { const k = `${Math.round(p[v * 3] * 1e4)},${Math.round(p[v * 3 + 1] * 1e4)},${Math.round(p[v * 3 + 2] * 1e4)}`; let w = key.get(k); if (w === undefined) { w = key.size; key.set(k, w); } id[v] = w; }
  const par = Int32Array.from({ length: key.size }, (_, i) => i);
  const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = find(id[idx[t]]), b = find(id[idx[t + 1]]), c = find(id[idx[t + 2]]); par[b] = a; par[find(c)] = a; }
  let lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
  for (let v = 0; v < nv; v++) for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], p[v * 3 + k]); hi[k] = Math.max(hi[k], p[v * 3 + k]); }
  const size = Math.max(hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]);
  const comp = new Map();
  for (let v = 0; v < nv; v++) {
    const r = find(id[v]); let c = comp.get(r);
    if (!c) { c = { n: new Set(), lo: [Infinity, Infinity, Infinity], hi: [-Infinity, -Infinity, -Infinity], verts: [] }; comp.set(r, c); }
    c.n.add(id[v]); c.verts.push(v); for (let k = 0; k < 3; k++) { c.lo[k] = Math.min(c.lo[k], p[v * 3 + k]); c.hi[k] = Math.max(c.hi[k], p[v * 3 + k]); }
  }
  let n = 0;
  for (const c of comp.values()) {
    const ext = Math.max(c.hi[0] - c.lo[0], c.hi[1] - c.lo[1], c.hi[2] - c.lo[2]);
    if (c.n.size < SMALL_VERTS || ext < SMALL_EXTENT * size) { n++; for (const v of c.verts) lock[v] = 1; }
  }
  return n;
}

// The decimation target for a hero from rarity_bands.json and its rarity, or null when it is not listed. A hero on
// "overUntilRemodel" with a target is trimmed only that far (the band top would break its LOD1 or its tear lines).
export function bandTarget(bands, rarity, id) {
  if (!bands || !Array.isArray(bands.decimate) || !bands.decimate.includes(id)) return null;
  const ou = bands.overUntilRemodel && bands.overUntilRemodel[id]; // a partial trim (owner 2026-12-04, L168)
  if (ou && ou.target) return ou.target;
  const b = bands.bands && bands.bands[rarity];
  return b ? Math.floor(b.max * (bands.trim || 0.98)) : null;
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const [inp, outp, tris] = process.argv.slice(2);
  const { NodeIO } = await import("@gltf-transform/core");
  const { ALL_EXTENSIONS } = await import("@gltf-transform/extensions");
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(inp);
  const r = await decimateDoc(doc, +tris); delete r.remap; console.log(r);
  await io.write(outp, doc);
}
