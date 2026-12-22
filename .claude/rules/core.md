---
paths:
  - "unity/Assets/Sigilbound/Core/**"
---
# Core: game rules, save, economy
- No `UnityEngine` here. Rules live in Core with a test in `unity/Tests~`; the client only presents them.
- Classify each new Core file in `unity/Tests~/fixtures/balance-paths.txt`.
- Any roster, pool, speed or curve change moves balance elsewhere: read the CI `sims` table (L006, L020, L168).
- Difficulty and income are two questions. For reward changes also run `docs/sigilbound/design/retention-econ.mjs`
  (L115). Standard: `docs/sigilbound/standards/ECONOMY_STANDARD.md`.
- A save format change needs a migration and a test on a real old save (`SAVE_STANDARD.md`).
- Tests that go through `Game` pin `Game.Now`; a fixed seed is not enough (L038).
- Paid elements are the owner's decision. Never design one in.
