// Gate eval (node --test tools/release/*.test.mjs; lesson L164): the scoring rules, the image checks, and the case file.
import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { tearOver, blobs, align, darkMarks, shapeChange, score, compare, runCheck, runSet, CHECKS, SETS } from "./gate-eval-core.mjs";
import { loadCases, imageLoader, evaluate } from "./gate-eval.mjs";

const dir = path.join(path.dirname(fileURLToPath(import.meta.url)), "gate-eval");
const T = (area, loose, still, sunk, float, holes) => ({ area, loose, still, sunk, float, holes });

test("the tear line is judged as Core/Rig/TearCheck.cs Over judges it", () => {
  const line = T(577, 0, 44, 9, 114, 5458);
  assert.deepEqual(tearOver(T(771, 8, 52, 34, 122, 6023), line), []);                    // exactly at every margin
  assert.equal(tearOver(T(772, 0, 44, 9, 114, 5458), line).length, 1);                   // area x1.25 + 50
  assert.equal(tearOver(T(577, 9, 44, 9, 114, 5458), line)[0], "loose 9 > 0");
  assert.equal(tearOver(T(577, 0, 44, 35, 114, 5458), line)[0], "sunk 35 > 9");                // +25 since 2026-12-05 (was +10)
  assert.deepEqual(tearOver(T(577, 0, 44, 20, 114, 5458), line), []);
  assert.deepEqual(tearOver(T(577, 0, 44, 99, 114, 5458), line, { sunk: false }), []);
  assert.equal(tearOver(T(577, 0, 44, 9, 114, 6024), line).length, 1);                   // holes x1.1 + 20
});

test("score counts catches, misses and false alarms on the cases a check can judge", () => {
  const cases = [{ id: "a", label: "FAIL" }, { id: "b", label: "FAIL" }, { id: "c", label: "PASS" }, { id: "d", label: "PASS" }, { id: "e", label: "PASS" }];
  const s = score(cases, { a: "flag", b: "pass", c: "flag", d: "pass", e: null });
  assert.deepEqual([s.judged, s.fails, s.passes], [4, 2, 2]);
  assert.deepEqual([s.catches, s.misses, s.falseAlarms], [["a"], ["b"], ["c"]]);
  assert.equal(s.catchRate, 0.5); assert.equal(s.falseAlarmRate, 0.5);
});

test("keep-or-drop: better, trade, same, worse, mixed", () => {
  const S = (c, f) => ({ catches: Array(c).fill("x"), falseAlarms: Array(f).fill("y") });
  assert.equal(compare(S(4, 6), S(7, 1)).verdict, "better");
  assert.equal(compare(S(4, 6), S(5, 6)).verdict, "better");            // one more catch, no more false alarms
  assert.equal(compare(S(4, 6), S(4, 5)).verdict, "better");            // fewer false alarms, no fewer catches
  assert.equal(compare(S(4, 6), S(5, 6), 2000, 4500).verdict, "trade"); // twice the time and over a second slower
  assert.equal(compare(S(4, 6), S(5, 6), 0.02, 300).verdict, "better"); // 300 ms more is not a trade
  assert.equal(compare(S(4, 6), S(4, 6)).verdict, "same");
  assert.equal(compare(S(4, 6), S(3, 6)).verdict, "worse");
  assert.equal(compare(S(4, 6), S(4, 7)).verdict, "worse");
  assert.equal(compare(S(4, 6), S(6, 8)).verdict, "mixed");
});

test("image checks on made-up crops: a new dark mark counts, a moved outline and a leaf do not", () => {
  const w = 96, h = 96, n = w * h;
  const body = () => { const g = new Uint8Array(n).fill(150); for (let y = 20; y < 76; y++) { g[y * w + 30] = 20; g[y * w + 66] = 20; } return g; }; // grey cloth, two dark outlines
  const before = body();
  const shifted = new Uint8Array(n).fill(150); for (let y = 20; y < 76; y++) { shifted[y * w + 33] = 20; shifted[y * w + 69] = 20; }      // outline 3 px to the right
  assert.equal(darkMarks(before, shifted, w, h), 0);
  const holed = body(); for (let y = 44; y < 50; y++) for (let x = 45; x < 51; x++) holed[y * w + x] = 15;                               // a 6x6 hole in the cloth
  assert.equal(darkMarks(before, holed, w, h), 36);
  const sh = align(before, shifted, w, h); assert.ok(Math.abs(sh.dx) <= 4 && sh.dy === 0);
  assert.deepEqual(blobs(Uint8Array.from([1, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1]), 4, 3).sort(), [1, 3]);
  // shape: a 20x20 patch turns from cloth to floor; the same patch in leaf orange is ignored
  const rgb = (g) => { const c = new Uint8Array(n * 3); for (let i = 0; i < n; i++) c[i * 3] = c[i * 3 + 1] = c[i * 3 + 2] = g[i]; return c; };
  const changed = body(); for (let y = 40; y < 60; y++) for (let x = 38; x < 58; x++) changed[y * w + x] = 60;
  assert.equal(shapeChange(before, changed, rgb(before), rgb(changed), w, h), 400);
  const leafRgb = rgb(changed); for (let y = 40; y < 60; y++) for (let x = 38; x < 58; x++) { const i = (y * w + x) * 3; leafRgb[i] = 230; leafRgb[i + 1] = 140; leafRgb[i + 2] = 60; }
  assert.equal(shapeChange(before, changed, rgb(before), leafRgb, w, h), 0);
});

