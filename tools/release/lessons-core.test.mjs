// Brain merges without hand renumbering (node --test tools/release/*.test.mjs; lesson L164)
import test from "node:test";
import assert from "node:assert/strict";
import { parseLessons, mergeLessons, mergeMap, mergeChangelog, parseChangelog, fileRows, remap, remapAddedLines, verify, planIds, idOf } from "./lessons-core.mjs";

const L = (n, title, extra = "") => `## ${idOf(n)} - ${title}\n- Status: solved\n- Systems: ci\n- Related: ${extra || "L001"}\n- Evidence: x`;
const file = (...entries) => "# Lessons\n\nIntro.\n\n" + entries.join("\n\n") + "\n";
const base = file(L(1, "one"), L(2, "two"), L(3, "three"));
const mapBase = ["# Systems map", "", "| System | What it covers | Lessons |", "|---|---|---|", "| ci | workflow | L001 L002 |", "| tests | gates | L003 |", "",
  "```mermaid", "graph LR", "  L001 --> L002[L002 two]", "```", "  L002 --> L003[L003 three]", ""].join("\n");

test("two branches that both start at L004 land one after the other", () => {
  const a = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "a first", "L003"), L(5, "a second", "L004"));
  const b = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "b first", "L002"), L(5, "b second", "L004, L005"));
  const m1 = mergeLessons(base, base, a);
  assert.deepEqual([...m1.map], [["L004", "L004"], ["L005", "L005"]]);
  const m2 = mergeLessons(base, m1.text, b);
  assert.deepEqual([...m2.map], [["L004", "L006"], ["L005", "L007"]]);
  const ids = parseLessons(m2.text).lessons.map((l) => l.id + " " + l.title);
  assert.deepEqual(ids, ["L001 one", "L002 two", "L003 three", "L004 a first", "L005 a second", "L006 b first", "L007 b second"]);
  // b's own cross-references follow its lessons; references to older lessons stay.
  const b2 = parseLessons(m2.text).lessons[6].text;
  assert.match(b2, /Related: L006, L007/);
  assert.match(parseLessons(m2.text).lessons[5].text, /Related: L002/);
  assert.match(m2.text, /^# Lessons\n\nIntro\.\n\n## L001/);
});

test("a branch cut from an older main: its ids collide with main's own later lessons", () => {
  const main = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "main four"), L(5, "main five"));
  const old = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "old branch", "L003"));
  const m = mergeLessons(base, main, old);
  assert.deepEqual([...m.map], [["L004", "L006"]]);
  assert.equal(parseLessons(m.text).lessons[3].title, "main four");
  assert.equal(parseLessons(m.text).lessons[5].title, "old branch");
});

test("merging the same branch twice, or a branch that already merged main, adds nothing twice", () => {
  const a = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "a first"));
  const once = mergeLessons(base, base, a);
  const again = mergeLessons(base, once.text, a);
  assert.equal(again.added.length, 0);
  assert.equal(parseLessons(again.text).lessons.length, 4);
  // The target renumbered a's lesson to L005 earlier (stage branch); a still calls it L004.
  const stage = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "other"), L(5, "a first"));
  const p = planIds(parseLessons(base), parseLessons(stage), parseLessons(a));
  assert.deepEqual([...p.map], [["L004", "L005"]]);
  assert.equal(p.added.length, 0);
});

test("an edit to an existing lesson is kept when only the branch made it; both sides editing is reported", () => {
  const edited = base.replace("## L002 - two\n- Status: solved", "## L002 - two\n- Status: open");
  const m = mergeLessons(base, base, edited + "\n" + L(4, "new") + "\n");
  assert.match(m.text, /## L002 - two\n- Status: open/);
  assert.deepEqual(m.conflicts, []);
  const oursEdit = base.replace("## L002 - two\n- Status: solved", "## L002 - two\n- Status: decision");
  const both = mergeLessons(base, oursEdit, edited);
  assert.deepEqual(both.conflicts, ["L002"]);
  assert.match(both.text, /## L002 - two\n- Status: decision/);
});

test("line endings follow the target file", () => {
  const a = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "a"));
  const m = mergeLessons(base, base.replace(/\n/g, "\r\n"), a);
  assert.ok(m.text.includes("\r\n") && !/[^\r]\n/.test(m.text));
});

