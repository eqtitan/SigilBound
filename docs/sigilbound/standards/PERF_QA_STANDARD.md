# Performance, QA and release standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01. Targets are per device tier; they are measured by the in-game phone check (Settings > Run phone
check, `docs/sigilbound/qa/PHONE_CHECK.md`), the smoke tour's SBPERF/SBBUDGET lines and the CI gates. **[gate]** marks a rule
that blocks a merge or a release.

## 1. Device tiers

| Tier | Reference phone | Quality | Frame target |
|---|---|---|---|
| High | Galaxy S26+ (owner) | High | 60 fps (90/120 with the "high" setting) |
| Mid | a 2023 mid-range phone | Medium | 60 fps |
| Low | Galaxy Note20-class | Low | 30 fps |

## 2. Frame time

- Average at the target, **1% low at 80% of the target or better**, and no frame over 50 ms during a battle, the Titan fight or a
  screen change (load work goes to transitions, spread over frames). **[gate on the phone check before a store release]**
- Battle budgets: draw calls, triangles, skinned meshes, live particles, lights and sounds within the SBBUDGET limits per tier;
  night lights within the step 151 budget. The limits per tier, the feature frame-cost ratios and the APK plan are in
  `PERF_BUDGETS.md` (code: `Core/PerfBudgets.cs`); any SBOVER line fails the smoke gate. **[gate]**

## 3. Memory, size, loading, heat and battery

- Memory: PSS under 1.2 GB on High, 0.9 GB on Mid, 0.7 GB on Low; no growth over a 20-minute session (leak check).
- APK under 190 MB (CI gate; Play's base limit is 200 MB), warning above 180 MB. **[gate]**
- Cold start to the home screen under 8 s on High; a battle starts under 2 s after Fight.
- Heat: 20 minutes of play at High on the S26+ without thermal throttling; battery under 10% per 30 minutes.

## 4. Stability

- Tester builds: 0 exceptions in the smoke tour and phone tours, no SBSTALL, no SBBOUNDS BAD. **[gate]**
- Crash-free sessions at 99.5% or better once crash reporting exists; the phone check lists every error message (L089).
- Saves: never lost or corrupted; every save format change has a migration test from a real-build save fixture. **[gate]**

## 5. Tests and checks

- Every merge: `prepare-models`, then the full Tests~ suite ("All checks passed."), CompileCheck (Editor and SB_STORE) with 0 errors,
  and the secrets scan. **[gate]**
- Every visual change: one real build with the smoke tour, including the phone passes at the display matrix (L004). **[gate]**
- Every balance change: `-- campaign 200` for the stages it touches, `-- roles`, `-- titandmg` (L006, L020, L090). **[gate]** CI job `sims`
  runs all three (every stage) on any change to a `+` path of `unity/Tests~/fixtures/balance-paths.txt` and fails outside the
  SimGate bands (`unity/Tests~/SimGate.cs`; L168).
- New code paths get tests; the in-house tester's GO / NO-GO runs on every build that goes to testers.

## 6. Release

- A release ships only with: the in-house gate at GO or GO WITH NOTES, What's New that tells the truth (L010), the version and
  build numbers bumped, the APK and Windows zip from the same main run (step 128), and the phone check at or above its tier's targets.
- Store releases add the READINESS.md checklist (including item 18, the Titan tiers without the puzzle).
