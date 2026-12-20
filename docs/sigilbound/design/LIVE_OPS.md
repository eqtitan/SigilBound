# Live ops: the 12-week launch calendar and the systems to run it

Status: **owner GO 2026-12-05 on L1-L6, all as recommended (section 11).** Build LO1-LO4 in order after RETENTION R1-R4. The visible event UI and the Titan Season balance each come back to the owner as a final real-build before/after for GO before they ship. Nothing here changes
the game yet: `Core/LiveOps.cs` holds the table and its rules, but no screen or game rule reads it, and with no launch date set
no event is ever active. Every balance and economy number below needs the owner's GO before any stage builds it.

- Table and rules: `unity/Assets/Sigilbound/Core/LiveOps.cs`. Tests: `unity/Tests~/LiveOpsTests.cs`
  (`dotnet run -c Release -- liveops` runs just these).
- Budget model: `node docs/sigilbound/design/liveops-econ.mjs`, which writes `LIVE_OPS_NUMBERS.md`. It reads RETENTION's income
  from `retention-econ.mjs`, so changing one changes the other. It exits with code 1 if anything goes over budget.
- Builds on `RETENTION.md` (weekly and monthly quests, the login calendar, Renown, the Lantern Market, the Hunt) and follows
  its owner decisions: **D5** event schedule baked into the APK, **D6** fully free (no paid element of any kind), **D8**
  featured heroes stay in the summon pools, **D9** the calendar counts days logged in, not a streak.

## 1. Principles

1. **Free, and fair to free players.** Nothing is for sale (D6), so there is no pay-to-win wall by construction. Every
   event reward can be earned with about 20-30 minutes of play a day. Tiered events pay your best result once, so playing
   longer never stacks rewards.
2. **Nothing is lost for good.** Featured heroes stay in the summon pools (D8). A missed Hunt gives an understudy Epic
   (RETENTION D4). Event currency left over turns into essence. Every event type comes back in the next 28-day cycle.
3. **Odds are disclosed and never change.** A rate-up changes *which* Legendary you get, never *how likely* a Legendary is
   (section 6). The odds text comes straight from `GameData.ShardRates`, so the screen can't drift from the code.
4. **Inside the economy.** Events add at most about +10% Mystic, +20% Radiant, +25% Tomes and +10% gold on top of RETENTION's
   income (section 5), and hard caps in the build stop any 28-day window going over (`LiveOps.WindowCap`).
5. **Plain dates.** Every screen shows dates as dates ("ends 11 Apr"), plus a countdown, never only "3d 4h" (RETENTION
   section 6). All days turn at 00:00 UTC, the same as the weekly and monthly quests.

## 2. Cadence: one 28-day cycle, three times

Day 0 is launch day. **Recommendation: launch on a Monday**, so event weeks line up with the weekly-quest reset
(`Js.WeekKey`). Each 28-day cycle has the same shape, so players learn the rhythm:

| Cycle day | Event |
|---|---|
| 0 | A new **Hunt** opens (42 days: a 21-day Muster to earn the hero, then up to 21 days of Trail) |
| 7-27 | The **Rift**: 6 themed event stages of the Hunt's element, first clears only |
| 11-13 (Fri-Sun) | **Boss Rush** weekend |
| 14-27 | **Rate-up**: one featured Legendary (half of all Legendary results) |
| 14-41 | **Titan Season**: Kharvok takes less damage from one element for 4 weeks; your best damage pays at season end |
| 25-27 (Fri-Sun) | **Renown Rally** weekend: the daily battle-win Renown cap doubles (30 to 60 wins) |
| every week | A **theme week** (one element): one extra weekly quest |
| the whole cycle | The **Bearer's Chronicle** quest: the Hunt's story chapter and every Rift stage |

Plus three login campaigns: **Founders' Week** (launch), **Lantern Festival** (mid-season) and **Season's Close** (week 12).
They sit beside the 30-day login calendar and never replace it: one claim a day each, days logged in, not a streak.

