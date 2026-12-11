// Where a finished hero's shoulder and hip joints sit inside the limbs (regen-b with regen-a, 2026-12-11; TRIPO_RIG_STANDARD
// step 5b, before any weights work or armpit repair). A joint near the top of the arm (Wynn 6 cm, Silas 4) swings the skin under
// and behind it out; a hip drawn far in front by a tunic (Wynn, Seraphine 13 cm) does the same to the thigh.
//   node joint_place.mjs HERO|FILE.glb ...
//     arm     shoulder joint above (+) or below (-) the middle of the arm, cm, 5 / 9 / 13 cm out along the arm      aim 2, look over 4.5
//     collar  collarbone slope seen from the front, degrees (+ up), against the clip library's (13.9 down)           look over 10 off
//     hip     hip joint in front of (+) or behind (-) the middle of the thigh, cm, 5 / 12 / 20 cm down               aim 2 to 8 ahead, look under -5 or over +8
// LOOK is a warning, not a failure: Nettle passes ten of ten with the shoulder 5.5 high, Ashmira with the collarbone 16 off. Wide sleeves
// and cloaks skew the middle. Known bad: Wynn's and Seraphine's first rigs, hip 13 cm ahead; Silas's, shoulder 4.5 high and hip behind.
import path from "node:path";
import { fileURLToPath } from "node:url";
import { loadHero, skin, readGlb } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), med = (a) => { const b = a.filter((x) => x !== null).sort((x, y) => x - y); return b.length ? b[b.length >> 1] : null; };
const slope = (c, u) => Math.atan2(u[1] - c[1], Math.abs(u[0] - c[0])) * 180 / Math.PI;
function library() {
  const j = readGlb(path.join(HERE, "ubc_anims.glb")), par = {}; j.nodes.forEach((n, i) => (n.children || []).forEach((c) => (par[c] = i)));
  const rot = ([x, y, z, w], v) => { const t = [2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])]; return [v[0] + w * t[0] + y * t[2] - z * t[1], v[1] + w * t[1] + z * t[0] - x * t[2], v[2] + w * t[2] + x * t[1] - y * t[0]]; };
  const pos = (nm) => { let v = [0, 0, 0]; for (let k = j.nodes.findIndex((n) => n.name === nm); k !== undefined; k = par[k]) { const n = j.nodes[k]; v = rot(n.rotation || [0, 0, 0, 1], v.map((q, m) => q * (n.scale?.[m] ?? 1))).map((q, m) => q + (n.translation?.[m] ?? 0)); } return v; };
  return slope(pos("clavicle_l"), pos("upperarm_l"));
}
const LIB = library(); let fail = 0; console.log(`library collarbone ${LIB.toFixed(1)} degrees`);
for (const a of process.argv.slice(2)) {
  const h = loadHero(a.endsWith(".glb") ? a : path.join(HERE, "heroes_hd", `SB_Hero_${a}_HD.glb`)), r = skin(h, null, 0), P = r.pos, jn = h.joints.map((i) => h.names[i]);
  const J = (n) => { const m = r.world[h.names.indexOf(n)]; return [m[12], m[13], m[14]]; };
  const share = (v, re) => { let w = 0; for (let k = 0; k < 4; k++) if (re.test(jn[h.J[v * 4 + k]])) w += h.W[v * 4 + k]; return w; };
  for (const s of ["l", "r"]) {
    const c = J("clavicle_" + s), u = J("upperarm_" + s), e = J("lowerarm_" + s), t = J("thigh_" + s), k = J("calf_" + s);
    const d = e.map((v, i) => v - u[i]), L = Math.hypot(...d), ax = d.map((v) => v / L), reA = new RegExp(`^(upperarm|clavicle)_${s}$`), reT = new RegExp(`^thigh_${s}$`);
    const arm = [0.05, 0.09, 0.13].map((q) => { let lo = 9, hi = -9; for (let v = 0; v < h.nv; v++) { const p = [0, 1, 2].map((i) => P[v * 3 + i] - u[i]), x = p[0] * ax[0] + p[1] * ax[1] + p[2] * ax[2]; if (Math.abs(x - q) > 0.012 || share(v, reA) < 0.5) continue; const y = p[1] - ax[1] * x; lo = Math.min(lo, y); hi = Math.max(hi, y); } return hi > lo ? -(lo + hi) * 50 : null; });
    const hip = [0.05, 0.12, 0.2].map((q) => { const y = t[1] - q; let lo = 9, hi = -9; for (let v = 0; v < h.nv; v++) { if (Math.abs(P[v * 3 + 1] - y) > 0.015 || share(v, reT) < 0.5) continue; lo = Math.min(lo, P[v * 3 + 2]); hi = Math.max(hi, P[v * 3 + 2]); } return hi > lo ? (t[2] - (lo + hi) / 2) * 100 : null; });   // the joint itself, not the bone line
    const sl = slope(c, u), A = med(arm), H = med(hip), bad = []; if (A === null || Math.abs(A) > 4.5) bad.push("arm"); if (Math.abs(sl - LIB) > 10) bad.push("collar"); if (H === null || H < -5 || H > 8) bad.push("hip"); if (bad.length) fail++;
    const f = (x) => x.map((v) => (v === null ? "-" : v.toFixed(1))).join(" / ");
    console.log(`${s === "l" ? path.basename(a, ".glb").padEnd(12) : "".padEnd(12)} ${s}  arm ${f(arm)}   collar ${sl.toFixed(1)}   hip ${f(hip)}   ${bad.length ? "LOOK " + bad.join("+") : "ok"}`);
  }
}
