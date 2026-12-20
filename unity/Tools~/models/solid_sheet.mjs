// P1 Solids review sheet (docs/sigilbound/art/HERO_PIPELINE.md): matched BEFORE / AFTER rows of a hero for the
// independent reviewer and the owner. Rows: the idle from all twelve P1 views, then a battle-camera and back frame of
// each motion clip given; every BEFORE row is followed by its AFTER row (same pose, same camera). See-through pixels
// MAGENTA (solid_check.mjs rule), and in an AFTER cell new silhouette (background in BEFORE: webbing between parts, a
// bulge) CYAN - the independent review of Odo's first pass asked for it; the bar under a cell is its see-through share (green < 0.3%, amber < 1.5%, red).
//
//   node solid_sheet.mjs HERO BEFORE.glb AFTER.glb OUT.png [--clips Jog_Fwd_Loop:0.4,Punch_Cross:0.4,...] [--size N] [--no-tint]
//   (default clips: the run, the hero's first strike in clipcheck.txt, Hit_Kneel and Death01)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { PNG } from "pngjs";
import { checkSolid, VIEWS } from "./solid_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const argv = process.argv.slice(2);
const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const vals = new Set(["--clips", "--size"].map(opt).filter(Boolean));
const [hero, before, after, out] = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
const S = +(opt("--size") || 220);
// --no-tint: no cyan on new silhouette. Use it for a REGENERATED hero: its shape differs from the old model everywhere,
// and the tint then hides the dark parts of the new model (independent review of the regenerated Odo, 2026-12-05).
const TINT = !argv.includes("--no-tint");
let clips = opt("--clips") ? opt("--clips").split(",") : null;
if (!clips) {
  const line = (fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(" ")[0] === hero) || "").split(" ").slice(1);
  const strike = line.find((c) => /Punch_Cross|Sword_Attack|Spear_Thrust|Punch_Jab|Spell_Simple_Shoot/.test(c)) || "Sword_Attack";
  clips = ["Jog_Fwd_Loop:0.4", `${strike}:0.4`, "Hit_Kneel:0.5", "Death01:0.45"];
}
// stage the two GLBs under the hero's name so the albedo is found (solid_check reads SB_Hero_<id>_HD_albedo.jpg)
const rows = [];
const run = (file, o) => checkSolid(file, { sheet: true, size: S, ...o });
const all = Object.keys(VIEWS);
const pair = (o) => { const b = run(before, o); const fits = Object.fromEntries(b.cells.map(({ v, r }) => [v, r.fit])); return [b, run(after, { ...o, fits })]; };
rows.push(...pair({ views: all }));
const mv = ["battle_l", "battle_r", "back", "front", "q_bl", "under"];
for (const c of clips) { const [clip, u] = c.split(":"); rows.push(...pair({ views: mv, clip, u: +(u ?? 0.4) })); }
const cols = all.length, bar = 6, gap = 4;
const img = new PNG({ width: cols * S, height: rows.length * (S + bar) + (rows.length / 2) * gap });
img.data.fill(255);
let oy = 0; const grown = [];
rows.forEach((res, ri) => {
  res.cells.forEach(({ v, r }, c) => {
    const ox = c * S, prev = ri % 2 ? rows[ri - 1].cells[c].r.mask : null;
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
      const o = ((oy + y) * img.width + ox + x) * 4, q = (y * S + x) * 3;
      let R = r.rgb[q], G = r.rgb[q + 1], B = r.rgb[q + 2];
      // AFTER cell: silhouette that was background in BEFORE (new surface: webbing, bulges) is tinted CYAN
      // silhouette masks (any face), not colours: a pale texel renders pure white
      if (TINT && prev && !prev[q / 3] && r.mask[q / 3]) { R = R * 0.35; G = G * 0.35 + 165; B = B * 0.35 + 165; grown[ri] = (grown[ri] || 0) + 1; }
      img.data[o] = R; img.data[o + 1] = G; img.data[o + 2] = B; img.data[o + 3] = 255;
    }
    const p = res.per[v], col = p < 0.3 ? [40, 170, 60] : p < 1.5 ? [230, 160, 20] : [220, 30, 30], w = Math.max(2, Math.min(S, Math.round(S * Math.min(1, p / 5))));
    for (let y = 0; y < bar; y++) for (let x = 0; x < S; x++) { const o = ((oy + S + y) * img.width + ox + x) * 4, on = x < w; img.data[o] = on ? col[0] : 235; img.data[o + 1] = on ? col[1] : 235; img.data[o + 2] = on ? col[2] : 235; img.data[o + 3] = 255; }
    for (let y = 0; y < S; y++) { const o = ((oy + y) * img.width + ox) * 4; img.data[o] = img.data[o + 1] = img.data[o + 2] = 205; }
    // BEFORE rows get a grey tab top-left, AFTER rows a green one
    const tab = ri % 2 ? [40, 170, 60] : [150, 150, 150];
    for (let y = 2; y < 12; y++) for (let x = 2; x < 12; x++) { const o = ((oy + y) * img.width + ox + x) * 4; img.data[o] = tab[0]; img.data[o + 1] = tab[1]; img.data[o + 2] = tab[2]; }
  });
  oy += S + bar + (ri % 2 ? gap : 0);
});
fs.writeFileSync(out, PNG.sync.write(img));
const label = ["idle (12 views)", ...clips.map((c) => c + " (battle L, battle R, back, front, 3/4 back, under)")];
console.log(`${hero} sheet ${out}: rows in pairs BEFORE (grey tab) / AFTER (green tab):`);
label.forEach((l, i) => console.log(`  pair ${i + 1}: ${l}  worst ${rows[i * 2].worst}% -> ${rows[i * 2 + 1].worst}%, new silhouette ${grown[i * 2 + 1] || 0} px (cyan)`));
console.log(`  views of pair 1: ${all.join(", ")}`);
