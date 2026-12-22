// node --test tools/release/*.test.mjs
import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import { readLessons, search, words, parseArgs } from "./lessons-find.mjs";

const lesson = (id, title, systems, status, body, related = "none") => `## ${id} - ${title}
- Status: ${status}
- Systems: ${systems}
- Symptom: ${body}
- Cause: x
- Fix: x
- Prevention: look at it
- Related: ${related}
- Evidence: x
`;
const sample = readLessons("# Lessons\n\n" + [
  lesson("L001", "Capes hang like boards", "rig-runtime", "solved", "the cloth never moved"),
  lesson("L002", "A button is cut off", "ui", "open", "the text ran out of its box", "L001"),
  lesson("L003", "Build queue", "ci", "open", "a cape build was cancelled", "L001"),
].join("\n"));

test("a title match comes before a mention, and plurals match", () => {
  assert.deepEqual(search(sample, { query: "cape" }).map((l) => l.id), ["L001", "L003"]);
  assert.deepEqual(words("Capes cape in glass"), ["cape", "glass"]);
});
test("system and open filter; without words the most cited lesson leads", () => {
  assert.deepEqual(search(sample, { system: "ui", open: true }).map((l) => l.id), ["L002"]);
  assert.equal(search(sample, {})[0].id, "L001");
});
test("no match gives an empty list, and max caps it", () => {
  assert.equal(search(sample, { query: "submarine" }).length, 0);
  assert.equal(search(sample, { max: 1 }).length, 1);
});
test("arguments", () => {
  const o = parseArgs(["--system", "ui", "--max", "3", "bar", "--open"]);
  assert.deepEqual([o.system, o.max, o.open, o.query], ["ui", 3, true, ["bar"]]);
});
test("the real lessons file parses, and an answer stays short", () => {
  const all = readLessons(fs.readFileSync(new URL("../../docs/sigilbound/brain/LESSONS.md", import.meta.url), "utf8"));
  assert.ok(all.length > 400 && all.every((l) => l.status && l.systems[0] && l.prevention));
  assert.ok(search(all, { query: "cape through legs" }).some((l) => l.systems.includes("rig-runtime")));
});
// The rules that load by themselves only help if they are short and their paths exist.
test("rule files stay short, point at real folders and cite real lessons", () => {
  const root = new URL("../../", import.meta.url), dir = new URL(".claude/rules/", root);
  const ids = new Set(readLessons(fs.readFileSync(new URL("docs/sigilbound/brain/LESSONS.md", root), "utf8")).map((l) => l.id));
  for (const f of fs.readdirSync(dir)) {
    const text = fs.readFileSync(new URL(f, dir), "utf8"), [, head, body] = text.split(/^---$/m);
    assert.ok(body.trim().split("\n").length <= 30, `${f} is over 30 lines`);
    const paths = [...head.matchAll(/- "([^"]+)"/g)].map((m) => m[1]);
    assert.ok(paths.length, `${f} has no paths`);
    for (const p of paths) assert.ok(fs.existsSync(new URL(p.replace(/\*\*.*$/, ""), root)), `${f}: ${p} does not exist`);
    for (const id of body.match(/\bL\d{3}\b/g) ?? []) assert.ok(ids.has(id), `${f} cites ${id}, which does not exist`);
  }
});
// A branch from before 2026-12-22 still carries the log inside SKILL.md, and merge=union quietly puts it back.
test("the character TD's playbook stays short: its log is in log.md", () => {
  const text = fs.readFileSync(new URL("../../.claude/skills/character-td/SKILL.md", import.meta.url), "utf8");
  const log = text.split(/^## 6\. Log.*$/m)[1].trim().split("\n");
  assert.ok(log.length <= 3, "SKILL.md has log entries after its section 6: move the branch's own new lines to log.md beside it and delete the rest");
});
