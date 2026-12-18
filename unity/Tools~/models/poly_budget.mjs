// Rarity triangle bands audit (owner decision 2026-12-03: per-rarity LOD0 bands; MODEL_STANDARD section 5a).
// Reads what prepare-models shipped in Assets/StreamingAssets/Models/heroes_hd (run `node prepare-models.mjs` first, L001):
//   LOD0  the shipped mesh's triangles (the SBL1 header's full index count; the welded GLB for a hero without a LOD1)
//   LOD1  / LOD2  the SBL1 files' triangles (a hero without a LOD2 draws its LOD1, Core.HdLodRule)
//   tex   the albedo KTX2's width x height (normal and mask ship at the same size; AO is 256)
// and the rarity from Core/GameData.cs, then compares each hero with the bands in rarity_bands.json (the same file
// Tests~/PolyBandTests.cs reads). Writes docs/sigilbound/art/POLY_BUDGET_AUDIT.csv and prints the table and summary.
// Usage: node poly_budget.mjs [--csv OUT] [--md]   (--md prints the markdown table used in POLY_BUDGET_AUDIT.md)
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const UNITY = path.join(HERE, "..", "..");
const HD = path.join(UNITY, "Assets", "StreamingAssets", "Models", "heroes_hd");
const REPO = path.join(UNITY, "..");
const argv = process.argv.slice(2);
const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
const csvOut = opt("--csv") || path.join(REPO, "docs", "sigilbound", "art", "POLY_BUDGET_AUDIT.csv");

