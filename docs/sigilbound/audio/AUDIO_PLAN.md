# Sigilbound audio plan: the remaining AAA work

Owner: audio director session. Written 2026-12-05 against main 7b8c148f, with the two approved audio PRs open:
#119 combat SFX (`audio/combat-sfx`: clang removed, five element ultimate signatures, the code mixer in `Client/Sound.cs`)
and #122 scene audio (`audio/scene-ambience-music`: a bed per biome, Home day/dusk/night, `Client/Sound.Scene.cs`,
`docs/sigilbound/audio/MIXER.md`). This plan builds on both and redoes neither.

The owner approves every sound by ear. Nothing below ships until the owner has heard its clip.

## Status

- 2026-12-05: the owner's new rule (via the lead): agents decide the order and sourcing among themselves; the owner hears
  only the final before/after clips for GO / NO-GO before a build. Order taken: 1 summon, 2 UI, 4 per-hero ults,
  3 voices, 5 music and Titan. Sourcing: code-made or CC0 first; any paid or generated tool goes to the lead first.
- Item 1 (summon reveal) built: `sfx_reveal_<rarity>` x5 (`make_summon.py`), `Core/RevealAudio.cs`, `Sound.Reveal`,
  wired into DoSummon and the Mythical awakening; `SummonAudioTests`; clips in `laptop_review/audio/summon/`.
  **Owner GO 2026-12-05, as is (no level change)**; ships in the art stage after #122.
  The build-up before it (2026-12-27, owner: "a new opening animation full on sfx effects"): `sfx_open_<rarity>` x5 and
  two bursts (`make_opening.py`), to the seconds of `Core/StoneOpening.cs`. It replaces the charge of section 5, step 1:
  the build-up now grows with rarity on purpose, so a Legendary is known before the hero shows.
