// Held weapons at rest on Home (owner review of build 715, 2026-12-04: "weapons held upright or lowered at rest, never poking
// sideways into the UI"). The image-to-3D heroes carry their weapon inside the body mesh, skinned to the hand, so a relaxed
// idle still held Ulfgar's axe out sideways. This measures, per HD hero and hand, the piece the hand carries: vertices whose
// strongest joint is the hand or one of its fingers, more than MIN_FAR from the hand joint in the bind pose. Their main axis
// (power iteration on the covariance), signed toward the weapon's head (the farthest vertex, or for a weapon held mid-shaft
// the wider end), is written in the
// hand's own frame, in Unity's axes (glTFast mirrors x), with its reach. Client/HomeLife.cs turns the wrist at rest so that
// axis points up (long weapons) or down beside the leg (short ones).
//
//   node weapon_rest.mjs            writes ../../Assets/Sigilbound/Core/Kit/WeaponRest.Generated.cs
//   node weapon_rest.mjs --print    prints the table only
// Each entry keeps its model file's byte length; AnimStandardTests fails when a model changed and the table did not.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { loadHero } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const HD = path.join(HERE, "heroes_hd");
const OUT = path.resolve(HERE, "../../Assets/Sigilbound/Core/Kit/WeaponRest.Generated.cs");
const MIN_FAR = 0.22, MIN_VERTS = 40, HEAD_SHAFT = 0.5, HEAD_WIDER = 1.25;
const FINGER = /^(index|middle|ring|pinky|thumb)_0[123]_([lr])$/;

function measure(file) {
  const h = loadHero(file);
  const jn = h.joints.map((i) => h.names[i]);
  const best = [];
  for (const side of ["r", "l"]) {
    const hk = jn.indexOf("hand_" + side); if (hk < 0) continue;
    const ib = h.ibm.subarray(hk * 16, hk * 16 + 16);   // mesh space -> hand space (column-major)
    const own = new Set(jn.map((n, k) => (n === "hand_" + side || (FINGER.test(n) && n.endsWith("_" + side)) ? k : -1)).filter((k) => k >= 0));
    // the hand joint's bind position in mesh space: -R^T t of the inverse bind matrix
    const R = [ib[0], ib[1], ib[2], ib[4], ib[5], ib[6], ib[8], ib[9], ib[10]], t = [ib[12], ib[13], ib[14]];
    const hp = [-(R[0] * t[0] + R[1] * t[1] + R[2] * t[2]), -(R[3] * t[0] + R[4] * t[1] + R[5] * t[2]), -(R[6] * t[0] + R[7] * t[1] + R[8] * t[2])];
    const pts = []; let far = null, farL = 0;
    for (let v = 0; v < h.nv; v++) {
      let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; }
      if (!own.has(bj)) continue;
      const d = [h.P[v * 3] - hp[0], h.P[v * 3 + 1] - hp[1], h.P[v * 3 + 2] - hp[2]], L = Math.hypot(d[0], d[1], d[2]);
      if (L < MIN_FAR) continue;
      pts.push(d); if (L > farL) { farL = L; far = d; }
    }
    if (pts.length < MIN_VERTS) continue;
    // main axis of the offsets (through the hand: the grip is the pivot)
    const C = [0, 0, 0, 0, 0, 0, 0, 0, 0];
    for (const d of pts) for (let a = 0; a < 3; a++) for (let b = 0; b < 3; b++) C[a * 3 + b] += d[a] * d[b];
    let e = far.map((x) => x / farL);
    for (let it = 0; it < 60; it++) { const n = [0, 1, 2].map((a) => C[a * 3] * e[0] + C[a * 3 + 1] * e[1] + C[a * 3 + 2] * e[2]); const L = Math.hypot(...n) || 1; e = n.map((x) => x / L); }
    if (e[0] * far[0] + e[1] * far[1] + e[2] * far[2] < 0) e = e.map((x) => -x);
    const along = (d) => d[0] * e[0] + d[1] * e[1] + d[2] * e[2];
    let fwd = 0, back = 0; for (const d of pts) { fwd = Math.max(fwd, along(d)); back = Math.max(back, -along(d)); }
    // A weapon held by the middle of its shaft (Maelis's trident, Nell's scythe): the farthest vertex may be the butt. The head
    // (forks, blade, axe) is the wider end: when the shaft runs well past the grip both ways and the other end spreads clearly
    // wider, point the axis there (2026-12-05; before, those twelve heroes held their weapon head-down at rest).
    let flipped = false;
    const spread = (sgn, L) => { let m = 0; for (const d of pts) { const t = along(d); if (t * sgn < L * 0.75) continue; m = Math.max(m, Math.hypot(d[0] - e[0] * t, d[1] - e[1] * t, d[2] - e[2] * t)); } return m; };
    if (back > HEAD_SHAFT * fwd && back > MIN_FAR && spread(-1, back) > HEAD_WIDER * spread(1, fwd)) { e = e.map((x) => -x); [fwd, back] = [back, fwd]; flipped = true; }
    const reach = flipped ? fwd : farL;   // unflipped: the farthest vertex, as before
    // into the hand's frame: the inverse bind's rotation part, normalized (bones may carry scale)
    let l = [R[0] * e[0] + R[3] * e[1] + R[6] * e[2], R[1] * e[0] + R[4] * e[1] + R[7] * e[2], R[2] * e[0] + R[5] * e[1] + R[8] * e[2]];
    const ll = Math.hypot(...l) || 1; l = l.map((x) => x / ll);
    best.push({ side, n: pts.length, reach, back, axis: [-l[0], l[1], l[2]] });   // glTF -> Unity: mirror x
  }
  best.sort((a, b) => b.reach - a.reach);
  return best[0] || null;
}

