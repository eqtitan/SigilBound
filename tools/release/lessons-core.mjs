// Merging the project brain without hand renumbering (lesson L179; used by tools/release/lessons-merge.mjs).
// Every branch numbers its new lessons from main's last id, so two branches always collide: both add "## L179" at the end
// of LESSONS.md and both add ids to the same MAP.md rows. This module does the merge by meaning instead of by lines:
//   - a lesson the branch ADDED (its id is not in the merge base) gets the next free id after the target's last one;
//   - a lesson both sides already had keeps its id; the branch's edit to it is kept when the target did not change it;
//   - the branch's new ids in MAP.md rows and graph lines are carried over under their new numbers;
//   - in the branch's other files, only the lines the branch itself added have its new ids rewritten.
// Pure functions on text: no git, no files (lessons-merge.mjs does those).

const HEAD = /^## (L\d+) - /;
export const num = (id) => parseInt(id.slice(1), 10);
export const idOf = (n) => "L" + String(n).padStart(3, "0");

// LESSONS.md -> { preamble, lessons: [{ id, title, text }] } (text is the whole entry, heading included, no trailing blank lines).
export function parseLessons(text) {
  const lines = text.replace(/\r\n/g, "\n").split("\n");
  const lessons = []; let pre = [], cur = null;
  for (const l of lines) {
    const m = HEAD.exec(l);
    if (m) { if (cur) lessons.push(cur); cur = { id: m[1], title: l.slice(m[0].length).trim(), lines: [l] }; }
    else if (cur) cur.lines.push(l); else pre.push(l);
  }
  if (cur) lessons.push(cur);
  const trim = (a) => { a = a.slice(); while (a.length && a[a.length - 1].trim() === "") a.pop(); return a.join("\n"); };
  return { preamble: trim(pre), lessons: lessons.map((x) => ({ id: x.id, title: x.title, text: trim(x.lines) })) };
}

// Replace whole lesson ids by the map ("L179" -> "L185"), all at once (so L179->L180 and L180->L181 do not chain).
export function remap(text, map) {
  if (!map || map.size === 0) return text;
  return text.replace(/\bL\d{3,}\b/g, (id) => map.get(id) ?? id);
}

// The id map for a branch: its lessons whose id the base does not have, in order, numbered after the target's last id.
// A lesson the target already holds under the same title (the branch was merged before, or main was merged into it) maps
// to the target's id and is not added again.
export function planIds(base, ours, theirs) {
  const baseIds = new Set(base.lessons.map((l) => l.id));
  const oursByTitle = new Map(ours.lessons.map((l) => [l.title, l.id]));
  const oursByIdTitle = new Set(ours.lessons.map((l) => l.id + "\n" + l.title));
  let next = Math.max(0, ...ours.lessons.map((l) => num(l.id))) + 1;
  const map = new Map(), added = [];
  for (const l of theirs.lessons) {
    if (baseIds.has(l.id) || oursByIdTitle.has(l.id + "\n" + l.title)) continue; // a lesson both sides know
    if (oursByTitle.has(l.title)) { map.set(l.id, oursByTitle.get(l.title)); continue; } // already in the target under another id
    map.set(l.id, idOf(next++)); added.push(l);
  }
  return { map, added };
}

// LESSONS.md merged: the target's file, the branch's edits to shared lessons where the target left them alone, then the
// branch's new lessons under their new ids. Returns { text, map, added: [new ids], conflicts: [ids both sides edited] }.
export function mergeLessons(baseText, oursText, theirsText) {
  const base = parseLessons(baseText), ours = parseLessons(oursText), theirs = parseLessons(theirsText);
  const { map, added } = planIds(base, ours, theirs);
  const baseBy = new Map(base.lessons.map((l) => [l.id, l.text])), theirsBy = new Map(theirs.lessons.map((l) => [l.id, l]));
  const conflicts = [];
  const out = ours.lessons.map((l) => {
    const b = baseBy.get(l.id), t = theirsBy.get(l.id);
    if (b === undefined || !t || t.title !== l.title || t.text === b) return l.text; // not shared, or the branch left it alone
    if (l.text === b) return remap(t.text, map);                                     // only the branch edited it
    if (l.text !== t.text) conflicts.push(l.id);                                     // both edited: the target's text stays
    return l.text;
  });
  for (const l of added) out.push(remap(l.text, map));
  const eol = oursText.includes("\r\n") ? "\r\n" : "\n";
  const text = [ours.preamble, ...out].filter((s) => s !== "").join("\n\n") + "\n";
  return { text: text.replace(/\n/g, eol), map, added: added.map((l) => map.get(l.id)), conflicts };
}

