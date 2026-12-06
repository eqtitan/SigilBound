#!/usr/bin/env node
// Scores the hero gates on the labelled real cases in tools/release/gate-eval/cases.json (lesson L164).
//
//   node tools/release/gate-eval.mjs            every check and set, three timed runs, a table
//   node tools/release/gate-eval.mjs --json     the same as JSON (for a PR description or a diff against main's score)
//   node tools/release/gate-eval.mjs --detail   which cases each check caught, missed and flagged by mistake
//
// Rule (owner decision 2026-12-05): a change to a gate's threshold or a new check is scored here three times and kept only
// if the score improves: more catches with no more false alarms, or fewer false alarms with no fewer catches. Twice the
// run time for the gain is a trade to report, not a win. Add a case when a reviewer finds something a gate missed or
// a gate stops a hero a reviewer passes; never edit a label to suit a check. README: tools/release/gate-eval/README.md.
import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";
import { CHECKS, SETS, score, runCheck, runSet, compare } from "./gate-eval-core.mjs";

const here = path.dirname(fileURLToPath(import.meta.url)), dir = path.join(here, "gate-eval");
const args = process.argv.slice(2);
export function loadCases() { return JSON.parse(fs.readFileSync(path.join(dir, "cases.json"), "utf8")).cases; }

// JPEG crops: jpeg-js lives with the model tools (unity/Tools~/models, installed by `npm ci` there, as CI's checks job does).
export function imageLoader() {
  let jpeg = null;
  try { jpeg = createRequire(path.join(here, "..", "..", "unity", "Tools~", "models", "x.js"))("jpeg-js"); } catch { return { ok: false, img: () => null }; }
  const cache = new Map();
  const one = (f) => { const im = jpeg.decode(fs.readFileSync(path.join(here, "..", "..", f)), { useTArray: true }), n = im.width * im.height, g = new Uint8Array(n), rgb = new Uint8Array(n * 3);
    for (let i = 0; i < n; i++) { const r = im.data[i * 4], gr = im.data[i * 4 + 1], b = im.data[i * 4 + 2]; g[i] = (r * 3 + gr * 6 + b) / 10; rgb[i * 3] = r; rgb[i * 3 + 1] = gr; rgb[i * 3 + 2] = b; }
    return { g, rgb, w: im.width, h: im.height }; };
  return { ok: true, img: (c) => { if (!c.frames) return null; if (!cache.has(c.id)) { const a = one(c.frames.before), b = one(c.frames.after); cache.set(c.id, { before: a.g, after: b.g, rgbBefore: a.rgb, rgbAfter: b.rgb, w: a.w, h: a.h }); } return cache.get(c.id); }, clear: () => cache.clear() };
}

