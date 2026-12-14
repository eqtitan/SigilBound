// Pick a held staff's direction in the grip by measurement over every clip (regen worker A, 2026-12-05).
// Why: a rigid staff on the hand bone has one direction for every clip. Out of the fist (the item's forward axis) it lies
// level like a lance whenever the arm hangs; along the forearm toward the elbow (prop_turn.py) it goes back through the
// upper arm, shoulder and wings whenever the forearm points forward (Kaelith r2: Ult_Channel, Idle_Talking). This tries
// ~400 directions round the grip, poses each clip of the hero (clipcheck.txt) at F frames, and scores each direction:
//   upright   time-weighted (1 - cos angle to world up) of the head end in the standing clips (Idle and the spell idle
//             weigh most; lying clips are not judged for it)
//   clash     staff sample points within CLEAR m of any other vertex of the hero (body, wings, gown, hair, head gear),
//             the length near the grip excepted, in every clip; weighted heavily
// The hand and fingers and the staff itself are not obstacles. Positions are bind-world (glTF, y up).
//   node grip_sweep.mjs HERO|FILE.glb [--bone hand_r] [--len 1.6] [--grip 0.3] [--frames 6] [--clear 0.03] [--top 8]
// Prints the best directions as bind-world unit vectors for prop_turn.py --dir X,Y,Z, with a per-clip breakdown.
import path from "node:path";
import fs from "node:fs";
import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const arg = argv[0], file = arg.endsWith(".glb") ? path.resolve(arg) : path.join(HERE, "heroes_hd", `SB_Hero_${arg}_HD.glb`);
const id = (path.basename(file, ".glb").match(/^SB_Hero_(.+)_HD$/) || [])[1] || arg;
const bone = opt("--bone", "hand_r"), L = +opt("--len", 1.6), grip = +opt("--grip", 0.3), F = +opt("--frames", 6);
const CLEAR = +opt("--clear", 0.03), TOP = +opt("--top", 8); const WID = +opt("--width", 0.06);
const line = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === id);
const clips = opt("--clips") ? opt("--clips").split(",") : line.trim().split(/\s+/).slice(1);
const UPW = { Idle_Loop: 3, Spell_Simple_Idle_Loop: 3, Walk_Loop: 2, Walk_Formal_Loop: 1.5, Idle_Talking_Loop: 1, Spell_Simple_Shoot: 1, Spell_Simple_Enter: 1, Ult_Channel: 1.5, Hit_Head: 0.5, Hit_Chest: 0.5 };
const lying = (c) => /Death|Defeat|Dying|Lie|KO/i.test(c);

const h = loadHero(file);
const bi = h.names.indexOf(bone), kj = h.joints.indexOf(bi);
if (kj < 0) throw new Error(`no joint ${bone}`);
const handLike = new Set(h.joints.map((ji, k) => [k, h.names[ji]]).filter(([, n]) => n === bone || (/^(index|middle|ring|pinky|thumb)_/.test(n) && n.endsWith(bone.slice(-2)))).map(([k]) => k));
// bind-world grip point: the hand joint's bind position (prop_turn.py puts the grip there)
const ib = h.ibm.subarray(kj * 16, kj * 16 + 16);
const inv4 = (m) => { const a = Array.from(m), r = new Array(16);   // general 4x4 inverse (column-major)
  const [a00,a01,a02,a03,a10,a11,a12,a13,a20,a21,a22,a23,a30,a31,a32,a33] = a;
  const b00=a00*a11-a01*a10,b01=a00*a12-a02*a10,b02=a00*a13-a03*a10,b03=a01*a12-a02*a11,b04=a01*a13-a03*a11,b05=a02*a13-a03*a12,b06=a20*a31-a21*a30,b07=a20*a32-a22*a30,b08=a20*a33-a23*a30,b09=a21*a32-a22*a31,b10=a21*a33-a23*a31,b11=a22*a33-a23*a32;
  const d = 1/(b00*b11-b01*b10+b02*b09+b03*b08-b04*b07+b05*b06);
  r[0]=(a11*b11-a12*b10+a13*b09)*d; r[1]=(a02*b10-a01*b11-a03*b09)*d; r[2]=(a31*b05-a32*b04+a33*b03)*d; r[3]=(a22*b04-a21*b05-a23*b03)*d;
  r[4]=(a12*b08-a10*b11-a13*b07)*d; r[5]=(a00*b11-a02*b08+a03*b07)*d; r[6]=(a32*b02-a30*b05-a33*b01)*d; r[7]=(a20*b05-a22*b02+a23*b01)*d;
  r[8]=(a10*b10-a11*b08+a13*b06)*d; r[9]=(a01*b08-a00*b10-a03*b06)*d; r[10]=(a30*b04-a31*b02+a33*b00)*d; r[11]=(a21*b02-a20*b04-a23*b00)*d;
  r[12]=(a11*b07-a10*b09-a12*b06)*d; r[13]=(a00*b09-a01*b07+a02*b06)*d; r[14]=(a31*b01-a30*b03-a32*b00)*d; r[15]=(a20*b03-a21*b01+a22*b00)*d; return r; };
