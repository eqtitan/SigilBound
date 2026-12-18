# Audio standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01 ("match or exceed AAA studio standards"); written 2026-12-02 per the principal review. Pillar 3,
*fights you can feel*, is mostly carried by sound. Loudness follows ITU-R BS.1770-4 (K-weighted LUFS, true peak in dBTP) and
the Sony ASWG-R001 target for portable devices (-18 LUFS integrated, +-2 LU, true peak -1 dBTP), the published loudness
practice most console and mobile studios follow. **[gate]** marks a rule that blocks a merge or release; "(proposed)" marks a
rule that would change game behaviour or add a CI gate and waits for the owner. Baseline: `audits/AUDIO_AUDIT.md`.

## 1. Every moment has a sound

- The moment list in `audits/AUDIO_AUDIT.md` section 1 is the contract: battle (swing or cast, contact, armour answer, crit,
  status, death, ally down, victory, defeat), Titan and lair set-pieces, summon by rarity, rewards and claims, upgrades,
  every button, screen music and arena ambience. A new feature adds its moments to that list in the same PR.
- Every name the code plays exists and every file the tables name ships (`Tests~/SoundTests.cs`). **[gate]**
- No moment plays silence by accident and no file ships that nothing plays (proposed: SoundTests also fails on an unplayed
  `Sound.Files` entry).

## 2. Loudness per bus

There is one effects bus, one music bus and one ambience bus (`Client/Sound.cs`; sliders in Settings). Files are normalised
per bus so the in-game gains (music 0.55 x slider, ambience 0.6 x effects slider) do the mixing.

| Bus | File target | True peak | Within a variant set |
|---|---|---|---|
| Music loops | -16 LUFS integrated, +-1 | <= -1 dBTP | - |
| Ambience beds | -24 LUFS integrated, +-2 | <= -3 dBTP | - |
| Battle one-shots (swing, hit, armour, cast, status) | loudest 400 ms -13 LUFS, +-2; heavier weapons louder, never quieter, than light ones | <= -1 dBTP | <= 2 LU spread |
| Stings, summons, Titan and lair set-pieces | loudest 400 ms -11 LUFS, +-2 | <= -1 dBTP | <= 2 LU |
| UI (tap, confirm, claim) | loudest 400 ms -20 LUFS, +-2 | <= -6 dBTP | - |

- The whole mix, as heard at the default sliders over a 3-minute battle capture: **-18 LUFS integrated +-2, true peak
  <= -1 dBTP** (ASWG-R001 portable). Battle, boss and Titan music land within 2 LU of each other as heard.
- Measured with `audits/loudness.py` (BS.1770-4, validated on a reference sine) or `ffmpeg -af ebur128=peak=true`. The table
  is checked on every new or edited sound file (proposed: a Tests~ check over a committed measurement CSV, allowlist that only
  shrinks; then **[gate]**).

## 3. Variety without randomness you notice

- Any sound that can play more than 5 times a battle has **at least 3 variants** (4 for hits and swings), rotated without an
  immediate repeat, plus pitch jitter of +-4-8% (`Sound.Play` jitter 0.05-0.06 today). Variants differ in transient and tail,
  not only in pitch.
- Heavy and huge bodies play lower (`rate` < 1); a crit is a layer on top, not a louder copy.

## 4. Sound on the contact frame (pillar 3)

- The hit sound starts on the frame the impact event fires, with the sparks, number and shake (ANIMATION_STANDARD 1,
  **[test: event times]**). No hit sound is ever scheduled by a fixed delay.
- Output latency on the reference phone is measured and stays under 50 ms from contact frame to speaker (proposed: a phone
  check line using a loopback or high-speed video), so the one-frame rule holds at the ear, not only in code.
- At 2x/3x speed, overlapping hits keep their transients: voice limits and priorities so a crit or a death is never stolen
  by a swing (16 effect voices today).

## 5. Sources and credits

- Every shipped audio file has a CREDITS row with source, author, licence and the commit or page it was checked at, and a
  line on the in-game Licences page (`Tests~/CreditsTests.cs`, L007). **[gate]**
- Only CC0 or project-made material; generated sounds name the script that makes them and stay reproducible from it.
- No sound, motif or voice that imitates another game's identity (pillar 5, original world).

## 6. The owner's ear

- Every build that changes sound goes through the phone check's **Sound** line (`docs/sigilbound/qa/PHONE_CHECK.md`):
  crackles, cut-outs, music too loud or quiet, wrong moment. The owner's ear on the S26+ is the final verdict; a "too loud",
  "too quiet" or "wrong" note re-opens the change, whatever the meter says. (proposed: **[gate before a store release]**)
- Listened to on the phone speaker and on headphones, at the default sliders, with Background sound muted and on.

## 7. Additions from the 2026-12-05 audio passes (#119, #122 and the audio director's PRs)

These rows were written against the same numbers while this file was being added on main; they extend sections 2 and 6.
- **Measure what ships:** the decoded Ogg, never the buffer before encoding; a mono file counts +3 dB, because it plays from
  both speakers (sfx_measure.read).
- **Judge the mix, not just the file:** layers starting on the same sample add up. A new layer on every hit needs a mix render
  (`unity/Tools~/audio/sfx_render.py`) before it merges.
- **Phone speaker:** every clip is also checked through the phone model (`summon_clips.phone_speaker`: mono, nothing under
  ~400 Hz). Energy under 130 Hz spends loudness a phone never plays; a ladder of sizes (summon reveals) must rise on the
  phone too, and UI sounds stay within 3 dB of their full-range loudness there.
- **No clang band:** metal and bell layers keep 2-5 kHz at least 9 dB under the file.
- **Summon reveals** (`sfx_reveal_<rarity>`): rising by rarity inside the stings row, -13.2 / -11.8 / -10.6 / -10.1 / -9.5
  LUFS loudest 400 ms (+-0.5), louder and longer each step; music held down -3/-6/-10/-10 dB (`Core/RevealAudio`).
- **UI family** (`sfx_ui_*`): taps, Back, toggles and the deny at -20 +-2; rewards, level and rank up and login claims rise
  with what they give from -19 to -16, never over -15; <= -6 dBTP (`Core/UiAudio`).
- **Hero ultimates** (`sfx_ult_<hero>`): -11 +-1 like the element signatures, no weaker on a phone than the element's, at
  least 5 dB (fingerprint distance) from the element's and every other hero's; they bloom on the clip's blow
  (`Core/UltAudio.Wait`), and a melee whoosh peaks just before the strike's contact (`Core/StrikeAudio`).
- **Creatures** (`sfx_life_*`): -22 to -28 LUFS loudest, inside the -24 LUFS beds (`Core/CritterAudio`).
- **Import quality** (owner decision audio-quality, 2026-12-05): 0.35 for everything except the most-heard short sounds
  (hits, armour, crits, swings, casts, statuses, deaths, arrows, UI, summon reveals at 0.5) and the Home theme (0.45):
  `Core/AudioQuality`. Size: seconds x import quality, not source bytes (`Core/AudioSize`).
