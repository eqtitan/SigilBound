# Audio baseline audit (2026-12-02, main 13c0329b)

Against `../AUDIO_STANDARD.md`. Sources read: `unity/Assets/Sigilbound/Client/Sound.cs`, every `Sound.I?.` call in
`Client/`, `Editor/Audio/AudioImportRules.cs`, `Tests~/SoundTests.cs`, `Resources/Audio/CREDITS.md`.
Measurement: all 207 `.ogg` files in `unity/Assets/Resources/Audio` (what the APK ships) with `loudness.py` (BS.1770-4 in
Blender's audio module; ffmpeg is not installed on the laptop). Raw numbers: `audio-loudness-2026-12-01.csv`.
"Loudest" is the loudest 400 ms window (whole file for files under 400 ms). "Heard" applies the default in-game gain
(music 0.6 x 0.55 = -9.6 dB, ambience 0.8 x 0.6 = -6.4 dB); it ignores summing, so treat it as a guide.

## 1. Moments and what plays now

| Moment | Plays now | Verdict |
|---|---|---|
| Wind-up / swing | `swing_<weapon>` (7 families, 3-4 variants), casters `cast_<element>` (5 x 4) | covered |
| Contact | `hit_<weapon>` (8 x 4) + `armour_<class>` (4-5 variants, weighted by weapon) + `crit` layer | covered; fired in `ShowEvents` on the clip's impact event (BattleController 745, 831) |
| No-source damage | `hit.ogg` / `crit` | `hit.ogg` is a single 0.16 s file, no variants |
| Status applied | stun, poison/burn, shield, buff, debuff (3 variants each) | covered; DoT ticks are silent |
| Death / ally down | `kill` / `downed` (3 each) | covered |
| Titan | roar, step, slam, swing, breath, earthsplit, meteor, the storm bolt's crack and impact (`titanBolt`, 2026-12-19) | covered |
| Boss lairs | 10 `lair*` set-pieces + `lairReveal`, Hell's Puzzle cue | covered |
| Victory | `music_victory` sting (+ `bigKill`, `coin` for the Titan) | covered |
| Defeat | `downed` at rate 0.8 | reused, no defeat sting |
| Summon | `cast` + rarity cue (rare / epic / legendary / confirm) | covered |
| Claims (quest, login, achievement) | `coin` | covered, one file for every claim |
| Skill up | `buff` | reused |
| Gear upgrade, hero level-up, rank-up, release | none found | **gap** |
| Ultimate ready / ultimate cast | none distinct (normal cast) | **gap** (pillar 3) |
| Every button | `tap` (Ui.cs 754) | covered; no back or error sound |
| Not enough currency / locked | none | **gap** |
| Music | menu, map, battle, act 2, boss, Titan, victory | covered; 7 tracks |
| Ambience | 8 beds across 17 themes + caldera | covered |
| Unplayed entries | `hurt`, `reward`, `victory` (`level_up.ogg`) are in `Sound.Files` but nothing plays them | **gap** (dead files) |

## 2. Loudness (207 files)

| Group | Files | Integrated LUFS | Loudest 400 ms | True peak dBTP |
|---|---|---|---|---|
| Music loops | 6 | -20.7 .. -10.7 | -17.5 .. -7.7 | -7.0 .. +0.1 |
| Ambience beds | 8 | -26.7 .. -17.5 | -22.1 .. -12.2 | -7.4 .. -2.7 |
| Hits (`sfx_hit_*`) | 32 | -18.1 .. -9.2 | -15.5 .. -8.7 | -2.1 .. +1.3 |
| Swings | 27 | -19.8 .. -14.1 | -17.6 .. -11.1 | -4.5 .. +1.4 |
| Armour | 18 | -22.7 .. -16.4 | -17.2 .. -13.7 | -4.1 .. +0.2 |
| Casts | 20 | -21.2 .. -13.6 | -17.2 .. -10.4 | -5.6 .. -0.9 |
| Titan | 17 | -23.3 .. -11.7 | -14.9 .. -9.2 | -2.0 .. +0.3 |
| Lair set-pieces | 30 | -26.1 .. -13.0 | -19.8 .. -10.7 | -7.9 .. **+4.2** |
| UI (tap, confirm) | 2 | - | -23.8, -20.3 | -14.9, -12.7 |

Findings:
- **True peak:** 63 of 207 files are above -1 dBTP and 29 above 0 dBTP (they clip when decoded at full gain). Worst:
  `sfx_lair_thunder` +4.2, `sfx_lair_thunder_2` +2.0, `sfx_hit_daggers` +1.3, `sfx_swing_*` up to +1.4, `coin` +1.0, and
  `music_battle` / `music_boss` +0.1.
- **Weight is upside down:** average loudest window per hit family: daggers -9.8, blade -11.1, magic -12.6, polearm -13.9,
  arrow -14.7, heavy -15.3, shield -15.4, unarmed -15.4. A hammer lands 5.5 LU quieter than a dagger (pillar 3).
- **Music is uneven as heard:** battle -20.3, act 2 -21.6, boss -21.9, but map -28.0, menu -28.7 and **Titan -30.3**: the
  Titan fight's music sits 10 LU under a normal battle. Battle and boss themes are hot files (-10.7 / -12.3 integrated).
- **Ambience** ranges 9 LU (caldera -33 heard, meadow -24): the meadow bed is louder than the Titan music.
- **Variant spread:** within sets it is mostly under 2 LU; `sfx_hit_blade` spreads 4.4 LU, `sfx_swing_unarmed` 2.4,
  `sfx_armour_plate` 2.1, `sfx_cast_shadow` 2.1.
- **Formats are mixed:** 44.1 kHz stereo (designed battle set), 32 kHz (beds, generated UI/summon/menu/Titan music, some
  mono), 48 kHz (`coin`). The five legacy files without the `sfx_` prefix (`hit`, `coin`, `hurt`, `level_up`, `big_kill`)
  skip `AudioImportRules` and get Unity's default import.
- **Whole-mix loudness** (-18 LUFS target) has never been measured: no capture exists.

## 3. Variants, sync, latency

- Variants: every battle set has 3-5; singles remain for `hit`, `coin`, `tap`, `confirm`, `reward`, `big_kill`, the summon
  cues and `hells_puzzle`. Rotation without immediate repeat and +-5-6% jitter are in `Sound.Play`.
- Sync: hit sounds fire in the same frame as `SkillFx.Impact` and the number (good). Not measured: speaker latency on the S26+.
  `unity/ProjectSettings` is not in the repo, so the DSP buffer size is Unity's default and unknown.
- Voices: 16 pooled effect sources; when all are busy a random one is stolen (`Sound.Play`), which can cut a crit or a death.
- There is no AudioMixer: no ducking of music under the Titan roar or lair reveals, no limiter on the effects bus.

## 4. Credits

`Resources/Audio/CREDITS.md` lists every source with licence, author and pinned commit, and `CreditsTests` checks coverage
and the Licences page (pass). Stale line: the music section says `music_*.ogg` come from `make_music.py`, while boss, act 2,
map and battle have their own lines above it; worth a wording fix.

## 5. Follow-ups (concrete)

1. Re-render or limit the 63 files above -1 dBTP (start with the 29 above 0 dBTP and `sfx_lair_thunder`).
2. Re-balance hit weight: heavy, shield and unarmed up about 4-5 LU, daggers down about 2 LU (`make_real.py`), then the
   owner's ear.
3. Bring Titan, menu and map music up 8-10 LU as heard (normalise all loops to -16 LUFS), and the beds to -24 +-2.
4. Add sounds for gear upgrade, level-up, rank-up, release, ultimate ready/cast, not-enough-currency, defeat sting.
5. Remove or wire the dead entries `hurt`, `reward`, `victory`; give `hit`, `coin` variants and the `sfx_` naming.
6. Proposed: commit a measurement CSV and a Tests~ check against the section 2 table (allowlist that only shrinks).
7. Measure contact-to-speaker latency on the S26+ and pin the DSP buffer in `ProjectSetup`.
8. Proposed: voice priorities (crit, death, Titan never stolen) and a mixer with ducking and a bus limiter.
9. Capture a 3-minute battle at default sliders and measure the whole mix against -18 LUFS.
