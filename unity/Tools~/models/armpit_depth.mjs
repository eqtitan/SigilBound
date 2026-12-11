// How far under the shoulder joint is each arm one surface with the ribs? On a FINISHED hero (any HD GLB), where the raw body is
// gone: in the rest pose, the lowest point of the line on the skin where the arm's bones hand over to the trunk's.
//   node armpit_depth.mjs HERO|FILE.glb ... | --all
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url"; import { loadHero, skin } from "./tear_check.mjs";
const here = path.dirname(fileURLToPath(import.meta.url)), hd = path.join(here, "heroes_hd"); let a = process.argv.slice(2);
if (a[0] === "--all") a = fs.readdirSync(hd).filter((f) => /_HD\.glb$/.test(f)).map((f) => path.join(hd, f));
const rows = [];
for (const f of a) {
  const file = f.endsWith(".glb") ? f : path.join(hd, `SB_Hero_${f}_HD.glb`), id = path.basename(file).replace(/SB_Hero_|_HD\.glb/g, "");
  try {
    const h = loadHero(file), r = skin(h, null, 0), P = r.pos, jn = h.joints.map((i) => h.names[i]); let top = 0; for (let v = 0; v < h.nv; v++) top = Math.max(top, P[v * 3 + 1]);
    const out = [];
    for (const s of "lr") {
      const arm = jn.map((n) => new RegExp(`^(upperarm|lowerarm|hand|thumb|index|middle|ring|pinky).*_${s}$`).test(n)), trunk = jn.map((n) => /^(pelvis|spine|clavicle)/.test(n));
      const W = r.world[h.names.indexOf("upperarm_" + s)], q = [W[12], W[13], W[14]], A = new Float64Array(h.nv), B = new Float64Array(h.nv);
      for (let v = 0; v < h.nv; v++) for (let k = 0; k < 4; k++) { const j = h.J[v * 4 + k], w = h.W[v * 4 + k]; if (arm[j]) A[v] += w; if (trunk[j]) B[v] += w; }
      const d = [];
      for (let t = 0; t < h.I.length; t += 3) { const vs = [h.I[t], h.I[t + 1], h.I[t + 2]]; for (let e = 0; e < 3; e++) { const u = vs[e], w = vs[(e + 1) % 3], x = A[u] - B[u], y = A[w] - B[w]; if (A[u] + B[u] < 0.5 || A[w] + B[w] < 0.5 || x * y >= 0) continue; const m = x / (x - y); d.push([0, 1, 2].map((c) => P[u * 3 + c] + m * (P[w * 3 + c] - P[u * 3 + c]) - q[c])); } }
      d.sort((m, n) => m[1] - n[1]); out.push(d.length ? { drop: -d[Math.floor(d.length * 0.02)][1] * 100, far: Math.max(...d.map((m) => Math.hypot(...m))) * 100, n: d.length } : null);
    }
    rows.push({ id, out, top });
  } catch (e) { rows.push({ id, err: e.message.slice(0, 60) }); }
}
for (const r of rows) console.log(r.err ? `${r.id} ERR ${r.err}` : `${r.id.padEnd(12)} top ${r.top.toFixed(2)}  ` + r.out.map((o, i) => `${"LR"[i]} ${o ? `drop ${o.drop.toFixed(1)} far ${o.far.toFixed(1)} n ${o.n}` : "-"}`).join("  "));
