# Sigilbound tech-health review: performance and CI fragility (main 3e4a408, 2026-11-30)

Reviewer: performance-analyst (review only; no repo edits, no dispatches, no prepare-models, no dotnet run).
Sources: `.github/workflows/sigilbound-unity.yml`, `gh run list/view` (runs 242-278), job logs of run 46481287559
(276) and 46492975130 (278, in progress at review time), `gh cache list`, `gh release view`, the smoke artifact
Player.log/shots.log of 46481287559, `unity/Assets/Sigilbound/Client/HeroModels.cs`, `ShotsMode.cs`, `docs/sigilbound/APK_SIZE.md`.
Lead's facts: full suite "All checks passed." in 89 s; CompileCheck Editor and SB_STORE Client 0 warnings, 0 errors;
the ApkSize test still reports "textures 39.6 MB for 159 heroes" (JPEG/PNG sources) while prepare-models reports 41.9 MB KTX2.

Not covered (stopped early at the coordinator's request): a line-by-line audit of IMGUI OnGUI allocations, spring-bone
cost on device and draw-call counts. Those need a profile from a real phone, not more reading. See "Not measured" at the end.

---

## CRITICAL

### C1. The real APK is 183.2 MB: 6.8 MB under the 190 MB gate, and the pre-build estimate is about 7 MB too low
- Evidence:
  - Run 278 (main 3e4a408) android job: `APK: 183248085 bytes (183 MB), budget 190 MB`.
  - Run 271 (d5b7f89, before KTX2/LOD1): `APK: 172753287 bytes (172 MB)`. So the KTX2 + LOD1 merge added **+10.5 MB**.
  - APK_SIZE.md (step 121) estimates **175.8 MB** after the change. The real figure is 183.2 MB, so the estimate is **7.4 MB low**.
    It was low before too: 165.9 estimated against 172.7 real (+6.8 MB).
  - The ApkSize test (`Tests~/ModelPackTests.cs`) still reports "textures 39.6 MB for 159 heroes", which is the size of the
    JPEG/PNG sources. Those do not ship. The KTX2 files that do ship are 41.9 MB, so the test is short by 2.3 MB. The rest of
    the gap is most likely the fixed "+48 MB for everything else": the real overhead is about 55 MB now, and the KTX for Unity
    native plugin's per-ABI libraries are a plausible new part of it (not proven).
  - The `checks` gate therefore passes until the real APK is about 197 MB, which is over Play's 200 MB base limit once the
    margin is counted. The real 190 MB gate fires only after a 15-minute Android build, on main.
- Impact: two or three more heroes (about 0.45 MB of GLB plus about 0.27 MB of KTX2 plus about 0.06 MB of LOD1 each,
  about 0.8 MB per hero) or one new texture set will cross 190 MB. The first sign will be a failed main build with no APK
  published (testers stay on the old build, as in L024).
- Proposed fix (owner: build-pipeline / tests):
  1. ModelPackTests counts the prepared `StreamingAssets/Models` bytes as they ship (`*.ktx2`, not the `heroes_hd` sources),
     and recalibrates the overhead constant from the last real APK: 183,248,085 minus the prepared total of the same commit.
     Better still, the android job writes `apk_size_actual - streamingassets_total` to a file the test reads (or the PR comments).
  2. Add a warning band: `::warning::` over 180 MB, error over 190 MB, in both the test and the android job.
  3. Update APK_SIZE.md with the measured 183.2 MB and the corrected estimate.
  4. The owner decision D8 (Play Asset Delivery for the store AAB) has become urgent rather than "later". Escalate to technical-director.

### C2. A main push published no APK again today (L024 repeated), and unity-latest now mixes builds 271 and 275
- Evidence:
  - Run 275 (main 496c9c5, PR #16 merge): android `cancelled` 18:10:02-18:14:33, annotation
    "Canceling since a higher priority waiting request for sigilbound-unity-release exists". The waiting request was the
    workflow_dispatch run 276 on perf/textures-lod, whose `checks` job finished at 18:14:32. publish-android was skipped.
  - linux-preview and windows of run 275 still ran. Windows publishes when the smoke passed, and it did.
  - `gh release view unity-latest` now holds `Sigilbound-Unity.apk` from **build 271** (d5b7f89) next to
    `Sigilbound-Windows.zip` / `Sigilbound-Windows-0.21.1-build275.zip` from **build 275** (496c9c5). The title and notes say build 271.
  - The same pattern in run 264 (main c8fa135): linux-preview cancelled, so nothing was published for that commit.
  - Branch dispatches cancelled today: 260, 261, 266, 269. That is 6 of the 21 Unity runs on 2026-11-30 with a cancelled build job.
- Cause: each Unity build job has its **own** concurrency group: `sigilbound-unity-release` (android, line 172; also
  android-store, line 578), `sigilbound-unity-preview-release` (linux-preview, line 305) and `sigilbound-unity-windows-release`
  (windows, line 483). Each group keeps only the newest pending job (L005). The pipeline of a run is therefore cancelled job
  by job, not whole, and a branch dispatch can bump main's pending android job.
- Impact: tester builds silently skip main commits, the tester release mixes platforms from different commits, and the
  release title is wrong for Windows.
- Proposed fix (owner: devops):
  1. Main should never lose to a branch. Put branch dispatches in a separate, lower-priority group, or have a dispatch's
     first job exit when a main run is in progress. Simplest: one workflow-level group per ref,
     `concurrency: {group: sigilbound-unity-${{ github.ref }}, cancel-in-progress: false}`, plus a "seat" group only on the
     editor steps. GitHub has no job priority, so the "main first" rule has to be enforced in the workflow.
  2. The windows publish step should also require `needs.publish-android.result == 'success'` on main, or write its own build
     number into the release notes, so unity-latest never mixes builds without saying so.
  3. Add a step at the end of a main run that fails loudly (`::error::`) when `publish-android` did not run, so "green with
     no APK" becomes red (L024's prevention is a human check today).

---

## HIGH

### H1. The Actions cache is over its 10 GB limit: 12.6 GB in 21 entries, and every run adds about 4 GB
- Evidence: `gh api .../actions/cache/usage`: `active_caches_size_in_bytes 12621107490`. Each Unity run saves a new Library cache
  per platform, because the key includes `hashFiles('unity/Assets/**')` (lines 205, 333, 516), which changes on every commit
  (and includes the freshly prepared StreamingAssets): android **2516 MB**, linux 844-884 MB, windows 742-783 MB, about
  4.1 GB per run, saved per branch. Two runs fill the limit. The "Post Run actions/cache" step takes 35-40 s on android.
- Impact: least-recently-used eviction removes useful caches. Run 276 android: `Cache not found for input keys:
  unity-library-android-8e50...`, so the build step took **945 s** (cold, partly because the manifest hash changed with the
  new KTX package). A warm android build is about 6.5 min (run 268: 16:45:59 to 16:52:33). The 41 MB `hero-ktx-*` cache is
  also at risk. Without it, prepare-models re-encodes all 414 maps, about 3.5 min per job (the first main run, 278, already
  spent 255 s in `checks`).
- Proposed fix (owner: devops):
  1. Use a Library key without `hashFiles('unity/Assets/**')` (manifest + ProjectVersion + `github.run_id` or week), save only
     on main (`actions/cache/restore` on branches, `actions/cache/save` only when `github.ref == 'refs/heads/main'`), and never
     include StreamingAssets.
  2. Delete stale branch caches after a merge (a `gh cache delete` step or a scheduled cleanup).
  3. Optionally exclude `Library/Bee`, `Library/Il2cppBuildCache` or similar large folders if they don't help warm builds.
     This needs measuring: compare one warm and one trimmed build.

### H2. The workflow claims "one license seat, never two builds at once", but builds of different runs overlap
- Evidence (job start/end, successful jobs only, so these are real run times):
  - Run 276 android 18:18:46-18:38:35 overlaps run 275 linux-preview 18:14:37-18:32:40 and run 274 linux-preview from 18:32:43.
  - At 17:06:32-17:07:29: run 268 linux-preview (16:56:47-17:21:59), run 271 android (17:06:32-) and run 266 windows
    (17:01:58-17:07:29) were all running. Up to three Unity jobs at once (the editor may have finished in linux-preview by then;
    the smoke tour does not hold a seat).
  - The `needs:` chain only orders jobs inside one run. The three separate groups (C2) let runs overlap.
- Impact: nothing has failed yet, because Personal activation evidently allows at least 2. A third concurrent activation, or
  a Unity policy change, would fail builds with a licensing error that looks like a flake. The comments in the workflow
  (lines 9-10, 297, 475) are wrong and will mislead the next person who reads them.
- Proposed fix: decide the intended model (strict one seat, or a pipeline of up to 2 seats). If one seat, use one shared group
  for all editor jobs (accepting L005 queueing). If two, document it and keep it to 2. Correct the comments either way.

### H3. The smoke tour now takes 10-13.5 min against a 25 min limit, and the "about 5 minutes" note is stale
- Evidence: "Smoke tour took": 567 s / 91 shots (run 248), 597 s / 103 (257), 809 s / 108 (268), 728 s / 108 (271),
  587 s (276). `LIMIT=1500` (line 382); the comment on line 373 says "about 5 minutes". The artifact of run 276 holds
  1300 files (clip-* frames included). linux-preview is now 16-25 min of the 40-min push-to-APK path.
- Impact: at the current rate of tour growth (each new hero, cape and clip check adds frames), the tour reaches the
  limit within weeks and the failure reads as a hang. `unity-run-watched.sh` stops early only for `SBSTALL frames`.
  `SBSTALL tour` (frames run, the tour stuck) still waits out the full 1500 s.
- Proposed fix (owner: devops + QA): log per-section durations in shots.log (gallery, clips, capes, titan, budget) and
  fail on a section-time budget, not only on the global timeout. Let the watcher also stop on `SBSTALL tour`. Fix the comment.
  Consider moving the per-clip frames (`clip-*`) to the dispatch-only `scenes`-style flag on main pushes.

### H4. SBBUDGET says `tier=Ultra`, but the heroes in those shots load the Low/Medium LOD1 path
- Evidence:
  - `ShotsMode.cs:1002` logs `tier={QualitySettings.names[QualitySettings.GetQualityLevel()]}`, which is Unity's quality level.
  - `HeroModels.cs:680-688` picks the mesh from the game's own `Quality.I.Tier`: `|l1` when `Tier <= 1`, `|lo` when `Tier == 0`.
  - Player.log (run 276) loads non-Hollow heroes as `ysolde|l1|lo`, `pell|l1|lo`, `tamsin|l1|lo`... (Tier 0 = Low: LOD1 and
    no normal map).
  - shots.log `SBBUDGET battle-mid tier=Ultra ... tris=76493`, with `hero:Face_LOD1 x4=43445`, about 10.9k triangles each.
    That is the LOD1 count ("LOD1 10500 of 25000 triangles"), not the 25k full mesh.
- Impact: the triangle and draw budgets the team reads from the smoke tour (76-104k triangles per battle shot) are **Low-tier
  numbers labelled Ultra**. A real Ultra/High battle draws about 2.3x the hero triangles (about 140-200k). Any budget
  decision made from these lines is under-sized. It also means the smoke tour's battle frames never exercise the full-mesh
  plus normal-map path that High/Ultra players see (only the gallery does, per L073).
- Proposed fix (owner: whoever owns ShotsMode/Quality): SBBUDGET logs both (`unityTier=` and `gameTier=` from `Quality.I`),
  and the tour runs at least one battle shot at game tier High so the full-mesh path gets a budget line. Re-baseline the
  budgets from that line.

---

## MEDIUM

### M1. Main-thread model loading: hitches above one frame are still in the log (L032 area)
- Evidence (Player.log, run 276, llvmpipe, so slower than a phone GPU but similar on CPU):
  - `SBPERF hd ysolde|l1: main thread albedo 9.4 ms ... lod 6.4; longest frame step 9.4 ms of 16.0 ms`. The first hero load
    costs 16 ms of main thread (one full 60 fps frame); later ones cost 0.3-4 ms (gorrum lod 3.4, tamsin lod 2.4, bram albedo 2.3).
  - `SBPERF sound: 200 effect clips loaded over 65 frames, 66 ms main thread in all (longest frame 57.3 ms)`: one 57 ms
    frame (more than 3 dropped frames at 60 fps).
  - `SBPERF fx textures: ... main thread 54.2 ms over 21 frames (longest 7.9 ms)`.
  - The SBPERF hd line times textures and LOD only. The glTFast instantiate and skin setup on the main thread are not in any
    timing line, so the biggest per-hero cost is not measured.
- Proposed fix: (a) find the 57 ms sound frame (probably one large clip decode, or `AudioClip.Create` of a long clip) and
  split or stream it (owner: audio/engine programmer); (b) add the glTFast instantiate time and skin/Humanoid avatar build
  time to `SBPERF hd`; (c) warm the first-load path (shader variant warm-up / KTX transcoder init) during the splash, since
  the first hero always costs about 10x the others.

### M2. `Resources.UnloadUnusedAssets` runs about 28 times in the tour at 17-25 ms each
- Evidence: Player.log has 28 "Unloading N unused Assets" blocks, `Total: 17.2-25.4 ms (MarkObjects 15.7-24.9 ms)`.
  Called from `HeroModels.cs:703` (throttled to once per 3 s). MarkObjects grows with loaded objects (2848 to 5289 in the log).
- Impact: each call is a 1-2 frame hitch on device, probably more on a phone (CPU-bound mark phase). If it fires while a
  battle is starting or in a cinematic, it shows as a stutter.
- Proposed fix (owner: engine programmer): call it only at screen transitions or after N cache evictions, never while a
  battle runs. Log `SBPERF unload <ms> objects=<n>` so it shows up in the budget lines.

### M3. `continue-on-error` steps report `success`, so drift is invisible in run status
- Evidence: "Fetch the real Unity 6 assemblies", "Do the parity fixtures still match the web game?" and "Does the hero art
  ... still match" all use `continue-on-error: true` (lines 99, 122, 133). The Jobs API shows `conclusion: success` for them
  whatever the outcome. Only a `::warning::` annotation would show, and the run list shows green. When Docker Hub
  rate-limits, the real-Unity compile check (line 101) is silently skipped.
- Proposed fix: write the outcome of each of these steps to `$GITHUB_STEP_SUMMARY` as a table (ran / skipped / drifted),
  and fail the `checks` job on main if the real-assembly compile was skipped N runs in a row.

### M4. Missing job timeouts and other workflow loose ends
- `checks` and `secrets` have no `timeout-minutes`, so the default is 360 min. A hung `npm ci` or prepare-models (WASM
  encoder) would hold the queue for 6 h while every build job waits on `needs: checks`. Suggest 30 min.
- `checks` runs `dotnet run --project unity/Tests~` (Debug), while the documented gate is `-c Release` (L001, L041). This is
  safe today only because the csproj forces Optimize=true. Run `-c Release` to match the gate.
- `sigilbound-unity-android` and `sigilbound-unity-windows` artifacts have no `retention-days` (default 90). That is about
  175 MB per platform per run, about 21 runs a day, so roughly 7 GB of artifact storage a day. Suggest 7-14 days (unity-latest
  keeps the published ones).
- prepare-models runs 4 times per run (checks, android, linux-preview, windows): about 30-40 s each on a warm KTX cache,
  4-5 min on a cold one. Upload the prepared `StreamingAssets/Models` (about 127 MB) once from `checks` as an artifact, and
  have the build jobs download it. This also guarantees that all three builds ship the exact bytes the APK-budget test measured.
- Node 20 deprecation annotations on every job (actions/cache, actions/checkout pinned at v4.x): bump the pins before the
  forced switch breaks them.

### M5. publish-android deletes the versioned APK before uploading the new one
- `sigilbound-unity.yml:464-467` deletes every `Sigilbound-Unity-*` asset, then uploads with retries. If all 5 retries fail
  (GitHub API 500s are noted in the file), the release has no versioned APK until the next main build. Upload first under
  the new name, then delete the old names.

---

## LOW

- L1. `free-disk-space` costs 94-196 s per build job (3 jobs, about 5-7 min per run). `docker-images: false, large-packages: false`
  is already the cheap setting. Measure whether linux-preview and windows still need it at all (the android image is the big one).
- L2. Android `Build the APK` retry sleeps a fixed 180 s on Maven 429. That is fine, but it holds the seat the whole time.
- L3. Linux preview reports ETC2_RGB / ASTC_4x4 hero maps (llvmpipe supports them). Desktop GPUs without native ETC2/ASTC
  decompress them in the driver. The Windows build's BC1/BC7 path is not exercised by any smoke tour. Note only.
- L4. GPU memory per hero is now 1.00-1.38 MB of maps (SBPERF), down from about 10 MB. Textures are no longer a memory
  risk. Mesh and skin buffers are now the main per-hero memory cost and are not logged anywhere.

---

## Not measured (needs a capture, not reading)
- Frame time on a real phone in battle at High/Ultra (CPU: animation + SpringBones + IMGUI; GPU: fill rate with URP post).
  The smoke tour cannot measure it: llvmpipe, 12 fps warm-up ("capes kaija: ... warm-up 12.1 fps"), and the tier problem in H4.
  Proposal: run `PhoneCheckRun` / `PerfOverlay` on the owner's reference phone, one battle at each tier, and log
  `SBPERF frame p50/p95/p99` plus `GC.CollectionCount` and `Profiler.GetMonoUsedSizeLong` per minute.
- IMGUI allocation per frame: OnGUI exists in App, Arena, PerfOverlay and Updater, and Ui/Screens/PerfOverlay contain 26
  interpolation/ToString/new GUIContent sites. Whether they run every frame was not audited. Measure with
  `GC.GetAllocatedBytesForCurrentThread()` around OnGUI for one battle minute before refactoring.
- SpringBones cost on device. PhysicsTests gates it in reference units (L041). No on-device number exists.

## Surprises worth brain lessons (proposed, not written)
1. **SBBUDGET's tier label is Unity's quality level, not the game's tier** (H4): budget lines said Ultra while every hero
   loaded the Low LOD1 path. Systems: ci, qa, hero-models. Prevention: a budget line names the source of every setting it reports.
2. **The APK estimate was about 7 MB low twice in a row** (C1), and the ApkSize test still counts the JPEG/PNG sources after
   KTX2. Systems: build-pipeline, tests. Prevention: recalibrate the estimate from the real APK after each format change.
3. **Per-job concurrency groups cancel a main run job by job** (C2): a branch dispatch bumped main's android job, and the
   Windows zip from that run still published, so unity-latest mixes builds 271 and 275. Extends L005/L024.
4. **The Actions cache is over 10 GB because every commit saves a new 2.5 GB Android Library** (H1): eviction made a build
   cold (945 s against about 390 s warm).
5. **`continue-on-error` steps show "success" in the Jobs API** (M3): a review that reads step conclusions cannot see drift.
