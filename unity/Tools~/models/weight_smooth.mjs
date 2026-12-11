// Smooth skin weights in a region of a shipped HD GLB (character TD, 2026-12-04): each selected vertex's weights are
// averaged with its welded mesh neighbours' `iters` times, the mix fading to 0 over `fade` metres inside the box edge.
// For gowns and hems whose weights jump between the pelvis and one thigh from vertex to vertex: the jump stretches
// a strip of the hem into a long point when the thighs turn (Kaelith lying in Death01, run 47271299069). Smoothing
// keeps each vertex's bones (no new bone is brought in from outside the region) and never touches vertices that carry
// any weight of an `exclude` bone (the legs inside a gown: they are their own surface).
// Optional `drop`: bone names whose share is removed first (scaled by the same fade; the vertex's other bones take it),
// for skin bone heat gave to a bone far away (Holt's left back flank on clavicle_l and thigh_l: it stretched into a strip
// up to the raised arm in Sword_Attack, run 47364382958).
// Per hero in weight_smooth.json: [{ "box": {x:[a,b], y:[a,b], z:[a,b]}, "iters": N, "fade": m, "exclude": ["calf", ...], "drop": ["clavicle_l"] }]
// Optional `detach` (gear physics, Vorgrim 2026-12-11): a chain prefix such as "sb_30". Vertices farther than `tube` metres
// from the chain's bind centre line (extended `tip` metres past its last joint; fading in over `band` metres) lose every weight on the chain's bones to the
// spine bone nearest in height (pelvis, spine_01..03), and the smoothing never brings a chain bone back. For a cloak that
// bone heat tied to the tail (Vorgrim's cloak hung on tail_01 and tail_06: it tore into flat boards when the Roll swung
// the tail root and the tail spring moved the tip, run 48857615682).
// (glTF metres: +x = the hero's left, +y up, +z front; `exclude` entries match bone-name prefixes).
// Usage: node weight_smooth.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<HERO>_HD.glb in place)
// Not idempotent: run it once per hero on the committed GLB (a second run smooths further).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const SPEC = JSON.parse(fs.readFileSync(path.join(HERE, "weight_smooth.json"), "utf8"));
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);