## 3. The 12-week calendar

| Week | Days | What is on |
|---|---|---|
| 1 | 0-6 | **Founders' Week** (7 claims within days 0-13). **Hunt 1: Zephyrine** (Legendary, Gale Attack; understudy Astrid Windrider). Gale week |
| 2 | 7-13 | **Gale Rift** (days 7-27). **Boss Rush 1** (days 11-13). Tide week |
| 3 | 14-20 | **Rate-up: Vaelith, the Last Pyre** (Flame Attack, days 14-27). **Titan Season 1**: Flame hits Kharvok less (days 14-41). Flame week |
| 4 | 21-27 | **Renown Rally 1** (days 25-27). Light week. Chronicle 1 closes |
| 5 | 28-34 | **Hunt 2: Nocturne** (Shadow Attack; understudy Ysra Nightbloom). Shadow week |
| 6 | 35-41 | **Shadow Rift** (days 35-55). **Boss Rush 2** (days 39-41). Season 1 pays. Gale week |
| 7 | 42-48 | **Rate-up: Solenne Dawnborn** (Light Hp, days 42-55). **Titan Season 2**: Tide hits Kharvok less (days 42-69). **Lantern Festival** (5 claims within days 42-55). Tide week |
| 8 | 49-55 | **Renown Rally 2** (days 53-55). Flame week. Chronicle 2 closes |
| 9 | 56-62 | **Hunt 3: Aelira Tidecrowned** (Tide Support; understudy Liora Tidesinger). Light week |
| 10 | 63-69 | **Tide Rift** (days 63-83). **Boss Rush 3** (days 67-69). Season 2 pays. Shadow week |
| 11 | 70-76 | **Rate-up: Kharra Titanborn** (Flame Hp, days 70-83). **Titan Season 3**: Gale hits Kharvok less (days 70-97). Gale week |
| 12 | 77-83 | **Renown Rally 3** (days 81-83). **Season's Close** (3 claims within days 77-83). Tide week. Chronicle 3 closes |

Why these heroes: the five login-calendar milestone heroes (Selene, Lucan, Seraphine, Ulfgar, Azura) are never featured, so an
event never duplicates a free hero; the validator enforces this. The six featured Legendaries cover all five elements and all
four roles. Hunt 1 is RETENTION's suggestion (Zephyrine and Astrid). Each featured hero should be one whose model has passed the
owner's sheet before its event ships (art lanes; see section 10).

Something is open every day: a Hunt runs on every one of the 84 days (the test checks this), and so does a theme week.

## 4. Event types

### 4.1 The Hunt (RETENTION section 3, unchanged)
Phase 1 (Muster): 7 login days in 21 earn the featured Legendary. Phase 2 (Trail): a points track paying Hunt Sigils and Hunt
Tomes for that hero only. Late players get the understudy Epic. **Budget: already counted in RETENTION's income**, so it sits
outside the live-ops budget (`InBudget = false`; the validator allows this for Hunts only).

### 4.2 The Rift (themed stages)
Six event stages built by the existing stage generator, using enemies of the Hunt's element and pitched at the player's
campaign level. First clears only: stages 1-5 pay 5,000 gold and 1 Worn; stage 6 (a boss) pays 5,000 gold and 2 Mystic (plus
1 Skill Tome in Rifts 2 and 3; Rift 1 has none because launch players have almost no Tome income to compare with). Total:
30,000 gold, 5 Worn, 2 Mystic (and 1 Tome).

### 4.3 Boss Rush (a weekend)
The chapter bosses back to back. Your team's health carries over and there is no healing between bosses. One paid run a day;
the deepest run of the weekend pays once. Bosses come in chapter order, so the first tier (chapters 1-3, stages 6/12/18) is
within reach of a week-1 team (3 stars, level 30, around stage 30; FTUE_AND_PACING.md), and new players get a visible reward from
their first event:

