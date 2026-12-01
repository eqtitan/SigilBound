// Separate-piece fixes for MODEL_STANDARD rules 1 and 3 (AAA rollout, 2026-12-01), written in place on a committed
// heroes_hd GLB: vertex order, UVs, normals and the skeleton stay as they are, so face_lock.json, i3d_refit selections
// and BodyColliderData keep working. Pieces are found as model_audit.mjs finds them (welded by position, connected by
// faces, 20+ vertices) and picked by vertex count and centre, so a spec survives other tools re-writing the file.
//
//   node piece_fix.mjs HERO [--dry] [--in DIR] [--out DIR]    (spec: piece_fix.json[HERO]; default DIR heroes_hd)
//
// Spec per hero: a list of ops, each { "sel": { "n": vertices, "c": [x, y, z] (glTF model space, m) }, ... }:
//   "rigid": BONE      every vertex of the piece 100% on BONE (held props, bracers, head gear, emblems)
//   "tuck": METRES     move the piece toward the nearest other piece until it overlaps it by METRES (floating pieces;
//                      the join is then hidden by overlap, rule 3). "taper": [yFull, yZero] limits the move to the top
//                      of a hanging piece (a cape's band moves fully above yFull, nothing below yZero, smooth between);
//                      "dir": [x, y, z] moves it that way instead of toward the nearest vertex (by the same distance)
//   "move": [dx, dy, dz]  a plain translation
//   "drop": true       remove the piece's triangles (junk the generator or builder left: never a visible part)
// "why" is a free-text note kept with the op. Every op must match exactly one piece (n exact, centre within 2 cm).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2);
const opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const hero = argv[0], dry = argv.includes("--dry");
const inDir = opt("--in", path.join(HERE, "heroes_hd")), outDir = opt("--out", inDir);
const spec = JSON.parse(fs.readFileSync(path.join(HERE, "piece_fix.json"), "utf8"))[hero];
if (!spec) { console.error(`no piece_fix.json entry for ${hero}`); process.exit(1); }

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const file = `SB_Hero_${hero}_HD.glb`;
const doc = await io.read(path.join(inDir, file));
const root = doc.getRoot();
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
const jn = root.listSkins()[0].listJoints().map((n) => n.getName());
const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
const nv = P.getCount(), pos = new Float32Array(nv * 3), el = [0, 0, 0];
for (let i = 0; i < nv; i++) { P.getElement(i, el); pos.set(el, i * 3); }
let idx = prim.getIndices().getArray();

function pieces() {
  const km = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, i); rep[i] = km.get(k); }
  const par = Int32Array.from({ length: nv }, (_, i) => i);
  const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]), b = find(rep[idx[t + 1]]), c = find(rep[idx[t + 2]]); par[b] = a; par[find(c)] = a; }
  const byRoot = new Map();   // root -> { reps (welded vertices, as the audit counts them), all (every vertex incl. copies) }
  for (let i = 0; i < nv; i++) { const r = find(rep[i]); if (!byRoot.has(r)) byRoot.set(r, { reps: [], all: [] }); const g = byRoot.get(r); g.all.push(i); if (rep[i] === i) g.reps.push(i); }
  return [...byRoot.values()].filter((g) => g.reps.length >= 20);
}
const centre = (vs) => { const c = [0, 0, 0]; for (const i of vs) for (let a = 0; a < 3; a++) c[a] += pos[i * 3 + a]; return c.map((x) => x / vs.length); };

for (const op of spec) {
  const all = pieces();
  const hits = all.filter((g) => g.reps.length === op.sel.n && Math.hypot(...centre(g.reps).map((x, a) => x - op.sel.c[a])) < 0.02);
  if (hits.length !== 1) { console.error(`${hero}: selector ${JSON.stringify(op.sel)} matched ${hits.length} pieces`); process.exit(1); }
  const g = hits[0], mine = new Set(g.all);
  const desc = [];
  if (op.rigid) {
    const b = jn.indexOf(op.rigid); if (b < 0) { console.error(`${hero}: no bone ${op.rigid}`); process.exit(1); }
    for (const i of g.all) { J.setElement(i, [b, 0, 0, 0]); W.setElement(i, [1, 0, 0, 0]); }
    desc.push(`rigid on ${op.rigid}`);
  }
  if (op.tuck !== undefined) {
    // closest pair between this piece and any other vertex not in it
    let best = 1e9, bp = -1, bq = -1;
    const G = 0.04, grid = new Map();
    for (let q = 0; q < nv; q++) { if (mine.has(q)) continue; const k = `${Math.floor(pos[q * 3] / G)},${Math.floor(pos[q * 3 + 1] / G)},${Math.floor(pos[q * 3 + 2] / G)}`; if (!grid.has(k)) grid.set(k, []); grid.get(k).push(q); }
    for (const p of g.reps) { const gx = Math.floor(pos[p * 3] / G), gy = Math.floor(pos[p * 3 + 1] / G), gz = Math.floor(pos[p * 3 + 2] / G);
      for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) for (let dz = -1; dz <= 1; dz++) for (const q of grid.get(`${gx + dx},${gy + dy},${gz + dz}`) || []) {
        const d = Math.hypot(pos[q * 3] - pos[p * 3], pos[q * 3 + 1] - pos[p * 3 + 1], pos[q * 3 + 2] - pos[p * 3 + 2]); if (d < best) { best = d; bp = p; bq = q; } } }
    if (bp < 0) { console.error(`${hero}: nothing within 8 cm of piece ${JSON.stringify(op.sel)}; use "move"`); process.exit(1); }
    const dir = op.dir ? op.dir.map((x) => x / Math.hypot(...op.dir)) : [0, 1, 2].map((a) => (pos[bq * 3 + a] - pos[bp * 3 + a]) / Math.max(best, 1e-9)), amt = best + op.tuck;
    const [yFull, yZero] = op.taper || [-1e9, -1e9];
    for (const i of g.all) {
      const y = pos[i * 3 + 1]; let f = 1;
      if (op.taper) { const t = Math.min(1, Math.max(0, (y - yZero) / (yFull - yZero))); f = t * t * (3 - 2 * t); }
      for (let a = 0; a < 3; a++) pos[i * 3 + a] += dir[a] * amt * f;
    }
    desc.push(`tucked ${(amt * 100).toFixed(1)} cm (gap was ${(best * 100).toFixed(1)} cm) toward [${dir.map((x) => x.toFixed(2))}]${op.taper ? ` tapered ${op.taper}` : ""}`);
  }
  if (op.move) { for (const i of g.all) for (let a = 0; a < 3; a++) pos[i * 3 + a] += op.move[a]; desc.push(`moved [${op.move}]`); }
  if (op.drop) {
    const keep = []; for (let t = 0; t < idx.length; t += 3) if (!mine.has(idx[t])) keep.push(idx[t], idx[t + 1], idx[t + 2]);
    desc.push(`dropped ${(idx.length - keep.length) / 3} triangles`);
    idx = idx instanceof Uint32Array || nv > 65535 ? Uint32Array.from(keep) : Uint16Array.from(keep);
  }
  console.log(`${hero}: piece n=${op.sel.n} c=[${op.sel.c}] ${desc.join(", ")}${op.why ? `  (${op.why})` : ""}`);
}
for (let i = 0; i < nv; i++) P.setElement(i, [pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]]);
prim.getIndices().setArray(idx);
if (!dry) { fs.mkdirSync(outDir, { recursive: true }); await io.write(path.join(outDir, file), doc); console.log(`wrote ${path.join(outDir, file)}`); }
