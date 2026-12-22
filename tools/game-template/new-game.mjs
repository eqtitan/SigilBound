#!/usr/bin/env node
// Starts a new game from the way Sigilbound is run (README.md in this folder).
//   node tools/game-template/new-game.mjs ../my-next-game --name "My Next Game" [--engine "Unity 6"]
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
// Tools copied as they are, so there is one source for them.
const SHARED = ["lessons-find.mjs", "lessons-core.mjs"].map((f) => [path.join(here, "../release", f), `tools/${f}`]);

export const target = (rel) => rel.split(path.sep).join("/").replace(/(^|\/)dot-/g, "$1.").replace(/\.tmpl$/, "");

export function create(dest, { name, engine = "to be decided", date = new Date().toISOString().slice(0, 10) }) {
  if (!name) throw new Error('give the game a name: --name "My Next Game"');
  if (fs.existsSync(dest) && fs.readdirSync(dest).some((f) => f !== ".git")) throw new Error(`${dest} is not empty; pick a new folder`);
  const values = { GAME: name, ENGINE: engine, DATE: date }, root = path.join(here, "files"), written = [];
  const put = (rel, text) => { const p = path.join(dest, rel); fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, text); written.push(rel); };
  for (const e of fs.readdirSync(root, { recursive: true, withFileTypes: true })) {
    if (!e.isFile()) continue;
    const from = path.join(e.parentPath, e.name);
    put(target(path.relative(root, from)), fs.readFileSync(from, "utf8").replace(/\{\{(GAME|ENGINE|DATE)\}\}/g, (_, k) => values[k]));
  }
  for (const [from, to] of SHARED) put(to, fs.readFileSync(from, "utf8"));
  return written.sort();
}

if (import.meta.url === pathToFileURL(process.argv[1] || "").href) {
  const a = process.argv.slice(2), opt = (n) => { const i = a.indexOf(n); return i >= 0 ? a[i + 1] : undefined; };
  try {
    if (!a[0] || a[0].startsWith("--")) throw new Error('usage: new-game.mjs <folder> --name "My Next Game" [--engine "Unity 6"]');
    const files = create(path.resolve(a[0]), { name: opt("--name"), engine: opt("--engine") });
    console.log(`Made ${files.length} files in ${path.resolve(a[0])}.\nNext: open Claude there and say "Read START.md and kick this off."`);
  } catch (e) { console.error(e.message); process.exit(1); }
}
