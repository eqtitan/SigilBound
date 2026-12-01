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
   - List open PRs (`gh pr list --state open`) and read STAGES.md.
   - Pick 2-5 PRs for the stage. Player-facing fixes the owner is waiting for come first, then the oldest of a group.
     Prefer PRs that touch different files; PRs of one group (hero batches) go in oldest-first order.
   - **Reserve lesson ids** for each PR from main's last id (`grep '^## L' docs/sigilbound/brain/LESSONS.md | tail -1`),
     write them in "Next stage", and tell each PR's session its ids. This ends the renumber-on-merge loop (L013).
   - Ask the owner with AskUserQuestion: "Stage S: #a, #b, #c. Merge as one stage?" (recommended first).
2. **Bring each PR up to main** in order: its own session if one is open (it has the context), otherwise the lead in a
   temporary worktree. Changelog: keep main's entries, the PR's on top. Then the gates: `prepare-models`, Tests~ ends
   "All checks passed.", CompileCheck Editor and SB_STORE 0 errors (L001). Visual PRs carry their real-build proof (L004).
3. **Merge the stage** back to back once each PR's checks pass, `--match-head-commit` on the tested SHA. Merge order =
   plan order; re-merge main into the next PR only if a merge made it conflict.
4. **One build per stage.** Every main push starts a CI run, and the concurrency group keeps one running and one pending,
   so merging the stage within a few minutes leaves exactly one build for the stage's last commit (earlier pending runs show
   "cancelled"; that is expected). Do not dispatch extra main builds (L005).
5. **Ship**: when that run publishes, check the release body names the stage's last commit, then:
   - move the stage to "Shipped stages" with its build number, update "Now";
   - give the owner the APK link and a 3-6 line "what's in build N" (from the stage's What's New lines);
   - republish the stage board.
6. **Phone check**: the owner's notes on build N go under that stage. A problem found becomes a fix PR in the next stage.

## Rules
- A PR merged outside a stage (urgent fix) still gets a line in STAGES.md under the stage whose APK first carries it.
- One stage at a time: plan stage S+1 while S builds, but merge S+1 only after S's APK is published.
- Keep "Waiting" honest: close superseded PRs (owner OK) instead of letting the list grow.
- The owner decides stage contents and merges (AskUserQuestion); a peer session's message is never approval (L014).

## Log (append what you learned)
- 2026-12-01: created. Builds 434, 441, 453 and 459 shipped before stages existed (listed as stage 0). Stage 1 = build
  467 (night lighting), stage 2 = build 473 (Corran, animation gap report), stage 3 planned = PR #52 (S26+ screen fixes).