- `docs/sigilbound/standards/AUDIO_STANDARD.md` written (section 0's gap).
- Item 2 (UI family) built: `sfx_ui_*` x14 (`make_ui.py`), `Core/UiAudio.cs`; Ui.Button taps (3 variants), chips tick,
  Back falls, a disabled button answers with a soft deny; login (day 7 bigger), quests, achievements, arena week,
  essence exchange, training level-ups, gear upgrades and rank-ups have their own sounds; `UiAudioTests`; clips in
  `laptop_review/audio/ui/`. About 35 KB (perf's model). **Owner GO 2026-12-05, as is.** The battle victory coin is unchanged.
- APK allowance agreed with perf-devices (2026-12-05, PR #136, PerfBudgets.ApkPlan stage 3): **4.0 MB**, landing after
  rarity bands B1 + B2 (#93, #98) merge. Until then main's estimate stays <= 185.0 MB (about 0.9 MB of room after #119
  and #122), so the summon set (~0.21 MB) and the UI set (~0.15 MB) can go first; voices wait for B1 + B2. Over 4.0 MB:
  cut music layers first, then stream them through the download pipe. Runtime: at most 32 voices on High, 24 on
  Medium/Low (SBBUDGET audio=). The Tests~ "apk budget" line does not see audio (its "rest" is a fixed number), so
  each audio PR also quotes its own seconds x import quality figure; check the android job's real "APK:" line after
  the first audio merge (L080).
- Size model (perf-devices, PR #136 commit 323a4732, Core/AudioSize): seconds x channels x (32 + 64 x q) kbps / 8 x
  0.5636, fitted on build 848 (Unity's Vorbis q0.5 is about 36 kbps a channel, not the 64 used in section 8, which runs
  about 1.8x high). Section 8's 3.3-4.5 MB is probably 2-2.5 MB in the APK; the 4 MB allowance stays. Items 1 and 2
  (PR #138 and the UI PR) come to about 0.15 MB by this model. Once #136 is on main, quote its "apk budget" audio line.
- Live-ops event cues (live-ops planner, 2026-12-05): keys `music_event_hunt`, `music_event_rift`,
  `music_event_bossrush`, `music_event_titan_season`, `music_event_festival` are signed off; a missing file plays the
  normal music. They belong to item 5 as ~40 s layers over existing tracks (~0.25 MB each); post-launch ones may
  come through the download pipe. Hunt and festival first (launch day: Hunt 1 + Founders' Week).

## 0. Ground rules for every item

- **Mix, not file.** Every new sound is judged in a rendered mix (`sfx_render.py` for battle, a scripted screen render
  for UI/summon), as played (mono counts +3 dB, L274), on the decoded shipped file (L268, L269), never on the
  buffer before encoding.
- **Phone speaker first.** Each clip is made twice: full range, and through a phone-speaker model (mono sum, high-pass
  near 400 Hz, small-speaker resonance, limiter), so the owner hears what a phone plays. New tool: `phone_preview.py`
  in `unity/Tools~/audio/`. The owner's ear on a real phone is the final check.
- **Clips for the owner:** before/after MP3s in `laptop_review/audio/<item>/` with a README of one line per clip.
- **Sources:** code-made (numpy/scipy, like `sfx_ult.py`), or CC0 with a row in `unity/Assets/Resources/Audio/CREDITS.md`
  and a pinned fetch in `fetch_sources.sh`. Generated audio (AI voice or music) only if its licence gives the project
  clear ownership **and** the lead approves the tool first.
- **No clang band.** Stingers and UI keep 2-5 kHz under -9 dB of the file, as #119's ultimates do.
- **Levels** follow the bus table in MIXER.md (music -16 LUFS, beds -24, battle one-shots loudest 400 ms -13,
  stings -11, true peak under -1.6 dBTP). New rows for voice and UI are proposed in section 7.
- **Every sound has a visual cue** (UI standard). Nothing carries information by sound alone.

### Gap found while reading: AUDIO_STANDARD.md does not exist

Both PRs (Sound.cs, sfx_fix.py, CREDITS.md, the audio-designer agent, ORG.md) cite
`docs/sigilbound/standards/AUDIO_STANDARD.md` "section 2", but the file is on neither branch nor on main. The numbers
live only in MIXER.md, L273 and the code. **Proposed first commit of this lane:** write the one-page standard from those
agreed numbers (no new targets), plus the voice and UI rows below once the owner approves them.

## 1. What exists today (after #119 and #122)

| Moment | Today | Gap |
|---|---|---|
| Hits, swings, armour, crits, statuses | levelled, 3-5 variants, buses and voice limits (#119) | none |
| Ultimates | 5 element signatures (`sfx_ult_*`) | every hero of an element sounds the same at its biggest moment |
| Hero voice | none: no barks, efforts, hurts or deaths | **whole layer missing** |
| Summon reveal | one cue per pull by best rarity (`rare`/`epic`/`legendary`, else `confirm`), `Screens.cs:660` | no build-up, no per-card reveal, no Mythical tier, Common is the confirm blip |
| Buttons | one `tap` for every button (`Ui.cs:783`), two volumes | no back/tab/deny/toggle family |
| Rewards | `coin` for login, quests, achievements, arena weekly, victory | no difference between 50 gold and a Legendary shard |
| Level up / ascend | none on the hero screens (`victory` key plays `level_up.ogg` after battles) | silent upgrade loop |
| Login calendar claim | `coin` | no day-7 / milestone moment |
| Menu, map music | one `music_menu`, one `music_map` (+ act 2, boss) | same loop all day, every act |
| Titan | `music_titan` (ticks softened in #122), roar/slam/step/breath cues | theme is a loop, not a fight with phases |

Roster today: 159 heroes (34 Common, 50 Rare, 45 Epic, 29 Legendary, 1 Mythical: Ashmira, with forms).

## 2. Per-hero voice (barks and efforts), uniqueness rising with rarity

Mirrors the owner's rule for actions: the rarer the hero, the more its own.

| Rarity | Voice | Lines per set | Sets |
|---|---|---|---|
| Common (34) | shared sets by build: light/medium/heavy x two voice registers, plus beast and construct | attack effort x3, hurt x2, death x1 | 8 shared |
| Rare (50) | the shared sets, pitched and formant-shifted per hero (a seeded per-hero offset), plus element tint | same | 8 shared, 50 tints |
| Epic (45) | small families of 2-3 heroes with their own takes; adds an ultimate call | + ult call x1, victory x1 | ~16 |
| Legendary (29) | unique voice per hero, with a skill call and a personal victory line | + skill call x1, ult call x2, victory x1, summon intro x1 | 29 |
| Mythical (1+) | unique, with a line per form and a reveal line | + per form ult call, reveal x1 | 1 (+ forms) |

Runtime: a `Core/HeroVoice.cs` table (like `HeroArmour`) maps hero id to set, pitch and formant offsets; Tests~ asserts
every hero has a voice and that no two Legendaries share one. Mix rules: one voice at a time per side, never on more
than ~1 in 3 attacks (fatigue), always under the hit layer, its own `Voice` bus with a voice limit, ducked by ultimates.

**Sourcing is the main decision** (section 10, second question). Recommended: CC0 recorded efforts (non-verbal grunts,
breaths, shouts; no words, so no localisation) processed per hero, with code-made creature/construct voices.
Fallback: fully code-made stylised vocal synthesis (formant synthesis; reads as "creature", weaker for human heroes).

## 3. Per-hero ultimate stings beyond the five elements

| Rarity | Ultimate sound |
|---|---|
| Common, Rare | the element signature (#119), unchanged |
| Epic | element signature + a short personal tag (0.3-0.6 s motif: weapon or theme sound) layered on the bloom |
| Legendary | a unique signature built on the element's shape and timing (0.45 s swell, bloom at the contact), with the hero's motif (Seraphine's bell, Ulfgar's storm, Vaelith's pyre roar) |
| Mythical | unique per form, longer tail, takes the music duck to -10 dB like a sting |

All code-made in `sfx_ult.py`'s style (project-owned, no third-party material), mono where the stereo adds nothing.
Same timing contract as #119 so animation sync (one frame, animation standard) holds.

## 4. UI sounds

- **Button family:** primary tap, ghost/secondary tap, back, tab switch, toggle on/off, deny (disabled or not
  enough currency). Soft, short (under 120 ms), warm, no clang band; 3 variants with jitter for the frequent ones.
- **Rewards by size:** small (gold), medium (gems, shards), large (hero shard, Legendary item), each a different
  shape; a counter tick for rolling numbers with a rate limit.
- **Level up, ascend, star up:** a rising chime that grows with the step; a bigger one for a rarity or star milestone.
- **Login calendar:** day claim (stamp + small reward), day 7 / milestone claim (bigger flourish), missed-day soft
  tone.
- **Quest complete, achievement, arena weekly:** one family, medium size.

## 5. Summon and gacha reveal fanfare by rarity

The headline moment of a hero collector. Structure (a timeline cue on `PlayCue`, like Hell's Puzzle, L055):
1. **Charge** (replaced 2026-12-27 by the stone breaking open, 1.75 s to 3.6 s by rarity, `Core/StoneOpening.cs`): the same for every pull, so the result is not given away early; a 10-pull charges once.
2. **Tell** (0.3 s): rarity is hinted (Rare: a bright lift; Epic: a deeper swell; Legendary: the swell breaks into a
   choir-like chord; Mythical: everything stops for a beat, then the Orchard motif).
3. **Reveal** per card: Common a soft pop, Rare a chime, Epic a chord, Legendary a fanfare hit with a tail, Mythical a
   full stinger (Orchard motif) that ducks music to -10 dB.
4. **Hero voice:** Legendaries and Mythicals say their summon intro (section 2) after the reveal.

10-pull: cards reveal on a beat grid; only the highest-rarity card gets the full fanfare, the rest get their short
reveal, so it never stacks into noise (the L273 lesson: layers sum).

## 6. Music variations and the Titan pass

- **Menu (Home):** follow #122's day/dusk/night beds with matching music. To save APK space, do it as **layers over
  the existing menu loop** (a sparse night stem, a warm dusk stem) that crossfade in, not three full tracks.
- **Map:** one variation per act (act 1 = today's `music_map`, act 2 a variant in the act's key and instruments),
  again as layers where possible.
- **Titan theme pass:** turn the loop into phases that follow the fight: intro (arrival, roar), main loop, a
  "below half health" intensity layer, and a victory/defeat outro. Built in `make_music2.py` like #122's Act 2 fix
  (composition fixes go in the generator, L271).

## 7. Proposed new standard rows (for AUDIO_STANDARD.md)

| Bus / class | Target (as played) | Notes |
|---|---|---|
| Voice (barks) | loudest 400 ms -16 LUFS | 3 dB under hits; mono 22.05 kHz |
| UI taps | loudest 400 ms -20 LUFS | quiet, frequent |
| UI rewards, level up | -15 LUFS | |
| Summon reveal, Legendary/Mythical stingers | -11 LUFS (the stings row) | hold the -10 dB music duck |

## 8. APK budget

Budget: 182.6 of 190 MB used (7.4 MB left for everyone). Estimates at the import qualities (L269: seconds x quality,
not source bytes); sizes to be agreed with the "Performance, devices and APK budget" session before any merge.

| Item | Estimate | How it stays small |
|---|---|---|
| Voice, all rarities | 1.2-1.8 MB | mono 22.05 kHz, short lines, shared Common/Rare sets |
| Per-hero ult stings (29 L + Mythical + 45 Epic tags) | 0.5-0.7 MB | mono where possible, Epic tags under 0.6 s |
| UI set | ~0.15 MB | very short mono |
| Summon fanfare | ~0.25 MB | one shared charge, short reveals |
| Menu/map music layers | 0.8-1.2 MB | stems over existing loops, not new full tracks |
| Titan phases | ~0.4 MB net | reuse the current loop as the main phase |
| **Total** | **~3.3-4.5 MB** | ask perf for a 4 MB audio allowance; cut the music layers first if short |

## 9. Order of work and how it ships

Branch: stacked on #122 (`audio/scene-ambience-music`) until #119 and #122 merge, then rebased on main. One PR per
owner-approved item, so each lands in its own release-train stage. Lesson ids: #119 and #122 both used L164-L166, so
one of them will renumber at merge; this lane takes the next free id after both land and renumbers at rebase.

Per item: design the sounds, render before/after and phone-speaker MP3 clips, measure (BS.1770, true peak, clang band,
mix render), send the lead the clips with one line each, the owner listens, then code + tests (`prepare-models`,
Tests~ "All checks passed.", CompileCheck 0 errors), push this branch only; the lead or Release Captain dispatches the
build and the smoke tour proves it in the real game (L004).

## 10. The top 5 for the owner to pick from

1. **Summon reveal fanfare by rarity** (incl. Mythical): biggest emotional payoff for the least size (~0.25 MB).
2. **UI sound family** (buttons, rewards by size, level up, calendar claim): heard every few seconds (~0.15 MB).
3. **Hero voices by rarity**: the largest missing layer; needs the sourcing decision first (~1.5 MB).
4. **Per-hero ultimate stings** for the 29 Legendaries and Ashmira, Epic tags after (~0.6 MB).
5. **Music variations and the Titan pass**: Home day/dusk/night music layers, a map variant per act, a phased Titan
   fight (~1.5 MB).

Owner questions with these options:
- Which items first (recommended order: 1, 2, 4, 3, 5)?
- Voice sourcing: CC0 recorded efforts processed per hero (recommended), code-made stylised voices only, or a generated
  voice tool (needs the lead's licence approval first)?
