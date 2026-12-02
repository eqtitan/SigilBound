// Weld + smooth normals for image-to-3D heroes (PLAN step 133, review R10, brain L081/L085).
// The image-to-3D (TRELLIS) heroes are committed as flat-shaded triangle soups: every triangle has its own three
// vertices, each with the face normal. In the game that lights each facet on its own, the element rim turns single
// facets on and off along the silhouette ("blocky Odo"), costs ~4x the vertices and leaves meshopt nothing to
// simplify (no LOD1, L074). prepare-models.mjs runs this on the shipped copy only (the committed GLB stays as it is,
// so face_lock.py, i3d_refit.mjs and the other vertex-index tools keep working on the source):
//   1. detect a soup: at least SOUP_SHARE of the triangles have all three vertex normals equal to the face normal
//      (kit heroes are 8-24%, so they are left alone);
//   2. smooth normals per position: the corners at one position (across UV seams and skin-weight differences) are
//      split into fans of edge-adjacent faces whose normals are within CREASE_DEG of each other, and each fan gets
//      the angle-weighted average of its faces' normals; sharper edges (blades, armour rims, the props a hero holds)
//      stay hard;
//   3. weld: corners whose every attribute is byte-identical (position, UV, joints, weights, any other) and whose new
//      normal is the same become one vertex. Nothing but the normal changes, so the skin, UVs and the Titan's ridge
//      UVs are exactly the source's.
// Usage on its own (report only): node weld-hd.mjs heroes_hd/SB_Hero_odo_HD.glb ...
import { fileURLToPath } from "node:url";

export const CREASE_DEG = 60, SOUP_SHARE = 0.9;

function readNormal(acc) {
  const a = acc.getArray(), n = acc.getCount(), out = new Float32Array(n * 3);
  const t = acc.getComponentType(), norm = acc.getNormalized();
  const div = !norm ? 1 : t === 5120 ? 127 : t === 5122 ? 32767 : t === 5121 ? 255 : t === 5123 ? 65535 : 1;
  for (let i = 0; i < n * 3; i++) out[i] = Math.max(-1, a[i] / div);
  return out;
}

// Share of triangles whose three vertex normals all equal the face normal (cos > 0.999).
export function flatShare(prim) {
  const pos = prim.getAttribute("POSITION"), nrm = prim.getAttribute("NORMAL"), ind = prim.getIndices();
  if (!pos || !nrm || !ind) return 0;
  const p = pos.getArray(), n = readNormal(nrm), idx = ind.getArray();
  let flat = 0, tris = 0;
  for (let t = 0; t < idx.length; t += 3) {
    const f = faceNormal(p, idx[t], idx[t + 1], idx[t + 2]);
    if (!f) continue;
    tris++;
    let ok = true;
    for (let k = 0; k < 3 && ok; k++) {
      const v = idx[t + k], d = f[0] * n[v * 3] + f[1] * n[v * 3 + 1] + f[2] * n[v * 3 + 2];
      const l = Math.hypot(n[v * 3], n[v * 3 + 1], n[v * 3 + 2]);
      ok = l > 0 && d / l > 0.999;
    }
    if (ok) flat++;
  }
  return tris ? flat / tris : 0;
}

function faceNormal(p, a, b, c) {
  const ux = p[b * 3] - p[a * 3], uy = p[b * 3 + 1] - p[a * 3 + 1], uz = p[b * 3 + 2] - p[a * 3 + 2];
  const vx = p[c * 3] - p[a * 3], vy = p[c * 3 + 1] - p[a * 3 + 1], vz = p[c * 3 + 2] - p[a * 3 + 2];
  const x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx, l = Math.hypot(x, y, z);
  return l > 1e-12 ? [x / l, y / l, z / l] : null;
}

function cornerAngle(p, a, b, c) { // angle at a in triangle a b c
  const ux = p[b * 3] - p[a * 3], uy = p[b * 3 + 1] - p[a * 3 + 1], uz = p[b * 3 + 2] - p[a * 3 + 2];
  const vx = p[c * 3] - p[a * 3], vy = p[c * 3 + 1] - p[a * 3 + 1], vz = p[c * 3 + 2] - p[a * 3 + 2];
  const lu = Math.hypot(ux, uy, uz), lv = Math.hypot(vx, vy, vz);
  if (lu < 1e-12 || lv < 1e-12) return 0;
  return Math.acos(Math.max(-1, Math.min(1, (ux * vx + uy * vy + uz * vz) / (lu * lv))));
}

