// P0 batch runner (docs/sigilbound/art/HERO_PIPELINE.md): runs the P0 Solidify step over a hero list into a scratch
// folder and checks every result the same way, so a batch is judged from one table and one folder of sheets.
// Never writes heroes_hd or the repo: each hero gets <OUT>/<id>/SB_Hero_<id>_HD.glb plus its maps.
//
// Per hero:
//   1. solidify.mjs <id> heroes_hd/SB_Hero_<id>_HD.glb <OUT>/<id>    (skipped with --check-only: <OUT>/<id> must exist)
//   2. solid_check rule, BEFORE (shipped) and AFTER: worst view %, open boundary cm
//   3. tear_check on AFTER against the hero's accepted line (docs/sigilbound/art/tear_baseline.txt)
//   4. seam_check.mjs AFTER --p0 --albedo <re-baked map>, when that tool exists (regen worker B, branch
//      claude/regen-b-994f82; exit 0 = within line) -> <OUT>/<id>_p0_seams.png
//   5. solid_sheet.mjs BEFORE/AFTER review sheet -> <OUT>/<id>_p0_sheet.png, and the AFTER views with the re-baked
//      albedo -> <OUT>/<id>_p0_after.png  (--no-sheet to skip both)
// Gate (P0, HERO_PIPELINE.md): AFTER worst < 0.3 %, open <= 1 cm, tear within line, seam within line (when checked),
// triangles inside the rarity band. A PASS here only finds candidates: the independent reviewer judges the sheets (L008).
//
//   node p0_batch.mjs HERO... | --queue HOLDER  [--out DIR] [--jobs N] [--tex 1024] [--check-only] [--no-sheet]
//     --queue regen-a   the heroes whose holder cell in hero_pipeline_status.csv starts with "regen-a"
//     --out             default: <tmp>/p0batch-<date>
//     --jobs            heroes in parallel (default 2; each runs one headless Blender)
// Writes <OUT>/report.json and <OUT>/report.md, prints the table, exit 1 when any hero fails the gate.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";
import { checkSolid } from "./solid_check.mjs";
import { checkHero, over, readBaseline } from "./tear_check.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.join(HERE, "..", "..", "..");
const HD = process.env.SB_HD_DIR || path.join(HERE, "heroes_hd");
const BANDS = { Common: [8000, 12000], Rare: [12000, 15000], Epic: [15000, 19000], Legendary: [19000, 24000], Mythical: [24000, 30000] };
export const GATE = { see: 0.3, open: 1 };

export function rarityOf(id) {
  const gd = fs.readFileSync(path.join(HERE, "..", "..", "Assets", "Sigilbound", "Core", "GameData.cs"), "utf8");
  const m = gd.match(new RegExp(`Id = "${id}", Name = "[^"]*", Rarity = Rarity\\.(\\w+)`)) || gd.match(new RegExp(`\\bH\\("${id}", "[^"]*", Rarity\\.(\\w+)`));
  return m ? m[1] : null;
}

export function queueOf(holder) {
  const csv = fs.readFileSync(path.join(ROOT, "docs", "sigilbound", "art", "hero_pipeline_status.csv"), "utf8").split(/\r?\n/);
  const head = csv[0].split(","), hi = head.indexOf("holder"), si = head.indexOf("see_before");
  return csv.slice(1).filter(Boolean).map((l) => l.split(",")).filter((c) => (c[hi] || "").startsWith(holder))
    .sort((a, b) => +b[si] - +a[si]).map((c) => c[0]);
}

function run(cmd, args, opts = {}) {
  return new Promise((resolve) => {
    const p = spawn(cmd, args, { cwd: HERE, env: process.env, ...opts });
    let out = "";
    p.stdout.on("data", (d) => { out += d; }); p.stderr.on("data", (d) => { out += d; });
    p.on("close", (code) => resolve({ code, out }));
    p.on("error", (e) => resolve({ code: -1, out: String(e) }));
  });
}

