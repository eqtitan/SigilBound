// Hero model audit against docs/sigilbound/art/MODEL_STANDARD.md (owner decision 2026-12-01: AAA standard for every
// model, worked from the rarest hero to the most common). Measures the [audit] checks on the committed heroes_hd GLBs:
//   pieces    separate pieces (welded by position); a piece that is not a held prop must touch the body or another piece
//             (gap under 1 cm), else it is FLOATING (rule 1, 3)
//   props     a piece mostly on a hand/forearm bone must be rigid (>= 95% of its weight on one bone) (rule 3)
//   holes     share of open edges on the body piece, every hero (rule 1; flagged above 3%)
//   rig       rig_audit-style thigh L/R ratio for image-to-3D heroes (rule 2; flagged outside 0.33-3)
//   face      face lock present for image-to-3D heroes (rule 2)
//   lod1      LOD1 listed in the prepared index (rule 5; needs `node prepare-models.mjs` first)
// AAA+ targets (section 9) are listed apart as "AAA+ todo" (they do not change the floor's FAIL order):
//   normal    a normal-map source (_HD_normal.jpg; kit heroes have Blender's bake, others: bake-maps.mjs derives one)
//   ao        a baked AO source (_HD_ao.jpg, bake-maps.mjs)
//   lod2      LOD2 listed in the prepared index (index_lod2.txt, step 154); kit heroes can't have one until the kit builder
//             makes larger UV islands (L116), so theirs reads "LOD2 (kit UVs)"
//   face      the face rig's four blend shapes in the GLB (face-rig.mjs), or a { "none": why } entry in face_rig.json
// Output: one line per hero, Legendary first, then Epic, Rare, Common; within a rarity the most failures first.
// Usage: node model_audit.mjs [--skip id,id,...] [--json OUT]   (skip = heroes an open PR is changing)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { flatShare, SOUP_SHARE } from "./weld-hd.mjs";
import { loadAlbedo } from "./solid_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const DIR = path.join(HERE, "heroes_hd");
const GAP_MAX = 0.01, PROP_RIGID = 0.95, HOLES_MAX = 0.03, MIN_PIECE = 20;

const argv = process.argv.slice(2);
const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const skip = new Set((opt("--skip") || "").split(",").filter(Boolean));

