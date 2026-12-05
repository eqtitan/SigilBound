// P1 Solids fix (docs/sigilbound/art/HERO_PIPELINE.md): close the open boundary loops of a hero's HD GLB so nothing is
// see-through from any angle (solid_check.mjs measures it). Built for image-to-3D heroes, whose generator never made the
// surfaces it could not see (Odo's sides and back under the cape, L087), and for rig tears left open (L064).
// For each open loop (welded by position; a loop that touches itself is split into simple cycles):
//   1. a disk patch of concentric rings from the loop inwards (about one boundary edge length apart) and a centre fan,
//      wound like the faces round it so the outside stays outside;
//   2. faired: the inner vertices solve the discrete bi-Laplacian (Kobbelt's umbrella iteration) with the loop and the
//      mesh's own ring round it held, so the patch continues the curvature of the body instead of a flat drum skin;
//   3. weights: inverse-distance-squared blend of the loop's vertices (top four joints kept), so the patch moves with the
//      skin round it; colour: each corner takes the UV of its nearest loop vertex, and a triangle whose corners would
//      straddle different UV islands takes one flat texel (per-corner UVs across islands smear strips, L064);
//   4. appended as new soup triangles (the shipped copy is welded and smoothed by prepare-models, L085); morph targets get
//      zero deltas, every other attribute is copied from the nearest loop vertex. Vertex order of the old mesh is kept,
//      so face_lock.json, face_rig.json and the physics chains still fit.
// Per-hero table (KEEP) lists openings that are meant to be open (none yet) by centre and radius.
// Usage: node solid_fill.mjs HERO [IN.glb] [OUT.glb] [--dry] [--min CM] [--max CM]
//   default: heroes_hd/SB_Hero_<hero>_HD.glb in place; --dry prints the loops; --min skips loops shorter than CM (0.5)
//   then: node solid_check.mjs HERO --sheet out.png, tear_check.mjs HERO, bake-maps.mjs HERO --force
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadAlbedo, loadAll, renderView } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
import fs from "node:fs";

export const KEEP = {
  // hero: [{ at: [x, y, z], r: metres }]  loops whose centre is inside stay open
};

const SPLIT_RATIO = 0.35, MIN_OVERLAP = 0.5, PATCH_EDGE_MIN = 0.03, PATCH_EDGE_MAX = 0.05;   // patch edge length (m): two-sided patches must fit the 25k triangle budget   // split a loop where a chord is shorter than 0.35 x the loop arc it cuts off
const HERE = path.dirname(fileURLToPath(import.meta.url));

