// Daily batched proofs, offline: node --test tools/release/*.test.mjs (docs/sigilbound/studio/PROOFS.md, L220)
import test from "node:test";
import assert from "node:assert/strict";
import { fold, heroList, pickBatch, takeOursOk, batchName, requestProblems, batchReport, blockingBuilds, proofResult } from "./proof-core.mjs";

const req = (id, heroes, o = {}) => ({ id, at: `2026-12-05T0${id.length}:00:00Z`, state: "waiting", branch: `aaa/${id}`, sha: "a".repeat(40), heroes, ...o });

test("the log folds to each request's last state; a torn line is skipped", () => {
  const r = fold([
    JSON.stringify({ id: "p1", at: "2026-12-05T01:00:00Z", state: "waiting", branch: "aaa/x", heroes: ["vex"] }),
    "{\"id\": \"p2\", \"sta",
    JSON.stringify({ id: "p1", at: "2026-12-05T03:00:00Z", state: "batched", batch: "proof/batch-1" }),
  ]);
  assert.equal(r.length, 1);
  assert.equal(r[0].state, "batched");
  assert.deepEqual(r[0].heroes, ["vex"], "earlier fields survive a state change");
});

test("a batch shoots every hero: at most 6 heroes, oldest first, later small requests fill the gap", () => {
  const rs = [req("a", ["vex", "azura", "brega"]), req("bb", ["hask", "mira", "odo", "lucan"]), req("ccc", ["maelis"]), req("dddd", [])];
  const { picked, heroes } = pickBatch(rs);
  assert.deepEqual(picked.map((r) => r.id), ["a", "ccc", "dddd"]);
  assert.deepEqual(heroes, ["vex", "azura", "brega", "maelis"]);
  assert.equal(pickBatch(rs, { maxBranches: 1 }).picked.length, 1);
});

test("an oversized request still goes, alone; non-waiting requests are ignored", () => {
  const big = req("a", ["a", "b", "c", "d", "e", "f", "g", "h"]);
  assert.deepEqual(pickBatch([big, req("bb", ["x"])]).picked.map((r) => r.id), ["a"]);
  assert.equal(pickBatch([req("a", ["x"], { state: "batched" }), req("bb", ["y"], { state: "dropped" })]).picked.length, 0);
});

test("conflicts only in docs, lessons or the changelog keep the batch's side; code conflicts drop the request", () => {
  assert.equal(takeOursOk(["docs/sigilbound/brain/LESSONS.md", "unity/Assets/Sigilbound/Core/Changelog.cs", "README.md"]), true);
  assert.equal(takeOursOk(["docs/x.md", "unity/Assets/Sigilbound/Client/HeroModels.cs"]), false);
  assert.equal(takeOursOk([]), false);
});

test("a request needs a pushed commit, hero ids and a passed offline check on that commit", () => {
  const sha = "b".repeat(40), ok = { sha, ok: true, heroes: ["vex", "azura"] };
  assert.deepEqual(requestProblems({ branch: "aaa/vex", sha, remoteSha: sha, heroes: ["vex"], check: ok }), []);
  assert.match(requestProblems({ branch: "aaa/vex", sha, remoteSha: "c".repeat(40), heroes: ["vex"], check: ok }).join(), /push first/);
  assert.match(requestProblems({ branch: "aaa/vex", sha, remoteSha: sha, heroes: ["vex"], check: { ...ok, sha: "d".repeat(40) } }).join(), /offline check on this commit/);
  assert.match(requestProblems({ branch: "aaa/vex", sha, remoteSha: sha, heroes: ["vex"], check: { ...ok, ok: false } }).join(), /failed/);
  assert.match(requestProblems({ branch: "aaa/vex", sha, remoteSha: sha, heroes: ["Vex;rm"], check: ok }).join(), /not hero ids/);
  assert.match(requestProblems({ branch: "main", sha, remoteSha: sha, heroes: ["vex"], check: ok }).join(), /own work branch/);
  assert.match(requestProblems({ branch: "ui/x", sha, remoteSha: sha, heroes: [] }).join(), /name the heroes/);
  assert.deepEqual(requestProblems({ branch: "ui/x", sha, remoteSha: sha, heroes: [], skipReason: "layout fix" }), []);
});

