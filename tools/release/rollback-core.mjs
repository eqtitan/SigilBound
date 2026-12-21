// Auto-revert decisions for a failed main build (owner decision 2026-12-04; docs/sigilbound/studio/ROLLBACK.md).
// Pure functions only: no network, no git. tools/release/auto-revert.mjs gathers the state with gh/git and runs the
// action this file returns; tools/release/rollback-core.test.mjs replays the cases (node --test tools/release).
//
// Guards (the owner's rules):
// - only the NEWEST main build decides: back-to-back merges let the first merge's build run while the stage's last
//   commit waits; a failure of that first build is ignored while a newer main build is queued, running or done,
//   because the newer build contains everything the older one had;
// - never revert a revert (a failing revert, or a revert among the candidates, stops and asks for a human);
// - never revert past the last tagged good build (build-NNN tags, set by release-check when a run published);
// - one at a time: an open auto-revert PR is moved forward, and nothing new starts while it is open; it is closed, not
//   merged, once a newer main build passed;
// - known CI flakes (Unity licence seat, Maven 429, a smoke tour that hung, a tour cut off by its time limit) are re-run once, never reverted.

// Paths whose change triggers the Unity main build (keep in step with sigilbound-unity.yml "on.push.paths").
export const BUILD_PATHS = ["unity/", "public/game/models/", "public/game/version.js", ".github/workflows/sigilbound-unity.yml"];
export const touchesBuild = (files) => files.some((f) => BUILD_PATHS.some((p) => (p.endsWith("/") ? f.startsWith(p) : f === p)));

