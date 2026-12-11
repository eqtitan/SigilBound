// Which heroes pinch an elbow in their own strike and cast clips (lesson "no twist bones": the shared Sword_Attack rolls the
// forearm up to 168 degrees, and without twist bones the sleeve or arm folds to a strap at the elbow). Per hero without
// lowerarm_twist bones and per side: the spread of the vertices shared by upper arm and forearm (each over 25%), thinnest
// moment of the clips against rest. 0.47 is Morwenna, whose elbow read as a thread in a real build; treat under 0.5 as a
// candidate and LOOK at it (a wide sleeve or a pauldron can hide it). Fix: forearm_twist.mjs HERO, as a build's last step.
//
//   node elbow_sweep.mjs [--md OUT.md]
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs";
const here = path.dirname(fileURLToPath(import.meta.url)), hd = path.join(here, "heroes_hd"), LIMIT = 0.5;
const clips = Object.fromEntries(fs.readFileSync(path.join(here, "clipcheck.txt"), "utf8").split(/\r?\n/).filter(Boolean).map((l) => { const [a, ...b] = l.split(" "); return [a, b]; }));
const data = fs.readFileSync(path.join(here, "../../Assets/Sigilbound/Core/GameData.cs"), "utf8"), rar = {};
for (const m of data.matchAll(/"([a-z]+)"[^\r\n]*?Rarity\.(\w+)/g)) rar[m[1]] ||= m[2];
const rows = [];
for (const f of fs.readdirSync(hd).filter((x) => /_HD\.glb$/.test(x))) {
  const id = f.replace("SB_Hero_", "").replace("_HD.glb", ""); let h; try { h = loadHero(path.join(hd, f)); } catch { continue; }
  if (h.names.includes("lowerarm_twist_01_r")) continue;
  const jn = h.joints.map((i) => h.names[i]); let best = [1, "", ""], any = false;
  for (const s of ["r", "l"]) {
    const up = jn.indexOf("upperarm_" + s), lo = jn.indexOf("lowerarm_" + s), E = []; if (up < 0 || lo < 0) continue;
    for (let v = 0; v < h.nv; v++) { let a = 0, b = 0; for (let q = 0; q < 4; q++) { if (h.J[v * 4 + q] === up) a += h.W[v * 4 + q]; if (h.J[v * 4 + q] === lo) b += h.W[v * 4 + q]; } if (a > 0.25 && b > 0.25) E.push(v); }
    if (E.length < 12) continue; any = true;
    const size = (p) => { const c = [0, 0, 0]; for (const v of E) for (let k = 0; k < 3; k++) c[k] += p[v * 3 + k] / E.length; return Math.sqrt(E.reduce((t, v) => t + (p[v * 3] - c[0]) ** 2 + (p[v * 3 + 1] - c[1]) ** 2 + (p[v * 3 + 2] - c[2]) ** 2, 0) / E.length); };
    const r = size(skin(h, null, 0).pos);
    for (const c of (clips[id] || []).filter((x) => /Sword_Attack|Punch|Spear|Ult|Spell|Pistol/.test(x))) for (let t = 0.05; t < 1; t += 0.1) { const q = size(skin(h, c, t).pos) / r; if (q < best[0]) best = [q, c, s]; }
  }
  if (any) rows.push({ id, rarity: rar[id] || "?", k: best[0], clip: best[1], side: best[2] });
}
rows.sort((a, b) => a.k - b.k); const bad = rows.filter((r) => r.k < LIMIT), order = ["Mythical", "Mythic", "Legendary", "Epic", "Rare", "Common"], by = {};
for (const r of bad) (by[r.rarity] ||= []).push(r);
const keys = Object.keys(by).sort((a, b) => order.indexOf(a) - order.indexOf(b)), head = `${bad.length} of ${rows.length} heroes without twist bones fold an elbow to under ${LIMIT * 100}% of its rest size`;
console.log(head); for (const k of keys) console.log(`${k} ${by[k].length}: ${by[k].map((r) => `${r.id} ${r.k.toFixed(2)}`).join(", ")}`);
const i = process.argv.indexOf("--md");
if (i > 0) fs.writeFileSync(process.argv[i + 1], `# Elbow pinch across the roster\n\n${head} (\`elbow_sweep.mjs\`; offline, so candidates only).\n\n` + keys.map((k) => `## ${k} (${by[k].length})\n\n| Hero | Thinnest | Clip | Arm |\n|---|---|---|---|\n` + by[k].map((r) => `| ${r.id} | ${r.k.toFixed(2)} | ${r.clip} | ${r.side} |`).join("\n") + "\n").join("\n"));
