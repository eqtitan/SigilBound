# Proofs: check offline first, then batch the real builds

Owner decisions 2026-12-05: proof-only builds, a Unity import cache, the laptop as a proof runner, and daily batched
proofs. About 19 agents need real-build proofs (L004), and a full build took a median of **86.6 minutes** (49 runs,
2026-12-01 to 12-05). This page says how a proof is asked for, built and read. Owner: technical-director (CI); the
Release Captain runs the batches.

## What a proof run is
`Actions > Sigilbound Unity > Run workflow`, **task `proof`** (or `gh workflow run sigilbound-unity.yml --ref <branch>
-f task=proof -f clip_heroes=a,b`):

| Job | build-apk | proof |
|---|---|---|
| checks (tests, compile checks, shader check) | yes | yes |
| android (APK) | yes | **skipped** |
| linux-preview: build and smoke tour | the whole tour | **the short proof tour** (below), or the whole tour with `full_tour` or `scenes` |
| display-matrix: every fixed screen at 13 display shapes (layout gate), beside the smoke tour | yes | yes |
| layout-tours: battle layout tour (gate) and phone tour (pop-up gate), beside the smoke tour | yes | yes |
| motion-tour: the motion half of the whole tour (beat, pilot, moves, capes, puzzle, forms, clip check, maps, LOD, faces, low tier), beside linux-preview's screens half | yes | only with `full_tour` or `scenes` |
| linux-preview: night lighting and perf tours | yes (dispatches) | **skipped** |
| windows, publish-android, release-check, unity-preview publish | yes / main only | **skipped** |

- **The short proof tour** (`ShotsMode.ProofTour`): Home, one hero page, one battle with its budget line, the proof's
  heroes on the Home line-up with their pose check, then the clip check of those heroes (hero page, every clip frame, tear
  lines). About 2 minutes instead of 27 to 33. It has no gallery, story stops, lairs, skies, Titan, or beat, pilot, cape,
  puzzle, form, maps, LOD, face and low-tier passes: set `full_tour` when your change touches those (UI screens, VFX,
  animation timing, the Titan), and remember a stage candidate always runs everything.
- The shots and logs are three artifacts of the run: `sigilbound-unity-smoke` (smoke tour, your clip heroes),
  `sigilbound-unity-matrix` (display shapes) and `sigilbound-unity-layout` (battle layout, phone). A whole tour
  (`full_tour`, `build-apk`, main) has a fourth, `sigilbound-unity-motion`: its clip check, tear lines, beat, cape and
  move checks are there, not in `sigilbound-unity-smoke` (L235). Since build-team (2026-12-13) the matrix runs as four
  `display-matrix-part` jobs and the motion half as two `motion-tour-part` jobs side by side; `display-matrix` and
  `motion-tour` merge their shots back into the same two artifacts. In `sigilbound-unity-motion` the clip check, capes,
  maps, LOD and faces are at the top as before, and the beat tour, pilot tour and move checks are in `beat-pilot-moves/`.
  An artifact whose name ends in `-retry` (or `-part-N`) means an upload stalled and was tried again (or a merge failed):
  the shots are the same. Nothing is published, nothing is
  tagged, and a proof on main never counts as a build for the auto-revert (`proof-run` job; `isBuildDispatch`).
- **Time:** about **33 minutes** instead of 87 (run 47510670206: 32.5; your hero shots are ready after about 12, the display
  matrix is the rest). Before the short tour and the parallel jobs a proof took 57.8 (run 47499433458); the jobs it skips
  have medians of android 13.4, windows 5.7, night 4.8 and perf 3.4 minutes (L220). One Unity licence activation instead of three, so fewer seat flakes (L153).
- `clip_heroes`: comma-separated hero ids. The first 6 are shot, all of them are tear-checked.
- `runner`: `auto` (default) uses the owner's laptop when it is online and idle, else GitHub's runners
  (`tools/runner/README.md`); `hosted` and `laptop` force one.
- Still a full build: everything that touches the APK or Windows (the APK size, Android-only code, store builds) needs
  `build-apk`. The stage candidate (release train step 3) is always a `build-apk` run.

