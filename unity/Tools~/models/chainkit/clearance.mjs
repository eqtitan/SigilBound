// 3D clearance: per clip (each from the idle), the closest the weapon's measured part comes to each body part (cm, negative =
// inside), the lowest point of it above the floor (or above the body's own lowest point when the preview sinks a lying body), and the chain length grip-to-end (checked against the kind's lengthMax).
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
    // every vertex of the measured part (a sampled set), not a sphere round its centre: a sphere round an anchor or a hook
    // reports a 20 cm "hit" while its fluke is still a hand's width off the thigh
    const step = Math.max(1, Math.floor(s.measure.length / 64)), rad = 0;
    const pts = s.measure.filter((_, i) => i % step === 0).map((v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]]);
    // the floor is the body's own ground line when the preview lets a lying body sink (it has no RigProfile GroundClamp:
    // Dorian's Defeat sits 33 cm low with his anchor beside him), so the weapon is measured against min(0, body lowest)
    let floor = 0; for (let v = 0; v < h.nv; v += 7) if (P[v * 3 + 1] < floor) floor = P[v * 3 + 1];
    for (const p of pts) r0.low = Math.min(r0.low, p[1] - floor);
    const grip = s.part.armHold.length ? centre(P, s.part.armHold.slice(-200)) : null;
    if (grip && s.w.measure === "end") { const c = centre(P, s.measure); r0.len = Math.max(r0.len, Math.hypot(c[0] - grip[0], c[1] - grip[1], c[2] - grip[2])); }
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
