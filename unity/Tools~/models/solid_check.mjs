// P1 Solids check (docs/sigilbound/art/HERO_PIPELINE.md): is any part of a hero see-through from any angle?
// The hero shader culls back faces (L035), so where the nearest surface along a view ray is a back face the player
// looks through the shell (an open back, a cut-away skull, a hem seen from below) at the scenery or the far inside.
// A pixel counts when the culled render there is empty or lands more than 2 cm behind the true surface.
// This tool poses the hero (its first clip-check clip, the idle, at 30%), renders it from the P1 views with that rule
// and counts those pixels:
//   see%   see-through pixels / silhouette pixels, per view; the hero's score is the WORST view
//   open   open boundary length of the whole mesh in cm at a 1.6 m head height (tear_check's "holes", every primitive)
// Views: front, back, both 3/4 fronts, both 3/4 backs, both battle sides (el 33, az +-70), left and right side, top
// (el 85: skull, hats) and under (el -45: under-arms, hems).
//
//   node solid_check.mjs [HERO|FILE.glb ...|all] [--sheet OUT.png] [--size N] [--rest] [--json OUT] [--views a,b]
//     all           every heroes_hd hero, worst first
//     --sheet       ID render sheet: one cell per view, albedo lit, see-through pixels MAGENTA (one hero per call, or
//                   one row per hero when several are given)
//     --rest        bind pose instead of the idle
//     --pose C:u    pose at clip C, normalized time u (default: first clip-check clip at 0.3)
//     --edges       draw the open boundary edges in yellow on the sheet
// Numbers only find candidates (L008): LOOK at the sheet, and remember a designed opening (a sleeve end on a hand, a
// mouth) can be fine while a 2% patch on the back of the head is not.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const DIR = process.env.SB_HD_DIR || path.join(HERE, "heroes_hd");

export const VIEWS = {
  front: [0, 8], back: [180, 8], q_fl: [35, 10], q_fr: [-35, 10], q_bl: [145, 10], q_br: [-145, 10],
  battle_l: [70, 33], battle_r: [-70, 33], side_l: [90, 0], side_r: [-90, 0], top: [20, 85], under: [30, -45],
};

// every primitive of the skinned mesh merged onto the largest (loadHero reads the largest only)
export function loadAll(file) {
  const h = loadHero(file), j = h.j;
  const meshNode = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined);
  const prims = j.meshes[j.nodes[meshNode].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count);
  const Ps = [h.P], Js = [h.J], Ws = [h.W], Is = [h.I], UVs = [], tex = []; h.mainTris = h.I.length / 3;
  const uv0 = (pr, n) => pr.attributes.TEXCOORD_0 !== undefined ? j.acc(pr.attributes.TEXCOORD_0) : new Float64Array(n * 2);
  UVs.push(uv0(prims[0], h.nv)); tex.push(new Uint8Array(h.nv).fill(1));
  let base = h.nv;
  for (const pr of prims.slice(1)) {
    const P = j.acc(pr.attributes.POSITION), n = P.length / 3;
    if (pr.attributes.JOINTS_0 === undefined) continue;
    Ps.push(P); Js.push(j.acc(pr.attributes.JOINTS_0)); Ws.push(j.acc(pr.attributes.WEIGHTS_0));
    const I = pr.indices !== undefined ? Uint32Array.from(j.acc(pr.indices)) : Uint32Array.from({ length: n }, (_, i) => i);
    Is.push(I.map((x) => x + base)); UVs.push(uv0(pr, n)); tex.push(new Uint8Array(n).fill(0));
    base += n;
  }
  const cat = (arrs, C) => { const out = new C(arrs.reduce((s, a) => s + a.length, 0)); let o = 0; for (const a of arrs) { out.set(a, o); o += a.length; } return out; };
  Object.assign(h, { P: cat(Ps, Float64Array), J: cat(Js, Float64Array), W: cat(Ws, Float64Array), I: cat(Is, Uint32Array), UV: cat(UVs, Float64Array), onTex: cat(tex, Uint8Array), nv: base });
  // vertex-normal mode (L311): the game lights by vertex normals, so a corner whose normal points more than 100 degrees from
  // its triangle's facing is lit from behind and draws near-black. Marked per corner at rest (skinning keeps that angle);
  // renderView darkens those corners the way the game does. SB_FACE_SHADE=1 turns it off (the old face-only shading).
  h.flipC = new Uint8Array(h.I.length);
  if (process.env.SB_FACE_SHADE !== "1" && prims[0].attributes.NORMAL !== undefined) {
    const N = j.acc(prims[0].attributes.NORMAL), I = h.I, P = h.P;
    for (let t = 0; t < h.mainTris * 3; t += 3) {
      const A = I[t], B = I[t + 1], C = I[t + 2];
      const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
      const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]], nl = Math.hypot(...n);
      if (nl < 1e-14) continue;
      for (let c = 0; c < 3; c++) { const v = I[t + c], vl = Math.hypot(N[v * 3], N[v * 3 + 1], N[v * 3 + 2]) || 1;
        if ((n[0] * N[v * 3] + n[1] * N[v * 3 + 1] + n[2] * N[v * 3 + 2]) / (nl * vl) < -0.17) h.flipC[t + c] = 1; }
    }
  }
  return h;
}

