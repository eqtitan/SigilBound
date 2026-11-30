# Whole-game review: Sigilbound on main 3e4a408 (2026-11-30)

Review only. No fixes were made and nothing was merged. The owner picks which fixes start.

- **Code reviewed:** main 3e4a408 (PRs #7, #8, #12, #15, #16 and #17 merged today).
- **Real-build evidence:**
  - Smoke artifact of run 46481287559 (perf/textures-lod, the same content as main): 1,300 frames, shots.log and Player.log.
  - Main run 46492975130 (build 278) finished green after the review started. It published APK and Windows build 278.
    The APK is **183,248,085 bytes**.
- **Specialist reports, with full evidence:** in [2026-11-30-whole-game/](2026-11-30-whole-game/).
  - [character-td.md](2026-11-30-whole-game/character-td.md): rigs, skinning, LOD1, textures. Every pilot, clip-check,
    cape, Titan and gallery frame was looked at.
  - [art-ui.md](2026-11-30-whole-game/art-ui.md): screens, layout B, sky, phone readability.
  - [mechanics.md](2026-11-30-whole-game/mechanics.md): combat engine against MECHANICS.md and PLAN.md.
  - [content-qa.md](2026-11-30-whole-game/content-qa.md): content gaps, logs, credits, tests, docs.
  - [perf-ci.md](2026-11-30-whole-game/perf-ci.md): APK size, CI fragility, runtime hitches.
  - [pmo.md](2026-11-30-whole-game/pmo.md): PLAN, ROADMAP, CHANGELOG, brain hygiene, owner decisions.
  - `probe-*.txt`: the balance probe outputs quoted below.
- **Where paths point:** screenshot names refer to files in the smoke artifact (`gh run download 46481287559 -n
  sigilbound-unity-smoke`). `<scratchpad>` paths in the specialist files are local crops that were not committed.
- **Checked by the lead:** the lead checked these personally, so they are not taken on a specialist's word:
  - the tests and probes
  - Aveline frames 1170 and 1208
  - the Low tier in Player.log (396 `|l1|lo` loads)
  - the Enrage pill in 68-combat-ui
  - the Titan immunity code at `Battle.cs:657-670`
  - the changelog order at `Changelog.txt:6-42`
  - the build 278 APK size

## Baseline: what is healthy

| Check | Result |
|---|---|
| `node prepare-models.mjs` | OK in 2 min. 119 LOD1 heroes (44% of triangles, 6.8 MB). 414 KTX2 maps, 41.9 MB. GLBs gzipped 239.6 -> 72.7 MB |
| `dotnet run -c Release` (Tests~) | **All checks passed.** (1,483 lines, 89 s) |
| CompileCheck Editor / Client SB_STORE | 0 warnings, 0 errors / 0 warnings, 0 errors |
| `-- roles` | Attack 48.5, Defense 50.1, Hp 47.3, Support 54.1. Spread 6.8 pts, under the 56 cap |
| `-- combatstats` | Median 59 turns, p90 109, 0 battles hit the turn cap, ally wins 997/2000 |
| `-- titandmg` | Average 55.3k. Maxed median 128k, p90 230k. 13% of teams reach 220k |
| Per-hero band (RosterTests) | **No dead heroes:** all 158 are inside 40-60%. 13 sit within 1 point of an edge: juno and nell 40%; aelira, auren, faelan and wick 41%; ivo 58%; tilly 59%; loam and merrit 60% |
| Smoke logs | `DONE 1298`. 0 exceptions, no SBSTALL, no SBBOUNDS BAD. "4/4 real models" in every gallery |
| Brain | L001-L075 run in order with no gaps; each lesson is in a MAP row |
| GitHub | No open PRs or issues |

The engine is deterministic. Turn order, Break, enrage, Revive, Execute and the Puzzle behave as documented in every
case traced, and no crash or soft-lock path was found. The problems are in what players see, release plumbing and docs.

## Findings ranked by severity

Each finding has an id (R01...), its evidence, the proposed fix, and the step in the plan below that carries it. The
source column names the specialist file holding the full detail.

### Critical

**R01. Aveline is visibly torn apart in the real build, though the newest What's New entry tells testers she is fixed.**
- Evidence: frames `1167-1172-clip-aveline-front-Spell_Simple_Shoot-*` (all 6).
  - The torso, head and hair fold off an empty gown, with grey slabs between them.
  - In `1205-1208-...-Death01-*` the gown lies apart from the body, and the hair is scattered as shards.
  - The wing backs are flat untextured white in every clip and flip out as blades in Run, Sword_Attack and Hit_Kneel.
  - From behind (`1245-...back-Spell_Simple_Shoot-0`) she looks upright, so a back-only check misses it.
  - rig_audit still flags her: thigh L/R 0.01.
  - SBPOSE and SBBOUNDS were normal on all these frames. `Changelog.txt:8` says her arms "move again".
  - She is a Support, so she casts often.
- Fix:
  - Re-weight the bodice to spine_01/02 (i3d_refit reweightBox on the bodice, keepWeights on the skirt) and judge
    Spell_Simple_Shoot from the front.
  - Split the wings and the blown hair into a rigid part, and mirror the front texture onto the wing backs (or cull
    them).
  - Re-sweep both sides of every clip in a real build.
  - Until then, soften the changelog line. Owner option: revert her to the pre-re-rig GLB.
- Step 131. Source: character-td C1, content-qa H1.

**R02. The APK is 183.2 MB, only 6.8 MB under the 190 MB gate, and the hand estimate in APK_SIZE.md was 7.4 MB low.**
- *Correction (step 127, same day):* the offline gate (`ModelPackTests` "apk budget") already counts the prepared
  KTX2 as shipped. It estimated 181.7 MB, 1.5 MB low, because its 48 MB "rest of the APK" constant dates from build 169.
  The "39.6 MB" line is a separate budget for the texture source files. The finding still stands for the thin headroom and
  the stale constant, which step 127 recalibrated to the measured 50 MB with a 180 MB warning.
- Evidence:
  - Build 278 APK: 183,248,085 bytes. Build 271 was 172,753,287, so KTX2 + LOD1 added 10.5 MB.
  - APK_SIZE.md estimated 175.8 MB. It was about 7 MB low the time before too.
  - The ApkSize test reports "textures 39.6 MB for 159 heroes", which is the JPEG/PNG sources. The KTX2 that ships is
    41.9 MB.
  - The checks gate therefore passes until the real APK is about 197 MB, close to Play's 200 MB limit.
  - About 8 more heroes, or one texture-format change, crosses 190 MB. That failure shows up only after a 15-minute
    Android build on main, with no APK published.
- Fix:
  - Make ModelPackTests count the prepared `StreamingAssets/Models` bytes as shipped.
  - Recalibrate the overhead constant from 183.2 MB, and warn above 180 MB.
  - Update APK_SIZE.md.
  - Bring forward the Play Asset Delivery decision (D8 in the ROADMAP).
- Step 127. Source: perf-ci C1, pmo M6.

### High

**R03. CI cancels a main run job by job, so a main commit can publish no APK, and the tester release can mix builds.**
- Evidence:
  - Run 275 (main 496c9c5, PR #16) had its android job cancelled by a branch dispatch (run 276): "Canceling since a
    higher priority waiting request for sigilbound-unity-release exists". Its Windows zip still published, so
    unity-latest held APK 271 next to Windows 275.
  - Each build job has its own concurrency group: `sigilbound-unity-release`, `-preview-release` and `-windows-release`
    (workflow lines 172, 305, 483 and 578).
  - 6 of today's 21 Unity runs had a cancelled build job.
  - Build 278 has since replaced both files, but the cause is still there. This is L005 and L024 again.
- Fix:
  - Make sure main never loses to a branch: a separate group for dispatches, or a dispatch that yields while a main run
    is active.
  - Gate the Windows publish on publish-android.
  - Add a final main-run step that fails with `::error::` when no APK was published.
- Step 128. Source: perf-ci C2, H2.

**R04. Today's "Lighter on your phone" What's New entry will never show, and layout B has none.**
- Evidence:
  - `Changelog.txt:42` adds `## 2026-11-28 | Lighter on your phone` below the 11-30 and 11-29 entries (lines 6-34).
  - `Core/Changelog.cs:62-68` (`Unseen`) shows only entries above the last one a player saw, so everyone on 271 or 275
    skips it.
  - `ChangelogTests.cs:24` passes, because it compares dates with `>=` and the dates tie.
  - PR #12 (the new battle camera and spacing) added no line at all.
- Fix:
  - Move the entry to the top as 2026-11-30, and add a "Battles: new camera and spacing" entry.
  - Add a test that new entry keys sit above the last released top entry, using a fixture copy of the shipped
    Changelog.txt.
- Step 126. Source: content-qa H2, pmo H2 and H3.

**R05. The smoke evidence is shot at the Low tier on a desktop UI scale, and its log line says "Ultra".**
- Evidence:
  - From Player.log line 137 on, heroes load as `<id>|l1|lo` (396 loads), which means game tier 0.
  - Low means render scale 0.6, no MSAA, no shadows, two-bone skinning, LOD1 and no normal maps
    (`Client/Quality.cs:112-133`).
  - `ShotsMode.cs:1002` prints `QualitySettings.names[...]` ("Ultra"), not `Quality.I.TierName`.
  - Every PNG is 1280x720 landscape (workflow lines 387-388) at RefH 600. A phone uses RefH 480 (`Ui.cs:21`), so the
    HUD is 25% larger there.
  - There are no portrait or phone-aspect frames.
- What this means: the owner's battle-shot verdicts so far judge the Low look. The SBBUDGET triangle budgets (76-104k)
  are Low numbers. L068's "0 plate collisions" and L073's "gallery bounds at full mesh" were measured in other
  conditions than labelled.
- Fix:
  - Log the game tier.
  - Pin the tier per tour step: High for the art review, plus one explicit Low pass.
  - Add a phone pass at 720x1600 portrait and 1600x720 landscape with RefH forced to 480.
  - Park the cursor off-screen. Today it puts a hover box over the middle enemy.
- Step 130. Source: character-td H3, art-ui H3, perf-ci H4.

**R06. Floating combat text covers name plates, and on phones the plates and text get worse.**
- Evidence:
  - `67-battle-mid`: "Regen" covers both enemy names.
  - `66-battle-start`: "61" covers Kettle's plate.
  - `68-combat-ui`: "Enrage x3" covers Odo's plate.
  - `76-story-light-6`: "2,267 WEAK!" covers the enemy plates.
  - Puzzle frames 980-983: "729" covers the boss plate for the whole ult.
  - Code: `Vfx.cs:154-155` reserves only the top 12% of the screen. `NumberLayout.Place` avoids other numbers but not
    the unit tags.
  - On a phone, the plate floor (`BattleController.cs:1455`, `top + 192`) sits at 40% of the screen height instead of
    32%.
  - The 11-unit battle text is about 8 dp in landscape on a 360x800 phone, under the 12 sp norm.
- Fix:
  - Pass the tag rects to `NumberLayout.Place` as obstacles, and anchor damage at the body.
  - Show buff words as icon pops on the plate.
  - Make the plate floor follow the real HUD bottom.
  - Battle text floor of 12-13 units (owner approves the size).
  - A rule test at 16:9 and 20:9 with RefH 480.
- Step 137. Source: art-ui H1 and H2, content-qa M3.

**R07. Pull gets round the Titan's turn-meter immunity: an exploit on the Titan reward.**
- Evidence:
  - `Battle.cs:657` makes the Titan immune to `Stun` and `TmDrain` only.
  - `Battle.cs:663-670` (`FxType.Pull`, a Unity-only mechanic used by Pike and Jory) takes meter from any target and
    gives it to the attacker.
  - The fight ends after 20 Titan turns, so every point of meter taken from the Titan gives the team more turns and
    more damage.
  - No test applies Stun, TmDrain, Pull or Break to `Battle.TitanUnit`.
  - The size is estimated at 10-25% more team turns, not measured.
- Fix:
  - Add Pull to the immunity.
  - Decide on purpose whether Slow on the Titan stays.
  - Test all four effects on a Titan unit, and re-run `-- titandmg`.
- Step 141. Source: mechanics H1.

**R08. Skill text understates heals and shields, and doesn't say who gets the buff.**
- Evidence:
  - `SkillText.cs:31,38` prints `{Pct}%`, but `HealUnit` multiplies by Pace 1.6 (`Battle.cs:648`) and shields by
    0.8 x 1.6 (`:682`).
  - So "heals 15%" heals 24%, "Shield = 20%" gives 25.6%, and Last Light's 15% heals 24%. The text is right only in the
    Titan fight.
  - Ally buffs on damage skills read as if they hit enemies: Brann, Kharra, Bastian, Zephyrine, Selene
    (`GameData.cs:171-213`).
  - The header claims "generated from data, so always accurate".
- Fix:
  - SkillText applies `Battle.Pace` and `ShieldScale` and names the recipient (`on allies`, `on enemies`, `on self`).
  - A test compares the printed amount with the engine's applied amount on a dummy.
- Step 142. Source: mechanics H2.

**R09. Corran's staff floats in pieces in every clip, and his rig is still flagged.**
- Evidence:
  - The library pass, which the game plays: `631-636-pilot-library-corran-idle-*`, and attack frames 651-652.
  - The heavy hit drags the staff head through the floor (674-676).
  - rig_audit: thigh 7.16, upperarm 9.65, FLAG.
  - Known since the L065 pass, and still not fixed.
- Fix: re-rig from the generated pose (the L071 recipe) with the staff as one rigid component on hand_r.
- Step 132. Source: character-td H1.

**R10. All 39 image-to-3D heroes are flat-shaded triangle soups. This is why Odo looks blocky.**
- Evidence:
  - 100% of triangles use face normals on odo, lazlo, aveline, brega, gloam, corran, titan, vessa and wystan.
  - Odo has 47,453 vertices for 8,393 positions. Welding by position and UV gives 11,210.
  - The element rim lights single facets along the outline: green specks on Odo (`67-battle-mid`), blue on Brega
    (`29-gallery-9`), seams on the Titan (`97-titan-1`).
  - It is **not** the textures: Odo's albedo is 1024 px ETC2 with full mips (`SBPERF hd odo`). It is not LOD1 either,
    since he has none.
  - The same soups are why L074 gave these 39 heroes no LOD1.
- Fix: weld vertices and recompute smooth normals (about a 60° crease) in prepare-models. This gives:
  - smooth shading and a clean rim
  - about 4x fewer vertices
  - LOD1 for these heroes
  - smaller GLBs

  Vertex-index users (face_lock, i3d_refit selections, BodyColliderData) must run after the weld. Prove it in a real
  build on Odo, Brega and the Titan. Rebuilding Odo through the art pipeline is a separate owner choice.
- Step 133. Source: character-td H2, art-ui H4.

**R11. The Titan's worm's-eye view cuts the heroes at the frame edges, and a hero stands on the camera line.**
- Evidence:
  - `98, 99, 101, 102-titan-*`: Ysolde is cut at the left, Odo's mantle fills the bottom right, and every hero is cut at
    the hips.
  - In `101-titan-5`, "Pell" is white on the Titan's cyan glow and can't be read. Plate names have no backing
    (`BattleController.cs:1486`).
  - In `99` and `102`, Pell stands right in front of the camera.
  - In `97-titan-1`, the intro camera is inside the Titan's arm.
  - `BattleLayout.cs:302-333` checks only nominal slot points.
- Fix:
  - Check each ally's real screen bounds, and widen the field of view.
  - Keep slots off the camera-to-Titan line.
  - Give every plate name a dark backing (`Ui.TextOnArt`).
- Step 139. Source: art-ui H5, content-qa M3.

**R12. No in-house gate has run since run 207, and the testers' checklist is about 17 merges behind.**
- Evidence:
  - The last report is `qa/inhouse-2026-11-28-8610b2b.md`.
  - `qa/TESTER_CHECKLIST.md` section 1 still describes build ~190.
  - It has no items for Gloam, the moving capes, hats, layout B, LOD1/KTX2, or the Maelis, Obrecht, Lazlo and Aveline
    fixes.
  - The Maelis, Obrecht, Benedict, Marrow and Saskia fixes have no clip frames in any real build. The clip-check tour
    covers only Lazlo and Aveline.
- Fix:
  - Run the in-house tester on build 278 now.
  - Rewrite section 1 as "New since build N".
  - Make the clip-check tour cover every hero named in the newest changelog entry.
- Step 125 (gate) and step 136 (tour). Source: content-qa H3 and M6, pmo M7.

**R13. The Actions cache is at 12.6 GB against a 10 GB limit, which turns builds cold.**
- Evidence:
  - Each commit saves a new Library cache: android 2.5 GB, linux 0.85 GB, windows 0.76 GB.
  - The cache key includes `hashFiles('unity/Assets/**')` (lines 205, 333, 516).
  - The android build in run 276 found no cache and took 945 s. A warm build takes about 390 s.
  - The 41 MB KTX cache is at risk of eviction as well. A cold re-encode costs about 3.5 min per job.
- Fix:
  - Library key from the manifest and ProjectVersion only.
  - Save the cache only on main, and restore only on branches.
  - Delete branch caches after a merge.
- Step 129. Source: perf-ci H1.

### Medium

| Id | Finding | Evidence | Proposed fix | Step | Source |
|---|---|---|---|---|---|
| R14 | Enrage pill clipped at both ends: "ound 12 · Enrage x3 +30% dmg -30% hea" | `68-combat-ui.png`; `BattleController.cs:882-886` fixed `w = 262` | Size from `CalcSize`, or two lines | 137 | art-ui M1 |
| R15 | Text clipped or overlapping on about 8 screens even at 1280x720 ("Team 1 · empt", "Lv" under "In team", Trials footer, Dungeon reward line, Titan lore over move text, Achievements on the frame edge, Home subtitle, Gear 45% under the coin). ROADMAP's "not reproduced in the editor" is wrong | `18-prep`, `06-heroes`, `08-trials`, `13-dungeon`, `12-titan`, `09-achievements`, `03-home`, `16-campaign-stages`; `PrepScreens.cs:258`, `TrialsScreens.cs:43,71`, `Screens.cs:410,654`, `ExtrasScreens.cs:136-139` (the fixed-offset pattern L028 forbids) | `Ui.Text` shrinks then adds an ellipsis by default; multi-line boxes from `CalcHeight`; font-metric UxRules at Default and Large text | 138 | art-ui M2, content-qa M2 |
| R16 | An Execute shows as a green poison tick, and Burn ticks also look like Poison | `Battle.cs:501` passes `dot=true` to skip shields; `BattleController.cs:806` treats every Dot as "poison"; the `SkillFx.cs:751` burn branch is never reached | A separate bypass-shield flag; carry the effect type on tick events | 143 | mechanics M1, M2 |
| R17 | Client hit thresholds divide by the Titan's placeholder MaxHp (99,999,999), so its heavy stagger plays only on crits and the arena barely reacts (L053 again) | `BattleController.cs:818,820` | Use `Relics.TitanMaxHp` for the Titan; extend L053's Prevention to the client | 143 | mechanics M3 |
| R18 | MECHANICS 4.5 feedback never built (Taunt ring, Pull lurch, Cleanse burst, Revive pillar, DoT flinch); the stun pose ends after 2.4 s, not on the lost turn; DoT ticks fire in one frame | `BattleController.cs:838-864`, `CharacterView.cs:593,697`, `:806` | Build them (each is small) or mark them deferred in the doc; hold the stun loop while `Has(Stun)` | 145 | mechanics M4, L-9 |
| R19 | Durations: Wisp's Flare ATK Down lasts 1 turn, not 2; a refreshed self shield is not Fresh | `Battle.cs:532,299,684` | `Fresh = self \|\| r == _current`; set Fresh on the self refresh; run `campaign 60` and `roles` (L020) | 144 | mechanics M5, M6 |
| R20 | Projectile and beam heads are about 4x brighter at 120 fps than at 30 | `SkillFx.cs:218` `Hold = max(0.06, dt*1.6)`, emitted every frame | One moving head sprite; a FrameRateTests particle-count check | 143 | mechanics M7 |
| R21 | LOD1 keeps only 25-40% of thin props' triangles (Pell's spear, Ysolde's whip, Ivo's weapon), and Low's two-bone skinning drops real weight on i3d heroes (Wystan 39%, Rook 35% of vertices) | `66-battle-start`, `124-pilot-legacy-ysolde-attack-3`; `prepare-models.mjs:82 makeLod` | Lock prop vertices in meshopt; four-bone skinning or offline two-bone weights for i3d heroes on Low | 134 | character-td M1, M2 |
| R22 | Rig-runtime defects: Nyssa's wings sink under the floor (FloorBand covers capes only); Ysolde's whip is a rigid spear; Gloam's claw lies over his visor in Punch_Jab; Lazlo's head vanishes face-down; Augustin's cape whips flat; rig_audit newly flags Vex and never flags extreme arm ratios (Wenna 1941, Tansy 961, Marrow 1006) | `748-750`, `520-522`, `782-785`, `1050-1051`, `585-586`; `RigProfiles.cs:156,178`; rig_audit output | Per item in character-td M3-M8 | 135 | character-td M3-M8 |
| R23 | The pose and bounds checks cannot see a torn mesh (R01 passed them all) | shots.log SBPOSE and SBBOUNDS "ok" on Aveline's torn frames | Triangle-stretch metric in the smoke tour (share of skinned triangles more than 3x their bind edge length) | 136 | content-qa H1 |
| R24 | Credits gaps: Quaternius UBC and Modular Outfits, 13 project-made clips (CREDITS says 46 clips, there are 59), the Titan's and Vessa's clips, portraits and UI art, Cinzel (OFL), glTFast. Nothing in the app shows the licences | `public/game/models/CREDITS.md:45,54`; `SettingsScreen.cs:341` | Add the sections and a Settings > Credits > Licences view; a coverage test | 147 | content-qa M5 |
| R25 | Main-thread hitches: one 57 ms frame while the sound effects load; the first hero load costs 16 ms; `UnloadUnusedAssets` runs 28 times at 17-25 ms; the glTFast instantiate is not timed | Player.log SBPERF lines; `HeroModels.cs:703` | Split or stream the long clip; unload only at screen changes; time the instantiate; warm up during the splash | 149 | perf-ci M1, M2 |
| R26 | Workflow loose ends: `continue-on-error` steps show "success"; `checks` and `secrets` have no timeout (default 360 min); `checks` runs Debug, not `-c Release`; artifacts kept 90 days (about 7 GB a day); prepare-models runs 4 times a run; the versioned APK is deleted before the upload; the seat comments are wrong (3 Unity jobs overlapped at 17:06); the smoke tour takes 10-13.5 min against a 25 min limit, with no per-section budget | workflow lines 99, 122, 133, 382, 464-467; run timings in perf-ci | Per item in perf-ci M3-M5, H2, H3 | 129 | perf-ci |
| R27 | Real sun: noon reads as sunset (the stage's evening palette is kept at 25° and above), and night stages are near-black (hero fill 0.30) | `84-sky-ny-1200-up`, `90-sky-sydney-1200-up`, `74-story-crown-6`, `85`, `87`, `91`; `SolarClock.cs` SkyColors.Of; `SceneryPaint.cs:114` | Ease the day key toward daylight (owner call D-SKY); night fill 0.45 plus an element rim; closes L060 | 140 | art-ui M5, M6 |
| R28 | Battle scene polish: the chapter landmark sits right behind the enemy row; the Hollow pink outline breaks into dots at low render scale; a hard-edged light-grey quad beside the front-right hero in every battle (probably the shadow-map edge); list screens float over the live 3D scene | `71`, `73`, `75`, `76`; `66-68`, `81-89` near x 835-880; `06`, `08`, `09`, `15` | Frame the landmark off-axis; a wider fresnel or hull outline; re-shoot at High and tune the cascade; dim the backdrop | 140 | art-ui M4, M7, M8, M11 |
| R29 | PLAN and ROADMAP are about 10 merges behind. Nine merged PRs have no PLAN step; steps 94, 95 and 96 are done but unticked; ROADMAP was last updated 11-28 and lists merged branches as in progress; the PLAN header says "merge to main" and skips prepare-models (against L014 and L001); "step 121" appears in APK_SIZE.md and HeroTextureLodTests.cs:1 | `PLAN.md:8-14,442-446,598,611`; `ROADMAP.md:6,58-70,162-172` | Catch-up step 125; ROADMAP rewrite; header from the CLAUDE.md standing rules | 125 | pmo H1, M1-M5, M10 |
| R30 | Balance: 15-6 finale mid 35% / strong 73%. 13-6 is 63/82 (*correction:* step 116 eased it to 0.88 and measured the same 63/82; the 37/62 compared against was older). 14-2 dips to 72/92 inside a chapter. Act II Light/Shadow mid 86.3%, with one stage under 50% | `probe-campaign60.txt` | Re-run the outliers at 200 runs before any retune; decide whether 15-6's mid 35% is the intended finale wall (MECHANICS 9.7 still says 8/78) | 146 | lead, mechanics L-13 |
| R31 | Version frozen at v0.21.1 since 11-23 | `public/game/version.js:4`; release "v0.21.1 (build 278)" | Bump to 0.22.0 (owner D1) | 126 | pmo H4 |
| R32 | No save from a shipped Unity build in the fixtures (only a web save) | `Tests~/fixtures/save-web-roster.json` | Capture a tester save code from build 278; round-trip test | 148 | content-qa M7 |

### Low

| Id | Finding | Evidence | Fix | Step |
|---|---|---|---|---|
| R33 | Self effects land on an attacker a Counter killed; results-screen damage counts shields and overkill and gives DoT no credit; the AI misses SELF-target taunts | `Battle.cs:536,617,289,345` | mechanics L-1, L-2, L-6 | 144 |
| R34 | Doc drift: the MECHANICS header date; 9.7's 15-6 row (8/78); `EvType.Revive` never added; meter overflow is lost; Cleanse removes Broken; a Counter does damage only; the overlap rule was never built; Heartfire Torrent is "molten fire" but applies Poison | mechanics L-3 to L-11 | Doc fixes in step 125 | 125 |
| R35 | The two daily-element clocks disagree: the Titan uses local `DayOfWeek % 5` (Flame and Gale twice a week), dungeons use UTC days | `GameData.cs:350`, `Trials.cs:63` | Owner note; both match the web game | 146 |
| R36 | Enemies never celebrate a win | `BattleController.cs:939-940` | Call `Celebrate(false)` for the winning enemies | 145 |
| R37 | Hero screen: the "Drag to spin" hint sits under the Level card; the hero is small and has no portrait | `10-hero`; `Screens.cs:436-437` | Move the hint, show the 384x512 portrait | 140 |
| R38 | First-run chooser has no faces; the arena prep highlights the wrong nav tab; the arena prep shows two unlabelled powers; the stage row lists only the last wave and a different element than prep; the Act I map has side bars; Release is styled like Lock | `01`, `15`, `16`, `05`; `App.cs:582`; `Screens.cs:433` | art-ui M10, L2-L4, L9; content-qa L2 | 140 |
| R39 | Roster sameness: the plank shield on Hask, Malachar, Rowan and Gideon; Clemence, Ottavia and Aurelia share one body; Aurelia no longer matches her ART_DIRECTION brief; Odo's art doc doesn't match his model | gallery 14, 23 and 4, capes sheet | Owner choice D-ART; one unique silhouette piece each | 140 |
| R40 | Gloam's tabard reads "Sam Kirch 1963-..."; check it is the intended dedication (Changelog: Sam Kieth) and not generator drift | `387-pilot-legacy-gloam-attack-2` | Art-director check, line in the decisions log | 140 |
| R41 | Vessa has no body colliders (158 of 159 heroes have them), against L039 | `heroes_hd/index.txt` | Spider collider set, or a documented exemption | 135 |
| R42 | `move_baseline.txt` accepts a clip by name, so growing overlap still passes (Titan_Slam colliders 15.4 cm against a 9.5 cm note) | shots.log SBMOVE | Store the accepted cm | 136 |
| R43 | Clip-coverage test runs only for the 6 `RigProfiles.Table` heroes; client visual classes have no tests (TitanBody, HollowLook, KitAssembler...) | `RigLibraryTests.cs:157-170` | One loop over all heroes against `HdClips` | 148 |
| R44 | Brain hygiene: `materials` and `runtime` systems have no MAP row; L029 and L030 are missing from the tests and ci rows; L073 and L075 were marked solved before a real-build proof (run 278 now exists); L031 can probably close | `MAP.md`, `LESSONS.md` | Fix rows; add Evidence: run 46492975130 | 125 |
| R45 | The Hell's Puzzle whisper is still a stand-in; the high-detail heroes have no real victory clip | `BattleController.Puzzle.cs:17`, `HeroAnim.cs:94-98` | Voice-line and clip backlog (paid UAL clip decision still open) | - |
| R46 | Six remote branches with unmerged commits (`art-round2`, `unity-landscape`, `feat/new-heroes-6`, `feat/titan-model`, `fix/model-clipping`, `fix/model-clipping-pc`) and about 80 merged ones | pmo L7 | Lead decides after the owner's OK | - |

## Phased plan (step numbers continue PLAN.md; the highest step today is 124)

Phase 1 is about trust: testers see the right build and notes, and CI can't silently skip a build. It has no
gameplay risk. Phases 2-4 can run in parallel by different agents, because they touch different files. Phase 5 is
cleanup.

### Phase 1: release trust and evidence (do first)
- [ ] **125. Gate build 278, and catch up the docs.**
  - Run the in-house tester on build 278 (GO / NO-GO) and rewrite TESTER_CHECKLIST section 1. (R12)
  - Add the PLAN catch-up lines for PRs #3, #5 and #8-#16. Tick 94, 95 and 96.
  - Fix the PLAN header (L001, L014), the stale "step 121" references and the MECHANICS drift. (R29, R34)
  - Rewrite ROADMAP at 3e4a408, with dated decisions.
  - Fix the brain rows. (R44)
  - Agents: pmo, inhouse-tester.
- [ ] **126. What's New repair.**
  - Move "Lighter on your phone" to the top as 2026-11-30, and add a layout B entry.
  - Soften the Aveline claim until step 131 lands.
  - Test new keys against a fixture of the last shipped Changelog.txt.
  - Version bump (owner D1). (R04, R31)
- [ ] **127. Make the APK gate measure what ships.**
  - ModelPackTests counts prepared KTX2 and LOD bytes, recalibrated from 183.2 MB, with a warning above 180 MB.
  - Update APK_SIZE.md.
  - Owner decision on Play Asset Delivery. (R02)
- [ ] **128. Main always publishes.**
  - A concurrency model where a branch can't bump main.
  - The Windows publish is gated on publish-android.
  - An `::error::` when a main run published no APK. (R03)
- [ ] **129. CI hygiene.**
  - Cache key and main-only save, with branch cache cleanup.
  - Timeouts on checks and secrets, and `-c Release`.
  - Artifact retention 7-14 days.
  - A step summary for `continue-on-error` steps.
  - Upload the APK, then delete the old one.
  - Prepared models built once per run.
  - Fix the seat comments, and per-section tour time budgets. (R13, R26)
- [ ] **130. Honest smoke evidence.**
  - Log the game tier, and pin the tier per tour step: High for the art and battle shots, plus one Low pass.
  - Add a phone pass (portrait and 20:9 landscape, RefH 480).
  - Park the cursor off-screen. (R05)

  Every later visual step is judged with this.

### Phase 2: hero models (character-td; every frame, both sides, in a real build, L004 and L008)
- [ ] **131. Aveline:** bodice weights, rigid wings and hair, textured wing backs, a front-and-back sweep of all 13
  clips. Owner option: revert. (R01)
- [ ] **132. Corran:** re-rig from the generated pose, staff as one rigid part. (R09)
- [ ] **133. Weld and smooth normals for the 39 image-to-3D heroes in prepare-models.** Then LOD1 for them, and re-run
  the vertex-index tools afterwards. Prove it on Odo, Brega and the Titan, and re-measure the APK. After that, the owner
  decides whether Odo still needs a rebuild. (R10)
- [ ] **134. LOD1 keeps props; Low tier keeps i3d weights.** Lock prop vertices in `makeLod` with a retention test.
  Four-bone skinning or offline two-bone weights for i3d heroes on Low. (R21)
- [ ] **135. Rig-runtime fixes:**
  - SoftWings FloorBand (Nyssa, Wisp)
  - a spring chain for Ysolde's whip
  - a Gloam Punch_Jab offset
  - Lazlo's head face-down
  - Augustin's cape rest pose
  - check Vex, Wenna, Tansy, Marrow, Hartwin and Nettle in game, and add the rig_audit arm flag
  - Vessa colliders

  (R22, R41)
- [ ] **136. Tear detector and changelog-driven clip tour.**
  - Add a triangle-stretch metric to the smoke tour that fails on frames like R01's.
  - The clip-check covers every hero the newest changelog names.
  - `move_baseline` stores the accepted cm.

  (R12, R23, R42)

### Phase 3: battle and menu readability (art-director with unity-ui; judged with step 130's phone pass)
- [ ] **137. Numbers off plates:**
  - `NumberLayout` treats tags as obstacles
  - buff words become icon pops
  - the plate floor follows the HUD
  - a measured Enrage pill
  - a battle text floor of 12-13 units (owner approves)
  - a rule test at RefH 480

  Re-measure L068 at phone scale. (R06, R14)
- [ ] **138. Text fit sweep:** shrink-and-ellipsize by default, Achievements on `FrameInner`, a font-metric UxRules
  rule for the eight screens. (R15)
- [ ] **139. Titan views:** real-bounds framing, no hero on the camera line, intro camera outside the arm, plate
  backings. (R11)
- [ ] **140. Scene and art polish:**
  - noon palette and night fill (owner D-SKY), closing L060
  - landmark off-axis, Hollow outline
  - the shadow quad, dimmed list backdrops
  - portraits on the chooser and the hero screen
  - small UI items in R37-R38
  - the roster sameness and Aurelia decision
  - the Gloam text check

  (R27, R28, R37-R40)

### Phase 4: mechanics (character-mechanics; after each, run `-- campaign 60`, `-- roles` and `-- titandmg`, L020)
- [ ] **141. Titan immunity:** Pull is blocked, with Stun, TmDrain, Pull and Break tests on a Titan unit, and the Slow
  decision. (R07)
- [ ] **142. Skill text tells the truth:** pace and shield multipliers, recipients, and a text-versus-engine test.
  (R08)
- [ ] **143. Event presentation:** an Execute flag, Burn ticks, Titan thresholds on `TitanMaxHp`, frame-rate-safe
  projectile heads, DoT tick pacing. (R16, R17, R20)
- [ ] **144. Duration and edge rules:** Flare and self-shield Fresh, a dead attacker's self effects, the AI self-taunt
  rule, damage credit. (R19, R33)
- [ ] **145. Missing feedback:** Taunt ring, Pull lurch, Cleanse burst, Revive pillar, stun held to the lost turn,
  enemies celebrate. Or mark them deferred in MECHANICS 4.5. (R18, R36)

### Phase 5: balance, content, tests, performance
- [ ] **146. Balance watch:** run 15-6, 13-6, 14-2 and 13-5 at 200 runs. Decide whether 15-6's 35/73 is the intended
  wall. Find out why 13-6 moves without a curve change. Keep an eye on the 13 band-edge heroes. Owner note on the daily
  element clocks. (R30, R35)
- [ ] **147. Credits complete,** an in-app licences view, and a credits coverage test. (R24)
- [ ] **148. Test gaps:** a real-build save fixture, an all-hero clip coverage loop, Titan, wave-change and Retreat
  branches. (R32, R43)
- [ ] **149. Performance:**
  - the 57 ms sound frame
  - unload timing
  - first-load warm-up
  - instantiate timing in SBPERF
  - the owner's S26+ phone check (unlocks steps 58 and 81)

  (R25)

## Owner decisions this review needs
1. **Which fixes to start.** Recommended: all of Phase 1 (125-130), then 131 (Aveline) and 141 (the Titan exploit).
2. **Aveline:** fix forward (step 131), or revert to the pre-re-rig GLB for now?
3. **D1 version number:** 0.22.0 now, or a 1.0-beta line for the store test?
4. **Play Asset Delivery:** the APK is at 183 MB with a 190 MB gate. Start it now?
5. **Battle text size:** a floor of 12-13 units (wider plates).
6. **Real sun at noon (D-SKY):** may an evening-authored stage turn to daylight at real noon?
7. **Odo:** rebuild through the art pipeline (uses credits), or wait for the step 133 weld first? Also, Aurelia: keep
   the model or keep the brief?
8. **15-6 finale:** is a mid-team 35% win rate the intended wall?
9. Still open from before: the Play account and keys, Hartwin trim, location in the store build, the old web app id,
   the S26+ phone check (pmo D4-D8).

## Brain lessons added by this review
L076-L083 in `brain/LESSONS.md`. They cover:
- the tier label (L076)
- the torn mesh that passed the checks (L077)
- the buried What's New entry (L078)
- the per-job cancellation (L079)
- the APK gate counting sources (L080)
- flat-shaded i3d soups (L081)
- the Unity-only mechanic that missed the Titan immunity (L082)
- the desktop UI scale against phones (L083)
