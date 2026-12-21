// Replays the auto-revert cases offline: node --test tools/release
import test from "node:test";
import assert from "node:assert/strict";
import { decide, classifyFlake, isRevert, touchesBuild, revertPlan, isBuildDispatch } from "./rollback-core.mjs";

const run = (o) => ({ id: 1, number: 700, sha: "f".repeat(40), event: "push", branch: "main", status: "completed", conclusion: "failure", attempt: 1, createdAt: "2026-12-04T10:00:00Z", ...o });
const good = { tag: "build-690", build: 690, sha: "a".repeat(40) };
const merge = (sha, pr, files = ["unity/Assets/Sigilbound/Core/Battle.cs"], branch = "feat/x") =>
  ({ sha: sha.repeat(40).slice(0, 40), subject: `Merge pull request #${pr} from eqtitan/${branch}`, parents: ["p", "q"], files });

test("one failing merge after the good build is reverted", () => {
  const c = merge("b", 90);
  const d = decide({ runs: [run({ sha: c.sha })], good, commits: [c], ancestorOk: true });
  assert.equal(d.action, "revert");
  assert.deepEqual(d.prs, [90]);
  assert.deepEqual(d.commits.map((x) => x.sha), [c.sha]);
});

test("back-to-back merges: the first merge's failed build waits for the newer build", () => {
  const first = run({ id: 1, number: 713, sha: "1".repeat(40), createdAt: "2026-12-04T20:04:42Z" });
  const middle = run({ id: 2, number: 714, sha: "2".repeat(40), conclusion: "cancelled", createdAt: "2026-12-04T20:04:57Z" });
  const last = run({ id: 3, number: 715, sha: "3".repeat(40), status: "in_progress", conclusion: null, createdAt: "2026-12-04T20:05:16Z" });
  const d = decide({ runs: [first, middle, last], target: 1, good, commits: [], ancestorOk: true });
  assert.equal(d.action, "none");
  assert.match(d.reason, /newer main build 715/);
  assert.equal(decide({ runs: [first, middle, last], good }).action, "wait");
});

test("back-to-back merges: when the stage's last build fails, every untested merge after the good build is undone, newest first", () => {
  const a = merge("b", 87), b = merge("c", 88), c = merge("d", 92);
  const d = decide({ runs: [run({ sha: c.sha, number: 715 }), run({ id: 0, number: 714, conclusion: "cancelled", createdAt: "2026-12-04T09:00:00Z" })], good, commits: [a, b, c], ancestorOk: true });
  assert.equal(d.action, "revert");
  assert.deepEqual(d.prs, [87, 88, 92]);
  assert.deepEqual(d.commits.map((x) => x.sha), [c.sha, b.sha, a.sha]);
});

test("never past the good build: commits that do not touch the build are left alone", () => {
  const docs = merge("b", 91, ["docs/sigilbound/STAGES.md"]), code = merge("c", 92);
  const d = decide({ runs: [run({ sha: code.sha })], good, commits: [docs, code], ancestorOk: true });
  assert.deepEqual(d.prs, [92]);
  assert.deepEqual(d.plan, { restore: ["unity/Assets/Sigilbound/Core/Battle.cs"], keep: [] });
  const none = decide({ runs: [run({ sha: docs.sha })], good, commits: [docs], ancestorOk: true });
  assert.equal(none.action, "stop");
  assert.match(none.reason, /not in the code/);
});

test("never revert a revert: a failing revert merge stops", () => {
  const r = merge("e", 95, ["unity/x.cs"], "auto-revert/run-123");
  const d = decide({ runs: [run({ sha: r.sha })], good, commits: [r], ancestorOk: true });
  assert.equal(d.action, "stop");
  assert.match(d.reason, /never revert a revert/);
  const plain = { sha: "9".repeat(40), subject: 'Revert "Merge pull request #90 from eqtitan/feat/x"', files: ["unity/a.cs"] };
  assert.equal(decide({ runs: [run({ sha: merge("c", 96).sha })], good, commits: [plain, merge("c", 96)], ancestorOk: true }).action, "stop");
});

test("no tagged good build, or the good build is not an ancestor: stop", () => {
  const c = merge("b", 90);
  assert.equal(decide({ runs: [run({ sha: c.sha })], good: null, commits: [c] }).action, "stop");
  assert.equal(decide({ runs: [run({ sha: c.sha })], good, commits: [c], ancestorOk: false }).action, "stop");
  assert.equal(decide({ runs: [run({ sha: good.sha })], good, commits: [] }).action, "stop");
});