export function loadAlbedo(id, dir) {
  // the GLB's own folder first: a re-baked model (P0) has new UVs, and the shipped albedo would look scrambled on it
  const f = path.join(dir && fs.existsSync(path.join(dir, `SB_Hero_${id}_HD_albedo.jpg`)) ? dir : DIR, `SB_Hero_${id}_HD_albedo.jpg`);
  if (!fs.existsSync(f)) { const p = f.replace(".jpg", ".png"); if (!fs.existsSync(p)) return null; const im = PNG.sync.read(fs.readFileSync(p)); return { w: im.width, h: im.height, d: im.data }; }
  const im = jpeg.decode(fs.readFileSync(f), { useTArray: true, maxMemoryUsageInMB: 1024 });
  return { w: im.width, h: im.height, d: im.data };
}

function clipFor(id) {
  const f = path.join(HERE, "clipcheck.txt");
  if (!fs.existsSync(f)) return null;
  const line = fs.readFileSync(f, "utf8").split(/\r?\n/).find((l) => l.split(" ")[0] === id);
  return line ? line.split(" ")[1] : "Idle_Loop";
}

const SEE_DEPTH = 0.02;   // m at a 1.6 m head height
const unitOf = (h) => h.unit || 1;
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const L = (() => { const l = [0.35, 0.8, 0.5], n = Math.hypot(...l); return l.map((x) => x / n); })();

