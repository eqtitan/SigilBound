#!/usr/bin/env node
// Merge a branch's project-brain changes into the current branch without renumbering lessons by hand (lesson L164).
//
//   git merge --no-ff --no-commit origin/<branch>     (LESSONS.md and MAP.md conflict: every branch starts at the same id)
//   node tools/release/lessons-merge.mjs              (takes the branch from MERGE_HEAD)
//   git commit
//
//   node tools/release/lessons-merge.mjs <ref> --dry-run     what would happen for <ref> against HEAD; writes nothing
//
// Direction matters (L210): the branch being merged is the one whose NEW lessons are renumbered. Merging a PR or a stage
// INTO main's tip is the normal direction. Merging the mainline into a PR or stage branch is the other one: there the
// mainline's ids must stay and this branch's own lessons move. Say so with --update-branch:
//   git merge --no-ff --no-commit origin/main      (on your PR branch; a stage branch works the same way)
//   node tools/release/lessons-merge.mjs --update-branch
// Without it the tool refuses when the branch being merged is origin/main (or main).
//
// What it does: gives the branch's NEW lessons the next free ids after the current branch's last lesson, writes the merged
// docs/sigilbound/brain/LESSONS.md and MAP.md and stages them, then rewrites those ids in the other text files the branch
// changed, only on the lines the branch added. It also moves the branch's new What's New entries to the top of
// Changelog.txt with the merge date (--no-changelog skips, --date YYYY-MM-DD sets it). Other conflicts are left for you. Prints the id map: put it in the stage
// notes and tell the PR's session. Logic and tests: lessons-core.mjs, lessons-core.test.mjs.
import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { mergeLessons, mergeMap, mergeChangelog, fileRows, remapAddedLines, verify } from "./lessons-core.mjs";

const LESSONS = "docs/sigilbound/brain/LESSONS.md", MAP = "docs/sigilbound/brain/MAP.md", CHANGELOG = "unity/Assets/Resources/Changelog.txt";
const TEXT = /\.(cs|md|mjs|js|json|sh|ps1|py|yml|yaml|txt|hlsl|shader|html|csproj|toml)$/i;
const git = (...a) => execFileSync("git", a, { encoding: "utf8", maxBuffer: 256 * 1024 * 1024 });
const tryGit = (...a) => { try { return git(...a); } catch { return null; } };

const args = process.argv.slice(2), dry = args.includes("--dry-run");
const top = git("rev-parse", "--show-toplevel").trim();
process.chdir(top);
const merging = tryGit("rev-parse", "-q", "--verify", "MERGE_HEAD")?.trim();
const theirs = args.find((a, i) => !a.startsWith("--") && args[i - 1] !== "--date") ?? merging;
if (!theirs) { console.error("usage: lessons-merge.mjs [<ref>] [--dry-run]   (no <ref>: the branch being merged, MERGE_HEAD)"); process.exit(2); }
if (!dry && !merging) { console.error("No merge in progress. Start one (git merge --no-ff --no-commit <ref>) or add --dry-run."); process.exit(2); }
const base = git("merge-base", "HEAD", theirs).trim();
const show = (ref, file) => tryGit("show", `${ref}:${file}`) ?? "";

// Which side brings the new lessons? Normally the branch being merged (theirs). With --update-branch, this branch (HEAD):
// the mainline being merged in keeps its ids.
const update = args.includes("--update-branch");
const theirsSha = git("rev-parse", theirs).trim(), mains = ["origin/main", "main"].map((m) => tryGit("rev-parse", "-q", "--verify", m)?.trim()).filter(Boolean);
if (!update && mains.includes(theirsSha)) { console.error("lessons-merge: the branch being merged is main. That would renumber MAIN's lessons (L210).\nOn a PR or stage branch that takes main in, run it with --update-branch (main's ids stay, this branch's own lessons move).\nTo land a stage on main, merge the stage into main's tip instead."); process.exit(2); }
const target = update ? theirs : "HEAD", source = update ? "HEAD" : theirs;
const r = mergeLessons(show(base, LESSONS), show(target, LESSONS), show(source, LESSONS));
const rows = fileRows(mergeMap(show(base, MAP), show(target, MAP), show(source, MAP), r.map), r.text, r.added);
const map = rows.text;
const problems = verify(r.text, map, r.added);

