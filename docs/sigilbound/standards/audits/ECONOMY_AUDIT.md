# Economy baseline audit (2026-12-02, main 13c0329b)

Against `../ECONOMY_STANDARD.md`. Sources: `docs/sigilbound/design/RETENTION.md` and `RETENTION_NUMBERS.md` (model output,
today's values copied from `Core/` at aa53c8f), `retention-econ.mjs`, `Core/GameData.cs`, `Core/Game.cs`, brain L006,
L020, L090, L115. No sim was re-run for this audit; numbers are the documented runs. The retention layer is designed and
approved (owner answers D1-D11, 2026-12-01) but **not built**: `Core/Retention.cs` doesn't exist yet.

## 1. One model

| Rule | Status |
|---|---|
| Every source and sink in one model | **Mostly.** RETENTION.md 5.1 lists all 8 currencies with today's and new sources and sinks; the model computes gold, essence, the three shards and Tomes. Hero XP is folded into gold (training, 2 XP per gold); Hunt Sigils / Tomes are counted, not modelled as a currency balance. Gear (Forge drops, sale gold) is not modelled. |
| Today's values traceable | Yes: the model names aa53c8f; main is now 13c0329b, so the copy is stale by the merges since (re-check `GameData.TitanTiers` after the 125k / 180k retune in #74). |
| Model guards the game | No: the C# copy of the totals is planned for build stage R1 (RETENTION.md section 8). |
| Every currency has a purposeful sink | Today **essence** has one weak sink (exchange to shards) and gold piles up: a month-3 player earns 9.85M a month with no market. The approved Lantern Market is the planned sink (it spends up to 60% of gold). |

## 2. Pillar 4: a power step every session

The model does not compute "power steps per session" or team power; it reports income per day and days to milestones. A
hand estimate from repo numbers (not a model output), assuming 3 sessions a day:

| Player | Net gold per session (with retention) | Gold for one hero level (`XpToNext`, 2 XP per gold) | Levels per session |
|---|---|---|---|
| Week 1 (level 16) | 8,950 | 1,561 | about 5 |
| Month 1 (level 45) | 25,710 | 12,175 | about 2 |
| Month 3 (level 59) | 47,194 | 20,911 | about 2, until the star cap |

So levels pass easily early. The open risk is **at the level cap**, where the next step needs stars (fodder), Tomes or
Radiant Shards: today Tomes are 0 a month at week 1 and about 5 at month 1 (a fully upgraded Legendary takes 180 days at
month 1, "never" at week 1). The approved design lifts Tomes 5-6x and brings that to 65 days (month 1) and 35 days (month 3).

Other documented numbers: Legendaries from shards 5.96 / 6.64 / 9.21 a month today, 7.59 / 10.7 / 13.27 with retention;
fodder 14 / 15.8 / 20.6 two-star heroes a day today; calendar heroes on login days 7 / 30 / 60 / 90 / 120.

## 3. No paywalled power

Pass. No shop, no purchases, no ads (LISTING.md; READINESS item 15), owner decision D6 keeps the game fully free. Summon odds
(`GameData.ShardRates`: Worn 70/27/3/0, Mystic 0/82.5/15/2.5, Radiant 0/0/85/15) are shown on the Summon screen
(`Screens.cs` 581); pity is Mystic 60, Radiant 10 (`ShardPity`). No billing code exists (grep), but no test enforces it.

## 4. Sims as documented

| Probe (RETENTION.md 5.4, main aa53c8f) | Result |
|---|---|
| `campaign 60`, Act I Light/Shadow / triangle | mid 96.5% / 99.0%, strong 99.9% / 100% |
| `campaign 60`, Act II Light/Shadow / triangle | mid 87.8% / 94.5%, strong 95.6% / 97.5% |
| hardest stages (60 runs, a screen only) | 15-6 53% / 73%, 13-6 63% / 82%, 14-2 72% / 92%, 15-5 70% / 88% |
| `roles` | Attack 48.5, Defense 50.1, Hp 47.3, Support 54.1, spread 6.8 pts |
| `titandmg`, no puzzle (READINESS 18, 150 fights) | maxed team reaches 125k in 43%, 180k in 13% |

The campaign probe measures difficulty only (L115); pace comes from the model (fodder for four 5-star Epics: about 14.5 days
of a month-1 player's income today, 11 after).

## 5. Follow-ups (concrete)

1. Add a per-session check to `retention-econ.mjs`: power steps affordable per session and team-power gain per day for each
   reference player, with the bottleneck currency named (section 2 of the standard).
2. Model the level-cap wall explicitly (stars, fodder and Tomes needed for the next step at each reference point).
3. Re-copy today's values from main (13c0329b), including the new Titan tiers, and re-run the model.
4. Build stage R1's C# copy of the model totals as a Tests~ guard (proposed gate).
5. Add gear (Forge drops, upgrade cost `120 x (level + 1) x rarity`, sale gold) to the model.
6. Proposed: a Tests~ check that no billing or purchase code is compiled.
7. Re-run `campaign 200` on 15-6 and 13-6 before quoting them as walls (L090).
