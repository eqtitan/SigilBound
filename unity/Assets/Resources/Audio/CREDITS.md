# Audio credits

All audio here is **CC0 1.0** (public domain). Credit isn't required; we give it anyway.

- **Sound effects** (`*.ogg`): from **Kenney** sound packs. Each archive's License.txt
  reads "Creative Commons Zero, CC0".
  - Impact Sounds: https://kenney.nl/assets/impact-sounds
  - Interface Sounds: https://kenney.nl/assets/interface-sounds
  - RPG Audio: https://kenney.nl/assets/rpg-audio
  - Sci-fi Sounds: https://kenney.nl/assets/sci-fi-sounds
  - Digital Audio: https://kenney.nl/assets/digital-audio
- **Battle music** (`music_battle.ogg`): "Battle Theme A" by **cynicmusic**,
  https://opengameart.org/content/battle-theme-a (the page lists CC0). **Edited for the game**: the
  original fades out at its end, so it is cut to a seamless 24-bar loop (3.80 s to 82.71 s of the
  original, on the downbeat; the material after the end point crossfaded into the start over 120 ms),
  loudness matched and re-encoded as Ogg Vorbis by `unity/Tools~/audio/loop_battle.py`. The web build
  still ships the unedited `battle_theme.mp3`.

Taken from the CC0 npm package `@netforge/asset-library-files` 0.2.0, whose NOTICE lists
the sources above.

## Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`)

The battle one-shots (`sfx_swing_*`, `sfx_hit_*`, `sfx_armour_*`, `sfx_cast_*`, `sfx_crit`, `sfx_kill`,
`sfx_downed`, `sfx_arrow`, the statuses and every `sfx_titan_*` but `sfx_titan_bolt` (below), `sfx_earthsplit`, `sfx_meteor`, with
their `_2`.. variants) and the ambience beds (`amb_*.ogg`) are designed by `make_real.py`: CC0 recordings
layered, pitched, filtered and re-mixed with code-made layers (modal plate/bell synthesis, granular
rattles, debris and ember crackle, a formant-filtered growl, fire and bubble synthesis, generated
stereo reverbs). Every source below was checked for a CC0 licence file; `fetch_sources.sh` pins each
one to the commit it was checked at.

