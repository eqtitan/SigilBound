# Decisions log

Newest first. In-direction calls the Studio Director made, plus owner decisions. One line each, with the date.

- 2026-12-05 Owner (card for PR #170, relayed by the lead): "Ship it, and treat scored check changes as non-art." A change to a hero gate's threshold or check that carries a verified, better gate-eval score block is `stage:auto-ok` even though the gate code sits under `Core/Rig` (`tools/release/stage-labels.mjs` GATE_FILES; `tools/release/gate-eval/README.md`). Models, rigs, shaders and looks are unchanged: still art.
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
