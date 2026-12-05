// node prop_aim.mjs TEAR_CHECK.mjs HERO.glb [vx,vy,vz]  (CLIPS="a b c" to test other clips) - a hand_r prop per clip and frame: its angle from
// vertical, F = within 16 cm of the head, G = through the ground, T = within 10 cm of the spine; and the bind-space direction that
// keeps it nearest upright over the weighted clips (pass it to accessory_attach --aim). Lune's staff, 2026-12-05.
import { pathToFileURL } from "node:url";
const [tc, glb, vArg] = process.argv.slice(2);
const { loadHero, skin } = await import(pathToFileURL(tc).href);
const h = loadHero(glb), nm = h.names, jIdx = (n) => h.joints.indexOf(nm.indexOf(n));
const hr = jIdx("hand_r"); const P = h.P, J = h.J, W = h.W;
// staff vertices: dominant joint hand_r
const sv = []; for (let v = 0; v < h.nv; v++) { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (W[v * 4 + k] > bw) { bw = W[v * 4 + k]; bj = J[v * 4 + k]; } if (bj === hr && bw > 0.9) sv.push(v); }
const pts = sv.map((v) => [P[v * 3], P[v * 3 + 1], P[v * 3 + 2]]);
const mean = [0, 1, 2].map((k) => pts.reduce((a, p) => a + p[k], 0) / pts.length);
// long axis by power iteration on the covariance
let ax = [0.3, 0.5, 0.8]; for (let it = 0; it < 60; it++) { const n = [0, 0, 0]; for (const p of pts) { const d = [p[0] - mean[0], p[1] - mean[1], p[2] - mean[2]], s = d[0] * ax[0] + d[1] * ax[1] + d[2] * ax[2]; n[0] += d[0] * s; n[1] += d[1] * s; n[2] += d[2] * s; } const l = Math.hypot(...n); ax = n.map((x) => x / l); }
const proj = pts.map((p) => (p[0] - mean[0]) * ax[0] + (p[1] - mean[1]) * ax[1] + (p[2] - mean[2]) * ax[2]);
const rest = skin(h, null, 0).world; const handW = rest[nm.indexOf("hand_r")], hp = [handW[12], handW[13], handW[14]];
const hproj = (hp[0] - mean[0]) * ax[0] + (hp[1] - mean[1]) * ax[1] + (hp[2] - mean[2]) * ax[2];
let lo = Math.min(...proj), hi = Math.max(...proj);
if (hi - hproj < hproj - lo) { ax = ax.map((x) => -x); [lo, hi] = [-hi, -lo]; }   // long end = the top (owl)
const hpj = (hp[0] - mean[0]) * ax[0] + (hp[1] - mean[1]) * ax[1] + (hp[2] - mean[2]) * ax[2];
const grip = [0, 1, 2].map((k) => mean[k] + ax[k] * hpj), up = hi - hpj, down = hpj - lo;
console.log(`staff: ${pts.length} verts, bind axis ${ax.map((x) => x.toFixed(2))}, ${up.toFixed(2)} m above the grip, ${down.toFixed(2)} m below; grip ${grip.map((x) => x.toFixed(2))}`);
const CL = (process.env.CLIPS || "Spell_Simple_Idle_Loop Idle_Loop Idle_Talking_Loop Walk_Loop Run Spell_Simple_Enter Spell_Simple_Shoot Ult_Channel Hit_Chest Hit_Head Hit_Kneel Death01 Defeat_Slump").split(" ");
const WT = { Spell_Simple_Idle_Loop: 4, Idle_Loop: 4, Idle_Talking_Loop: 3, Walk_Loop: 2, Run: 2, Spell_Simple_Enter: 1, Spell_Simple_Shoot: 1, Ult_Channel: 1, Hit_Chest: 0.5, Hit_Head: 0.5, Hit_Kneel: 0.5, Death01: 0, Defeat_Slump: 0 };
const FR = [0.08, 0.24, 0.4, 0.56, 0.72, 0.9];
const frames = []; for (const c of CL) for (let k = 0; k < 6; k++) { const { world } = skin(h, c, FR[k]); const m = (() => { const w = world[h.joints[hr]], ib = h.ibm.subarray(hr * 16, hr * 16 + 16), o = new Float64Array(16); for (let a = 0; a < 4; a++) for (let b = 0; b < 4; b++) { let s = 0; for (let q = 0; q < 4; q++) s += w[q * 4 + b] * ib[a * 4 + q]; o[a * 4 + b] = s; } return o; })(); const hd = world[nm.indexOf("Head")], sp = world[nm.indexOf("spine_02")]; frames.push({ c, k, m, head: [hd[12], hd[13] + 0.1, hd[14]], spine: [sp[12], sp[13], sp[14]] }); }
const rotv = (m, v) => [m[0] * v[0] + m[4] * v[1] + m[8] * v[2], m[1] * v[0] + m[5] * v[1] + m[9] * v[2], m[2] * v[0] + m[6] * v[1] + m[10] * v[2]];
const xf = (m, p) => { const r = rotv(m, p); return [r[0] + m[12], r[1] + m[13], r[2] + m[14]]; };
// best bind direction: v ~ sum w * R^T up
const acc = [0, 0, 0]; for (const f of frames) { const w = WT[f.c] ?? 0; acc[0] += w * f.m[1]; acc[1] += w * f.m[5]; acc[2] += w * f.m[9]; }
const best = acc.map((x) => x / Math.hypot(...acc));
console.log("best bind direction for upright (weighted):", best.map((x) => x.toFixed(3)).join(","));
const segPt = (a, b, p) => { const ab = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], t = Math.max(0, Math.min(1, ((p[0] - a[0]) * ab[0] + (p[1] - a[1]) * ab[1] + (p[2] - a[2]) * ab[2]) / (ab[0] ** 2 + ab[1] ** 2 + ab[2] ** 2))); return Math.hypot(a[0] + ab[0] * t - p[0], a[1] + ab[1] * t - p[1], a[2] + ab[2] * t - p[2]); };
const report = (v, label, upLen, downLen) => {
  console.log(`== ${label} (${v.map((x) => x.toFixed(2))}), ${upLen.toFixed(2)} up / ${downLen.toFixed(2)} down`);
  for (const c of CL) { const fs = frames.filter((f) => f.c === c); const row = fs.map((f) => { const d = rotv(f.m, v), l = Math.hypot(...d), ang = Math.acos(Math.max(-1, Math.min(1, d[1] / l))) * 180 / Math.PI; const g = xf(f.m, grip), tip = [g[0] + d[0] / l * upLen, g[1] + d[1] / l * upLen, g[2] + d[2] / l * upLen], bot = [g[0] - d[0] / l * downLen, g[1] - d[1] / l * downLen, g[2] - d[2] / l * downLen]; const fh = segPt(bot, tip, f.head), ft = segPt(bot, tip, f.spine); return `${ang.toFixed(0).padStart(3)}${fh < 0.16 ? "F" : " "}${Math.min(bot[1], tip[1]) < -0.02 ? "G" : " "}${ft < 0.10 ? "T" : " "}`; }); console.log(c.padEnd(24), row.join(" ")); }
};
report(ax, "current", up, down);
report(best, "best upright", up, down);
if (vArg) report(vArg.split(",").map(Number), "given", up, down);