async function oneHero(id, o) {
  const t0 = Date.now(), dir = path.join(o.out, id), before = path.join(HD, `SB_Hero_${id}_HD.glb`), after = path.join(dir, `SB_Hero_${id}_HD.glb`);
  const row = { id, rarity: rarityOf(id), notes: [] };
  if (!fs.existsSync(before)) { row.error = "no shipped GLB " + before; return row; }
  if (!o.checkOnly) {
    const args = ["solidify.mjs", id, before, dir]; if (o.tex) args.push("--tex", String(o.tex));
    const r = await run(process.execPath, args);
    fs.mkdirSync(dir, { recursive: true }); fs.writeFileSync(path.join(dir, "solidify.log"), r.out);
    const line = r.out.split(/\r?\n/).find((l) => l.startsWith(`${id} (`));
    if (r.code !== 0 || !fs.existsSync(after)) { row.error = `solidify exit ${r.code}: ${r.out.trim().split(/\r?\n/).slice(-2).join(" | ")}`; return row; }
    const m = line && line.match(/(\d+) -> (\d+) triangles/); if (m) { row.trisBefore = +m[1]; row.tris = +m[2]; }
    const rel = line && line.match(/([\d.]+)% of texels from the source paint/); if (rel) row.texelReliable = +rel[1];
  } else if (!fs.existsSync(after)) { row.error = "no " + after + " (run without --check-only)"; return row; }
  else {   // --check-only: triangle counts from the earlier run's log
    const lg = path.join(dir, "solidify.log"), m = fs.existsSync(lg) && fs.readFileSync(lg, "utf8").match(/(\d+) -> (\d+) triangles/);
    if (m) { row.trisBefore = +m[1]; row.tris = +m[2]; }
  }
  try {
    const b = checkSolid(before), a = checkSolid(after);
    Object.assign(row, { seeBefore: b.worst, seeBeforeView: b.worstView, see: a.worst, seeView: a.worstView, openBefore: b.open, open: a.open });
  } catch (e) { row.error = "solid_check: " + e.message; return row; }
  try {
    const t = checkHero(after, id), why = over(t.sum, o.baseline[id]);
    row.tear = why.length ? "OVER " + why.join(", ") : "ok"; row.tearSum = t.sum;
  } catch (e) { row.tear = "error: " + e.message; }
  if (fs.existsSync(path.join(HERE, "seam_check.mjs"))) {
    // --before: measure only what P0 added; --albedo: the re-baked map beside AFTER (the default reads heroes_hd by id,
    // the old UV layout, L170)
    const alb = ["jpg", "png"].map((e) => path.join(dir, `SB_Hero_${id}_HD_albedo.${e}`)).find((f) => fs.existsSync(f));
    // --p0 (worker B, 4460e2d4): gates patch, open, step (island-border colour step) and split (lighting seams) for a
    // P0 rebuild, whose every face is new; --before is for patch-style fixes only
    const sargs = ["seam_check.mjs", after, "--p0"];
    if (alb) sargs.push("--albedo", alb);
    if (o.sheet) sargs.push("--sheet", path.join(o.out, `${id}_p0_seams.png`));
    const s = await run(process.execPath, sargs);
    row.seam = s.code === 0 ? "ok" : s.code === 1 ? "OVER" : `error ${s.code}`;
    row.seamLine = s.out.trim().split(/\r?\n/).filter(Boolean).pop() || "";
  } else row.seam = "n/a";
  if (o.sheet) {
    const sheet = path.join(o.out, `${id}_p0_sheet.png`);
    const s = await run(process.execPath, ["solid_sheet.mjs", id, before, after, sheet]);
    row.sheet = s.code === 0 && fs.existsSync(sheet) ? sheet : `error ${s.code}: ${s.out.trim().split(/\r?\n/).pop()}`;
    // solid_sheet colours AFTER with the shipped albedo (loadAlbedo reads SB_HD_DIR by id), which is on the OLD UV
    // layout: the AFTER row looks scrambled. Until it reads the maps beside each GLB, also write the AFTER views with
    // their own re-baked albedo (solid_check with SB_HD_DIR = the hero's out folder).
    const own = path.join(o.out, `${id}_p0_after.png`);
    const s2 = await run(process.execPath, ["solid_check.mjs", id, "--sheet", own, "--size", "256"], { env: { ...process.env, SB_HD_DIR: dir } });
    row.afterSheet = s2.code === 0 && fs.existsSync(own) ? own : `error ${s2.code}`;
  }
  const band = BANDS[row.rarity];
  row.inBand = band && row.tris != null ? row.tris >= band[0] && row.tris <= band[1] : null;
  row.pass = row.see < GATE.see && row.open <= GATE.open && row.tear === "ok" && row.seam !== "OVER" && !String(row.seam).startsWith("error") && row.inBand !== false;
  row.secs = Math.round((Date.now() - t0) / 1000);
  return row;
}

