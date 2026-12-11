// New folds in a hero's trunk skin: edges between two triangles that bend more than 35 degrees further than in the T-pose.
// tear_check and pose_check measure stretch; skin can keep its size and still crumple (Ashmira's breastbone, 2026-12-11, L205).
//   node crease_check.mjs HERO|FILE.glb ... [--clips A,B] [--deg 35] [--box HALFWIDTH,LOW,HIGH,FRONT]
// Prints, per clip, the folded edge length in cm (worst of 8 frames) on chest and belly, and where the worst fold is.
import path from "node:path"; import { fileURLToPath } from "node:url"; import { loadHero, skin } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), A = process.argv.slice(2), opt = (k, d) => { const i = A.indexOf(k); return i < 0 ? d : A[i + 1]; };
const clips = opt("--clips", "Jog_Fwd_Loop,Sword_Attack,Spell_Simple_Shoot,Idle_Talking_Loop,Hit_Chest").split(","), LIM = +opt("--deg", 35), BOX = opt("--box", null)?.split(",").map(Number), files = A.filter((a, i) => !a.startsWith("--") && !(A[i - 1] || "").startsWith("--"));
for (const a of files) {
  const h = loadHero(a.endsWith(".glb") ? a : path.join(HERE, "heroes_hd", `SB_Hero_${a}_HD.glb`)), jn = h.joints.map((i) => h.names[i]), rest = skin(h, null, 0).pos;
  const id = new Map(), w = new Int32Array(h.nv); for (let v = 0; v < h.nv; v++) { const k = [0, 1, 2].map((i) => Math.round(rest[v * 3 + i] * 1e4)).join(); if (!id.has(k)) id.set(k, id.size); w[v] = id.get(k); }
  const trunk = (v) => { let s = 0; for (let k = 0; k < 4; k++) if (/^(spine_0|pelvis|clavicle)/.test(jn[h.J[v * 4 + k]])) s += h.W[v * 4 + k]; return s > 0.6 && (!BOX || (Math.abs(rest[v * 3]) < BOX[0] && rest[v * 3 + 1] > BOX[1] && rest[v * 3 + 1] < BOX[2] && rest[v * 3 + 2] > BOX[3])); };
  const E = new Map(), pairs = [];
  for (let t = 0; t < h.I.length; t += 3) for (let k = 0; k < 3; k++) { const p = h.I[t + k], q = h.I[t + (k + 1) % 3], a1 = w[p], b1 = w[q]; if (a1 === b1 || !trunk(p) || !trunk(q)) continue; const key = a1 < b1 ? a1 + "," + b1 : b1 + "," + a1, o = E.get(key); if (o === undefined) E.set(key, t); else if (o !== t) pairs.push([o, t, p, q]); }
  const nrm = (P, t) => { const [x, y, z] = [0, 1, 2].map((k) => h.I[t + k] * 3), e = [0, 1, 2].map((i) => P[y + i] - P[x + i]), f = [0, 1, 2].map((i) => P[z + i] - P[x + i]), n = [e[1] * f[2] - e[2] * f[1], e[2] * f[0] - e[0] * f[2], e[0] * f[1] - e[1] * f[0]], l = Math.hypot(...n) || 1; return n.map((v) => v / l); };
  const ang = (P, [s, t]) => { const a1 = nrm(P, s), b1 = nrm(P, t); return Math.acos(Math.max(-1, Math.min(1, a1[0] * b1[0] + a1[1] * b1[1] + a1[2] * b1[2]))) * 180 / Math.PI; };
  const r0 = pairs.map((p) => ang(rest, p)); let sum = 0; const out = [];
  for (const c of clips) {
    let best = 0, at = null;
    for (let f = 0; f < 8; f++) { const P = skin(h, c, f / 8).pos; let cm = 0, big = 0, wh = null; pairs.forEach((p, i) => { const d = ang(P, p) - r0[i]; if (d > LIM) { cm += 100 * Math.hypot(...[0, 1, 2].map((k) => P[p[2] * 3 + k] - P[p[3] * 3 + k])); if (d > big) { big = d; wh = [0, 1, 2].map((k) => rest[p[2] * 3 + k].toFixed(2)); } } }); if (cm > best) { best = cm; at = `f${f} ${big.toFixed(0)} deg at ${wh}`; } }
    sum += best; out.push(`${c} ${best.toFixed(0)} cm${at ? " (" + at + ")" : ""}`);
  }
  console.log(`${path.basename(path.dirname(path.resolve(a)))}/${path.basename(a, ".glb")}  FOLDS ${sum.toFixed(0)} cm | ${out.join(" | ")}`);
}
