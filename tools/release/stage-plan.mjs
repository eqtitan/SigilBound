#!/usr/bin/env node
// Which open PRs can ship as one stage right now? (lesson L215)
// Trial-merges the ready PRs, oldest first, in a scratch worktree cut from origin/main, using lessons-merge for the brain
// files, and prints the set that merges clean, the PRs that really conflict (and with what) and the PRs that are not
// ready (red or running checks, owner labels, drafts). It changes nothing: no push, no branch, no label.
//
//   node tools/release/stage-plan.mjs                  ready stage:auto-ok PRs (an auto stage)
//   node tools/release/stage-plan.mjs --any            every label (an owner stage: ask the owner as the skill says)
//   node tools/release/stage-plan.mjs --prs 136,153    only these (still checked for readiness; --force skips that)
//   node tools/release/stage-plan.mjs --max 5 --json
//   node tools/release/stage-plan.mjs --no-compile     text merges only (faster; skips the build of the merged tree)
//
// After the merges the merged tree is compiled in the scratch worktree: the test project (unity/Tests~/CoreTests.csproj,
// Release) and the three compile checks (Client, Editor, Client with SB_STORE). When that fails, the plan is rebuilt with
// a compile after every PR, and the PR that breaks the build is left out with the compiler's error. It does not run the
// tests themselves (they need prepared models): CI's checks job on the stage branch still does that.
//
// The plan is the input to the release-train skill's step 2: build stage/S by merging in the printed order.
import { execFileSync, spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { notReady, planStage, report, buildErrors, fromRest } from "./stage-plan-core.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const flag = (n) => args.includes(n);
const val = (n) => { const i = args.indexOf(n); return i >= 0 ? args[i + 1] : null; };
const kind = flag("--any") ? "any" : "auto", max = parseInt(val("--max") ?? "0", 10) || 0, only = val("--prs")?.split(",").map(Number);
const run = (cmd, a, o = {}) => execFileSync(cmd, a, { encoding: "utf8", maxBuffer: 256 * 1024 * 1024, ...o });
const top = run("git", ["rev-parse", "--show-toplevel"]).trim();
const say = (s) => { if (!flag("--json")) console.error(s); };

say("stage-plan: reading open PRs...");
const api = (p) => JSON.parse(run("gh", ["api", p], { cwd: top }));   // REST only: it works on a laptop, in CI and in cloud sessions
const repo = /github\.com[/:]([^/]+\/[^/]+?)(?:\.git)?\/?$/.exec(run("git", ["remote", "get-url", "origin"], { cwd: top }).trim())?.[1] ?? "eqtitan/SigilBound";
const pulls = [];
for (let page = 1; ; page++) { const got = api(`repos/${repo}/pulls?state=open&per_page=100&page=${page}`); pulls.push(...got); if (got.length < 100) break; }
// Checks are read only for a PR that nothing else holds back (its label, a draft, its base).
const prs = pulls.filter((p) => !only || only.includes(p.number)).map((p) => {
  const bare = fromRest(p), why = flag("--force") ? null : notReady(bare, { kind });
  return why && !why.startsWith("no checks") ? bare : fromRest(p, api(`repos/${repo}/commits/${p.head.sha}/check-runs?check_name=checks&filter=all&per_page=100`).check_runs);
});
const ready = [], waiting = [];
for (const pr of prs) { const why = flag("--force") ? null : notReady(pr, { kind }); (why ? waiting : ready).push(why ? { pr, why } : pr); }

say(`stage-plan: ${ready.length} ready, ${waiting.length} not; fetching...`);
run("git", ["fetch", "-q", "origin", "main", ...ready.map((p) => `+refs/pull/${p.number}/head:refs/remotes/pr/${p.number}`)], { cwd: top });
const wt = fs.mkdtempSync(path.join(os.tmpdir(), "sb-stage-plan-"));
const git = (...a) => spawnSync("git", ["-c", "user.name=stage-plan", "-c", "user.email=stage-plan@localhost", "-c", "core.hooksPath=/dev/null", ...a], { cwd: wt, encoding: "utf8", maxBuffer: 256 * 1024 * 1024 });
let plan;
try {
  run("git", ["worktree", "add", "-q", "--detach", wt, "origin/main"], { cwd: top });
  // The merge rules for the files everyone appends to (merge=union) apply from the working tree: use this tool's copy
  // while main does not have it yet.
  const attrs = path.join(top, ".gitattributes");
  if (!fs.existsSync(path.join(wt, ".gitattributes")) && fs.existsSync(attrs)) { fs.copyFileSync(attrs, path.join(wt, ".gitattributes")); git("add", ".gitattributes"); git("commit", "-q", "-m", "trial: merge rules"); }
  const base = git("rev-parse", "HEAD").stdout.trim();
  const unmerged = () => git("diff", "--name-only", "--diff-filter=U").stdout.split("\n").filter(Boolean);
  const attempt = (pr, keep) => {
    const ref = `pr/${pr.number}`;
    const m = git("merge", "--no-ff", "--no-commit", ref);
    if (/Already up to date/.test(m.stdout)) return { ok: true, ids: [] };
    const lm = spawnSync("node", [path.join(here, "lessons-merge.mjs")], { cwd: wt, encoding: "utf8" });
    const ids = [...lm.stdout.matchAll(/^\s+L\d+ -> (L\d+)$/gm)].map((x) => x[1]);
    let files = unmerged();
    if (lm.status !== 0 && files.length === 0) files = ["docs/sigilbound/brain (lessons-merge refused: " + (lm.stderr.trim().split("\n").pop() ?? "") + ")"];
    if (files.length === 0 && keep) { git("commit", "-q", "--no-verify", "-m", `trial: #${pr.number}`); return { ok: true, ids }; }
    git("merge", "--abort"); if (git("status", "--porcelain").stdout.trim()) { git("reset", "-q", "--hard"); }
    return { ok: files.length === 0, ids, files };
  };
  // Compile the merged tree as it stands in the scratch worktree: null when it builds, else the first errors.
  const storeOut = path.join(os.tmpdir(), "sb-stage-plan-store-out");
  const compile = () => {
    for (const a of [["unity/Tests~/CoreTests.csproj", "-c", "Release"], ["unity/Tests~/CompileCheck/Editor.csproj"], ["unity/Tests~/CompileCheck/Client.csproj", "-p:ExtraDefines=SB_STORE", "-o", storeOut]]) {
      const r = spawnSync("dotnet", ["build", ...a, "-nologo", "-v", "q", "-clp:NoSummary"], { cwd: wt, encoding: "utf8", maxBuffer: 256 * 1024 * 1024 });
      if (r.status !== 0) { const e = buildErrors((r.stdout ?? "") + (r.stderr ?? "")); return `${a[0].split("/").pop()}${a.length > 2 && a[1].includes("SB_STORE") ? " (SB_STORE)" : ""}: ${e.length ? e.join("; ") : "build failed (no CS error line found)"}`; }
    }
    return null;
  };
  const opts = {
    max,
    tryMerge: (pr) => { say(`  trying #${pr.number}`); return attempt(pr, true); },
    alone: (pr) => { const head = git("rev-parse", "HEAD").stdout.trim(); git("checkout", "-q", "--detach", base); const r = attempt(pr, false); git("checkout", "-q", "--detach", head); return r.ok; },
    touches: (pr) => git("diff", "--name-only", `${base}...pr/${pr.number}`).stdout.split("\n").filter(Boolean),
  };
  plan = planStage(ready, opts);
  if (!flag("--no-compile") && plan.taken.length) {
    say(`stage-plan: compiling the merged tree (${plan.taken.length} PRs)...`);
    const err = compile();
    if (!err) plan.built = "The merged tree compiles (test project, Client, Editor, Client with SB_STORE). Tests not run here.";
    else {
      say(`stage-plan: it does not compile (${err}); rebuilding the plan with a compile after each PR...`);
      git("checkout", "-q", "--detach", base); git("reset", "-q", "--hard", base);
      plan = planStage(ready, { ...opts, verify: (pr) => { say(`  compiling with #${pr.number}`); const e = compile(); return e ? { ok: false, why: e } : { ok: true }; }, undo: () => { git("reset", "-q", "--hard", "HEAD~1"); } });
      plan.built = plan.left.some((l) => l.kind === "build") ? "The set above compiles together; the PRs that broke the build are listed below." : `Could not find one PR that breaks the build: ${err}`;
    }
  }
} finally {
  try { run("git", ["worktree", "remove", "--force", wt], { cwd: top }); } catch { fs.rmSync(wt, { recursive: true, force: true }); try { run("git", ["worktree", "prune"], { cwd: top }); } catch {} }
}

if (flag("--json")) console.log(JSON.stringify({ kind, taken: plan.taken.map((t) => ({ number: t.pr.number, title: t.pr.title, lessons: t.ids })), left: plan.left.map((l) => ({ number: l.pr.number, why: l.why, kind: l.kind, with: l.with, files: l.files })), notReady: waiting.map((w) => ({ number: w.pr.number, why: w.why })) }, null, 2));
else console.log(report(plan, waiting, { kind }));
