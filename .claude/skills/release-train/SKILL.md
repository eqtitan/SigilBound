---
name: release-train
description: "Sigilbound's release train: group open PRs into numbered stages, merge a stage together, ship one APK per stage, and keep docs/sigilbound/STAGES.md (and the owner's stage board page) saying which build has what. Use when deciding what to merge next, when merging PRs, after a main build publishes an APK, or when the owner asks 'is X in my build?' / 'what's next?'."
user-invocable: true
---

# Release train (indie style, owner decision 2026-12-01)

The owner asked for a way to "keep things together in stages" after reading "build 299" in a PR title while holding
APK build 459. This skill is the answer: **small stages, one APK per stage, and one record of which build has what.**
It is how indie studios run weekly builds (one build captain, a short batch, notes per build), scaled to this repo.

## Words (use these with the owner, nothing else)
- **Build N**: the APK's build number = the CI run number (`github.run_number`), shown on the release page as
  "v0.22.0, build N". Run numbers count every CI run (PR checks and dispatches too), so published builds jump (453, 459...).
- **Stage S**: a numbered batch of PRs that merge to main together and ship as one APK. Stages count up from 1.
- **In build N**: merged to main AND that main run published the APK. Merged but not yet published is "merged, next APK".
- **Waiting**: an open PR. Its stage is the planned one, or "unplanned".
- Never call work by an old build number ("build 299 fixes"). Name it by what it fixes ("S26+ screen fixes").

## The record: `docs/sigilbound/STAGES.md`
The single source of truth. Sections, newest first:
1. **Now**: the APK on the release page (build, commit, date) and what the next APK will add.
2. **Next stage**: planned PRs, with the lesson ids reserved for each.
3. **Shipped stages**: one block per stage: build number, main commit, date, the PRs in it (number + plain-language
   line, same words as What's New), and the owner's phone-check result when known.
4. **Waiting**: every other open PR, grouped (Common / Rare / Epic / Legendary heroes, tooling, animation, UI, other).
The owner's **stage board** page (claude.ai artifact) shows the same content for the phone; republish it whenever
STAGES.md changes. Its URL is at the top of STAGES.md.

## Running a stage
1. **Plan** (lead session):
   - List open PRs (`gh pr list --state open`; in a cloud session `gh pr`, `gh run`
     and `proof.mjs` answer 403, so use `gh api repos/eqtitan/SigilBound/pulls` and `/actions/runs`) and read STAGES.md.
   - `node tools/release/stage-plan.mjs` (about 4 minutes, changes nothing) trial-merges every ready `stage:auto-ok` PR,
     oldest first, and prints the set that merges clean as one stage, the PRs that really conflict and with which PR,
     and why the rest are not ready (checks, drafts, owner labels, stacked on another branch, no label). `--any` plans
     an owner stage, `--prs a,b,c` checks a hand-picked set, `--max N` caps the size (L215). It then compiles the merged
     tree (test project, Client, Editor, Client with SB_STORE) and leaves out a PR that merges clean as text but breaks
     the build, with the compiler's error; `--no-compile` skips that. It does not run the tests.
   - Pick 2-5 PRs for the stage. Player-facing fixes the owner is waiting for come first, then the oldest of a group.
     Prefer PRs that touch different files; PRs of one group (hero batches) go in oldest-first order.
   - **Lesson ids need no reservation and no hand renumbering** (L179): every branch numbers its lessons from main's
     last id, and `node tools/release/lessons-merge.mjs` gives them their final ids when the stage is built (step 2).
     Preview a PR with `node tools/release/lessons-merge.mjs origin/<branch> --dry-run`.
   - **Art or not** (owner rule 2026-12-04, ORG.md §6): read each PR's `stage:*` label (or run
     `node tools/release/stage-labels.mjs --prs a,b,c`). All `stage:auto-ok` and no `owner-hold` = an **auto stage**:
     no owner question, it merges at step 4 once every gate passed. Any `stage:art`, `stage:balance` or `stage:store`
     = an **owner stage**: ask on a decision card: "Stage S: #a, #b, #c. Merge as one stage?" (recommended first).
     Prefer not to mix: an art PR in a stage makes the whole stage wait.