// render one view; returns { sil, see, rgb? }
export function renderView(h, P, alb, view, S, wantRgb, wantIds, fit) {
  const [azd, eld] = VIEWS[view] || view;
  const az = azd * Math.PI / 180, el = eld * Math.PI / 180;
  const fwd = [-Math.sin(az) * Math.cos(el), -Math.sin(el), -Math.cos(az) * Math.cos(el)];
  const right = [Math.cos(az), 0, -Math.sin(az)];
  const up = [fwd[1] * right[2] - fwd[2] * right[1], fwd[2] * right[0] - fwd[0] * right[2], fwd[0] * right[1] - fwd[1] * right[0]].map((x) => -x);
  // fit: bounding sphere of the posed mesh
  let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  for (let v = 0; v < h.nv; v++) for (let c = 0; c < 3; c++) { const x = P[v * 3 + c]; if (x < mn[c]) mn[c] = x; if (x > mx[c]) mx[c] = x; }
  // fit: a given one (solid_sheet frames AFTER exactly like BEFORE) or the posed mesh's bounding sphere
  const ctr = fit ? fit.ctr : [(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2];
  const rad = fit ? fit.rad : Math.hypot(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]) / 2;
  const scl = S / (2.1 * rad);
  const pv = new Float64Array(h.nv * 3);
  for (let v = 0; v < h.nv; v++) {
    const p = [P[v * 3] - ctr[0], P[v * 3 + 1] - ctr[1], P[v * 3 + 2] - ctr[2]];
    pv[v * 3] = S / 2 + dot(p, right) * scl; pv[v * 3 + 1] = S / 2 - dot(p, up) * scl; pv[v * 3 + 2] = dot(p, fwd);
  }
  // two depth buffers: every face (the true outer surface) and front faces only (what the culling shader draws).
  // See-through = the culled render shows nothing there, or something more than SEE_DEPTH behind the true surface
  // (an inside-out thin solid such as a kit brim draws its other layer a few mm lower: not a defect).
  const zb = new Float64Array(S * S).fill(Infinity), zf = new Float64Array(S * S).fill(Infinity), idb = wantIds ? new Int32Array(S * S).fill(-1) : null;
  const col = wantRgb ? new Uint8Array(S * S * 3) : null, rgb = wantRgb ? new Uint8Array(S * S * 3).fill(255) : null;
  const I = h.I;
  for (let t = 0; t < I.length; t += 3) {
    const A = I[t], B = I[t + 1], C = I[t + 2];
    const ax = pv[A * 3], ay = pv[A * 3 + 1], az_ = pv[A * 3 + 2], bx = pv[B * 3], by = pv[B * 3 + 1], bz = pv[B * 3 + 2], cx = pv[C * 3], cy = pv[C * 3 + 1], cz = pv[C * 3 + 2];
    const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]; const nl = Math.hypot(...n);
    if (nl < 1e-14) continue;
    const isBack = dot(n, fwd) > 0;   // glTF counter-clockwise front faces
    const den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy); if (Math.abs(den) < 1e-12) continue;
    const x0 = Math.max(0, Math.floor(Math.min(ax, bx, cx))), x1 = Math.min(S - 1, Math.ceil(Math.max(ax, bx, cx)));
    const y0 = Math.max(0, Math.floor(Math.min(ay, by, cy))), y1 = Math.min(S - 1, Math.ceil(Math.max(ay, by, cy)));
    const shade = wantRgb ? 0.45 + 0.55 * Math.max(0, dot(n, L) / nl) : 0;
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
      const px = x + 0.5, py = y + 0.5;
      const l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den, l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den, l3 = 1 - l1 - l2;
      if (l1 < 0 || l2 < 0 || l3 < 0) continue;
      const z = l1 * az_ + l2 * bz + l3 * cz, o = y * S + x;
      if (z < zb[o]) { zb[o] = z; if (idb) idb[o] = isBack ? t / 3 : -1; }
      if (isBack || z >= zf[o]) continue;
      zf[o] = z;
      if (wantRgb) {
        let r = 190, g = 190, b = 190;
        if (alb && h.onTex[A]) {
          const u = l1 * h.UV[A * 2] + l2 * h.UV[B * 2] + l3 * h.UV[C * 2], v = l1 * h.UV[A * 2 + 1] + l2 * h.UV[B * 2 + 1] + l3 * h.UV[C * 2 + 1];
          const tx = Math.min(alb.w - 1, Math.max(0, Math.floor((u - Math.floor(u)) * alb.w))), ty = Math.min(alb.h - 1, Math.max(0, Math.floor((v - Math.floor(v)) * alb.h)));
          const q = (ty * alb.w + tx) * 4; r = alb.d[q]; g = alb.d[q + 1]; b = alb.d[q + 2];
        }
        const fl = h.flipC ? l1 * h.flipC[t] + l2 * h.flipC[t + 1] + l3 * h.flipC[t + 2] : 0;   // vertex-normal mode: lit from behind
        if (fl > 0) { const k = 1 - 0.85 * fl; r *= k; g *= k; b *= k; }
        col[o * 3] = Math.min(255, r * shade + 20); col[o * 3 + 1] = Math.min(255, g * shade + 20); col[o * 3 + 2] = Math.min(255, b * shade + 20);
      }
    }
  }
  const seeAt = (o) => zb[o] < Infinity && (zf[o] === Infinity || zf[o] - zb[o] > SEE_DEPTH * unitOf(h));
  if (wantRgb) for (let o = 0; o < S * S; o++) {
    if (seeAt(o)) { rgb[o * 3] = 255; rgb[o * 3 + 1] = 0; rgb[o * 3 + 2] = 220; }
    else if (zf[o] < Infinity) { rgb[o * 3] = col[o * 3]; rgb[o * 3 + 1] = col[o * 3 + 1]; rgb[o * 3 + 2] = col[o * 3 + 2]; }
  }
  // open edges overlay (yellow), depth-tested with a small tolerance so an edge behind the body stays hidden
  if (wantRgb && h.openEdges) {
    const tol = 0.02 * scl * 0 + 0.02;
    for (const [a, b] of h.openEdges) {
      const x0 = pv[a * 3], y0 = pv[a * 3 + 1], z0 = pv[a * 3 + 2], x1 = pv[b * 3], y1 = pv[b * 3 + 1], z1 = pv[b * 3 + 2];
      const n = Math.max(1, Math.ceil(Math.hypot(x1 - x0, y1 - y0)));
      for (let k = 0; k <= n; k++) {
        const f = k / n, x = Math.floor(x0 + (x1 - x0) * f), y = Math.floor(y0 + (y1 - y0) * f), z = z0 + (z1 - z0) * f;
        if (x < 0 || y < 0 || x >= S || y >= S) continue;
        const o = y * S + x; if (z > zb[o] + tol) continue;
        rgb[o * 3] = 255; rgb[o * 3 + 1] = 230; rgb[o * 3 + 2] = 0;
      }
    }
  }
  // outline mask with enclosed holes filled (a hole straight through the body is inside the outline, the gap between
  // two legs that opens to the image edge is not) and the projection, for solid_fill's outline guard
  let outline = null;
  if (wantIds === "outline") {
    outline = new Uint8Array(S * S); const st = [];
    for (let i = 0; i < S; i++) for (const o of [i, (S - 1) * S + i, i * S, i * S + S - 1]) if (zb[o] === Infinity && !outline[o]) { outline[o] = 2; st.push(o); }
    while (st.length) { const o = st.pop(), x = o % S, y = (o - x) / S; for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= S || ny >= S) continue; const q = ny * S + nx; if (!outline[q] && zb[q] === Infinity) { outline[q] = 2; st.push(q); } } }
    for (let o = 0; o < S * S; o++) outline[o] = outline[o] === 2 ? 0 : 1;
  }
  const project = (p) => { const d = [p[0] - ctr[0], p[1] - ctr[1], p[2] - ctr[2]]; return [S / 2 + dot(d, right) * scl, S / 2 - dot(d, up) * scl]; };
  let sil = 0, see = 0; const seenBack = wantIds && wantIds !== "outline" ? new Set() : null;
  for (let o = 0; o < S * S; o++) if (zb[o] < Infinity) { sil++; if (seeAt(o)) { see++; if (seenBack && idb[o] >= 0) seenBack.add(idb[o]); } }
  let mask = null; if (wantRgb) { mask = new Uint8Array(S * S); for (let o = 0; o < S * S; o++) mask[o] = zb[o] < Infinity ? 1 : 0; }
  return { sil, see, rgb, S, seenBack, outline, project, mask, fit: { ctr, rad } };
}