test("a known flake is re-run once, then stops without reverting", () => {
  const c = merge("b", 90), flake = { kind: "unity-licence", line: "assigned no seat" };
  assert.equal(decide({ runs: [run({ sha: c.sha, flake })], good, commits: [c], ancestorOk: true }).action, "rerun");
  const again = decide({ runs: [run({ sha: c.sha, flake, attempt: 2 })], good, commits: [c], ancestorOk: true });
  assert.equal(again.action, "stop");
  assert.match(again.reason, /twice/);
});

test("one at a time: an open auto-revert PR is moved forward and nothing new starts", () => {
  const runs = [run({ sha: merge("b", 90).sha })];
  const pr = { number: 99, headSha: "c".repeat(40), branch: "auto-revert/run-1" };
  assert.equal(decide({ runs, good, openPr: { ...pr, check: null } }).action, "dispatch-checks");
  assert.equal(decide({ runs, good, openPr: { ...pr, check: { status: "in_progress" } } }).action, "wait");
  assert.equal(decide({ runs, good, openPr: { ...pr, check: { status: "completed", conclusion: "success" } } }).action, "merge");
  const bad = decide({ runs, good, openPr: { ...pr, check: { status: "completed", conclusion: "failure" } } });
  assert.equal(bad.action, "stop");
  assert.equal(bad.stuck, true);
});

test("handled failures are not acted on twice; green, cancelled and running builds do nothing", () => {
  const r = run({ sha: merge("b", 90).sha });
  assert.equal(decide({ runs: [r], good, handled: ["1:1"] }).action, "none");
  assert.equal(decide({ runs: [run({ conclusion: "success" })] }).action, "resolved");
  assert.equal(decide({ runs: [run({ conclusion: "cancelled" })] }).action, "none");
  assert.equal(decide({ runs: [run({ status: "queued", conclusion: null })] }).action, "wait");
  assert.equal(decide({ runs: [run({ event: "workflow_dispatch", isBuild: false })] }).action, "none");
  assert.equal(decide({ runs: [run({ branch: "aaa/x" })] }).action, "none");
});

test("a run where only release-check failed is not reverted", () => {
  const c = merge("b", 90);
  assert.equal(decide({ runs: [run({ sha: c.sha, failedJobs: [] })], good, commits: [c], ancestorOk: true }).action, "stop");
  assert.equal(decide({ runs: [run({ sha: c.sha, failedJobs: ["linux-preview"] })], good, commits: [c], ancestorOk: true }).action, "revert");
});

test("too many commits to undo automatically stops", () => {
  const cs = "bcdefghijkl".split("").map((ch, i) => merge(ch, 80 + i));
  assert.equal(decide({ runs: [run({ sha: cs[10].sha })], good, commits: cs, ancestorOk: true }).action, "stop");
  assert.equal(decide({ runs: [run({ sha: cs[6].sha })], good, commits: cs.slice(0, 7), ancestorOk: true }).action, "revert");
});

test("flake signatures from real job logs (December 2026)", () => {
  assert.equal(classifyFlake("2026-12-04T04:52:53.0541980Z ##[error] Unity processed the activation request but assigned no seat.\n").kind, "unity-licence");
  assert.equal(classifyFlake("> Could not GET 'https://repo.maven.apache.org/x.pom'. Received status code 429 from server: Too Many Requests").kind, "maven-429");
  // Printed by green runs too (L153): not a flake on its own.
  assert.equal(classifyFlake("[Licensing::Module] Error: Access token is unavailable; failed to update\nBuild succeeded!"), null);
  assert.equal(classifyFlake("FAIL: shots.log has no DONE line (the tour did not finish)\nWARN: the tour stalled (watchdog lines from shots.log):").kind, "smoke-stall");
  assert.equal(classifyFlake("FAIL: shots.log has no DONE line\nWARN: the tour stalled\nFAIL: an exception in Sigilbound code"), null);
  assert.equal(classifyFlake("##[error]Smoke tour failed (details above)"), null);
});

test("an open auto-revert PR is closed once main is green, and stops when it conflicts (#269, L463)", () => {
  const pr = { number: 269, headSha: "h", branch: "auto-revert/run-1", check: { status: "completed", conclusion: "success" } };
  const red = run({ id: 1, number: 2098, sha: "bad", createdAt: "2026-12-19T03:28:57Z" });
  const green = run({ id: 2, number: 2117, sha: "fix", conclusion: "success", createdAt: "2026-12-19T05:08:02Z" });
  const d = decide({ runs: [red, green], openPr: pr });
  assert.equal(d.action, "superseded"); assert.equal(d.run.number, 2117); assert.equal(d.pr.number, 269);
  assert.equal(decide({ runs: [red, green], openPr: { ...pr, conflict: true } }).action, "superseded");
  const next = run({ id: 4, number: 2122, status: "queued", conclusion: null, createdAt: "2026-12-19T07:00:00Z" });
  assert.equal(decide({ runs: [next, red, green], openPr: pr }).run.number, 2117, "a queued build after the green one changes nothing");
  assert.equal(decide({ runs: [next, red], openPr: pr }).action, "merge");
  assert.equal(decide({ runs: [red], openPr: pr }).action, "merge", "main still red: the revert goes on");
  const stuck = decide({ runs: [red], openPr: { ...pr, conflict: true } });
  assert.equal(stuck.action, "stop"); assert.equal(stuck.stuck, true);
  assert.equal(decide({ runs: [red, run({ id: 3, number: 2120, status: "completed", conclusion: "cancelled", createdAt: "2026-12-19T06:00:00Z" })], openPr: pr }).action, "merge", "a cancelled build proves nothing");
});

