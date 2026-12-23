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
import { bodyPrim } from "./glass-parts.mjs";

// Relative to the mesh's size; stepped up until the target is reached. A hero that can't reach it by 0.02 under the locks
// below is skipped (left whole), never forced (batch 1 review: a trim must not tear, L282).
const ERRORS = [0.005, 0.01, 0.02];
// Small or thin loose pieces (straps, beads, rings, studs, spars) are locked whole: under SMALL_VERTS welded vertices, or
// smaller than SMALL_EXTENT of the hero's size. Open borders are locked too (meshopt LockBorder): a sleeve or hem keeps
// its exact outline, so the tear detector's "holes" (open edge length) cannot change.
const SMALL_VERTS = 150, SMALL_EXTENT = 0.04;

// Layered shells (rarity_bands.json "layers", owner trim sheets 2026-12-05, L284): image-to-3D heroes are built from separate
// pieces stacked a few millimetres apart (a hair cap over the scalp, a head band, a tunic back over the body). A trim moves
// a surface by about its error, enough for the piece underneath to poke through: the game shows it as a dark hole with no
// open edge and no flipped face, so the tear check and the holes count never move (Quill, Corvan, Grimsby, Ivo, Wynn,
// Merrit). For a hero on that list, every vertex within LAYER_D of the hero's height of a different piece is locked, and
// the trim stays at the gentlest error, so a locked hero is trimmed less rather than pushed harder elsewhere.
const LAYER_D = 0.012, LAYER_ERRORS = [0.005];

// Returns the counts and remap (old vertex -> new, -1 dropped). opts.layers: see LAYER_D.
export async function decimateDoc(doc, targetTris, opts = {}) {
  await MeshoptSimplifier.ready;
  const prim = bodyPrim(doc);   // the body; glass parts (SB_Glass, glass-parts.mjs) are not trimmed
  if (!prim) return { why: "not one body mesh with one primitive" };
  const pos = prim.getAttribute("POSITION"), ind = prim.getIndices();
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
  const small = lockSmallPieces(p, idx, nv, lock);
  const layered = opts.layers ? lockCloseLayers(p, idx, nv, lock) : 0;
  locked = lock.reduce((a, b) => a + b, 0);
  let out = null, used = 0;
  for (const err of opts.layers ? LAYER_ERRORS : ERRORS) {
    used = err;
    [out] = MeshoptSimplifier.simplifyWithAttributes(idx, p, 3, attr, 3, nrm ? [0.5, 0.5, 0.5] : [], locked ? lock : null, target, err, ["LockBorder"]);
    if (out.length <= target * 1.01) break;
  }
  if (!out || out.length < 3 || out.length >= idx.length) return { why: "the simplifier removed nothing", before, after: before };
  if (!opts.layers && out.length > target * 1.02) return { why: `skipped: ${out.length / 3} triangles at error ${used} with seams, borders and ${small} small pieces locked`, before, after: before };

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
  return { before, after: out.length / 3, verts: [nv, nw], locked, error: used, remap, ...(opts.layers ? { layered } : {}) };
}

