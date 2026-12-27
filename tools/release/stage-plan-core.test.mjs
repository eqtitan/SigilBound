// Stage planning decisions (node --test tools/release/*.test.mjs; lesson L215)
import test from "node:test";
import assert from "node:assert/strict";
import { notReady, checksState, planStage, report, buildErrors, fromRest } from "./stage-plan-core.mjs";

const pr = (number, o = {}) => ({ number, title: `PR ${number}`, labels: [{ name: "stage:auto-ok" }], isDraft: false, baseRefName: "main",
  statusCheckRollup: [{ name: "checks", status: "COMPLETED", conclusion: "SUCCESS" }, { name: "android", status: "COMPLETED", conclusion: "SKIPPED" }], ...o });

test("ready: auto-ok label, green checks on its head, on main, not a draft, no owner-hold", () => {
  assert.equal(notReady(pr(1)), null);
  assert.equal(notReady(pr(1, { isDraft: true })), "draft");
  assert.match(notReady(pr(1, { baseRefName: "ci/proof-only" })), /stacked on ci\/proof-only/);
  assert.equal(notReady(pr(1, { labels: [{ name: "stage:auto-ok" }, { name: "owner-hold" }] })), "owner-hold");
  assert.equal(notReady(pr(1, { labels: [] })), "no stage label yet");
  assert.match(notReady(pr(1, { labels: [{ name: "stage:art" }] })), /needs the owner \(stage:art\)/);
  assert.match(notReady(pr(1, { labels: ["stage:art", "stage:balance"] })), /stage:art, stage:balance/);
  assert.equal(notReady(pr(1, { labels: [{ name: "stage:art" }] }), { kind: "any" }), null);
});

test("checks: the checks job decides; running, red and missing are not green", () => {
  assert.equal(checksState(pr(1)), "green");
  assert.equal(checksState(pr(1, { statusCheckRollup: [{ name: "checks", status: "IN_PROGRESS", conclusion: "" }] })), "running");
  assert.equal(checksState(pr(1, { statusCheckRollup: [{ name: "checks", status: "COMPLETED", conclusion: "FAILURE" }] })), "red");
  assert.equal(checksState(pr(1, { statusCheckRollup: [{ name: "label", status: "COMPLETED", conclusion: "SUCCESS" }] })), "none");
  // A PR run and a push run on the same head: both must be green.
  assert.equal(checksState(pr(1, { statusCheckRollup: [{ name: "checks", status: "COMPLETED", conclusion: "SUCCESS" }, { name: "checks", status: "COMPLETED", conclusion: "CANCELLED" }] })), "red");
  assert.equal(notReady(pr(1, { statusCheckRollup: [] })), "no checks run on its head");
  assert.equal(notReady(pr(1, { statusCheckRollup: [{ name: "checks", status: "QUEUED" }] })), "checks running");
});