| Bosses beaten | 3 | 6 | 9 | 12 |
|---|---|---|---|---|
| Reward | 5,000 gold | 10,000 gold, 1 Mystic | 15,000 gold, 2 Mystic | 20,000 gold, 3 Mystic, 1 Tome |

### 4.4 Titan Seasons (4 weeks each)
Kharvok takes 25% less damage from one element for the season (Flame, then Tide, then Gale), so players field different teams.
The season's best single try (the Titan's own damage tiers, `GameData.TitanTiers`) pays once at season end, on top of the daily
Titan rewards. The first tier pays on any try, and a week-1 team (about 20k damage, FTUE_AND_PACING.md) already reaches the 15k tier:

| Best damage | 0 | 15k | 40k | 80k | 125k | 180k |
|---|---|---|---|---|---|---|
| Season reward | 10,000 g | 20,000 g, 1 Mystic | 30,000 g, 2 Mystic, 1 Tome | 40,000 g, 3 Mystic, 1 Tome | 50,000 g, 3 Mystic, 2 Tomes | 60,000 g, 3 Mystic, 2 Tomes, 1 Radiant |

The 25% resistance changes Titan damage, so it is a **balance change** (owner GO). The build stage re-runs `-- titandmg` and
`-- roles` (L006, L020, L053).

### 4.5 Rate-ups (14 days)
When a summon rolls Legendary, the featured hero is picked exactly half the time; otherwise one of the other summonable
Legendaries is picked evenly (`LiveOps.PickLegendary`). Rarity odds and pity never change. No rewards, so no budget cost.

### 4.6 Login campaigns
Days logged in, not a streak, inside a window that is longer than the claims (so a missed day or two never costs anything):

| Campaign | Window | Claims | Rewards (in order) | Total |
|---|---|---|---|---|
| Founders' Week | days 0-13 | 7 | 10,000 g · 5 Worn · 1 Mystic · 15,000 g · 2 Mystic · 1 Tome · 2 Radiant | 25k g, 5 Worn, 3 Mystic, 1 Tome, 2 Radiant |
| Lantern Festival | days 42-55 | 5 | 5,000 g · 1 Mystic · 5,000 g · 1 Tome · 2 Mystic + 1 Radiant | 10k g, 3 Mystic, 1 Tome, 1 Radiant |
| Season's Close | days 77-83 | 3 | 10,000 g · 2 Mystic · 1 Radiant | 10k g, 2 Mystic, 1 Radiant |

They build on the 30-day calendar: a launch player's day 7 is both the calendar's Selene milestone and the last Founders'
claim, so the first week ends on a hero plus 2 Radiant shards.

### 4.7 Renown Rally (weekends)
The daily cap on battle-win Renown rises from 30 wins to 60 for three days: up to 180 extra Renown (about one level). No currency.

### 4.8 Quest themes
- **Theme week** (12 of them, one element each): one extra weekly quest, "Win 30 battles with a <element> hero in the team",
  paying 1 Mystic. It joins R1's Weekly tab and doesn't count toward "finish all weekly quests" (so RETENTION's numbers stay
  as they are). The themes follow each cycle's Hunt element first, then rotate through all five elements.
- **Bearer's Chronicle** (one per cycle, the Hunt's 28 days): "Finish the Hunt's story chapter and every Rift stage", paying 1
  Mystic and 1 Tome. Not tied to the calendar month, because the Hunt cycle is 28 days. The monthly quests stay as RETENTION designed them.

## 5. Reward budget against the economy

Expected payouts for an engaged free player, compared with what RETENTION already gives in 28 days (full table in
`LIVE_OPS_NUMBERS.md`). Cycle 1 is compared with RETENTION's Week 1 player (the whole launch cohort is new). Cycles 2 and 3
are compared with its Month 1 player, the stricter case (lower income than Month 3).

