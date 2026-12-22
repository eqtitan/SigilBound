# Decisions log

Newest first. In-direction calls the Studio Director made, plus owner decisions. One line each, with the date.

- 2026-12-22 Owner: "You can change up the structure and how the agents work. You can get rid of them." Done by the lead:
  one lead, three helpers (reviewer, character-td, inhouse-tester); nine department roles, the six role templates, four
  borrowed skills and five borrowed rule files removed; area rules that load by themselves; lessons are searched, not read whole.
  This replaces parts of the 2026-12-02 kickoff: departments and director gates, the Principal seat on Fable, lead + 5 (now
  lead + 2, because sessions kept stopping on usage limits), the daily noon release (now: when something is ready),
  the weekly digest (never written) and the notes file (the two-line why-note stays in each report). Unchanged: pillars,
  who approves what, the auto-merge rule, release train, rollback, Codex rules. Reusable copy: `tools/game-template/`.
- 2026-12-02 Owner (kickoff, kept from KICKOFF.md): sell on Google Play; benchmark RAID-class realism on the S26+; not
  now: engine change, monetisation decision.
- 2026-12-20 Owner: ChatGPT Codex joins (CODEX_WORKFLOW.md section 8, all ten defaults): code and tools first, then one
  hero pilot; fal TRELLIS + Blender; keys as Codex secrets; author maps at 2K, ship size later; separate parts; shared clips
  + a signature ult for Epic and up, no Mixamo; owner approves Codex art; owner-hold on every codex/ PR; Claude drafts
  Codex briefs; branch protection on main.
- 2026-12-05 Owner: GO on analytics service (Cloudflare Worker + D1 in the existing account, after v1) and consent
  wording A exactly, two equal buttons. Play Store build collects nothing in v1. Feedback + Play log PR goes to the train.
- 2026-12-05 Playtest-analytics + store-launch lanes (owner rule: lanes agree, owner gives the final GO): v1 store build
  collects nothing (Play vitals for crashes); tester builds get the on-device play log and screenshot feedback; after v1,
  opt-in first-party Cloudflare Worker + D1, consent wording A, 90-day retention. Owner GO on service and wording pending.
- 2026-12-04 Owner: close open work fast with a way back. (1) Every published main build is tagged `build-NNN` and the
  APK before it stays downloadable on `unity-previous` (both links in the release notes). (2) A failed main build
  (checks, build, smoke or layout gate) is reverted automatically: revert PR, merged when its checks pass, main
  rebuilt, issue to the lead and owner; never a revert of a revert, never past the last `build-NNN`, one at a time.
  (3) Stages with no art, balance or store change merge automatically once CI, the candidate build and the art + QA
  gates pass; art, balance and store stages wait for the owner. Labels make it mechanical (`stage:*`). (4) The Unity
  licence seat flake gets one automatic retry. Runbook: `ROLLBACK.md`; rules: ORG.md §6 and §8.
- 2026-12-02 Owner (after principal review ITERATE): client-engineer replaces two template roles; pmo retired; audio
  becomes a measured IC; stage candidates are gated before merge; sharper pillars. See KICKOFF.md approved changes.
- 2026-12-02 Owner: adapted kickoff approved. Principal Fable high; Studio Director on Opus; guided; standard
  rigor (full for save, economy, art pipeline, release); concurrency master + 5; long runs: CI builds, sims, bakes.
- 2026-12-02 Owner: benchmark RAID-class realism; teaching = why-note per task + weekly digest.
- 2026-12-02 Studio Director: CI `checks` job is the test gate inside sessions (session sandbox cuts long .NET runs);
  owner can run `tools/run-gates.ps1` locally.
- 2026-12-01 Owner: AAA plan adopted (P0 ship S26+ fixes, P1 tools + feel, P2 hero batches + store gates,
  P3 QA automation); release train with stages 3-10.
