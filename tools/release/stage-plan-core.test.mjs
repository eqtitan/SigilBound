// Stage planning decisions (node --test tools/release/*.test.mjs; lesson L165)
import test from "node:test";
import assert from "node:assert/strict";
import { notReady, checksState, planStage, report } from "./stage-plan-core.mjs";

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
      stage.push(p.number); return { ok: true, ids: p.number === 3 ? ["L164", "L165"] : [] };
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
  assert.match(text, /Merges clean as one stage, in this order \(2\):\n  #3  PR 3  \[lessons L164-L165\]\n  #7  PR 7/);
  assert.match(text, /checks red: #11 #12/);
  assert.match(text, /draft: #13/);
});

test("plan: --max caps the stage and says so", () => {
  const plan = planStage([pr(1), pr(2), pr(3)], { max: 2, tryMerge: () => ({ ok: true }), alone: () => true, touches: () => [] });
  assert.deepEqual(plan.taken.map((t) => t.pr.number), [1, 2]);
  assert.equal(plan.left[0].kind, "full");
});