async function smooth(hero, inp, out) {
  const ops = SPEC[hero];
  if (!ops) throw new Error(`no weight_smooth.json entry for ${hero}`);
  const doc = await io.read(inp);
  const root = doc.getRoot();
  const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const skin = root.listSkins()[0], jn = skin.listJoints().map((n) => n.getName());
  // joint bind positions in mesh space: the translation of each inverse bind matrix's inverse
  const ibm = skin.getInverseBindMatrices().getArray(), jpos = jn.map((_, j) => bindPos(ibm.subarray(j * 16, j * 16 + 16)));
  const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
  const nv = P.getCount(), pos = new Float32Array(nv * 3), e3 = [0, 0, 0], e4 = [0, 0, 0, 0], f4 = [0, 0, 0, 0];
  for (let i = 0; i < nv; i++) { P.getElement(i, e3); pos.set(e3, i * 3); }
  // weights per vertex as maps; welded representative per position (an image-to-3D soup splits every corner)
  const wt = [];
  for (let i = 0; i < nv; i++) {
    J.getElement(i, e4); W.getElement(i, f4); const m = new Map();
    for (let k = 0; k < 4; k++) if (f4[k] > 0) m.set(e4[k], (m.get(e4[k]) || 0) + f4[k]);
    let s = 0; for (const v of m.values()) s += v; for (const [k, v] of m) m.set(k, v / (s || 1)); wt.push(m);
  }
  const km = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, i); rep[i] = km.get(k); }
  const idx = prim.getIndices().getArray();
  const nb = new Map();
  const link = (a, b) => { if (a === b) return; if (!nb.has(a)) nb.set(a, new Set()); nb.get(a).add(b); };
  for (let t = 0; t < idx.length; t += 3) for (let e = 0; e < 3; e++) { const a = rep[idx[t + e]], b = rep[idx[t + (e + 1) % 3]]; link(a, b); link(b, a); }
  for (const op of ops) {
    const b = op.box || {}, fade = op.fade ?? 0.03, ex = (op.exclude || []).map((s) => s.toLowerCase());
    const exBone = new Set(jn.map((n, i) => (ex.some((p) => n.toLowerCase().startsWith(p)) ? i : -1)).filter((i) => i >= 0));
    const mix = new Map();
    for (let i = 0; i < nv; i++) {
      if (rep[i] !== i) continue;
      let m = 1;
      for (const [a, k] of [[0, "x"], [1, "y"], [2, "z"]]) {
        if (!b[k]) continue; const v = pos[i * 3 + a];
        if (v < b[k][0] || v > b[k][1]) { m = 0; break; }
        m = Math.min(m, Math.min(1, (v - b[k][0]) / fade, (b[k][1] - v) / fade));
      }
      if (m <= 0) continue;
      if ([...wt[i].keys()].some((j) => exBone.has(j))) continue;
      mix.set(i, m);
    }
    const detF = new Map();
    const det = op.detach ? new Set(jn.map((n, j) => (n.startsWith(op.detach + "_") ? j : -1)).filter((j) => j >= 0)) : new Set();
    if (det.size) {
      const ch = [...det].sort((a, c) => +jn[a].split("_").pop() - +jn[c].split("_").pop()).map((j) => jpos[j]);
      const last = ch[ch.length - 1], prev = ch[ch.length - 2], dl = last.map((v, k) => v - prev[k]), ll = Math.hypot(...dl) || 1;
      ch.push(last.map((v, k) => v + dl[k] / ll * (op.tip ?? 0.3)));
      const segd = (p) => { let best = 9; for (let s = 0; s + 1 < ch.length; s++) { const a = ch[s], ab = ch[s + 1].map((v, k) => v - a[k]), ap = p.map((v, k) => v - a[k]); const t = Math.max(0, Math.min(1, ab.reduce((q, v, k) => q + v * ap[k], 0) / (ab.reduce((q, v) => q + v * v, 0) || 1))); best = Math.min(best, Math.hypot(...ap.map((v, k) => v - t * ab[k]))); } return best; };
      const spine = ["pelvis", "spine_01", "spine_02", "spine_03"].map((n) => jn.indexOf(n)).filter((j) => j >= 0);
      let moved = 0;
      for (const i of [...mix.keys()]) {
        const f = Math.min(1, (segd([pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]]) - (op.tube ?? 0.2)) / (op.band ?? 0.1));
        if (f <= 0) { mix.delete(i); continue; }
        let share = 0; for (const j of det) share += (wt[i].get(j) || 0) * f;
        if (share <= 0) { mix.delete(i); continue; }   // only the moved vertices are smoothed
        const to = spine.reduce((b, j) => (Math.abs(jpos[j][1] - pos[i * 3 + 1]) < Math.abs(jpos[b][1] - pos[i * 3 + 1]) ? j : b), spine[0]);
        const r = new Map(); for (const [j, w] of wt[i]) r.set(j, det.has(j) ? w * (1 - f) : w); r.set(to, (r.get(to) || 0) + share); wt[i] = r; detF.set(i, f); moved++;
      }
      console.log(`[weight_smooth] ${hero}: ${moved} vertices off the ${op.detach} chain (tube ${op.tube ?? 0.2} m)`);
    }
    const dropB = new Set((op.drop || []).map((n) => jn.indexOf(n)).filter((i) => i >= 0));
    if (dropB.size) for (const [i, m] of mix) {
      const r = new Map(); for (const [j, w] of wt[i]) r.set(j, dropB.has(j) ? w * (1 - m) : w);
      let s2 = 0; for (const v of r.values()) s2 += v; if (s2 <= 1e-6) continue; for (const [j, w] of r) r.set(j, w / s2); wt[i] = r;
    }
    for (let it = 0; it < (op.iters ?? 10); it++) {
      const next = new Map();
      for (const [i, m] of mix) {
        const acc = new Map(); let n = 1;
        for (const [j, w] of wt[i]) acc.set(j, w);
        for (const q of nb.get(i) || []) { if ([...wt[q].keys()].some((j) => exBone.has(j))) continue; n++; for (const [j, w] of wt[q]) if (!det.has(j) || detF.get(i) < 1) acc.set(j, (acc.get(j) || 0) + w); }
        const r = new Map();
        for (const j of new Set([...acc.keys(), ...wt[i].keys()])) r.set(j, (1 - m) * (wt[i].get(j) || 0) + m * ((acc.get(j) || 0) / n));
        next.set(i, r);
      }
      for (const [i, r] of next) wt[i] = r;
    }
    console.log(`[weight_smooth] ${hero}: ${mix.size} welded vertices smoothed ${op.iters ?? 10}x${op.note ? " (" + op.note + ")" : ""}`);
  }
  for (let i = 0; i < nv; i++) {
    const top = [...wt[rep[i]].entries()].sort((a, c) => c[1] - a[1]).slice(0, 4); const s = top.reduce((a, c) => a + c[1], 0) || 1;
    const jj = [0, 0, 0, 0], ww = [0, 0, 0, 0];
    top.forEach(([j, w], k) => { jj[k] = j; ww[k] = w / s; });
    // the largest weight takes the rounding so they sum to 1 (model pack check)
    let mk = 0; for (let k = 1; k < 4; k++) if (ww[k] > ww[mk]) mk = k; ww[mk] += 1 - ww.reduce((a, c) => a + c, 0);
    J.setElement(i, jj); W.setElement(i, ww);
  }
  await io.write(out, doc);
  console.log(`[weight_smooth] ${hero} -> ${out}`);
}