export function table(rows) {
  const head = "| hero | rarity | tris | in band | see before -> after (worst view) | open cm | tear | seam | P0 gate | secs |\n|---|---|---|---|---|---|---|---|---|---|";
  const body = rows.map((r) => r.error
    ? `| ${r.id} | ${r.rarity || "?"} | | | | | | | ERROR: ${r.error.replace(/\|/g, "/")} | |`
    : `| ${r.id} | ${r.rarity} | ${r.trisBefore ?? "?"} -> ${r.tris ?? "?"} | ${r.inBand == null ? "?" : r.inBand ? "yes" : "NO"} | ${r.seeBefore} (${r.seeBeforeView}) -> ${r.see} (${r.seeView}) | ${r.openBefore} -> ${r.open} | ${r.tear} | ${r.seam} | ${r.pass ? "PASS" : "FAIL"} | ${r.secs} |`);
  return [head, ...body].join("\n");
}

async function main() {
  const argv = process.argv.slice(2);
  const opt = (k) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : null; };
  const vals = new Set(["--queue", "--out", "--jobs", "--tex"].map(opt).filter(Boolean));
  let heroes = argv.filter((a) => !a.startsWith("--") && !vals.has(a));
  if (opt("--queue")) heroes = heroes.concat(queueOf(opt("--queue")));
  heroes = [...new Set(heroes)];
  if (!heroes.length) { console.error("usage: node p0_batch.mjs HERO... | --queue HOLDER [--out DIR] [--jobs N] [--tex 1024] [--check-only] [--no-sheet]"); process.exit(2); }
  const out = path.resolve(opt("--out") || path.join(os.tmpdir(), `p0batch-${new Date().toISOString().slice(0, 16).replace(/[:T]/g, "")}`));
  fs.mkdirSync(out, { recursive: true });
  const o = { out, tex: opt("--tex") ? +opt("--tex") : 0, checkOnly: argv.includes("--check-only"), sheet: !argv.includes("--no-sheet"),
    baseline: readBaseline(path.join(ROOT, "docs", "sigilbound", "art", "tear_baseline.txt")) };
  const jobs = Math.max(1, +(opt("--jobs") || 2));
  console.log(`P0 batch: ${heroes.join(" ")} -> ${out} (${jobs} at a time)`);
  const rows = new Array(heroes.length); let next = 0;
  await Promise.all(Array.from({ length: Math.min(jobs, heroes.length) }, async () => {
    while (next < heroes.length) {
      const k = next++, r = await oneHero(heroes[k], o); rows[k] = r;
      console.log(`P0BATCH ${r.id} ${r.error ? "ERROR " + r.error : (r.pass ? "PASS" : "FAIL") + ` see=${r.see} open=${r.open} tris=${r.tris} tear=${r.tear} seam=${r.seam}`}`);
    }
  }));
  const md = `# P0 batch ${new Date().toISOString().slice(0, 16)}\n\nGate: worst view < ${GATE.see}% see-through, open <= ${GATE.open} cm, tear within line, seam within line, triangles in the rarity band.\nNumbers find candidates; the reviewer judges the sheets.\n\n${table(rows)}\n`;
  fs.writeFileSync(path.join(out, "report.md"), md); fs.writeFileSync(path.join(out, "report.json"), JSON.stringify(rows, null, 1));
  console.log("\n" + table(rows) + `\n\nwrote ${path.join(out, "report.md")}`);
  process.exitCode = rows.every((r) => r.pass) ? 0 : 1;
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main();
