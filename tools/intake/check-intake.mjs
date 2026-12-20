#!/usr/bin/env node
// Checks art that another agent (ChatGPT Codex) or a person drops into the intake folder before Claude integrates it.
// The rules are written for people in docs/sigilbound/studio/CODEX_WORKFLOW.md; this file makes them mechanical.
//
//   node tools/intake/check-intake.mjs            check unity/Tools~/artgen/intake and the repo's LFS rules
//   node tools/intake/check-intake.mjs <folder>   check another intake folder (tests, local tries)
//
// Errors fail the run (exit 1); warnings only print. In GitHub Actions each line is also an annotation.
// The LFS check reads the committed blob (git cat-file), not the working file, so it gives the same answer
// with or without git-lfs installed and whether or not the checkout smudged the pointers.
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { pathToFileURL } from "node:url";

export const INTAKE = "unity/Tools~/artgen/intake";
export const TYPES = ["hero", "enemy", "prop", "weapon", "environment", "animation", "texture", "vfx", "ui"];
export const MAPS = ["BaseColor", "Normal", "ORM", "Emissive", "Opacity", "Height", "Mask"];
export const MAX_TEX = 2048;            // 2K PBR target (docs/sigilbound/standards, PERF_BUDGETS: 2048 maps are the HD tier)
export const MAX_PLAIN_MB = 50;         // GitHub warns over 50 MB and refuses 100 MB; anything that big belongs in LFS
// Source and authoring formats: Git LFS only (.gitattributes). None of these was in the repo when the rule was added
// (2026-12-20), so the rule rewrote no history. Game formats (.glb, .png, .jpg, .ogg) stay plain git: the CI build
// reads them and its checkouts do not fetch LFS.
export const LFS_EXT = ["fbx", "blend", "psd", "psb", "tga", "exr", "tif", "tiff", "hdr", "wav", "aif", "aiff", "flac",
  "mp4", "mov", "spp", "sbs", "sbsar", "ma", "mb", "max", "ztl", "zpr", "obj", "abc", "usd", "usdz", "kra", "xcf"];
const LFS_RE = new RegExp(`\\.(${LFS_EXT.join("|")})$`, "i");
const ID_RE = /^[a-z][a-z0-9]*(_[a-z0-9]+)*$/;
const LICENCES = /^(CC0-1\.0|CC-BY-4\.0|project-original|owner-supplied|MIT)$/;

export const isPow2 = (n) => Number.isInteger(n) && n > 0 && (n & (n - 1)) === 0;

// Width and height of a PNG or JPEG from its header, or null when the bytes are neither.
export function imageSize(buf) {
  if (buf.length >= 24 && buf.readUInt32BE(0) === 0x89504e47 && buf.toString("ascii", 12, 16) === "IHDR")
    return { w: buf.readUInt32BE(16), h: buf.readUInt32BE(20), kind: "png" };
  if (buf.length >= 4 && buf[0] === 0xff && buf[1] === 0xd8) {
    let i = 2;
    while (i + 9 < buf.length) {
      if (buf[i] !== 0xff) { i++; continue; }
      const m = buf[i + 1];
      if (m === 0xd8 || m === 0x01 || (m >= 0xd0 && m <= 0xd7)) { i += 2; continue; }
      const len = buf.readUInt16BE(i + 2);
      if (m >= 0xc0 && m <= 0xcf && m !== 0xc4 && m !== 0xc8 && m !== 0xcc)
        return { h: buf.readUInt16BE(i + 5), w: buf.readUInt16BE(i + 7), kind: "jpg" };
      i += 2 + len;
    }
  }
  return null;
}

export const isGlb = (buf) => buf.length >= 12 && buf.toString("ascii", 0, 4) === "glTF" && buf.readUInt32LE(4) === 2;
export const isLfsPointer = (text) => text.startsWith("version https://git-lfs.github.com/spec/v1");

