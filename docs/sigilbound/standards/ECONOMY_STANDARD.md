# Economy standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01 ("match or exceed AAA studio standards"); written 2026-12-02 per the principal review. Pillar 4,
*generous progression*, is the economy's promise. Live-service studios keep one economy model as the single source of truth
and re-run it, with the combat sims, on every reward change; this standard makes that the rule here. **[gate]** marks a
rule that blocks a merge; "(proposed)" marks a rule that would change game behaviour or add a CI gate. Baseline:
`audits/ECONOMY_AUDIT.md`.

## 1. One model holds every source and sink

- `docs/sigilbound/design/retention-econ.mjs` models every currency (gold, essence, Worn / Mystic / Radiant Shards, Skill
  Tomes, hero XP, fodder heroes, event items) with every source and sink, at the reference players (week 1, month 1,
  month 3). Its output is `RETENTION_NUMBERS.md`; design docs quote it, never hand-made numbers.
- A change that adds, removes or retunes a source or sink edits the model in the same PR, re-runs it and pastes the new
  output. Today's values in the model are copied from `Core/` and name the commit they were copied at.
- When a modelled system is built, Tests~ gets a C# copy of the model's totals, so the game and the model can't drift
  (proposed per RETENTION.md section 8; then **[gate]**).
- Every currency has at least one sink with a purpose; a currency that only piles up is a defect.

## 2. Pillar 4's proof: a power step every session

- **Power step**: a hero level, a star, a skill level, a gear level, or a new Rare-or-better hero, on the player's team.
- **Session**: one sitting of about 15 minutes; the model assumes 3 a day (an assumption until there is telemetry).
- The model must show that a free reference player, at every reference point, can afford **at least one power step per
  session** and a **visible team-power gain (+1% or more) per day**, with the bottleneck currency named. (proposed: the
  model prints this check per reference player, and a failing check blocks the economy change.)
- The days-to-milestone table (fully upgraded Legendary, calendar heroes, Renown levels) stays in the output, and the
  month-1 and month-3 reference players reach a fully upgraded Legendary within 90 days (proposed bar; the approved
  retention design gives 65 and 35 days, today's game 180 and 133).

## 3. No paywalled power

- The game is free: no shop, no paid summons, no premium currency, no paid refresh (ROSTER.md section 2; owner decision D6,
  2026-12-01). Every hero, star, skill and item is reachable by play. **[gate: review]** on any design or code change
  (proposed: a Tests~ check that no billing library or purchase code is compiled, like `StoreBuildTests` does for network code).
- If the owner ever allows purchases, they may sell only time-savers or looks, never power a free player can't earn, and
  this standard is rewritten first.
- Random rewards (summons) show their odds and pity in the game, and are bought with in-game shards only.

## 4. Sims required per change type

| Change | Run and quote in the PR |
|---|---|
| Reward amount, source or sink | `node docs/sigilbound/design/retention-econ.mjs` (pace) and `-- campaign 60` + `-- roles` (difficulty), both quoted (L115) |
| Roster, enemy pool, speed, stat curve | `-- campaign 60` and `-- roles` (L006, L020); `-- campaign 200` for any stage named as a wall (L090) |
| Titan, its tiers or anything that changes Titan damage | `-- titandmg` (no puzzle, as the store build) and the model's Titan tier row |
| Summon rates, pity, exchange, fodder or rank-up cost | the model's legendaries-from-shards, fodder and days-to-Legendary rows |
| New mode, event or quest | the model gains its source, and the session check (section 2) is re-run |

- Probe results are quoted with their run counts; a 60-run probe is a screen, not a verdict (L090). An unchanged combat
  probe is never evidence that an income change is safe (L115).
- Changelog lines for these changes start with `balance:` (L013).
