// Zero rebuilt normals (L357): a vertex whose faces' normals sum to (almost) nothing gets no normal when the game rebuilds
// normals (Mesh.RecalculateNormals in the -renormal shot, and any runtime that does): it shades black or NaN and bloom
// blows the frame white. Two causes: the vertex sits only on zero-area triangles, or it is shared by faces of opposite
// winding (a two-sided sheet on one set of vertices). fixDoc drops the zero-area triangles and gives each opposite-facing
// group of faces its own copy of a cancelling vertex (every attribute copied, so nothing drawn changes).
//   node zero-normals.mjs FILE.glb ...          report
//   node zero-normals.mjs --fix FILE.glb ...    fix in place
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { fileURLToPath } from "node:url";

export const AREA_EPS = 1e-12;   // |cross| below this (m^2 x2) = a zero-area triangle
export const CANCEL = 1e-3;      // |sum of unit face normals| / faces below this = cancelling

function faceData(pos, idx) {
  const nf = idx.length / 3, fn = new Float64Array(nf * 3), zero = new Uint8Array(nf);
  for (let f = 0; f < nf; f++) {
    const a = idx[3 * f] * 3, b = idx[3 * f + 1] * 3, c = idx[3 * f + 2] * 3;
    const ux = pos[b] - pos[a], uy = pos[b + 1] - pos[a + 1], uz = pos[b + 2] - pos[a + 2];
    const vx = pos[c] - pos[a], vy = pos[c + 1] - pos[a + 1], vz = pos[c + 2] - pos[a + 2];
    const x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx, l = Math.hypot(x, y, z);
    if (l < AREA_EPS) zero[f] = 1; else { fn[3 * f] = x / l; fn[3 * f + 1] = y / l; fn[3 * f + 2] = z / l; }
  }
  return { nf, fn, zero };
}

// per vertex: referenced by a live face? summed unit normal, face count
export function scan(pos, idx) {
  const nv = pos.length / 3, { nf, fn, zero } = faceData(pos, idx);
  const s = new Float64Array(nv * 3), cnt = new Uint32Array(nv), live = new Uint32Array(nv);
  for (let f = 0; f < nf; f++) for (let k = 0; k < 3; k++) {
    const v = idx[3 * f + k]; cnt[v]++;
    if (!zero[f]) { live[v]++; s[3 * v] += fn[3 * f]; s[3 * v + 1] += fn[3 * f + 1]; s[3 * v + 2] += fn[3 * f + 2]; }
  }
  let degenerate = 0, cancelling = 0, zeroTris = 0;
  for (let f = 0; f < nf; f++) zeroTris += zero[f];
  for (let v = 0; v < nv; v++) {
    if (!cnt[v]) continue;
    if (!live[v]) { degenerate++; continue; }
    if (Math.hypot(s[3 * v], s[3 * v + 1], s[3 * v + 2]) / live[v] < CANCEL) cancelling++;
  }
  return { degenerate, cancelling, zeroTris, fn, zero, s, live };
}