| Cycle | Gold | Worn | Mystic | Radiant | Tomes |
|---|---|---|---|---|---|
| 1 (days 0-27) | +65k (+8.6%) | +10 (+2.7%) | +11 (+8.4%) | +2 (+12.9%) | +2 (floor rule) |
| 2 (days 28-55) | +75k (+3.5%) | +5 (+1.5%) | +13 (+5.4%) | +1 (+8.4%) | +3 (+12.4%) |
| 3 (days 56-83) | +90k (+4.2%) | +5 (+1.5%) | +14 (+5.8%) | +1 (+8.4%) | +4 (+16.5%) |
| **Budget** | +10% | +10% | +10% | +20% | +25% (or up to 2 a cycle) |

- **What that buys:** about 13 extra Mystic a cycle is about 0.4 extra Legendaries a month from Mystic summons (at 2.5% with
  pity 60, about 31 Mystic per Legendary on average). The real gains are the three Hunt heroes (already in RETENTION) and variety.
- **Hard caps in the build:** `LiveOps.WindowCap` bounds the top payout (every top tier) in any 28-day window: 150,000 gold,
  20 Worn, 20 Mystic, 3 Radiant, 7 Tomes. The worst window today is 120,000 / 10 / 16 / 2 / 6. `LiveOpsTests` fails if an edit
  breaks a cap, and `liveops-econ.mjs` fails if expected payouts break the budget.
- **Gold sink:** event gold is under 10% of income, and the Lantern Market (RETENTION 4b) still absorbs most of it.
- **Campaign pace (L115):** events add no enemy, stage, curve, roster or speed change except the Titan Season resistance
  (section 4.4), so `campaign 60` and `roles` are unchanged by construction. The economy model above measures pace instead.
  The Titan stage re-runs `titandmg`.

## 6. Fairness and disclosure

- **No paid element** (D6). No paid currency, passes, refreshes or bundles. A paid season pass would be a new owner decision,
  not part of this plan.
- **Odds disclosure:** `LiveOps.RatesText(shard, featured)` builds the odds text from `GameData.ShardRates` and `ShardPity`.
  Example, Mystic shard during Vaelith's rate-up: "Rare: 82.5% | Epic: 15% | Legendary: 2.5% (Vaelith, the Last Pyre: 1.25%) |
  A Legendary is guaranteed within 60 summons. | Featured heroes stay in the normal summon pool after the event." Tests check
  the odds add up to 100% for every shard, and that the text matches the code. Shown on the summon screen **before the summon
  button** (extending the rates and pity it already shows), with the featured share during a rate-up. **Not in the store
  listing**: its description already says the odds are shown in game before every summon (store-launch, 2026-12-05).
- **Policy (store-launch):** Play's loot-box odds rule binds only when random items are bought with real money; we sell nothing, so
  disclosure is best practice. Belgium (bans paid loot boxes), the Netherlands and Korea (2024 law on paid probability items) are
  fine for unpaid summons; China is out of scope (no Play). **If shards or summons ever become purchasable, everything is re-checked
  first** (STORE_STANDARD section 4: paid share of odds, age limits).
- **No hard FOMO:** windows are longer than their claims, Hunts have understudies, featured heroes stay summonable, every
  event type comes back each cycle, and nothing is locked behind a streak.
- **Clock:** like the dailies, the game trusts the device clock (offline). `LiveOps.DayOf` takes the later of now and the
  last date the save has seen, so setting the clock back never re-opens a closed event. Setting it forward only uses up event
  days early, and tiered events pay once, so it gains nothing.

## 7. Systems gap list