test("plan: oldest first; a PR that collides is left with the PR it collides with; one that fails alone needs a rebase", () => {
  const files = { 3: ["a.cs"], 5: ["a.cs", "b.cs"], 7: ["c.cs"], 9: ["old.cs"] };
  const stage = [];
  const plan = planStage([pr(7), pr(3), pr(9), pr(5)], {
    tryMerge: (p) => {
      if (p.number === 9) return { ok: false, files: ["old.cs"] };
      const hit = stage.find((n) => files[n].some((f) => files[p.number].includes(f)));
      if (hit) return { ok: false, files: files[p.number].filter((f) => files[hit].includes(f)) };
      stage.push(p.number); return { ok: true, ids: p.number === 3 ? ["L164", "L215"] : [] };
    },
    alone: (p) => p.number !== 9,
    touches: (p) => files[p.number],
  });
  assert.deepEqual(plan.taken.map((t) => t.pr.number), [3, 7]);
  assert.deepEqual(plan.left.map((l) => [l.pr.number, l.kind]), [[5, "pr"], [9, "main"]]);
  assert.deepEqual(plan.left[0].with, [3]);
  assert.match(plan.left[0].why, /conflicts with #3 \(a\.cs\)/);
  assert.match(plan.left[1].why, /rebase/);
  const text = report(plan, [{ pr: pr(11), why: "checks red" }, { pr: pr(12), why: "checks red" }, { pr: pr(13), why: "draft" }]);
  assert.match(text, /Merges clean as one stage, in this order \(2\):\n  #3  PR 3  \[lessons L164-L215\]\n  #7  PR 7/);
  assert.match(text, /checks red: #11 #12/);
  assert.match(text, /draft: #13/);
});

test("plan: --max caps the stage and says so", () => {
  const plan = planStage([pr(1), pr(2), pr(3)], { max: 2, tryMerge: () => ({ ok: true }), alone: () => true, touches: () => [] });
  assert.deepEqual(plan.taken.map((t) => t.pr.number), [1, 2]);
  assert.equal(plan.left[0].kind, "full");
});

test("plan with a compile step: a PR that merges clean but breaks the build is taken out again, with the error", () => {
  const stage = [], undone = [];
  const plan = planStage([pr(77), pr(121), pr(154)], {
    tryMerge: (p) => { stage.push(p.number); return { ok: true }; },
    alone: () => true, touches: () => [],
    verify: (p) => stage.includes(77) && stage.includes(154) ? { ok: false, why: "unity/Tests~/CiWorkflowTests.cs(96): CS0128 A local variable named 'core' is already defined" } : { ok: true },
    undo: (p) => { undone.push(p.number); stage.splice(stage.indexOf(p.number), 1); },
  });
  assert.deepEqual(plan.taken.map((t) => t.pr.number), [77, 121]);
  assert.deepEqual(undone, [154]);
  assert.equal(plan.left[0].kind, "build");
  assert.match(plan.left[0].why, /merges clean but does not build with the PRs before it: unity\/Tests~\/CiWorkflowTests\.cs\(96\): CS0128/);
  assert.match(report({ ...plan, built: "The set above compiles together; the PRs that broke the build are listed below." }, []), /in this order \(2\):[\s\S]*The set above compiles together/);
  // the first PR failing by itself is "on main"
  const alone = planStage([pr(5)], { tryMerge: () => ({ ok: true }), alone: () => true, touches: () => [], verify: () => ({ ok: false, why: "x.cs(1): CS1002 ; expected" }), undo: () => {} });
  assert.match(alone.left[0].why, /does not build on main/);
});

test("build errors are read from a dotnet log: file, line, code, message; repeats dropped", () => {
  const log = [
    "C:\\Users\\x\\AppData\\Local\\Temp\\sb-stage-plan-ab12\\unity\\Tests~\\CiWorkflowTests.cs(96,20): error CS0128: A local variable or function named 'core' is already defined in this scope [C:\\Users\\x\\AppData\\Local\\Temp\\sb-stage-plan-ab12\\unity\\Tests~\\CoreTests.csproj]",
    "C:\\Users\\x\\AppData\\Local\\Temp\\sb-stage-plan-ab12\\unity\\Tests~\\CiWorkflowTests.cs(96,20): error CS0128: A local variable or function named 'core' is already defined in this scope [C:\\Users\\x\\AppData\\Local\\Temp\\sb-stage-plan-ab12\\unity\\Tests~\\CoreTests.csproj]",
    "/tmp/sb-stage-plan-zz/unity/Assets/Sigilbound/Client/App.cs(12,5): error CS0103: The name 'Foo' does not exist in the current context [/tmp/sb-stage-plan-zz/unity/Tests~/CompileCheck/Client.csproj]",
    "    1 Warning(s)",
  ].join("\n");
  assert.deepEqual(buildErrors(log), [
    "unity/Tests~/CiWorkflowTests.cs(96): CS0128 A local variable or function named 'core' is already defined in this scope",
    "unity/Assets/Sigilbound/Client/App.cs(12): CS0103 The name 'Foo' does not exist in the current context",
  ]);
  assert.deepEqual(buildErrors("Build succeeded.\n    0 Error(s)"), []);
});


test("a PR read over REST: a re-run replaces its own suite's run, another suite's red run still counts", () => {
  const pull = { number: 7, title: "x", draft: false, labels: [{ name: "stage:auto-ok" }], base: { ref: "main" }, head: { sha: "abc" } };
  const c = (id, suite, conclusion, status = "completed") => ({ id, name: "checks", status, conclusion, check_suite: { id: suite } });
  assert.equal(notReady(fromRest(pull, [c(1, 1, "failure"), c(2, 1, "success")])), null);
  assert.equal(notReady(fromRest(pull, [c(2, 1, "success"), c(1, 2, "failure")])), "checks red");
  assert.equal(notReady(fromRest(pull, [c(1, 1, null, "in_progress")])), "checks running");
  assert.equal(notReady(fromRest(pull)), "no checks run on its head");
  assert.equal(notReady(fromRest({ ...pull, draft: true })), "draft");
  assert.match(notReady(fromRest({ ...pull, base: { ref: "x" } })), /stacked on x/);
});