test("names and reports", () => {
  assert.equal(batchName(new Date(Date.UTC(2026, 11, 5, 17, 4))), "proof/batch-20261205-1704");
  assert.deepEqual(heroList(" vex, azura,vex,,"), ["vex", "azura"]);
  const rep = batchReport("proof/batch-1", { id: 9, status: "completed", conclusion: "success", jobs: [{ name: "linux-preview", conclusion: "success" }] },
    [req("a", ["vex"], { batch: "proof/batch-1", by: "hero-solids" }), req("bb", ["x"], { batch: "other" })]);
  assert.match(rep, /linux-preview success/);
  assert.match(rep, /aaa\/a heroes=vex by hero-solids/);
  assert.doesNotMatch(rep, /aaa\/bb/);
});

test("a batch waits for a pending stage candidate or main build on GitHub's runners (L005); proofs and agent branches don't block", () => {
  const r = (o) => ({ id: 1, branch: "main", event: "push", status: "in_progress", ...o });
  assert.equal(blockingBuilds([r({})]).length, 1, "a main push build");
  assert.equal(blockingBuilds([r({ branch: "stage/16", event: "workflow_dispatch", status: "queued" })]).length, 1, "a stage candidate");
  assert.equal(blockingBuilds([r({ branch: "stage/16", event: "workflow_dispatch", isBuild: false })]).length, 0, "a proof or checks-only run on a stage branch");
  assert.equal(blockingBuilds([r({ status: "completed" }), r({ branch: "aaa/vex", event: "workflow_dispatch" }), r({ branch: "stage/16", event: "pull_request" })]).length, 0);
});

test("a proof passed only when linux-preview, display-matrix and layout-tours all did; jobs an older run lacks are not asked for", () => {
  const j = (o) => Object.entries(o).map(([name, conclusion]) => ({ name, conclusion }));
  assert.equal(proofResult(j({ "linux-preview": "success", "display-matrix": "success", "layout-tours": "success" })).passed, true);
  assert.equal(proofResult(j({ "linux-preview": "success", "display-matrix": "failure", "layout-tours": "success" })).passed, false, "a broken layout at one shape");
  assert.equal(proofResult(j({ "linux-preview": "success", "display-matrix": "success", "layout-tours": "failure" })).passed, false, "a broken battle layout or phone pop-up");
  assert.equal(proofResult(j({ "linux-preview": "success" })).passed, true, "a run from before the tours had their own jobs");
  assert.equal(proofResult(j({ "display-matrix": "success", "layout-tours": "success" })).passed, false, "no linux-preview, no proof");
  assert.equal(proofResult(j({ "linux-preview": "success", "display-matrix": "skipped" })).passed, true);
  assert.equal(proofResult(j({ "linux-preview": "success", "display-matrix": "success", "layout-tours": "success", "motion-tour": "skipped" })).passed, true, "a short proof tour has no motion job");
  assert.equal(proofResult(j({ "linux-preview": "success", "display-matrix": "success", "layout-tours": "success", "motion-tour": "failure" })).passed, false, "a full_tour proof whose motion half failed");
  const noBuild = proofResult(j({ "linux-build": "failure", "linux-preview": "skipped", "display-matrix": "skipped", "layout-tours": "skipped", "motion-tour": "skipped" }));
  assert.deepEqual(noBuild, { passed: false, jobs: ["linux-build failure"] }, "no Linux build: every tour is skipped, and the report names the build");
  assert.equal(proofResult(j({ "linux-build": "success", "linux-preview": "success", "display-matrix": "success", "layout-tours": "success" })).passed, true);
  assert.match(batchReport("b", { id: 1, status: "completed", conclusion: "failure", jobs: j({ "linux-preview": "success", "layout-tours": "failure" }) }, []), /linux-preview success, layout-tours failure/);
});