test("the case file: 15 or more real cases, both labels, a source on each, every crop present", () => {
  const cases = loadCases(), ids = new Set(cases.map((c) => c.id));
  assert.ok(cases.length >= 15 && ids.size === cases.length);
  assert.ok(cases.filter((c) => c.label === "FAIL").length >= 5 && cases.filter((c) => c.label === "PASS").length >= 8);
  for (const c of cases) {
    assert.ok(["FAIL", "PASS"].includes(c.label) && c.source.length > 10 && c.what.length > 10 && ["high", "medium"].includes(c.confidence), c.id);
    for (const k of ["area", "loose", "still", "sunk", "float", "holes"]) assert.equal(typeof c.before.tear[k], "number", c.id), assert.equal(typeof c.after.tear[k], "number", c.id);
    if (c.frames) for (const f of [c.frames.before, c.frames.after]) assert.ok(fs.statSync(path.join(dir, "..", "..", "..", f)).size > 2000, f);
  }
  for (const id of ["quill-trim-back", "corvan-trim-hair", "dulcie-trim-apron", "kaelith-lying-wings", "ivo-lunge", "brega-cap-slivers", "odo-webbing", "r2-grimsby-back", "r2-ivo-back", "r2-wynn-back", "r2-merrit-back"]) assert.ok(ids.has(id), id);
  for (const members of Object.values(SETS)) for (const m of members) assert.ok(CHECKS[m], m);
});

test("today's score is the recorded one: a change to a gate or a case shows up here (update README.md with it)", () => {
  const cases = loadCases(), none = () => null;
  const tear = score(cases, runCheck("tear-line", cases, none)), see = score(cases, runCheck("see-through-0.3", cases, none)), today = score(cases, runSet(SETS["gates today"], cases, none));
  assert.deepEqual([tear.judged, tear.catches.length, tear.fails, tear.falseAlarms.length, tear.passes], [57, 1, 13, 1, 44]);
  assert.deepEqual(tear.falseAlarms, ["ivo-lunge"]);
  assert.deepEqual([see.judged, see.catches.length, see.falseAlarms.length], [5, 3, 1]);
  assert.deepEqual([today.judged, today.catches.length, today.fails, today.falseAlarms.length, today.passes], [62, 4, 16, 2, 46]);
  assert.deepEqual(today.misses, ["quill-trim-back", "corvan-trim-hair", "dulcie-trim-apron", "r2-grimsby-back", "r2-ivo-back", "r2-wynn-back", "r2-merrit-back", "r2-rowan-back", "r2-kaito-back", "r2-vaelith-back", "r2-wynn-lock-back", "r2-pike-lock-back"]);
  // The sunk margin change (+10 to +25, 2026-12-05). On the first 24 cases it was "better" (same catches, 4 fewer false
  // alarms). With the round-2 cases it is "mixed": the old margin also flagged Grimsby and Wynn, whose sunk rose 16 and
  // 12 points, and nine clean cases, among them Corvan and Abel as the SAME untrimmed model in two builds (+18, +13).
  // The record is kept as it is: the two extra flags are sunk moving between builds, not the damage (which is in the
  // hair and on the back), but the rule calls that a person's decision, not a win.
  const old = score(cases, runCheck("tear-line-sunk-10", cases, none));
  assert.deepEqual(old.catches, ["kaelith-lying-wings", "r2-grimsby-back", "r2-wynn-back"]);
  assert.deepEqual(old.falseAlarms, ["pernille-trim", "clover-trim-back", "juno-trim", "quill-two-builds", "ivo-lunge", "r2-mabon-back", "r2-quill-back", "r2-abel-back", "r2-corvan-back"]);
  assert.equal(compare(old, tear).verdict, "mixed");
  const first = cases.filter((c) => (c.round ?? 1) === 1);
  assert.equal(compare(score(first, runCheck("tear-line-sunk-10", first, none)), score(first, runCheck("tear-line", first, none))).verdict, "better");
});

test("unseen cases: the candidate image checks are scored on cases added after their thresholds were set", (t) => {
  const loader = imageLoader();
  if (!loader.ok) return t.skip("jpeg-js not installed (npm ci in unity/Tools~/models)");
  const cases = loadCases(), r = evaluate(cases, loader, 1), u = r.unseen;
  assert.deepEqual([u.cases, u.fail, u.pass], [39, 9, 30]);
  assert.ok(cases.filter((c) => c.round === 2).every((c) => c.frames && c.frames.area.includes("fixed crop rule")));
  // Recorded 2026-12-05: on unseen cases the gates in use catch none of the nine new faults, and the candidate set
  // catches two (Ivo; and Pike with the layer lock, on a holes rise of exactly 10, the threshold:
  // build noise landing on a damaged hero, not the forearm patch) with one false alarm (Quill after his fix, holes rise). That is "mixed": not adopted.
  assert.deepEqual([u.sets["gates today"].catches.length, u.sets["gates today"].falseAlarms.length], [0, 0]);
  assert.deepEqual(u.sets["candidate set"].catches, ["r2-ivo-back", "r2-pike-lock-back"]);
  assert.deepEqual(u.sets["candidate set"].falseAlarms, ["r2-quill-back"]);
  assert.equal(u.change.verdict, "mixed");
});

test("with the image library present, the image checks judge every crop pair and the full evaluation runs", (t) => {
  const loader = imageLoader();
  if (!loader.ok) return t.skip("jpeg-js not installed (npm ci in unity/Tools~/models)");
  const cases = loadCases(), r = evaluate(cases, loader, 1);
  assert.equal(r.checks["crop-dark-marks"].judged, cases.filter((c) => c.frames).length);
  assert.ok(r.checks["crop-dark-marks"].catches.includes("quill-trim-back") && r.checks["crop-dark-marks"].catches.includes("corvan-trim-hair"));
  assert.ok(r.checks["crop-shape"].catches.includes("dulcie-trim-apron"));
  assert.ok(["better", "trade", "same", "worse", "mixed"].includes(r.change.verdict));
});
