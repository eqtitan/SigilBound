// Group piece fixes for the model standard (docs/sigilbound/art/MODEL_STANDARD.md rules 1 and 3) on a shipped HD GLB,
// kit and image-to-3D heroes alike. Pieces are found as model_audit.mjs finds them (welded by position, joined by
// faces), every size (an 18-vertex roof moves with its box). Operations per hero come from piece_seat.json.
// piece_fix.mjs (one piece at a time, 20+ vertices: rigid, tuck to the nearest piece, move, drop) is the simpler
// tool; this one is for an assembly that has to turn and then sit along a chosen direction:
//   seat   move the selected pieces along `dir` until they meet the rest of the model, then `overlap` further in
//          (the join is hidden by overlap, rule 3); the distance is measured, not guessed
//          (`ignoreBones`: parts it may overlap, measured past them)
//   move   translate the selected pieces by `by` (metres)
//   turn   rotate the selected pieces by `deg` about `axis` through `pivot` (a point, or "top-front" etc.: the
//          selection box corner named by top|bottom and front|back), normals turned with them
//   swell  scale part of the selected pieces about `centre` by `by`, easing in over `from`..`to` along axis `along` (0 x, 1 y, 2 z):
//          a ladle's bowl without its handle; `by` may be [x,y,z]; `round` {axis, from, to, min} narrows it to `min` towards `to`
//   rigid  give the selected pieces 100% to one bone (`bone`, else each piece's dominant bone)
//   drop   delete the selected pieces' triangles (loose generator specks)
//   adopt  give each selected piece the skin weights of the nearest vertex of a larger piece (`minHost`, default 200):
//          studs weighted to the chest that sit on an arm band then follow the band
// Selection `sel`: `box` {x:[a,b], y:[a,b], z:[a,b]} on each piece's bounding-box centre (glTF metres: +x = the
// hero's left, +y up, +z front), optional `minVerts` / `maxVerts`, optional `bone` (at least 90% of the piece's
// vertices dominated by that bone: a held prop among finger pieces); the largest piece (the body) is never selected.
// Skinning is unchanged by a move (pieces move in bind space with their weights), so every clip carries the fix.
// Usage: node piece_seat.mjs HERO [IN.glb] [OUT.glb]   (default: heroes_hd/SB_Hero_<HERO>_HD.glb in place)
// Run it once per hero on the committed GLB: a "move" is not idempotent ("seat" re-measures, so it is).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const SPEC = JSON.parse(fs.readFileSync(path.join(HERE, "piece_seat.json"), "utf8"));
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);

function pieces(pos, idx, nv) {
  const km = new Map(), rep = new Int32Array(nv);
  for (let i = 0; i < nv; i++) {
    const k = `${Math.round(pos[i * 3] * 1e4)},${Math.round(pos[i * 3 + 1] * 1e4)},${Math.round(pos[i * 3 + 2] * 1e4)}`;
    if (!km.has(k)) km.set(k, i); rep[i] = km.get(k);
  }
  const par = Int32Array.from({ length: nv }, (_, i) => i);
  const find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]), b = find(rep[idx[t + 1]]), c = find(rep[idx[t + 2]]); par[b] = a; par[find(c)] = a; }
  const comp = new Map();
  for (let i = 0; i < nv; i++) { const r = find(rep[i]); if (!comp.has(r)) comp.set(r, []); comp.get(r).push(i); }   // every copy, not only the welded representative
  return [...comp.values()].sort((a, b) => b.length - a.length);
}

function select(ps, pos, sel, domOf) {
  const out = [];
  ps.forEach((p, pi) => {
    if (pi === 0) return;   // the body
    if (sel.minVerts && p.length < sel.minVerts) return;
    if (sel.maxVerts && p.length > sel.maxVerts) return;
    if (sel.bone && p.filter((i) => domOf(i) === sel.bone).length < 0.9 * p.length) return;
    const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
    for (const i of p) for (let a = 0; a < 3; a++) { mn[a] = Math.min(mn[a], pos[i * 3 + a]); mx[a] = Math.max(mx[a], pos[i * 3 + a]); }
    const c = mn.map((v, a) => (v + mx[a]) / 2);
    const b = sel.box || {};
    if (["x", "y", "z"].every((k, a) => !b[k] || (c[a] >= b[k][0] && c[a] <= b[k][1]))) out.push(pi);
  });
  return out;
}

