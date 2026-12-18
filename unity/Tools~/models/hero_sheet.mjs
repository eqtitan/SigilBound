// Textured frame sheets of a hero GLB, posed exactly as tear_check.mjs poses it (the game's legacy rig path with
// RigExtras' rest fix), for the character-td sweep and the owner's before/after sheets (MODEL_STANDARD rule 8, L008).
// Albedo-textured, lit like a soft studio key + fill, back faces culled (the hero shader culls them), floor ring drawn.
// Spring chains (sb_ bones) stay at rest: their swing is judged in the real build (L004).
//
//   node hero_sheet.mjs OUT.png ROW [ROW ...] [--size N] [--frames F] [--clips a,b,c] [--views front,back]
//     ROW = LABEL=FILE.glb[@ALBEDO.jpg]  (albedo defaults to <file>_albedo.jpg, then the shipped heroes_hd one)
//   Without --clips: the hero's clip-check clips (clipcheck.txt, else tear_check's common list); F frames per clip
//   (default 6). One row per GLB and view; columns are clip frames. Views: front = battle camera (33 deg up, 55 round),
//   back = the same from behind, menu = hero page 3/4 (8 deg up, 20 round), menuback = hero page from behind,
//   side = 90 round, top = 85 deg up (head gear check). "rest" as a clip name draws the bind pose.
import fs from "fs";
import path from "path";
import { fileURLToPath } from "url";
import { PNG } from "pngjs";
import jpeg from "jpeg-js";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : d; };
const S = +opt("--size", 260), F = +opt("--frames", 6);
const views = opt("--views", "front,back").split(",");
const flagVals = new Set(["--size", "--frames", "--clips", "--views"].map((k) => args.indexOf(k)).filter((i) => i >= 0).map((i) => i + 1));
const pos = args.filter((a, i) => !a.startsWith("--") && !flagVals.has(i));
const [out, ...rowsArg] = pos;
const VIEW = { front: [55, 33], back: [-125, 33], menu: [20, 8], menuback: [-160, 8], side: [90, 10], top: [20, 85] };