const bw = inv4(ib); const G0 = [bw[12], bw[13], bw[14]];
// obstacle vertices: not hand/fingers, and not the staff (rigid on the hand beyond the palm)
const dom = new Int32Array(h.nv), wHand = new Float64Array(h.nv);
for (let v = 0; v < h.nv; v++) { let b = -1, bj = 0; for (let k = 0; k < 4; k++) { const w = h.W[v * 4 + k]; if (handLike.has(h.J[v * 4 + k])) wHand[v] += w; if (w > b) { b = w; bj = h.J[v * 4 + k]; } } dom[v] = bj; }
const obst = []; for (let v = 0; v < h.nv; v++) if (wHand[v] < 0.5) obst.push(v);

// wing triangles: a thin haft can pass between sparse wing vertices, so the wings get an exact segment-triangle test
// (motion review r4: the 3 cm vertex test missed a staff through the right wing in Walk_Loop)
const wingTris = []; for (let t = 0; t < h.I.length; t += 3) { const a0 = h.I[t]; if (wHand[a0] >= 0.5) continue; const nm = h.names[h.joints[dom[a0]]] || ""; if (/^sb_3[5-9]_/.test(nm)) wingTris.push(h.I[t], h.I[t + 1], h.I[t + 2]); }
const segTri = (p, d, P, a, b, c) => { const v0x = P[a * 3], v0y = P[a * 3 + 1], v0z = P[a * 3 + 2];
  const e1 = [P[b * 3] - v0x, P[b * 3 + 1] - v0y, P[b * 3 + 2] - v0z], e2 = [P[c * 3] - v0x, P[c * 3 + 1] - v0y, P[c * 3 + 2] - v0z];
  const pv = [d[1] * e2[2] - d[2] * e2[1], d[2] * e2[0] - d[0] * e2[2], d[0] * e2[1] - d[1] * e2[0]], det = e1[0] * pv[0] + e1[1] * pv[1] + e1[2] * pv[2];
  if (Math.abs(det) < 1e-12) return false; const inv = 1 / det, tv = [p[0] - v0x, p[1] - v0y, p[2] - v0z];
  const u = (tv[0] * pv[0] + tv[1] * pv[1] + tv[2] * pv[2]) * inv; if (u < 0 || u > 1) return false;
  const qv = [tv[1] * e1[2] - tv[2] * e1[1], tv[2] * e1[0] - tv[0] * e1[2], tv[0] * e1[1] - tv[1] * e1[0]];
  const w = (d[0] * qv[0] + d[1] * qv[1] + d[2] * qv[2]) * inv; if (w < 0 || u + w > 1) return false;
  const s = (e2[0] * qv[0] + e2[1] * qv[1] + e2[2] * qv[2]) * inv; return s >= 0 && s <= 1; };
