// The direction a hero's chain leaves the hand at bind, in the hand's own frame (f = hand -> middle_01, b = index_01 -
// pinky_01 made square to f, n = f x b), as chain_set.py's CHAIN[...]["dir"]. The spring keeps a chain within MaxAngle of
// this direction, so a clip must aim THIS vector, not another hero's grip (Ysolde 40 deg, Dorian 60 deg).
//   node chainkit/grip_frame.mjs HERO [--glb FILE]
import fs from "fs"; import path from "path"; import { fileURLToPath } from "url";
import { weaponsOf } from "./lib.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url));
const hero = process.argv[2], gi = process.argv.indexOf("--glb");
const file = gi > 0 ? process.argv[gi + 1] : path.join(HERE, "..", "heroes_hd", `SB_Hero_${hero}_HD.glb`);
const b = fs.readFileSync(file), j = JSON.parse(b.slice(20, 20 + b.readUInt32LE(12)));
const mul = (A, B) => { const C = new Array(16).fill(0); for (let r = 0; r < 4; r++) for (let c = 0; c < 4; c++) for (let k = 0; k < 4; k++) C[c * 4 + r] += A[k * 4 + r] * B[c * 4 + k]; return C; };
const local = (n) => { if (n.matrix) return n.matrix; const [x, y, z, w] = n.rotation || [0, 0, 0, 1], [sx, sy, sz] = n.scale || [1, 1, 1], t = n.translation || [0, 0, 0];
  return [(1 - 2 * (y * y + z * z)) * sx, 2 * (x * y + z * w) * sx, 2 * (x * z - y * w) * sx, 0, 2 * (x * y - z * w) * sy, (1 - 2 * (x * x + z * z)) * sy, 2 * (y * z + x * w) * sy, 0, 2 * (x * z + y * w) * sz, 2 * (y * z - x * w) * sz, (1 - 2 * (x * x + y * y)) * sz, 0, t[0], t[1], t[2], 1]; };
const par = {}; j.nodes.forEach((n, i) => (n.children || []).forEach((c) => (par[c] = i)));
const W = (i) => (par[i] === undefined ? local(j.nodes[i]) : mul(W(par[i]), local(j.nodes[i])));
const P = (name) => { const i = j.nodes.findIndex((n) => n.name === name); if (i < 0) throw new Error("no node " + name); const m = W(i); return [m[12], m[13], m[14]]; };
const sub = (a, c) => a.map((v, k) => v - c[k]), dot = (a, c) => a[0] * c[0] + a[1] * c[1] + a[2] * c[2], nrm = (a) => { const l = Math.hypot(...a); return a.map((v) => v / l); };
const cross = (a, c) => [a[1] * c[2] - a[2] * c[1], a[2] * c[0] - a[0] * c[2], a[0] * c[1] - a[1] * c[0]];
for (const w of weaponsOf(hero)) {
  if (w.hand === "-") continue; const s = w.hand;
  const bones = j.nodes.map((n) => n.name).filter((n) => new RegExp(`^sb_${w.group}_\\d+$`).test(n || "")).sort((a, c) => +a.split("_")[2] - +c.split("_")[2]);
  const f = nrm(sub(P("middle_01_" + s), P("hand_" + s))); let bl = sub(P("index_01_" + s), P("pinky_01_" + s)); bl = nrm(sub(bl, f.map((v) => v * dot(bl, f))));
  const n = cross(f, bl), d = nrm(sub(P(bones[bones.length - 1]), P(bones[0])));
  console.log(`${hero} ${w.kind} hand_${s} ${bones[0]}..${bones[bones.length - 1]}: dir n ${dot(d, n).toFixed(3)} f ${dot(d, f).toFixed(3)} b ${dot(d, bl).toFixed(3)}`);
}
