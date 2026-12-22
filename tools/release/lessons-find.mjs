#!/usr/bin/env node
// Finds the few past lessons that matter for a task, so nobody has to read all of LESSONS.md (over 900 KB).
//   node tools/release/lessons-find.mjs cape through legs           the best matches, one short block each
//   node tools/release/lessons-find.mjs --system ui --open          unsolved lessons of one system
//   node tools/release/lessons-find.mjs --show L250 L342            whole lessons
// Options: --max N (default 8), --system NAME (a system in MAP.md), --open (only unsolved).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { parseLessons } from "./lessons-core.mjs";

// Sigilbound keeps its lessons in the brain folder; a game made with tools/game-template keeps them in docs/.
export function lessonsFile(from) {
  for (let d = from; ; d = path.dirname(d)) {
    for (const p of ["docs/sigilbound/brain/LESSONS.md", "docs/LESSONS.md"]) if (fs.existsSync(path.join(d, p))) return path.join(d, p);
    if (d === path.dirname(d)) throw new Error("no docs/LESSONS.md found above " + from);
  }
}

export function readLessons(text) {
  const all = parseLessons(text).lessons.map((l) => {
    const field = (name) => new RegExp(`^- ${name}: (.*)$`, "m").exec(l.text)?.[1].trim() ?? "";
    return { id: l.id, title: l.title, text: l.text, status: field("Status"), systems: field("Systems").split(/,\s*/),
      symptom: field("Symptom"), prevention: field("Prevention"), related: field("Related").match(/L\d{3,}/g) ?? [], cited: 0 };
  });
  const by = new Map(all.map((l) => [l.id, l]));
  for (const l of all) for (const r of new Set(l.related)) if (by.has(r)) by.get(r).cited++;
  return all;
}

// "capes" finds "cape" and "cape" finds "capes" (words match from their start); words of one or two letters are noise.
const stem = (w) => w.replace(/(?<=\w{2}[^s])s$/, "");
export const words = (s) => [...new Set(String(s).toLowerCase().match(/[a-z0-9]{3,}/g)?.map(stem) ?? [])];

// Rare words count more, a hit in the title counts most, and a lesson that has all the words beats one that has a single
// rare one. Ties go to the lesson other lessons point at.
export function search(lessons, { query = "", system = "", open = false, max = 8 } = {}) {
  const pool = lessons.filter((l) => (!system || l.systems.includes(system)) && (!open || l.status === "open"));
  const terms = words(query);
  if (!terms.length) return pool.sort((a, b) => b.cited - a.cited).slice(0, max);
  const has = (text, t) => new RegExp(`\\b${t}`, "i").test(text);
  const weight = new Map(terms.map((t) => [t, Math.log(1 + lessons.length / (1 + lessons.filter((l) => has(l.text, t)).length))]));
  const score = (l) => (terms.filter((t) => has(l.text, t)).length / terms.length) ** 2 * terms.reduce((s, t) => s + weight.get(t) *
    ((has(l.title, t) ? 4 : 0) + (has(l.symptom, t) ? 2 : 0) + (has(l.prevention, t) ? 2 : 0) + (has(l.text, t) ? 1 : 0)), 0);
  return pool.map((l) => ({ l, s: score(l) })).filter((x) => x.s > 0)
    .sort((a, b) => b.s - a.s || b.l.cited - a.l.cited).slice(0, max).map((x) => x.l);
}

const cut = (s, n) => (s.length > n ? s.slice(0, n).replace(/\s+\S*$/, "") + " ..." : s);
export const brief = (l) => `${l.id} (${l.status}; ${l.systems.join(", ")}) ${l.title}\n  saw: ${cut(l.symptom, 220)}\n  do:  ${cut(l.prevention, 320)}`;

export function parseArgs(argv) {
  const o = { query: [], show: false };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === "--open") o.open = true;
    else if (a === "--show") o.show = true;
    else if (a === "--system") o.system = argv[++i];
    else if (a === "--max") o.max = Number(argv[++i]);
    else o.query.push(a);
  }
  return o;
}

if (import.meta.url === pathToFileURL(process.argv[1] || "").href) {
  const file = lessonsFile(path.dirname(fileURLToPath(import.meta.url)));
  const lessons = readLessons(fs.readFileSync(file, "utf8")), o = parseArgs(process.argv.slice(2));
  if (!o.query.length && !o.system && !o.open) { console.error("usage: lessons-find.mjs <words> [--system NAME] [--open] [--max N] | --show L001 ..."); process.exit(2); }
  const found = o.show ? lessons.filter((l) => o.query.includes(l.id)) : search(lessons, { ...o, query: o.query.join(" ") });
  if (!found.length) {
    const names = [...new Set(lessons.flatMap((l) => l.systems))].sort();
    console.log(`No lesson found.${o.system && !names.includes(o.system) ? ` Systems: ${names.join(", ")}` : ""}`);
  } else console.log(found.map(o.show ? (l) => l.text : brief).join("\n\n"));
}
