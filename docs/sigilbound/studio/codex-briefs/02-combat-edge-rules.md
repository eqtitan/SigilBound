# Codex brief 02: combat duration and edge rules (PLAN step 144)

Paste everything below the line into a new Codex task on `eqtitan/sigilbound` (cloud task is fine: C# and text only).
Drafted by Claude 2026-12-20. Run it after brief 01 merges, so the two PRs don't overlap. Combat changes run the balance
sims in CI, and the owner reviews the result (every `codex/` PR carries `owner-hold`).

---

Read `AGENTS.md` first and follow it. Work on branch `codex/combat-edge-rules` and open a **draft** PR to `main`.
Never push to `main`.

**Goal.** Close PLAN step 144 (`docs/sigilbound/PLAN.md`): the duration and edge-rule bugs listed as R19 and R33 in
`docs/sigilbound/reviews/2026-11-30-whole-game-review.md` (lines 270 and 289). Some may already be fixed since that
review (for example the self-shield refresh in `Battle.cs` now sets `Fresh`). **First check each item against the
current code and say in the PR which were already fixed (with the line that fixes it) and which you fixed.**

The items:
1. Wisp's Flare ATK Down must last its full 2 turns, not 1 (R19; `Fresh` rule: an effect applied by the unit on its own
   turn, or to the unit whose turn it is, doesn't tick down at that turn's end).
2. A refreshed self shield is Fresh (R19).
3. Self effects (buffs, shields, heals on the caster) must not land on an attacker that a Counter killed during its own
   action (R33, mechanics L-1).
4. Results-screen damage credit: count damage dealt to HP only (not absorbed by shields, not overkill past 0 HP), and give
   DoT ticks (Poison, Burn) credit to the unit that applied them (R33, L-2).
5. The AI (also auto battle) must recognise SELF-target taunts when choosing skills (R33, L-6).

**Where.** Engine-free rules in `unity/Assets/Sigilbound/Core/Battle.cs` (and the damage-credit data it feeds). The
rules are written in `docs/sigilbound/MECHANICS.md` section 9; update it if a rule's wording changes. Don't touch
`unity/Assets/Sigilbound/Client` unless the results screen reads a field you renamed.

**Tests.** Add one test per item to `unity/Tests~/MechanicsTests.cs` (each must fail before your fix and pass after;
say so in the PR). Then:
```
cd unity/Tools~/models && npm ci && node prepare-models.mjs
cd ../../Tests~ && dotnet run -c Release
dotnet run -c Release -- campaign 60
dotnet run -c Release -- roles
```
The last line of the full run must be `All checks passed.`. Put the `campaign` and `roles` before/after numbers in the PR;
CI's `sims` job also runs them and fails outside the SimGate bands. If your sandbox can't finish a run, say so; CI is the gate.

**Changelog.** One player-facing line per fixed item in `unity/Assets/Resources/Changelog.txt`, starting `fix:`.
Tick step 144 in PLAN.md only if every item is done. Add a brain lesson (format in `docs/sigilbound/brain/README.md`, next
free id, MAP.md rows `balance` and `tests`) if anything surprised you.

**Out of scope:** balance numbers (`GameData.cs`, `Roster.cs`), presentation and VFX (that is step 145), and any art.
