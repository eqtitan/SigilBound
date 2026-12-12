// Clearance of a rigid back-carried prop from the arms, head and legs in every clip the hero plays (hero pipeline, P2).
// Odo's club failed three reviews on clipping the forearm in the walk: it sat 0.3 cm from the arm at rest. This poses
// the hero at N times through each clip-check clip and prints the smallest distance from any prop vertex (the
// accessory: textured from the atlas's right third and bound 100 % to one bone) to any vertex of the arms, hands, head
// and legs. A back prop passes with at least MIN cm everywhere (default 3).
//   node prop_clearance.mjs HERO|FILE.glb [--n 24] [--min 3] [--skip hand_r,lowerarm_r]      exit 1 when under MIN
// --skip: bone prefixes left out of the body (a HAND-held prop is meant to touch its own hand and forearm).
// --bone hand_r: only the prop on that bone (Obrecht: his poker, not the chimney set into his back).
// --trunk: also measure the trunk (pelvis, spine, clavicles): for a hand-held prop that swings across the belly.
// --depth: also how far the prop goes INTO the body (signed by the nearest body vertex's normal): a hand-held prop may
//   touch the body, but Odo's club sank into his chest in the jog (real build 47591744519) at 0.1 cm "clearance".
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? +argv[i + 1] : d; };
const arg = argv.find((a, i) => !a.startsWith("--") && isNaN(+a) && argv[i - 1] !== "--skip" && argv[i - 1] !== "--bone" && argv[i - 1] !== "--clips");
const file = arg.endsWith(".glb") ? arg : path.join(HERE, "heroes_hd", `SB_Hero_${arg}_HD.glb`);
const id = (path.basename(file, ".glb").match(/^SB_Hero_(.+)_HD$/) || [])[1] || arg;
const N = opt("--n", 24), MIN = opt("--min", 3);
const TRUNK = argv.includes("--trunk"), DEPTH = argv.includes("--depth");
const SKIP = (() => { const i = argv.indexOf("--skip"); return i >= 0 ? argv[i + 1].split(",") : []; })();
const BONE = (() => { const i = argv.indexOf("--bone"); return i >= 0 ? argv[i + 1] : null; })();
const h = loadAll(file), nv = h.nv;
const dom = new Int32Array(nv), domW = new Float32Array(nv);
for (let v = 0; v < nv; v++) { let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k; dom[v] = h.joints[h.J[v * 4 + b]]; domW[v] = h.W[v * 4 + b]; }
const name = (v) => h.names[dom[v]] || "";
const prop = [], body = [];
for (let v = 0; v < nv; v++) {
  if (h.UV[v * 2] > 0.667 && domW[v] > 0.99) { if (!BONE || name(v) === BONE) prop.push(v); }
  else if ((TRUNK ? /^(upperarm|lowerarm|hand|Head|neck|thigh|calf|foot|pelvis|spine|clavicle)/ : /^(upperarm|lowerarm|hand|Head|neck|thigh|calf|foot)/).test(name(v)) && !SKIP.some((s) => name(v).startsWith(s))) body.push(v);
}
if (!prop.length) { console.error("no accessory vertices found"); process.exit(2); }
const line = (fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(" ")[0] === id) || "").split(" ").slice(1);
const CLIPS = (() => { const i = argv.indexOf("--clips"); return i >= 0 ? argv[i + 1].split(",") : null; })();   // --clips A,B: these clips instead of the clipcheck line
const restHead = skin(h, null, 0).world[h.headIdx]?.[13] ?? 1.6, unit = Math.max(0.3, restHead) / 1.6;
let worst = { d: 1e9 }, worstDeep = { d: 0 };
for (const clip of CLIPS || line) {
  let best = { d: 1e9 }, deep = { d: 0 };
  for (let k = 0; k < N; k++) {
    const u = k / N; let P; try { P = skin(h, clip, u).pos; } catch { continue; }
    let NR = null;
    if (DEPTH) {   // area-weighted vertex normals of the posed mesh
      NR = new Float32Array(nv * 3);
      for (let f = 0; f < h.I.length; f += 3) {
        const a = h.I[f] * 3, b = h.I[f + 1] * 3, c = h.I[f + 2] * 3;
        const ux = P[b] - P[a], uy = P[b + 1] - P[a + 1], uz = P[b + 2] - P[a + 2], vx = P[c] - P[a], vy = P[c + 1] - P[a + 1], vz = P[c + 2] - P[a + 2];
        const nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
        for (const i of [a, b, c]) { NR[i] += nx; NR[i + 1] += ny; NR[i + 2] += nz; }
      }
    }
    const near = DEPTH ? new Map() : null;
    // coarse grid of the prop's vertices
    const G = 0.05, grid = new Map();
    for (const v of prop) { const key = `${Math.floor(P[v * 3] / G)},${Math.floor(P[v * 3 + 1] / G)},${Math.floor(P[v * 3 + 2] / G)}`; (grid.get(key) || grid.set(key, []).get(key)).push(v); }
    for (const b of body) {
      const x = P[b * 3], y = P[b * 3 + 1], z = P[b * 3 + 2], gx = Math.floor(x / G), gy = Math.floor(y / G), gz = Math.floor(z / G);
      for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) for (let dz = -1; dz <= 1; dz++) for (const v of grid.get(`${gx + dx},${gy + dy},${gz + dz}`) || []) {
        const d = Math.hypot(P[v * 3] - x, P[v * 3 + 1] - y, P[v * 3 + 2] - z);
        if (d < best.d) best = { d, u, part: name(b) };
      }
    }
    // the nearest body vertex however far: looking only 6 cm around called a club 18 cm deep "6.5 cm" (Odo's fall, L307)
    if (near) for (let q = 0; q < prop.length; q += 2) {
      const v = prop[q]; let d = 0.04, b = -1;   // (20 cm)^2: further than that it is a gap between limbs, not flesh
      for (const c of body) { const x = P[v * 3] - P[c * 3], y = P[v * 3 + 1] - P[c * 3 + 1], z = P[v * 3 + 2] - P[c * 3 + 2], e = x * x + y * y + z * z; if (e < d) { d = e; b = c; } }
      if (b >= 0) near.set(v, { d, b });
    }
    if (near) for (const [v, { b }] of near) {
      const nx = NR[b * 3], ny = NR[b * 3 + 1], nz = NR[b * 3 + 2], l = Math.hypot(nx, ny, nz) || 1;
      const sd = ((P[v * 3] - P[b * 3]) * nx + (P[v * 3 + 1] - P[b * 3 + 1]) * ny + (P[v * 3 + 2] - P[b * 3 + 2]) * nz) / l;
      if (sd < deep.d) deep = { d: sd, u, part: name(b) };
    }
  }
  const cm = best.d > 1e8 ? ">5" : (best.d / unit * 100).toFixed(1);
  console.log(`${clip.padEnd(22)} ${String(cm).padStart(5)} cm${best.part ? `  nearest ${best.part} at ${(best.u * 100).toFixed(0)} %` : ""}${DEPTH ? `   into the body ${(-deep.d / unit * 100).toFixed(1)} cm${deep.part ? ` (${deep.part} at ${(deep.u * 100).toFixed(0)} %)` : ""}` : ""}`);
  if (DEPTH && -deep.d > worstDeep.d) worstDeep = { d: -deep.d, clip, part: deep.part };
  if (best.d < worst.d) worst = { ...best, clip };
}
const wcm = worst.d > 1e8 ? 99 : worst.d / unit * 100;
console.log(`${id}: smallest prop clearance ${wcm >= 99 ? ">5" : wcm.toFixed(1)} cm${worst.clip ? ` (${worst.clip}, ${worst.part})` : ""} - ${wcm >= MIN ? "ok" : "UNDER " + MIN + " cm"}`);
if (DEPTH) console.log(`${id}: deepest into the body ${(worstDeep.d / unit * 100).toFixed(1)} cm${worstDeep.clip ? ` (${worstDeep.clip}, ${worstDeep.part})` : ""}`);
process.exit(wcm >= MIN ? 0 : 1);