// candidate directions: a Fibonacci sphere
const N = +opt("--n", 400), dirs = [];
// --eval X,Y,Z[;X,Y,Z]: score these bind-world directions too (printed first)
const evals = opt("--eval") ? opt("--eval").split(";").map((t) => { const v = t.split(",").map(Number), n = Math.hypot(...v); return v.map((x) => x / n); }) : [];
evals.forEach((d) => dirs.push(d));
// --around X,Y,Z --cone DEG: only directions within DEG of that one (a local search round a reviewed direction)
const around = opt("--around") ? (() => { const v = opt("--around").split(",").map(Number), n = Math.hypot(...v); return v.map((x) => x / n); })() : null;
const coneCos = Math.cos(+opt("--cone", 180) * Math.PI / 180);
for (let i = 0; i < N; i++) { const y = 1 - 2 * (i + 0.5) / N, r = Math.sqrt(1 - y * y), a = i * Math.PI * (3 - Math.sqrt(5)); const d = [r * Math.cos(a), y, r * Math.sin(a)]; if (!around || d[0] * around[0] + d[1] * around[1] + d[2] * around[2] >= coneCos) dirs.push(d); }
const S = []; for (let s = -grip * L; s <= (1 - grip) * L + 1e-9; s += 0.04) if (Math.abs(s) > 0.12) S.push(s);

