// Shield aim (owner, 2026-12-05): prints the bind-pose direction (Blender coords) on lowerarm_l
// that faces straight out from the body, level and square to the forearm, in a clip (default Idle_Loop at 0.3), for
// accessory_attach.py --shield-out ITEM=X,Y,Z.   node _shield_out.mjs heroes_hd/SB_Hero_<id>_HD.glb [clip] [u]
import { loadHero, skin } from "./tear_check.mjs";
const [file, clip = "Idle_Loop", u = "0.3"] = process.argv.slice(2);
const h = loadHero(file); const ji = (n) => h.names.indexOf(n);
const la = ji("lowerarm_l"), ha = ji("hand_l"), sp = ji("spine_03");
const b = skin(h, null, 0).world, w = skin(h, clip, +u).world;
const pos = (m) => [m[12], m[13], m[14]], rot = (m) => [[m[0], m[4], m[8]], [m[1], m[5], m[9]], [m[2], m[6], m[10]]];
const sub = (a, c) => a.map((x, i) => x - c[i]), dot = (a, c) => a.reduce((s, x, i) => s + x * c[i], 0), nrm = (a) => { const l = Math.hypot(...a); return a.map(x => x / l); };
const mv = (M, v) => M.map(r => dot(r, v)), tr = (M) => [0, 1, 2].map(i => M.map(r => r[i]));
const A = pos(w[la]), B = pos(w[ha]), C = pos(w[sp]); const ax = nrm(sub(B, A)); const mid = A.map((x, i) => (x + B[i]) / 2);
let lat = sub(mid, [C[0], mid[1], C[2]]); lat[1] = 0; lat = sub(lat, ax.map(x => x * dot(lat, ax))); lat = nrm(lat);   // horizontal, away from the body, square to the forearm
const nb = nrm(mv(rot(b[la]), mv(tr(rot(w[la])), lat)));   // into the bone's frame, then to bind
const bl = [nb[0], -nb[2], nb[1]];   // glTF (y up, +z front) -> Blender (z up, -y front)
console.log(bl.map(x => x.toFixed(3)).join(","));