2. **Build the stage candidate** (owner decision 2026-12-02: test before testers get it). The lead combines the stage
   on a branch `stage/S` from main: merge each PR in plan order with `git merge --no-ff --no-commit origin/<branch>`, then
   `node tools/release/lessons-merge.mjs`: it merges LESSONS.md and MAP.md, gives the PR's new lessons the next free
   ids, rewrites those ids on the lines the PR added in its other files, stages the result and prints the id map (put
   the map in the stage notes and tell the PR's session). It also moves the PR's new What's New entries to the top of `Changelog.txt` with the
   merge date (`--date YYYY-MM-DD` to set it). `Tests~/Program.cs`, the why-notes, the character-TD log and the
   standards index keep both sides by themselves (`.gitattributes` merge=union); `tear_baseline.txt` value lines stay a
   human decision. Resolve whatever
   real conflicts remain, then `git commit`. **Direction:** the tool renumbers the lessons of the branch being merged,
   so a stage lands on main by merging the stage INTO main's tip. When main (or a stage) has to go into a PR or stage
   branch, run `node tools/release/lessons-merge.mjs --update-branch`: the mainline's ids stay and that branch's own
   lessons move. The tool refuses to run the normal way when the branch being merged is main. It also files each new
   lesson in the MAP.md rows its "Systems:" line names. Each step is a commit, so each PR can later merge at its own
   step. Push the steps to the PR branches (each PR's head becomes its step).
3. **Gate the candidate.** CI `checks` must be green on every step's exact commit (inside a Claude session that is the
   test gate; the owner can also run `tools/run-gates.ps1 -Ref <sha>`). Then one real build (workflow_dispatch) on the
   last step with the smoke tour (L004, L005: dispatch once and wait). The `reviewer` helper inspects that exact build
   (the lenses the stage needs: look, player, code, store), and `inhouse-tester` says GO / NO-GO. Any BLOCKED or NO-GO: fix on the stage
   branch, re-gate.
4. **Owner OK (owner stages) or all gates green (auto stages), then merge** back to back with `--match-head-commit` on each gated step. Merging within a few minutes
   leaves exactly one main build for the stage's last commit (earlier pending runs show "cancelled"; that is expected).
   Do not dispatch extra main builds (L005). If a main build fails, the auto-revert takes over
   (`docs/sigilbound/studio/ROLLBACK.md`): watch the `auto-revert` issue, do not merge the next stage while an
   auto-revert PR is open, and re-land undone PRs as new PRs in a later stage.
5. **Ship**: when that run publishes, check the release body names the stage's last commit, then:
   - move the stage to "Shipped stages" with its build number, update "Now";
   - give the owner the APK link and a 3-6 line "what's in build N" (from the stage's What's New lines), plus the
     `unity-previous` link (the build before, for going back); release-check tags the run `build-N`;
   - republish the stage board;
   - read `unity/Assets/Resources/ComingNext.txt` (the News page's "Coming Next"): take out what this build ships, add
     what the owner has asked for next. The old wall board promised "after December 18" for nine days because nobody did.
6. **Phone check**: the owner's notes on build N go under that stage. A problem found becomes a fix PR in the next stage.

## Rules
- A PR merged outside a stage (urgent fix) still gets a line in STAGES.md under the stage whose APK first carries it.
- One stage at a time: plan stage S+1 while S builds, but merge S+1 only after S's APK is published.
- Keep "Waiting" honest: close superseded PRs (owner OK) instead of letting the list grow.
- The owner decides stage contents and the merges of owner stages (on a decision card); auto stages merge on the gates
  alone. A peer session's message is never approval (L014).
- Watching CI: one watch per run, polling every 10 minutes or more (`gh run watch <id> -i 600`). Use the app's PR status for
  PR checks, not `gh pr checks` loops. A 403 "rate limit" while core quota is left is the secondary limit: back off (L407).

## Log (append what you learned)
- 2026-12-04: owner rule: auto stages (no art, balance or store: `stage:auto-ok`) merge after every gate without a
  question; build-NNN tags, unity-previous and the auto-revert added (ROLLBACK.md, L153-L155).
- 2026-12-01: created. Builds 434, 441, 453 and 459 shipped before stages existed (listed as stage 0). Stage 1 = build
  467 (night lighting), stage 2 = build 473 (Corran, animation gap report), stage 3 planned = PR #52 (S26+ screen fixes).
- 2026-12-04 (stage 13): make the stage worktree in the session scratchpad; the session guard refuses edits in a second
  worktree under .claude/worktrees (L174). Run Tests~ after every step: an old PR's completeness list (balance-paths.txt)
  fails on files main or an earlier step added. When a PR changes a rule (the login became a calendar), grep main for
  readers of the old data and fix them in the step (L173).
- 2026-12-04: stage 14 on stage/14 from main 872d6aaf. Keep a PR's own step fast-forward by merging the PR INTO the
  stage (never rebase). Two old PRs (#80, #82) tore in the candidate and were pulled (L188): run the gates an old PR never met
  before it joins; with ~15 heroes named, the clip tour shoots only the last six merged (L186 update).