export async function fillHero(hero, src, dst, opts = {}) {
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(src);
  const root = doc.getRoot();
  const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const Pa = prim.getAttribute("POSITION"), nv = Pa.getCount();
  const pos = new Float64Array(nv * 3), el = [0, 0, 0];
  for (let i = 0; i < nv; i++) { Pa.getElement(i, el); pos[i * 3] = el[0]; pos[i * 3 + 1] = el[1]; pos[i * 3 + 2] = el[2]; }
  const idx = prim.getIndices() ? Array.from(prim.getIndices().getArray()) : Array.from({ length: nv }, (_, i) => i);
  const UVa = prim.getAttribute("TEXCOORD_0"), Ja = prim.getAttribute("JOINTS_0"), Wa = prim.getAttribute("WEIGHTS_0");

  // ---- weld by position
  const km = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, i); rep[i] = km.get(k); }
  // ---- undirected edge counts, the corner (original vertex) of each rep on its boundary faces
  const ec = new Map(), nbr = new Map();
  const addN = (a, b) => { (nbr.get(a) || nbr.set(a, new Set()).get(a)).add(b); };
  for (let t = 0; t < idx.length; t += 3) {
    const v = [rep[idx[t]], rep[idx[t + 1]], rep[idx[t + 2]]];
    if (v[0] === v[1] || v[1] === v[2] || v[0] === v[2]) continue;
    for (let e = 0; e < 3; e++) {
      const a = v[e], b = v[(e + 1) % 3], k = a < b ? a * 4194304 + b : b * 4194304 + a;
      const c = ec.get(k); if (c) c.n++; else ec.set(k, { n: 1, a, b, ca: idx[t + e], cb: idx[t + (e + 1) % 3], t });
      addN(a, b); addN(b, a);
    }
  }
  // hole half-edges run opposite to their face (b -> a), so a cap face that uses them is wound like its neighbour
  const out = new Map(), corner = new Map(), cornerFace = new Map();
  for (const e of ec.values()) if (e.n === 1) {
    (out.get(e.b) || out.set(e.b, []).get(e.b)).push(e.a);
    if (!corner.has(e.a)) corner.set(e.a, e.ca); if (!corner.has(e.b)) corner.set(e.b, e.cb);
    if (!cornerFace.has(e.a)) cornerFace.set(e.a, e.t); if (!cornerFace.has(e.b)) cornerFace.set(e.b, e.t);
  }
  // per loop vertex: an outward reference normal (area-weighted normals of the mesh faces round it) and a UV pulled
  // into its face (a corner on a UV island's edge samples the atlas gutter: grey patches on the first Odo pass)
  const refN = new Map();
  for (let t = 0; t < idx.length; t += 3) {
    const r3 = [rep[idx[t]], rep[idx[t + 1]], rep[idx[t + 2]]];
    if (!r3.some((v) => corner.has(v))) continue;
    const a = r3[0] * 3, b = r3[1] * 3, c = r3[2] * 3;
    const e1 = [pos[b] - pos[a], pos[b + 1] - pos[a + 1], pos[b + 2] - pos[a + 2]], e2 = [pos[c] - pos[a], pos[c + 1] - pos[a + 1], pos[c + 2] - pos[a + 2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
    for (const v of r3) if (corner.has(v)) { const o = refN.get(v) || [0, 0, 0]; refN.set(v, [o[0] + n[0], o[1] + n[1], o[2] + n[2]]); }
  }
  const innerUV = new Map();
  for (const [v, c] of corner) {
    const t = cornerFace.get(v), u = [0, 0], cu = [0, 0], tmp = [0, 0];
    for (let q = 0; q < 3; q++) { UVa.getElement(idx[t + q], tmp); cu[0] += tmp[0] / 3; cu[1] += tmp[1] / 3; }
    UVa.getElement(c, u);
    innerUV.set(c, [0.35 * u[0] + 0.65 * cu[0], 0.35 * u[1] + 0.65 * cu[1]]);
  }
  // ---- simple cycles: walk unused half-edges; a vertex met again on the walk closes a cycle
  const cycles = [];
  const used = new Map(); for (const [a, l] of out) used.set(a, l.map(() => false));
  const takeNext = (a) => { const l = out.get(a); if (!l) return -1; const u = used.get(a); for (let q = 0; q < l.length; q++) if (!u[q]) { u[q] = true; return l[q]; } return -1; };
  const hasUnused = (a) => (used.get(a) || []).some((u) => !u);
  for (const s of out.keys()) {
    while (hasUnused(s)) {
      const path0 = [s], at = new Map([[s, 0]]);
      let cur = s;
      for (let guard = 0; guard < 1000000; guard++) {
        const nx = takeNext(cur); if (nx < 0) break;
        if (at.has(nx)) {
          const k = at.get(nx), cyc = path0.slice(k);
          cycles.push(cyc);
          for (const v of cyc) at.delete(v);
          path0.length = k; path0.push(nx); at.set(nx, k);
        } else { at.set(nx, path0.length); path0.push(nx); }
        cur = nx;
      }
    }
  }
  const P = (v) => [pos[v * 3], pos[v * 3 + 1], pos[v * 3 + 2]];
  const dist = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
  const loops = cycles.filter((c) => c.length >= 3).map((c) => {
    let len = 0; const ctr = [0, 0, 0];
    for (let i = 0; i < c.length; i++) { const p = P(c[i]); len += dist(p, P(c[(i + 1) % c.length])); ctr[0] += p[0] / c.length; ctr[1] += p[1] / c.length; ctr[2] += p[2] / c.length; }
    return { c, len, ctr };
  }).sort((a, b) => b.len - a.len);
  const minLen = (opts.min ?? 0.5) / 100, maxLen = opts.max ? opts.max / 100 : Infinity;
  const keep = KEEP[hero] || [];
  const todo = loops.filter((l) => l.len >= minLen && l.len <= maxLen && !keep.some((k) => dist(l.ctr, k.at) < k.r));
  const log = [];
  log.push(`${hero}: ${loops.length} open loops, ${(loops.reduce((s, l) => s + l.len, 0) * 100).toFixed(0)} cm; filling ${todo.length}`);
  for (const l of loops.slice(0, 12)) log.push(`  loop ${(l.len * 100).toFixed(1)} cm, ${l.c.length} verts, centre ${l.ctr.map((x) => x.toFixed(2)).join(",")}${todo.includes(l) ? "" : "  (kept open)"}`);
  if (opts.dry) return { log, loops };

  // ---- build the patches. A vertex is a key: < 0 = mesh rep (-1 - rep), >= 0 = new patch vertex.
  // A long slit (Odo's 25 m gap from the armpits down both sides) is first split by bridges between its closest
  // opposite points until every piece is compact, so no patch spans the body.
  const newPos = [], newTri = [], newLoop = [], triLoop = new Map();
  const posK = (k) => k < 0 ? P(-1 - k) : newPos[k];
  const capVerts = todo.map((l) => ({ l, ids: [] }));
  const mk = (p, li) => { newPos.push(p); newLoop.push(li); capVerts[li].ids.push(newPos.length - 1); return newPos.length - 1; };
  const subLoop = [];
  const fillRings = (keys, li) => {
    const first = newPos.length;
    fillRingsIn(keys, li);
    for (let i = first; i < newPos.length; i++) subLoop[i] = keys;
  };
  const fillRingsIn = (keys, li) => {
    const n = keys.length, bp = keys.map(posK);
    const cum = [0]; for (let i = 0; i < n; i++) cum.push(cum[i] + dist(bp[i], bp[(i + 1) % n]));
    const Lp = cum[n];
    const ctr = [0, 1, 2].map((a) => bp.reduce((s, p) => s + p[a], 0) / n);
    if (n === 3) { const t = [keys[0], keys[1], keys[2]]; newTri.push(t); triLoop.set(t, li); return; }
    const e = Math.min(PATCH_EDGE_MAX, Math.max(PATCH_EDGE_MIN, Lp / n));
    const m = Math.max(0, Math.round(Lp / (2 * Math.PI) / e) - 1);
    const at = (s) => {
      const d = ((s % 1) + 1) % 1 * Lp; let i = 0; while (i < n - 1 && cum[i + 1] < d) i++;
      const f = (d - cum[i]) / Math.max(1e-12, cum[i + 1] - cum[i]), a = bp[i], b = bp[(i + 1) % n];
      return [a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f];
    };
    let prev = keys;
    for (let k = 1; k <= m + 1; k++) {
      const last = k === m + 1, f = k / (m + 1);
      const ring = [];
      if (last) ring.push(mk(ctr, li));
      else { const nk = Math.max(3, Math.round(n * (m + 1 - k) / (m + 1))); for (let q = 0; q < nk; q++) { const p = at(q / nk); ring.push(mk([p[0] + (ctr[0] - p[0]) * f, p[1] + (ctr[1] - p[1]) * f, p[2] + (ctr[2] - p[2]) * f], li)); } }
      if (last) for (let i = 0; i < prev.length; i++) newTri.push([prev[i], prev[(i + 1) % prev.length], ring[0]]);
      else {
        let i = 0, j = 0; const na = prev.length, nb = ring.length;
        while (i < na || j < nb) {
          const sa = (i + 1) / na, sb = (j + 1) / nb;
          if (j >= nb || (i < na && sa <= sb)) { newTri.push([prev[i % na], prev[(i + 1) % na], ring[j % nb]]); i++; }
          else { newTri.push([prev[i % na], ring[(j + 1) % nb], ring[j % nb]]); j++; }
        }
      }
      prev = ring;
    }
  };
  let bridges = 0;
  // skin weights per key: a bridge may only join two loop points that move together (weight overlap >= MIN_OVERLAP),
  // so an armpit slit closes the arm as a tube and the torso side on its own, instead of a web from arm to hip
  const wOf = new Map(), ej0 = [0, 0, 0, 0], ew0 = [0, 0, 0, 0];
  const wKey = (k) => {
    if (wOf.has(k)) return wOf.get(k);
    const v = -1 - k, c = corner.get(v) ?? v; Ja.getElement(c, ej0); Wa.getElement(c, ew0);
    const m = new Map(); for (let q = 0; q < 4; q++) if (ew0[q] > 0) m.set(ej0[q], (m.get(ej0[q]) || 0) + ew0[q]);
    wOf.set(k, m); return m;
  };
  const overlap = (a, b) => { let o = 0; for (const [j, w] of a) o += Math.min(w, b.get(j) || 0); return o; };
  const splitFill = (keys, li, depth) => {
    const n = keys.length;
    if (n <= 6 || depth > 60) return fillRings(keys, li);
    const bp = keys.map(posK);
    const cum = [0]; for (let i = 0; i < n; i++) cum.push(cum[i] + dist(bp[i], bp[(i + 1) % n]));
    const Lp = cum[n], e = Math.min(PATCH_EDGE_MAX, Math.max(PATCH_EDGE_MIN, Lp / n));
    let best = null;
    const ws = keys.map(wKey);
    for (let i = 0; i < n; i++) for (let j = i + 2; j < n; j++) {
      const arc = Math.min(cum[j] - cum[i], Lp - (cum[j] - cum[i]));
      if (arc < 4 * e) continue;
      const d = dist(bp[i], bp[j]), r = d / arc;
      if (r >= SPLIT_RATIO) continue;
      // a bridge across bones counts as if it were 3x longer: same-bone bridges win, a cross-bone one only when needed
      if (overlap(ws[i], ws[j]) < MIN_OVERLAP) continue;
      const rr = r;
      if (best && rr >= best.rr) continue;
      best = { i, j, d, r, rr };
      continue;
      if (r < SPLIT_RATIO && (!best || r < best.r)) best = { i, j, d, r };
    }
    // compact enough (no chord much shorter than its arc): one patch
    if (!best) return fillRings(keys, li);
    const { i, j, d } = best, nb = Math.max(0, Math.round(d / e) - 1);
    const wm = new Map(); for (const [a, b] of [[ws[i], 1], [ws[j], 1]]) for (const [jj, w] of a) wm.set(jj, (wm.get(jj) || 0) + w * 0.5 * b);
    const mid = []; for (let q = 1; q <= nb; q++) { const f = q / (nb + 1); mid.push(mk([bp[i][0] + (bp[j][0] - bp[i][0]) * f, bp[i][1] + (bp[j][1] - bp[i][1]) * f, bp[i][2] + (bp[j][2] - bp[i][2]) * f], li)); wOf.set(mid[mid.length - 1], wm); }
    bridges++;
    const A = keys.slice(i, j + 1).concat(mid.slice().reverse());
    const B = keys.slice(j).concat(keys.slice(0, i + 1), mid);
    splitFill(A, li, depth + 1); splitFill(B, li, depth + 1);
  };
  // never close a gap BETWEEN parts that move apart (independent P1 review of Odo, 2026-12-05: thigh webbed to cape,
  // arm to torso, the crotch in Hit_Kneel): a loop is cut into runs by moving part (each leg, each arm, the core) and
  // each run is closed on itself by a chord from its end back to its start
  const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
  // segments that bend against each other (second Odo review: webs left in the knee crook, under the crotch and
  // between arm and torso when a whole leg or arm was one part)
  const groupOfJoint = (name) => {
    const side = /_l$/.test(name) ? "L" : /_r$/.test(name) ? "R" : "";
    if (/^thigh/.test(name)) return "thigh" + side;
    if (/^(calf|foot|ball|meta)/.test(name)) return "shin" + side;
    if (/^upperarm/.test(name)) return "upperarm" + side;
    if (/^(lowerarm|hand|index|middle|ring|pinky|thumb)/.test(name)) return "forearm" + side;
    if (/^pelvis/.test(name)) return "pelvis";
    return "core";
  };
  const groupOf = (k) => { const g = {}; for (const [j, w] of wKey(k)) { const n = groupOfJoint(jn[j] || ""); g[n] = (g[n] || 0) + w; } return Object.entries(g).sort((a, b) => b[1] - a[1])[0]?.[0] || "core"; };
  let partRuns = 0;
  const closeRun = (run, li) => {
    if (run.length < 3) return;
    const a = posK(run[run.length - 1]), b = posK(run[0]);
    const bpL = run.map(posK); let L = 0; for (let i = 1; i < bpL.length; i++) L += dist(bpL[i - 1], bpL[i]);
    const e = Math.min(PATCH_EDGE_MAX, Math.max(PATCH_EDGE_MIN, L / run.length)), d = dist(a, b), nb = Math.max(0, Math.round(d / e) - 1);
    const mid = [], wm = new Map(); for (const k of [run[0], run[run.length - 1]]) for (const [jj, w] of wKey(k)) wm.set(jj, (wm.get(jj) || 0) + w * 0.5);
    for (let q = 1; q <= nb; q++) { const f = q / (nb + 1); mid.push(mk([a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f], li)); wOf.set(mid[mid.length - 1], wm); }
    partRuns++;
    splitFill(run.concat(mid), li, 0);
  };
  todo.forEach((l, li) => {
    const keys = l.c.map((v) => -1 - v), n = keys.length, g = keys.map(groupOf);
    if (new Set(g).size === 1) return splitFill(keys, li, 0);
    // smooth single-vertex flickers, then rotate so a run starts at index 0
    for (let pass = 0; pass < 2; pass++) for (let i = 0; i < n; i++) { const p = g[(i + n - 1) % n], q = g[(i + 1) % n]; if (p === q && g[i] !== p) g[i] = p; }
    if (new Set(g).size === 1) return splitFill(keys, li, 0);
    let s0 = 0; while (g[s0] === g[(s0 + n - 1) % n]) s0++;
    const runs = []; let cur = [keys[s0]];
    for (let q = 1; q < n; q++) { const i = (s0 + q) % n; if (g[i] === g[(i + n - 1) % n]) cur.push(keys[i]); else { runs.push(cur); cur = [keys[i]]; } }
    runs.push(cur);
    // a run too short to close on its own (under 5 vertices or 6 cm) joins the longer of its neighbours
    const runLen = (r) => { let L = 0; for (let i = 1; i < r.length; i++) L += dist(posK(r[i - 1]), posK(r[i])); return L; };
    for (let changed = true; changed && runs.length > 1;) {
      changed = false;
      for (let i = 0; i < runs.length; i++) {
        if (runs[i].length >= 5 && runLen(runs[i]) >= 0.06) continue;
        const p = (i + runs.length - 1) % runs.length, q = (i + 1) % runs.length;
        if (runs[p].length >= runs[q].length) { runs[p] = runs[p].concat(runs[i]); }
        else { runs[q] = runs[i].concat(runs[q]); }
        runs.splice(i, 1); changed = true; break;
      }
    }
    if (runs.length === 1) return splitFill(runs[0], li, 0);
    for (const r of runs) closeRun(r, li);
  });
  log.push(`  ${partRuns} part-closing runs (loops cut by moving part)`);
  log.push(`  ${bridges} bridges across long slits`);
  // ---- fairing: bi-Laplacian on new vertices; loop vertices and their mesh rings are fixed
  const NN = newPos.length;
  const key = (k) => k;
  const adj = new Map(); const link = (a, b) => { (adj.get(a) || adj.set(a, new Set()).get(a)).add(b); };
  for (const t of newTri) for (let e = 0; e < 3; e++) { const a = key(t[e]), b = key(t[(e + 1) % 3]); link(a, b); link(b, a); }
  for (const k of [...adj.keys()]) if (k < 0) { const v = -1 - k; for (const w of nbr.get(v) || []) link(k, -1 - w); }
  const X = new Map(); const getX = (k) => X.get(k) || (k < 0 ? P(-1 - k) : newPos[k]);
  for (let i = 0; i < NN; i++) X.set(i, newPos[i].slice());
  const U = new Map();
  const umb = (k) => { const nb = adj.get(k); if (!nb || !nb.size) return [0, 0, 0]; const x = getX(k); const s = [0, 0, 0]; for (const w of nb) { const y = getX(w); s[0] += y[0]; s[1] += y[1]; s[2] += y[2]; } return [s[0] / nb.size - x[0], s[1] / nb.size - x[1], s[2] / nb.size - x[2]]; };
  const iters = Math.min(4000, 400 + 4 * NN);
  // first a harmonic pass (fast to converge) as the start, then biharmonic
  for (let it = 0; it < 300; it++) for (let i = 0; i < NN; i++) { const u = umb(i), x = X.get(i); x[0] += u[0]; x[1] += u[1]; x[2] += u[2]; }
  const ring1 = new Set(); for (let i = 0; i < NN; i++) for (const w of adj.get(i) || []) ring1.add(w);
  for (let it = 0; it < iters; it++) {
    for (const k of ring1) U.set(k, umb(k));
    for (let i = 0; i < NN; i++) U.set(i, umb(i));
    for (let i = 0; i < NN; i++) {
      const nb = adj.get(i); const ni = nb.size; let s = [0, 0, 0], inv = 0;
      for (const w of nb) { const uw = U.get(w) || umb(w); s[0] += uw[0]; s[1] += uw[1]; s[2] += uw[2]; inv += 1 / Math.max(1, (adj.get(w) || nb).size); }
      const ui = U.get(i), u2 = [s[0] / ni - ui[0], s[1] / ni - ui[1], s[2] / ni - ui[2]];
      const nu = 1 + inv / ni, x = X.get(i);
      x[0] -= 0.8 * u2[0] / nu; x[1] -= 0.8 * u2[1] / nu; x[2] -= 0.8 * u2[2] / nu;
    }
  }
  for (let i = 0; i < NN; i++) newPos[i] = X.get(i);

  // ---- attributes per new vertex: weights from the loop (inverse distance squared), nearest loop corner for the rest
  const loopOf = Int32Array.from(newLoop);
  const ej = [0, 0, 0, 0], ew = [0, 0, 0, 0];
  const nearestCorner = (p, li) => { let best = 1e9, bc = -1; for (const v of capVerts[li].l.c) { const d = dist(p, P(v)); if (d < best) { best = d; bc = corner.get(v) ?? v; } } return bc; };
  const vJW = new Array(NN), vNear = new Int32Array(NN);
  for (let i = 0; i < NN; i++) {
    // weights from the piece of loop this vertex's patch closes (its own sub-loop after the slit bridges), so a patch
    // on the arm follows the arm; a bridge vertex keeps the mean of its two ends
    const p = newPos[i], li = loopOf[i]; let acc = new Map();
    if (wOf.has(i)) acc = new Map(wOf.get(i));
    else for (const k of subLoop[i] || capVerts[li].l.c.map((v) => -1 - v)) {
      const w0 = 1 / Math.max(1e-6, dist(p, posK(k)) ** 2), wm = k < 0 ? wKey(k) : (wOf.get(k) || new Map());
      for (const [jj, w] of wm) acc.set(jj, (acc.get(jj) || 0) + w0 * w);
    }
    const top = [...acc.entries()].sort((a, b) => b[1] - a[1]).slice(0, 4); const sum = top.reduce((s, x) => s + x[1], 0) || 1;
    vJW[i] = { j: [0, 1, 2, 3].map((q) => top[q] ? top[q][0] : 0), w: [0, 1, 2, 3].map((q) => top[q] ? top[q][1] / sum : 0) };
    vNear[i] = nearestCorner(p, li);
  }
  // ---- outline guard: a patch triangle whose centre lands outside the original outline (enclosed holes count as
  // inside) in the rest pose, the idle or the run, from eight views, would add silhouette where there was open space
  // between parts (webbing: both Odo reviews) - it is not emitted
  const dropTri = new Set();
  if (opts.guard !== false) {
    const h0 = loadAll(src);
    const jm = (world) => h0.joints.map((ji, k) => { const a = world[ji], b = h0.ibm.subarray(k * 16, k * 16 + 16), o = new Float64Array(16);
      for (let i = 0; i < 4; i++) for (let j = 0; j < 4; j++) { let x = 0; for (let q = 0; q < 4; q++) x += a[q * 4 + j] * b[i * 4 + q]; o[i * 4 + j] = x; } return o; });
    const line0 = (fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(" ")[0] === hero) || "").split(" ").slice(1);
    const strike0 = line0.find((c) => /Punch_Cross|Sword_Attack|Spear_Thrust|Punch_Jab|Spell_Simple_Shoot/.test(c));
    const poses = [[null, 0], [line0[0] || "Idle_Loop", 0.3], ["Jog_Fwd_Loop", 0.2], ["Jog_Fwd_Loop", 0.4], ["Jog_Fwd_Loop", 0.7], ["Hit_Kneel", 0.5], ["Death01", 0.45], ...(strike0 ? [[strike0, 0.4]] : [])];
    const cen = newTri.map((t) => t.map((k) => k));
    for (const [clip, u] of poses) {
      let sk; try { sk = skin(h0, clip, u); } catch { continue; }
      const M = jm(sk.world);
      const poseK = (k) => {
        let p, J, W;
        if (k < 0) { const v = -1 - k, c = corner.get(v) ?? v; Ja.getElement(c, ej); Wa.getElement(c, ew); p = P(v); J = ej.slice(); W = ew.slice(); }
        else { p = newPos[k]; J = vJW[k].j; W = vJW[k].w; }
        const o = [0, 0, 0]; for (let q = 0; q < 4; q++) { if (W[q] <= 0) continue; const m = M[J[q]]; o[0] += W[q] * (m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12]); o[1] += W[q] * (m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13]); o[2] += W[q] * (m[2] * p[0] + m[6] * p[1] + m[10] * p[2] + m[14]); }
        return o;
      };
      const pk = new Map(); const getP = (k) => { if (!pk.has(k)) pk.set(k, poseK(k)); return pk.get(k); };
      for (const vw of ["front", "back", "side_l", "side_r", "q_fl", "q_fr", "q_bl", "q_br", "battle_l", "battle_r", "top", "under"]) {
        const r = renderView(h0, sk.pos, null, vw, 256, false, "outline");
        newTri.forEach((t, ti) => {
          if (dropTri.has(ti)) return;
          const a = getP(t[0]), b = getP(t[1]), c = getP(t[2]);
          const mid = (p, q, w) => [p[0] * w + q[0] * (1 - w), p[1] * w + q[1] * (1 - w), p[2] * w + q[2] * (1 - w)];
          const ctr = [(a[0] + b[0] + c[0]) / 3, (a[1] + b[1] + c[1]) / 3, (a[2] + b[2] + c[2]) / 3];
          const ins = (pt) => { const [x, y] = r.project(pt); for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) { const X = Math.floor(x) + dx, Y = Math.floor(y) + dy; if (X >= 0 && Y >= 0 && X < 256 && Y < 256 && r.outline[Y * 256 + X]) return true; } return false; };
          if (![ctr, mid(a, b, 0.5), mid(b, c, 0.5), mid(c, a, 0.5)].every(ins)) dropTri.add(ti);
        });
      }
    }
    log.push(`  outline guard: ${dropTri.size} patch triangles left out (outside the body outline: would web parts together)`);
  }
  // ---- emit soup triangles
  const uvOf = (c) => { if (innerUV.has(c)) return innerUV.get(c); const t = [0, 0]; UVa.getElement(c, t); return t; };
  const nearestRep = (p, li) => { let best = 1e9, bv = -1; for (const v of capVerts[li].l.c) { const d = dist(p, P(v)); if (d < best) { best = d; bv = v; } } return bv; };
  let flipped = 0;
  // colour: the generator paints the rim of what it could not see a pale grey, so a patch takes the texel of the mesh
  // face (two rings or more from any loop) nearest the median colour of the 32 such faces round it - one flat texel
  // per triangle, like the soup round it
  const alb = opts.albedo === false ? null : loadAlbedo(hero);
  let skinUV = null, skinUVRing = null;
  if (alb) {
    const near = new Set(); for (const v of corner.keys()) { near.add(v); for (const w of nbr.get(v) || []) near.add(w); }
    const facesOfRep = new Map();
    const G = 0.03, grid = new Map(), fc = [];
    const tex = (u) => { const x = Math.min(alb.w - 1, Math.max(0, Math.floor((u[0] - Math.floor(u[0])) * alb.w))), y = Math.min(alb.h - 1, Math.max(0, Math.floor((u[1] - Math.floor(u[1])) * alb.h))), q = (y * alb.w + x) * 4; return [alb.d[q], alb.d[q + 1], alb.d[q + 2]]; };
    const tmp = [0, 0];
    for (let t = 0; t < idx.length; t += 3) {
      if (near.has(rep[idx[t]]) || near.has(rep[idx[t + 1]]) || near.has(rep[idx[t + 2]])) continue;
      const c = [0, 0, 0], u = [0, 0];
      for (let q = 0; q < 3; q++) { const v = idx[t + q]; c[0] += pos[v * 3] / 3; c[1] += pos[v * 3 + 1] / 3; c[2] += pos[v * 3 + 2] / 3; UVa.getElement(v, tmp); u[0] += tmp[0] / 3; u[1] += tmp[1] / 3; }
      const k = fc.length; fc.push({ c, u, col: tex(u) });
      for (let q = 0; q < 3; q++) { const r = rep[idx[t + q]]; (facesOfRep.get(r) || facesOfRep.set(r, []).get(r)).push(k); }
      const g = c.map((x) => Math.floor(x / G)).join(","); (grid.get(g) || grid.set(g, []).get(g)).push(k);
    }
    // the faces 2-6 vertex rings out from a patch's own loop (not just the nearest in space, which picked a body
    // texel for a patch on the cloak: second Odo review)
    const ringCache = new Map();
    const ringFaces = (keys) => {
      if (ringCache.has(keys)) return ringCache.get(keys);
      let front = new Set(keys.filter((k) => k < 0).map((k) => -1 - k)); const seenV = new Set(front);
      for (let d = 0; d < 6; d++) { const nx = new Set(); for (const v of front) for (const w of nbr.get(v) || []) if (!seenV.has(w)) { seenV.add(w); nx.add(w); } front = nx; }
      const out = new Set(); for (const v of seenV) for (const k of facesOfRep.get(v) || []) out.add(k);
      const arr = [...out]; ringCache.set(keys, arr); return arr;
    };
    skinUVRing = (p, keys) => {
      let cand = ringFaces(keys); if (cand.length < 4) return skinUV(p);
      cand = cand.slice().sort((a, b) => dist(fc[a].c, p) - dist(fc[b].c, p)).slice(0, 24);
      const med = [0, 1, 2].map((ch) => { const v = cand.map((k) => fc[k].col[ch]).sort((a, b) => a - b); return v[v.length >> 1]; });
      let best = cand[0], bd = 1e9;
      for (const k of cand) { const c = fc[k].col, d = (c[0] - med[0]) ** 2 + (c[1] - med[1]) ** 2 + (c[2] - med[2]) ** 2; if (d < bd) { bd = d; best = k; } }
      return fc[best].u;
    };
    skinUV = (p) => {
      const gx = Math.floor(p[0] / G), gy = Math.floor(p[1] / G), gz = Math.floor(p[2] / G);
      let cand = [];
      for (let r = 1; r <= 4 && cand.length < 32; r++) {
        cand = [];
        for (let dx = -r; dx <= r; dx++) for (let dy = -r; dy <= r; dy++) for (let dz = -r; dz <= r; dz++) for (const k of grid.get(`${gx + dx},${gy + dy},${gz + dz}`) || []) cand.push(k);
      }
      if (!cand.length) return null;
      cand.sort((a, b) => dist(fc[a].c, p) - dist(fc[b].c, p)); cand = cand.slice(0, 32);
      const med = [0, 1, 2].map((ch) => { const v = cand.map((k) => fc[k].col[ch]).sort((a, b) => a - b); return v[v.length >> 1]; });
      let best = cand[0], bd = 1e9;
      for (const k of cand) { const c = fc[k].col, d = (c[0] - med[0]) ** 2 + (c[1] - med[1]) ** 2 + (c[2] - med[2]) ** 2; if (d < bd) { bd = d; best = k; } }
      return fc[best].u;
    };
  }
  const tris = [];   // each: 3 x { p, j, w, uvCorner, copyFrom }
  const toCorner = (k) => {
    if (k < 0) { const v = -1 - k, c = corner.get(v) ?? v; Ja.getElement(c, ej); Wa.getElement(c, ew); return { p: P(v), j: ej.slice(), w: ew.slice(), from: c }; }
    return { p: newPos[k], j: vJW[k].j, w: vJW[k].w, from: vNear[k] };
  };

  for (const cv of capVerts) {
    // triangles of this loop are contiguous in newTri: count them by their new ids' loop
    void cv;
  }
  for (const [ti, t] of newTri.entries()) {
    if (dropTri.has(ti)) continue;
    const nk = t.find((k) => k >= 0); const L = nk !== undefined ? loopOf[nk] : triLoop.get(t) ?? 0;
    const cs = t.map((k) => toCorner(k));
    const uvs = cs.map((c) => uvOf(c.from));
    const spread = Math.max(dist([...uvs[0], 0], [...uvs[1], 0]), dist([...uvs[1], 0], [...uvs[2], 0]), dist([...uvs[0], 0], [...uvs[2], 0]));
    if (alb) {
      const ctr = [0, 1, 2].map((a) => (cs[0].p[a] + cs[1].p[a] + cs[2].p[a]) / 3);
      const sl = t.map((k) => (k >= 0 ? subLoop[k] : null)).find(Boolean);
      const u0 = sl ? skinUVRing(ctr, sl) : skinUV(ctr);
      if (u0) for (let q = 0; q < 3; q++) uvs[q] = u0;
    } else if (spread > 0.02) {
      const ctr = [0, 1, 2].map((a) => (cs[0].p[a] + cs[1].p[a] + cs[2].p[a]) / 3);
      const c0 = nearestCorner(ctr, L), u0 = uvOf(c0);
      for (let q = 0; q < 3; q++) { uvs[q] = u0; cs[q].from = c0; }
    }
    // a patch folded over a strongly curved slit shows its back: turn any triangle facing against the skin round it
    {
      const e1 = [0, 1, 2].map((a) => cs[1].p[a] - cs[0].p[a]), e2 = [0, 1, 2].map((a) => cs[2].p[a] - cs[0].p[a]);
      const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
      const ctr = [0, 1, 2].map((a) => (cs[0].p[a] + cs[1].p[a] + cs[2].p[a]) / 3);
      const rn = refN.get(nearestRep(ctr, L)) || [0, 0, 0];
      const d = n[0] * rn[0] + n[1] * rn[1] + n[2] * rn[2];
      if (d < -0.2 * Math.hypot(...n) * Math.hypot(...rn)) flipped++;
    }
    tris.push(cs.map((c, q) => ({ ...c, uv: uvs[q] })));
    // the reverse copy is added later only where the patch is seen from its back (sheetSides), to keep the budget

  }
  // ---- write: append 3 vertices per triangle to every attribute (and morph target)
  const add = tris.length * 3;
  const flat = tris.flat();
  const fn = (c) => { // face normal of the triangle the corner belongs to
    return c._n;
  };
  for (let t = 0; t < tris.length; t++) {
    const [a, b, c] = tris[t]; const e1 = [b.p[0] - a.p[0], b.p[1] - a.p[1], b.p[2] - a.p[2]], e2 = [c.p[0] - a.p[0], c.p[1] - a.p[1], c.p[2] - a.p[2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]; const nl = Math.hypot(...n) || 1;
    for (const x of tris[t]) x._n = n.map((v) => v / nl);
  }
  for (const sem of prim.listSemantics()) {
    const acc = prim.getAttribute(sem), arr = acc.getArray(), sz = acc.getElementSize();
    const outArr = new arr.constructor(arr.length + add * sz); outArr.set(arr);
    const tmp = new Array(sz).fill(0);
    // normalized integer accessors (Odo: NORMAL int16, TEXCOORD_0 uint16) hold value x max; getElement already decodes
    const mx = !acc.getNormalized() ? 0 : arr instanceof Int8Array ? 127 : arr instanceof Uint8Array ? 255 : arr instanceof Int16Array ? 32767 : arr instanceof Uint16Array ? 65535 : 0;
    const enc = (x) => mx ? Math.round(Math.max(arr instanceof Int8Array || arr instanceof Int16Array ? -1 : 0, Math.min(1, x)) * mx) : x;
    flat.forEach((c, i) => {
      let v;
      if (sem === "POSITION") v = c.p;
      else if (sem === "NORMAL") v = fn(c);
      else if (sem === "TEXCOORD_0") v = c.uv;
      else if (sem === "JOINTS_0") v = c.j;
      else if (sem === "WEIGHTS_0") v = c.w;
      else { acc.getElement(c.from, tmp); v = tmp; }
      for (let q = 0; q < sz; q++) outArr[(nv + i) * sz + q] = enc(v[q]);
    });
    acc.setArray(outArr);
  }
  for (const tgt of prim.listTargets()) for (const sem of tgt.listSemantics()) {
    const acc = tgt.getAttribute(sem), arr = acc.getArray(), sz = acc.getElementSize();
    const outArr = new arr.constructor(arr.length + add * sz); outArr.set(arr); acc.setArray(outArr);
  }
  const newIdx = idx.slice(); for (let i = 0; i < add; i++) newIdx.push(nv + i);
  const IA = prim.getIndices();
  const big = nv + add > 65535;
  const arrI = big ? Uint32Array.from(newIdx) : Uint16Array.from(newIdx);
  if (IA) IA.setArray(arrI); else prim.setIndices(doc.createAccessor().setType("SCALAR").setArray(arrI).setBuffer(root.listBuffers()[0]));
  log.push(`  ${flipped} patch triangles face against the skin round them (shown by the reverse copy)`);
  log.push(`  added ${tris.length} triangles (${NN} patch vertices) in ${todo.length} patches`);
  await io.write(dst, doc);
  if (opts.sheets === true) log.push(...(await sheetSides(hero, dst, nv + add)));
  return { log, loops };
}