function clipsFor(id) {
  if (opt("--clips")) return opt("--clips").split(",");
  const f = path.join(HERE, "clipcheck.txt");
  const line = fs.readFileSync(f, "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id);
  return line ? line.trim().split(/\s+/).slice(1) : "Idle_Loop Sword_Idle Walk_Loop Jog_Fwd_Loop Sword_Attack Spell_Simple_Shoot Spell_Simple_Enter Hit_Chest Hit_Kneel Hit_Head Death01 Defeat_Slump Idle_Talking_Loop".split(" ");
}
function readTex(file) {
  const d = jpeg.decode(fs.readFileSync(file), { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 });
  return { w: d.width, h: d.height, px: d.data };
}
function uvOf(h) {
  const j = h.j, meshNode = j.nodes.findIndex((n) => n.mesh !== undefined && n.skin !== undefined);
  const prims = j.meshes[j.nodes[meshNode].mesh].primitives.slice().sort((a, b) => j.accessors[b.attributes.POSITION].count - j.accessors[a.attributes.POSITION].count);
  return j.acc(prims[0].attributes.TEXCOORD_0);
}

const rows = rowsArg.map((r) => {
  const [label, spec] = r.split("=");
  const [file, alb] = spec.split("@");
  const id = (path.basename(file, ".glb").match(/^SB_Hero_(.+)_HD$/) || [])[1] || label;
  const albedo = alb || [file.replace(/\.glb$/, "_albedo.jpg"), path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD_albedo.jpg`)].find((f) => fs.existsSync(f));
  const h = loadHero(file);
  return { label, id, h, uv: uvOf(h), tex: readTex(albedo) };
});
const clips = clipsFor(rows[0].id);
const cols = [];
for (const c of clips) {
  if (c === "rest") { cols.push({ clip: null, u: 0, name: "rest" }); continue; }
  for (let k = 0; k < F; k++) cols.push({ clip: c, u: F === 1 ? 0.3 : 0.04 + 0.92 * k / (F - 1), name: `${c} ${k}` });
}
const LBL = 0;   // labels are added by the sheet composer (PIL); rows are listed on the console
const W = LBL + cols.length * S, Hh = rows.length * views.length * S;
const img = new PNG({ width: W, height: Hh }); img.data.fill(0);
for (let i = 3; i < img.data.length; i += 4) img.data[i] = 255;
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const norm = (v) => { const l = Math.hypot(...v) || 1; return v.map((x) => x / l); };
const KEY = norm([0.45, 0.75, 0.5]), FILL = norm([-0.6, 0.3, -0.4]);

let rowIdx = 0;
for (const r of rows) {
  const { h, uv, tex } = r;
  const rest = skin(h, null, 0);
  const restHead = rest.world[h.headIdx]?.[13] ?? 1.6;
  const unit = Math.max(0.3, restHead) / 1.6;
  for (const vname of views) {
    const [azd, eld] = VIEW[vname]; const az = azd * Math.PI / 180, el = eld * Math.PI / 180;
    const fwd = [-Math.sin(az) * Math.cos(el), -Math.sin(el), -Math.cos(az) * Math.cos(el)];
    const right = [Math.cos(az), 0, -Math.sin(az)];
    const up = [fwd[1] * right[2] - fwd[2] * right[1], fwd[2] * right[0] - fwd[0] * right[2], fwd[0] * right[1] - fwd[1] * right[0]].map((x) => -x);
    const oy = rowIdx * S;
    console.log(`row ${rowIdx}: ${r.label} ${vname}`);
    cols.forEach((c, ci) => {
      const P = c.clip ? skin(h, c.clip, c.u).pos : rest.pos;
      const ox = LBL + ci * S;
      const zb = new Float64Array(S * S).fill(Infinity);
      const scl = S / (2.3 * unit), cy = 0.95 * unit;
      const pv = new Array(h.nv);
      for (let v = 0; v < h.nv; v++) { const p = [P[v * 3], P[v * 3 + 1] - cy, P[v * 3 + 2]]; pv[v] = [S / 2 + dot(p, right) * scl, S / 2 - dot(p, up) * scl, dot(p, fwd)]; }
      // background + floor ring
      for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const o = ((oy + y) * W + ox + x) * 4; const g = 70 + (y / S) * 40; img.data[o] = g; img.data[o + 1] = g + 4; img.data[o + 2] = g + 10; }
      for (let s = 0; s < 600; s++) {
        const an = s / 600 * Math.PI * 2, p = [Math.cos(an) * 0.55 * unit, -cy, Math.sin(an) * 0.55 * unit];
        const x = Math.round(S / 2 + dot(p, right) * scl), y = Math.round(S / 2 - dot(p, up) * scl);
        if (x >= 0 && x < S && y >= 0 && y < S) { const o = ((oy + y) * W + ox + x) * 4; img.data[o] = 60; img.data[o + 1] = 150; img.data[o + 2] = 70; }
      }
      for (let t = 0; t < h.I.length; t += 3) {
        const A = h.I[t], B = h.I[t + 1], C = h.I[t + 2];
        const a = pv[A], b = pv[B], c2 = pv[C];
        const den = (b[1] - c2[1]) * (a[0] - c2[0]) + (c2[0] - b[0]) * (a[1] - c2[1]);
        if (den >= -1e-9) continue;   // back face (screen winding) or degenerate: culled like the game
        const e1 = [P[B * 3] - P[A * 3], P[B * 3 + 1] - P[A * 3 + 1], P[B * 3 + 2] - P[A * 3 + 2]], e2 = [P[C * 3] - P[A * 3], P[C * 3 + 1] - P[A * 3 + 1], P[C * 3 + 2] - P[A * 3 + 2]];
        const n = norm([e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]);
        const sh = 0.75 + 0.6 * Math.max(0, dot(n, KEY)) + 0.25 * Math.max(0, dot(n, FILL));
        const x0 = Math.max(0, Math.floor(Math.min(a[0], b[0], c2[0]))), x1 = Math.min(S - 1, Math.ceil(Math.max(a[0], b[0], c2[0])));
        const y0 = Math.max(0, Math.floor(Math.min(a[1], b[1], c2[1]))), y1 = Math.min(S - 1, Math.ceil(Math.max(a[1], b[1], c2[1])));
        for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
          const l1 = ((b[1] - c2[1]) * (x - c2[0]) + (c2[0] - b[0]) * (y - c2[1])) / den, l2 = ((c2[1] - a[1]) * (x - c2[0]) + (a[0] - c2[0]) * (y - c2[1])) / den, l3 = 1 - l1 - l2;
          if (l1 < 0 || l2 < 0 || l3 < 0) continue;
          const z = l1 * a[2] + l2 * b[2] + l3 * c2[2];
          if (z >= zb[y * S + x]) continue; zb[y * S + x] = z;
          const u = l1 * uv[A * 2] + l2 * uv[B * 2] + l3 * uv[C * 2], vv = l1 * uv[A * 2 + 1] + l2 * uv[B * 2 + 1] + l3 * uv[C * 2 + 1];
          const tx = Math.min(tex.w - 1, Math.max(0, Math.floor((u - Math.floor(u)) * tex.w))), ty = Math.min(tex.h - 1, Math.max(0, Math.floor((vv - Math.floor(vv)) * tex.h)));
          const ti = (ty * tex.w + tx) * 4, o = ((oy + y) * W + ox + x) * 4;
          img.data[o] = Math.min(255, tex.px[ti] * sh); img.data[o + 1] = Math.min(255, tex.px[ti + 1] * sh); img.data[o + 2] = Math.min(255, tex.px[ti + 2] * sh);
        }
      }
    });
    rowIdx++;
  }
}
fs.writeFileSync(out, PNG.sync.write(img));
console.log(`wrote ${out}: ${rows.length * views.length} rows x ${cols.length} frames (${cols.map((c) => c.name).join(", ")})`);
