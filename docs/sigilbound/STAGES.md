# Sigilbound stages: which build has what

Kept by the release train (`.claude/skills/release-train/SKILL.md`). Newest first. "Build N" is the number on the
release page ("v0.22.0, build N"); APK: https://github.com/eqtitan/SigilBound/releases/download/unity-latest/Sigilbound-Unity.apk
Stage board for the phone (owner's private page, republish on every change): https://claude.ai/artifact/92QHT7iT7iBEdZ6887P6BM

## Now (2026-12-17)
- **On the release page:** build 1894 (main fbd1d7f2): stage 20 from the noon train (clip-tour timing, dungeon card
  gap). Build 1891 (tester Skill Tome code) is on `unity-previous`.
- **Shelved until after Dec 18 (owner):** battle names above the health bar, pills (b) (branch `stage/ui-pills` at
  9363e75b, no PR); what to fix first is on the UI fix list. The calendar's cut name is on the same list.
- **Daily train:** the Release Captain cuts a stage at noon Eastern from what is merge-ready. Art, balance and store
  changes ship only with the owner's GO (studio floor `decisions`, relayed by the lead).

## Open stages (newest first)
<!-- The work in progress now, in player words (no PR numbers needed). tools/works-board.mjs turns this section into the
     Friends "What's in the works" board (unity/Assets/Resources/WorksBoard.txt); prepare-models regenerates it and the CI
     checks job fails when it is out of date. Keep it current with every release. -->
- **Next update:** cleaner hero surfaces with no black or white flashes, gowns that will soon hold the legs, and the game made ready for the Play Store.
- **After that:** a steadier boss intro, clearer badges on hero icons, Thrain's minions kept clear of his shoulder, and the Hollow's new look and ultimate effects.
- **Ilsabet:** her flail and armour are being fixed under the new lighting; she joins after December 18.

## Next stage
- **Non-art stage A** (branch `stage/nonart-a`, from main 6398d1e2): #223 gown solver, #140 store launch, zero-normals
  (`claude/zero-normals` 128665d1, re-run on heroes changed since its base: only Stormbearer needed it), lesson L352
  (one shared GitHub API limit). Lesson ids: #223 L240-L242 -> L353-L355, #140 L166 -> L356, zero-normals L296 -> L357.
- **Queued after it:** the boss-layout "pulled" flake (build team, after Dec 18); the works-board text; the count badge
  fix (db427e0e, `a11y/stack-badge-room`); Thrain's notes (desktop boss margin 18.9% against 18%, a minion over his
  shoulder, the count badge, the upright minion bar); #91 Hollow look and ultimate VFX (art, owner GO); Ilsabet (owner
  held, after Dec 18). #217 (campaign switches on the tablet) already shipped inside #231 in build 1800.
- **Stages 17 and 18, one release** (branch `stage/18`): the stage 14 hero fixes without Holt and Nettle (#96
  Brega/Barley/Odo, #97 seven must-fixes, #100 Clemence, #101 kit gowns; #95 Nettle and #99 Holt are taken out until
  their attack arms are rebuilt), #167 Holt on the ground, #139 tear lines, #153 lessons-merge, #132 live-ops plan,
  #136 performance budgets, #134 localization plumbing, #115 bare-scalp check, #104 remodel programme docs, #144
  feedback and Play log, #133 story fixes and #191 the awakening pop-up in landscape, #140 store launch code, #155
  build digest, #176 cape tour fix, #171 stage 13 QA-note fixes, #186 first-time-player layout fixes, #162 quests and
  the clock, #173 Skill Tomes on Act I boss first clears (owner GO), #178 Gradle mirror, #141 batched proofs, #157
  display-matrix job, #165 short proof tour, #158 stage-plan tool, #169 gate eval set, #170 tear gate sunk margin
  (owner: keep, with by-eye back reviews), #180 brain map checks, #185 guard hooks (warn-only), #190 renderer log.
- **Stage 16:** #121 build 715 review (contains #124 Orchard Auto Climb). Two candidates failed their gates (a bar at
  the screen edge; the Daily Quests card cutting its fifth row on wide screens); the fix is with its session.
  Accepted by the lead: heroes in landscape battles are 20% of screen height against 23% in build 848.
