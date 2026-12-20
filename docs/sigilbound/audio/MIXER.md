# Shared mixer layout (scene audio and combat audio)

Agreed 2026-12-04 between `audio/scene-ambience-music` (ambience, music, crossfades, positional scene loops) and
`audio/combat-sfx` (combat and effect sounds), so the two branches merge cleanly. There is no Unity `AudioMixer` asset:
the buses are code in `Client/Sound.cs` (effects) and `Client/Sound.Scene.cs` (music, ambience), and the numbers live in
`Core/SceneAudioRules.cs`, where Tests~ can check them.

## Buses

| Bus | Sources | Level (as played) | Owner |
|---|---|---|---|
| Effects | 16 pooled one-shot sources (`_sfx`), `_cue` (long timeline cues) | cue volume x `SfxVol` | combat branch |
| Music | `_a` (current), `_b` (outgoing), `_sting` | `MusicVol x 0.55` x fade x duck | scene branch |
| Ambience | `_amb`, `_ambOld` (beds), `_scatter` (scatter cues), 3 positional voices | `SfxVol x 0.6` x fade x half the duck | scene branch |

File loudness per bus follows AUDIO_STANDARD section 2: music -16 LUFS, beds -24 LUFS, battle one-shots loudest 400 ms
-13 LUFS. A mono file counts +3 dB (it plays from both speakers).

## Ducking (the only cross-bus link)

- Automatic: `Sound.LateUpdate` counts the effect sources sounding and ducks music by
  `SceneAudioRules.CombatDuckDb(voices)`: 0 dB for one voice, -3 dB at two, down to -5 dB at six or more.
- Held: `Sound.I?.Duck(db, seconds)`, the deepest request wins while it holds. Ultimates call
  `Duck(SceneAudioRules.DuckUltDb, 2.2f)` (-8 dB) from `BattleController`; a sting holds -10 dB.
- The ambience bus takes half the duck (`AmbDuckShare`). Attack 40 dB/s, release 8 dB/s.
- The combat branch should call `Duck` for its big set-pieces (Titan roar, lair reveal, Earthsplitter) rather than
  changing music volumes itself, and should keep the effect pool in `_sfx` so the automatic duck can count it.

## What each branch edits

- Scene branch: `Sound.Scene.cs`, the `Beds`/`PointLoops`/`Tracks` tables in `Sound.cs`, `Core/SceneAudioRules.cs`,
  `amb_*` and `music_*` files, `AudioImportRules` lines for `amb_`/`music_`.
- Combat branch: `Sound.Play`, `PlayAt`, `PlayCue`, `Hit`/`Swing`/`Cast`/`Status`, the `Files` table, `sfx_*` files.
- `Sound.cs` was split on 2026-12-04: everything from the ambience section down moved to `Sound.Scene.cs`, and the class
  is `partial`. A conflict in `Sound.cs` is most likely in the `Files` table or `Create()`; keep both sides.