// distance the selection can travel along dir before it meets the rest (closest pair within a 1.5 cm wide column)
function travel(pos, nv, selSet, dir, skip) {
  const L = Math.hypot(...dir), d = dir.map((x) => x / L), R = 0.015;
  const G = 0.03, grid = new Map();
  const key = (x, y, z) => `${Math.floor(x / G)},${Math.floor(y / G)},${Math.floor(z / G)}`;
  for (let i = 0; i < nv; i++) if (!selSet.has(i) && !(skip && skip[i])) { const k = key(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]); if (!grid.has(k)) grid.set(k, []); grid.get(k).push(i); }
  let best = 1e9;
  for (const i of selSet) {
    const px = pos[i * 3], py = pos[i * 3 + 1], pz = pos[i * 3 + 2];
    for (let s = 0; s <= 0.3; s += G * 0.5) {   // march along the ray, checking the cells it passes
      const qx = px + d[0] * s, qy = py + d[1] * s, qz = pz + d[2] * s;
      const gx = Math.floor(qx / G), gy = Math.floor(qy / G), gz = Math.floor(qz / G);
      for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) for (let c = -1; c <= 1; c++) {
        for (const j of grid.get(`${gx + a},${gy + b},${gz + c}`) || []) {
          const vx = pos[j * 3] - px, vy = pos[j * 3 + 1] - py, vz = pos[j * 3 + 2] - pz;
          const along = vx * d[0] + vy * d[1] + vz * d[2];
          if (along < -0.002) continue;
          const lat = Math.hypot(vx - along * d[0], vy - along * d[1], vz - along * d[2]);
          if (lat <= R && along < best) { best = along; travel.pair = [i, j]; }
        }
      }
      if (best < s) break;
    }
  }
  return best;
}

