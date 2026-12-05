# Audio standard (one page)

Written 2026-12-05 by the audio director from the numbers the two approved audio passes already use and test
(#119 combat: `Tools~/audio/sfx_fix.py`, `Tests~/SfxLoudnessTests.cs`; #122 scene: `Tools~/audio/scene_audio.py`,
`Tests~/SceneAudioTests.cs`, `docs/sigilbound/audio/MIXER.md`). Both cite "AUDIO_STANDARD section 2", which had never
been committed. Nothing here is a new target except the summon row (section 2, last line). The owner's ear on a phone is
the final check for every sound.

## 1. Rules for every sound

- **Measure what ships:** the decoded Ogg file, never the buffer before encoding (L165, L166 in #122).
- **As played:** loudness per ITU-R BS.1770-4. A mono file counts +3 dB, because Unity plays it on both speakers
  (`sfx_measure.read`, L165 in #119).
- **Judge the mix, not just the file:** layers that start on the same sample add up. A new layer on every hit needs a mix
  render (`sfx_render.py`) before it merges (L164 in #119).
- **Phone speaker:** check every clip through the phone model as well (`summon_clips.phone_speaker`: mono, nothing under
  about 400 Hz). Energy under 130 Hz spends loudness that a phone never plays.
- **No clang band:** metal and bell layers keep 2-5 kHz at least 9 dB under the file, with no long tonal ring in that band.
- **Sources:** code-made, or CC0 with a credit row (`unity/Assets/Resources/Audio/CREDITS.md`, `CreditsTests`).
  Generated audio only if its licence is clean and the lead approves the tool first.
- **Every sound has a visual cue** (UI standard): nothing is told by sound alone.

## 2. Levels per class (loudest 400 ms or integrated, as played)

| Class | Files | Target | True peak (decoded) |
|---|---|---|---|
| Music loops | `music_*` (not the victory sting) | -16 LUFS integrated, +-1 | <= -1 dBTP |
| Ambience beds, positional loops | `amb_*`, `amb_pt_*` | -24 LUFS integrated, +-2 | <= -3 dBTP |
| Battle one-shots (hits, armour, swings, casts, statuses, deaths, crits) | `sfx_hit_*`, `sfx_armour_*`, `sfx_swing_*`, ... | loudest 400 ms -13 LUFS, +-2; heavier weapons louder | <= -1 dBTP |
| Stings, set-pieces, ultimates | `sfx_ult_*`, `sfx_titan_*`, `sfx_lair_*`, `music_victory`, ... | loudest 400 ms -11 LUFS, +-2 | <= -1 dBTP |
| UI taps, confirms, rewards | `sfx_tap`, `sfx_confirm`, `sfx_reward`, `coin`, `level_up`; the `sfx_ui_*` family | taps, Back, toggles, deny: loudest 400 ms -20 LUFS, +-2; rewards, level and rank up, login claims rise with what they give from -19 to -16, never over -15; audible on a phone (within 3 dB) | <= -6 dBTP |
| Summon reveals | `sfx_reveal_<rarity>` | rising by rarity inside the stings row: -13.2, -11.8, -10.6, -10.1, -9.5 (+-0.5); louder and longer each step, on a phone speaker too | <= -1 dBTP |

## 3. The mixer (code, no AudioMixer asset; details in MIXER.md)

- Music plays at 0.55 of its slider, ambience at 0.6 of the effects slider.
- Combat voices duck the music automatically: 0 dB for one voice, -3 dB at two, down to -5 dB at six or more.
- Held ducks: ultimates -8 dB, stings -10 dB; summon reveals -3 (Rare), -6 (Epic), -10 (Legendary, Mythical)
  while they ring (`Core/RevealAudio`). The deepest wins. Ambience takes half the duck. Attack 40 dB/s, release 8 dB/s.
- Effects: voice and per-beat limits, priorities, 1/sqrt(n) on a shared beat, pitch and volume jitter on frequent
  sounds (3 or more variants). Composed cues (reveals, stings) play without jitter.

## 4. Timing and variety

- A hit sound starts within one frame of the contact (60 fps), with the sparks and the number (animation standard).
- Frequent sounds have 3 or more variants, rotated without an immediate repeat.
- Loops are seamless: no step at the wrap, no change of texture (2.5x the file's own window-to-window change at most).

## 5. Size

Budget APK audio by seconds x import quality, not source bytes (L166 in #122): Vorbis 0.5 for `sfx_*`, 0.45 for music,
0.35 at 24 kHz for beds. The remaining audio plan asks for 4 MB in total (AUDIO_PLAN section 8), agreed with the
"Performance, devices and APK budget" session before each merge.
