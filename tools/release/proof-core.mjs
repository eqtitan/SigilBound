// Daily batched proofs: the decisions, kept pure so tools/release/proof-core.test.mjs replays them offline.
// The command line is tools/release/proof.mjs; the process is docs/sigilbound/studio/PROOFS.md (owner decision 2026-12-05).
//
// The queue is an append-only JSON-lines log shared by every worktree on the laptop (inside git's common dir, never
// committed). Each line is one event about one request id; the last line for an id holds its state:
//   waiting  (asked; offline checks passed)  -> batched (merged into proof/batch-*, run dispatched) -> done | failed
//   waiting  -> dropped (by the requester), or stays waiting with a note when its branch conflicted with the batch.

export const STATES = ["waiting", "batched", "done", "failed", "dropped"];
export const HERO_ID = /^[a-z]+$/;                 // what the workflow's clip_heroes input accepts (one word, lower case)
export const SHOT_HEROES = 6;                      // the clip tour shoots the first 6 clip heroes and tear-checks all

// Folds the log into the current requests, oldest first. Lines that don't parse are skipped (a half-written line from a
// crash must not stop the queue).
export function fold(lines) {
  const byId = new Map();
  for (const line of lines) {
    let e; try { e = JSON.parse(line); } catch { continue; }
    if (!e || typeof e.id !== "string") continue;
    byId.set(e.id, { ...(byId.get(e.id) || {}), ...e });
  }
  return [...byId.values()].sort((a, b) => (a.at < b.at ? -1 : a.at > b.at ? 1 : 0));
}

export const heroList = (s) => [...new Set(String(s || "").split(",").map((h) => h.trim()).filter(Boolean))];
export const badHeroes = (heroes) => heroes.filter((h) => !HERO_ID.test(h));

// Which waiting requests go into the next batch: oldest first; a request joins only if the batch then still names at
// most maxHeroes heroes (so every hero is shot, not just tear-checked) and maxBranches branches. A request asking for more
// heroes than fit on its own still goes, alone, so nothing waits forever. Requests without heroes (UI, layout) always fit.
export function pickBatch(requests, { maxHeroes = SHOT_HEROES, maxBranches = 4 } = {}) {
  const picked = [], heroes = new Set();
  for (const r of requests.filter((x) => x.state === "waiting")) {
    if (picked.length >= maxBranches) break;
    const union = new Set([...heroes, ...(r.heroes || [])]);
    if (picked.length && union.size > maxHeroes) continue;
    picked.push(r); for (const h of r.heroes || []) heroes.add(h);
  }
  return { picked, heroes: [...heroes] };
}

// When an agent branch conflicts with the batch only in these files, the batch keeps its own side: a proof needs the
// heroes and the code, not every agent's notes. Lesson numbers, the changelog and docs differ on every branch.
export const OURS_OK = [/^docs\//, /\.md$/i, /^unity\/Assets\/Sigilbound\/Core\/Changelog\.cs$/];
export const takeOursOk = (files) => files.length > 0 && files.every((f) => OURS_OK.some((re) => re.test(f)));

export function batchName(date = new Date()) {
  const p = (n) => String(n).padStart(2, "0");
  return `proof/batch-${date.getUTCFullYear()}${p(date.getUTCMonth() + 1)}${p(date.getUTCDate())}-${p(date.getUTCHours())}${p(date.getUTCMinutes())}`;
}

// May this request be queued? An offline check (tear_check + renders) must have passed on exactly the commit asked for
// (or be skipped with a reason, for work with no hero), and that commit must be on origin (L030: only pushed work counts).
export function requestProblems({ branch, sha, remoteSha, heroes, check, skipReason }) {
  const p = [];
  if (!branch || branch === "main" || branch.startsWith("proof/")) p.push("ask from your own work branch (not main or proof/*)");
  if (!sha) p.push("no commit");
  if (remoteSha !== sha) p.push(`origin/${branch} is ${remoteSha ? remoteSha.slice(0, 8) : "missing"}, your HEAD is ${String(sha).slice(0, 8)}: push first (L030)`);
  const bad = badHeroes(heroes); if (bad.length) p.push(`not hero ids: ${bad.join(", ")} (lower-case words, as in SB_Hero_<id>_HD.glb)`);
  if (heroes.length && !skipReason) {
    if (!check || check.sha !== sha) p.push("run the offline check on this commit first: node tools/release/proof.mjs check " + heroes.join(" "));
    else if (!check.ok) p.push("the offline check failed on this commit: fix it (or look at the renders and lower the line) first");
    else { const missing = heroes.filter((h) => !(check.heroes || []).includes(h)); if (missing.length) p.push(`no offline check for: ${missing.join(", ")}`); }
  }
  if (!heroes.length && !skipReason) p.push("name the heroes to shoot (--heroes a,b) or say why there are none (--no-heroes \"UI layout fix\")");
  return p;
}

// The jobs that carry a proof's gates: linux-build (the Linux player), linux-preview (smoke tour), display-matrix (layout at every shape) and
// layout-tours (battle layout, phone tour), and motion-tour (the motion half of a whole tour; skipped for a short proof
// tour). A job the run doesn't have (an older workflow) or skipped is not asked for; linux-preview
// always is. passed = every one of them that ran ended in success.
export const PROOF_JOBS = ["linux-build", "linux-preview", "display-matrix", "layout-tours", "motion-tour"];
export function proofResult(jobs) {
  const got = PROOF_JOBS.map((n) => (jobs || []).find((j) => j.name === n)).filter((j) => j && j.conclusion !== "skipped");
  const lp = got.find((j) => j.name === "linux-preview");
  return { passed: !!lp && got.every((j) => j.conclusion === "success"), jobs: got.map((j) => `${j.name} ${j.conclusion || j.status}`) };
}

// One line per finished batch for the requesters: the run, its result and where the shots are.
export function batchReport(batch, run, requests) {
  const mine = requests.filter((r) => r.batch === batch);
  const res = proofResult(run.jobs);
  const head = `${batch}: run ${run.url || run.id} ${run.status === "completed" ? run.conclusion : run.status}` +
    (res.jobs.length ? ` (${res.jobs.join(", ")})` : "");
  return [head, ...mine.map((r) => `  ${r.id} ${r.branch} heroes=${(r.heroes || []).join(",") || "-"} by ${r.by || "?"}`)].join("\n");
}

// L005 (Release Captain's rule): a batch must not take GitHub's runners while a stage candidate or a main build is queued
// or running; on the laptop runner it may go ahead. runs = recent "Sigilbound Unity" runs {id, branch, event, status,
// isBuild}; isBuild is rollback-core's isBuildDispatch for a dispatch (false for a proof or checks-only run).
export const ACTIVE = ["queued", "in_progress", "waiting", "pending", "requested"];
export const blockingBuilds = (runs) => runs.filter((r) => ACTIVE.includes(r.status) && (r.branch === "main" || /^stage\//.test(r.branch || ""))
  && (r.event === "push" || (r.event === "workflow_dispatch" && r.isBuild !== false)));
