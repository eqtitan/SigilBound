// 3D clearance: per clip (each from the idle), the closest the weapon's measured part comes to each body part (cm, negative =
// inside), the lowest point of it above the floor, and the chain length grip-to-end (checked against the kind's lengthMax).
//   node chainkit/clearance.mjs HERO [--glb FILE] [--idle CLIP] [--out result.json]   env: CLIPS=a,b  HAND=l|r  MIN=cm (0)
import fs from "fs";
import { weaponsOf, setsFor, clipsOf, replay, centre, argv } from "./lib.mjs";
const o = argv("usage: node chainkit/clearance.mjs HERO [--glb FILE] [--idle CLIP] [--out FILE]");
const clips = clipsOf(o.hero), idle = o.idle || clips[0], MIN = +(process.env.MIN || 0);
const ws = weaponsOf(o.hero); let sets = null; const res = {};
replay(o.hero, o.glb, clips, idle, ({ h, P, clip, t }) => {
  sets ||= ws.map((w) => ({ w, ...setsFor(h, w) }));
  for (const s of sets) {
    const r0 = ((res[s.w.kind] ||= {})[clip] ||= { near: {}, low: 9, len: 0 });
    let pts, rad = 0;
    if (s.w.measure === "end") { const c = centre(P, s.measure); for (const v of s.measure) rad = Math.max(rad, Math.hypot(P[v * 3] - c[0], P[v * 3 + 1] - c[1], P[v * 3 + 2] - c[2])); pts = [c]; }
    else pts = s.measure.map((v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]]);
    for (const p of pts) r0.low = Math.min(r0.low, p[1] - rad);
    const grip = s.part.armHold.length ? centre(P, s.part.armHold.slice(-200)) : null;
    if (grip && s.w.measure === "end") r0.len = Math.max(r0.len, Math.hypot(pts[0][0] - grip[0], pts[0][1] - grip[1], pts[0][2] - grip[2]));
    for (const [g, vs] of Object.entries(s.part)) {
      if (s.w.exempt.includes(g)) continue; let d = 9;
      for (const p of pts) for (const v of vs) { const e = Math.hypot(P[v * 3] - p[0], P[v * 3 + 1] - p[1], P[v * 3 + 2] - p[2]) - rad; if (e < d) d = e; }
      const cm = +(d * 100).toFixed(1); if (!(g in r0.near) || cm < r0.near[g].cm) r0.near[g] = { cm, t: +t.toFixed(2) };
    }
  }
});
let bad = 0;
for (const [kind, byClip] of Object.entries(res)) for (const [clip, r] of Object.entries(byClip)) {
  const worst = Object.entries(r.near).sort((a, b) => a[1].cm - b[1].cm)[0] || ["-", { cm: 99, t: 0 }];
  const fail = worst[1].cm < MIN; if (fail) bad++;
  console.log(`${fail ? "FAIL" : "ok  "} ${kind} ${clip}: closest ${worst[0]} ${worst[1].cm} cm at ${worst[1].t}s; lowest ${(r.low * 100).toFixed(1)} cm` + (r.len ? `; reach ${(r.len * 100).toFixed(0)} cm` : "") + "  " + Object.entries(r.near).map(([g, x]) => `${g} ${x.cm}`).join(" "));
}
if (o.out) fs.writeFileSync(o.out, JSON.stringify(res, null, 1));
process.exit(bad ? 1 : 0);