export function openCm(h, P, unit, keep) {
  // weld by position, count edges used once
  const km = new Map(), rep = new Int32Array(h.nv);
  for (let v = 0; v < h.nv; v++) { const k = `${Math.round(h.P[v * 3] * 1e4)},${Math.round(h.P[v * 3 + 1] * 1e4)},${Math.round(h.P[v * 3 + 2] * 1e4)}`; if (!km.has(k)) km.set(k, v); rep[v] = km.get(k); }
  const ec = new Map();
  for (let t = 0; t < h.I.length; t += 3) {
    const a = rep[h.I[t]], b = rep[h.I[t + 1]], c = rep[h.I[t + 2]];
    if (a === b || b === c || a === c) continue;
    for (const [x, y] of [[a, b], [b, c], [c, a]]) { const k = x < y ? x * 4194304 + y : y * 4194304 + x; ec.set(k, (ec.get(k) || 0) + 1); }
  }
  let len = 0; if (keep) h.openEdges = [];
  for (const [k, n] of ec) if (n === 1) { if (keep) h.openEdges.push([Math.floor(k / 4194304), k % 4194304]); const a = Math.floor(k / 4194304), b = k % 4194304; len += Math.hypot(h.P[a * 3] - h.P[b * 3], h.P[a * 3 + 1] - h.P[b * 3 + 1], h.P[a * 3 + 2] - h.P[b * 3 + 2]); }
  return len / unit * 100;
}

export function checkSolid(file, opts = {}) {
  const base = path.basename(file, ".glb"), id = (base.match(/^SB_Hero_(.+)_HD$/) || [])[1] || base.split("@")[0];
  const h = loadAll(file);
  const clip = opts.rest ? null : opts.clip || clipFor(id);
  let P;
  try { P = skin(h, clip, opts.u ?? 0.3).pos; } catch { P = skin(h, null, 0).pos; }
  const restHead = skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6;
  const unit = Math.max(0.3, restHead) / 1.6; h.unit = unit;
  const S = opts.size || 256;
  const alb = opts.sheet ? loadAlbedo(id, path.dirname(file)) : null;
  const views = opts.views || Object.keys(VIEWS);
  const open = Math.round(openCm(h, P, unit, !!opts.edges));
  const per = {}, cells = [];
  for (const v of views) {
    const r = renderView(h, P, alb, v, S, !!opts.sheet, false, opts.fits ? opts.fits[v] : null);
    per[v] = r.sil ? +(100 * r.see / r.sil).toFixed(2) : 0;
    if (opts.sheet) cells.push({ v, r });
  }
  const worstView = Object.entries(per).sort((a, b) => b[1] - a[1])[0];
  const mean = +(Object.values(per).reduce((s, x) => s + x, 0) / views.length).toFixed(2);
  return { id, worst: worstView[1], worstView: worstView[0], mean, per, open, cells, S };
}