test("MAP.md: the branch's ids join the target's rows under their new numbers; graph lines go inside the block", () => {
  const theirs = mapBase.replace("| ci | workflow | L001 L002 |", "| ci | workflow | L001 L002 L004 |").replace("| tests | gates | L003 |", "| tests | gates | L003 L004 L005 L001 |\n| audio | sound | L005 |")
    .replace("  L001 --> L002[L002 two]", "  L001 --> L002[L002 two]\n  L003 --> L004[L004 b first]\n  L004 --> L005");
  const ours = mapBase.replace("| ci | workflow | L001 L002 |", "| ci | workflow | L001 L002 L004 L005 |").replace("  L001 --> L002[L002 two]", "  L001 --> L002[L002 two]\n  L003 --> L004[L004 a first]");
  const map = new Map([["L004", "L006"], ["L005", "L007"]]);
  const out = mergeMap(mapBase, ours, theirs, map).split("\n");
  assert.ok(out.includes("| ci | workflow | L001 L002 L004 L005 L006 |"));
  assert.ok(out.includes("| tests | gates | L003 L006 L007 L001 |"), out.join("\n"));
  assert.ok(out.includes("| audio | sound | L007 |"));
  const close = out.indexOf("```"), open = out.findIndex((l) => l.startsWith("```mermaid"));
  const i1 = out.indexOf("  L003 --> L006[L006 b first]"), i2 = out.indexOf("  L006 --> L007");
  assert.ok(i1 > open && i1 < close && i2 > open && i2 < close);
  assert.ok(out.includes("  L003 --> L004[L004 a first]"));
  // Merging again changes nothing.
  assert.equal(mergeMap(mapBase, out.join("\n"), theirs, map), out.join("\n"));
});

test("remap swaps all ids at once and leaves longer numbers and other words alone", () => {
  const map = new Map([["L164", "L165"], ["L165", "L166"]]);
  assert.equal(remap("see L164, L165 and L1645; XL164 stays, (L164).", map), "see L165, L166 and L1645; XL164 stays, (L165).");
});

test("other files: only the lines the branch added are renumbered", () => {
  const map = new Map([["L164", "L170"]]);
  const text = "// main's own note (L164)\r\nint x; // budget gate (L164)\r\nint y;\r\n// budget gate (L164)\r\n";
  const r = remapAddedLines(text, ["int x; // budget gate (L164)", "int y;"], map);
  assert.equal(r.changed, 1);
  assert.equal(r.text, "// main's own note (L164)\r\nint x; // budget gate (L170)\r\nint y;\r\n// budget gate (L164)\r\n");
  assert.equal(remapAddedLines(text, [], map).changed, 0);
});

test("verify catches a repeated id, a gap and a lesson missing from the map", () => {
  const good = mergeLessons(base, base, file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "new")));
  assert.deepEqual(verify(good.text, mapBase + " L004"), []);
  assert.ok(verify(good.text, mapBase).some((p) => p.includes("L004 is not linked")));
  assert.ok(verify(file(L(1, "one"), L(2, "two"), L(2, "again")), mapBase).length > 0);
  assert.ok(verify(file(L(1, "one"), L(3, "three")), mapBase).length > 0);
});

