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