test("a tour cut off by a slow runner is re-run once, never reverted (L460)", () => {
  const T = "2026-12-21T15:01:02.0000000Z ", err = (m) => `${T}##[error]${m}\n`;
  const slow = `${T}stopping the player: time limit of 480 s\n`, cut = err("Tour incomplete: matrix tablet-4x3-land: 1 missing: matrix-battle-boss-staged; the tour did not reach DONE"), exit = err("Process completed with exit code 1.");
  const f = classifyFlake(slow + cut + exit);
  assert.equal(f.kind, "tour-cut-off");
  assert.match(f.line, /^##\[error\]Tour incomplete: matrix tablet-4x3-land: 1 missing: matrix-battle-boss-staged/);
  assert.equal(classifyFlake(slow + cut + err("Tour incomplete: perf 960x540: no full report for: after") + exit).kind, "tour-cut-off");
  // A real fault beside it, or a player that ended by itself (a crash), is not the runner's fault.
  assert.equal(classifyFlake(slow + cut + err("A display-matrix shot is over its performance budget (SBOVER lines above)") + exit), null);
  assert.equal(classifyFlake(slow + cut + err("Battle layout rules broken at tablet-4x3-land (SBLAYOUT; B9)") + exit), null);
  assert.equal(classifyFlake(`${T}player exited with 139\n` + cut + exit), null);
  // The step's own script is echoed in the log: that text is no error line.
  assert.equal(classifyFlake(`${T}\u001b[36;1mnode tools/ci/tour-check.mjs matrix\u001b[0m\n` + slow + exit), null);
});

test("the revert plan restores every undone file except docs a kept commit also changed", () => {
  const p = revertPlan(
    [{ files: ["unity/a.cs", "docs/sigilbound/brain/LESSONS.md", "tools/x.sh"] }, { files: ["unity/b.cs", "unity/a.cs"] }],
    [{ files: ["docs/sigilbound/brain/LESSONS.md", "docs/sigilbound/STAGES.md"] }]);
  assert.deepEqual(p.restore, ["tools/x.sh", "unity/a.cs", "unity/b.cs"]);
  assert.deepEqual(p.keep, ["docs/sigilbound/brain/LESSONS.md"]);
});

test("helpers", () => {
  assert.ok(isRevert({ subject: 'Revert "x"' }));
  assert.ok(isRevert({ subject: "Merge pull request #5 from eqtitan/auto-revert/run-1" }));
  assert.ok(!isRevert({ subject: "Merge pull request #5 from eqtitan/feat/revert-button" }));
  assert.ok(touchesBuild(["public/game/version.js"]));
  assert.ok(touchesBuild([".github/workflows/sigilbound-unity.yml"]));
  assert.ok(!touchesBuild(["docs/a.md", "public/game/data.js", ".github/workflows/sigilbound-rollback.yml"]));
});

test("a proof dispatch on main is never a build; build-apk is, checks-only is not (isBuildDispatch)", () => {
  const jobs = (o) => Object.entries(o).map(([name, conclusion]) => ({ name, conclusion }));
  assert.equal(isBuildDispatch(jobs({ "proof-run": "skipped", checks: "success", secrets: "success", android: "failure" })), true);
  assert.equal(isBuildDispatch(jobs({ "proof-run": "success", checks: "success", secrets: "success", android: "skipped", "linux-preview": "failure" })), false);
  assert.equal(isBuildDispatch(jobs({ "proof-run": "success", secrets: null })), false, "a proof still in progress");
  assert.equal(isBuildDispatch(jobs({ checks: "success", secrets: "skipped" })), false, "checks-only");
  assert.equal(isBuildDispatch(jobs({ checks: "success", secrets: "success" })), true, "a run from before proof-run existed");
  // decide() skips a failed proof on main and judges the build before it.
  const proof = run({ id: 2, number: 702, sha: "2".repeat(40), event: "workflow_dispatch", isBuild: false, createdAt: "2026-12-04T11:00:00Z" });
  const build = run({ id: 1, number: 701, conclusion: "success" });
  assert.notEqual(decide({ runs: [build, proof], good, commits: [], ancestorOk: true }).action, "revert");
});