const files = fs.readdirSync(HD).filter((f) => /^SB_Hero_.+_HD\.glb$/.test(f)).sort();
const rows = [];
for (const f of files) {
  const id = f.match(/^SB_Hero_(.+)_HD\.glb$/)[1];
  let m = null;
  try { m = measure(path.join(HD, f)); } catch (e) { console.error(`${id}: ${e.message}`); }
  const bytes = fs.statSync(path.join(HD, f)).size;
  rows.push({ id, bytes, m });
  console.log(m ? `${id.padEnd(12)} ${m.side} reach ${m.reach.toFixed(2)} back ${m.back.toFixed(2)} n ${m.n} axis ${m.axis.map((x) => x.toFixed(3)).join(",")}` : `${id.padEnd(12)} none`);
}
if (!process.argv.includes("--print")) {
  const F = (x) => (x.toFixed(4) + "f").replace(/^-0\.0000f$/, "0f");
  const body = rows.map((r) => r.m
    ? `            ["${r.id}"] = new Entry('${r.m.side}', ${F(r.m.axis[0])}, ${F(r.m.axis[1])}, ${F(r.m.axis[2])}, ${F(r.m.reach)}, ${F(r.m.back)}, ${r.bytes}),`
    : `            ["${r.id}"] = new Entry('-', 0f, 0f, 0f, 0f, 0f, ${r.bytes}),`).join("\n");
  const cs = `// GENERATED by unity/Tools~/models/weapon_rest.mjs from heroes_hd/*_HD.glb - do not edit; rerun the tool after a model changes.
// Per HD hero: the hand holding its weapon ('r', 'l'; '-' = no held piece longer than ${MIN_FAR} m), the weapon's axis toward its head
// or tip in that hand's frame (Unity axes), its reach and the length behind the grip (metres, model scale 1), and the model
// file's byte length (AnimStandardTests compares it with the model, so a changed model asks for a rerun).
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static partial class WeaponRest
    {
        public readonly struct Entry
        {
            public readonly char Side; public readonly float X, Y, Z, Reach, Back; public readonly long Bytes;
            public Entry(char side, float x, float y, float z, float reach, float back, long bytes) { Side = side; X = x; Y = y; Z = z; Reach = reach; Back = back; Bytes = bytes; }
        }
        public static readonly Dictionary<string, Entry> Table = new Dictionary<string, Entry>
        {
${body}
        };
    }
}
`;
  fs.writeFileSync(OUT, cs.replace(/\n/g, "\r\n"));
  console.log(`wrote ${path.relative(process.cwd(), OUT)} (${rows.length} heroes, ${rows.filter((r) => r.m).length} with a held piece)`);
}
