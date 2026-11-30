# PMO review: project state on main 3e4a408 (2026-11-30)

Reviewer: pmo agent, read-only. Nothing in the repo was edited, committed or tested.
Sources: `git log` on 3e4a408 and `origin/*`, `gh pr list`, `gh issue list`, `gh run list -w "Sigilbound Unity" -b main`,
`gh release view unity-latest`, and docs/sigilbound/{PLAN,ROADMAP,CHANGELOG,APK_SIZE}.md, brain/{MAP,LESSONS,README}.md,
unity/Assets/Resources/Changelog.txt, Client/WhatsNew.cs, Core/Changelog.cs.

## Headline facts

- **Highest PLAN step: 124** (docs/sigilbound/PLAN.md:611, KTX2 textures and LOD1). **The next step number is 125.**
- Steps 1-124 are contiguous: every number is used once, counting ranged steps (13-18, 21-24, 26-30, 32-33/35-37, 39-43,
  46-50, 51-52, 53-55, 59-63). There are no duplicates. 96 sits out of order after 97-98 (PLAN.md:444-446), and the
  "Titan cinematics" entry (PLAN.md:~399) has no number.
- Lesson ids L001-L075 run in sequence with no gaps or duplicates. Every id appears in at least one MAP.md row.
- Open GitHub PRs: **none**. Open issues: **none** (`gh pr list`, `gh issue list` both empty). PRs #1-#17 are all merged.
- What testers actually have (`unity-latest`): the **Android APK is build 271** (d5b7f89 = PR #12, 172.7 MB). The
  **Windows zip is build 275** (496c9c5 = PR #16). Run 275 was cancelled on Android (L005) but its Windows job still
  published. Run 278 (3e4a408, PR #17) is in progress: checks and android green, linux-preview still running.
  **So PR #16 (Lazlo/Aveline) and PR #17 (KTX2/LOD1) have not been seen in a real Android build yet.**

## Findings, ranked by severity

### High

**H1. ROADMAP.md is two days stale and contradicts main.**
- Evidence: ROADMAP.md:6 says "Last updated: 2026-11-28, about 07:00 UTC (main d911552)". Lines 18-21 still say "build 190
  NO-GO, 209/210 running". Testers are on 271/275.
- Lines 58-70 ("In progress") list as unmerged things that are now merged:
  - `feat/skeleton-library` (PR #3)
  - physics standard (PR #5)
  - `perf/textures-lod` (PR #17)
  - `fix/ctd-faces` / headgear (PR #2)
  - Lazlo (PR #16)
  - `fix/ctd-roster-3`: 0f3ed27 is an ancestor of main
  - `qa/reports`: 0 commits ahead
- Line 64 still carries the "renumber to step 122 / L024" merge note, which has been done (it became step 124 and L073-L075).
- None of these appear anywhere in ROADMAP: Gloam (PR #10), Hell's Puzzle (#11), real sun (#13), Augustin (#14),
  Maelis/Obrecht (#15), layout B (#12), editor fake-null (#8), LOD1 pose (#9).
- Lines 47-55 ("Next up" items 1, 2, 3, 4, 5, 7) are mostly done.
- Fix:
  - Rewrite "Where things stand", "Shipped", "In progress", "Blocked" and "Next up" from this review.
  - Set Last updated to 2026-11-30 at main 3e4a408, and name build 271 (Android) / 275 (Windows) / 278 (running).
  - Per L030, say which main build last completed.

**H2. Today's PR #17 What's New entry will never show to players who already updated (silent loss of release notes).**
- Evidence: Changelog.txt:42 adds "## 2026-11-28 | Lighter on your phone" *below* the 2026-11-30 and 2026-11-29 entries.
- `Changelog.Unseen` (Core/Changelog.cs:62-68) shows only entries *above* the last-seen key.
- Anyone on build 271 or 275 has already seen "Maelis in one piece" or "Lazlo and Aveline", so this entry is skipped.
- The date (11-28) is also wrong: it shipped 11-30.
- Fix: move it to the top as "## 2026-11-30 | Lighter on your phone". Then add a Changelog test that dated headers are
  in non-increasing order (newest first), so a merge can't bury an entry again. Add a sentence to L013 and its Prevention.

**H3. PR #12 (battle layout B, camera yaw 15°, a player-visible change to every battle) has no What's New line and no PLAN step.**
- Evidence: commit 2965a16 touches only Core/BattleLayout.cs, SceneGen.cs and tests. `grep "layout B"` finds nothing in
  PLAN.md, ROADMAP.md or Changelog.txt. L068 (LESSONS.md:683) holds the only record of the owner's choice of B.
- Fix:
  - Add `change: Battles spread each side along a straighter line and the default view is gentler, so name plates and
    health bars overlap far less.` in the new top entry.
  - Add a decisions-log line "2026-11-29: owner picked battle layout B".
  - Record it as a PLAN step (see M1).

**H4. Version line is frozen at v0.21.1 since 2026-11-23, despite more than 100 feature steps.**
- Evidence: public/game/version.js:4 has `version: "0.21.1"`, and the release name is "v0.21.1 (build 271)".
  docs/sigilbound/CHANGELOG.md's newest entry is 0.21.1 (CHANGELOG.md:16).
- Effect: the Home version line no longer tells testers or the owner anything. Only the build number does, which makes
  the "ask for the version line" triage rule weak.
- Fix (owner decision D1 below): bump to 0.22.0 now with `tools/sigilbound-version.cjs minor`, or to a 0.9/1.0 line for
  the store closed test. Then either keep CHANGELOG.md for the web game only and say so in its header, or point it at
  Changelog.txt.

### Medium

**M1. Nine merged PRs from 11-28 to 11-30 have no PLAN step.**
- The PRs: skeleton library #3, physics standard #5, Gloam #10, Hell's Puzzle #11, real sun #13, Augustin #14, layout B #12,
  Maelis/Obrecht/ground clamp #15, Lazlo/Aveline #16. Small fixes #1, #4, #6, #8, #9 also have none.
- Evidence: grep of PLAN.md for "Gloam", "real sun", "physics standard", "skeleton library", "layout B" or "Lazlo" (as a
  step) returns 0 hits. PLAN.md:6 says the plan is the one-session-at-a-time work queue.
- Fix: decide whether PLAN still tracks every change. If it does, add one catch-up "done" step for this batch (step 125,
  ticked, one line per PR with its PR number), and start the review's new work at **126**. If it doesn't, note in the
  PLAN header that PR-only work is tracked in ROADMAP "Shipped". Either way, number the review's plan from 125 or 126 and
  say which.

**M2. Steps marked open that are actually done.**
- **94 (Six new heroes)**, PLAN.md:442, is unticked. Its heroes shipped via `release/models-1` (8a4c36d on main
  2026-11-27; ROADMAP.md:56, 69). Only one `i3d_rig.py` tweak is left on `feat/new-heroes-6` (1 commit ahead). Fix: tick
  it, and move the tweak to the backlog or delete the branch.
- **95 (Phase H outfit rebuild)**, PLAN.md:443, is unticked. 411b530 "Phase H rebuild: outfit parts named Pack/Part now
  load (46 heroes rebuilt)" is on main (2026-11-27). Fix: tick it with that commit. The owner before/after approval is
  unclear, so record it as an owner check.
- **96 (Vessa)**, PLAN.md:446, is unticked. Vessa shipped (bcc9e89, 14fe1cd, Changelog "New heroes and a new Titan").
  Fix: tick it and keep the "owner review of renders" as a sub-check.
- **99**, PLAN.md:447: every sub-item is done except the owner check. Leave the parent unticked only if that is the
  convention, and say so.
- **58 (Game loading)**, PLAN.md:349, and **81 (Owner device checks)**, PLAN.md:429: correctly open. Both wait on the S26+
  phone check.

**M3. Steps or notes marked done or pending that are wrong.**
- PLAN.md:598, step 122 note: "(121 is taken by two unmerged branches.)" is stale, since 121 merged via PR #2.
- ROADMAP.md:65 says "fix/ctd-faces on hold", but PLAN 121 is ticked and PR #2 merged.
- ROADMAP.md:68 says long weapons are "Deferred", but 0f3ed27 is on main. Fix: check that the four heroes (Tallow,
  Saoirse, Hobb, Hask) really shipped, then mark it done or reverted.

**M4. Stale step reference left by the L029 renumber.**
- docs/sigilbound/APK_SIZE.md:31 and :86 say "PLAN step 121" for KTX2/LOD1. So does unity/Tests~/HeroTextureLodTests.cs:1.
  It is step 124.
- Fix: replace with 124. Add "grep the incoming branch for its old step numbers, not just lesson ids" to L029 Prevention
  (today it says lesson ids only).

**M5. Laptop-review backlog (ROADMAP.md:162-172) is partly fixed but not updated.**
- S1 "LOD1 lies flat": fixed by PR #9 (0086755).
- Hell's Puzzle "two GetComponent ?? AddComponent sites": fixed in 1112f24 (PR #8).
- Main "name plates overlap": addressed by layout B (#12, L068 still open until a real build is judged).
- "Titan cinematic camera clips into the Titan": #12 moved the shoulder view clear of the Titan.
- Augustin tail: 5f2990c (PR #14) says "tail ... fixed". Verify whether that came after the review.
- Still open, with no commit found:
  - Gloam dedication cut off, and Gloam too dark
  - real-sun sky facet at 50°+ tilt, and noon reading as dusk
  - Hell's Puzzle number over the boss plate, and the repeated pop-up title
  - Ulfgar and Aelira back cloth
  - Kaija, Clemence and Ottavia white capes
  - Aurelia cape gold vs blue
  - map side bands
  - last skill line cut off
- Fix: mark each item fixed (commit), "fix in build 278, to verify (L004)", or open, with an owner per item.

**M6. APK size is approaching the 185 MB Play Asset Delivery trigger.**
- Build 271 APK is 172.7 MB (release asset). APK_SIZE.md:33 estimates +9.8 MB for KTX2/LOD1, so build 278 lands around
  180-183 MB.
- ROADMAP.md:92 says "165 MB" and :200 says PAD "when the APK nears 185 MB".
- Fix: read build 278's APK size when it publishes. Move PAD from "Next up 9" up to an engineering item if it is above
  180 MB. Update ROADMAP's 165 MB figure.

**M7. Release checklist not walked for builds 268, 271 or 275 (ROADMAP.md:174-181).**
- The newest in-house report is docs/sigilbound/qa/inhouse-2026-11-28-8610b2b.md (run 207). There is none for any build
  since, yet 271/275 are live with testers.
- No Changelog entry exists for #12 (H3), and the PR #17 entry is misplaced (H2).
- Fix: run the in-house tester on build 278 once it publishes. Do not dispatch other runs meanwhile (L005, L030).

**M8. Lessons marked solved before a real-build proof.**
- L073 and L075 (KTX2, LOD1 skin) are "Status: solved", but no Android build of PR #17 has finished (run 278 in progress).
- L071/L072 (Lazlo/Aveline) are solved, but their Android build (run 275) was cancelled.
- L004 says visual changes are proven in a real build.
- Fix: either keep them solved and add an Evidence line once run 278's smoke frames are checked, or set them to open
  until then. Recommend adding "Evidence: run 278 smoke artifact" after it completes.

**M9. Free-to-play / licensing wording conflicts.**
- PLAN.md:20-21 rules say "no paid services". Steps 94, 96 and 118 use fal.ai (paid, owner-approved, with a $5 default
  budget: ROADMAP.md:194).
- Credits cover the TRELLIS MIT licence (CREDITS.md:60-72), so licensing is fine. The PLAN rule is simply stale.
- Fix: reword it as "no paid services without an owner-approved budget; every output CC0, MIT or owned and credited".
- Separate flag for the art-director: Gloam is "dedicated to the memory of Sam Kieth" (Changelog.txt:28, PR #10). Have
  ART_DIRECTION confirm the design is original and not a likeness of a Kieth-owned character such as The Maxx. Record
  that check in the decisions log. This is a dedication, not a licence, so it is low risk but worth one written line.

**M10. The PLAN header procedure contradicts current rules.**
- PLAN.md:8-14 says verify with `dotnet run --project unity/Tests~`, without `prepare-models.mjs` first (CLAUDE.md / L001).
  It also says "Merge into main and push" (contradicts L014: agents push their own branch, the lead merges after owner
  approval).
- Fix: replace steps 3-5 with the CLAUDE.md standing rules: prepare-models, then Tests~ with the last line "All checks
  passed.", CompileCheck 0 errors, push own branch, the lead merges, real-build proof (L004).

### Low

**L1. MAP.md and the lessons' Systems fields disagree.**
- L010, L023 and L035 name the system `materials`, and L032 names `runtime`. Neither has a MAP row.
- L029 lists `tests` and L030 lists `ci`, but neither appears in those rows.
- Fix: add L029 to `tests` and L030 to `ci`. Map `materials` to hero-models (or add a row) and `runtime` to rig-runtime.
  Consider a BrainTests check for this.

**L2. Lessons still open that need work.**
- **L031** (store id collision), LESSONS.md:306: can likely be closed. The owner retired the Capacitor app on 2026-11-28
  (526357f), and ROADMAP.md:206 records it. It stays open only for the leftover: `mobile/` still builds
  `com.sigilbound.game` as an artifact (mobile/android/app/build.gradle:7, capacitor.config.json:2). Fix: re-id
  `mobile/` (for example `com.sigilbound.web`), or mark L031 solved with a note.
- **L034** (headgear): waits on owner approval of the kit rebuild and the image-to-3D sockets (L022).
- **L040** (classifier on image-to-3D heroes): needs part splitting or landmarks.
- **L045** (silent smoke hang): the watchdog exists, the root cause is unknown. Close it when a hang is caught with SBSTALL.
- **L052** (accessory glow in the atlas): open for `accessory_attach.py` (normal/mat maps).
- **L057** (location permission): needs `aapt dump permissions` on a real APK/AAB showing COARSE without FINE. This is
  also a Play Data safety item: the real sun reads location, while READINESS says "no data collected". Check that
  location stays on the device and the form still holds.
- **L058 / L060** (real-sun lighting): need SkyTour faces judged in a real build.
- **L068** (plates, layout B): needs build 271/278 battle frames measured.
- **L070** (landmark route): needs an owner call on whether "drawing nearer" must be re-authored.

**L3. Decisions log gaps and order.**
- ROADMAP.md:206, the 2026-11-28 Capacitor line, sits below the 2026-11-22 entries and is formatted differently.
- Missing decisions:
  - 2026-11-29: layout B (L068)
  - 2026-11-29: Hell's Puzzle as a tester-only relic
  - 2026-11-29: Gloam dedication
  - 2026-11-29: real sun with on-device coarse location
  - 2026-11-30: keep only Obrecht's re-fit, revert the others (bf46974)
  - 2026-11-30: editor fake-null fix approach
- Fix: add them in date order.

**L4. ROADMAP "Waiting on the owner" item 8 mentions "merging PR #1 (only if Friends goes on)"** (ROADMAP.md:140). In this
repo PR #1 is the battle-freeze fix, which is merged. The reference points at the old repo. Fix: name the branch or
commit instead.

**L5. Windows and Android tester builds are on different commits.**
- The release body says "build 271 (d5b7f89)", but the Windows zip is build 275 (496c9c5).
- Fix: either gate the Windows publish on the same run's publish-android, or state both builds in the release body.
  Engineering, small.

**L6. Hartwin trim** (ROADMAP.md:104, 199): approved 2026-11-27, still no commit found (424a725 is a mesh swap, not the
trim). Ask the owner whether it is still wanted (D5).

**L7. Remote branch clean-up.** Branches with unmerged commits: `art-round2`, `unity-landscape` (11-25 WIP),
`feat/new-heroes-6`, `feat/titan-model` (same i3d_rig tweak), `fix/model-clipping`, `fix/model-clipping-pc` (each 1
commit, 11-28). The other ~80 branches are fully merged. Fix: the lead decides whether to keep or drop those six, and
deletes merged branches after the owner says OK.

**L8. Process note.** The repo has no `KICKOFF.md`, which the owner's global rule expects for kept projects. Offer it to
the owner once; if declined, write the one-line "declined" file.

## Open owner decisions (plain language)

1. **D1 Version number.** The game still says v0.21.1 even though it has changed a lot. Pick: bump to 0.22.0 now, or jump
   to a "1.0 beta" line for the Play Store test.
2. **D2 Should every change get a numbered plan step?** Nine changes from the last two days have no step. Pick: add one
   catch-up step (the review then starts at 126), or let the roadmap track small changes (the review starts at 125).
3. **D3 Look at today's builds and say yes or no:**
   - the new battle line-up and camera (layout B)
   - Lazlo, Aveline, Maelis and Obrecht
   - the real sun and the sky at noon
   - Hell's Puzzle
   - Gloam
   - hero colours and detail on Low and High after the texture change (step 124)

   This waits for build 278 to finish.
4. **D4 Play Store account, upload key, privacy contact email and hosting.** These are still not done (ROADMAP.md:114-132,
   steps unchanged). They block the closed test.
5. **D5 Hartwin trim.** Approved on 11-27 but never built. Still wanted?
6. **D6 Location for the real sun in the store build.** The sky uses your rough location, kept on the phone. Confirm that
   is fine for the store listing's "no data collected" answer, or turn the real sun off in the store build.
7. **D7 Old web app id.** The retired web app still builds under the store's app id. OK to rename it so the two can never
   clash?
8. **D8 Phone check on the S26+** (about 30 minutes, qa/PHONE_CHECK.md). Still never run. These are the only real numbers
   for memory, heat and frame rate, and they unlock steps 58 and 81.
9. Older items still open: Friends server (D1 database ID), paid animation clips (staying free), Apple account.

## Exact next PLAN step number

**125** (highest existing step is 124, PLAN.md:611). If the owner chooses the catch-up step in D2, it takes 125 and the
review's plan starts at **126**.