// rarity per hero from GameData.cs
const gd = fs.readFileSync(path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "GameData.cs"), "utf8");
const rarity = {};
for (const m of gd.matchAll(/Id = "([a-z]+)", Name = "[^"]*", Rarity = Rarity\.(\w+)/g)) rarity[m[1]] = m[2];
for (const m of gd.matchAll(/\bH\("([a-z]+)", "[^"]*", Rarity\.(\w+)/g)) rarity[m[1]] = m[2];   // the compact H(...) form
const ORDER = { Legendary: 0, Epic: 1, Rare: 2, Common: 3 };
const faceRig = JSON.parse(fs.readFileSync(path.join(HERE, "face_rig.json"), "utf8"));
const faceLock = new Set(Object.keys(JSON.parse(fs.readFileSync(path.join(HERE, "..", "blenderforge", "face_lock.json"), "utf8"))));
const lodFile = path.join(HERE, "..", "..", "Assets", "StreamingAssets", "Models", "heroes_hd", "index_lod1.txt");
const lod2File = lodFile.replace("index_lod1.txt", "index_lod2.txt");
const readSet = (f) => fs.existsSync(f) ? new Set(fs.readFileSync(f, "utf8").split(/\r?\n/).map((x) => x.trim()).filter(Boolean)) : null;
const lod2 = readSet(lod2File);
const lod1 = fs.existsSync(lodFile) ? new Set(fs.readFileSync(lodFile, "utf8").split(/\r?\n/).map((s) => s.trim()).filter(Boolean)) : null;

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const rows = [];
for (const f of fs.readdirSync(DIR).filter((n) => /^SB_Hero_[a-z]+_HD\.glb$/.test(n)).sort()) {
  const id = f.slice(8, -7);
  if (id === "titan" || !rarity[id]) continue;
  const doc = await io.read(path.join(DIR, f));
  const root = doc.getRoot();
  const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const skin = root.listSkins()[0];
  const jn = skin ? skin.listJoints().map((n) => n.getName()) : [];
  const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
  const idx = prim.getIndices().getArray();
  const nv = P.getCount(), el = [0, 0, 0], ej = [0, 0, 0, 0], ew = [0, 0, 0, 0];
  const pos = new Float32Array(nv * 3);
  for (let i = 0; i < nv; i++) { P.getElement(i, el); pos.set(el, i * 3); }
  // dominant bone per vertex
  const dom = new Int32Array(nv), domW = new Float32Array(nv);
  for (let i = 0; i < nv; i++) { if (!J) break; J.getElement(i, ej); W.getElement(i, ew); let k = 0; for (let q = 1; q < 4; q++) if (ew[q] > ew[k]) k = q; dom[i] = ej[k]; domW[i] = ew[k] / Math.max(1e-9, ew[0] + ew[1] + ew[2] + ew[3]); }
  // weld by position, then components over faces
  const km = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) { const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, i); rep[i] = km.get(k); }
  const par = Int32Array.from({ length: nv }, (_, i) => i);
  const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]), b = find(rep[idx[t + 1]]), c = find(rep[idx[t + 2]]); par[b] = a; par[find(c)] = a; }
  const comp = new Map();
  for (let i = 0; i < nv; i++) { if (rep[i] !== i) continue; const r = find(i); if (!comp.has(r)) comp.set(r, []); comp.get(r).push(i); }
  const pieces = [...comp.values()].filter((v) => v.length >= MIN_PIECE).sort((a, b) => b.length - a.length);
  const body = pieces[0] || [];
  const bodyRoot = body.length ? find(body[0]) : -1;
  // open edges on the body piece
  const edges = new Map();
  for (let t = 0; t < idx.length; t += 3) {
    const v = [rep[idx[t]], rep[idx[t + 1]], rep[idx[t + 2]]];
    if (find(v[0]) !== bodyRoot) continue;
    for (const [a, b] of [[v[0], v[1]], [v[1], v[2]], [v[2], v[0]]]) { const k = a < b ? a + "_" + b : b + "_" + a; edges.set(k, (edges.get(k) || 0) + 1); }
  }
  let open = 0; for (const c of edges.values()) if (c === 1) open++;
  const holes = edges.size ? open / edges.size : 0;
  // grid of every piece's vertices (kit heroes are built from overlapping pieces: a belt sits on a tunic, not the body)
  const G = 0.02, grid = new Map(), pieceOf = new Int32Array(nv).fill(-1);
  pieces.forEach((p, pi) => { for (const i of p) { pieceOf[i] = pi; const k = `${Math.floor(pos[i * 3] / G)},${Math.floor(pos[i * 3 + 1] / G)},${Math.floor(pos[i * 3 + 2] / G)}`; if (!grid.has(k)) grid.set(k, []); grid.get(k).push(i); } });
  const gapOf = (vs, self) => {
    let best = 1e9;
    for (const i of vs) {
      const x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2], gx = Math.floor(x / G), gy = Math.floor(y / G), gz = Math.floor(z / G);
      for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) for (let dz = -1; dz <= 1; dz++) {
        for (const j of grid.get(`${gx + dx},${gy + dy},${gz + dz}`) || []) { if (pieceOf[j] === self) continue; const d = Math.hypot(pos[j * 3] - x, pos[j * 3 + 1] - y, pos[j * 3 + 2] - z); if (d < best) best = d; }
      }
      if (best <= GAP_MAX) return best;
    }
    return best;   // 1e9 = no body vertex within 2 cells (4 cm)
  };
  const fails = [], notes = [];
  let floating = 0, blendedProps = 0;
  // flipped vertex normals (L270): a corner whose normal is more than 100 degrees from its triangle's facing is lit from
  // behind in the game (black patch) and invisible in the face-shaded offline renders. A warning for now (owner/lead
  // 2026-12-11) until the roster queue is worked; normal_fix.py --check lists where, --fix turns them.
  const Nrm = prim.getAttribute("NORMAL");
  if (Nrm) {
    let flipped = 0; const a = [0, 0, 0], b = [0, 0, 0], c = [0, 0, 0], nn = [0, 0, 0];
    for (let t = 0; t < idx.length; t += 3) {
      P.getElement(idx[t], a); P.getElement(idx[t + 1], b); P.getElement(idx[t + 2], c);
      const e1 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], e2 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
      const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], nl = Math.hypot(...n);
      if (nl < 1e-14) continue;
      for (let k = 0; k < 3; k++) { Nrm.getElement(idx[t + k], nn); const vl = Math.hypot(...nn) || 1; if ((n[0] * nn[0] + n[1] * nn[1] + n[2] * nn[2]) / (nl * vl) < -0.17) flipped++; }
    }
    if (flipped) notes.push(`WARN flipped normals ${flipped} corners`);
  }
  // black-only triangles (L269): every sample of the triangle's UV footprint is pure black in the albedo, so a pose that
  // turns it to the camera draws a black shard (Obrecht's shoulder). Warning only: eyes, pupils, hair and boots are black by
  // design. black_fill.py --check lists where (and how many sit on a painted surface); --fix fills them from neighbours.
  const alb = loadAlbedo(id, DIR), UVa = prim.getAttribute("TEXCOORD_0");
  if (alb && UVa) {
    let black = 0; const ua = [0, 0], ub = [0, 0], uc = [0, 0];
    const lumAt = (u, v) => { const x = Math.min(alb.w - 1, Math.max(0, Math.floor((u - Math.floor(u)) * alb.w))), y = Math.min(alb.h - 1, Math.max(0, Math.floor((v - Math.floor(v)) * alb.h))); const q = (y * alb.w + x) * 4; return Math.max(alb.d[q], alb.d[q + 1], alb.d[q + 2]); };
    for (let t = 0; t < idx.length; t += 3) {
      UVa.getElement(idx[t], ua); UVa.getElement(idx[t + 1], ub); UVa.getElement(idx[t + 2], uc);
      const pts = [ua, ub, uc, [(ua[0] + ub[0]) / 2, (ua[1] + ub[1]) / 2], [(ub[0] + uc[0]) / 2, (ub[1] + uc[1]) / 2], [(ua[0] + uc[0]) / 2, (ua[1] + uc[1]) / 2], [(ua[0] + ub[0] + uc[0]) / 3, (ua[1] + ub[1] + uc[1]) / 3]];
      if (pts.every((p) => lumAt(p[0], p[1]) < 10)) black++;
    }
    if (black) notes.push(`WARN black-only triangles ${black}`);
  }
  for (const [pi, p] of pieces.entries()) {
    if (pi === 0) continue;
    const cnt = {}; let rigid = 0;
    for (const i of p) { const b = jn[dom[i]] || "?"; cnt[b] = (cnt[b] || 0) + 1; if (domW[i] >= 0.999) rigid++; }
    const top = Object.entries(cnt).sort((a, b) => b[1] - a[1])[0];
    const isProp = /^(hand|lowerarm)_|^(index|middle|ring|pinky|thumb)_/.test(top[0]) && top[1] >= 0.6 * p.length;
    if (isProp) { const oneBone = top[1] / p.length; if (oneBone < PROP_RIGID) { blendedProps++; } continue; }
    if (gapOf(p, pi) > GAP_MAX) floating++;
  }
  if (floating) fails.push(`floating pieces ${floating}`);
  if (blendedProps) fails.push(`blended props ${blendedProps}`);
  const soup = flatShare(prim) >= SOUP_SHARE;
  // holes: every body must be closed, kit and image-to-3D alike (owner 2026-12-01: "All bodies not just image to 3d")
  if (holes > HOLES_MAX) fails.push(`holes ${(holes * 100).toFixed(1)}%`);
  if (soup) {
    notes.push("image-to-3D (welded at build)");
    if (!faceLock.has(id)) fails.push("no face lock");
    const thigh = (s) => { let n = 0; for (let i = 0; i < nv; i++) if (jn[dom[i]] === "thigh_" + s) n++; return n; };
    const l = thigh("l"), r = thigh("r"); const ratio = r ? l / r : 99;
    if (ratio < 0.33 || ratio > 3) fails.push(`thigh L/R ${ratio.toFixed(2)}`);
  }
  if (lod1 && !lod1.has(id)) fails.push("no LOD1");
  const has = (map) => ["jpg", "png"].some((e) => fs.existsSync(path.join(DIR, `SB_Hero_${id}_HD_${map}.${e}`)));
  const aaa = [];
  if (!has("normal")) aaa.push("normal map");
  if (!has("ao")) aaa.push("AO");
  if (lod2 && !lod2.has(id)) aaa.push(soup ? "LOD2" : "LOD2 (kit UVs)");
  const shapes = root.listMeshes().some((m) => ["Blink", "JawOpen", "Smile", "Frown"].every((t) => ((m.getExtras() || {}).targetNames || []).includes(t)));
  if (faceRig[id] && faceRig[id].none) notes.push("no face rig: " + faceRig[id].none);
  else if (!shapes) aaa.push("face rig");
  rows.push({ id, rarity: rarity[id], skipped: skip.has(id), fails, notes, aaa, pieces: pieces.length, holes: +(holes * 100).toFixed(1) });
}
rows.sort((a, b) => ORDER[a.rarity] - ORDER[b.rarity] || b.fails.length - a.fails.length || a.id.localeCompare(b.id));
for (const r of rows) console.log(`${r.rarity.padEnd(9)} ${r.id.padEnd(11)} ${r.skipped ? "SKIP (open PR)" : r.fails.length ? "FAIL " + r.fails.join(", ") : "ok"}${r.notes.length ? "  [" + r.notes.join("; ") + "]" : ""}${r.aaa.length ? "  AAA+ todo: " + r.aaa.join(", ") : ""}`);
const byR = {}; for (const r of rows) { const k = r.rarity; byR[k] = byR[k] || { heroes: 0, fail: 0 }; byR[k].heroes++; if (r.fails.length && !r.skipped) byR[k].fail++; }
console.log("SUMMARY " + Object.entries(byR).map(([k, v]) => `${k} ${v.fail}/${v.heroes} failing`).join(" · ") + ` · AAA+ todo on ${rows.filter((r) => r.aaa.length).length}/${rows.length}` + (lod1 ? "" : " · (LOD1 not checked: run prepare-models first)"));
if (opt("--json")) fs.writeFileSync(opt("--json"), JSON.stringify(rows, null, 1));