async function fix(hero, inp, out) {
  const ops = SPEC[hero];
  if (!ops) throw new Error(`no piece_seat.json entry for ${hero}`);
  const doc = await io.read(inp);
  const root = doc.getRoot();
  const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0];
  const skin = root.listSkins()[0];
  const jn = skin.listJoints().map((n) => n.getName());
  const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
  const nv = P.getCount(), pos = new Float32Array(nv * 3), el = [0, 0, 0];
  for (let i = 0; i < nv; i++) { P.getElement(i, el); pos.set(el, i * 3); }
  let idx = Array.from(prim.getIndices().getArray());
  const ps = pieces(pos, idx, nv);
  const dropped = new Set(), groups = {};
  for (const op of ops) {
    const domOf = (i) => { const j = [0, 0, 0, 0], w = [0, 0, 0, 0]; J.getElement(i, j); W.getElement(i, w); let b = 0; for (let q = 1; q < 4; q++) if (w[q] > w[b]) b = q; return jn[j[b]]; };
    const chosen = op.sel && op.sel.group ? groups[op.sel.group] : select(ps, pos, op.sel || {}, domOf);
    if (op.as) groups[op.as] = chosen;   // later ops reuse the same pieces (sel: {group}) wherever they have moved to
    const verts = new Set(chosen.flatMap((pi) => ps[pi]));
    if (!chosen.length) { console.log(`[piece_seat] ${hero} ${op.op}: nothing selected (${JSON.stringify(op.sel)})`); continue; }
    if (op.op === "seat" || op.op === "move") {
      let by = op.by;
      if (op.op === "seat") {
        let skip = null;
        if (op.ignoreBones) {   // parts the piece may overlap freely (a hood edge over a pack roof)
          const ig = new Set(op.ignoreBones.map((b) => jn.indexOf(b))), ej = [0, 0, 0, 0], ew = [0, 0, 0, 0];
          skip = new Uint8Array(nv);
          for (let i = 0; i < nv; i++) { J.getElement(i, ej); W.getElement(i, ew); let k = 0; for (let q = 1; q < 4; q++) if (ew[q] > ew[k]) k = q; if (ig.has(ej[k])) skip[i] = 1; }
        }
        const t = travel(pos, nv, verts, op.dir, skip);
        if (t > 0.29) { console.log(`[piece_seat] ${hero} seat: nothing met within 30 cm along ${op.dir}; skipped`); continue; }
        const L = Math.hypot(...op.dir), s = t + (op.overlap ?? 0.004);
        by = op.dir.map((x) => (x / L) * s);
        const [pa, pb] = travel.pair || [0, 0];
        console.log(`[piece_seat]   first contact ${[0, 1, 2].map((a) => pos[pa * 3 + a].toFixed(3))} -> ${[0, 1, 2].map((a) => pos[pb * 3 + a].toFixed(3))}`);
        console.log(`[piece_seat] ${hero} seat ${chosen.length} piece(s), ${verts.size} vertices: gap ${(t * 100).toFixed(1)} cm, moved ${(s * 100).toFixed(1)} cm`);
      } else console.log(`[piece_seat] ${hero} move ${chosen.length} piece(s), ${verts.size} vertices by ${by}`);
      for (const i of verts) for (let a = 0; a < 3; a++) pos[i * 3 + a] += by[a];
    } else if (op.op === "turn") {
      const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
      for (const i of verts) for (let a = 0; a < 3; a++) { mn[a] = Math.min(mn[a], pos[i * 3 + a]); mx[a] = Math.max(mx[a], pos[i * 3 + a]); }
      const pv = Array.isArray(op.pivot) ? op.pivot : [(mn[0] + mx[0]) / 2, /top/.test(op.pivot) ? mx[1] : /bottom/.test(op.pivot) ? mn[1] : (mn[1] + mx[1]) / 2, /front/.test(op.pivot) ? mx[2] : /back/.test(op.pivot) ? mn[2] : (mn[2] + mx[2]) / 2];
      const L = Math.hypot(...op.axis), [ux, uy, uz] = op.axis.map((x) => x / L), th = (op.deg * Math.PI) / 180, c = Math.cos(th), sn = Math.sin(th), t1 = 1 - c;
      const R = [[c + ux * ux * t1, ux * uy * t1 - uz * sn, ux * uz * t1 + uy * sn], [uy * ux * t1 + uz * sn, c + uy * uy * t1, uy * uz * t1 - ux * sn], [uz * ux * t1 - uy * sn, uz * uy * t1 + ux * sn, c + uz * uz * t1]];
      const rot = (v) => [0, 1, 2].map((r) => R[r][0] * v[0] + R[r][1] * v[1] + R[r][2] * v[2]);
      const N = prim.getAttribute("NORMAL"), en = [0, 0, 0];
      for (const i of verts) {
        const d = rot([pos[i * 3] - pv[0], pos[i * 3 + 1] - pv[1], pos[i * 3 + 2] - pv[2]]);
        for (let a = 0; a < 3; a++) pos[i * 3 + a] = pv[a] + d[a];
        if (N) { N.getElement(i, en); N.setElement(i, rot(en)); }
      }
      console.log(`[piece_seat] ${hero} turn ${chosen.length} piece(s) ${op.deg} deg about [${op.axis}] at [${pv.map((v) => v.toFixed(3))}]`);
    } else if (op.op === "swell") {
      let n = 0;
      for (const i of verts) {
        const t = Math.min(1, Math.max(0, (pos[i * 3 + op.along] - op.from) / (op.to - op.from))), e = t * t * (3 - 2 * t), by = [].concat(op.by), q = op.round;
        if (e === 0) continue; n++;
        const d = q ? Math.min(1, Math.max(0, (pos[i * 3 + q.axis] - q.from) / (q.to - q.from))) : 0, narrow = q ? Math.sqrt(1 - d * d * (1 - q.min * q.min)) : 1;
        for (let a = 0; a < 3; a++) {
          if (q && a !== q.axis) pos[i * 3 + a] = q.mid[a] + (pos[i * 3 + a] - q.mid[a]) * (1 + (narrow - 1) * e);
          pos[i * 3 + a] = op.centre[a] + (pos[i * 3 + a] - op.centre[a]) * (1 + ((by[a] ?? by[0]) - 1) * e);
        }
      }
      console.log(`[piece_seat] ${hero} swell ${n} vertices x${op.by}`);
    } else if (op.op === "rigid") {
      const ej = [0, 0, 0, 0], ew = [0, 0, 0, 0];
      for (const pi of chosen) {
        let bone = op.bone != null ? jn.indexOf(op.bone) : -1;
        if (op.bone != null && bone < 0) throw new Error(`${hero}: no bone ${op.bone}`);
        if (bone < 0) {   // the piece's dominant bone by summed weight
          const sum = new Map();
          for (const i of ps[pi]) { J.getElement(i, ej); W.getElement(i, ew); for (let k = 0; k < 4; k++) sum.set(ej[k], (sum.get(ej[k]) || 0) + ew[k]); }
          bone = [...sum.entries()].sort((a, b) => b[1] - a[1])[0][0];
        }
        for (const i of ps[pi]) { J.setElement(i, [bone, 0, 0, 0]); W.setElement(i, [1, 0, 0, 0]); }
        console.log(`[piece_seat] ${hero} rigid piece of ${ps[pi].length} vertices on ${jn[bone]}`);
      }
    } else if (op.op === "adopt") {
      // each selected piece takes the skin weights of the nearest vertex of a larger piece (at least `minHost` vertices,
      // default 200) - studs and rivets weighted to the chest that sit on an arm band follow the band (Bastian, 2026-12-03)
      const minHost = op.minHost || 200, host = new Uint8Array(nv);
      ps.forEach((p) => { if (p.length >= minHost) for (const i of p) host[i] = 1; });
      for (const i of verts) host[i] = 0;
      const ej = [0, 0, 0, 0], ew = [0, 0, 0, 0];
      for (let i = 0; i < nv; i++) if (host[i]) {   // never a spring-chain vertex (a cape top): the stud would swing with the cloth
        J.getElement(i, ej); W.getElement(i, ew);
        if ([0, 1, 2, 3].some((k) => ew[k] > 0 && (jn[ej[k]] || "").startsWith("sb_"))) host[i] = 0;
      }
      for (const pi of chosen) {
        const c = [0, 1, 2].map((a) => ps[pi].reduce((s, i) => s + pos[i * 3 + a], 0) / ps[pi].length);
        let best = 1e9, bi = -1;
        for (let i = 0; i < nv; i++) if (host[i]) { const d = (pos[i * 3] - c[0]) ** 2 + (pos[i * 3 + 1] - c[1]) ** 2 + (pos[i * 3 + 2] - c[2]) ** 2; if (d < best) { best = d; bi = i; } }
        J.getElement(bi, ej); W.getElement(bi, ew);
        for (const i of ps[pi]) { J.setElement(i, ej.slice()); W.setElement(i, ew.slice()); }
        const top = [0, 1, 2, 3].sort((a, b) => ew[b] - ew[a])[0];
        console.log(`[piece_seat] ${hero} adopt piece of ${ps[pi].length} vertices -> weights of the surface ${Math.sqrt(best).toFixed(3)} m away (${jn[ej[top]]} ${ew[top].toFixed(2)})`);
      }
    } else if (op.op === "drop") {
      for (const i of verts) dropped.add(i);
      console.log(`[piece_seat] ${hero} drop ${chosen.length} piece(s), ${verts.size} vertices`);
    } else throw new Error(`${hero}: unknown op ${op.op}`);
  }
  for (let i = 0; i < nv; i++) P.setElement(i, [pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]]);
  if (dropped.size) {   // triangles only; the unused vertices are pruned by compress-hd / prepare-models
    const keep = [];
    for (let t = 0; t < idx.length; t += 3) if (!dropped.has(idx[t]) && !dropped.has(idx[t + 1]) && !dropped.has(idx[t + 2])) keep.push(idx[t], idx[t + 1], idx[t + 2]);
    const I = prim.getIndices(); I.setArray(nv > 65535 ? new Uint32Array(keep) : new Uint16Array(keep));
  }
  await io.write(out, doc);
  console.log(`[piece_seat] ${hero} -> ${out}`);
}

const argv = process.argv.slice(2);
const glb = (h) => path.join(HERE, "heroes_hd", `SB_Hero_${h}_HD.glb`);
if (argv[0]) await fix(argv[0], argv[1] || glb(argv[0]), argv[2] || argv[1] || glb(argv[0]));
else console.log("usage: node piece_seat.mjs HERO [IN.glb] [OUT.glb]");
