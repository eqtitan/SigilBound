// Remodel programme ranking: visibility x quality debt, for the overUntilRemodel + under-band heroes.
import fs from "fs";
// Run from the repo root: node docs/sigilbound/art/remodels/rank.mjs (needs the rarity-band PRs on the branch).
// Optional first argument: a folder holding copies of the five inputs (when the band files are only on a branch).
const DIR = process.argv[2];
const P = {
  "GameData.cs": "unity/Assets/Sigilbound/Core/GameData.cs", "bands.json": "unity/Tools~/models/rarity_bands.json",
  "poly.csv": "docs/sigilbound/art/POLY_BUDGET_AUDIT.csv", "MODEL_AUDIT.md": "docs/sigilbound/art/MODEL_AUDIT.md",
  "tear_game.txt": "docs/sigilbound/art/tear_game.txt", "rank.json": "docs/sigilbound/art/remodels/rank.json",
};
const pathOf = k => DIR ? DIR + "/" + k : P[k];
const rd = k => fs.readFileSync(pathOf(k), "utf8");
const src = rd("GameData.cs");
const heroes = [];
const re = /(?:Id = "([a-z]+)", Name = "([^"]+)", Rarity = Rarity\.([A-Za-z]+), Element = Element\.([A-Za-z]+), Role = Role\.([A-Za-z]+))|(?:\bH\("([a-z]+)", "([^"]+)", Rarity\.([A-Za-z]+), Element\.([A-Za-z]+), Role\.([A-Za-z]+))/g;
let m;
const heroesStart = src.indexOf("public static readonly HeroDef[] Heroes =");
while ((m = re.exec(src))) {
  if (m.index < heroesStart) continue;
  const id = m[1] || m[6];
  if (id === "titan" || heroes.find(h => h.id === id)) continue;
  heroes.push({ id, name: m[2] || m[7], rarity: m[3] || m[8], element: m[4] || m[9], role: m[5] || m[10], order: heroes.length });
}
const act2 = src.match(/Act2EnemyIds =\s*\{([\s\S]*?)\};/)[1].match(/"([a-z]+)"/g).map(s => s.slice(1, -1));
const classic = heroes.slice(0, 24).map(h => h.id);
// port of Game.StageWaves enemy picks (Seeded, Trials.cs)
class Seeded { constructor(seed) { this.s = seed * 9301 + 49297; } next() { this.s = (this.s * 9301 + 49297) % 233280; return this.s / 233280; } }
const appear = {}, bossApp = {};
for (let idx = 0; idx < 90; idx++) {
  const rng = new Seeded(idx + 7);
  const pool = idx < 60 ? classic : act2;
  const boss = idx % 6 === 5, waves = boss ? 3 : 2;
  for (let w = 0; w < waves; w++) {
    const n = idx < 2 ? 2 : 3; const wave = [];
    for (let i = 0; i < n; i++) { const t = pool[Math.floor(rng.next() * pool.length)]; rng.next(); wave.push(t); }
    if (boss && w === waves - 1) { const t = pool[Math.floor(rng.next() * pool.length)]; wave[1] = t; bossApp[t] = (bossApp[t] || 0) + 1; }
    for (const t of wave) appear[t] = (appear[t] || 0) + 1;
  }
}
const bands = JSON.parse(rd("bands.json"));
const poly = {};
for (const line of rd("poly.csv").split(/\r?\n/).slice(1)) {
  if (!line) continue; const c = line.split(","); poly[c[0]] = { tris: +c[2], status: c[9] };
}
const audit = {};
for (const line of rd("MODEL_AUDIT.md").split(/\r?\n/)) {
  const a = line.match(/^(Legendary|Epic|Rare|Common)\s+([a-z]+)\s+(FAIL|ok|SKIP)(.*)$/); if (!a) continue;
  const rest = a[4];
  const num = k => { const x = rest.match(new RegExp(k + " (\\d+(?:\\.\\d+)?)")); return x ? +x[1] : 0; };
  audit[a[2]] = { verdict: a[3], i3d: /image-to-3D/.test(rest), float: num("floating pieces"), blended: num("blended props"), holes: num("holes"), noface: /no face lock/.test(rest), thigh: num("thigh L/R"), raw: rest.trim() };
}
const tear = {};
for (const line of rd("tear_game.txt").split(/\r?\n/)) { const t = line.match(/^([a-z]+) area=(\d+)/); if (t) tear[t[1]] = +t[2]; }
const starters = ["ysolde", "hask", "corvan"], starterTeam = ["pell", "odo"];
const own = { Common: 3, Rare: 3, Epic: 2, Legendary: 2.5, Mythical: 2 };
const rows = [];
for (const h of heroes) {
  const over = bands.overUntilRemodel[h.id], p = poly[h.id] || {}, a = audit[h.id] || {};
  const band = bands.bands[h.rarity] || {};
  const under = p.status === "under";
  if (!over && !under) continue;
  // visibility 0..10
  let vis = own[h.rarity] || 2;
  if (starters.includes(h.id)) vis += 5; if (starterTeam.includes(h.id)) vis += 5;
  vis += Math.min(3, (appear[h.id] || 0) / 6); vis += (bossApp[h.id] || 0) * 0.5;
  // quality debt 0..10
  let q = 0;
  const tris = over ? over.tris : p.tris;
  if (over) q += Math.min(3, (tris - band.max) / band.max * 4);
  if (under) q += Math.min(3, (band.min - tris) / band.min * 5);
  if (a.i3d) q += 2; // fused image-to-3D shell
  q += Math.min(1.5, (a.float || 0) * 0.4) + Math.min(1, (a.blended || 0) * 0.3) + Math.min(1.5, (a.holes || 0) / 12) + (a.noface ? 0.5 : 0) + (a.thigh > 2 ? 1 : 0);
  q += Math.min(1.5, (tear[h.id] || 0) / 600);
  rows.push({ ...h, kind: a.i3d ? "i3d" : "kit", list: over ? "over" : "under", tris, band: `${band.min / 1000}-${band.max / 1000}k`, appear: appear[h.id] || 0, boss: bossApp[h.id] || 0, tear: tear[h.id] ?? "", audit: a.raw || "", vis: +vis.toFixed(1), q: +q.toFixed(1), score: +(vis * q).toFixed(1) });
}
rows.sort((x, y) => y.score - x.score);
fs.writeFileSync(pathOf("rank.json"), JSON.stringify(rows, null, 1));
console.log(rows.length, "heroes ranked;", heroes.length, "in roster");
for (const r of rows) console.log([r.id, r.rarity, r.kind, r.list, r.tris, r.band, "app" + r.appear, "boss" + r.boss, "tear" + r.tear, "v" + r.vis, "q" + r.q, "s" + r.score, r.audit].join(" | "));
