#!/usr/bin/env node
// Auto-revert for a failed main build (owner decision 2026-12-04). Run by .github/workflows/sigilbound-rollback.yml after
// every "Sigilbound Unity" run, every 30 minutes as a safety net, and by hand. The runbook is
// docs/sigilbound/studio/ROLLBACK.md; the decisions (and every guard) are in rollback-core.mjs.
//
//   node tools/release/auto-revert.mjs [--run-id N] [--dry-run] [--as-of-run N] [--good <sha>]
//
// --dry-run       read everything, print the decision and what would be done; the revert is tried in a throwaway git
//                 worktree to prove it applies, and nothing is pushed, opened, merged, re-run or commented.
// --as-of-run N   replay history: ignore main runs newer than run id N (with --dry-run, to test against a past failure).
// --good <sha>    use this commit as the last good build (replays from before build-NNN tags existed).
// Needs: gh (GH_TOKEN with contents, pull-requests, issues and actions write), git with main's full history.
// Writes only refs/heads/auto-revert/*; main changes only through the auto-revert PR's merge.
import { execFileSync } from "node:child_process";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { decide, classifyFlake, isBuildDispatch } from "./rollback-core.mjs";

const args = process.argv.slice(2);
const opt = (n) => { const i = args.indexOf(n); return i >= 0 ? args[i + 1] : undefined; };
const DRY = args.includes("--dry-run");
const RUN_ID = Number(opt("--run-id")) || null, AS_OF = Number(opt("--as-of-run")) || null, GOOD = opt("--good");
const WF = "sigilbound-unity.yml", LABEL = "auto-revert", STUCK = "auto-revert-stuck", BRANCH_PREFIX = "auto-revert/";

const sh = (cmd, a, o = {}) => execFileSync(cmd, a, { encoding: "utf8", maxBuffer: 256 << 20, stdio: ["ignore", "pipe", o.quiet ? "ignore" : "pipe"], ...o }).trim();
const gh = (...a) => sh("gh", a);
const ghJson = (...a) => JSON.parse(gh(...a) || "null");
const git = (...a) => sh("git", a);
const tryDo = (f) => { try { return f(); } catch { return null; } };
const REPO = process.env.GITHUB_REPOSITORY || ghJson("repo", "view", "--json", "nameWithOwner").nameWithOwner;
const OWNER = process.env.ROLLBACK_NOTIFY || REPO.split("/")[0];
const SERVER = process.env.GITHUB_SERVER_URL || "https://github.com";
const runUrl = (id) => `${SERVER}/${REPO}/actions/runs/${id}`;
const log = (...m) => console.log(...m);

// Every change to GitHub goes through here, so --dry-run is guaranteed to write nothing.
function write(what, f) {
  if (DRY) { log(`DRY RUN, would: ${what}`); return null; }
  log(`doing: ${what}`); return f();
}