| Source | Author | Licence | Used for | Fetched from |
|---|---|---|---|---|
| Impact Sounds 1.0 (impactMetal, impactPlate, impactPunch, impactSoft, impactMining, impactTin, impactWood, impactBell, impactGlass, impactGeneric) | Kenney (kenney.nl) | CC0 1.0 | weapon impacts, armour clangs, Titan stomps, debris | github.com/iree-gd/iree.gd `sample/assets/audio/impact` @ 9db7d70 |
| RPG Audio (knifeSlice, chop, drawKnife, metalClick, metalLatch, metalPot, handleCoins, dropLeather, handleSmallLeather, cloth, beltHandle) | Kenney | CC0 1.0 (License.txt in the folder) | blade cuts, dagger scrapes, mail jingle, chain rattle, plate grind, leather and cloth | github.com/Nazarwadim/School-Hooligan `assets/kenney_rpgaudio` @ 940d8fa |
| Sci-fi Sounds (CrunchBlast, ThrusterFire) | Kenney, via TIB Sound Library | CC0 1.0 (LICENSE) | Earthsplitter blast, the body of Heartfire Torrent | github.com/ignition-bench/sound-library @ 2573312 |
| sfx-kit (whooshes, reverse whooshes, impacts, booms, bass rumbles, cinematic slams, thunder) | sfx-kit contributors | CC0 1.0 (LICENSE; physically modelled, no recordings) | swings, arrow flight, Titan rumble and slams, distant thunder | github.com/wyzowl/sfx-kit @ 92780e7 |
| Ambient beds `scene_*.ogg`: rain (Ylmir), thunder and water (rubberduck), wind (Luke.RUSTLTD), forest (TinyWorlds), birds (isaiah658), crickets (Wolfgang_), waves (RandomMind), fireplace (PagDev), cicadas (Siobhan Leachman) | as named; mixes by the Ciallo-Reader project | CC0 1.0 (each verified on its own OpenGameArt / Wikimedia page, listed in that folder's CREDITS.md) | the recorded part of every `amb_*` bed except the Titan caldera | github.com/roxycon-dev/Ciallo-Reader `app/src/main/assets/ambient` @ a9c3baa |

The designed results are project work built only from CC0 material.

### Boss-lair set-pieces (`sfx_lair_*`, `unity/Tools~/audio/make_lairs.py`)

The landmark sounds of the boss lairs (bell, mill wheel, pyre, lighthouse beam, lantern snuff, lightning,
glass chimes, cavern drip, the shard pulse and the lair reveal swell) are made the same way from the same pinned CC0 sources: Kenney Impact Sounds
(impactBell, impactMetal, impactWood, impactGlass), Kenney RPG Audio (creak), Kenney Sci-fi (ThrusterFire)
and sfx-kit (whooshes, reverse whooshes, cinematic thunder, soft booms), with modal bell and glass synthesis, fire,
bubble and wind synthesis, a formant-filtered choir pad and generated stereo halls.

## Procedural sounds and music (made for Sigilbound)

`music_boss.ogg` (boss stages), `music_act2.ogg` (act 2 battles) and `music_map.ogg` (campaign map) are
composed and synthesized in code by `unity/Tools~/audio/make_music2.py`: stereo, no samples, no
third-party material. Their tonal balance is matched by EQ to the CC0 battle theme above (a measurement
of its band levels, not any of its audio).

The interface and summon sounds (`sfx_tap`, `sfx_confirm`, `sfx_reward`, `sfx_summon_*`) and `music_*.ogg`
are synthesized from scratch by `unity/Tools~/audio/make_sfx.py` and `make_music.py` (numpy, encoded with
ffmpeg/libvorbis): no samples, no third-party material; they belong to the project. Re-run the scripts
to regenerate them.

`sfx_hells_puzzle.ogg` (Hell's Puzzle's unfold, chains, crush and price on one cue) is synthesized from scratch by
`unity/Tools~/audio/make_puzzle.py` (numpy, ffmpeg/libvorbis): modal metal, filtered noise, a formant-filtered breath
standing in for the whispered line (a placeholder, no voice recording, no text-to-speech); no samples, no third-party
material.

`sfx_titan_bolt.ogg`, `_2`, `_3` (the storm bolt's own crack and impact, 2026-12-19) are synthesized from scratch by
`unity/Tools~/audio/make_bolt.py` (numpy, scipy, libsndfile/Vorbis): an N-wave snap, filtered noise bursts and crackle, a
pitch-dropping sine thump and a filtered-noise rumble; no samples, no third-party material, no paid generation.

## Scene ambience and music (2026-12-04 pass, `unity/Tools~/audio/scene_audio.py`)

Every `amb_*.ogg` and `music_*.ogg` was re-processed from the files above (owner feedback: the audio sounded harsh):
levelled to the audio standard (music -16 LUFS, beds -24 LUFS, true peak limited), harsh presence tamed by EQ, loop
seams closed, mechanical ticks softened. No new third-party material was added. The new beds (`amb_canyon`, `amb_ruins`,
`amb_crystal`, `amb_glass`, `amb_harbor`, `amb_moor`, `amb_fen`, `amb_crag`, `amb_forest_night`, `amb_meadow_night`,
`amb_home_day`, `amb_home_dusk`, `amb_home_night`) and the positional loops (`amb_pt_fire`, `amb_pt_water`) are designed
from the shipped CC0 beds above (the Ciallo-Reader CC0 field recordings as mixed by `make_real.py`) plus code-made layers
(wind, crickets, frogs, wood creaks, water slaps, distant bells, singing glass, crystal glints, far thunder; numpy, no
samples). `music_battle.ogg` remains "Battle Theme A" by cynicmusic (CC0), only re-levelled. The project music stays
project music.

## Combat and effects pass (2026-12-04, `unity/Tools~/audio/sfx_fix.py`, `sfx_ult.py`)

The owner heard the fights as "pots and pans banging together". The combat and effects files above (hits, armour,
crits, swings, casts, statuses, deaths, UI and rewards, and the true peak of the Titan and lair set-pieces) were
re-processed from the files as they stood at main 872d6aaf by `sfx_fix.py`: the ringing plate and bell partials
notched after the strike, the 2-5 kHz clang band turned down on the metal layers, shorter armour and crit tails,
mono for the short one-shots, levels to `docs/sigilbound/standards/AUDIO_STANDARD.md` and a true-peak limiter. No new
outside material: the same CC0 sources, the same credit rows. `hit.ogg` was dropped (the "hit" cue plays the
`sfx_hit_unarmed` set).

The ultimate signatures `sfx_ult_flame`, `sfx_ult_tide`, `sfx_ult_gale`, `sfx_ult_light` and `sfx_ult_shadow` are
synthesized from scratch by `sfx_ult.py` (numpy and scipy noise, sines, saws and filters, encoded with libsndfile):
no samples, no third-party material; they belong to the project. Measurements of every shipped file:
`unity/Tools~/audio/sfx-loudness.csv` (checked by `Tests~/SfxLoudnessTests.cs`).

## Summon reveal fanfares (2026-12-05, `unity/Tools~/audio/make_summon.py`)

`sfx_reveal_common`, `sfx_reveal_rare`, `sfx_reveal_epic`, `sfx_reveal_legendary` and `sfx_reveal_mythical` are
synthesized from scratch in numpy/scipy (sines, saws, filtered noise, a generated stereo reverb). No samples or
third-party material: project work.

## A summon stone breaking open (2026-12-27, `unity/Tools~/audio/make_opening.py`)

`sfx_open_common`, `sfx_open_rare`, `sfx_open_epic`, `sfx_open_legendary`, `sfx_open_mythical`, `sfx_open_burst` and
`sfx_open_burst_big` are synthesized from scratch in numpy/scipy with the voices of `make_summon.py`. No samples or
third-party material: project work.

## UI sound family (2026-12-05, `unity/Tools~/audio/make_ui.py`)

The `sfx_ui_*` files (taps, Back, toggles, deny, rewards by size, level and rank up, the login claim) are synthesized
from scratch in numpy/scipy with the voices of `make_summon.py`. No samples or third-party material: project work.

## Per-hero ultimate signatures (2026-12-05, `unity/Tools~/audio/make_hero_ults.py`)

The per-hero ultimate signatures (`sfx_ult_<hero>`: the Legendaries and Ashmira's two forms, 2026-12-05) are made by
`make_hero_ults.py` from the element signatures above plus motifs synthesized with `make_summon.py`'s voices. No samples
or third-party material: project work. Ashmira's transformation (`sfx_transform_ashmira`, `make_hero_ults.py transforms`)
is made the same way.

## Ashmira's spells (2026-12-24, `unity/Tools~/audio/make_ashmira.py`)

The `sfx_ash_*` files (a wind-up and a blow for each of her six spells, one foe catching fire, and the three parts of her finishing move) are made with the voices of
`make_summon.py` and `make_hero_ults.py`, layered with CC0 recordings from the packs `fetch_sources.sh` pins: sfx-kit (booms, slams,
whooshes), Kenney RPG Audio and Impact Sounds, and the CC0 campfire of the ambient pack. All CC0 1.0.

## Ashmira's voice (2026-12-24, `unity/Tools~/audio/make_ashmira_voice.py`)

`sfx_ash_say_0..3` are her finishing move's lines ("Not again!", "Look at me.", "Only me.", "One kiss. Goodbye."): a synthetic voice, not a
recording of an actor. Model Kokoro-82M v1.0 by hexgrad, voice `af_heart`, https://huggingface.co/hexgrad/Kokoro-82M (revision
f3ff3571791e39611d31c381e3a41a3af07b4987), Apache License 2.0. Edited for the game: a harder first line, the other three turned into a whisper.

## Arena life sounds (2026-12-26, `unity/Tools~/audio/make_life.py`)

The `sfx_life_*` calls (gulls, a far hawk, crab clicks, frogs, an ember salamander's hiss, crows, songbirds and an owl) are
synthesized from scratch in numpy/scipy with `make_summon.py`'s helpers. No samples or third-party material: project work.

## Coverage (checked by `Tests~/CreditsTests.cs`)

Every shipped sound falls under a row (the rules are in `public/game/models/CREDITS.md`, "Coverage"): Files are paths
under `unity/Assets/`, Section a heading of this file, Credit the line on the in-game Licences page.

| Files | Section | Credit |
|---|---|---|
| `Resources/Audio/coin.ogg` | Audio credits | Kenney sound packs (CC0 1.0) |
| `Resources/Audio/hurt.ogg` | Audio credits | Kenney sound packs (CC0 1.0) |
| `Resources/Audio/big_kill.ogg` | Audio credits | Kenney sound packs (CC0 1.0) |
| `Resources/Audio/level_up.ogg` | Audio credits | Kenney sound packs (CC0 1.0) |
| `Resources/Audio/music_battle.ogg` | Audio credits | "Battle Theme A" by cynicmusic (CC0 1.0) |
| `Resources/Audio/amb_*.ogg` | Scene ambience and music (2026-12-04 pass, `unity/Tools~/audio/scene_audio.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_swing_*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_hit_*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_armour_*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_cast_*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_crit*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_kill*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_downed*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_arrow*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_buff*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_debuff*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_heal*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_poison*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_shield*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_stun*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_titan_*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_earthsplit*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_meteor*.ogg` | Battle sounds and ambience (2026-11-26 pass, `unity/Tools~/audio/make_real.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_lair_*.ogg` | Boss-lair set-pieces (`sfx_lair_*`, `unity/Tools~/audio/make_lairs.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/music_act2.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/music_boss.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/music_map.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/music_menu.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/music_titan.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/music_victory.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_tap*.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_confirm*.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_reward*.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_summon_*.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_life_*.ogg` | Arena life sounds (2026-12-26, `unity/Tools~/audio/make_life.py`) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_reveal_*.ogg` | Summon reveal fanfares (2026-12-05, `unity/Tools~/audio/make_summon.py`) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_open_*.ogg` | A summon stone breaking open (2026-12-27, `unity/Tools~/audio/make_opening.py`) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_ui_*.ogg` | UI sound family (2026-12-05, `unity/Tools~/audio/make_ui.py`) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_hells_puzzle.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_titan_bolt*.ogg` | Procedural sounds and music (made for Sigilbound) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_transform_*.ogg` | Per-hero ultimate signatures (2026-12-05, `unity/Tools~/audio/make_hero_ults.py`) | Sigilbound (project music and sound) |
| `Resources/Audio/sfx_ash_wind_*.ogg` | Ashmira's spells (2026-12-24, `unity/Tools~/audio/make_ashmira.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_ash_land_*.ogg` | Ashmira's spells (2026-12-24, `unity/Tools~/audio/make_ashmira.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_ash_hit.ogg` | Ashmira's spells (2026-12-24, `unity/Tools~/audio/make_ashmira.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_ash_fin_*.ogg` | Ashmira's spells (2026-12-24, `unity/Tools~/audio/make_ashmira.py`) | Battle sounds designed from CC0 recordings by Kenney, sfx-kit contributors and OpenGameArt authors (CC0 1.0) |
| `Resources/Audio/sfx_ash_say_*.ogg` | Ashmira's voice (2026-12-24, `unity/Tools~/audio/make_ashmira_voice.py`) | Ashmira's voice: made with Kokoro-82M by hexgrad (Apache 2.0): https://huggingface.co/hexgrad/Kokoro-82M |
| `Resources/Audio/sfx_ult_*.ogg` | Combat and effects pass (2026-12-04, `unity/Tools~/audio/sfx_fix.py`, `sfx_ult.py`) | Sigilbound (project music and sound) |