- **Holt and Nettle** (#95, #99): held by the owner until their attack arms are fixed; they return as new PRs.
- **Art stage** (owner-approved, sized to stay at or under 185.0 MB): #146 UI batch 1, #105 + #116 + Ulfgar's cape,
  #111 battle lighting, #117 motion feel, #109 icons, #113 remodel wave 1, #123 remodel R1 part 1, Brega and Dunstan
  shields, hair batches A-D (#120 #125 #126 #127), #114 Azura, the audio chain #163 > #138 > #145 (> #150 > #174 and
  #112 Vex if the size allows). The triangle trims (#93 #98 #102 #103) wait for the owner's new sheets.

## Shipped stages
### Stage 20: build 1894 (main fbd1d7f2, run 50143329615, 2026-12-17)
- #246 (stage/20, the noon train): #230 clip-tour timing and #208 the dungeon card gap.

### Tester Skill Tome code: build 1891 (main 0220d55f, run 49718766340, 2026-12-16)
- #245: a promo code that grants 100 Skill Tomes on every redeem, tester builds only (owner request,
  decisions/promo-tomes100). Only its fingerprint is in the code, inside `#if !SB_STORE`; it is deliberately not in
  the web build. Owner checked on the phone: "+100 each time". Also first on the release page here: #244 power-level
  fodder (merged at main ff05109b, run 49702010465).

### Campaign map speed: build 1880 (main 6374fb42, run 49622209221, 2026-12-15)
- #243: owner bug "Campaign slow to open, map laggy". Since #231 (build 1800) the map laid its labels out on every UI
  pass; now once per set of inputs, and the first layout is cheaper. Same labels. New CI check SBMAPCOST (open 400 ms,
  pass 8 ms). Candidates 49589642518 (failed on the new open check, as it should) and 49605502515. Owner checked on the
  phone: "Fast now". Lesson L370.

### UI stage, cut text: build 1873 (main 0ec438bb, run 49546869728, 2026-12-15)
- #242: cut-off UI text fixed by layout (owner GO decisions/ui-cut-text-now and ui-cut-sheet-3). The calendar went back
  to main's layout (its cut stays on the UI fix list). Lessons L368, L369.

### Art stage 5: build 1868 (main 8cdf762c, run 49404057936, 2026-12-14)
- #241: Ysabeau's wings fold as she falls (owner GO decisions/ysabeau-wings-fold). Lessons L363-L367.

### Non-art stage B: build 1865 (main d2fe92b8, run 49392109886, 2026-12-14)
- #240: #197 private feedback picture (owner GO decisions/pr197-feedback-privacy), #198 audio quality (big_kill and the
  summon fanfares kept at 0.5), #187 gate-eval tool, the Linux download guard. Lessons L361, L362.

### Art stage 4: build 1860 (main da54080a, run 49369699852, 2026-12-14)
- #239: portrait props for seven heroes; Hendrick's zero-normals re-fix. Lessons L358-L360.

### Non-art stage A: build 1854 (main 5f80bf2b, run 49348907879, 2026-12-14)
- #238: #223 gown solver, #140 store launch (base-module limit, size warning), the zero-normals clean-up, lesson L352.

### Art stage 3: build 1846 (main 6398d1e2, run 49321802771, 2026-12-14)
- #237 (stage/art-3b): the battle lighting upgrade #107 (at 5e475a91) merged with main's BattleLight; Stormbearer
  rebuilt; Ashmira repacked; the build team's CI speed-up #235 (display matrix in 4 parts, motion tour in 2 parts, upload
  stall timeouts and retries, SBLAYOUT `smallest=`).
- Ilsabet dropped by the owner (flail held upside down; her plate looked lifted under the new lighting); parked until
  after Dec 18.
- Gates: candidates 49209217255 and 49301073002; QA GO WITH NOTES. Notes: battle lighting costs x1.13-1.21 on the phone
  against the x1.10 budget (on the performance list); APK 185.4 MB. Lessons L316-L351.

### Art stage 2: build 1835 (main 16c6e2b7, run 49299075382, 2026-12-14)
- #236 (stage/art-2b): Odo and Juno (owner GO). Corran and Tansy kept main's files (owner: "Put back main's"); Tansy's
  tear line is 2234 (1700 offline only before).
- Gates: candidates 49199041035 and 49211868012. Notes on the fix list: Juno's coat balloons (Defeat_Slump frames 1-3)
  and her calf in the back walk; Odo holds his club lower than on his card; the clip camera crops some shots.
  Lessons L296-L315.

### Campaign map: build 1800 (main d7ad449d, run 49190981292, 2026-12-13)
- #231 the campaign map in its true painted shape (owner GO), carrying #217 (campaign switches never under the menu
  button on the tablet).
- Gates: QA GO WITH NOTES: the 16:9 Orchard card title is shortened to "✦ Orchard"; no Hard-mode map shot (the tablet's
  Hard mode draws an empty reward row); switch placement comes from the previous frame (check a fast rotation on a
  device); an empty dark column at 20:9 and 21:9 (owner-approved look). Lessons L294-L295.

### Outside a stage: build 1761 (main f9830e5, 2026-12-13)
- #214 brain check: fails on a quick-runner name defined twice in the test runner (lesson L293). Nothing visible.