export function evaluate(cases, loader, runs = 3) {
  const out = { cases: cases.length, fail: cases.filter((c) => c.label === "FAIL").length, pass: cases.filter((c) => c.label === "PASS").length, images: loader.ok, checks: {}, sets: {} };
  const timed = (fn) => { const ts = []; let v; for (let i = 0; i < runs; i++) { loader.clear?.(); const t = process.hrtime.bigint(); v = fn(); ts.push(Number(process.hrtime.bigint() - t) / 1e6); } ts.sort((a, b) => a - b); return { v, ms: ts[Math.floor(ts.length / 2)], runs: ts }; };
  for (const name of Object.keys(CHECKS)) { const r = timed(() => runCheck(name, cases, loader.img)); out.checks[name] = { status: CHECKS[name].status, about: CHECKS[name].about, ms: r.ms, ...score(cases, r.v) }; }
  for (const [name, members] of Object.entries(SETS)) { const r = timed(() => runSet(members, cases, loader.img)); out.sets[name] = { members, ms: r.ms, ...score(cases, r.v) }; }
  out.change = compare(out.sets["gates today"], out.sets["candidate set"], out.sets["gates today"].ms, out.sets["candidate set"].ms);
  // The unseen test: cases added after the checks' thresholds were set (round 2 and later). A candidate must be better here too.
  const unseen = cases.filter((c) => (c.round ?? 1) >= 2);
  if (unseen.length) {
    out.unseen = { cases: unseen.length, fail: unseen.filter((c) => c.label === "FAIL").length, pass: unseen.filter((c) => c.label === "PASS").length, checks: {}, sets: {} };
    for (const name of Object.keys(CHECKS)) out.unseen.checks[name] = { ms: 0, ...score(unseen, runCheck(name, unseen, loader.img)) };
    for (const [name, members] of Object.entries(SETS)) out.unseen.sets[name] = { members, ms: 0, ...score(unseen, runSet(members, unseen, loader.img)) };
    out.unseen.change = compare(out.unseen.sets["gates today"], out.unseen.sets["candidate set"]);
  }
  return out;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const cases = loadCases(), loader = imageLoader(), r = evaluate(cases, loader);
  if (args.includes("--json")) { console.log(JSON.stringify(r, null, 1)); process.exit(0); }
  const pct = (x) => x == null ? "  n/a" : (100 * x).toFixed(0).padStart(4) + "%";
  const row = (n, s) => `${n.padEnd(20)} ${String(s.judged).padStart(6)}  ${String(s.catches.length).padStart(2)}/${String(s.fails).padEnd(2)} ${pct(s.catchRate)}   ${String(s.falseAlarms.length).padStart(2)}/${String(s.passes).padEnd(2)} ${pct(s.falseAlarmRate)}  ${s.ms.toFixed(s.ms < 10 ? 2 : 0).padStart(7)} ms`;
  console.log(`Gate eval: ${r.cases} real cases (${r.fail} FAIL, ${r.pass} PASS)${r.images ? "" : "  [image checks skipped: run npm ci in unity/Tools~/models]"}`);
  console.log(`${"check".padEnd(20)} judged  catches       false alarms   time (median of 3)`);
  for (const [n, s] of Object.entries(r.checks)) console.log(row(n, s) + `   ${s.status}`);
  console.log("");
  for (const [n, s] of Object.entries(r.sets)) console.log(row(n, s) + `   = ${s.members.join(" + ")}`);
  console.log(`\ncandidate set vs gates today: catches ${r.change.catches >= 0 ? "+" : ""}${r.change.catches}, false alarms ${r.change.falseAlarms >= 0 ? "+" : ""}${r.change.falseAlarms}: ${r.change.verdict.toUpperCase()}`);
  if (r.unseen) {
    const u = r.unseen, short = (n, s) => `${n.padEnd(20)} ${String(s.judged).padStart(6)}  ${String(s.catches.length).padStart(2)}/${String(s.fails).padEnd(2)} ${pct(s.catchRate)}   ${String(s.falseAlarms.length).padStart(2)}/${String(s.passes).padEnd(2)} ${pct(s.falseAlarmRate)}`;
    console.log(`
Unseen cases only (${u.cases}: ${u.fail} FAIL, ${u.pass} PASS; added after the thresholds were set, one fixed crop rule)`);
    for (const [n, s] of Object.entries(u.checks)) console.log(short(n, s));
    console.log("");
    for (const [n, s] of Object.entries(u.sets)) console.log(short(n, s));
    console.log(`candidate set vs gates today on unseen cases: catches ${u.change.catches >= 0 ? "+" : ""}${u.change.catches}, false alarms ${u.change.falseAlarms >= 0 ? "+" : ""}${u.change.falseAlarms}: ${u.change.verdict.toUpperCase()}`);
    if (args.includes("--detail")) for (const [n, s] of [...Object.entries(u.checks), ...Object.entries(u.sets)]) console.log(`
unseen / ${n}
  caught: ${s.catches.join(", ") || "-"}
  missed: ${s.misses.join(", ") || "-"}
  false alarms: ${s.falseAlarms.join(", ") || "-"}`);
  }
  if (args.includes("--detail")) for (const [n, s] of [...Object.entries(r.checks), ...Object.entries(r.sets)]) console.log(`\n${n}\n  caught: ${s.catches.join(", ") || "-"}\n  missed: ${s.misses.join(", ") || "-"}\n  false alarms: ${s.falseAlarms.join(", ") || "-"}`);
}
