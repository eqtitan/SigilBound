# Build digest

One page per CI build, so the Release Captain and the gate reviewers can read a build in a minute instead of
scrolling 12,000 log lines or downloading the 600 MB smoke artifact.

## What's on the page (order agreed with the Release Captain)
1. **Header:** run id, branch, the **exact head sha built** (the train merges with `--match-head-commit`), build number, task.
   Then CLEAN or LOOK, and which baseline build it was compared with.
2. **One row per gate signal**, 0 shown plainly: exceptions (with the stack hashes that are new against the baseline),
   SBLAYOUT breaks, SBTEAR breaks (SBTEAR and SBTEAR-HERO), frame breaks (SBMOVE, SBBOUNDS, SBCAPE, SBBEAT, SBFRAME,
   SBNIGHTFRAME, SBPOSE), SBOVER perf lines, other BAD/BROKEN lines, tours not done or stalled, smoke-check FAILs and CI errors.
3. **APK size:** the android job's "APK:" line, the Tests~ "apk budget" estimate, their difference (flagged over 1 MB),
   the distance to the 185.0 and 188.5 MB lines, the 190 MB gate and Play's 200 MB, and the change against the baseline.
4. **What changed** since the last build-NNN tag: What's New entries the tag's Changelog.txt didn't have, **compared by
   content, never by date** (entries are re-dated at merge). Then the heroes the clip tour shot (SBCLIPTOUR).
5. **Smoke tour coverage:** shots produced against the baseline build's list, with every missing shot named.
6. **Details:** exceptions by stack hash (NEW marked), break lines with watch items (SBFIT cut text, SBPLATES), tours
   and times, the clip check (SBTEAR-HERO, BAD first), performance (SBBUDGET per shot, the perf tour's phone-check lines,
   the slowest SBPERF steps), CI warnings and errors.

The stack hash uses the same algorithm as the game's `CrashHash` (Core/Telemetry.cs, PR #144), so a hash here matches
the one in testers' feedback reports and play logs (the tests check both give `d4ea7bbd` for the same stack).

## Comparing with the last build
- Each main build whose smoke passed attaches its `build-digest.json` (sha, build, stack hashes, shot list, APK,
  changelog keys, gate counts) to the **unity-preview** release. The next run's `--compare` reads it, so every digest
  (main, stage branches, dispatches) is compared with the last good main build. A build is never compared with itself.
  The first main build after this merges has no baseline yet; it says so.
- Locally: `--baseline FILE` (a build-digest.json, e.g. from an old run's sigilbound-build-digest artifact), or
  `--compare-run <id>` (another run's job logs: hashes and APK, no shot list), and `--since-tag build-848` for What's New.

## Where it runs
- **CI:** the last steps of the `linux-preview` job in `.github/workflows/sigilbound-unity.yml`. The page goes on the
  run's **Summary** tab (no download needed), followed by the day's tester checklist. Both are also in the small
  `sigilbound-build-digest` artifact (`digest.md`, `tester-checklist.md`). The step has `continue-on-error`, so it never
  fails or holds a run. The android job hands over the APK size (`outputs.apk_bytes`).
- **Locally, any past run, no download:**
  `node tools/build-digest/digest.mjs --run 47474305681` reads the run's job logs through `gh` (a few MB). Job logs
  hold everything except exceptions that the smoke check didn't print. For those, unzip the smoke artifact and run
  `node tools/build-digest/digest.mjs <folder>`.
- **The day's TESTER_CHECKLIST block:** `node tools/build-digest/digest.mjs --checklist --build 870` prints the block
  for `docs/sigilbound/qa/TESTER_CHECKLIST.md` (format: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md section 10.2):
  with `--since-tag auto` only the lines new since the last build-NNN tag; every line becomes a "Try it" / "Check it is fixed" / "Does it feel fair" item, plus the standard checks.

Options: `--compare`, `--baseline FILE`, `--compare-run ID`, `--since-tag TAG|auto`, `--json FILE`, `--changelog FILE`, `--apk-bytes N` (env `APK_BYTES`), `--apk-estimate MB` (env `APK_ESTIMATE_MB`, the checks job hands it over), `--task T` (env `TASK`), `--repo owner/name`, `--out FILE`, `--title TEXT`, `--date YYYY-MM-DD`.

## Tests
`node --test tools/build-digest/*.test.mjs`, run by the CI `checks` job next to `tools/release`. Pass the files, not
the folder: the runners' Node 22 reads a folder as a module (L162).

Checked on real runs: 47474305681 (main, build 848) reads CLEAN with 8 SBFIT watch items and APK 182.6 MB.
47433832882 (build 744) reads LOOK with the two SBLAYOUT `numbersOnBars=1 BROKEN` lines behind L163.
