// Which open PRs can go into one stage together? (lesson L215; used by tools/release/stage-plan.mjs)
// Pure decisions: which PRs are ready (labels, checks, base), and the greedy plan over a trial-merge function that the
// tool supplies (a real `git merge` plus lessons-merge in a scratch worktree). No git and no network here.

// A PR in the shape of `gh pr list --json number,title,labels,isDraft,baseRefName,headRefOid,statusCheckRollup` (fromRest makes it).
// Returns null when the PR may join a stage of this kind, else the reason it may not.
//   kind "auto": only stage:auto-ok PRs (no owner question).  kind "any": every label (the caller asks the owner).
export function notReady(pr, { kind = "auto", base = "main" } = {}) {
  const labels = (pr.labels ?? []).map((l) => (typeof l === "string" ? l : l.name));
  if (pr.isDraft) return "draft";
  if (pr.baseRefName && pr.baseRefName !== base) return `stacked on ${pr.baseRefName}, not ${base}`;
  if (labels.includes("owner-hold")) return "owner-hold";
  const stage = labels.filter((l) => l.startsWith("stage:"));
  if (stage.length === 0) return "no stage label yet";
  if (kind === "auto" && !(stage.length === 1 && stage[0] === "stage:auto-ok")) return `needs the owner (${stage.filter((l) => l !== "stage:auto-ok").join(", ")})`;
  const c = checksState(pr);
  if (c !== "green") return c === "none" ? "no checks run on its head" : `checks ${c}`;
  return null;
}

// The same PR and its checks from the REST API (cloud sessions have no GraphQL, so `gh pr list` answers 403 there). A re-run
// replaces the older run of its own check suite only, as in the rollup: one red run in another suite still makes it red.
export function fromRest(pull, checkRuns = []) {
  const newest = new Map();
  for (const c of checkRuns) { const k = `${c.check_suite?.id}/${c.name}`, o = newest.get(k); if (!o || c.id > o.id) newest.set(k, c); }
  return {
    number: pull.number, title: pull.title, labels: pull.labels ?? [], isDraft: !!pull.draft, baseRefName: pull.base?.ref, headRefOid: pull.head?.sha,
    statusCheckRollup: [...newest.values()].map((c) => ({ name: c.name, status: (c.status ?? "").toUpperCase(), conclusion: (c.conclusion ?? "").toUpperCase() })),
  };
}

// "green" | "running" | "red" | "none": the `checks` job of the Unity workflow on the PR's head (the merge gate, L001).
export function checksState(pr) {
  const runs = (pr.statusCheckRollup ?? []).filter((c) => c.name === "checks");
  if (runs.length === 0) return "none";
  if (runs.some((c) => c.status !== "COMPLETED")) return "running";
  return runs.every((c) => c.conclusion === "SUCCESS") ? "green" : "red";
}

// Greedy plan, oldest PR first (the release train's order). tryMerge(pr) merges the PR onto the stage built so far and
// returns { ok: true, ids } (kept) or { ok: false, files: [conflicted files] } (undone). For a PR that does not fit,
// alone(pr) says whether it merges onto the base by itself, and touches(pr) lists its changed files, so the reason can
// name the PR it collides with. max: the largest stage wanted (0 = no limit).
// verify(pr), when given, runs after a PR merged (the tool compiles the merged tree): { ok } keeps it, { ok: false, why }
// takes it out again through undo(pr): two PRs can merge clean as text and still not build together (stage 13: main's
// #154 and #77 each added a local named `core` to one method, CS0128).
export function planStage(prs, { tryMerge, alone, touches, max = 0, verify = null, undo = null }) {
  const taken = [], left = [];
  for (const pr of [...prs].sort((a, b) => a.number - b.number)) {
    if (max > 0 && taken.length >= max) { left.push({ pr, why: `stage is full (${max})`, kind: "full" }); continue; }
    const r = tryMerge(pr);
    if (r.ok) {
      const v = verify ? verify(pr) : { ok: true };
      if (v.ok) { taken.push({ pr, ids: r.ids ?? [] }); continue; }
      undo?.(pr);
      left.push({ pr, why: `merges clean but does not build${taken.length ? " with the PRs before it" : " on main"}: ${v.why}`, kind: "build" });
      continue;
    }
    const files = r.files ?? [];
    if (!alone(pr)) { left.push({ pr, why: `conflicts with ${"main"} itself: rebase it (${short(files)})`, kind: "main", files }); continue; }
    const mine = new Set(files);
    const with_ = taken.filter((t) => touches(t.pr).some((f) => mine.has(f))).map((t) => t.pr.number);
    left.push({ pr, why: `conflicts with ${with_.length ? with_.map((n) => "#" + n).join(", ") : "an earlier PR of this stage"} (${short(files)})`, kind: "pr", with: with_, files });
  }
  return { taken, left };
}

const short = (files) => files.length <= 3 ? files.join(", ") : `${files.slice(0, 3).join(", ")} and ${files.length - 3} more`;

// The report the Release Captain reads.
// The first compiler errors of a `dotnet build` log, as "file(line): CS0128 message", repo-relative, without repeats.
export function buildErrors(log, max = 4) {
  const out = [];
  for (const m of log.matchAll(/^\s*(.+?)\((\d+),\d+\): error (CS\d+): (.*?)(?: \[[^\]]*\])?\s*$/gm)) {
    const file = m[1].replace(/\\/g, "/").replace(/^.*?\/(unity\/)/, "$1"), e = `${file}(${m[2]}): ${m[3]} ${m[4]}`;
    if (!out.includes(e)) out.push(e);
    if (out.length >= max) break;
  }
  return out;
}

export function report({ taken, left, built }, notReadyList, { base = "main", kind = "auto" } = {}) {
  const out = [];
  out.push(`Stage plan (${kind === "auto" ? "auto-ok PRs, no owner question" : "all labels: owner stage"}) on ${base}`);
  out.push("");
  out.push(`Merges clean as one stage, in this order (${taken.length}):`);
  for (const t of taken) out.push(`  #${t.pr.number}  ${t.pr.title}${t.ids.length ? `  [lessons ${t.ids[0]}${t.ids.length > 1 ? "-" + t.ids.at(-1) : ""}]` : ""}`);
  if (taken.length === 0) out.push("  (none)");
  if (built) out.push(`  ${built}`);
  if (left.length) { out.push(""); out.push(`Ready but not in this stage (${left.length}):`); for (const l of left) out.push(`  #${l.pr.number}  ${l.why}`); }
  if (notReadyList.length) {
    out.push(""); out.push(`Not ready (${notReadyList.length}):`);
    const by = new Map();
    for (const n of notReadyList) by.set(n.why, [...(by.get(n.why) ?? []), n.pr.number]);
    for (const [why, nums] of by) out.push(`  ${why}: ${nums.map((n) => "#" + n).join(" ")}`);
  }
  return out.join("\n");
}
