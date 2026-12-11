// Does a held weapon go through the body in any clip? Run it after EVERY shoulder, elbow or wrist joint move: the arm's length
// changes, so the hands hang elsewhere (Nettle, 2026-12-11: the first rig that passed ten of ten poses pushed a dagger through his thigh).
//   node prop_through.mjs HERO|FILE.glb [--bones hand_l,hand_r] [--clips A,B]
// The props are found, never named: separate pieces, not the largest, whose every point rides one of --bones at 99% or more.
// What was found is printed on PROP lines. Finding none, or an unknown clip, is a FAILURE: an empty test once printed "clear".
// Not tested: props against the hands and forearms that hold them, cloth springs, twist bones, and the game's PropDrop on a fallen hero.
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url"; import { loadHero, skin } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), A = process.argv.slice(2), opt = (k, d) => { const i = A.indexOf(k); return i < 0 ? d : A[i + 1]; };
const bones = opt("--bones", "hand_l,hand_r").split(",");
const COMMON = "Idle_Loop Sword_Idle Walk_Loop Jog_Fwd_Loop Sword_Attack Spell_Simple_Shoot Spell_Simple_Enter Hit_Chest Hit_Kneel Hit_Head Idle_Talking_Loop Defeat_Slump Death01".split(" ");
const hero = A[0]; if (!hero || hero.startsWith("--")) { console.error("usage: node prop_through.mjs HERO|FILE.glb [--bones B,B] [--clips A,B]"); process.exit(2); }
const id = path.basename(hero, ".glb").replace(/^SB_Hero_|_HD$/g, ""), list = path.join(HERE, "clipcheck.txt");   // the clips this hero really plays
const own = fs.existsSync(list) ? fs.readFileSync(list, "utf8").split(/\r?\n/).map((l) => l.trim().split(/\s+/)).find((w) => w[0] === id)?.slice(1) : null;
const clips = opt("--clips", null)?.split(",") ?? (own?.length ? own : COMMON);
console.log(`CLIPS ${clips.length}, ${A.includes("--clips") ? "from --clips" : own?.length ? "his own, from clipcheck.txt" : "the common set (not in clipcheck.txt): his own may differ"}`);
const h = loadHero(hero.endsWith(".glb") ? hero : path.join(HERE, "heroes_hd", `SB_Hero_${hero}_HD.glb`)), jn = h.joints.map((i) => h.names[i]);
// pieces: triangles joined by shared points
const up = Array.from({ length: h.nv }, (_, i) => i), find = (x) => { while (up[x] !== x) x = up[x] = up[up[x]]; return x; }, at = new Map();
for (let v = 0; v < h.nv; v++) { const k = [0, 1, 2].map((i) => Math.round(h.P[v * 3 + i] * 1e4)).join(); if (at.has(k)) up[find(v)] = find(at.get(k)); else at.set(k, v); }
for (let t = 0; t < h.I.length; t += 3) { up[find(h.I[t])] = find(h.I[t + 1]); up[find(h.I[t + 1])] = find(h.I[t + 2]); }
const pieces = new Map(); for (let t = 0; t < h.I.length; t += 3) { const r = find(h.I[t]); if (!pieces.has(r)) pieces.set(r, []); pieces.get(r).push(t); }
const share = (v, b) => { let s = 0; for (let k = 0; k < 4; k++) if (jn[h.J[v * 4 + k]] === b) s += h.W[v * 4 + k]; return s; };
const main = (v) => { let k = 0; for (let q = 1; q < 4; q++) if (h.W[v * 4 + q] > h.W[v * 4 + k]) k = q; return jn[h.J[v * 4 + k]]; };
const order = [...pieces.values()].sort((a, b) => b.length - a.length), prop = [], body = [];
for (const [n, tris] of order.entries()) {
  const on = n > 0 && bones.find((b) => tris.every((t) => [0, 1, 2].every((q) => share(h.I[t + q], b) >= 0.99)));
  if (on) { prop.push(...tris); console.log(`PROP ${tris.length} tris on ${on}`); }
  else for (const t of tris) if (![0, 1, 2].every((q) => /^(hand|lowerarm|thumb|index|middle|ring|pinky)/.test(main(h.I[t + q])))) body.push(t);
}
if (!prop.length) { console.log(`FAIL nothing tested: no separate piece rides ${bones.join(" or ")} alone`); process.exit(1); }
console.log(`TESTED ${prop.length} prop triangles against ${body.length} body triangles`);
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], cross = (u, v) => [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]], dot = (u, v) => u[0] * v[0] + u[1] * v[1] + u[2] * v[2];
function hit(s, e, a, b, c) {   // segment s-e against triangle a-b-c
  const d = sub(e, s), e1 = sub(b, a), e2 = sub(c, a), q = cross(d, e2), det = dot(e1, q); if (Math.abs(det) < 1e-14) return false;
  const T = sub(s, a), u = dot(T, q) / det; if (u < 0 || u > 1) return false;
  const r = cross(T, e1), v = dot(d, r) / det; if (v < 0 || u + v > 1) return false;
  const w = dot(e2, r) / det; return w >= 0 && w <= 1;
}
const rest = skin(h, null, 0).pos; let bad = 0;
for (const clip of clips) {
  const out = []; let moved = false;
  for (let k = 0; k < 13; k++) {
    const u = 0.005 + 0.98 * k / 12, P = skin(h, clip, u).pos, g = (v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]], lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9], E = [];
    if (!moved) moved = P.some((x, i) => Math.abs(x - rest[i]) > 0.01);
    for (const t of prop) { const c = [0, 1, 2].map((q) => g(h.I[t + q])); for (const p of c) for (let i = 0; i < 3; i++) { lo[i] = Math.min(lo[i], p[i]); hi[i] = Math.max(hi[i], p[i]); } for (let q = 0; q < 3; q++) E.push([c[q], c[(q + 1) % 3]]); }
    const on = {}; let n = 0;
    for (const t of body) {
      const [a, b, c] = [0, 1, 2].map((q) => g(h.I[t + q])); if ([0, 1, 2].some((i) => Math.max(a[i], b[i], c[i]) < lo[i] || Math.min(a[i], b[i], c[i]) > hi[i])) continue;
      if (E.some(([s, e]) => hit(s, e, a, b, c))) { n++; const j = main(h.I[t]); on[j] = (on[j] || 0) + 1; }
    }
    if (n) out.push(`${u.toFixed(2)} ${n} tris (${Object.entries(on).sort((a, b) => b[1] - a[1]).slice(0, 2).map(([j, c]) => j + " " + c).join(", ")})`);
  }
  if (!moved) { console.log(`${clip}  FAIL the hero never left the T-pose: unknown clip name?`); bad++; }
  else if (out.length) { console.log(`${clip}  THROUGH at ${out.join("; ")}`); bad++; } else console.log(`${clip}  clear`);
}
console.log(bad ? `FAIL ${bad} of ${clips.length} clips` : `PASS ${clips.length} clips`); process.exitCode = bad ? 1 : 0;