// Job-log lines of the flakes seen in November and December 2026 (L153). "Access token is unavailable" alone is NOT one:
// green runs print it too (the licensing client logs it before it refreshes the token).
// A hung smoke tour (L045) counts only when the hang is the whole failure: no exception, magenta or broken-layout line.
export const FLAKES = [
  { kind: "unity-licence", re: /assigned no seat|did not grant a Personal seat|No valid Unity Editor license/i },
  { kind: "maven-429", re: /Received status code 429|429 from server: Too Many Requests/i },
  { kind: "smoke-stall", re: /WARN: the tour stalled/, also: /FAIL: shots\.log has no DONE line/, unless: /FAIL: (an exception|.*magenta|battle layout rules broken)/ },
  // A tour the time limit or the watchdog stopped before its last shot (tools/ci/tour-check.mjs, L460): a slow runner, not the
  // code. Only when it is the job's whole failure: any other error line (a layout, budget or build error) counts as real, and so
  // does a player that ended by itself (a crash prints no "stopping the player").
  { kind: "tour-cut-off", re: /##\[error\]Tour incomplete: /, also: /stopping the player: (time limit|no new frame|no tour progress)/, unless: /##\[error\](?!Tour incomplete: |Process completed with exit code)/ },
];
export function classifyFlake(log) {
  if (!log) return null;
  for (const f of FLAKES) {
    const m = log.match(f.re);
    if (!m || (f.also && !f.also.test(log)) || (f.unless && f.unless.test(log))) continue;
    const at = log.lastIndexOf("\n", m.index) + 1, end = log.indexOf("\n", m.index);
    return { kind: f.kind, line: log.slice(at, end < 0 ? undefined : end).replace(/^\S+Z\s+/, "").trim().slice(0, 160) };
  }
  return null;
}

// A commit made by a revert: git's 'Revert "..."' subject, or the merge of an auto-revert/ branch.
export const isRevert = (c) => /^Revert "/.test(c.subject || "") || /from [^\s]+\/auto-revert\//.test(c.subject || "") || /^auto-revert\//.test(c.branch || "");
export const prNumber = (c) => { const m = /^Merge pull request #(\d+)/.exec(c.subject || ""); return m ? Number(m[1]) : null; };

// Is a workflow_dispatch run a build of the game? Its jobs ({name, conclusion}) say: "secrets" ran (build-apk or proof;
// checks-only and the store/licence tasks skip it) and "proof-run" did not (a proof builds no APK and publishes nothing,
// so its failure must never revert main; proof-run has no needs, so it is decided as soon as the run starts).
export const isBuildDispatch = (jobs) => {
  const ran = (n) => { const j = (jobs || []).find((x) => x.name === n); return !!j && j.conclusion !== "skipped"; };
  return ran("secrets") && !ran("proof-run");
};

// A main run that is a real build of the game (push, or a build-apk dispatch): release-check ran or will run in it.
export const isBuildRun = (r) => r.branch === "main" && (r.event === "push" || r.event === "workflow_dispatch") && r.isBuild !== false;

// Which files the revert puts back to the good build. Every file an undone commit changed, except files a kept commit
// (one that touches no build path, so a docs commit) also changed after the good build: those keep main's version, so
// a kept commit is never undone. Kept commits touch no build path, so every build file is restored exactly.
export function revertPlan(undo, kept) {
  const keptFiles = new Set(kept.flatMap((c) => c.files || []));
  const all = [...new Set(undo.flatMap((c) => c.files || []))].sort();
  return { restore: all.filter((f) => !keptFiles.has(f)), keep: all.filter((f) => keptFiles.has(f)) };
}

// state = {
//   runs:      main runs of "Sigilbound Unity", any order: {id, number, sha, event, branch, status, conclusion, attempt, createdAt, isBuild, flake}
//   target:    optional run id the event names (workflow_run); the newest build run decides anyway
//   good:      {tag, build, sha} of the last tagged good build, or null
//   commits:   first-parent commits after good.sha up to the failing sha, oldest first: {sha, subject, parents, files}
//   ancestorOk: good.sha is an ancestor of the failing sha
//   openPr:    the open auto-revert PR or null: {number, headSha, branch, conflict, check: {status, conclusion, id}|null}
//   handled:   ids "run:attempt" already acted on (markers in the auto-revert issue)
// }
// Returns {action, reason, ...}: none | wait | rerun | revert | dispatch-checks | merge | superseded | stop | resolved.
export function decide(state) {
  const pr = state.openPr;
  const builds = (state.runs || []).filter(isBuildRun).sort((a, b) => (a.createdAt < b.createdAt ? 1 : a.createdAt > b.createdAt ? -1 : b.id - a.id));
  const newest = builds[0];
  if (pr) {
    // Main is green again (fixed by hand, or the failed run passed on a re-run): there is nothing left to undo. Merging the PR now
    // would take good work out; #269 stayed open like this for two days (L463).
    // The newest build that passed or failed says so; a queued, running or cancelled one after it says nothing yet.
    const last = builds.find((r) => r.status === "completed" && (r.conclusion === "success" || r.conclusion === "failure"));
    if (last && last.conclusion === "success")
      return { action: "superseded", reason: `main build ${last.number} passed while auto-revert PR #${pr.number} was open; the PR is no longer needed`, pr, run: last };
    if (pr.conflict) return { action: "stop", reason: `auto-revert PR #${pr.number} conflicts with main, so it cannot merge: a human has to look`, pr, stuck: true };
    const c = pr.check;
    if (!c) return { action: "dispatch-checks", reason: `auto-revert PR #${pr.number} has no checks run yet`, pr };
    if (c.status !== "completed") return { action: "wait", reason: `auto-revert PR #${pr.number} checks are ${c.status}`, pr };
    if (c.conclusion === "success") return { action: "merge", reason: `auto-revert PR #${pr.number} checks passed`, pr };
    return { action: "stop", reason: `auto-revert PR #${pr.number} checks ended "${c.conclusion}": a human has to look (the revert itself does not pass)`, pr, stuck: true };
  }

  if (!newest) return { action: "none", reason: "no main build runs" };
  if (state.target && state.target !== newest.id) {
    const t = builds.find((r) => r.id === state.target);
    if (t && t.conclusion === "failure") return { action: "none", reason: `run ${t.number} failed but newer main build ${newest.number} (${newest.status}) decides (back-to-back merges)` };
  }
  if (newest.status !== "completed") return { action: "wait", reason: `newest main build ${newest.number} is ${newest.status}` };
  if (newest.conclusion === "success") return { action: "resolved", reason: `newest main build ${newest.number} passed`, run: newest };
  if (newest.conclusion !== "failure") return { action: "none", reason: `newest main build ${newest.number} ended "${newest.conclusion}" (not a failure)` };

  const key = `${newest.id}:${newest.attempt || 1}`;
  if ((state.handled || []).includes(key)) return { action: "none", reason: `run ${newest.number} attempt ${newest.attempt || 1} was already handled` };

  // Only release-check failed (it fails a run that published nothing): no build job says what broke, so nothing to undo.
  if (newest.failedJobs && newest.failedJobs.length === 0) return { action: "stop", reason: `run ${newest.number} failed only in release-check; no build job failed`, run: newest, key };
  if (newest.flake) {
    if ((newest.attempt || 1) < 2) return { action: "rerun", reason: `run ${newest.number} hit a known CI flake (${newest.flake.kind}: ${newest.flake.line}); re-running its failed jobs once`, run: newest, key };
    return { action: "stop", reason: `run ${newest.number} hit the same kind of CI flake twice (${newest.flake.kind}); not a code problem, nothing reverted`, run: newest, key };
  }

  const head = (state.commits || []).find((c) => c.sha === newest.sha) || { sha: newest.sha, subject: newest.subject || "", files: [] };
  if (isRevert(head)) return { action: "stop", reason: `the failing commit ${newest.sha.slice(0, 7)} is itself a revert: never revert a revert`, run: newest, key };
  const good = state.good;
  if (!good) return { action: "stop", reason: "no tagged good build (build-NNN) to bound the revert", run: newest, key };
  if (good.sha === newest.sha) return { action: "stop", reason: `the failing commit is the tagged good build ${good.tag} (a later job failed after the publish)`, run: newest, key };
  if (state.ancestorOk === false) return { action: "stop", reason: `${good.tag} is not an ancestor of ${newest.sha.slice(0, 7)}`, run: newest, key };

  const cands = (state.commits || []).filter((c) => touchesBuild(c.files || []));
  if (!cands.length) return { action: "stop", reason: `no commit after ${good.tag} touches the build; the failure is not in the code (infrastructure?)`, run: newest, key };
  const rev = cands.find(isRevert);
  if (rev) return { action: "stop", reason: `a revert (${rev.sha.slice(0, 7)} ${rev.subject}) is among the commits after ${good.tag}: never revert a revert`, run: newest, key };
  if (cands.length > 10) return { action: "stop", reason: `${cands.length} commits after ${good.tag} touch the build; too many to undo automatically`, run: newest, key };
  return {
    action: "revert", run: newest, key, good,
    plan: revertPlan(cands, (state.commits || []).filter((c) => !cands.includes(c))),
    commits: [...cands].reverse(), // newest first: the order git reverts them in
    prs: cands.map(prNumber).filter(Boolean),
    reason: `main build ${newest.number} failed; undo ${cands.length} commit(s) after ${good.tag}`,
  };
}