// One asset folder. files: [{ rel: "kael_BaseColor.png", bytes: Buffer, size: n }], rel relative to the folder,
// "source/..." for authoring files. Returns { errors: [], warnings: [] } of plain strings.
export function checkAsset(id, files) {
  const errors = [], warnings = [];
  const err = (m) => errors.push(`${id}: ${m}`), warn = (m) => warnings.push(`${id}: ${m}`);
  if (!ID_RE.test(id)) err(`folder name must be lower snake_case (e.g. hero_kael, prop_brazier), got "${id}"`);
  const man = files.find((f) => f.rel === "manifest.json");
  let m = null;
  if (!man) err("missing manifest.json (copy TEMPLATE.manifest.json)");
  else {
    try { m = JSON.parse(man.bytes.toString("utf8")); } catch (e) { err(`manifest.json is not valid JSON: ${e.message}`); }
  }
  if (m) {
    if (m.id !== id) err(`manifest id "${m.id}" must equal the folder name "${id}"`);
    if (!TYPES.includes(m.type)) err(`manifest type must be one of ${TYPES.join(", ")}`);
    for (const k of ["author", "tool", "licence"]) if (!m[k] || typeof m[k] !== "string") err(`manifest needs "${k}"`);
    if (m.licence && !LICENCES.test(m.licence)) err(`licence "${m.licence}" is not on the allowed list (CC0-1.0, CC-BY-4.0, project-original, owner-supplied, MIT); ask the owner first`);
    if (m.licence && /^CC-BY/.test(m.licence) && !(Array.isArray(m.source_urls) && m.source_urls.length)) err("a CC-BY asset needs source_urls for the credit");
    if (m.type === "animation" && !(Array.isArray(m.clips) && m.clips.length)) err("an animation manifest lists its clips");
  }
  const glbs = files.filter((f) => /\.glb$/i.test(f.rel) && !f.rel.startsWith("source/"));
  if (m && m.type !== "texture" && m.type !== "ui" && glbs.length === 0) err("no .glb (the game format) in the folder");
  for (const f of files) {
    const base = path.posix.basename(f.rel);
    if (f.rel.startsWith("source/")) {
      if (f.size > MAX_PLAIN_MB * 1e6 && !LFS_RE.test(f.rel)) err(`${f.rel} is ${(f.size / 1e6).toFixed(0)} MB and not an LFS format: export it smaller or ask Claude to add its extension to .gitattributes`);
      continue;
    }
    if (f.rel.includes("/")) { err(`${f.rel}: only source/ may hold sub-folders`); continue; }
    if (["manifest.json", "preview.png", "preview.jpg", "README.md"].includes(base)) { /* fine */ }
    else if (!new RegExp(`^${id}(_[a-z0-9]+)*(_(${MAPS.join("|")}))?\\.(glb|png|jpg)$`).test(base))
      err(`${base}: name files ${id}[_part][_Map].glb|png|jpg, Map one of ${MAPS.join(", ")}`);
    if (LFS_RE.test(base)) err(`${base}: authoring formats go in source/ (and Git LFS), the folder root holds game formats only`);
    if (f.size > MAX_PLAIN_MB * 1e6) err(`${base} is over ${MAX_PLAIN_MB} MB`);
    if (/\.glb$/i.test(base) && f.bytes && !isGlb(f.bytes)) err(`${base} is not a glTF 2.0 binary`);
    if (/\.(png|jpg)$/i.test(base) && f.bytes) {
      const s = imageSize(f.bytes);
      if (!s) { err(`${base} is not a readable PNG or JPEG`); continue; }
      if (base.startsWith("preview.")) continue;
      if (!isPow2(s.w) || !isPow2(s.h)) err(`${base} is ${s.w}x${s.h}: textures are powers of two`);
      if (s.w > MAX_TEX || s.h > MAX_TEX) err(`${base} is ${s.w}x${s.h}: the cap is ${MAX_TEX} (2K)`);
      else if (Math.max(s.w, s.h) < MAX_TEX && /_(BaseColor|Normal|ORM)\./.test(base)) warn(`${base} is ${s.w}x${s.h}; the hero/HD target is ${MAX_TEX}`);
      if (/_Normal\.jpg$/i.test(base)) err(`${base}: normal maps are PNG (JPEG blocks show up as lighting seams)`);
    }
  }
  const colour = files.some((f) => /_BaseColor\.(png|jpg)$/.test(f.rel));
  if (m && ["hero", "enemy", "prop", "weapon", "environment"].includes(m.type) && !colour)
    warn("no _BaseColor map beside the .glb: fine if the textures are embedded in the .glb, say so in notes");
  return { errors, warnings };
}