// Locks every vertex that lies within LAYER_D of the hero's height of another piece (pieces = triangles joined through shared
// positions), so stacked shells keep their exact gap. Returns how many vertices it locked.
function lockCloseLayers(p, idx, nv, lock) {
  const id = new Int32Array(nv), key = new Map();
  for (let v = 0; v < nv; v++) { const k = `${p[v * 3]},${p[v * 3 + 1]},${p[v * 3 + 2]}`; let w = key.get(k); if (w === undefined) { w = key.size; key.set(k, w); } id[v] = w; }
  const par = Int32Array.from({ length: key.size }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = find(id[idx[t]]); par[find(id[idx[t + 1]])] = a; par[find(id[idx[t + 2]])] = a; }
  let ylo = Infinity, yhi = -Infinity; for (let v = 0; v < nv; v++) { ylo = Math.min(ylo, p[v * 3 + 1]); yhi = Math.max(yhi, p[v * 3 + 1]); }
  const d = LAYER_D * (yhi - ylo), d2 = d * d, grid = new Map(), ck = (x, y, z) => `${x},${y},${z}`;
  const piece = new Int32Array(idx.length / 3);
  for (let t = 0; t < idx.length / 3; t++) {
    piece[t] = find(id[idx[t * 3]]);
    const l = [Infinity, Infinity, Infinity], h = [-Infinity, -Infinity, -Infinity];
    for (let j = 0; j < 3; j++) for (let k = 0; k < 3; k++) { const x = p[idx[t * 3 + j] * 3 + k]; l[k] = Math.min(l[k], x); h[k] = Math.max(h[k], x); }
    for (let x = Math.floor(l[0] / d); x <= Math.floor(h[0] / d); x++) for (let y = Math.floor(l[1] / d); y <= Math.floor(h[1] / d); y++) for (let z = Math.floor(l[2] / d); z <= Math.floor(h[2] / d); z++) { const k = ck(x, y, z); let a = grid.get(k); if (!a) grid.set(k, a = []); a.push(t); }
  }
  let n = 0;
  for (let v = 0; v < nv; v++) {
    if (lock[v]) continue;
    const me = find(id[v]), q = [p[v * 3], p[v * 3 + 1], p[v * 3 + 2]], cx = Math.floor(q[0] / d), cy = Math.floor(q[1] / d), cz = Math.floor(q[2] / d);
    let near = false;
    for (let x = cx - 1; x <= cx + 1 && !near; x++) for (let y = cy - 1; y <= cy + 1 && !near; y++) for (let z = cz - 1; z <= cz + 1 && !near; z++)
      for (const t of grid.get(ck(x, y, z)) || []) if (piece[t] !== me && ptTri2(q, p, idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]) < d2) { near = true; break; }
    if (near) { lock[v] = 1; n++; }
  }
  return n;
}

// Squared distance from point q to triangle (a, b, c) of positions p (Ericson, Real-Time Collision Detection 5.1.5).
function ptTri2(q, p, ia, ib, ic) {
  const a = [p[ia * 3], p[ia * 3 + 1], p[ia * 3 + 2]], b = [p[ib * 3], p[ib * 3 + 1], p[ib * 3 + 2]], c = [p[ic * 3], p[ic * 3 + 1], p[ic * 3 + 2]];
  const sub = (u, w) => [u[0] - w[0], u[1] - w[1], u[2] - w[2]], dt = (u, w) => u[0] * w[0] + u[1] * w[1] + u[2] * w[2];
  const ab = sub(b, a), ac = sub(c, a), ap = sub(q, a), d1 = dt(ab, ap), d2 = dt(ac, ap), at = (s, t) => [a[0] + ab[0] * s + ac[0] * t, a[1] + ab[1] * s + ac[1] * t, a[2] + ab[2] * s + ac[2] * t];
  let x;
  if (d1 <= 0 && d2 <= 0) x = a;
  else { const bp = sub(q, b), d3 = dt(ab, bp), d4 = dt(ac, bp);
    if (d3 >= 0 && d4 <= d3) x = b;
    else { const vc = d1 * d4 - d3 * d2;
      if (vc <= 0 && d1 >= 0 && d3 <= 0) x = at(d1 / (d1 - d3), 0);
      else { const cp = sub(q, c), d5 = dt(ab, cp), d6 = dt(ac, cp);
        if (d6 >= 0 && d5 <= d6) x = c;
        else { const vb = d5 * d2 - d1 * d6;
          if (vb <= 0 && d2 >= 0 && d6 <= 0) x = at(0, d2 / (d2 - d6));
          else { const va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { const w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); x = [b[0] + w * (c[0] - b[0]), b[1] + w * (c[1] - b[1]), b[2] + w * (c[2] - b[2])]; }
            else { const den = 1 / (va + vb + vc); x = at(vb * den, vc * den); } } } } } }
  const r = sub(q, x); return dt(r, r);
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
  const ou = bands.overUntilRemodel && bands.overUntilRemodel[id]; // a partial trim (owner 2026-12-04, L283)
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