test("Changelog: the branch's new entries go on top with the merge date; the target's entries keep their place", () => {
  const head = "# What's new (newest first).\n# rules\n";
  const E = (d, t, ...items) => "## " + d + " | " + t + "\n" + items.join("\n");
  const base = head + "\n" + E("2026-12-01", "Released", "fix: old") + "\n";
  const ours = head + "\n" + E("2026-12-04", "Main's newer", "new: main") + "\n\n" + E("2026-12-01", "Released", "fix: old") + "\n";
  const theirs = head + "\n" + E("2026-12-02", "Branch B | tester", "fix: b1", "fix: b2") + "\n\n" + E("2026-12-02", "Branch A", "new: a") + "\n\n" + E("2026-12-01", "Released", "fix: old") + "\n";
  const m = mergeChangelog(base, ours, theirs, "2026-12-05");
  assert.deepEqual(m.moved, ["Branch B", "Branch A"]);
  assert.deepEqual(parseChangelog(m.text).entries.map((e) => e.date + " " + e.rest), ["2026-12-05 Branch B | tester", "2026-12-05 Branch A", "2026-12-04 Main's newer", "2026-12-01 Released"]);
  assert.ok(m.text.startsWith(head + "\n## 2026-12-05 | Branch B | tester\nfix: b1\nfix: b2\n\n## 2026-12-05 | Branch A\n"));
  // A union merge already put the branch's entries in, below main's newer one: they are lifted, not doubled.
  const union = head + "\n" + E("2026-12-04", "Main's newer", "new: main") + "\n\n" + E("2026-12-02", "Branch B | tester", "fix: b1", "fix: b2") + "\n\n" + E("2026-12-02", "Branch A", "new: a") + "\n\n" + E("2026-12-01", "Released", "fix: old") + "\n";
  const u = mergeChangelog(base, union, theirs, "2026-12-05");
  assert.equal(u.text, m.text);
  // Merging again moves nothing twice (the entries are the target's own now... and still the branch's: same result).
  assert.equal(mergeChangelog(base, m.text, theirs, "2026-12-05").text, m.text);
  // A branch with no new entry changes nothing.
  assert.deepEqual(mergeChangelog(base, ours, base, "2026-12-05").moved, []);
  assert.equal(mergeChangelog(base, ours, base, "2026-12-05").text, ours);
});

test("a new lesson is filed in the rows its Systems line names, even when its branch only added a graph edge", () => {
  const pr = file(L(1, "one"), L(2, "two"), L(3, "three"), "## L004 - new tool\n- Status: solved\n- Systems: tests, ci\n- Related: L001\n- Evidence: x", "## L005 - odd one\n- Status: solved\n- Systems: ci, nosuchrow\n- Related: L001\n- Evidence: x");
  const prMap = mapBase.replace("  L001 --> L002[L002 two]", "  L001 --> L002[L002 two]\n  L002 --> L004[L004 new tool]\n  L004 --> L005");   // edges only, no row entry
  const main = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "main four"));
  const m = mergeLessons(base, main, pr);
  assert.deepEqual([...m.map], [["L004", "L005"], ["L005", "L006"]]);
  const merged = mergeMap(mapBase, mapBase.replace("| tests | gates | L003 |", "| tests | gates | L003 L004 |"), prMap, m.map);
  assert.ok(verify(m.text, merged, m.added).some((p) => p.includes("L005 is in no system row")));            // the gap stage 18 hit
  const r = fileRows(merged, m.text, m.added);
  assert.equal(r.filed, 3);
  assert.deepEqual(r.unknown, ["L006: nosuchrow"]);
  const rows = r.text.split("\n");
  assert.ok(rows.includes("| ci | workflow | L001 L002 L005 L006 |") && rows.includes("| tests | gates | L003 L004 L005 |"), r.text);
  assert.deepEqual(verify(m.text, r.text, m.added), []);
  assert.equal(fileRows(r.text, m.text, m.added).filed, 0);                                                       // filing twice adds nothing
});

test("row tokens from the PR side are renumbered even when the target's row holds the same literal id for its own lesson", () => {
  // main's own L004 sits in the ci row; the PR's L004 (another lesson) is in the ci row too and becomes L005 there.
  const pr = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "pr lesson"));
  const main = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "main lesson"));
  const m = mergeLessons(base, main, pr);
  const withL4 = mapBase.replace("| ci | workflow | L001 L002 |", "| ci | workflow | L001 L002 L004 |");
  assert.ok(mergeMap(mapBase, withL4, withL4, m.map).split("\n").includes("| ci | workflow | L001 L002 L004 L005 |"));
});

test("updating a branch from the mainline is the same merge with the roles swapped: the mainline's ids stay", () => {
  const mine = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "my lesson", "L003"));
  const mainline = file(L(1, "one"), L(2, "two"), L(3, "three"), L(4, "main four"), L(5, "main five"));
  const m = mergeLessons(base, mainline, mine);          // target = the mainline being merged in, source = this branch
  assert.deepEqual([...m.map], [["L004", "L006"]]);
  assert.deepEqual(parseLessons(m.text).lessons.map((l) => l.id + " " + l.title), ["L001 one", "L002 two", "L003 three", "L004 main four", "L005 main five", "L006 my lesson"]);
  // the wrong direction (what the guard stops): the mainline's lessons would move instead
  assert.deepEqual([...mergeLessons(base, mine, mainline).map], [["L004", "L005"], ["L005", "L006"]]);
});