## The agent's steps
1. **Offline first, on the commit you will push.** For hero work:
   ```
   node tools/release/proof.mjs check HERO [HERO ...]
   ```
   It runs `unity/Tools~/models/tear_check.mjs` (the smoke tour's SBTEAR rules against `docs/sigilbound/art/tear_baseline.txt`)
   and renders each hero's worst frames with the flags coloured (`tear_view.mjs`). **Look at the renders** (L008, L122). A
   failed check means a real build would fail or show the same fault: fix it first. Use your area's own offline previews
   too (the `tools/*-preview.mjs` pages, the character-td renders, BattleLineTests for layout).
2. **Push** your branch (L030: only pushed work counts).
3. **Ask:**
   ```
   node tools/release/proof.mjs request --heroes vex,azura --note "Vex's new facets, Azura's gown in Hit_Kneel" --by <your session name>
   node tools/release/proof.mjs request --no-heroes "battle HUD spacing" --note "look at the matrix shots"
   ```
   It refuses when the branch head is not on origin or the offline check did not pass on that exact commit.
4. **Wait for the batch** (cadence below). `node tools/release/proof.mjs status --branch <your branch>` shows the run
   and its result. Read your heroes' shots in the run's `sigilbound-unity-smoke` artifact (the clip tour's shots and the
   `SBTEAR-HERO` lines in `shots.log`) and the gates. A batch that failed on someone else's change: look at your own heroes' shots anyway and
   tell the captain whether yours are clean; the captain re-runs the suspect on its own.
5. **Urgent only** (the owner is waiting on it, or a batch can't take it): dispatch one proof yourself on your branch,
   once, and wait (L005). Don't dispatch `build-apk` for a proof.

The queue lives in the main checkout's `.git/sigilbound-proofs/` (shared by every worktree on the laptop, never
committed). `list` shows it, `drop <id>` takes a request back.

## The Release Captain's steps (cadence agreed with the captain)
- **Four batches a day, Eastern:** 08:00, 10:45 (a proof takes about 33 minutes, so it ends well before the noon cut-off),
  15:00 and 19:00, plus one whenever 6 heroes are waiting. The noon train runs `proof.mjs status` first, so the 10:45
  batch counts for that day.
- **Candidates and main builds come first (L005).** `batch` refuses to dispatch while a stage candidate (`stage/*`
  build-apk) or a main build is queued or running on GitHub's runners. `--runner laptop` goes ahead: the laptop takes
  proofs, GitHub's runners keep candidates and main builds.
  ```
  node tools/release/proof.mjs batch --dry-run      # see what goes in
  node tools/release/proof.mjs batch                # repeat while requests wait: each batch is its own run, in parallel
  node tools/release/proof.mjs status               # marks finished batches done / failed, prints a report each
  node tools/release/proof.mjs cleanup              # deletes finished proof/batch-* branches older than 7 days
  ```
- A batch is `proof/batch-<UTC date>-<time>`: origin/main plus each request's exact commit merged in, oldest first, at
  most 6 heroes (all shot) and 4 branches. A conflict only in docs, `*.md` or `Changelog.cs` keeps main's side; any
  other conflict leaves that request waiting with a note to rebase on main.
- Send each finished batch's report to the agents in it (or the lead when an agent's session is gone).
- A batch proves the combination, not each branch alone. A branch still needs its own green `checks` on its own commit
  and the stage candidate build before it merges (release train). A proof batch is never a stage candidate.

## Why
- Most of the 87 minutes was never the APK: linux-preview took 64 (the smoke tour 28 and the display matrix 19 render in
  software GL). The proof task drops the 27 minutes of jobs a proof doesn't read; batching turns several agents' runs into
  one; the laptop adds a second machine for proofs. The display matrix and the battle layout and phone tours now run in their own jobs beside the
  smoke tour (L221, L223), and a proof's smoke tour is the short one. Next lever (not done): split the display matrix's
  13 shapes over two or three runners (it is 18 of a proof's 33 minutes).
- Offline checks catch most model faults in seconds (tear_check caught 11 of 11 known-bad models, L122). A real build is
  for what offline can't show: the real shader, lighting, springs, the ground clamp and the layout on real screens (L004).