const bands = JSON.parse(fs.readFileSync(path.join(HERE, "rarity_bands.json"), "utf8"));
const gd = fs.readFileSync(path.join(UNITY, "Assets", "Sigilbound", "Core", "GameData.cs"), "utf8");
const rarity = {};
for (const m of gd.matchAll(/Id = "([a-z]+)", Name = "[^"]*", Rarity = Rarity\.(\w+)/g)) rarity[m[1]] = m[2];
for (const m of gd.matchAll(/\bH\("([a-z]+)", "[^"]*", Rarity\.(\w+)/g)) rarity[m[1]] = m[2];
rarity.titan = "Titan";

if (!fs.existsSync(path.join(HD, "index.txt"))) { console.error("heroes_hd not prepared: run node prepare-models.mjs first"); process.exit(1); }
const ids = fs.readFileSync(path.join(HD, "index.txt"), "utf8").split(/\r?\n/).map((s) => s.trim()).filter(Boolean);

function sbl(id, lv) {
  const f = path.join(HD, `SB_Hero_${id}_HD_LOD${lv}.sbl`);
  if (!fs.existsSync(f)) return null;
  const b = zlib.gunzipSync(fs.readFileSync(f));
  return { full: b.readInt32LE(12) / 3, tris: b.readInt32LE(20) / 3 };
}
// Shipped GLB (.glbz = gzip of an SBZ1 pack, Core/ModelPack.cs) is awkward to unpack here; a hero without a LOD1 is
// measured from its committed GLB instead (only the Titan today, and the weld keeps every triangle).
function glbTris(id) {
  const b = fs.readFileSync(path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`));
  const json = JSON.parse(b.slice(20, 20 + b.readUInt32LE(12)).toString("utf8"));
  let t = 0;
  for (const m of json.meshes || []) for (const p of m.primitives) if ((p.mode ?? 4) === 4)
    t += (p.indices != null ? json.accessors[p.indices].count : json.accessors[p.attributes.POSITION].count) / 3;
  return t;
}
// Share of a GLB's buffer bytes that are mesh data (not animation clips or images): scales the shipped .glbz bytes
// for the mesh-size estimate (clips don't change when the mesh is decimated).
function meshShare(id) {
  const b = fs.readFileSync(path.join(HERE, "heroes_hd", `SB_Hero_${id}_HD.glb`));
  const json = JSON.parse(b.slice(20, 20 + b.readUInt32LE(12)).toString("utf8"));
  const views = new Set();
  for (const m of json.meshes || []) for (const p of m.primitives) {
    for (const a of Object.values(p.attributes)) views.add(json.accessors[a].bufferView);
    if (p.indices != null) views.add(json.accessors[p.indices].bufferView);
    for (const t of p.targets || []) for (const a of Object.values(t)) views.add(json.accessors[a].bufferView);
  }
  const img = new Set((json.images || []).map((im) => im.bufferView));
  let mesh = 0, all = 0;
  (json.bufferViews || []).forEach((v, i) => { if (img.has(i)) return; all += v.byteLength; if (views.has(i)) mesh += v.byteLength; });
  return all ? mesh / all : 1;
}
function ktx(id, map) {
  const f = path.join(HD, `SB_Hero_${id}_HD_${map}.ktx2`);
  if (!fs.existsSync(f)) return null;
  const b = fs.readFileSync(f);
  return { w: b.readUInt32LE(20), h: b.readUInt32LE(24), bytes: b.length };
}

const exc = bands.exceptions || {};
const rows = [];
for (const id of ids) {
  const r = rarity[id] || "?";
  const l1 = sbl(id, 1), l2 = sbl(id, 2);
  const lod0 = l1 ? l1.full : glbTris(id);
  const band = bands.bands[r];
  const a = ktx(id, "albedo");
  let texBytes = 0; for (const m of ["albedo", "normal", "mask"]) { const k = ktx(id, m); if (k) texBytes += k.bytes; }
  let status = "?";
  if (band) status = lod0 > band.max ? "over" : lod0 < band.min ? "under" : "in band";
  const ex = exc[id];
  const lodBytes = [1, 2].map((lv) => path.join(HD, `SB_Hero_${id}_HD_LOD${lv}.sbl`)).filter(fs.existsSync).reduce((t, f) => t + fs.statSync(f).size, 0);
  const meshBytes = fs.statSync(path.join(HD, `SB_Hero_${id}_HD.glbz`)).size * meshShare(id) + lodBytes;
  const wantTex = band ? band.texture : null;
  rows.push({
    id, rarity: r, lod0, lod1: l1 ? l1.tris : null, lod2: l2 ? l2.tris : null,
    lod1pct: l1 ? l1.tris / lod0 : null, lod2pct: l2 ? l2.tris / lod0 : null,
    tex: a ? a.w : 0, texH: a ? a.h : 0, wantTex, texBytes, status, exception: ex ? ex.why : "",
    min: band ? band.min : 0, max: band ? band.max : 0, meshBytes,
  });
}
const ORDER = { Titan: 0, Mythical: 1, Legendary: 2, Epic: 3, Rare: 4, Common: 5, "?": 6 };
rows.sort((a, b) => ORDER[a.rarity] - ORDER[b.rarity] || b.lod0 - a.lod0 || a.id.localeCompare(b.id));

const k = (n) => n == null ? "-" : (n / 1000).toFixed(1) + "k";
const pct = (x) => x == null ? "-" : Math.round(x * 100) + "%";
// CSV
const head = "id,rarity,lod0_tris,lod1_tris,lod1_pct,lod2_tris,lod2_pct,band_min,band_max,status,exception,albedo_px,band_px,tex_bytes";
fs.writeFileSync(csvOut, [head, ...rows.map((r) => [r.id, r.rarity, r.lod0, r.lod1 ?? "", r.lod1pct == null ? "" : r.lod1pct.toFixed(3),
  r.lod2 ?? "", r.lod2pct == null ? "" : r.lod2pct.toFixed(3), r.min, r.max, r.status, `"${r.exception}"`, r.tex, r.wantTex ?? "", r.texBytes].join(","))].join("\n") + "\n");

// Summary per rarity, and the APK effect of moving every hero's albedo/normal/mask to its band size. KTX2 bytes scale
// with the pixel count (x0.25 per halving, x4 per doubling), so the estimate is bytes * (band/px)^2.
const sum = {};
let apkDelta = 0, apkDown = 0, apkUp = 0, meshDown = 0, meshUp = 0;
for (const r of rows) {
  const s = sum[r.rarity] = sum[r.rarity] || { heroes: 0, in: 0, over: 0, under: 0, exc: 0, texOk: 0, texBig: 0, texSmall: 0, delta: 0, tris: 0, mesh: 0 };
  s.heroes++; s.tris += r.lod0;
  // Mesh bytes scale with the triangles: decimating to the band's top, regenerating to its floor.
  if (!r.exception && r.status === "over") { const d = r.meshBytes * (r.max / r.lod0 - 1); meshDown += d; s.mesh += d; }
  if (!r.exception && r.status === "under") { const d = r.meshBytes * (r.min / r.lod0 - 1); meshUp += d; s.mesh += d; }
  if (r.exception && r.status !== "in band") s.exc++;
  else if (r.status === "in band") s.in++; else if (r.status === "over") s.over++; else if (r.status === "under") s.under++;
  if (r.wantTex) {
    if (r.tex === r.wantTex) s.texOk++; else if (r.tex > r.wantTex) s.texBig++; else s.texSmall++;
    const d = r.texBytes * ((r.wantTex / r.tex) ** 2) - r.texBytes;
    s.delta += d; apkDelta += d; if (d < 0) apkDown += d; else apkUp += d;
  }
}
const MB = (b) => (b / 1e6).toFixed(1); // MB as the apk budget line counts them (ModelPackTests)

if (argv.includes("--md")) {
  console.log("| Hero | Rarity | LOD0 | LOD1 | LOD2 | Band | Status | Albedo px (band) |");
  console.log("|---|---|--:|--:|--:|---|---|---|");
  for (const r of rows) console.log(`| ${r.id} | ${r.rarity} | ${k(r.lod0)} | ${k(r.lod1)} (${pct(r.lod1pct)}) | ${r.lod2 == null ? "- (draws LOD1)" : `${k(r.lod2)} (${pct(r.lod2pct)})`} | ${k(r.min)}-${k(r.max)} | ${r.exception && r.status !== "in band" ? "exception" : r.status} | ${r.tex}${r.wantTex && r.wantTex !== r.tex ? ` (${r.wantTex})` : ""} |`);
  console.log();
}
console.log("rarity     heroes  in  over  under  exc  avgLOD0  tex ok/big/small  tex MB delta  mesh MB delta");
for (const r of Object.keys(sum).sort((a, b) => ORDER[a] - ORDER[b])) {
  const s = sum[r];
  console.log(`${r.padEnd(10)} ${String(s.heroes).padStart(6)} ${String(s.in).padStart(3)} ${String(s.over).padStart(5)} ${String(s.under).padStart(6)} ${String(s.exc).padStart(4)} ${k(s.tris / s.heroes).padStart(8)}  ${`${s.texOk}/${s.texBig}/${s.texSmall}`.padStart(15)}  ${MB(s.delta).padStart(6)}  ${MB(s.mesh).padStart(13)}`);
}
console.log(`textures to band sizes: ${MB(apkDown)} MB saved, ${MB(apkUp)} MB added, net ${MB(apkDelta)} MB (KTX2 bytes scale with pixels)`);
console.log(`meshes to band: decimating the over heroes to their band top saves ${MB(-meshDown)} MB, regenerating the under heroes to their floor adds ${MB(meshUp)} MB (mesh share of each .glbz plus its LOD files)`);
console.log(`need work: ${rows.filter((r) => r.status !== "in band" && !r.exception).length} of ${rows.length} heroes outside their band (exceptions: ${Object.keys(exc).join(", ") || "none"})`);
console.log(`CSV: ${path.relative(process.cwd(), csvOut)}`);