function bindPos(m) {
  // inverse of a 4x4 column-major matrix, translation only (cofactors of the last column)
  const inv = new Float64Array(16), a = m;
  inv[0] = a[5] * a[10] * a[15] - a[5] * a[11] * a[14] - a[9] * a[6] * a[15] + a[9] * a[7] * a[14] + a[13] * a[6] * a[11] - a[13] * a[7] * a[10];
  inv[4] = -a[4] * a[10] * a[15] + a[4] * a[11] * a[14] + a[8] * a[6] * a[15] - a[8] * a[7] * a[14] - a[12] * a[6] * a[11] + a[12] * a[7] * a[10];
  inv[8] = a[4] * a[9] * a[15] - a[4] * a[11] * a[13] - a[8] * a[5] * a[15] + a[8] * a[7] * a[13] + a[12] * a[5] * a[11] - a[12] * a[7] * a[9];
  inv[12] = -a[4] * a[9] * a[14] + a[4] * a[10] * a[13] + a[8] * a[5] * a[14] - a[8] * a[6] * a[13] - a[12] * a[5] * a[10] + a[12] * a[6] * a[9];
  inv[13] = a[0] * a[9] * a[14] - a[0] * a[10] * a[13] - a[8] * a[1] * a[14] + a[8] * a[2] * a[13] + a[12] * a[1] * a[10] - a[12] * a[2] * a[9];
  inv[14] = -a[0] * a[5] * a[14] + a[0] * a[6] * a[13] + a[4] * a[1] * a[14] - a[4] * a[2] * a[13] - a[12] * a[1] * a[6] + a[12] * a[2] * a[5];
  const det = a[0] * inv[0] + a[1] * inv[4] + a[2] * inv[8] + a[3] * inv[12];
  return [inv[12] / det, inv[13] / det, inv[14] / det];
}

const argv = process.argv.slice(2);
const glb = (h) => path.join(HERE, "heroes_hd", `SB_Hero_${h}_HD.glb`);
if (argv[0]) await smooth(argv[0], argv[1] || glb(argv[0]), argv[2] || argv[1] || glb(argv[0]));
else console.log("usage: node weight_smooth.mjs HERO [IN.glb] [OUT.glb]");