// MAP.md merged: the target's file plus what the branch added. Table rows (| system | covers | ids |): the ids the branch
// added to a row (not in the base's row), remapped, are appended to the target's row; a row only the branch has is added
// after the last row. Graph lines the branch added go in before the mermaid block's closing fence, remapped.
export function mergeMap(baseText, oursText, theirsText, map) {
  const N = (s) => s.replace(/\r\n/g, "\n").split("\n");
  const base = N(baseText), ours = N(oursText), theirs = N(theirsText);
  const row = (l) => { const m = /^\|\s*([^|]+?)\s*\|(.*)\|\s*([^|]*?)\s*\|\s*$/.exec(l); return m && !/^-+$/.test(m[1]) && m[1] !== "System" ? { name: m[1], ids: m[3].split(/\s+/).filter((x) => /^L\d+$/.test(x)) } : null; };
  const rows = (ls) => { const r = new Map(); for (const l of ls) { const x = row(l); if (x) r.set(x.name, { ...x, line: l }); } return r; };
  const bRows = rows(base), tRows = rows(theirs);
  const moved = new Set(map.keys());
  let lastRow = -1;
  const out = ours.map((l, i) => {
    const x = row(l);
    if (!x) return l;
    lastRow = i;
    const t = tRows.get(x.name); if (!t) return l;
    const b = new Set(bRows.get(x.name)?.ids ?? []);
    const have = new Set(x.ids);
    // An id the branch added to this row: its own new lessons (remapped) and older lessons it newly linked here.
    const add = t.ids.filter((id) => moved.has(id) || !b.has(id)).map((id) => map.get(id) ?? id).filter((id) => !have.has(id) && have.add(id));
    return add.length ? l.replace(/\s*\|\s*$/, " " + add.join(" ") + " |") : l;
  });
  const newRows = [...tRows.values()].filter((t) => !bRows.has(t.name) && !rows(ours).has(t.name)).map((t) => remap(t.line, map));
  if (newRows.length && lastRow >= 0) out.splice(lastRow + 1, 0, ...newRows);
  // Graph lines: anything arrow-shaped the branch has and the base does not.
  const arrow = (l) => /^\s*L\d+\s*-->/.test(l);
  const baseArrows = new Set(base.filter(arrow).map((l) => l.trim()));
  const oursArrows = new Set(out.filter(arrow).map((l) => l.trim()));
  const addArrows = theirs.filter(arrow).filter((l) => !baseArrows.has(l.trim())).map((l) => remap(l, map)).filter((l) => !oursArrows.has(l.trim()) && oursArrows.add(l.trim()));
  if (addArrows.length) {
    let open = out.findIndex((l) => l.trim().startsWith("```mermaid")), close = -1;
    if (open >= 0) close = out.findIndex((l, i) => i > open && l.trim() === "```");
    if (close >= 0) out.splice(close, 0, ...addArrows); else out.push(...addArrows);
  }
  const eol = oursText.includes("\r\n") ? "\r\n" : "\n";
  return out.join(eol);
}

// File lessons in the rows their own "- Systems: a, b" line names (stage 18: six new lessons were in MAP.md's graph but
// in no system row, because their branches added the graph edge only). ids: the lessons to file (the ones this merge
// added). Returns the map text and the system names that have no row (reported, not invented).
export function fileRows(mapText, lessonsText, ids) {
  const eol = mapText.includes("\r\n") ? "\r\n" : "\n", lines = mapText.replace(/\r\n/g, "\n").split("\n"), unknown = [];
  const sys = new Map(parseLessons(lessonsText).lessons.map((l) => [l.id, (/^- Systems:\s*(.+)$/m.exec(l.text)?.[1] ?? "").split(",").map((x) => x.trim()).filter(Boolean)]));
  const rowAt = (name) => lines.findIndex((l) => { const c = l.split("|"); return c.length >= 5 && c[0].trim() === "" && c[1].trim() === name; });
  let filed = 0;
  for (const id of ids) for (const name of sys.get(id) ?? []) {
    const i = rowAt(name);
    if (i < 0) { unknown.push(id + ": " + name); continue; }
    const cells = lines[i].split("|"), last = cells.length - 2;                       // "| name | covers | ids |" -> ["", name, covers, ids, ""]
    if (cells[last].split(/\s+/).includes(id)) continue;
    cells[last] = " " + (cells[last].trim() + " " + id).trim() + " "; lines[i] = cells.join("|"); filed++;
  }
  return { text: lines.join(eol), filed, unknown };
}

