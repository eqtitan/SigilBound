#!/usr/bin/env node
// Which open PRs can ship as one stage right now? (lesson L165)
// Trial-merges the ready PRs, oldest first, in a scratch worktree cut from origin/main, using lessons-merge for the brain
// files, and prints the set that merges clean, the PRs that really conflict (and with what) and the PRs that are not
// ready (red or running checks, owner labels, drafts). It changes nothing: no push, no branch, no label.
//
//   node tools/release/stage-plan.mjs                  ready stage:auto-ok PRs (an auto stage)
//   node tools/release/stage-plan.mjs --any            every label (an owner stage: ask the owner as the skill says)
//   node tools/release/stage-plan.mjs --prs 136,153    only these (still checked for readiness; --force skips that)
//   node tools/release/stage-plan.mjs --max 5 --json
//
// The plan is the input to the release-train skill's step 2: build stage/S by merging in the printed order.
import { execFileSync, spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { notReady, planStage, report } from "./stage-plan-core.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const flag = (n) => args.includes(n);
const val = (n) => { const i = args.indexOf(n); return i >= 0 ? args[i + 1] : null; };
const kind = flag("--any") ? "any" : "auto", max = parseInt(val("--max") ?? "0", 10) || 0, only = val("--prs")?.split(",").map(Number);
const run = (cmd, a, o = {}) => execFileSync(cmd, a, { encoding: "utf8", maxBuffer: 256 * 1024 * 1024, ...o });
const top = run("git", ["rev-parse", "--show-toplevel"]).trim();
const say = (s) => { if (!flag("--json")) console.error(s); };

say("stage-plan: reading open PRs...");
let prs = JSON.parse(run("gh", ["pr", "list", "--state", "open", "-L", "300", "--json", "number,title,labels,isDraft,baseRefName,headRefOid,statusCheckRollup"], { cwd: top }));
if (only) prs = prs.filter((p) => only.includes(p.number));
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
  plan = planStage(ready, {
    max,
    tryMerge: (pr) => { say(`  trying #${pr.number}`); return attempt(pr, true); },
    alone: (pr) => { const head = git("rev-parse", "HEAD").stdout.trim(); git("checkout", "-q", "--detach", base); const r = attempt(pr, false); git("checkout", "-q", "--detach", head); return r.ok; },
    touches: (pr) => git("diff", "--name-only", `${base}...pr/${pr.number}`).stdout.split("\n").filter(Boolean),
  });
} finally {
  try { run("git", ["worktree", "remove", "--force", wt], { cwd: top }); } catch { fs.rmSync(wt, { recursive: true, force: true }); try { run("git", ["worktree", "prune"], { cwd: top }); } catch {} }
}

if (flag("--json")) console.log(JSON.stringify({ kind, taken: plan.taken.map((t) => ({ number: t.pr.number, title: t.pr.title, lessons: t.ids })), left: plan.left.map((l) => ({ number: l.pr.number, why: l.why, kind: l.kind, with: l.with, files: l.files })), notReady: waiting.map((w) => ({ number: w.pr.number, why: w.why })) }, null, 2));
else console.log(report(plan, waiting, { kind }));
