// Screen sweep: from every camera the game shoots the hero with (weapons.json cameras), how long the weapon's measured part is
// drawn OVER the body (in front of it) or hidden behind it, per clip, each clip played from the idle. Exits 1 when a held pose
// (the clip's last 0.3 s, or the whole idle) has it over the body, or a swing runs past the kind's overlapMax.
//   node chainkit/sweep.mjs HERO [--glb FILE] [--idle CLIP] [--out result.json]     env: CLIPS=a,b  HAND=l|r  GLUE=cm (3)
import fs from "fs";
import { SPEC, weaponsOf, setsFor, clipsOf, replay, centre, argv } from "./lib.mjs";
const o = argv("usage: node chainkit/sweep.mjs HERO [--glb FILE] [--idle CLIP] [--out FILE]");
const clips = clipsOf(o.hero), idle = o.idle || clips[0], GLUE = +(process.env.GLUE || 3) / 100;
const CAMS = Object.fromEntries(Object.entries(SPEC.cameras).filter(([k]) => k[0] !== "_"));
const ws = weaponsOf(o.hero).filter((w) => w.kind !== "beltkeys");     // belt chains: 3D only (clearance.mjs)
let sets = null, sR = 0; const res = {};
replay(o.hero, o.glb, clips, idle, ({ h, P, clip, t }) => {
  sets ||= ws.map((w) => ({ w, ...setsFor(h, w) }));
  if (!sR) { const a = centre(P, sets[0].part[ws[0].hand === "l" ? "armFree" : "armHold"]), b = centre(P, sets[0].part.torso); sR = Math.sign(a[0] - b[0]) || 1; }  // sim x of his right
  for (const s of sets) {
    // the measured part's own vertices (sampled), not a sphere round its centre (an anchor's sphere covers half a thigh)
    const step = Math.max(1, Math.floor(s.measure.length / 64));
    const pts = s.measure.filter((_, i) => i % step === 0).map((v) => [[P[v * 3], P[v * 3 + 1], P[v * 3 + 2]], 0]);
    for (const [cam, [az, el]] of Object.entries(CAMS)) {
      const A = az * Math.PI / 180, E = el * Math.PI / 180, d = [sR * Math.sin(A) * Math.cos(E), Math.sin(E), Math.cos(A) * Math.cos(E)];
      let over = "", hid = "";
      for (const [g, vs] of Object.entries(s.part)) {
        if (s.w.exempt.includes(g)) continue;
        for (const [c, r] of pts) for (const v of vs) {
          const w = [P[v * 3] - c[0], P[v * 3 + 1] - c[1], P[v * 3 + 2] - c[2]], dp = w[0] * d[0] + w[1] * d[1] + w[2] * d[2];
          if (Math.hypot(w[0] - dp * d[0], w[1] - dp * d[1], w[2] - dp * d[2]) - r < GLUE) { if (dp < 0) over ||= g; else hid ||= g; }
        }
      }
      (((res[s.w.kind] ||= {})[clip] ||= {})[cam] ||= []).push({ t, over, hid });
    }
  }
});
const STEP = 1 / 60; let bad = 0; const out = {};
for (const [kind, byClip] of Object.entries(res)) for (const [clip, cams] of Object.entries(byClip)) {
  const w = ws.find((x) => x.kind === kind), lines = [];
  for (const [cam, fr] of Object.entries(cams)) {
    const run = (k) => { let best = 0, cur = 0, at = 0, p = ""; for (const f of fr) { if (f[k] && f.t > 0.25) { if (++cur > best) { best = cur; at = f.t; p = f[k]; } } else cur = 0; } return { s: +(best * STEP).toFixed(2), at: +at.toFixed(2), part: p }; };
    const ov = run("over"), hd = run("hid"), T = fr[fr.length - 1].t, endOver = fr.filter((f) => f.t > T - 0.3).every((f) => f.over) ? fr[fr.length - 1].over : "";
    const judged = clip === idle || !(SPEC.cameras._idleOnly || []).includes(cam);
    const screen = SPEC.kinds[w.kind].screenHeld !== false;   // hanging weapons: report only (weapons.json _screenHeld)
    const held = clip === idle ? ov.s > 0 : !!endOver, fail = screen && judged && (held || ov.s > w.overlapMax + 1e-6); if (fail) bad++;
    ((out[kind] ||= {})[clip] ||= {})[cam] = { over: ov, hidden: hd, endOver, fail };
    lines.push(`${fail ? "FAIL" : !screen && judged && (held || ov.s > w.overlapMax + 1e-6) ? "info" : judged ? "ok  " : "n/a "} ${cam}: over ${ov.s.toFixed(2)}s${ov.s ? ` (${ov.part} to ${ov.at})` : ""} hidden ${hd.s.toFixed(2)}s${hd.s ? ` (${hd.part})` : ""}${endOver ? " HELD-OVER " + endOver : ""}`);
  }
  console.log(`${kind} ${clip}\n  ${lines.join("\n  ")}`);
}
if (o.out) fs.writeFileSync(o.out, JSON.stringify(out, null, 1));
console.log(bad ? `${bad} camera/clip pairs over the limit` : "sweep clean"); process.exit(bad ? 1 : 0);