// one row per hero, one cell per view, label strip burnt in as a coloured bar (green < 0.3%, amber < 1.5%, red above)
export function writeSheet(results, out) {
  const S = results[0].S, cols = results[0].cells.length, bar = 6;
  const img = new PNG({ width: cols * S, height: results.length * (S + bar) });
  img.data.fill(255);
  results.forEach((res, row) => res.cells.forEach(({ v, r }, c) => {
    const ox = c * S, oy = row * (S + bar);
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
      const o = ((oy + y) * img.width + ox + x) * 4, q = (y * S + x) * 3;
      img.data[o] = r.rgb[q]; img.data[o + 1] = r.rgb[q + 1]; img.data[o + 2] = r.rgb[q + 2]; img.data[o + 3] = 255;
    }
    const p = res.per[v], col = p < 0.3 ? [40, 170, 60] : p < 1.5 ? [230, 160, 20] : [220, 30, 30];
    const w = Math.max(2, Math.min(S, Math.round(S * Math.min(1, p / 5))));
    for (let y = 0; y < bar; y++) for (let x = 0; x < S; x++) {
      const o = ((oy + S + y) * img.width + ox + x) * 4, on = x < w;
      img.data[o] = on ? col[0] : 235; img.data[o + 1] = on ? col[1] : 235; img.data[o + 2] = on ? col[2] : 235; img.data[o + 3] = 255;
    }
    // cell border
    for (let x = 0; x < S; x++) { const o = (oy * img.width + ox + x) * 4; img.data[o] = img.data[o + 1] = img.data[o + 2] = 210; }
    for (let y = 0; y < S; y++) { const o = ((oy + y) * img.width + ox) * 4; img.data[o] = img.data[o + 1] = img.data[o + 2] = 210; }
  }));
  fs.writeFileSync(out, PNG.sync.write(img));
}

function main() {
  const argv = process.argv.slice(2);
  const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
  const flagVals = new Set(["--sheet", "--size", "--json", "--views", "--pose"].map(opt).filter(Boolean));
  const names = argv.filter((a) => !a.startsWith("--") && !flagVals.has(a));
  let files;
  if (!names.length || names.includes("all")) files = fs.readdirSync(DIR).filter((n) => /^SB_Hero_[a-z]+_HD\.glb$/.test(n) && n !== "SB_Hero_titan_HD.glb").map((n) => path.join(DIR, n));
  else files = names.map((n) => n.endsWith(".glb") ? n : path.join(DIR, `SB_Hero_${n}_HD.glb`));
  const opts = { sheet: !!opt("--sheet"), size: opt("--size") ? +opt("--size") : (opt("--sheet") ? 320 : 192), rest: argv.includes("--rest"), clip: opt("--pose") ? opt("--pose").split(":")[0] : null, u: opt("--pose") ? +(opt("--pose").split(":")[1] ?? 0.3) : undefined, edges: argv.includes("--edges"), views: opt("--views") ? opt("--views").split(",") : null };
  const res = [];
  for (const f of files) {
    try { res.push(checkSolid(f, opts)); }
    catch (e) { console.error(path.basename(f), "ERROR", e.message); }
  }
  res.sort((a, b) => b.worst - a.worst);
  for (const r of res) console.log(`${r.id.padEnd(12)} worst=${r.worst.toFixed(2).padStart(6)}% (${r.worstView.padEnd(8)}) mean=${r.mean.toFixed(2).padStart(5)}% open=${String(r.open).padStart(5)}cm  ` + Object.entries(r.per).map(([k, v]) => `${k}:${v}`).join(" "));
  if (opt("--json")) fs.writeFileSync(opt("--json"), JSON.stringify(res.map(({ cells, ...r }) => r), null, 1));
  if (opts.sheet && res.length) { writeSheet(res, opt("--sheet")); console.log("wrote", opt("--sheet")); }
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main();