function walk(dir, rel = "") {
  const out = [];
  for (const e of fs.readdirSync(path.join(dir, rel), { withFileTypes: true })) {
    const r = rel ? `${rel}/${e.name}` : e.name;
    if (e.isDirectory()) out.push(...walk(dir, r));
    else if (e.isFile()) out.push(r);
  }
  return out;
}

export function checkFolder(root) {
  const errors = [], warnings = [];
  if (!fs.existsSync(root)) return { errors, warnings, assets: 0 };
  let assets = 0;
  for (const e of fs.readdirSync(root, { withFileTypes: true })) {
    if (!e.isDirectory()) continue;
    assets++;
    const dir = path.join(root, e.name);
    const files = walk(dir).map((rel) => {
      const p = path.join(dir, rel), size = fs.statSync(p).size;
      // Read only what the checks need: headers for images/GLBs, the manifest whole. Source files are not read.
      const bytes = rel.startsWith("source/") ? null : rel === "manifest.json" ? fs.readFileSync(p) : readHead(p, 65536);
      return { rel, size, bytes };
    });
    const r = checkAsset(e.name, files);
    errors.push(...r.errors); warnings.push(...r.warnings);
  }
  return { errors, warnings, assets };
}

function readHead(p, n) {
  const fd = fs.openSync(p, "r");
  try { const b = Buffer.alloc(n); const got = fs.readSync(fd, b, 0, n, 0); return b.subarray(0, got); } finally { fs.closeSync(fd); }
}

// Every committed file with an LFS extension must be an LFS pointer in the commit, wherever it lives.
export function checkLfs(cwd = ".") {
  const errors = [];
  let listing;
  try { listing = execFileSync("git", ["ls-files", "-s"], { cwd, encoding: "utf8", maxBuffer: 256 << 20 }); } catch { return errors; }
  const hits = listing.split("\n").filter(Boolean).map((l) => { const [meta, file] = l.split("\t"); return { sha: meta.split(" ")[1], file }; })
    .filter((x) => LFS_RE.test(x.file));
  for (const h of hits) {
    const head = execFileSync("git", ["cat-file", "-p", h.sha], { cwd, maxBuffer: 1 << 30 }).subarray(0, 200).toString("utf8");
    if (!isLfsPointer(head)) errors.push(`${h.file}: committed as a plain git blob; it must go through Git LFS (git lfs install; git rm --cached; git add)`);
  }
  return errors;
}

if (import.meta.url === pathToFileURL(process.argv[1] || "").href) {
  const root = process.argv[2] || INTAKE;
  const r = checkFolder(root);
  const lfs = process.argv[2] ? [] : checkLfs();
  const errors = [...r.errors, ...lfs];
  const gha = !!process.env.GITHUB_ACTIONS;
  for (const w of r.warnings) console.log(gha ? `::warning::${w}` : `warning: ${w}`);
  for (const e of errors) console.log(gha ? `::error::${e}` : `error: ${e}`);
  console.log(`intake: ${r.assets} asset folder(s), ${errors.length} error(s), ${r.warnings.length} warning(s)`);
  process.exit(errors.length ? 1 : 0);
}
