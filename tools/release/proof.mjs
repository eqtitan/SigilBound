#!/usr/bin/env node
// Daily batched proofs (owner decision 2026-12-05; process: docs/sigilbound/studio/PROOFS.md; logic: proof-core.mjs).
// Agents check offline first and queue a request; the Release Captain merges a few requests into one proof/batch-*
// branch and dispatches ONE proof run (task=proof) for all of them, a few times a day.
//
// Agents:
//   node tools/release/proof.mjs check HERO [HERO ...]        tear_check + a flag render per hero on this commit (L008)
//   node tools/release/proof.mjs request --heroes a,b [--note "what to look at"] [--by <session name>]
//   node tools/release/proof.mjs request --no-heroes "UI layout fix" [--note ...]      (no hero to shoot)
//   node tools/release/proof.mjs list [--all]                  the queue
//   node tools/release/proof.mjs status [--branch B]           your batch's run and result
//   node tools/release/proof.mjs drop <id>                     take a request back
// Release Captain:
//   node tools/release/proof.mjs batch [--dry-run] [--max-heroes 6] [--max-branches 4] [--runner auto|hosted|laptop]
//                                                              refuses while a stage candidate or main build is pending
//                                                              on GitHub's runners (L005); --runner laptop goes ahead
//   node tools/release/proof.mjs status                        marks finished batches done/failed, prints a report each
//   node tools/release/proof.mjs cleanup [--days 7]            deletes finished proof/batch-* branches older than that
//
// The queue lives in git's common dir (<repo>/.git/sigilbound-proofs/), so every worktree on this laptop shares it and
// nothing is committed. Batches push only proof/batch-* branches and never touch main or an agent's branch.
import { execFileSync } from "node:child_process";
import { appendFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { randomBytes } from "node:crypto";
import { fileURLToPath } from "node:url";
import { fold, heroList, pickBatch, takeOursOk, batchName, requestProblems, batchReport, blockingBuilds, proofResult, SHOT_HEROES } from "./proof-core.mjs";
import { isBuildDispatch } from "./rollback-core.mjs";

const args = process.argv.slice(2);
const cmd = args[0];
const opt = (n, d) => { const i = args.indexOf(n); return i >= 0 && i + 1 < args.length ? args[i + 1] : d; };
const flag = (n) => args.includes(n);
const sh = (c, a, o = {}) => execFileSync(c, a, { encoding: "utf8", maxBuffer: 256 << 20, stdio: ["ignore", "pipe", "pipe"], ...o }).trim();
const git = (...a) => sh("git", a);
const gh = (...a) => sh("gh", a);
const tryDo = (f) => { try { return f(); } catch { return null; } };
const sleep = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
const WF = "sigilbound-unity.yml";

const ROOT = git("rev-parse", "--show-toplevel");
const DIR = join(git("rev-parse", "--path-format=absolute", "--git-common-dir"), "sigilbound-proofs");
mkdirSync(DIR, { recursive: true });
const QUEUE = join(DIR, "queue.jsonl"), CHECKS = join(DIR, "checks.jsonl");
const lines = (f) => (existsSync(f) ? readFileSync(f, "utf8").split("\n").filter(Boolean) : []);
const log = (e) => appendFileSync(QUEUE, JSON.stringify({ at: new Date().toISOString(), ...e }) + "\n");
const requests = () => fold(lines(QUEUE));
const head = () => git("rev-parse", "HEAD");
const branchNow = () => git("rev-parse", "--abbrev-ref", "HEAD");
const remoteSha = (b) => (tryDo(() => git("ls-remote", "origin", `refs/heads/${b}`)) || "").split(/\s/)[0] || null;
const show = (r) => `${r.id} [${r.state}] ${r.branch}@${String(r.sha).slice(0, 8)} heroes=${(r.heroes || []).join(",") || "-"}` +
  `${r.by ? ` by ${r.by}` : ""}${r.batch ? ` batch=${r.batch}` : ""}${r.note ? ` - ${r.note}` : ""}`;

function check() {
  const heroes = heroList(args.slice(1).filter((a) => !a.startsWith("--")).join(","));
  if (!heroes.length) { console.log("usage: proof.mjs check HERO [HERO ...]"); process.exit(2); }
  const sha = head(), out = join(DIR, "checks", sha.slice(0, 12)), models = join(ROOT, "unity", "Tools~", "models");
  mkdirSync(out, { recursive: true });
  let ok = true;
  console.log(`tear_check on ${sha.slice(0, 8)}: ${heroes.join(" ")}`);
  try { console.log(sh("node", ["tear_check.mjs", ...heroes], { cwd: models })); }
  catch (e) { ok = false; console.log(String(e.stdout || "") + String(e.stderr || "")); console.log("tear_check: over the accepted line (or failed)"); }
  for (const h of heroes) {
    const png = join(out, `${h}.png`);
    try { sh("node", ["tear_view.mjs", h, png], { cwd: models }); console.log(`render: ${png}`); }
    catch (e) { ok = false; console.log(`render failed for ${h}: ${String(e.stderr || e.message).split("\n")[0]}`); }
  }
  appendFileSync(CHECKS, JSON.stringify({ at: new Date().toISOString(), sha, heroes, ok, out }) + "\n");
  console.log(ok ? `Offline check passed. LOOK at the renders in ${out} before asking (L008), then: node tools/release/proof.mjs request --heroes ${heroes.join(",")}`
    : "Offline check FAILED: fix it before asking for a real proof (a real build would fail or show the same fault).");
  process.exitCode = ok ? 0 : 1;
}

function lastCheck(sha) {
  const all = lines(CHECKS).map((l) => tryDo(() => JSON.parse(l))).filter((c) => c && c.sha === sha);
  if (!all.length) return null;
  // Every hero's newest result on this commit; ok only when each named hero's newest check passed.
  const heroes = new Set(all.flatMap((c) => c.heroes)), byHero = {};
  for (const c of all) for (const h of c.heroes) byHero[h] = c.ok;
  return { sha, heroes: [...heroes].filter((h) => byHero[h]), ok: all[all.length - 1].ok };
}

function request() {
  const branch = opt("--branch", branchNow()), sha = branch === branchNow() ? head() : remoteSha(branch);
  const skipReason = opt("--no-heroes"), heroes = skipReason ? [] : heroList(opt("--heroes", ""));
  const problems = requestProblems({ branch, sha, remoteSha: remoteSha(branch), heroes, check: lastCheck(sha), skipReason });
  if (problems.length) { console.log("Not queued:\n- " + problems.join("\n- ")); process.exit(1); }
  const dup = requests().find((r) => r.branch === branch && ["waiting", "batched"].includes(r.state));
  if (dup) { console.log(`Already queued: ${show(dup)}\n(drop it first to change it: node tools/release/proof.mjs drop ${dup.id})`); process.exit(1); }
  const id = `p${new Date().toISOString().replace(/\D/g, "").slice(2, 12)}-${randomBytes(2).toString("hex")}`;
  log({ id, state: "waiting", branch, sha, heroes, note: opt("--note", skipReason ? `no heroes: ${skipReason}` : ""), by: opt("--by", "") });
  console.log(`Queued ${id}. The Release Captain batches waiting requests a few times a day (docs/sigilbound/studio/PROOFS.md).` +
    `\nCheck with: node tools/release/proof.mjs status --branch ${branch}`);
}

function list() {
  const all = requests().filter((r) => flag("--all") || ["waiting", "batched"].includes(r.state));
  console.log(all.length ? all.map(show).join("\n") : "The proof queue is empty.");
}

function drop() {
  const r = requests().find((x) => x.id === args[1]);
  if (!r) { console.log(`No request ${args[1]}`); process.exit(1); }
  if (r.state === "batched") console.log("Already in a batch run: dropping only takes it off the report.");
  log({ id: r.id, state: "dropped" }); console.log(`Dropped ${r.id}.`);
}

function batch() {
  const maxHeroes = Number(opt("--max-heroes", SHOT_HEROES)), maxBranches = Number(opt("--max-branches", 4));
  const runner = opt("--runner", "auto"), dry = flag("--dry-run");
  const { picked } = pickBatch(requests(), { maxHeroes, maxBranches });
  if (!picked.length) { console.log("Nothing waiting."); return; }
  const name = batchName();
  console.log(`${dry ? "DRY RUN: would make" : "Making"} ${name} from origin/main with:\n` + picked.map((r) => "  " + show(r)).join("\n"));
  // L005: never on GitHub's runners while a stage candidate or main build is pending; the laptop runner may go ahead.
  if (runner !== "laptop") {
    const runs = JSON.parse(gh("run", "list", "--workflow", WF, "--limit", "40", "--json", "databaseId,headBranch,event,status"))
      .map((r) => ({ id: r.databaseId, branch: r.headBranch, event: r.event, status: r.status }));
    for (const r of runs) if (r.event === "workflow_dispatch" && blockingBuilds([r]).length)
      r.isBuild = isBuildDispatch(JSON.parse(gh("run", "view", String(r.id), "--json", "jobs")).jobs);
    const busy = blockingBuilds(runs);
    if (busy.length) {
      console.log(`Not dispatched: ${busy.map((r) => `${r.branch} run ${r.id} (${r.status})`).join(", ")} is pending on GitHub's runners (L005).` +
        "\nWait for it, or send the batch to the laptop: --runner laptop.");
      if (!dry) process.exitCode = 1;
      return;
    }
  }
  if (dry) return;
  git("fetch", "-q", "origin", "main", ...picked.map((r) => `+refs/heads/${r.branch}:refs/remotes/origin/${r.branch}`));
  const wt = mkdtempSync(join(tmpdir(), "proof-batch-"));
  const merged = [];
  try {
    git("worktree", "add", "-q", "--detach", wt, "origin/main");
    const g = (...a) => sh("git", ["-C", wt, ...a]);
    for (const r of picked) {
      try { g("merge", "--no-ff", "--no-edit", "-m", `proof batch ${name}: ${r.branch} (${r.id})`, r.sha); merged.push(r); continue; }
      catch { /* conflict: below */ }
      const files = (tryDo(() => g("diff", "--name-only", "--diff-filter=U")) || "").split("\n").filter(Boolean);
      if (takeOursOk(files)) {
        g("checkout", "--ours", "--", ...files); g("add", "--", ...files); g("commit", "--no-edit", "-q");
        console.log(`  ${r.branch}: kept main's side of ${files.join(", ")} (docs and changelog only)`); merged.push(r);
      } else {
        tryDo(() => g("merge", "--abort"));
        log({ id: r.id, note: `${r.note ? r.note + "; " : ""}conflicted with ${name} in ${files.join(", ")}: rebase on main` });
        console.log(`  ${r.branch}: CONFLICTS in ${files.join(", ")}; left waiting (the agent rebases on main)`);
      }
    }
    if (!merged.length) { console.log("Every request conflicted; no batch made."); return; }
    g("push", "-q", "origin", `HEAD:refs/heads/${name}`);
    const heroes = [...new Set(merged.flatMap((r) => r.heroes || []))];
    gh("workflow", "run", WF, "--ref", name, "-f", "task=proof", "-f", `clip_heroes=${heroes.join(",")}`, "-f", `runner=${runner}`);
    let run = null;
    for (let i = 0; i < 12 && !run; i++) { sleep(5000); run = tryDo(() => JSON.parse(gh("run", "list", "--workflow", WF, "--branch", name, "--limit", "1", "--json", "databaseId,url"))[0]); }
    for (const r of merged) log({ id: r.id, state: "batched", batch: name, run: run && run.databaseId, url: run && run.url });
    console.log(`Dispatched the proof of ${name}: ${run ? run.url : "(run id not found yet; status finds it)"}\nclip_heroes=${heroes.join(",") || "(none: the newest What's New entry)"}`);
  } finally {
    tryDo(() => git("worktree", "remove", "--force", wt)); tryDo(() => rmSync(wt, { recursive: true, force: true }));
  }
}

function status() {
  const branch = opt("--branch"), all = requests();
  const batches = [...new Set(all.filter((r) => r.batch && (!branch || r.branch === branch) && r.state !== "dropped").map((r) => r.batch))].slice(-10);
  if (!batches.length) { const w = all.filter((r) => r.state === "waiting" && (!branch || r.branch === branch)); console.log(w.length ? w.map(show).join("\n") : "No batches yet."); return; }
  for (const b of batches) {
    const mine = all.filter((r) => r.batch === b);
    let id = mine.find((r) => r.run)?.run;
    if (!id) id = tryDo(() => JSON.parse(gh("run", "list", "--workflow", WF, "--branch", b, "--limit", "1", "--json", "databaseId"))[0]?.databaseId);
    const run = id ? tryDo(() => JSON.parse(gh("run", "view", String(id), "--json", "status,conclusion,url,jobs"))) : null;
    if (!run) { console.log(`${b}: run not found`); continue; }
    if (run.status === "completed") {
      const res = proofResult(run.jobs);   // linux-preview, display-matrix and layout-tours must all have passed
      const state = res.passed ? "done" : "failed";
      for (const r of mine.filter((x) => x.state === "batched")) log({ id: r.id, state, conclusion: res.jobs.join(", ") || run.conclusion });
    }
    console.log(batchReport(b, { ...run, id }, mine) + (run.status === "completed" ? "\n  shots: that run's artifacts sigilbound-unity-smoke (smoke tour, clip heroes; video/<hero>_battle.mp4|.gif and <hero>_turntable for the review sheet), sigilbound-unity-matrix and sigilbound-unity-layout (battle layout, phone)" : ""));
  }
}

function cleanup() {
  const days = Number(opt("--days", 7)), cut = Date.now() - days * 864e5, all = requests();
  const done = new Set(all.filter((r) => r.batch && ["done", "failed", "dropped"].includes(r.state)).map((r) => r.batch));
  const live = new Set(all.filter((r) => r.batch && r.state === "batched").map((r) => r.batch));
  const remote = (tryDo(() => git("ls-remote", "--heads", "origin", "proof/batch-*")) || "").split("\n").map((l) => l.split("\t")[1]).filter(Boolean);
  for (const ref of remote) {
    const b = ref.replace("refs/heads/", ""), m = /batch-(\d{4})(\d\d)(\d\d)-/.exec(b);
    if (!m || live.has(b) || !done.has(b) || Date.UTC(+m[1], +m[2] - 1, +m[3]) > cut) continue;
    if (tryDo(() => git("push", "-q", "origin", "--delete", b)) !== null) console.log(`deleted ${b}`);
  }
}

const COMMANDS = { check, request, list, drop, batch, status, cleanup };
if (!COMMANDS[cmd]) { console.log(readFileSync(fileURLToPath(import.meta.url), "utf8").split("\n").filter((l) => l.startsWith("//")).slice(0, 22).join("\n")); process.exit(cmd ? 2 : 0); }
COMMANDS[cmd]();