function fixPrim(prim, drop = true) {
  const pa = prim.getAttribute("POSITION"), ia = prim.getIndices(); if (!pa || !ia) return 0;
  const pos = pa.getArray(), idx0 = ia.getArray();
  const r = scan(pos, idx0); if (drop ? !r.degenerate && !r.cancelling && !r.zeroTris : !r.cancelling) return 0;
  const keep = []; for (let f = 0; f < idx0.length / 3; f++) if (!drop || !r.zero[f]) keep.push(f);
  const idx = []; for (const f of keep) idx.push(idx0[3 * f], idx0[3 * f + 1], idx0[3 * f + 2]);
  // cancelling vertices: faces whose normal points against the vertex's first live face go to a copy
  const nv = pos.length / 3, copyOf = new Map(), extra = [];
  const first = new Int32Array(nv).fill(-1);
  for (let c = 0; c < idx.length; c++) { const v = idx[c]; if (first[v] < 0) first[v] = keep[(c / 3) | 0]; }
  for (let c = 0; c < idx.length; c++) {
    const v = idx[c], f = keep[(c / 3) | 0];
    if (Math.hypot(r.s[3 * v], r.s[3 * v + 1], r.s[3 * v + 2]) / r.live[v] >= CANCEL) continue;
    const g = first[v], d = r.fn[3 * f] * r.fn[3 * g] + r.fn[3 * f + 1] * r.fn[3 * g + 1] + r.fn[3 * f + 2] * r.fn[3 * g + 2];
    if (d >= 0) continue;
    if (!copyOf.has(v)) { copyOf.set(v, nv + extra.length); extra.push(v); }
    idx[c] = copyOf.get(v);
  }
  for (const name of prim.listSemantics()) {
    const a = prim.getAttribute(name), es = a.getElementSize(), src = a.getArray();
    if (!extra.length) continue;
    const out = new src.constructor(src.length + extra.length * es); out.set(src);
    extra.forEach((v, k) => { for (let e = 0; e < es; e++) out[(nv + k) * es + e] = src[v * es + e]; });
    a.setArray(out);
  }
  for (const t of prim.listTargets()) for (const name of t.listSemantics()) {
    const a = t.getAttribute(name), es = a.getElementSize(), src = a.getArray();
    if (!extra.length) continue;
    const out = new src.constructor(src.length + extra.length * es); out.set(src);
    extra.forEach((v, k) => { for (let e = 0; e < es; e++) out[(nv + k) * es + e] = src[v * es + e]; });
    a.setArray(out);
  }
  const big = nv + extra.length > 65535;
  ia.setArray(big || idx0 instanceof Uint32Array ? Uint32Array.from(idx) : Uint16Array.from(idx));
  return { dropped: drop ? r.zeroTris : 0, split: extra.length };
}

// The shipped copy (prepare-models, after a band trim): only the cancelling vertices get their copies; nothing is dropped and a
// mesh without any is left untouched (byte for byte). A trim can fold a small tip into two opposite faces on shared vertices:
// Leofric's right middle fingertip once his locked sheet cape pushed the trim harder (31941 -> 23607 triangles, L372).
export function splitCancelling(doc) {
  let split = 0;
  for (const m of doc.getRoot().listMeshes()) for (const p of m.listPrimitives()) { const r = fixPrim(p, false); if (r) split += r.split; }
  return split;
}

export function fixDoc(doc) {
  let dropped = 0, split = 0;
  for (const m of doc.getRoot().listMeshes()) for (const p of m.listPrimitives()) { const r = fixPrim(p); if (r) { dropped += r.dropped; split += r.split; } }
  return { dropped, split };
}

export function reportDoc(doc) {
  let degenerate = 0, cancelling = 0, zeroTris = 0;
  for (const m of doc.getRoot().listMeshes()) for (const p of m.listPrimitives()) {
    const pa = p.getAttribute("POSITION"), ia = p.getIndices(); if (!pa || !ia) continue;
    const r = scan(pa.getArray(), ia.getArray()); degenerate += r.degenerate; cancelling += r.cancelling; zeroTris += r.zeroTris;
  }
  return { degenerate, cancelling, zeroTris };
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), fix = process.argv.includes("--fix");
  let tot = { heroes: 0, degenerate: 0, cancelling: 0, zeroTris: 0 };
  for (const f of process.argv.slice(2).filter((a) => !a.startsWith("--"))) {
    const doc = await io.read(f), r = reportDoc(doc);
    if (r.degenerate || r.cancelling || r.zeroTris) {
      tot.heroes++; tot.degenerate += r.degenerate; tot.cancelling += r.cancelling; tot.zeroTris += r.zeroTris;
      let msg = `${f.split(/[\\/]/).pop()}: ${r.degenerate} degenerate-only, ${r.cancelling} cancelling vertices, ${r.zeroTris} zero-area triangles`;
      if (fix) { const x = fixDoc(doc); await io.write(f, doc); const a = reportDoc(await io.read(f)); msg += ` -> dropped ${x.dropped}, split ${x.split}; now ${a.degenerate}/${a.cancelling}/${a.zeroTris}`; }
      console.log(msg);
    }
  }
  console.log(JSON.stringify(tot));
}