// Welds one primitive in place when it is a soup. Returns a report, or null when it was left alone.
export function weldSmooth(prim, { crease = CREASE_DEG, soupShare = SOUP_SHARE } = {}) {
  if (prim.getMode() !== 4 || prim.getAttribute("TANGENT")) return null;
  const pos = prim.getAttribute("POSITION"), nrm = prim.getAttribute("NORMAL"), ind = prim.getIndices();
  if (!pos || !nrm || !ind || pos.getComponentType() !== 5126) return null;
  const share = flatShare(prim);
  if (share < soupShare) return null;
  const p = pos.getArray(), idx = ind.getArray(), nv = pos.getCount(), nt = idx.length / 3;
  const oldN = readNormal(nrm), cosC = Math.cos(crease * Math.PI / 180);

  // Position groups (exact float match; prepare-models has already snapped positions to the model's grid).
  const posId = new Int32Array(nv), byPos = new Map(); let np = 0;
  for (let v = 0; v < nv; v++) {
    const k = `${p[v * 3]},${p[v * 3 + 1]},${p[v * 3 + 2]}`;
    let id = byPos.get(k); if (id === undefined) { id = np++; byPos.set(k, id); }
    posId[v] = id;
  }
  const fn = new Array(nt);
  for (let t = 0; t < nt; t++) fn[t] = faceNormal(p, idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]);
  // corners of each position group
  const cnt = new Int32Array(np + 1);
  for (let c = 0; c < idx.length; c++) cnt[posId[idx[c]] + 1]++;
  for (let i = 0; i < np; i++) cnt[i + 1] += cnt[i];
  const fill = cnt.slice(0, np), corners = new Int32Array(idx.length);
  for (let c = 0; c < idx.length; c++) corners[fill[posId[idx[c]]]++] = c;

  const newN = new Float32Array(idx.length * 3); // per corner
  const parent = [], find = (x) => { while (parent[x] !== x) x = parent[x] = parent[parent[x]]; return x; };
  for (let g = 0; g < np; g++) {
    const s = cnt[g], e = cnt[g + 1], m = e - s;
    for (let i = 0; i < m; i++) parent[i] = i;
    // fan adjacency: two faces at this position that share another position (an edge) and bend less than the crease
    for (let i = 0; i < m; i++) {
      const ci = corners[s + i], ti = (ci / 3) | 0, fi = fn[ti]; if (!fi) continue;
      const oi1 = posId[idx[ti * 3 + (ci % 3 + 1) % 3]], oi2 = posId[idx[ti * 3 + (ci % 3 + 2) % 3]];
      for (let j = i + 1; j < m; j++) {
        const cj = corners[s + j], tj = (cj / 3) | 0, fj = fn[tj]; if (!fj) continue;
        const oj1 = posId[idx[tj * 3 + (cj % 3 + 1) % 3]], oj2 = posId[idx[tj * 3 + (cj % 3 + 2) % 3]];
        if (oi1 !== oj1 && oi1 !== oj2 && oi2 !== oj1 && oi2 !== oj2) continue;
        if (fi[0] * fj[0] + fi[1] * fj[1] + fi[2] * fj[2] < cosC) continue;
        const a = find(i), b = find(j); if (a !== b) parent[a] = b;
      }
    }
    const sum = new Map();
    for (let i = 0; i < m; i++) {
      const ci = corners[s + i], ti = (ci / 3) | 0, f = fn[ti]; if (!f) continue;
      const k = ci % 3, w = cornerAngle(p, idx[ci], idx[ti * 3 + (k + 1) % 3], idx[ti * 3 + (k + 2) % 3]) || 1e-6;
      const r = find(i), acc = sum.get(r) || [0, 0, 0];
      acc[0] += f[0] * w; acc[1] += f[1] * w; acc[2] += f[2] * w; sum.set(r, acc);
    }
    for (let i = 0; i < m; i++) {
      const ci = corners[s + i], f = fn[(ci / 3) | 0];
      let acc = sum.get(find(i));
      // A fan chained round a cone can average to a normal past the crease from this face (0.1-0.8% of corners):
      // such a corner gets its own average of the faces here within the crease of it instead.
      if (f && acc) {
        const l = Math.hypot(acc[0], acc[1], acc[2]);
        if (l > 1e-12 && (acc[0] * f[0] + acc[1] * f[1] + acc[2] * f[2]) / l < cosC) {
          acc = [0, 0, 0];
          for (let j = 0; j < m; j++) {
            const cj = corners[s + j], tj = (cj / 3) | 0, g = fn[tj]; if (!g || f[0] * g[0] + f[1] * g[1] + f[2] * g[2] < cosC) continue;
            const k = cj % 3, w = cornerAngle(p, idx[cj], idx[tj * 3 + (k + 1) % 3], idx[tj * 3 + (k + 2) % 3]) || 1e-6;
            acc[0] += g[0] * w; acc[1] += g[1] * w; acc[2] += g[2] * w;
          }
        }
      }
      let x, y, z;
      if (acc && Math.hypot(acc[0], acc[1], acc[2]) > 1e-12) { const l = Math.hypot(acc[0], acc[1], acc[2]); x = acc[0] / l; y = acc[1] / l; z = acc[2] / l; }
      else { const v = idx[ci]; x = oldN[v * 3]; y = oldN[v * 3 + 1]; z = oldN[v * 3 + 2]; } // degenerate face: keep its normal
      newN[ci * 3] = x; newN[ci * 3 + 1] = y; newN[ci * 3 + 2] = z;
    }
  }

  // Quantize the new normals the way the source stores them, then weld byte-identical corners.
  const nt0 = nrm.getComponentType(), nNorm = nrm.getNormalized();
  const NArr = nt0 === 5120 ? Int8Array : nt0 === 5122 ? Int16Array : Float32Array;
  const nScale = !nNorm || NArr === Float32Array ? 1 : NArr === Int8Array ? 127 : 32767;
  const qN = new NArr(idx.length * 3);
  for (let i = 0; i < qN.length; i++) qN[i] = nScale === 1 ? newN[i] : Math.round(newN[i] * nScale);
  // Morph targets (face-rig.mjs, step 154) weld with the corner: two corners merge only if their deltas match too.
  const others = [...prim.listSemantics().filter((s) => s !== "NORMAL").map((s) => ({ s, acc: prim.getAttribute(s) })),
    ...prim.listTargets().flatMap((t) => t.listSemantics().map((s) => ({ s: `${t.getName()}:${s}`, acc: t.getAttribute(s) })))];
  const raw = others.map(({ acc }) => { const a = acc.getArray(); return { a, n: acc.getElementSize(), b: Buffer.from(a.buffer, a.byteOffset, a.byteLength), bpe: a.BYTES_PER_ELEMENT }; });
  const qNb = Buffer.from(qN.buffer, qN.byteOffset, qN.byteLength), nB = 3 * qN.BYTES_PER_ELEMENT;
  const newIndex = new Uint32Array(idx.length), srcOf = [], keyMap = new Map();
  for (let c = 0; c < idx.length; c++) {
    const v = idx[c];
    let k = qNb.toString("latin1", c * nB, (c + 1) * nB);
    for (const r of raw) k += r.b.toString("latin1", v * r.n * r.bpe, (v + 1) * r.n * r.bpe);
    let id = keyMap.get(k);
    if (id === undefined) { id = srcOf.length; keyMap.set(k, id); srcOf.push(c); }
    newIndex[c] = id;
  }
  const nw = srcOf.length;
  others.forEach(({ acc }, i) => {
    const { a, n } = raw[i], out = new a.constructor(nw * n);
    for (let w = 0; w < nw; w++) { const v = idx[srcOf[w]]; for (let k = 0; k < n; k++) out[w * n + k] = a[v * n + k]; }
    acc.setArray(out);
  });
  const outN = new NArr(nw * 3);
  for (let w = 0; w < nw; w++) for (let k = 0; k < 3; k++) outN[w * 3 + k] = qN[srcOf[w] * 3 + k];
  nrm.setArray(outN);
  ind.setArray(nw > 65535 ? newIndex : Uint16Array.from(newIndex));
  return { flat: share, before: nv, after: nw, positions: np, tris: nt };
}

// Welds every soup primitive of a document; returns the reports of the welded ones.
export function weldDoc(doc, opts) {
  const out = [];
  for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) {
    const r = weldSmooth(prim, opts); if (r) out.push(r);
  }
  return out;
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const { NodeIO } = await import("@gltf-transform/core");
  const { ALL_EXTENSIONS } = await import("@gltf-transform/extensions");
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  for (const f of process.argv.slice(2)) {
    const doc = await io.read(f), share = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).map((pr) => flatShare(pr));
    const r = weldDoc(doc);
    console.log(f, "flat", share.map((s) => (100 * s).toFixed(0) + "%").join("/"), r.length ? r.map((x) => `${x.before} -> ${x.after} vertices (${x.positions} positions, ${x.tris} tris)`).join("; ") : "left alone");
  }
}
