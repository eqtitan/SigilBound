# Performance budgets, APK plan and device checks

Performance and device engineer, 2026-12-05. This page puts numbers on `PERF_QA_STANDARD.md` and says how each one is
gated. The code that holds the limits is `unity/Assets/Sigilbound/Core/PerfBudgets.cs`, and `Tests~/PerfBudgetTests.cs`
tests it. Changing a limit is a budget decision: change the code and this page in the same PR, and say why.

Targets: **60 fps at High on the owner's Galaxy S26+** and **30 fps or better at Low on a Note20-class phone**.

## 1. Baseline (main build 848, run 47474305681, commit 7b8c148f)

Where the numbers come from: the smoke artifact's `shots.log` files (main tour, phone, matrix, perf) and `perf/player.log`.
The APK was read file by file. **The CI runner uses software GL (llvmpipe, about 10 fps)**, so CI frame times only work as
ratios inside one build (L096). Only a phone gives real fps, battery and heat numbers.

### 1a. Scene cost by tier (CI, worst shot per tier)

| Tier (shots) | Triangles | Visible renderers | Skinned | Live particles | Lights | Voices |
|---|---|---|---|---|---|---|
| High (main tour, 23 lines) | 139k (boss) | 136 (story-light-6) | 7 | 498 (titan-1) | 9 (20 at the night tour's pyre) | 17 |
| Medium (matrix tour, 84 lines) | 87k (10-6 mid) | 126 | 7 | 479 (10-6 mid) | 9 | 16 |
| Low (low-tier pass, 1 line) | 51k | 38 | 5 | 64 | 2 | 17 |

Hero triangles are most of the frame: battle-mid at High is 88k hero triangles, 16k scenery and 1k other.
**Draw calls, batches and SetPass were never logged.** Starting with this PR, SBBUDGET carries `draws= batches= setpass=`
(Unity's render counters, which release players have) and `scenery=`. The overlay's draw counts (PerfOverlay) have never
been read off a phone.

**Battlefield surfaces and leaf cards (PR #316, Medium and up):** a ground pixel reads two or three more textures and a prop one
to three. On a software renderer a two-second capture of stage 5-1 costs about 130 CPU seconds against main's 123 (it was 163 while
the PC build forced anisotropic filtering, L540). The cost on a phone is not measured. The 11 textures are estimated at 6.9 MB of APK.
Low keeps the plain paint, so it is the fallback if a phone can't hold its frame rate.

**Sky light and moving water (2026-12-31, Medium and up):** the sky light is three numbers per colour in the ambient probe: no texture, pass, draw or shader
variant. The sea is the same one draw as before with a dearer pixel (three waves per vertex, a few noise reads, no texture reads for the
waves) on a 193 x 15 grid. The cost on a phone is not measured. Low keeps the flat light and the painted sea, so it is the fallback.

**Moving card paintings (Battle and Trials pages only):** each card is one quad drawn into its own texture, 30 times a second at most: six
cards are about 1.3 million pixels on a 2340x1080 screen, with 2 to 6 texture reads and some arithmetic each (Low: 2 reads, lights
only). The textures take about 5 MB while the page is open. The cost on a phone is not measured.

### 1b. Frame time, loading, memory (CI perf tour, High, 960x540; spread = the step 149 behaviour)

| Measure | CI value | What it means |
|---|---|---|
| Frame time | 9.4-9.9 fps average, p95 110 ms | software GL: only useful as a before/after ratio |
| Hitches (frames over 2x median) | battle 1/206 ms, Titan 1/466 ms, back 1/135 ms | every one is an arena build |
| Arena scenery build | 300-424 ms per transition, of which `paint` is 302-369 ms | **the biggest remaining stall** (L095, still open) |
| First HD hero load (main thread) | 13.6 ms (albedo upload); later heroes 0.3-0.7 ms | first-use warm-up |
| Figure set-up | 3.7 ms | fine |
| `UnloadUnusedAssets` | 55-132 ms, one frame each, 17 per run, at quiet moments | fine while it stays at quiet moments |
| Sound start | 194 clips async, 12 ms main thread in all (longest step 2.4 ms) | fixed (was 57 ms) |
| Memory | managed alloc peak 159-162 MB, reserved 273 MB, RSS peak 755-790 MB | PSS not readable on Linux |
| Battery / heat | n/a on CI | phone only |

### 1c. Real phones (the only data we have)

- **S26+, build 299 (2026-12-01), High:** 29.9 fps average, 1% low 19.6, 5 spikes of 67-133 ms (battle start, Titan, back),
  alloc peak 191 MB, **PSS 825 MB** (budget 1.2 GB), no thermal throttling, 279 errors. It ran at 30 because the
  adaptive panel reported 30 Hz. That was fixed in PR #26 (L088, still open until a phone check shows a 60 fps target).
- **No phone check since build 299.** Night lighting, the kept arena, the battle camera, LOD2, KTX2 AO and the hero
  shading all landed after it.
- **Never measured on a low-end phone.** The 30 fps Low target is unproven.

So we do not know yet whether the S26+ holds 60 fps at High. Section 4 is the check that tells us.

## 2. APK size: 188.3 of 220 MB (build 2305)

### 2a. What is in the APK (build 848, 182,581,270 bytes)

| Part | MB | Notes |
|---|---|---|
| Hero meshes `*_HD.glbz` (160) | 66.5 | SBZ1 byte-transposed + gzip |
| Hero albedo KTX2 (160, 1024 ETC1S) | 32.1 | |
| Hero normal KTX2 (146) | 12.2 | |
| LOD1 + LOD2 `.sbl` | 9.3 | |
| AO + mask KTX2 | 3.8 | |
| Other `assets/Models` (landmarks, Titan, anims) | 5.5 | |
| Unity data (scenes, Resources: portraits, skin, scenery bytes, fonts) | 12.9 | deflated in the zip |
| Audio streams (`.resource`) | 7.4 | Vorbis 0.35-0.5, music streamed |
| `libil2cpp.so` (arm64) | 13.1 | 50.9 MB raw; stripping level not set (Unity's default) |
| `libunity.so` + other native libraries | 10.3 | arm64 only (no armv7: good) |
| dex, global managers, managed metadata, res | 7.6 | |

### 2b. Size wins, measured or estimated

| Win | Size | Status |
|---|---|---|
| Rarity triangle bands B1-B4 (#93, #98, #102, #103) | **-19.1 MB** (#89's audit: B1 -0.4, B2 -8.2, B3 -6.5, B4 -4.0) | in flight, owner art gate. **The biggest lever by far.** |
| IL2CPP code generation "Optimize size" + managed stripping Medium | about -1 to -3 MB (estimate) | needs one proof build: stripping can remove types that are only reached by reflection, so the save/JSON tests and the smoke tour must pass on that build |
| A mesh packer of our own (`mesh-codec.mjs`, `Core/MeshCodec.cs`) | **-29.9 MB** (measured on all 161 heroes: GLBs 72.1 -> 46.8 MB, LOD files 9.2 -> 4.6 MB; APK_SIZE.md) | done 2026-12-26, lossless: every GLB opens to the same bytes |
| Lossless meshopt compression on the meshes | **+36 %** (measured on 20 heroes: 11.0 MB vs 8.1 MB shipped) | **rejected**: SBZ1 packing already beats it (L191) |
| 2048 maps | 0 MB in the APK | download only (hero-shading's PR 1). Their ModelPackTests check (no `*_HD2048_*` file ships) is the gate. Not duplicated here. |
| Unused Resources | about 0.35 MB | `Skin/button_blue.png` (201 KB) and `Skin/button_secondary_pressed.png` (145 KB) have no code reference. Check names built from strings before deleting. |
| Audio | #119 -0.29 MB; #122 +1.8 MB | further cuts (mono beds, a lower music quality) change how it sounds: owner's ear first |
| Texture size per rarity (Common normals at 512) | about -4 MB (estimate) | visible change: owner decision, not planned |

**Structural fix (owner decision D8, store build):** the store producer built Play Asset Delivery on
`claude/store-launch-b7554f` (b959e601). It uses Unity's own split application binary (an install-time pack), so
`streamingAssetsPath` keeps working and HeroModels does not change. A custom install-time `.androidpack` was not used,
because Unity 6's `AndroidAssetPacks.GetAssetPackPath` returns no path for install-time packs. The base module comes
out at about 47-53 MB. Gate: the "Store base module size" step in the android-store job fails if the base is over 150 MB
or no asset pack is over 50 MB. The first store AAB and a phone install prove it (they need the owner's upload-key
secrets). The tester APK stays one file, and our 220 MB wall and the plan below still apply to it.

### 2c. The plan per art stage (release order; gated by `PerfBudgets.ApkPlan`)

**Out of date since the owner raised the ceiling (2026-12-05): the limit is 220 MB, with a warning over 210 MB (APK_SIZE.md, the android
job, the build digest).** This is the plan as it was written for the old 190 MB wall; its 185 and 188.5 MB lines no longer stop anything.

The wall is 190 MB and the plan keeps 1.5 MB of safety, so no stage may push the estimate above **188.5 MB**.

| # | Stage | Change (MB) | Running total | Headroom left |
|---|---|---|---|---|
| 0 | main build 848 (measured) | | 182.6 | 5.9 |
| 1 | scene audio #122 + combat sfx #119 | +1.5 (cap +1.8) | 184.1 | 4.4 |
| 2 | rarity bands B1 + B2 | -8.6 | 175.5 | 13.0 |
| 3 | AAA audio: voices, ult stings, UI set, fanfare, music layers, Titan phases (audio director, AUDIO_PLAN.md 8) | +4.0 (allowance; estimate 3.3-4.5, music layers cut first) | 179.5 | 9.0 |
| 4 | fine hair fade data (#130 + batches) | +2.5 (cap: 60 KB a hero, 2.5 MB in all, tested) | 182.0 | 6.5 |
| 5 | biome floors / arena life (#118 + creatures) | +1.0 (cap) | 183.0 | 5.5 |
| 6 | rarity bands B3 + B4 | -10.5 | 172.5 | 16.0 |
| 7 | remodel waves (13 heroes, at most +0.15 MB each) | +2.0 | 174.5 | 14.0 |
| 8 | 2048 maps (download) | 0 | 174.5 | 14.0 |
| 9 | IL2CPP size settings (proof build) | -1.5 | 173.0 | 15.5 |

**The order matters.** If every growth stage landed before any saving, the APK would reach **193.6 MB**: over the wall.
The audio allowance (stage 3, agreed with the audio director 2026-12-05) is only safe after bands B1 + B2. Rules for the release train:
- Stage 1 (#122, #119) fits today. Stage 3's audio waits for bands B1 + B2; before them, at most what keeps the estimate at
  or under 185.0 MB (about 0.9 MB after stage 1). **Nothing else that grows the APK merges before bands B1 + B2**, unless that PR's own
  `apk budget` line (Tests~, after prepare-models) stays at or under 185.0 MB.
- Every art PR quotes its `apk budget` estimate before and after. Since L194 the estimate counts audio from each clip's
  length at its import quality (Core/AudioSize, calibrated on build 848), so audio PRs move it too. The real APK size is in the android job's `APK:` line,
  and the estimate is recalibrated from it after any engine, plugin or format change (L080).
- Over 188.5 MB on any stage: stop and choose. Land the next savings stage first, or move the asset to download.

## 3. Budgets and gates for the work landing soon

### 3a. Per-tier scene budget (every SBBUDGET line, every tour)

| Tier | Triangles | Scenery triangles | Renderers | Skinned | Particles | Lights | Voices | Draws | SetPass |
|---|---|---|---|---|---|---|---|---|---|
| Low | 120k | 30k | 90 | 16 | 500 | 4 | 24 | 190 | 150 (target 60) |
| Medium | 200k | 45k | 160 | 20 | 900 | 10 | 24 | 260 | 200 (target 90) |
| High | 300k | 60k | 200 | 24 | 1500 | 22 | 32 | 310 | 200 (target 120) |
| Ultra | 400k | 80k | 260 | 28 | 2000 | 22 | 32 | 400 | 240 (target 150) |

**Draws and SetPass are holding lines, not targets.** The first build that logged the render counters (run 47498475808)
measured, for the worst shot per tier: draws 254 / 214 / 158 and SetPass 153 / 165 / 126 (High / Medium / Low). My first
SetPass lines (120 / 90 / 60) were guesses made before any build had the counters, and they failed that build on today's
main content (L207). The lines are now the measured worst plus about 20 %: they stop growth without blocking main. Lower
them as the batching work in 3d lands, and re-set them from the S26+ phone check when there is one.

Today's worst shots use 46-57 % of their tier's triangles. Particles match the effects pool's own caps (SkillFx). Lights
at High allow the shipped night lighting (pyre 20). A draws value of `n/a` (a player without render counters) is
skipped, not failed.

**Gate:** `ShotsMode.LogBudget` passes every SBBUDGET line to `PerfBudgets.Check`, which logs `SBOVER <shot> <field>=<v>
over <limit> (<tier>)` for each limit broken. `tools/unity-smoke-check.sh` fails the build on any SBOVER in any
`shots.log` under the tour (main, phone, matrix, perf, night). It also fails when the main tour's `SBBUDGETS checked=N
over=M` summary is missing, so the gate cannot quietly disappear.

### 3b. Frame cost of each feature (CI ratio, measured before and after in the same build)

A feature's proof tour logs one line per case and tier:

`SBFRAMECOST <feature> <case> tier=<Low|Medium|High|Ultra> before=<median ms> after=<median ms>`

Build the line with `PerfBudgets.FrameCostLine`. The same SBOVER gate applies. A feature with no budget row fails until it
is given one.

| Feature | Low | Medium | High | Ultra | Today |
|---|---|---|---|---|---|
| `night-lights` (step 151 C + edge glow) | x1.05 | x1.20 | x1.20 | x1.25 | +14 % High, +17 % Medium, +3 % Low: passes, with about 3 % to spare. The night tour now logs it. |
| `battle-lighting` (#111: key light x1.65, shadow distance, flare props) | x1.05 | x1.10 | x1.10 | x1.12 | over: night tour of build 1893 (CI software GL) x1.15-1.25 Low, x1.14-1.18 High, with equal renderers, draws and lights on Low; the tour now splits the light into halves (SBLIGHTPART) to find the cost (L374) |
| `arena-life` (plants, creatures) | x1.03 | x1.08 | x1.10 | x1.12 | not built yet |
| `dof` (hero-page close-up) | x1.02 (off) | x1.02 (off) | x1.15 | x1.25 | not built yet |
| `hair-fade` (#129, hero close-up) | x1.03 | x1.05 | x1.05 | x1.05 | to be logged by #129's proof build |
| `arena-floor` (review A2: sharp arena floor + one clutter mesh, Core/ArenaFloor) | x1.03 | x1.05 | x1.06 | x1.06 | the night tour logs it (I-2 noon, High and Low, `Scenery.FloorOff` as before). Cost: +1 draw Low (floor, 256 px, no clutter), +2 above (floor 512 px + clutter on the props' ramp, which may batch with the props); at most 4.6k triangles; 1.40 MB texture (0.35 MB Low), CPU copy freed, no APK growth |

**Low renderers (90).** Static batching merges meshes but every batched prop still counts as a renderer in SBBUDGET, and
light-deep-low (8-3) logged 111, then 124 after PR #249: about 63 of them scenery. Low now folds scatter, tufts, the approach,
the mid-ground, the skyline and the boss banners into one renderer per group (`SceneGen.MergeGroup`, `Scenery.MergeLow`,
after NightLights has read its sources). `SceneGen.SceneryRenderers` counts each stop's scenery renderers and SceneGenTests
holds every Low stop (Hard included) to `PerfBudgets.LowSceneryRenderers` = 30 (worst 29; 8-3 now 18). L429.

### 3c. Risk by risk

**Arena-life plants and creatures** (pending on #118's lane)
- Caps per tier, from the SBLIFE line `SBLIFE <shot> tier=.. creatures=N plants=N animated=N kinds=N plantDraws=N`:
  animated creatures 0 / 2 / 4 / 6, plants in view 32 / 96 / 192 / 256, wind-animated plants 0 / 48 / 96 / 128 (Low, Medium,
  High, Ultra). Plants are instanced or static-batched (`plantDraws <= kinds`, gated). Scenery triangles stay within 3a.
- How: GPU instancing on plant materials (or the arena's runtime static batch), wind in the vertex shader only (no
  MonoBehaviour per plant), creatures at 1 skinned renderer and up to 1.5k triangles each with `cullingMode =
  CullCompletely`, nothing animated at Low. Plants are part of `Scenery.Build`, which is already the biggest stall
  (300-424 ms on CI). So no added build time: build plants into the kept arena, or spread them over frames (SBPERF arena
  `pieces` must not grow by more than 20 ms on CI).
- Gate: SBLIFE caps + 3a + `arena-life` ratio.

**Depth of field on the hero-page close-up** (hero-shading lane, #107 follow-up)
- Hero page only, never in a battle. Off on Medium and Low. URP Gaussian at half resolution on High. Bokeh only on Ultra.
  Budget x1.15 on High.
- Gate: any client file that uses `DepthOfField` must call `PerfBudgets.DofAllowed` (PerfBudgetTests), plus the `dof` ratio.

**Fine hair fade shader** (#129, data in #130 and the hair batches)
- Same pass, no blending, no new keywords, one shared 256 px tile sample on hair pixels only. Data: COLOR_0 unorm8 (as
  `hair_fade_uv.mjs` writes it), at most 60 KB shipped per hero and 2.5 MB for the roster (gated on the prepared models).
  Frame budget x1.05.
- Found while checking: `SigilCharacterPainted` runs `clip()` on every hero pixel even when `_Cutoff` is 0. That turns off
  early depth rejection for all heroes on phone GPUs. A `shader_feature_local _ALPHATEST_ON`, set only where `_Cutoff > 0`
  or the hair fade is on, would give it back without changing a pixel. Proposed to the hero-shading lane (they own the
  shaders), to be proven with a before/after `SBFRAMECOST` line.

**Battle lighting** (#111, night lighting)
- Lights per tier as in 3a (Low 4, Medium 10, High 22). Up to 4 additional lights per object on High (URP's per-object
  limit, no Forward+). Ratios as in 3b.
- If the S26+ misses 60 fps at night: first set `NightLights` CBudget High from 12 to 6 lights, then shadow cascades
  from 2 to 1 on High. Neither changes the day look.

### 3d. Still open (not gated by this PR)

- The arena scenery build (paint 300-370 ms on CI) is one frame per battle start and Titan arrival (L095). On the S26+
  that was the 100-133 ms spikes. The fix is to paint on a worker thread or spread it over frames. It is the top runtime
  risk for "no frame over 50 ms".
- **SetPass calls are 60-80 % of the draw calls** (153 of 254 at High, 126 of 158 at Low), so almost nothing batches.
  Low pays nearly as many as High. Follow-up, in order of expected gain: (1) find what breaks the SRP batcher on the
  hero materials (each hero clones `HeroPainted` and sets textures on the material; per-renderer property blocks disable
  the batcher) and on the scenery paint materials; (2) count what the IMGUI HUD adds per battle shot (the phone UI shots
  are the worst Medium ones) and atlas the HUD skin; (3) one shared material per plant or prop kind. Each step is proven
  with the SBBUDGET `setpass=` of the same shots before and after, then the holding line comes down.
- Memory growth over 20 minutes (leak check) and PSS by tier: phone only.

## 4. Phone checks for the owner (S26+)

Use the newest tester build after this PR merges, so the report carries draw counts. Charge to 50 % or more, let the
phone cool down, close other apps. **Settings > Run phone check** takes 60 seconds; paste each report.

1. **High, 60 fps:** Settings > Graphics quality **High**, frame rate **60**. Run the phone check. Pass: "target 60 fps",
   60 fps average (59 or more), 1% low 48 or more, no spike over 50 ms. Note the `memory:` line (PSS under 1.2 GB).
2. **High at night, fire stage:** set the phone's clock or Settings > Sky so it is night, start stage **10-6 The Last
   Pyre**, and play the fight on Auto with the performance overlay on. Note the lowest fps you see and the `draws` figure.
   Pass: 58 fps or more.
3. **Low:** Graphics quality **Low**, run the phone check. Pass: 30 fps (29 or more), 1% low 24 or more.
4. **20 minutes of play at High:** campaign fights, 5 minutes of Auto Climb, a Titan fight, and the hero viewer. Note the
   battery % at the start and the end, and whether the game said "Phone is warm". Then run the phone check again
   while the phone is warm. Pass: under 7 % battery for the 20 minutes, no thermal throttle, the warm check still at 55
   fps or more.
5. **High, 120 Hz:** frame rate **high**. Run the phone check. This one is information only: it shows how much headroom
   is left.

Send all five reports. The spike lines name their cause: an `[arena ...]` tag points at the scenery build (3d).

## 5. Gates in one place

| Gate | Where | Fails when |
|---|---|---|
| Scene budget per tier | ShotsMode + PerfBudgets, smoke check | any SBOVER (SBBUDGET over 3a) |
| Feature frame cost | proof tours' SBFRAMECOST lines | over the 3b ratio, or a feature with no budget row |
| Arena life caps | SBLIFE lines | over the caps or more plant draws than kinds |
| Gate still alive | smoke check | the main tour has no SBBUDGETS line |
| Depth of field policy | PerfBudgetTests | DepthOfField code without `PerfBudgets.DofAllowed` |
| Hair fade data | PerfBudgetTests (prepared models) | COLOR_0 not unorm8, over 60 KB a hero or 2.5 MB in all |
| APK plan | PerfBudgetTests | a running total in plan order over 188.5 MB |
| APK wall | ModelPackTests `apk budget`, android job `APK:` | over 220 MB (warning over 210 MB) |
| Store base module | android-store job, step "Store base module size" (store producer's branch) | base over 150 MB, or no asset pack over 50 MB |