function gather() {
  const raw = ghJson("api", `repos/${REPO}/actions/workflows/${WF}/runs?branch=main&per_page=40`).workflow_runs;
  let runs = raw.map((r) => ({ id: r.id, number: r.run_number, sha: r.head_sha, event: r.event, branch: r.head_branch, status: r.status,
    conclusion: r.conclusion, attempt: r.run_attempt, createdAt: r.created_at, subject: (r.head_commit && r.head_commit.message || "").split("\n")[0] }));
  if (AS_OF) { const t = runs.find((r) => r.id === AS_OF); if (!t) throw new Error(`run ${AS_OF} not among main's last 40 runs`); runs = runs.filter((r) => r.createdAt <= t.createdAt); }
  // A dispatch on main is a build only when its "secrets" job ran and it is not a proof (rollback-core isBuildDispatch);
  // checks-only and store/licence tasks skip "secrets", a proof run has a "proof-run" job.
  for (const r of runs.slice(0, 12)) if (r.event === "workflow_dispatch") {
    r.isBuild = isBuildDispatch(ghJson("api", `repos/${REPO}/actions/runs/${r.id}/jobs?per_page=50`).jobs);
  }
  const builds = runs.filter((r) => r.isBuild !== false && (r.event === "push" || r.event === "workflow_dispatch")).sort((a, b) => (a.createdAt < b.createdAt ? 1 : -1));
  const newest = builds[0];
  if (newest && newest.status === "completed" && newest.conclusion === "failure") {
    const jobs = ghJson("api", `repos/${REPO}/actions/runs/${newest.id}/jobs?per_page=50`).jobs.filter((j) => j.conclusion === "failure" && j.name !== "release-check");
    newest.failedJobs = jobs.map((j) => j.name);
    for (const j of jobs) { const f = classifyFlake(tryDo(() => gh("api", `repos/${REPO}/actions/jobs/${j.id}/logs`)) || ""); if (f) { newest.flake = { ...f, job: j.name }; break; } }
    // A flake in one job does not excuse a real failure in another (checks failing is never a flake).
    if (newest.flake && jobs.some((j) => j.name === "checks")) newest.flake = null;
  }

  // The last good build: the highest build-NNN tag (release-check sets it), else the unity-latest release (before tags).
  let good = null;
  if (GOOD) good = { tag: `--good ${GOOD.slice(0, 7)}`, build: 0, sha: git("rev-parse", GOOD) };
  else {
    const tags = (tryDo(() => ghJson("api", `repos/${REPO}/git/matching-refs/tags/build-`)) || [])
      .map((t) => ({ tag: t.ref.replace("refs/tags/", ""), build: Number(t.ref.split("-").pop()), sha: t.object.sha, type: t.object.type }))
      .filter((t) => t.build > 0).sort((a, b) => b.build - a.build);
    const newestNum = newest ? newest.number : Infinity;
    const t = tags.find((x) => x.build < newestNum);
    if (t) good = { ...t, sha: t.type === "tag" ? ghJson("api", `repos/${REPO}/git/tags/${t.sha}`).object.sha : t.sha };
    else {
      const rel = tryDo(() => ghJson("release", "view", "unity-latest", "--json", "body,name"));
      const short = rel && /\(([0-9a-f]{7,40}), branch main/.exec(rel.body || ""), num = rel && /build (\d+)/.exec(rel.name || "");
      if (short) good = { tag: `unity-latest (build ${num ? num[1] : "?"})`, build: num ? Number(num[1]) : 0, sha: ghJson("api", `repos/${REPO}/commits/${short[1]}`).sha };
    }
  }

  let commits = [], ancestorOk = null;
  if (newest && good && newest.conclusion === "failure") {
    tryDo(() => git("fetch", "--quiet", "origin", "main"));
    ancestorOk = tryDo(() => (git("merge-base", "--is-ancestor", good.sha, newest.sha), true)) || false;
    if (ancestorOk) commits = git("rev-list", "--first-parent", "--reverse", `${good.sha}..${newest.sha}`).split("\n").filter(Boolean).map((sha) => ({
      sha, subject: git("log", "-1", "--format=%s", sha), parents: git("log", "-1", "--format=%P", sha).split(" "),
      files: git("diff", "--name-only", "--no-renames", `${sha}^1`, sha).split("\n").filter(Boolean),
    }));
  }

  const prs = ghJson("pr", "list", "--label", LABEL, "--state", "open", "--json", "number,headRefName,headRefOid,labels,mergeable");
  let openPr = null;
  if (prs.length) {
    const p = prs[0];
    const checks = ghJson("api", `repos/${REPO}/actions/workflows/${WF}/runs?branch=${encodeURIComponent(p.headRefName)}&event=workflow_dispatch&per_page=10`).workflow_runs
      .filter((r) => r.head_sha === p.headRefOid);
    openPr = { number: p.number, branch: p.headRefName, headSha: p.headRefOid, conflict: p.mergeable === "CONFLICTING", stuckLabel: p.labels.some((l) => l.name === STUCK),
      check: checks.length ? { id: checks[0].id, status: checks[0].status, conclusion: checks[0].conclusion } : null };
  }

  const issues = ghJson("issue", "list", "--label", LABEL, "--state", "all", "--limit", "5", "--json", "number,state,comments,body");
  const handled = [];
  for (const i of issues) for (const b of [i.body, ...i.comments.map((c) => c.body)]) for (const m of (b || "").matchAll(/<!-- auto-revert:(\d+:\d+) -->/g)) handled.push(m[1]);
  const openIssue = issues.find((i) => i.state === "OPEN") || null;
  return { runs, target: RUN_ID, good, commits, ancestorOk, openPr, handled, openIssue };
}

function notify(state, text, key) {
  const marker = key ? `\n\n<!-- auto-revert:${key} -->` : "";
  if (state.openIssue) return write(`comment on issue #${state.openIssue.number}: ${text.split("\n")[0]}`, () => gh("issue", "comment", String(state.openIssue.number), "--body", text + marker));
  ensureLabels();
  const body = `@${OWNER} the main build failed and the auto-revert is handling it (docs/sigilbound/studio/ROLLBACK.md).\n\n${text}${marker}`;
  return write(`open an issue: Main build failed: ${text.split("\n")[0]}`, () => gh("issue", "create", "--title", "Main build failed: auto-revert", "--label", LABEL, "--body", body));
}

let labelsMade = false;
function ensureLabels() {
  if (labelsMade) return; labelsMade = true;
  write("make sure the auto-revert labels exist", () => {
    tryDo(() => gh("label", "create", LABEL, "--color", "B60205", "--description", "Opened by the auto-revert of a failed main build", "--force"));
    tryDo(() => gh("label", "create", STUCK, "--color", "000000", "--description", "The auto-revert stopped: a human has to look", "--force"));
  });
}

// One revert commit on top of the failing commit (in a throwaway worktree; pushed only outside a dry run): every file the
// undone commits changed goes back to the good build's version, except files a kept commit also changed (docs; see
// revertPlan). Never conflicts and never goes past the good build. Sequential `git revert -m 1` was tried first and
// conflicted on shared docs such as LESSONS.md in the build 591 replay (L154).
function makeRevertBranch(d) {
  const dir = mkdtempSync(join(tmpdir(), "auto-revert-"));
  try {
    git("fetch", "--quiet", "origin", "main");
    git("worktree", "add", "--quiet", "--detach", dir, d.run.sha);
    const g = (...a) => sh("git", ["-C", dir, ...a]);
    if (!tryDo(() => g("config", "user.email"))) { g("config", "user.name", "github-actions[bot]"); g("config", "user.email", "41898282+github-actions[bot]@users.noreply.github.com"); }
    for (const f of d.plan.restore) {
      if (tryDo(() => (g("cat-file", "-e", `${d.good.sha}:${f}`), true))) g("checkout", d.good.sha, "--", f);
      else if (tryDo(() => (g("cat-file", "-e", `HEAD:${f}`), true))) g("rm", "-q", "--", f);
    }
    if (!g("status", "--porcelain")) return { empty: true };
    const first = d.commits[0];
    const msg = `Revert "${first.subject}"${d.commits.length > 1 ? ` and ${d.commits.length - 1} more` : ""} (auto-revert to ${d.good.tag})\n\n` +
      `Main build ${d.run.number} failed (${runUrl(d.run.id)}). Files put back to ${d.good.sha.slice(0, 7)}:\n` +
      d.commits.map((c) => `- ${c.sha.slice(0, 7)} ${c.subject}`).join("\n") +
      (d.plan.keep.length ? `\n\nKept (a later kept commit changed them too): ${d.plan.keep.join(", ")}` : "");
    g("commit", "-q", "-m", msg);
    const full = g("diff", "--stat=100", d.run.sha, "HEAD").split("\n");
    const stat = full.length > 30 ? [...full.slice(0, 25), `  ... ${full.length - 26} more files`, full[full.length - 1]].join("\n") : full.join("\n");
    const head = g("rev-parse", "HEAD");
    const branch = `${BRANCH_PREFIX}run-${d.run.id}`;
    if (!branch.startsWith(BRANCH_PREFIX) || branch === "main") throw new Error("refusing to push outside auto-revert/");
    write(`push ${head.slice(0, 7)} to refs/heads/${branch}`, () => g("push", "--quiet", "origin", `HEAD:refs/heads/${branch}`));
    return { branch, head, stat };
  } finally {
    tryDo(() => git("worktree", "remove", "--force", dir)); tryDo(() => rmSync(dir, { recursive: true, force: true }));
  }
}

function act(d, state) {
  log(`decision: ${d.action}: ${d.reason}`);
  const link = d.run ? `[main build ${d.run.number}](${runUrl(d.run.id)})` : "";
  switch (d.action) {
    case "none": case "wait": return;
    case "superseded":
      write(`close auto-revert PR #${d.pr.number} (main is green)`, () => gh("pr", "close", String(d.pr.number), "--comment", `Not needed any more: ${link} passed on main without this revert. Nothing was undone.`));
      // falls through: close the issue too
    case "resolved":
      if (state.openIssue) write(`close issue #${state.openIssue.number} (main is green)`, () => {
        gh("issue", "comment", String(state.openIssue.number), "--body", `Main is green again: ${link} passed.`);
        gh("issue", "close", String(state.openIssue.number));
      });
      return;
    case "rerun":
      write(`re-run the failed jobs of run ${d.run.id}`, () => gh("run", "rerun", String(d.run.id), "--failed"));
      return notify(state, `${link} hit a known CI flake in ${d.run.flake.job} (${d.run.flake.kind}: \`${d.run.flake.line}\`). Its failed jobs were re-run once; nothing reverted.`, d.key);
    case "stop":
      if (d.stuck) {
        if (state.openPr.stuckLabel) return;
        write(`label PR #${d.pr.number} ${STUCK}`, () => gh("pr", "edit", String(d.pr.number), "--add-label", STUCK));
        return notify(state, `Stopped: ${d.reason}. The lead or the owner decides (ROLLBACK.md, "When the auto-revert stops").`, `pr${d.pr.number}:stuck`);
      }
      return notify(state, `Stopped: ${d.reason}. ${link}. Nothing was reverted; the lead or the owner decides (ROLLBACK.md, "When the auto-revert stops").`, d.key);
    case "dispatch-checks":
      return write(`run the checks on ${d.pr.branch} (task checks-only)`, () => gh("workflow", "run", WF, "--ref", d.pr.branch, "-f", "task=checks-only"));
    case "merge":
      write(`merge auto-revert PR #${d.pr.number} at ${d.pr.headSha.slice(0, 7)}`, () => gh("pr", "merge", String(d.pr.number), "--merge", "--match-head-commit", d.pr.headSha));
      // A merge made with the workflow token starts no push run (GitHub rule), so the main build is dispatched.
      write("dispatch the main build (task build-apk)", () => gh("workflow", "run", WF, "--ref", "main", "-f", "task=build-apk"));
      return notify(state, `Auto-revert PR #${d.pr.number} passed its checks and was merged; a main build was dispatched. Testers get it as the next build.`, `pr${d.pr.number}:merged`);
    case "revert": {
      const made = makeRevertBranch(d);
      if (made.empty) return notify(state, `Stopped: undoing the commits after ${d.good.tag} changes no file. ${link}. Nothing was reverted.`, d.key);
      const list = d.commits.map((c) => `- ${c.sha.slice(0, 7)} ${c.subject}`).join("\n");
      const title = `Auto-revert: undo ${d.prs.length ? d.prs.map((n) => "#" + n).join(", ") : d.commits.length + " commit(s)"} (main build ${d.run.number} failed)`;
      const body = `${link} failed (${(d.run.failedJobs || []).join(", ") || "see the run"}). This undoes every commit after the last good build ${d.good.tag} that touches the build, newest first:\n\n${list}\n\n` +
        `Diff against the failing commit:\n\`\`\`\n${made.stat}\n\`\`\`\nThe auto-revert runs the checks on this branch, merges it when they pass and dispatches a main build. ` +
        `To land the work again: fix it on its branch and open a new PR (ROLLBACK.md, "Re-landing").\n\n🤖 Opened by tools/release/auto-revert.mjs`;
      if (DRY) { log(`--- would open PR: ${title}\n${body}\n---`); log("DRY RUN, would: run the checks on the branch (task checks-only)"); return; }
      ensureLabels();
      const url = gh("pr", "create", "--base", "main", "--head", made.branch, "--title", title, "--body", body, "--label", LABEL);
      gh("workflow", "run", WF, "--ref", made.branch, "-f", "task=checks-only");
      for (const n of d.prs) tryDo(() => gh("pr", "comment", String(n), "--body", `${link} failed after this PR merged; the auto-revert undoes it in ${url}. Fix it on this branch and open a new PR to land it again.`));
      return notify(state, `${link} failed. Opened ${url} undoing ${d.commits.length} commit(s) after ${d.good.tag}; it merges itself when its checks pass.`, d.key);
    }
  }
}

const state = gather();
log(`repo ${REPO}${DRY ? " (dry run)" : ""}; last good build: ${state.good ? `${state.good.tag} ${state.good.sha.slice(0, 7)}` : "none"}; open auto-revert PR: ${state.openPr ? "#" + state.openPr.number : "none"}`);
const d = decide(state);
if (d.run) log(`newest main build: ${d.run.number} (run ${d.run.id}, ${d.run.sha.slice(0, 7)}, attempt ${d.run.attempt}, failed jobs: ${(d.run.failedJobs || []).join(", ") || "-"}${d.run.flake ? `, flake ${d.run.flake.kind}` : ""})`);
if (state.commits.length) log(`commits after the good build:\n${state.commits.map((c) => `  ${c.sha.slice(0, 7)} ${c.subject} [${c.files.length} files]`).join("\n")}`);
act(d, state);
