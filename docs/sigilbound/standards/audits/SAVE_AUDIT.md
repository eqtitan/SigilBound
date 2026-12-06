# Save data baseline audit (2026-12-02, main 13c0329b)

Against `../SAVE_STANDARD.md`. Sources read: `Core/SaveData.cs`, `Core/SaveCodec.cs`, `Core/SaveStore.cs`, `Client/App.cs`
(save calls), `Tests~/SaveSafetyTests.cs`, `Tests~/SaveFixtureTests.cs` (#74), `Tests~/ReleaseTests.cs`, the fixtures in
`Tests~/fixtures/`, RETENTION.md section 7, PRIVACY.md, READINESS.md.

## 1. Format today

- One JSON document in the web game's layout, stored in PlayerPrefs under `sigilbound.save.v1` (backup `.bak`, damaged copies
  `.corrupt-<time>`). Written on every save point and on app pause and quit (`App.cs` 132, 175, 177).
- Save codes: `"SB1." + base64(UTF-8 JSON)`, importable in both the Unity app and the web game.
- Top-level keys in the real-build fixture: `v started nextUid gold essence shards heroes gear team cleared pity login daily
  settings stats gameVersion modes`; optional keys `roster` and `relics` are written only once used; `gameVersion` names the
  writing build.
- `"v"` is 1 and has never changed. Every change so far was additive with defaults on load.

## 2. Against the standard

| Rule | Status | Evidence |
|---|---|---|
| 1. Versioned format | **Partial.** The field exists, but nothing reads `v` to decide anything: there is no migration step list and no rule for when to bump it. | `SaveCodec.FromJson` reads `v` into `SaveData.v` only |
| 1. Newer saves survive older builds | **Pass.** Unknown keys kept through `sourceJson`; unknown heroes and their gear kept raw (`keptHeroes`, `keptGear`); progress past the last stage kept. | SaveSafetyTests 107-118 |
| 2. Real-build fixture test | **Pass, thin.** One fixture, `save-realbuild-0.22.0-run46769317808.json`: 6 heroes (level 2), 3 gear, 1 stage cleared, no `roster`, `relics`, promo codes, presets, Hard progress or arena history. It proves the load path, not the breadth of a long-played save. | SaveFixtureTests (7 checks per fixture) |
| 2. Web save keeps loading | **Pass.** `save-web-roster.json` loads in ReleaseTests. | ReleaseTests 199 |
| 2. A save code from each released build | **Gap.** No collected codes from tester builds; only the round-trip of the fixture's own code. | - |
| 3. Old saves always load, nothing lost | **Pass** for all known saves (no build has refused one; QA review P0-1 fixed the dropped-hero case). Clamp-but-write-back is not a stated rule in code. | SaveSafetyTests, QA review 2026-11-27 |
| 3. Clock changes | **Untested.** Daily keys compare dates (`EnsureDaily`, `LoginAvailable`); setting the clock back and forth is not tested. The retention design adds this test for Hunts. | Game.cs 59-95; RETENTION.md 7 |
| 4. Corruption handling | **Pass.** Corrupt copy kept, backup tried, writes blocked on a double failure, damaged text copyable, one copy per repeated bad save, no throw on any truncation. | SaveStore.cs; SaveSafetyTests 31-95 |
| 4. Whole-or-nothing writes, checksum | **Gap.** Relies on PlayerPrefs (Android SharedPreferences) atomicity; no checksum, so a parseable but damaged save would load as good. One backup generation only. | SaveStore.Write |
| 5. Cloud and backup stance | **Undecided.** Save code export exists. Android Auto Backup: `unity/ProjectSettings` and the manifest aren't in the repo and no build code sets `allowBackup`, so it is Unity's default and unverified; PRIVACY.md says the save "is stored only on your device". | grep of `Editor/` and `Assets/Plugins` |

## 3. Follow-ups (concrete)

1. Write the versioning rule into code: a `SaveMigrations` step list called from `SaveCodec.FromJson`, with `v` bumped only
   on a breaking change, and a test that every step runs once in order (proposed).
2. Add a long-played real-build fixture (a tester's save code from a 0.22+ build, decoded, personal name removed) covering
   `roster`, `relics`, presets, Hard, arena and promo codes, and keep one per release.
3. Collect one save code per released build into `Tests~/fixtures/` and round-trip them all.
4. Add clock-change tests (back a day, forward a week) for daily quests, login and Titan tries before the retention build.
5. Decide Android Auto Backup: read the build-193 APK manifest for `allowBackup`, then pin it and backup rules in the build
   and say it in PRIVACY.md (owner decision).
6. Proposed: a checksum field (written, verified on load, absent in old saves = trusted) and a second backup generation.
7. RETENTION.md section 7 still calls the real-build fixture a future dependency; it landed in #74, so point the retention
   migration tests at it.
