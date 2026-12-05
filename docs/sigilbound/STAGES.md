# Sigilbound stages: which build has what

Kept by the release train (`.claude/skills/release-train/SKILL.md`). Newest first. "Build N" is the number on the
release page ("v0.22.0, build N"); APK: https://github.com/eqtitan/SigilBound/releases/download/unity-latest/Sigilbound-Unity.apk
Stage board for the phone (owner's private page, republish on every change): https://claude.ai/artifact/92QHT7iT7iBEdZ6887P6BM

## Now (2026-12-01)
- **On the release page:** build 459 (main 67d9e03).
- **Next APK:** build 467 (stage 1, night lighting) is building; build 473 (stage 2) follows it.

## Open stages (newest first)
<!-- The work in progress now, in player words (no PR numbers needed). tools/works-board.mjs turns this section into the
     Friends "What's in the works" board (unity/Assets/Resources/WorksBoard.txt); prepare-models regenerates it and the CI
     checks job fails when it is out of date. Keep it current with every release. -->
- **Stage 12:** new battle view and clearer Home screens.
- **Final stage:** Epic batch 4 re-rigs, Rare re-rigs, tool sweep.
- **Stage 10:** retention: weekly quests, login calendar.

## Next stage
- **Stage 3:** #52 S26+ screen fixes: one layout standard for every display, unit frames, clipped text, map labels,
  the 11-1 green wash. Being brought up to main by its session; lesson ids from L108.

## Shipped stages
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

## Waiting (open PRs)
- **Common heroes (step 152):** #35, #38, #41, #44, #48, #53, #54
- **Rare heroes (step 152):** #40, #43, #47, #50, #56, #57, #60, #61
- **Epic heroes:** #36, #45, #59
- **Model tooling (step 154):** #58 LOD2 for crowded battles, #62 face rig, #63 normal and AO maps for 119 more heroes
- **Animation:** #64 hits land on the contact frame
- **UI:** #52 (stage 3)
- **Design (docs only, waits for owner approval):** #73 retention and economy layer (step 156)
- **Retention (step 156):** #75 weekly and monthly quests, Quests screen with tabs (stage R1; on top of #73); R2 login calendar with milestone heroes and Renown (on top of #75, PR to come)
