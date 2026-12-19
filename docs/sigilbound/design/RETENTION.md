# Retention and economy layer: design (PLAN step 156)

Status: **design; owner answered all 11 decisions on 2026-12-01 (all as recommended, section 9). Stage R1 built (#75), stage R2 built on top of it (calendar and Renown; see PLAN step 156).** Owner chose "design doc first" on 2026-12-01 for four systems:
weekly and monthly quests, a visible login calendar with milestone heroes, limited events (a hero chase), and account
level rewards with a rotating market. This doc designs all four as one economy, in Sigilbound's own style, free to play.

- Numbers: `docs/sigilbound/design/retention-econ.mjs` (run with `node`) writes `RETENTION_NUMBERS.md`. Every table
  below comes from it; change a reward there, re-run, and paste.
- Genre references: the owner's screenshots of a large commercial hero collector were read **for structure only**
  (tabs for daily, weekly and monthly quests; a 30-cell calendar page with milestone banners; a two-phase hero chase with a
  start deadline; a strip of level rewards). No names, numbers, reward tables, heroes, layouts or art are taken from them,
  and they are not in the repo.
- Free to play first. `ROSTER.md` section 2 already says "no shop and no paid summons". Nothing here costs money. Any paid
  idea is listed under "Owner decisions" and is **not designed in**.

## 0. What exists today (main aa53c8f)

| System | Where | What it gives |
|---|---|---|
| Daily quests | `GameData.DailyQuests`, `Game.ClaimQuest` | Win 5 (2,000 gold), summon 3 (2 Worn), upgrade gear 3 (1,500 gold), Titan 1 (1 Mystic), all four (1 Mystic, 3,000 gold) |
| Login reward | `GameData.LoginRewards`, `Game.ClaimLogin` | A 7-day cycle: 2,000 g, 3 Worn, 4,000 g, 1 Mystic, 6,000 g + 3 Worn, 2 Mystic, 1 Radiant; `S.loginDay` counts claims, `S.loginLast` the date |
| Achievements | `Core/Extras.cs` | 17 one-time goals (wins, chapters, Hard, heroes, summons, stars, level, gear, Titan, dungeon, arena) |
| Arena weekly | `Core/Trials.cs` `Tiers` | Bronze to Sigil tier payout each Monday (UTC week, `Js.WeekKey`) |
| Titan | `GameData.TitanTiers` | 3 tries a day, reward by damage tier |
| Dungeons | `Trials.DungeonRewards` | 3 winning runs a day each: Vault gold, Hall of Echoes XP + essence, Forge gear |
| Exchange | `Game.Exchange` | Essence to shards: Worn 15, Mystic 120, Radiant 1,500 |
| Shop | none | The game has no shop. |

Currencies (`Reward`): gold, essence, Worn / Mystic / Radiant Shards (`ShardName`), Skill Tomes, hero XP. Gold is
plentiful and farmable (campaign replays, the Vault). Mystic and Radiant Shards and Skill Tomes are scarce. **Skill Tomes
are the tightest:** a Month 1 player earns about 5 a month and one hero's three skills need 30, so maxing a single hero's
skills takes about 180 days today. This design raises Tome income on purpose.

## 1. Weekly and monthly quests

They join the dailies on one Quests screen (section 6.1). Weekly quests reset Monday 00:00 UTC (the arena's week,
`Js.WeekKey`); monthly quests on the 1st, 00:00 UTC. Progress counts from the moment the period starts; it never carries over.

### Weekly (8 quests)

| Id | Quest | Goal | Reward | Notes |
|---|---|---|---|---|
| `w_daily5` | Finish all daily quests on 5 days | 5 | 2 Mystic, 10,000 gold | The "finish all dailies N times" goal: 2 days a week may be missed |
| `w_win50` | Win 50 battles | 50 | 15,000 gold, 3 Worn | Any mode |
| `w_summon15` | Summon 15 heroes | 15 | 3 Worn, 1 Mystic | |
| `w_gear15` | Upgrade gear 15 times | 15 | 15,000 gold | |
| `w_titan10` | Challenge the Titan 10 times | 10 | 1 Mystic | 3 tries a day: 4 days |
| `w_dungeon9` | Win 9 dungeon runs | 9 | 1 Skill Tome | Shown locked until stage 6 (dungeons open) |
| `w_arena15` | Fight 15 arena battles | 15 | 1 Mystic, 10,000 gold | Shown locked until stage 12 (arena opens) |
| `w_all` | Finish all weekly quests | 7 | 2 Mystic, 1 Skill Tome, 20,000 gold | The 7 above; locked quests don't count against a new player: the goal is "all unlocked" |

### Monthly (7 quests)

| Id | Quest | Goal | Reward |
|---|---|---|---|
| `m_daily20` | Finish all daily quests on 20 days | 20 | 1 Radiant, 2 Mystic |
| `m_weekly3` | Finish all weekly quests 3 times | 3 | 2 Mystic, 2 Skill Tomes |
| `m_win200` | Win 200 battles | 200 | 50,000 gold, 2 Mystic |
| `m_summon60` | Summon 60 heroes | 60 | 3 Mystic |
| `m_rankup3` | Rank up heroes 3 times | 3 | 2 Skill Tomes |
| `m_dungeon30` | Win 30 dungeon runs | 30 | 2 Skill Tomes, 150 essence |
| `m_all` | Finish all monthly quests | 6 | 1 Radiant, 2 Skill Tomes |

Totals: a full week gives 70,000 gold, 6 Worn, 7 Mystic, 2 Tomes (the `w_all` bonus included); a full month gives 50,000 gold, 150 essence, 9 Mystic, 2 Radiant, 8 Tomes. Monthly goals leave about 10 days of slack, so a player
who misses a weekend still finishes.

Counters: new counters ride the existing `BumpQuest` calls (win, summon, upgrade, titan) plus three new ones: dungeon win
(`Trials` victory), arena fight (`Trials` arena result), rank up (`Game.RankUp`). "Finish all dailies" counts the day the
`all` daily is claimed.

## 2. Login calendar with milestone heroes

Replaces the 7-day cycle. The calendar counts **days logged in, not a streak**: missing a day never resets anything (a
streak that breaks punishes the players we most want back). One claim per UTC day, as today (`LoginAvailable`).

**Page:** 30 cells, shown as the current page (days 1-30, 31-60, ...). Each page uses the same base pattern:

| Cells | Reward |
|---|---|
| Days 1-7 of each week row (4 rows) | 3,000 gold · 3 Worn · 5,000 gold · 1 Mystic · 6,000 gold + 2 Worn · 2 Mystic · 1 Radiant |
| Day 29 | 1 Skill Tome, 10,000 gold |
| Day 30 | 1 Radiant, 1 Skill Tome |

A page gives 66,000 gold, 20 Worn, 12 Mystic, 5 Radiant, 2 Tomes (today's cycle over 30 days: 51,400 gold, 26 Worn,
13 Mystic, 4.3 Radiant, 0 Tomes).

**Milestone heroes** replace that day's cell, and the left side of the screen always shows the next one ("Seraphine in
18 days"):

| Day | Hero | Rarity, role | Why this hero |
|---|---|---|---|
| 7 | Selene Tidewhisper | Epic, Tide Support | Gives a week-one team its first reliable healer |
| 30 | Lucan Brightshield | Epic, Light Defense | A tank for the Light/Shadow chapters, where triangle teams have no edge |
| 60 | Seraphine of the Seventh Bell | Legendary, Light Support | First guaranteed Legendary, a support every team can use |
| 90 | Ulfgar Stormwall | Legendary, Gale Defense | |
| 120 | Azura Deepstar | Legendary, Tide Attack | The last milestone: a damage dealer |

The picks are suggestions (owner decision D1). They stay in the summon pools (`Game.ShardRates`); a player who already
owns one gets another copy (fodder, or essence on release).

**After day 120** the page pattern repeats forever: every 30 logged-in days give the page's rewards, with day 30's
Radiant + Tome as the page goal. New milestone heroes can be added later at 150, 180 ... without changing saves.

**Existing testers:** `S.loginDay` already counts claims, so it becomes the calendar day. A tester at day 40 has passed the
day 7 and day 30 milestones; the migration grants passed milestone heroes once (owner decision D2, recommended).

Time to each milestone (from `RETENTION_NUMBERS.md`): day N for a daily player; about day 1.4 × N for a player who logs in
5 days a week (Selene day 10, Lucan day 42, Seraphine day 84, Ulfgar day 126, Azura day 168).

## 3. Limited events: the Hunt

A Hunt is a time-limited chase for one featured hero. Working name **"The Hunt for <hero>"** (Sigilbound's bearers are
hunted across the map; owner decision D11 on names). One Hunt starts every 28 days.

**Timeline** (all dates UTC, shown as plain dates on the screen, never only as "3d 4h"):

| Day of the Hunt | What happens |
|---|---|
| 0 | The Hunt opens. The player starts it by opening the Hunt screen once (or claiming the first login). |
| 0-14 | **Start window.** A player must start by day 14. |
| 0-21 | **Phase 1, the Muster:** 7 login days anywhere in these 21 days earn the featured hero. Someone who starts on day 14 can still make it (days 14-20). |
| claim + 21 days (at most day 42) | **Phase 2, the Trail:** a points track for the featured hero's upgrades, open 21 days from the day the hero is claimed, closing on day 42 at the latest. |
| 28 | The next Hunt opens (its phase 1 overlaps the old phase 2; two Hunts at once is fine). |

**Phase 1 rewards** (one per login day): 10,000 gold · 3 Worn · 1 Mystic · 20,000 gold · 2 Mystic · 1 Skill Tome ·
**day 7: the featured hero** at its natural stars (Legendary: 4 stars).

**Phase 2 points** (each with a daily cap so a long session can't finish it in a day):

| Objective | Points | Daily cap |
|---|---|---|
| Win a battle with the featured hero in the team | 2 | 40 |
| Finish all daily quests | 20 | 20 |
| Summon a hero | 2 | 20 |
| A Titan try with the featured hero | 10 | 30 |
| Win a dungeon run with the featured hero | 5 | 45 |
| Win an arena fight with the featured hero | 5 | 25 |
| Upgrade gear | 1 | 10 |

An engaged player makes about 163 points a day (cap 190): about 3,400 in 21 days.

**Phase 2 track** (3,000 points in total):

| Points | Reward | Points | Reward |
|---|---|---|---|
| 100 | 20,000 gold | 1,500 | 3 Mystic |
| 250 | 2 Hunt Tomes | 1,800 | 3 Hunt Tomes |
| 450 | 2 Hunt Sigils | 2,100 | 2 Hunt Sigils |
| 700 | 40,000 gold, 5 Worn | 2,400 | 2 Hunt Tomes, 60,000 gold |
| 950 | 2 Hunt Sigils | 2,700 | 3 Hunt Sigils |
| 1,200 | 3 Hunt Tomes | 3,000 | 1 Radiant, 2 Hunt Tomes |

Two new items, both usable **only on that Hunt's featured hero**, so they upgrade the chased hero without flooding the
general economy:
- **Hunt Sigil:** counts as one rank-up fodder hero of the right stars for the featured hero. 4 Sigils take a Legendary
  from 4 to 5 stars, 5 more from 5 to 6 (the hero must still be at its level cap, and the rank-up gold is still paid).
- **Hunt Tome:** one skill level on the featured hero (a Skill Tome that only fits that hero, worth one Tome whatever the
  level; normal Tomes cost level + 1).

Over the whole track: 9 Hunt Sigils (4 to 6 stars) and 12 Hunt Tomes. Unused Hunt items turn into essence when phase 2
closes (Sigil 100, Tome 30) so nothing is lost.

**Late players** (owner decision D4):
- Started but not 7 logins by day 21: they keep every phase 1 reward they claimed, and instead of the featured hero they get
  an **understudy**: an Epic of the same element (for a first Hunt on Zephyrine, Gale: Astrid Windrider). No phase 2.
- Never started by day 14: the Hunt is shown as "missed", with the date the featured hero is next guaranteed (the login
  calendar or a later Hunt rerun).
- Featured heroes stay in the summon pools (decision D8): missing a Hunt never locks a hero away.

**First Hunt suggestion:** Zephyrine (Legendary, Gale Attack); understudy Astrid Windrider.

**Where Hunts come from** (decision D5): a schedule table baked into the build (`GameData.Hunts`: id, hero, understudy,
start date). The APK updates itself, so a new Hunt ships with a stage. Clock: like the dailies, the game trusts the device
clock (offline single player); a clock set back never re-opens a closed Hunt because the save keeps the last date seen.
A clock set far forward is accepted, the same as the dailies and the login calendar: it can open the next day's rewards
early, and the save then keeps that later date, so setting the clock back afterwards earns nothing more (lead's decision
2026-12-05; no online time check in an offline single-player game).

## 4. Account level (Renown) and the rotating market

### 4a. Renown and progression rewards

The game has no account level today. **Renown** is account XP from things a player does once a day or once ever, so it
can't be farmed by replaying a stage all night:

| Source | Renown |
|---|---|
| Each daily quest / finish all dailies | 10 / 20 |
| Daily login claim | 10 |
| Each weekly quest / finish all weekly | 25 / 50 |
| Each monthly quest / finish all monthly | 60 / 120 |
| Campaign first clear (boss stage) | 15 (40) |
| Hard first clear | 20 |
| Achievement claimed | 50 |
| Battle win | 2, at most 30 wins a day |

Renown to the next level = 150 + 25 × level. About 250 a day in week 1 (first clears), about 200 a day later. Level 10
in about 10 days, 20 in about a month, 50 in about half a year, 100 in under two years. The level shows on the home
screen next to the player name. It gates nothing (modes stay gated by campaign stages as today).

**A reward every 5 levels:**

| Level | Reward | Level | Reward |
|---|---|---|---|
| 5 | 5 Worn | 55 | 4 Mystic |
| 10 | 1 Tome, 10,000 gold | 60 | 2 Tomes, 40,000 gold |
| 15 | 2 Mystic | 65 | 4 Mystic |
| 20 | 1 Tome, 5 Worn | 70 | 3 Tomes |
| 25 | 1 Radiant | 75 | 2 Radiant |
| 30 | 3 Mystic | 80 | 5 Mystic |
| 35 | 2 Tomes | 85 | 3 Tomes |
| 40 | 3 Mystic, 30,000 gold | 90 | 5 Mystic, 60,000 gold |
| 45 | 2 Tomes | 95 | 3 Tomes |
| 50 | 2 Radiant | 100 | 3 Radiant, 3 Tomes |
| every 5 past 100 | 2 Mystic, 1 Tome, forever | | |

Levels 5-100 in total: 140,000 gold, 10 Worn, 26 Mystic, 8 Radiant, 20 Tomes.

### 4b. The Lantern Market

A pedlar's stall on the home screen (working name, D11): **6 offers**, refreshed at 00:00, 08:00 and 16:00 UTC, plus
**one free refresh a day**. Further refreshes cost **gold** (10,000, then 20,000, 40,000 ... reset daily). Each offer can be
bought once. Prices are gold or essence only, so the market is the game's first real **gold sink** (gold piles up today).

| Offer | Price | Weight |
|---|---|---|
| 2 Worn Shards | 10,000 gold | 28 |
| 1 Mystic Shard | 75,000 gold | 6 |
| 1 Skill Tome | 80,000 gold | 2 |
| 1 Radiant Shard | 1,000 essence | 1 |
| Heroic gear (random slot and set) | 20,000 gold | 25 |
| Mythic gear (random slot and set) | 60,000 gold | 8 |
| A random Rare hero | 15,000 gold | 23 |
| A random Epic hero | 150 essence | 3 |
| 40 essence | 25,000 gold | 5 |

Each slot rolls one offer by weight (no duplicates on one board), seeded from the refresh time so a reload shows the same
board. About 1.4 Mystic and 0.1 Radiant a day reach a gold-rich player; early players can't afford the Mystic offer,
which keeps the early game paced by the campaign.

**Paid elements: none designed.** A paid refresh, a premium currency or paid offers would be owner decisions (D6); the
game's rule today is fully free.

## 5. The economy as one system

### 5.1 Every source and sink

| Currency | Sources today | New sources | Sinks today | New sinks |
|---|---|---|---|---|
| Gold | campaign and Hard wins, dungeons (Vault), daily quests, login, Titan, arena week, achievements, gear sale | weekly and monthly quests, calendar, Renown, Hunt | gear upgrades, training (2 XP per gold), rank-up, exchange none | **Market** (shards, Tomes, heroes, gear, refreshes) |
| Essence | releasing heroes, Hall of Echoes | monthly quest, unused Hunt items | exchange to shards | Market (Radiant, Epic hero) |
| Worn Shard | daily quest, login, Titan, first clears, arena, achievements | weekly, calendar, Renown, Hunt, Market | summoning | (summoning) |
| Mystic Shard | daily quests, login, Titan, boss first clears, arena, achievements | weekly, monthly, calendar, Renown, Hunt, Market | summoning | |
| Radiant Shard | login day 7, Titan top tiers, every 3rd boss, arena Sigil, achievements | monthly, calendar, Renown, Hunt, Market | summoning | |
| Skill Tome | Hard and dungeon boss first clears, arena Gold+, achievements | weekly, monthly, calendar, Renown, Hunt, Market | skill upgrades | |
| Heroes | summons, starter, | calendar milestones, Hunt hero, Market | rank-up fodder, release | |
| Hunt Sigil / Hunt Tome | | Hunt phase 2 | featured hero's rank-ups and skills | essence at Hunt end |

### 5.2 Income per currency, before and after

Engaged free player (all dailies, 3 Titan tries, every dungeon run, arena tries, about 30 wins a day). Three reference
points; their stage, Titan tier and floors are assumptions (the game has no telemetry), listed in the script.
"After" is net: market purchases are counted as received, their gold and essence as paid.

| Player | Per | Gold | Essence | Worn | Mystic | Radiant | Tome |
|---|---|---|---|---|---|---|---|
| Week 1 (stage 15) | day, today | 47,200 | 16 | 11.9 | 3.4 | 0.48 | 0 |
| | day, after | 26,851 | 0 | 13.1 | 4.7 | 0.55 | 0.17 |
| | week, today / after | 330k / 188k | 112 / 0 | 83 / 92 | 24 / 33 | 3.3 / 3.9 | 0 / 1.2 |
| | month, today / after | 1.42M / 0.81M | 480 / 0 | 356 / 394 | 103 / 140 | 14.3 / 16.6 | 0 / 5.1 |
| Month 1 (stage 45) | day, today | 167,278 | 60 | 11.1 | 5.8 | 0.20 | 0.17 |
| | day, after | 77,129 | 0 | 12.3 | 8.7 | 0.42 | 0.86 |
| | week, today / after | 1.17M / 0.54M | 420 / 0 | 78 / 86 | 40 / 61 | 1.4 / 3.0 | 1.2 / 6.1 |
| | month, today / after | 5.02M / 2.31M | 1,800 / 0 | 334 / 368 | 173 / 260 | 6.0 / 12.7 | 5 / 26 |
| Month 3 (stage 80) | day, today | 328,408 | 96 | 12.8 | 8.7 | 0.15 | 0.23 |
| | day, after | 141,581 | 0 | 25.7 | 11.6 | 0.38 | 1.42 |
| | week, today / after | 2.30M / 0.99M | 672 / 0 | 90 / 180 | 61 / 81 | 1.1 / 2.7 | 1.6 / 10 |
| | month, today / after | 9.85M / 4.25M | 2,880 / 0 | 385 / 770 | 261 / 348 | 4.6 / 11.4 | 6.8 / 43 |

Gross income before the market rises 10-25% in gold. The market then spends up to 60% of it, by the model's assumption
that a player buys every shard, Tome and hero offer they can afford. Essence shows 0 after because the model spends all of
it in the market.

**Scarce-currency ratio (after / today):**

| Player | Mystic | Radiant | Tome | Fodder | Legendaries from shards |
|---|---|---|---|---|---|
| Week 1 | 1.37x | 1.16x | new | 1.19x | 1.27x |
| Month 1 | 1.51x | 2.13x | 5.18x | 1.32x | 1.61x |
| Month 3 | 1.34x | 2.48x | 6.29x | 1.65x | 1.44x |

Plus about one Hunt Legendary a month and the five calendar heroes. Tomes rise most because they are today's bottleneck;
shards rise by a third to a half.

### 5.3 Time to milestone heroes and to a fully upgraded hero

Calendar heroes: day 7 / 30 / 60 / 90 / 120 for a daily player (section 2).

**A fully upgraded Legendary** (4 stars L1 to 6 stars L60, three skills at Lv 5) needs 422,735 gold of training,
18,000 rank-up gold, 348 two-star fodder heroes plus 4.58M gold to raise them, and 30 Skill Tomes:

| Player | Today (days; bottleneck) | After, any Legendary | After, the Hunt hero (full track) |
|---|---|---|---|
| Week 1 | never (no Tome income) | 187 (gold) | 106 (training gold) |
| Month 1 | 180 (Tomes) | 65 (gold) | 21 |
| Month 3 | 133 (Tomes) | 35 (gold) | 21 |

So the Hunt hero is the fast path (3 weeks for a player past the first month), and any other hero still takes one to two
months of play. Tomes stop being the bottleneck; gold (spent in the market or on fodder) becomes the deciding currency,
which gives the gold sink a purpose.

### 5.4 Campaign pace (L006, L020)

`dotnet run -c Release -- campaign 60` and `-- roles` on main aa53c8f, with this design (no code changes yet):

| Probe | Result |
|---|---|
| campaign 60, Act I Light/Shadow (24 stages) | mid 96.5%, strong 99.9%, mid under 50%: 0 |
| campaign 60, Act I triangle (36) | mid 99.0%, strong 100.0%, 0 |
| campaign 60, Act II Light/Shadow (12) | mid 87.8%, strong 95.6%, 0 |
| campaign 60, Act II triangle (18) | mid 94.5%, strong 97.5%, 0 |
| hardest stages | 15-6 53% / 73%, 13-6 63% / 82%, 14-2 72% / 92%, 15-5 70% / 88% (60 runs: a screen only, L090) |
| roles | Attack 48.5, Defense 50.1, Hp 47.3, Support 54.1, spread 6.8 pts |

These probes play **fixed lineups at the stars and levels the stage expects**, so they measure stage difficulty, which this
design doesn't touch (no enemy, curve, roster or speed change). They can't measure how fast a player reaches those
lineups. That is the economy model's job (lesson L115):
- The campaign sim's mid team at stage 41-50 is four heroes at 5 stars. Raising four Epics from 3 to 5 stars takes 228
  two-star fodder heroes: about 14.5 days of a Month 1 player's fodder today, about 11 days after. Both are well inside
  the time a player spends on chapters 7-9, so the campaign stays paced by its stages, not by income.
- A Hunt hero at 5-6 stars in week 3-4 is one strong hero, about 1.5x an Epic of the stage's level. Act I is already
  96-100% for mid teams; Act II expects 6-star level 60 teams, so one Hunt hero doesn't skip it.
- Each build stage re-runs `campaign 60` and `roles` (L006, L020), plus `campaign 200` on any stage it quotes (L090), and
  the C# copy of these totals becomes a test (section 8).

## 6. Screens (to `standards/UI_STANDARD.md`)

All screens: display matrix (phone 16:9 to 21:9 portrait and landscape, tablet 4:3, desktop), safe areas, text at least
12 units (headings 16), fit by shrink then ellipsis, contrast 4.5:1, touch targets 48 dp with 8 dp gaps, primary action in
thumb reach, colour never alone (every claimed / locked / ready state has an icon **and** a word), Back never loses
progress, Reduce Motion respected by the claim animations. Each ships with before/after shots at the owner's phone shape and
the matrix, from a real build (L004).

1. **Quests** (replaces today's daily quest list): tabs Daily · Weekly · Monthly (owner 2026-12-04: one Quests entry point;
   achievements keep their own name, screen and Home card). Top row of each tab: the "finish all" goal with a progress bar, its reward and the reset time
   ("Resets Monday 00:00 UTC · 2d 4h"). Rows: quest text, a bar with "3/5", reward icons with their text, one button:
   **Claim** (ready), **Go** (jumps to the mode), or a lock and "Opens at stage 12". Portrait: tabs on top; landscape: tabs
   on the left.
2. **Login calendar** (opens by itself once a day while today's reward is unclaimed, through `PopupQueue`; otherwise from
   the login card; owner 2026-12-04): 30 cells (6 × 5 landscape, 5 × 6
   portrait), each with its day number, reward icon and amount; claimed cells show a check and "Claimed", today's cell a
   thick frame and "Today". The next milestone hero sits beside the grid (below in portrait) with portrait, name, rarity,
   role and "in 18 days". One **Claim** button.
3. **Hunt**: banner with the featured hero's portrait and a one-line hook, the three dates in plain words ("Start by
   15 Dec · Muster ends 22 Dec · Trail ends 12 Jan"), phase 1 as a 7-cell strip, phase 2 as a scrolling points track with
   the objectives list and today's points against the caps, and an "i" panel with the late-player rules. Hunt Sigils and
   Tomes show on the featured hero's rank-up and skill panels.
4. **Renown**: a level chip with a thin bar in the top bar, beside the currencies (owner 2026-12-04; not on Home); tapping opens a horizontal strip of the 5-level
   rewards (claimed / ready / locked with icon and word), scrolled to the next one.
5. **Lantern Market**: 6 cards (3 × 2 landscape, 2 × 3 portrait): item art, name, amount, price with currency icon and
   number, Buy (greyed with "Not enough gold" when short); refresh timer and the free / gold refresh button. Buys over
   50,000 gold confirm.
6. **Home**: entry buttons for Quests, Calendar, Hunt and Market, with a badge showing the number of claimable rewards
   (a number, not only a dot).

## 7. Save format

All new state lives under one optional root key, `"retention"`, written only once used (like `"roster"` and `"relics"`,
`SaveCodec.cs:309-320`). Older builds keep it untouched through `sourceJson`, so a tester who goes back an APK loses
nothing. `"v"` stays 1 (all fields optional, defaults on load).

```json
"retention": {
  "weekly":  { "week": "2026-11-30", "n": { "win": 31, "dailyall": 3 }, "claimed": ["w_gear15"] },
  "monthly": { "month": "2026-12", "n": { "win": 88, "weeklyall": 1 }, "claimed": [] },
  "calendar": { "milestones": ["selene"] },
  "renown": { "xp": 5120, "claimed": [5, 10, 15], "winsDay": "2026-12-01", "winsToday": 12 },
  "market": { "board": "2026-12-01T08", "bought": [2, 5], "freeDay": "2026-12-01", "paidRefreshes": 1, "lastSeen": "2026-12-01" },
  "hunts": [ { "id": "zephyrine-2026-12", "started": "2026-12-02", "logins": ["2026-12-02"], "hero": false,
               "points": 0, "pointsDay": "", "today": { }, "track": [], "sigils": 0, "tomes": 0, "closed": false } ]
}
```

- Counts are kept per action (`win`, `summon`, `upgrade`, `titan`, `dungeon`, `arena`, `rankup`, `dailyall`, `weeklyall`),
  so one win counts for the weekly and the monthly quest (built in stage R1, `Core/Retention.cs`).
- The calendar day stays `S.loginDay` / `S.loginLast` (no new field); `calendar.milestones` records heroes granted, so a
  milestone is never given twice.
- Renown level is computed from `xp`; `claimed` lists levels whose rewards were taken.
- Hunt Sigils and Tomes live on the Hunt entry, not on the hero, and a closed Hunt keeps a small record (id, closed) so it
  is never re-opened.

**Migration** (on load, when `"retention"` is missing): weekly and monthly start empty at the current period; Renown starts
from what the save already proves (claimed achievements, cleared stages, Hard stages, `loginDay`), so testers don't start
at level 1; the calendar grants passed milestone heroes once (if D2 is yes).

**Tests** (in `SaveSafetyTests`): an old save without the key loads, migrates (Renown xp from its fields, milestones
granted once), saves, and reloads to the same state; a save with the key round-trips; an unknown sub-key inside
`"retention"` survives a save; a closed Hunt can't be re-opened by a clock set back.

**Dependency:** PLAN step 148 ("a real-build save fixture") belongs to the release-readiness work; the migration test
should load that real tester save once it lands in `unity/Tests~/fixtures/`. Until then the test uses the existing
`save-web-roster.json` plus a synthetic Unity save. Noted for that session in the shared notes.

## 8. Build plan (release-train stages)

Each stage is one or two PRs, merged as a stage with one APK (`.claude/skills/release-train/SKILL.md`), proven in a real
build with the display-matrix shots, and re-running `campaign 60` and `roles`. Stage numbers follow whatever the train is on
when building starts; they are named by what they add.

| Stage | Adds | Code | Tests |
|---|---|---|---|
| R1 Quests | Save scaffold (`"retention"` key, migration), weekly and monthly quests, Quests screen with tabs (achievements move in) | `Core/Retention.cs` (data + rules), `SaveData`, `SaveCodec`, `Client` Quests screen | migration and round-trip tests; quest reset at week and month edges (UTC, injected clock) |
| R2 Calendar and Renown | Login calendar (replaces the cycle), milestone heroes, Renown with level rewards and the top-bar level chip | `Retention.cs`, `Game.ClaimLogin`, top bar | calendar day from `loginDay`; milestones once; Renown sources and caps; migrated Renown |
| R3 Market | Lantern Market, refresh timer, free and gold refreshes | `Retention.cs` market, Market screen | board is the same after reload; buy-once; refresh costs; no paid path |
| R4 Hunts | Hunt framework, first Hunt, Hunt Sigil / Tome on rank-up and skills | `Retention.cs` hunts, `GameData.Hunts`, Hunt screen, rank-up and skill panels | start window, 7-of-21 logins, late understudy, phase 2 caps, track, items expire to essence, clock set back |

Every stage also: a C# copy of the reward totals checked against `RETENTION_NUMBERS.md` (so a reward change re-runs the
model), changelog lines (`new:`), What's New, STAGES.md.

## 9. Owner decisions

Asked with the question tool on 2026-12-01. **Owner answers: every decision as recommended** (the right-hand column is now the decision).

| # | Decision | Owner answer (2026-12-01) |
|---|---|---|
| D1 | Calendar milestone heroes and days: Selene (7), Lucan (30), Seraphine (60), Ulfgar (90), Azura (120) | As proposed |
| D2 | Testers already past day 7 / 30: grant the passed milestone heroes once | Yes |
| D3 | Hunt track generosity: 6 stars at the top of the track (9 Sigils), or 5 stars only (4 Sigils) | 6 stars at the top |
| D4 | Late players: understudy Epic and keep phase 1 rewards | Yes |
| D5 | Hunt schedule: baked into the APK, or a remote file | Baked into the APK |
| D6 | Paid elements (paid refresh, premium currency, paid offers) | None (the game stays fully free) |
| D7 | Overall generosity: as designed (shards +35-50%, Radiant 2x, Tomes 5-6x), or a leaner version | As designed |
| D8 | Featured Hunt heroes stay in the summon pools | Yes |
| D9 | Calendar counts days logged in (no streak) | Yes |
| D10 | Build order R1 Quests, R2 Calendar + Renown, R3 Market, R4 Hunts | As listed |
| D11 | Working names: Renown, Lantern Market, the Hunt (Muster, Trail), Hunt Sigil / Hunt Tome | Keep |