// Single-layer parts (a cape, a hood brim, a torn hem) show their back once the holes are shut: any face of the main
// primitive seen from its back (the culled render lands > 2 cm behind it) in the rest pose, the idle or a motion clip,
// from 48 directions, gets a reverse copy - the cape's inner side then shows the cape's own texels. Patch triangles
// that a fold or a slit bridge turns away from the camera get theirs the same way.
export async function sheetSides(hero, file, patchFrom) {
  const h = loadAll(file);
  const restHead = skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6; h.unit = Math.max(0.3, restHead) / 1.6;
  const line = (fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(" ")[0] === hero) || "").split(" ").slice(1);
  const poses = [[null, 0], [line[0] || "Idle_Loop", 0.3], ["Jog_Fwd_Loop", 0.4], ["Hit_Kneel", 0.5], ["Death01", 0.45]];
  const strike = line.find((c) => /Punch_Cross|Sword_Attack|Spear_Thrust|Punch_Jab|Spell_Simple_Shoot/.test(c)); if (strike) poses.push([strike, 0.4]);
  const seen = new Set();
  const mainTris = h.mainTris ?? Infinity;
  for (const [clip, u] of poses) {
    let P; try { P = skin(h, clip, u).pos; } catch { continue; }
    for (const el of [-45, 0, 33, 70]) for (let az = 0; az < 360; az += 30) {
      const r = renderView(h, P, null, [az, el], 200, false, true);
      for (const t of r.seenBack) if (t < mainTris && t * 3 < patchFrom * 1e9) seen.add(t);
    }
  }
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const doc = await io.read(file);
  const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const idxA = prim.getIndices(), idx = Array.from(idxA.getArray()), nv = prim.getAttribute("POSITION").getCount();
  // skip patch triangles (their vertices start at patchFrom) and triangles past the main primitive
  const tris = [...seen].filter((t) => t * 3 + 2 < idx.length).sort((a, b) => a - b);
  if (!tris.length) return ["  sheet sides: none"];
  const corners = tris.flatMap((t) => [idx[t * 3], idx[t * 3 + 2], idx[t * 3 + 1]]);
  for (const sem of prim.listSemantics()) {
    const acc = prim.getAttribute(sem), arr = acc.getArray(), sz = acc.getElementSize();
    const out = new arr.constructor(arr.length + corners.length * sz); out.set(arr);
    corners.forEach((c, i) => { for (let q = 0; q < sz; q++) out[(nv + i) * sz + q] = sem === "NORMAL" ? -arr[c * sz + q] : arr[c * sz + q]; });
    acc.setArray(out);
  }
  for (const tgt of prim.listTargets()) for (const sem of tgt.listSemantics()) {
    const acc = tgt.getAttribute(sem), arr = acc.getArray(), sz = acc.getElementSize();
    const out = new arr.constructor(arr.length + corners.length * sz); out.set(arr);
    corners.forEach((c, i) => { for (let q = 0; q < sz; q++) out[(nv + i) * sz + q] = arr[c * sz + q]; });
    acc.setArray(out);
  }
  const all = idx.concat(corners.map((_, i) => nv + i));
  idxA.setArray(nv + corners.length > 65535 ? Uint32Array.from(all) : Uint16Array.from(all));
  await io.write(file, doc);
  return [`  sheet sides: ${tris.length} single-layer faces seen from behind got a reverse copy`];
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const argv = process.argv.slice(2);
  const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? +argv[i + 1] : undefined; };
  const vals = new Set(["--min", "--max"].map((k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; }).filter(Boolean));
  const [hero, inArg, outArg] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
  const src = inArg || path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`), dst = outArg || src;
  const r = await fillHero(hero, src, dst, { dry: argv.includes("--dry"), min: opt("--min"), max: opt("--max"), sheets: argv.includes("--sides") });
  console.log(r.log.join("\n"));
}