### Art stage 1 + Thrain fix: build 1754 (main ca69984, 2026-12-12)
- Live ops: Events hub, The Hunt, Lantern Market (#156, carrying #143 and #149).
- Brighter battles and Sigil Forge (#111), motion feel (#117), accessibility battle cues (#137).
- Heroes remodelled from their portraits (#113, #123), Brega and Dunstan shields (#210), hair batches A to D with Ulfgar
  and Morwenna repainted (#127, #105), gear physics and upright capes (#206), 12 Legendary trims (#103 stack).
- UI: number font and Common names (#189, #200), style guide (#146), long text (#175), shard shapes (#109); first hour
  (#147, #160); gentler early bosses (#151); audio chain (#163, #138, #145, #150); gzipped base bodies (#199), 220 MB
  APK ceiling (#202).
- Owner GO: decisions/art-1 "Yes, all of it". Merged as #228 (main 1603c89); that main run failed publish on a known
  display-matrix failure (Thrain too small as the 10-6 boss on wide phones, lesson L292). #232 (Thrain 1.12x as a boss)
  fixed it as a non-art change and main ca69984 published build 1754 (APK about 175 MB).
- Gates: candidate QA GO WITH NOTES; post-merge QA on build 1754 GO (nothing new; desktop boss 18.9% against 18%). Carried over: a shield minion
  overlaps Thrain's shoulder a little more at 1.12x; the count badge over an icon; the boss-shot "pulled" race.
- The automatic revert of the failed run pushed a branch but could not open its PR (Actions may not create PRs); the
  owner is changing that setting. The branch was deleted after build 1754 published.

### Stage 13: build 1169 (main 3ad40cc, 2026-12-05)
- #75 Weekly and monthly quests, with a Quests screen in tabs.
- #79 Login calendar with milestone heroes; Renown is a chip in the top bar.
- #77 The balance sims run in CI on balance changes. #78, #72 docs (audio, economy, save and store standards; base-body plan).
- Gates: QA GO WITH NOTES; art blocked once on the day-7 milestone pop-up (text under the Welcome button on a tall
  phone), fixed, then PASS WITH NOTES. Lesson L209: a clean text merge with main did not compile.
- Carried over: a wrong phone clock wipes weekly and monthly quest progress (fix PR pending); smaller notes in #171.

### Outside a stage: build 1054 (main 40a7e47, 2026-12-05)
- #154 proof-only CI task (`task=proof`: checks and the smoke tour, no APK, nothing published). Nothing visible.

### Stage 15: build 848 (main 7b8c148, 2026-12-04)
- #110 Rollback: every published build is tagged `build-N`, the build before stays on `unity-previous`, and a failed
  main build is undone automatically. #106 motion gate fixes. #108 stage 12 open bugs and the numbers-on-bars fix.

### Stage 12: build 715 (main 872d6aa, 2026-12-04)
- #87 new battle view, #88 clearer Home text, #92 best times and clearer results. The owner's review of this build
  became stage 16.

### Stages 3 to 11 and stage 14
- Not written up here at the time; see `git log --first-parent main` (2026-12-02 to 2026-12-04: Common and Rare hero
  batches, Ashmira, the layout standard). Stage 14's hero fixes ship in stage 17.

### Stage 2: build 473 (main 97c494e, building)
- #32 Corran holds his staff in one piece, upright in his hand (step 132).
- #37 Animation standard gap report (docs and a read-only tool; nothing visible).

### Stage 1: build 467 (main e41338a, building)
- #33 Night battles: heroes outlined by a soft glow in their element colour; torches, braziers, lanterns and the
  lighthouse light the arena (step 151 part 1).

### Stage 0: builds before stages
- **Build 459** (main 67d9e03): #65 Solenne strikes with her cast clip, legs inside her gown; #69 the menu arena no longer
  turns pink after a battle; #68 leaving a Titan fight mid-fire no longer throws an error.
- **Build 453** (main 3f6ef79): #42 Aurex no longer sinks through the floor (Legendary batch 2); #55 Legendary batch 5
  checked; #66 soft shadows in the folds of 7 Legendaries; #67 brain lesson only.
- **Build 441** (main 6356c79): #22 Aveline remodelled; #51 Morvoren and Kharra shed no loose chips.
- **Build 434** (main 44e4d30): #29 smoother return to the menus; #39, #46 Legendary batches 1 and 3 (poles removed,
  capes flow).
- **Build 418** (main 9a1037a): #28 the game reopens itself after an in-app update.
- **Build 380** (main 52d22d1): #49 normal and AO maps for every hero; #31, #34 brain lessons and the AAA standards.
- **Build 322** (main 17a97ef): #26 adaptive screens at 60 fps, the phone check lists errors; #30 the hero model standard.
- **Build 311** (main ed28fc6): #27 skill text tells the truth. **Build 303** (main b80595f): #25 smoother image-to-3D heroes.
  **Build 301** (main b630693): #24 Titan and 15-6 balance.
- **Build 299** (main 54d1f19): #23 version 0.22.0. The owner's S26+ screenshots of this build started PR #52.

## Waiting (open PRs, 2026-12-05)
- **Waiting for the owner's GO:** triangle trims #93 #98 #102 #103 (new sheets), #107 hero shading, #118 biome floors,
  #128 hair batch E, #129 + #130 fine hair fade, #137 battle element glyphs, #142 hero skins, #147 + #160 first-time
  player screens (#151 Act I boss ease has its GO and follows #147), #152 Hollow enemies solid, #168 action sets, #177
  arena life sounds, #179 prop drop on death.
- **On owner hold:** #161, #172.
- **Superseded, to close with the owner's OK:** #80, #82 (by #167 and the remodels), #90 (by #133), #119 and #122 (inside #163).
