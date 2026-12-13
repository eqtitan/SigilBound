// Closes a regenerated hero's open hand round the shaft it holds, by bending the hero's OWN fingers (hero pipeline, P2).
// i3d_rig skins a whole hand to hand_l/r, so the game's HandGrip (which curls the finger bones) moves nothing and the
// fingers hang open beside the weapon (Odo, Brega, Nettle). A separate fist part left a seam and swung off the wrist
// (Kettle). Here the finger strip past the knuckle line is wound round the shaft's axis in the bind pose: its middle
// line keeps its length, its thickness stays, the hand stays one skin, and no bone or clip changes.
//   node fist_wrap.mjs IN.glb OUT.glb [--side r] [--knuckle 0.13] [--shaft 0.038] [--half 0.04] [--stretch 1.3]
//        [--thumb-from D] [--thumb-drop 0.02] [--thumb-in 0.05] [--thumb-below 0.045] [--taper 0.35] [--check]
//   --knuckle   metres from the hand joint along the hand to the line where the fingers start to bend
//   --shaft     radius the held item is narrowed to at the grip (never widened); it blends back to its own over --taper m
//   --half      half the thickness of a finger            --stretch   lengthens the fingers (short generated fingers)
//   --thumb-from  where the thumb starts across the hand, metres along the shaft from the hand joint (default 0.12)
//   --thumb-below  skin is thumb only when lower than this above the shaft's centre (index finger left as spikes: lower it)
//   --thumb-drop / --thumb-in  the thumb tip moves down past the shaft and this far round under it, toward the finger tips
//   --bar       no item in this hand (a shield hand): close it on an unseen grip bar across the palm (--bar-drop metres under it)
//   --seat      the fingers are curled already (Silas): move the item into the curl, --knuckle M along the hand and --half M under the
//               hand's middle line, narrow it to --shaft, and leave every finger as it is (winding curled fingers made spikes)
//   --force     go on though the shaft lies more than 45 degrees off the knuckle line (Lune 81: the fingers closed beside it)
//   --check     measure only, exit 1 on an open hand: the fingers must reach at least 110 degrees round the shaft AND no
//               finger skin may stand more than 9 cm off its surface. Measured (2026-12-10): open Odo 88 / 12.8, Brega 94 /
//               13.8, Stormbearer 84 / 9.7; closed Odo 141 / 8.1. A hand whose fingers have their own weights (kit heroes)
//               is closed by the game (HandGrip) and is not judged. It cannot see a torn or badly shaped fist: look.
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
const argv = process.argv.slice(2), opt = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? (isNaN(+argv[i + 1]) ? argv[i + 1] : +argv[i + 1]) : d; };
const src = argv[0], CHECK = argv.includes("--check"), dst = CHECK ? null : argv[1], side = opt("--side", "r");
const KN = opt("--knuckle", 0.13), RS = opt("--shaft", 0.038), HALF = opt("--half", 0.04), ST = opt("--stretch", 1.3);
const TF = opt("--thumb-from", 0.12), TD = opt("--thumb-drop", 0.02), TI = opt("--thumb-in", 0.05), TB = opt("--thumb-below", 0.045), TAPER = opt("--taper", 0.35);
const add = (a, b, k = 1) => [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const sub = (a, b) => add(a, b, -1), len = (a) => Math.hypot(...a), unit = (a) => a.map((x) => x / len(a));
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const ss = (x, a, b) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const h = loadAll(src), world = skin(h, null, 0).world, jp = (n) => { const m = world[h.names.indexOf(n)]; return [m[12], m[13], m[14]]; };
const at = (v) => [h.P[v * 3], h.P[v * 3 + 1], h.P[v * 3 + 2]];
let fingerOwn = 0; const hand = [], prop = [], bone = "hand_" + side;
for (let v = 0; v < h.nv; v++) {
  let b = 0; for (let k = 1; k < 4; k++) if (h.W[v * 4 + k] > h.W[v * 4 + b]) b = k;
  const nm = h.names[h.joints[h.J[v * 4 + b]]]; if (new RegExp("^(index|middle|ring|pinky)_.*_" + side + "$").test(nm)) fingerOwn++;
  if (nm !== bone) continue;
  (h.UV[v * 2] > 0.667 ? prop : hand).push(v);
}
if (fingerOwn > 60) { console.log("fist_wrap: the fingers have their own weights: the game closes them (HandGrip)"); process.exit(0); }
const BAR = argv.includes("--bar");
if (!prop.length && !BAR) { console.error("no held item on " + bone); process.exit(2); }
const O = jp(bone), along = unit(sub(O, jp("lowerarm_" + side)));
// the shaft's axis: centres of two sections of the item, 10 cm either side of the hand along the knuckle line
const kl = unit(sub(jp("index_01_" + side), jp("pinky_01_" + side)));
const sec = (t) => { const s = prop.map(at).filter((p) => Math.abs(dot(sub(p, O), kl) - t) < 0.05); if (s.length < 4) return null;
  return [0, 1, 2].map((k) => (Math.min(...s.map((p) => p[k])) + Math.max(...s.map((p) => p[k]))) / 2); };
const UP = [0, 1, 0], barAt = (t) => add(add(add(O, along, KN), kl, t), UP, -opt("--bar-drop", RS + HALF));   // --bar: a grip bar across the palm
const s0 = BAR ? barAt(-0.02) : sec(-0.02), s1 = BAR ? barAt(0.14) : sec(0.14); if (!s0 || !s1) { console.error("no shaft beside the hand"); process.exit(2); }
const D = unit(sub(s1, s0)), A = unit(sub(along, D.map((x) => x * dot(along, D))));
const off = Math.acos(Math.min(1, Math.abs(dot(D, kl)))) * 180 / Math.PI;
if (off > 45 && !argv.includes("--force")) { console.error(`fist_wrap: the shaft lies ${off.toFixed(0)} degrees off the knuckle line: the fingers would close beside it (Lune, 81 degrees). Aim the item along the fist first (accessory_attach --aim)`); process.exit(3); }
let N = cross(D, A); if (dot(N, sub(jp("thumb_02_" + side), O)) > 0) N = N.map((x) => -x);   // N: out of the back of the hand
const fr = (p) => { const q = sub(p, O); return [dot(q, A), dot(q, N), dot(q, D)]; };   // along the fingers, up, along the shaft
const back = (a, n, d) => add(add(add(O, A, a), N, n), D, d);
for (let i = hand.length - 1; i >= 0; i--) if (Math.abs(fr(at(hand[i]))[2]) > 0.35) prop.push(...hand.splice(i, 1));   // item vertices on the atlas border
const C0 = fr(s0), F = new Map(); for (const v of [...hand, ...prop]) F.set(v, fr(at(v)));
const isThumb = (f) => f[2] > TF && f[0] < KN + 0.045 && f[1] < C0[1] + TB;
const near = prop.filter((v) => Math.abs(F.get(v)[2]) < 0.1), rad = (c) => { const r = near.map((v) => Math.hypot(F.get(v)[0] - c[0], F.get(v)[1] - c[1])).sort((x, y) => x - y); return r[r.length >> 1]; };
function reach(pos) {   // degrees round the shaft from straight above it to the far finger tips (90th percentile)
  const p2 = BAR ? [[C0[0] - RS, C0[1] - RS], [C0[0] + RS, C0[1] + RS]] : prop.filter((v) => Math.abs(pos(v)[2]) < 0.1).map(pos), c = [0, 1].map((k) => (Math.min(...p2.map((p) => p[k])) + Math.max(...p2.map((p) => p[k]))) / 2);
  const ang = hand.map(pos).filter((p) => p[0] > c[0] && !isThumb(p)).map((p) => Math.atan2(p[0] - c[0], p[1] - c[1]) * 180 / Math.PI).sort((a, b) => a - b);
  const rs = p2.map((p) => Math.hypot(p[0] - c[0], p[1] - c[1])).sort((a, b) => a - b)[p2.length >> 1];
  const g = hand.filter((v) => !isThumb(F.get(v))).map(pos).filter((p) => p[0] > c[0]).map((p) => Math.hypot(p[0] - c[0], p[1] - c[1]) - rs).sort((a, b) => a - b);
  return { deg: Math.round(ang[Math.floor(ang.length * 0.9)] ?? 0), gap: (g[Math.floor(g.length * 0.95)] ?? 0) * 100, c };
}
const open = (m) => m.deg < 110 || m.gap > 9;
const before = reach((v) => F.get(v));
console.log(`fist_wrap: ${hand.length} hand and ${prop.length} item vertices; shaft ${off.toFixed(0)} degrees off the knuckle line, radius ${((BAR ? RS : rad(C0)) * 100).toFixed(1)} cm, centre ${(C0[0] * 100).toFixed(1)} cm along the hand; fingers reach ${before.deg} degrees round it, tips ${before.gap.toFixed(1)} cm off it (${open(before) ? "OPEN" : "closed"})`);
if (CHECK) process.exit(open(before) ? 1 : 0);
// the fingers' middle line: height of the strip's centre at 5 distances past the knuckles
const fing = hand.filter((v) => F.get(v)[0] > KN && !isThumb(F.get(v))), end = Math.max(...fing.map((v) => F.get(v)[0] - KN));
const mid = []; for (let i = 0; i <= 4; i++) { const t = end * i / 4, y = hand.filter((v) => !isThumb(F.get(v)) && Math.abs(F.get(v)[0] - KN - t) < end / 6).map((v) => F.get(v)[1]).sort((a, b) => a - b); mid.push(y.length ? (y[Math.floor(y.length * 0.08)] + y[Math.floor(y.length * 0.92)]) / 2 : mid[i - 1]); }
const midAt = (s) => { const x = Math.min(3.999, Math.max(0, s / end * 4)), i = Math.floor(x); return mid[i] + (mid[i + 1] - mid[i]) * (x - i); };
const R = RS + HALF, C = [KN, mid[0] - R], out = new Map(), SEAT = argv.includes("--seat");
for (const v of SEAT ? [] : fing) {
  const [a, n, d] = F.get(v), s = a - KN, q = n - midAt(s), th = s * ST / R, r = Math.max(RS + 0.002, R + q);
  out.set(v, { p: [C[0] + Math.sin(th) * r, C[1] + Math.cos(th) * r, d], th });
}
for (const v of SEAT ? [] : hand) { const f = F.get(v); if (!isThumb(f)) continue; const k = ss(f[0], KN - 0.11, KN); let p = [f[0] + TI * k, f[1] - TD * k];
  const dx = p[0] - C[0], dy = p[1] - C[1], r = Math.hypot(dx, dy), lim = RS + 0.004 + 0.3 * Math.max(0, r - RS) ;   // never inside the shaft
  if (r < lim) p = [C[0] + dx / r * lim, C[1] + dy / r * lim]; out.set(v, { p: [...p, f[2]], th: 0 }); }
// UV-seam copies of one point move together, also when a copy's top weight is the forearm's (an open edge otherwise)
const key = (v) => at(v).map((x) => Math.round(x * 5000)).join(), twin = new Map(); for (const [v, o] of out) { const k = key(v), q = twin.get(k); if (!q || o.th > q.th) twin.set(k, o); }
const props = new Set(prop); for (let v = 0; v < h.nv; v++) { if (props.has(v)) continue; const o = twin.get(key(v)); if (o) out.set(v, o); }
const r0 = BAR ? RS : rad(C0), kMin = Math.min(1, RS / r0);
for (const v of prop) { const f = F.get(v), k = kMin + (1 - kMin) * ss(f[2], 0.12, 0.12 + TAPER); out.set(v, { p: [C[0] + (f[0] - C0[0]) * k, C[1] + (f[1] - C0[1]) * k, f[2]], th: 0 }); }
const after = reach((v) => out.get(v)?.p || F.get(v));
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((x, y) => y.getAttribute("POSITION").getCount() - x.getAttribute("POSITION").getCount())[0];
const P = prim.getAttribute("POSITION"), NR = prim.getAttribute("NORMAL"), e = [0, 0, 0];
if (P.getCount() !== h.nv) { console.error("several primitives: run before the mesh is split"); process.exit(2); }
P.getElement(hand[0], e); if (len(sub(e, at(hand[0]))) > 1e-3) { console.error("positions are not in metres: run before quantising"); process.exit(2); }
for (const [v, o] of out) {
  P.setElement(v, back(...o.p));
  if (NR && o.th) { NR.getElement(v, e); const a = dot(e, A), n = dot(e, N), d = dot(e, D), c = Math.cos(o.th), s = Math.sin(o.th); NR.setElement(v, unit(add(add(A.map((x) => x * (a * c + n * s)), N, n * c - a * s), D, d))); }
}
await io.write(dst, doc);
console.log(`fist_wrap: ${SEAT ? "item seated in the curled fingers" : fing.length + " finger vertices wrapped"}, shaft ${(r0 * 100).toFixed(1)} -> ${(r0 * kMin * 100).toFixed(1)} cm, item moved ${((C[0] - C0[0]) * 100).toFixed(1)}, ${((C[1] - C0[1]) * 100).toFixed(1)} cm; fingers now reach ${after.deg} degrees, tips ${after.gap.toFixed(1)} cm off it`);
