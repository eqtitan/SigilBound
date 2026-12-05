# Sigilbound stages: which build has what

Kept by the release train (`.claude/skills/release-train/SKILL.md`). Newest first. "Build N" is the number on the
release page ("v0.22.0, build N"); APK: https://github.com/eqtitan/SigilBound/releases/download/unity-latest/Sigilbound-Unity.apk
Stage board for the phone (owner's private page, republish on every change): https://claude.ai/artifact/92QHT7iT7iBEdZ6887P6BM

## Now (2026-12-05)
- **On the release page:** build 1169 (main 3ad40cc, stage 13). The build before it, build 1054, is on `unity-previous`.
- **Next APK:** stages 17 and 18 together, without Holt and Nettle (owner: "Ship today without Holt and Nettle").
  Their new arms follow in a later build after the owner has seen them. Stage 16 follows when its proof is green.
- **Daily train:** the Release Captain cuts a stage at noon Eastern from what is merge-ready. Art, balance and store
  changes ship only with the owner's GO (studio floor `decisions`, relayed by the lead).

## Open stages (newest first)
<!-- The work in progress now, in player words (no PR numbers needed). tools/works-board.mjs turns this section into the
     Friends "What's in the works" board (unity/Assets/Resources/WorksBoard.txt); prepare-models regenerates it and the CI
     checks job fails when it is out of date. Keep it current with every release. -->
- **Art stage:** new sounds and music, Ulfgar's helm and cape, remade heroes, hair fixes, brighter battles.
- **Stages 17 and 18:** Brega, Barley, Odo and Clemence fixed; Holt stays on the ground; Send feedback with a picture; story fixes; quests keep their progress; a Skill Tome from each Act I boss the first time you beat it.
- **Holt and Nettle:** rebuilt arms for their attacks.
- **Stage 16:** painted quest plates, real countdowns, boss skull badge, shield on the health bar, Orchard Auto Climb.

## Next stage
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