// Another file of the branch: rewrite the branch's new ids, but only on lines the branch added (addedLines: the "+" lines of
// its diff against the base, without the "+"). A line main already had keeps its ids: there L179 is main's own lesson.
export function remapAddedLines(text, addedLines, map) {
  if (!map || map.size === 0) return { text, changed: 0 };
  const eol = text.includes("\r\n") ? "\r\n" : "\n";
  const want = new Map();
  for (const l of addedLines) { const k = l.replace(/\r$/, ""); if (/\bL\d{3,}\b/.test(k) && remap(k, map) !== k) want.set(k, (want.get(k) ?? 0) + 1); }
  let changed = 0;
  const out = text.replace(/\r\n/g, "\n").split("\n").map((l) => {
    const n = want.get(l); if (!n) return l;
    want.set(l, n - 1); changed++;
    return remap(l, map);
  });
  return { text: out.join(eol), changed };
}

// Changelog.txt ("## YYYY-MM-DD | Title [| tester]" entries, newest first): the file's own rule is that a merged branch's
// entry goes ON TOP with the merge date, because the game only shows entries above the last one a player saw (L078).
// Returns the target's file with the branch's new entries (not in the base, not already in the target by title) moved to
// the top under the given date, in the branch's order; moved lists their titles.
export function parseChangelog(text) {
  const lines = text.replace(/\r\n/g, "\n").split("\n"), head = [], entries = []; let cur = null;
  for (const l of lines) {
    const m = /^## (\d{4}-\d{2}-\d{2}) \| (.*)$/.exec(l);
    if (m) { cur = { date: m[1], rest: m[2].trim(), body: [] }; entries.push(cur); }
    else if (cur) cur.body.push(l); else head.push(l);
  }
  const trim = (a) => { a = a.slice(); while (a.length && a[a.length - 1].trim() === "") a.pop(); return a; };
  return { head: trim(head), entries: entries.map((e) => ({ date: e.date, rest: e.rest, title: e.rest.split("|")[0].trim(), body: trim(e.body) })) };
}

export function mergeChangelog(baseText, oursText, theirsText, date) {
  const base = parseChangelog(baseText), ours = parseChangelog(oursText), theirs = parseChangelog(theirsText);
  const inBase = new Set(base.entries.map((e) => e.title));
  // Our own copy may already hold the branch's entries where a union merge left them (below newer ones): take them out and
  // put them back on top. An entry the target had before the merge (it is in the base, or only the target has it) stays.
  const theirTitles = new Set(theirs.entries.filter((e) => !inBase.has(e.title)).map((e) => e.title));
  const oursOnly = new Set(ours.entries.filter((e) => !theirTitles.has(e.title)).map((e) => e.title));
  const fresh = theirs.entries.filter((e) => !inBase.has(e.title) && !oursOnly.has(e.title));
  const keep = ours.entries.filter((e) => !fresh.some((f) => f.title === e.title));
  const block = (e, d) => ["## " + d + " | " + e.rest, ...e.body].join("\n");
  const eol = oursText.includes("\r\n") ? "\r\n" : "\n";
  const text = [ours.head.join("\n"), ...fresh.map((e) => block(e, date)), ...keep.map((e) => block(e, e.date))].filter((s) => s !== "").join("\n\n") + "\n";
  return { text: text.replace(/\n/g, eol), moved: fresh.map((e) => e.title) };
}

// Checks on a merged brain: ids unique and sequential from L001, every lesson linked from MAP.md (BrainTests' rules).
export function verify(lessonsText, mapText, added = []) {
  const ids = parseLessons(lessonsText).lessons.map((l) => l.id), problems = [];
  ids.forEach((id, i) => { if (num(id) !== i + 1) problems.push(`${id} at position ${i + 1} (ids must run L001, L002, ... with no gap or repeat)`); });
  const linked = new Set(mapText.match(/\bL\d{3,}\b/g) ?? []);
  for (const id of ids) if (!linked.has(id)) problems.push(`${id} is not linked from MAP.md`);
  // a lesson this merge added must sit in a system ROW, not only in the graph
  const inRows = new Set(mapText.replace(/\r\n/g, "\n").split("\n").filter((l) => /^\|/.test(l)).join(" ").match(/\bL\d{3,}\b/g) ?? []);
  for (const id of added) if (!inRows.has(id)) problems.push(`${id} is in no system row of MAP.md (its "Systems:" line names no row that exists)`);
  return problems.slice(0, 12);
}