console.log(update ? `lessons-merge --update-branch: ${git("rev-parse", "--abbrev-ref", "HEAD").trim()} takes ${theirs} in; this branch's own lessons are renumbered (base ${base.slice(0, 8)})` : `lessons-merge: ${theirs} onto ${git("rev-parse", "--abbrev-ref", "HEAD").trim()} (base ${base.slice(0, 8)})`);
if (rows.filed) console.log(`  ${rows.filed} row entr${rows.filed === 1 ? "y" : "ies"} added to MAP.md from the new lessons' "Systems:" lines`);
for (const u of rows.unknown) console.log(`  NOTE ${u}: no system row with that name in MAP.md`);
if (r.map.size === 0) console.log("  no new lessons on that branch");
for (const [from, to] of r.map) console.log(`  ${from} -> ${to}${r.added.includes(to) ? "" : "  (already here)"}`);
for (const id of r.conflicts) console.log(`  NOTE ${id}: edited on both sides; this branch's text was kept. Check the other side's edit by hand.`);

// The branch's other text files: its new ids on the lines it added.
const files = git("diff", "--name-only", base, source).split("\n").filter((f) => f && f !== LESSONS && f !== MAP && TEXT.test(f));
const unmerged = new Set((tryGit("diff", "--name-only", "--diff-filter=U") ?? "").split("\n").filter(Boolean));
let touched = 0;
const moves = [...r.map].some(([a, b]) => a !== b);
if (moves) for (const f of files) {
  const added = (tryGit("diff", "-U0", base, source, "--", f) ?? "").split("\n").filter((l) => l.startsWith("+") && !l.startsWith("+++")).map((l) => l.slice(1));
  if (!added.some((l) => /\bL\d{3,}\b/.test(l))) continue;
  // While merging, the working file is the merge result; in a dry run, look at the branch's own copy.
  const cur = dry ? show(source, f) : fs.existsSync(f) ? fs.readFileSync(f, "utf8") : null;
  if (cur == null) continue;
  const x = remapAddedLines(cur, added, r.map);
  if (x.changed === 0) continue;
  touched++;
  console.log(`  ${f}: ${x.changed} line(s) renumbered${unmerged.has(f) ? " (still in conflict: resolve it, then git add)" : ""}`);
  if (!dry) { fs.writeFileSync(f, x.text); if (!unmerged.has(f)) git("add", "--", f); }
}

if (problems.length) { console.error("lessons-merge: the merged brain would be wrong, nothing written:\n  " + problems.join("\n  ")); process.exit(1); }
if (dry) { console.log(`  dry run: LESSONS.md would end at ${r.added.at(-1) ?? "its current last id"}; ${touched} other file(s) would be renumbered`); process.exit(0); }
fs.mkdirSync(path.dirname(LESSONS), { recursive: true });
fs.writeFileSync(LESSONS, r.text); fs.writeFileSync(MAP, map);
git("add", "--", LESSONS, MAP);
// What's New: the branch's new entries go on top with the merge date (the file's own rule; --no-changelog skips this,
// --date YYYY-MM-DD sets the date; default today, local time).
if (!update && !args.includes("--no-changelog") && show(theirs, CHANGELOG) && show(base, CHANGELOG) !== show(theirs, CHANGELOG)) {
  const d = new Date(), today = args.includes("--date") ? args[args.indexOf("--date") + 1] : `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
  const c = mergeChangelog(show(base, CHANGELOG), show("HEAD", CHANGELOG), show(theirs, CHANGELOG), today);
  if (c.moved.length) { fs.writeFileSync(CHANGELOG, c.text); git("add", "--", CHANGELOG); console.log(`  Changelog.txt: ${c.moved.length} entr${c.moved.length === 1 ? "y" : "ies"} on top, dated ${today}: ${c.moved.join("; ")}`); }
}
const left = (tryGit("diff", "--name-only", "--diff-filter=U") ?? "").split("\n").filter(Boolean);
console.log(`  LESSONS.md and MAP.md merged and staged${left.length ? `; still in conflict: ${left.join(", ")}` : "; no conflicts left: git commit"}`);