const score = dirs.map(() => ({ up: 0, upW: 0, clash: 0, wing: 0, per: {} }));
for (const clip of clips) {
  for (let f = 0; f < F; f++) {
    const u = (f + 0.5) / F, { pos, world } = skin(h, clip, u);
    const M = (() => { const w = world[bi], r = new Array(16); for (let c = 0; c < 4; c++) for (let rr = 0; rr < 4; rr++) { let s = 0; for (let k = 0; k < 4; k++) s += w[k * 4 + rr] * ib[c * 4 + k]; r[c * 4 + rr] = s; } return r; })();
    const g = [M[0] * G0[0] + M[4] * G0[1] + M[8] * G0[2] + M[12], M[1] * G0[0] + M[5] * G0[1] + M[9] * G0[2] + M[13], M[2] * G0[0] + M[6] * G0[1] + M[10] * G0[2] + M[14]];
    // spatial hash of the posed obstacles
    const cell = 0.05, grid = new Map(), key = (x, y, z) => `${Math.floor(x / cell)},${Math.floor(y / cell)},${Math.floor(z / cell)}`;
    for (const v of obst) { const k = key(pos[v * 3], pos[v * 3 + 1], pos[v * 3 + 2]); let a = grid.get(k); if (!a) grid.set(k, a = []); a.push(v); }
    const near = (x, y, z) => { const cx = Math.floor(x / cell), cy = Math.floor(y / cell), cz = Math.floor(z / cell);
      for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) for (let k = -1; k <= 1; k++) { const a = grid.get(`${cx + i},${cy + j},${cz + k}`); if (!a) continue;
        for (const v of a) { const dx = pos[v * 3] - x, dy = pos[v * 3 + 1] - y, dz = pos[v * 3 + 2] - z; if (dx * dx + dy * dy + dz * dz < CLEAR * CLEAR) return true; } } return false; };
    dirs.forEach((d, i) => {
      let w = [M[0] * d[0] + M[4] * d[1] + M[8] * d[2], M[1] * d[0] + M[5] * d[1] + M[9] * d[2], M[2] * d[0] + M[6] * d[1] + M[10] * d[2]];
      const n = Math.hypot(...w); w = w.map((x) => x / n);
      let c = 0; for (const s of S) if (near(g[0] + w[0] * s, g[1] + w[1] * s, g[2] + w[2] * s)) c++;
      // floor (motion review r3): in lying clips, staff points under the floor count as clashes too (Defeat_Slump buried
      // the crescent 0.7 m deep once the standing clips were fixed); the body's own lowest point stands in for the clamp
      if (lying(clip)) { let lo = Infinity; for (let v = 0; v < h.nv; v += 7) if (wHand[v] < 0.5) lo = Math.min(lo, pos[v * 3 + 1]); const fl = Math.min(0, lo);
        const tipS = (1 - grip) * L; for (const s2 of [...S, tipS]) if (g[1] + w[1] * s2 < fl - 0.02) c++; }
      { // the axis and four lines --width m to its sides (the crescent's horns stand off the shaft line)
        const p0 = [g[0] - w[0] * grip * L, g[1] - w[1] * grip * L, g[2] - w[2] * grip * L], dd = w.map((x) => x * L);
        const a1 = Math.abs(w[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0]; let u1 = [w[1] * a1[2] - w[2] * a1[1], w[2] * a1[0] - w[0] * a1[2], w[0] * a1[1] - w[1] * a1[0]];
        const n1 = Math.hypot(...u1); u1 = u1.map((x) => x / n1); const u2 = [w[1] * u1[2] - w[2] * u1[1], w[2] * u1[0] - w[0] * u1[2], w[0] * u1[1] - w[1] * u1[0]];
        let hit = false;
        for (const [o1, o2] of [[0, 0], [WID, 0], [-WID, 0], [0, WID], [0, -WID]]) { if (hit) break; const ps = p0.map((x, k) => x + u1[k] * o1 + u2[k] * o2);
          for (let t = 0; t < wingTris.length; t += 3) if (segTri(ps, dd, pos, wingTris[t], wingTris[t + 1], wingTris[t + 2])) { hit = true; break; } }
        if (hit) { score[i].wing++; score[i].per[clip + "(wing)"] = (score[i].per[clip + "(wing)"] || 0) + 1; } }
      const sc = score[i]; sc.clash += c; sc.per[clip] = (sc.per[clip] || 0) + c;
      if (!lying(clip)) { const wt = UPW[clip] ?? 0.5; sc.up += wt * (1 - w[1]) / 2; sc.upW += wt; }
    });
  }
}
const total = (s) => s.up / s.upW + 0.02 * s.clash;
const tilt = (s) => Math.acos(1 - 2 * s.up / s.upW) * 180 / Math.PI;
// the trade-off: at each clash budget, the most upright direction
for (const cap of [0, 5, 10, 20, 30, 50, 80]) {
  const ok = dirs.map((d, i) => i).filter((i) => score[i].clash <= cap && score[i].wing === 0).sort((a, b) => tilt(score[a]) - tilt(score[b]));
  if (!ok.length) { console.log(`clash<=${cap}: none`); continue; }
  const i = ok[0], s = score[i];
  console.log(`(no wing hit) clash<=${cap}: dir ${dirs[i].map((x) => x.toFixed(3)).join(",")} tilt ${tilt(s).toFixed(0)} deg clash ${s.clash}  ` + Object.entries(s.per).filter(([, c]) => c).map(([k, c]) => `${k}:${c}`).join(" "));
}
for (let e = 0; e < evals.length; e++) { const s = score[e]; console.log(`eval ${dirs[e].map((x) => x.toFixed(3)).join(",")} tilt ${tilt(s).toFixed(0)} deg clash ${s.clash} wing-frames ${s.wing}  ` + Object.entries(s.per).filter(([, c]) => c).map(([k, c]) => `${k}:${c}`).join(" ")); }
console.log("-- ranked by total:");
const order = dirs.map((d, i) => i).sort((a, b) => total(score[a]) - total(score[b]));
for (const i of order.slice(0, TOP)) {
  const s = score[i], d = dirs[i];
  console.log(`dir ${d.map((x) => x.toFixed(3)).join(",")}  total ${total(s).toFixed(3)}  tilt-from-up ${(Math.acos(1 - 2 * s.up / s.upW) * 180 / Math.PI).toFixed(0)} deg (weighted)  clash ${s.clash}  ` +
    Object.entries(s.per).filter(([, c]) => c).map(([k, c]) => `${k}:${c}`).join(" "));
}