Today the game has no event layer. RETENTION R1 (#75) and R2 (#79) are open PRs; R3 (Market) and R4 (Hunts) are not built.
Server-free first, as briefed:

| # | Gap | Smallest safe design | State |
|---|---|---|---|
| G1 | Event table and clock | `Core/LiveOps.cs`: a dated table baked into the build (D5), days from launch day, `Active`/`DayOf` with a clock-back guard, validator, budget caps | **Built here** (no player effect) |
| G2 | Launch date | No calendar date can be baked yet: the Play account doesn't exist, and launch is at least about 3 weeks after it is verified (store-launch). `LiveOps.LaunchDate` is set in the production release. Fallback if it is ever missing from a store build: the first run date stored in the save. GitHub (non-store) builds get a Settings > Developer "preview launch day" so testers can play the calendar early | To build (LO1) |
| G3 | Event save state | Optional `"liveops"` root key like RETENTION's `"retention"` (per event id: claims, best tier, paid, closed). Older builds keep it through `sourceJson`. Round-trip and clock-back tests in `SaveSafetyTests` | To build (LO1) |
| G4 | Event hub screen | Home "Events" entry with a number badge; one card per active event with plain dates, progress, claim. UI_STANDARD display matrix, real-build shots (L004, L139) | To build (LO1) |
| G5 | Login campaigns | Reuse R2's calendar claim flow and `PopupQueue` | LO1, after R2 |
| G6 | Rate-up and odds panel | In `Game.Summon`, when the roll is Legendary and a rate-up is active, use `LiveOps.PickLegendary`. Outside a rate-up the code path is unchanged, so seeded tests don't move. "Odds" panel from `RatesText` | LO2 |
| G7 | Theme and Chronicle quests | An extra row in R1's Weekly tab and on the Hunt screen; new counter "win with element X" on the existing `BumpQuest("win")` call | LO2, after R1 |
| G8 | Rift stages | Event stages from `Game.StageWaves` with an element-filtered pool at the player's campaign level; first-clear flags in G3 | LO3 |
| G9 | Boss Rush | A mode that chains chapter boss waves with health carried over; best depth in G3 | LO3 |
| G10 | Titan Seasons | Per-season element resistance in `TitanSpec` and season-best tracking. **Balance change** (`titandmg`, `roles`) | LO4 |
| G11 | Renown Rally | `RenownWinCapBonus` read by R2's Renown win cap | LO2, after R2 |
| G12 | Hunts | RETENTION R4. **It must ship before launch day: Hunt 1 opens on day 0** | R4 (retention lane) |
| G13 | Event music | `Sound` plays the event's cue key when the hub or event screen is open, and falls back to the normal track if the file is missing | LO1, with the audio lane |
| G14 | Measuring | Event start / claim / close hooks keyed by event id, through whatever pipe the analytics lane builds | With the analytics lane |
| G15 | Remote switch (optional) | See 7.1. **Owner decision L2** | Not built |

### 7.1 Optional: a signed "disable or delay only" file (owner decision L2)

The Play build can't update itself (SB_STORE), and a store update takes days, so a broken event could not be switched off quickly.
The smallest safe remote design:
- One small JSON file on the GitHub release (fetched like the updater's release check). It is signed with an offline key, and
  only the public key ships in the build (RSA from `System.Security.Cryptography`, available in Unity).
- It can only do two things: **disable** an event by id, or **delay** an event's start by up to 14 days. It can never add an
  event, change a reward or touch odds. So even a leaked key can't inject rewards; the worst it can do is switch events off.
- Fetched at most once a day. Any failure (no network, bad signature, unknown id, bad JSON) fails silently, and the baked table runs as is.
- **Host: the GitHub release** (a static asset on the repo's release, the same place the updater checks; no analytics).
- **Policy (store-launch, 2026-12-05):** allowed if it is data only (never code, DLLs or scripts: Device and Network Abuse). The
  fetch exposes the IP address to the host, so PRIVACY.md gets a line naming the host and saying nothing is stored or logged.
  The Data safety answer can stay "no data collected". StoreBuildTests must change, because they assert the store build makes no server calls
  (allow exactly this one URL). Store-launch updates PRIVACY.md and READINESS item 8 when this is built.
- Tests: signature accepted and refused, only known ids, delay clamped to 14 days, garbage ignored, offline keeps the baked table.
- Owner decision D5 chose "baked into the APK". This keeps the table baked and only adds a safety switch, so it needs the
  owner's OK, and store-launch's policy check first.

## 8. Build stages (release train, after the owner's GO)

| Stage | Adds | Depends on | Proof |
|---|---|---|---|
| LO1 | Launch date + preview day, `"liveops"` save key, event hub and home badge, login campaigns, event music fallback | R2 merged | Save tests, display-matrix shots in a real build |
| LO2 | Rate-ups + Odds panel, theme and Chronicle quests, Renown Rally | R1, R2 | Odds test, summon seeds unchanged outside rate-ups |
| LO3 | Rift stages, Boss Rush | LO1 | `campaign 60` / `roles` (no change), real-build shots |
| LO4 | Titan Seasons | LO1 | `titandmg`, `roles`, real-build Titan shots |
| (R4) | Hunts, from RETENTION | R1-R3 | RETENTION section 8 |

Launch readiness: R1-R4 plus LO1 and LO2 are needed for weeks 1-2. LO3 must be in by day 7 (Rift 1), and LO4 by day 14
(Season 1). If LO3 or LO4 miss, the validator lets the lead drop those events from the table without touching the rest.

## 9. Measuring events

There is no server today. Questions to the analytics lane (section 10). KPIs keyed by event id:
- participation (opened the event / made progress), completion (Hunt hero earned, Rift cleared, best Boss Rush depth,
  Titan season tier)
- summons during a rate-up compared with outside one
- D1, D7 and D30 return rates by launch cohort, and login-campaign claim rates
- economy health: currency balances at each cycle end compared with the model (gold piling up means the sink is weak)

## 10. Coordination (2026-12-05)

Messages sent with the draft calendar (shared notes: `live-ops-plan.md`). Replies are folded in here as they come:

| Lane | Asked | Answer |
|---|---|---|
| Game design + first-time player experience | Budget caps, rate-up share, tiered pay for new players | **Answered**: caps fine for a launch cohort (the +25% Tome budget is welcome: about 3 Tomes by day 14); 50% rate-up no pacing worry; tiers fine if the lowest is reachable by a week-1 team (it is: notes in 4.3 and 4.4). Their probe puts week-1 players at stage 29-37, not RETENTION's 15, so real income is a bit higher and the budget shares above are conservative. R3 and R4 are not in their lane |
| Story and world | In-world names and hooks for each event type and featured hero | pending (names in the table are working names; they are data, so renaming is a one-line change) |
| Store launch | Odds disclosure on the summon screen and the listing; regional loot-box rules; remote switch policy; launch date | **Answered**: odds on the summon screen, not the listing; regions fine while unpaid; kill switch OK if data only, plus a PRIVACY.md line and a StoreBuildTests change; no launch date (at least about 3 weeks after the Play account is verified). Folded into sections 6, 7 and 7.1 |
| Playtest, analytics | Logging pipe and event hooks | pending |
| Audio director | Event cue keys and the 4 MB audio allowance | pending |

## 11. Owner decisions (for the GO / NO-GO)

Owner answer 2026-12-05: **GO on every decision as recommended** (the right-hand column is now the decision; L2 is pause-only).

| # | Decision | Decision (2026-12-05) |
|---|---|---|
| L1 | The 12-week calendar and its six featured Legendaries (section 3) | As listed |
| L2 | Optional signed "disable or delay only" remote file on the GitHub release (7.1) | Yes (store-launch: allowed as data only, with a PRIVACY.md line) |
| L3 | Event budget: +10% Mystic and gold, +20% Radiant, +25% Tomes on top of RETENTION, plus the hard caps | As designed |
| L4 | Rate-up share: half of Legendary results, odds unchanged | 50% |
| L5 | Titan Seasons: 25% resistance to one element (a balance change) | Yes |
| L6 | Launch on a Monday (day 0) | Yes |
