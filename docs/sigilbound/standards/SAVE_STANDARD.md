# Save data standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01 ("match or exceed AAA studio standards"); written 2026-12-02 per the principal review. A lost save
is the one bug players never forgive; console certification treats save loss and corruption as blocking defects, and this
standard does the same. It expands PERF_QA_STANDARD section 4 ("Saves: never lost or corrupted"). **[gate]** marks a rule
that blocks a merge or release; "(proposed)" marks a rule that would change game behaviour or add a CI gate. Baseline:
`audits/SAVE_AUDIT.md`.

## 1. A versioned format

- The save is one JSON document (`Core/SaveCodec.cs`, the web game's layout, so save codes move both ways) with a format
  version `"v"`. Additive, optional fields keep the version; a change that renames, removes, re-types or re-means a field
  **bumps `"v"`** and adds a migration step from the previous version.
- Migrations are ordered steps `v(n) -> v(n+1)`, run on load before anything reads the data, never skipped, never run twice
  (proposed: one `SaveMigrations` entry point that `SaveCodec.FromJson` calls).
- A save from a **newer** format loads in an older build without losing what it doesn't understand: unknown keys survive via
  `sourceJson`, unknown heroes and their gear via `keptHeroes` / `keptGear`, progress past the last stage is kept. **[gate]**
- The storage key carries the generation (`sigilbound.save.v1`); a new key is a migration, never a fresh start.

## 2. Every change: a migration and a real-build fixture test

- Every save-format change ships with: the migration (or a note that it is additive), a test that loads **every** fixture in
  `unity/Tests~/fixtures/save-realbuild-*.json` through it, and a new fixture written by the changed build (the CI smoke
  tour's `save-realbuild.json`). Old fixtures are never edited or deleted. (`Tests~/SaveFixtureTests.cs`; PERF_QA 4.) **[gate]**
- The fixture test proves: it loads; every hero, gear piece and top-level key comes back; a save and reload is byte-stable on
  the second write; `SaveStore` loads it into a playable `Game`; its save code round-trips. **[gate]**
- A web-game save (`save-web-roster.json`) and a save code from each released build keep loading. **[gate]**

## 3. Old saves always load; nothing is ever lost

- No build may refuse, truncate or reset a save that an earlier build or the web game wrote. Defaults fill missing fields;
  values out of today's range are clamped for play but written back unchanged.
- Nothing a player earned is removed by a migration. Retired content converts to an equal or better reward, once, with a
  message (proposed rule for future removals).
- Clock changes never cost progress and never repeat a one-time reward (daily, weekly, event and milestone keys).

## 4. Corruption handling

- A save that can't be read is copied aside (`.corrupt-<time>`), never overwritten; the rolling backup (`.bak`) is tried; if
  both fail, every write (autosave included) is blocked until the player chooses to start over or imports a code; the
  damaged text can be copied out for support. (`Core/SaveStore.cs`, `Tests~/SaveSafetyTests.cs`.) **[gate]**
- No input, however truncated or malformed, throws while loading. **[gate]**
- Each write is whole or not at all; a crash or kill mid-write leaves the previous save or backup loadable (proposed: a
  checksum field so a readable-but-damaged save is caught, and a test that a half-written save falls back).

## 5. Cloud and backup stance

- The store build keeps the save **on the device** and sends nothing (PRIVACY.md, Data safety "no data collected"). The
  player's own copy is the **save code** (Settings > Copy mine / import), which works across devices and the web game.
- Android Auto Backup of the save to the player's own Google account is allowed and must be a conscious choice: the manifest
  setting is checked, and PRIVACY.md says what it does (proposed: decide, pin `allowBackup` and backup rules in the build).
- Any future cloud save (Play Games saved games or our server) is an owner decision first, then a Data safety update, a
  conflict rule that never silently discards the newer progress, and a restore drill.
