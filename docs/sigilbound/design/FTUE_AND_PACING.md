# First 30 minutes and progression pace: audit (game design, 2026-12-05)

Status: **audit done; changes A and C built** on `claude/game-design-ftue-94eb7c` (section 8), waiting for the owner's final GO.
B and E (balance) are built on their own PR (section 9). D is next. The owner decides; every balance change (B, E, and any number below) needs
the owner's OK, and after a curve, roster or speed change `-- campaign 60` and `-- roles` are re-run (L006, L020), plus
`campaign 200` on any stage that gets quoted (L090).

Base: main 7b8c148 (stage 15), with the stage 13 branches (`claude/retention-r1-quests`, `claude/retention-r2-calendar`)
and Auto Climb read for unlock order. Design references: `RETENTION.md`, `retention-econ.mjs`, `MYTHICAL.md`.

## 0. How this was measured

| Tool | What it shows | Run |
|---|---|---|
| `-- campaign 60` | Stage difficulty for two **curated** lineups (mid: Ysolde, Corvan, Hask, Kaito; strong: Maelis, Oriel, Aurelia, Vaelith) at the stars, level and a full four-piece gear set each stage expects | Act I L/S mid 96.5%, triangle 99.0%; Act II L/S 87.8%, triangle 94.5%; no stage under 50% for mid. Hardest: 15-6 53/73, 13-6 63/82, 15-5 70/88, 14-2 72/92 (60 runs, a screen only: L090) |
| `-- roles` | Role balance | Attack 49.2, Defense 49.8, Hp 47.2, Support 53.9; spread 6.7 pts |
| **`-- ftue [seeds]`** (new, `Tests~/FtueProbe.cs`) | A **real new save** (`Game.StartWith`: starter + Pell + Odo at level 1, one Worn weapon each, 5,000 gold, 5 Worn, 3 Mystic) played day by day with a sensible policy: claim login and quests, summon every shard, field the four strongest, train with gold, upgrade gear, rank up at the cap, one Titan try, dungeons, push the next stage, replay after a loss. Day 1 = 60 min, then 30 min a day, 14 days, 60 runs (20 seeds x 3 starters). Two players: *naive* (ranks up team heroes only) and *informed* (also presses Rank up all daily) | section 2 |
| **`-- ftue bosses [runs]`** (new) | Every Act I boss for the curated mid team vs **random** Common/Rare/Rare/Epic teams at the same stars, level and gear; and chapter 1 for the **real** starting team | section 1, 3 |
| `retention-econ.mjs` | Income per currency for three reference players | unchanged; its week-1 assumption is checked in 4.3 |
| Repo screenshots | `qa/evidence/49bd567` (Home matrix), `f7ddd6b` (1-1 results), tutorial and tips code | section 1 |

Minutes in the probe are game-time estimates (1.5 s per action at 1x, 2x from the fourth battle, 12 s of menus per
battle). The game has no telemetry, so read them as a shape, not a stopwatch. All fights are auto battles; a player
choosing skills by hand may do a little better, never 0% -> 60%.

**Why the existing probes missed all of this (lesson L258):** `campaign` gives its team the stars, level and **four gear
pieces at +N** that the stage expects, and the mid team is the three starters plus an Epic. A new player has three heroes,
two of them Commons capped at level 10, and one weapon each. The probe measures "is the stage fair for the expected
team", never "does a player have the expected team" (the same blind spot as L115, for power instead of income).

## 1. What a new player meets, minute by minute

| When (probe median) | Stage | What opens or happens | Taught by |
|---|---|---|---|
| 0:00 | - | Title, pick a starter (Ysolde / Hask / Corvan, all Rare), "joined by Pell and Odo" | Welcome modal |
| 0:30 | - | Tutorial: Summon tab -> summon (8 shards) -> Heroes -> Campaign | Coach panels (`Client/Tutorial.cs`) |
| 0:30 | - | Titan, daily quests, login, achievements are all open on Home | Tutorial step 10, one line |
| 1:00 | 1-1 won | **Hard mode** for 1-1 opens (shown at Lv 12) | nothing |
| 2:00 | 1-3 | **First cliff:** waves go from 2 enemies to 3 (`StageWaves`: `idx < 2 ? 2 : 3`) | nothing |
| ~5 | 1-6 | First boss (3 waves, boss x2.2 HP) | nothing |
| ~5-10 | 6 cleared | **Dungeons** (3 winning runs a day each) | "Dungeons unlocked" tip |
| ~15 | 12 cleared | **Arena** | "Arena unlocked" tip |
| ~17 | ~12 | First team hero at its **level cap** (Commons 10, Rares 20, Epics 30); first real loss | nothing |
| ~20 | | First rank-up (the probe does it automatically; the game never explains it) | nothing |
| ~30 | 22 (4-4) | Progress stops at the boss 4-6 | nothing |
| 60 | 23 (4-5) | One stage in the second half hour | - |
| Day 2 / day 7 / day 14 | 29 / 37 / 38 | Plateau from day 6 (section 2) | - |
| Stage 13 (unbuilt) | | Quests tab (weekly rows "Opens at stage 6 / 12"), calendar from day 2, Renown chip | Calendar pop-up (never on first launch: good) |
| Weeks to months | 84 (14-6) | Ember Orchard | - |

### 1.1 The real starting team in chapter 1 (`-- ftue bosses 200`)

Win rate of the team a new save actually has (weapons only, at the level the stages before give):

| | 1-1 @L1 | 1-2 @L2 | 1-3 @L3 | 1-4 @L4 | 1-5 @L5 | 1-6 @L6 | 1-6 @L8 | 1-6 @L10 |
|---|---|---|---|---|---|---|---|---|
| Starter + Pell + Odo (3 heroes) | 66% | 74% | **0%** | **3%** | **0%** | **0%** | 0% | 0% |
| ... + one Rare added by hand | 100% | 100% | 60% | 65% | 25% | **0%** | 2% | 6% |
| Probe's curated team, full gear (`campaign 60`) | 100% | 100% | 100% | 100% | 100% | 97% | | |

So a player who follows the tutorial literally (summon, look at Heroes, fight) and does not **also** put a summon in the
team **and** spend the starting 5,000 gold on levels **and** equip found gear loses 1-3 within two minutes of play. The
probe's day-1 player, who does all three automatically, still lost 1-6 first in 25 of 60 runs and was stuck there (3+
losses) in 10.

### 1.2 What the tutorial and tips do and don't cover

| Covered | Not covered (and where the player hits it) |
|---|---|
| Summon tab, a summon | **Putting a summon in the team.** A new hero never joins on its own (`PrepScreens.cs:347`, `Screens.cs:398` add only by tap), so slot 4 stays empty |
| "Open a hero ... level it up and equip gear" (one line of text, step 4) | **Training with gold** as a guided tap; the 5,000 starting gold sits unspent |
| Turn order, skills, Auto, speed (in battle) | **Gear upgrade**, Auto-equip (a tip fires on the first drop) |
| Rewards, "claim daily quests and logins" | **Level cap and rank-up**, fodder, which heroes to feed (hit at ~minute 17, then the whole of week 1-2) |
| Dungeons / Arena (a tip after they open) | **What to do after a loss**: the campaign defeat screen shows the same generic line every time ("Level and gear up your heroes, bring elements..."), whatever the real problem is (`BattleController.cs:1087`, `ResultsSpec.LoseText`) |
| | Titan (open from minute 0, a daily quest asks for it), Hard mode (open after 1-1), what opens next and when |
| | "Everything is free - there is no shop" (welcome tip) will read oddly once the Lantern Market (R3) ships |

## 2. Progress over two weeks (`-- ftue 20`, 60 runs each)

| Day | Naive: stages cleared, median (p10-p90) | Informed (Rank up all daily) |
|---|---|---|
| 1 (60 min) | 23 (17-35) | 23 (17-35) |
| 2 | 29 (23-40) | 29 (23-39) |
| 3 | 29 | 29 |
| 5 | 36 (29-43) | 30 (23-43) |
| 7 | 37 (29-44) | 35 (27-44) |
| 10 | 38 (29-46) | 38 (28-47) |
| 14 | 38 (30-46) | 40 (29-53) |

Walls (runs with 3+ losses on one stage, naive): 4-6 **47/60** runs, 5-6 **39/60**, 3-6 16, 5-5 16, 7-6 14, 6-6 13, 4-5
13, 7-2 13, 7-3 11, 1-6 10. Every big wall is a **boss stage**, and from chapter 6 on most losses come with a team hero
at its level cap that can't rank up.

**One naive run, day by day** (seed 1000, starter Ysolde):

| End of day | Stage | Gold | Heroes (by stars) | Team |
|---|---|---|---|---|
| 1 | 17 | 4,710 | 47 (26 x1, 16 x2, 5 x3) | Hilde 3* L24, Ysolde 3* L23, Jasper 2* L20, Holt 2* L20 |
| 5 | 29 | 30,337 | 97 (60 x1, 24 x2, 13 x3) | all 3* L30 (capped) |
| 7 | 29 | 126,892 | 123 | all 3* L30, gear +10 |
| 14 | 29 | **203,982** | **184 (102 x1, 63 x2, 18 x3, 1 x4)** | all 3* L30, gear +10 |

Nine days on one stage with 200k gold and 102 one-star heroes the player can't use. The informed run spends its gold
(1,967 left on day 10) and makes a few 4-star heroes, but **Rank up all ranks the strongest eligible hero first, bench
heroes included**, so its gold goes to heroes that never fight.

### 2.1 Why: the 3-star -> 4-star step costs a week of everything

To rank a 3* L30 team hero to 4*: three 3* fodder heroes (not Epic or Legendary: auto-pick protects those), each a Rare
trained to 20 and ranked with two 2* fodder, then training 30 -> 40.

| Piece | Gold | Heroes |
|---|---|---|
| One 3* fodder (Rare to L20: 15,295; rank-up: 4,000) | ~19,300 | 3 Rares |
| Three of them | ~58,000 | 9 Rares |
| Rank-up gold (2,000 x 3) + training L30 -> L40 (144,320 XP) | 6,000 + 72,160 | |
| **One hero 3* -> 4*** | **~136,000** | **9 Rares** |
| **A team of four** | **~545,000** | **36 Rares** |

A week-1 player gets about six Rares a day (12 Worn at 27%, 3.4 Mystic at 82.5%, minus last copies) and 25-50k gold a
day, so the team's 4th star arrives in roughly two weeks, while the campaign expects it (stars = level / 10 in `campaign`)
from stage 31 (6-1), which the same player reaches on day 4-5. The curve and the economy are a week apart, and nothing on
screen says what the player is waiting for.

### 2.2 Boss stages against real collections

| Boss | Lv | Curated mid (probe) | Random C/R/R/E team, same stars/level/gear | Starter + Pell + Odo + a Rare |
|---|---|---|---|---|
| 1-6 | 7 | 95% | 90% | 34% |
| 2-6 | 12 | 100% | 73% | 66% |
| 3-6 | 18 | 100% | 62% | 34% |
| 4-6 | 24 | 89% | **41%** | 26% |
| 5-6 | 30 | 73% | **33%** | 10% |
| 6-6 | 35 | 100% | 76% | 79% |
| 7-6 | 41 | 93% | 68% | 51% |
| 8-6 | 47 | 91% | **42%** | 9% |
| 9-6 | 52 | 97% | **43%** | 39% |
| 10-6 | 58 | 89% | **22%** | 31% |

The curated starters + Kaito are one of the best early lineups; a typical first-week collection at the **same** stars,
level and gear wins Act I bosses 22-76%. The campaign gate passes stages that most real teams can't.

## 3. The level wall (dungeons) and the curve per chapter

**Dungeon floors** (`Trials.DungeonIdx(floor) = round(floor x 6.3)`, pinned to Act I's 60 stages; unlock at stage 6):

| Floor | 1 | 2 | 3 | 4 | 5 (boss) | 6 | 7 | 8 | 9 | 10 (boss) |
|---|---|---|---|---|---|---|---|---|---|---|
| Stage it copies | 1-1 | 2-1 | 3-2 | 4-2 | 5-2 | 6-3 | 7-3 | 8-3 | 9-3 | 10-4 |
| Level shown | 2 | 8 | 14 | 20 | 26 (+2) | 32 | 38 | 44 | 50 | **56 (+2 = 58)** |
| Real enemy level | 2 | 8 | 14 | 20 | 26 | 32 | 38 | 44 | 50 | **50** (`Grade` caps at 50, 5 stars) |

A Legendary's natural cap is 4* = level 40, an Epic's 3* = 30. Floors 8-10 are labelled 44-58 for a whole month-1 player
whose heroes stop at 40, and the label overstates floor 10 by 6-8 levels (the real fight is level 50, 5 stars, x1.75).
Floors 5 and 10 of each dungeon also pay a one-time Skill Tome (6 in all), the steadiest early Tome source.

**Curve per chapter (Act I)**, enemy multiplier at the chapter's first stage, and what changes:

| Ch | Mul | Expected team (probe) | Real pressure |
|---|---|---|---|
| 1 | 1.00 | 1-2* L2-7 | **3 enemies from 1-3**; real start 0-3% (1.1) |
| 2 | 1.18 (x1.14 chapter factor) | 2* L8-13 | Commons hit their cap (10) |
| 3 | 1.06 | 2* L14-19 | Rares near their cap (20) |
| 4 | 1.07 (Light) | 3* L20-25 | **4-6 wall**: 47/60 runs |
| 5 | 1.23 (Shadow, x1.08) | 3* L26-30 | **5-6 wall**: 39/60 runs; Epics capped at 30 |
| 6 | 1.23 | **4*** L31-35 | 3* -> 4* step (2.1) |
| 7 | 1.40 | 4* L36-41 | Plateau: 7-1 to 7-6 all walls for some runs |
| 8-10 | 1.38-1.58 | **5*** L42-58 | Month-1 territory (RETENTION assumes stage 45 at day 30) |

## 4. Economy: sources and sinks in the first two weeks

### 4.1 What piles up and what never comes

| Currency | Day-14 naive run | Problem |
|---|---|---|
| Gold | 204k unspent | No sink once heroes are capped and gear is +10 (the Market, R3, is the first real sink) |
| 1* heroes | 102 | Only Commons' own rank-ups use them; no release nudge, no "turn into fodder" path |
| Essence | 405 | Never spent: 3 Mystic Shards waiting in the Exchange, which nothing points at |
| Skill Tomes | 3 | Skills are a dead system for two weeks (Tomes come from Hard/dungeon boss first clears, arena Gold+, achievements) |
| 4* heroes | 0-1 in the team | the wall in 2.1 |

### 4.2 Against RETENTION.md

The stage 13 design (calendar, quests, Renown) raises shards by a third to a half and Tomes 5x, which helps, but:
- **Rare supply is the gate, not shards in general:** 36 Rares for a team's 4th star. The Market's "random Rare hero for
  15,000 gold" (R3) is the best single fix in the design, because it turns idle gold into fodder. It is the last-but-one
  stage of the build plan.
- **Selene (day 7, healer)** lands exactly on the 5-6 / chapter 7 wall: good timing. A day-2 hook is missing (genre
  practice: the second login pays something visible).
- **Renown gates nothing**: fine, but its level-5 and level-10 rewards (5 Worn; 1 Tome + 10,000 gold) could carry the
  first rank-up lesson ("your first Tome").

### 4.3 The economy model's week-1 player is too slow

`retention-econ.mjs` puts a week-1 player at **stage 15**, Titan tier 0 and dungeon floor 1. The probe puts them at
**stage 29-37 by day 7**, Titan about 20k on day 1 (tier 15,000: 1 Mystic a try) and dungeon floors 3 and up. Week-1 gold and shard
income are underestimated (stage gold grows with level), and the "after" table in RETENTION 5.2 is a lower bound. Its
month-1 point (stage 45) is plausible only for a player who gets past the 4* wall. Proposed: re-base the week-1 profile on
`-- ftue` (stage 33, titan 15000, floor 4) when the model is next touched; no reward changes follow from this.

## 5. Findings ranked by player impact, with fixes

| # | Finding | Who / when | Fix | Kind |
|---|---|---|---|---|
| 1 | Chapter 1 is a cliff for the real starting team: 1-3 to 1-6 at 0-3% (1.1) | Every new player, minute 2-6 | **A + B** | UI flow; balance |
| 2 | Summons never join the team; the tutorial never asks for it; the 5,000 starting gold is never spent | Every new player, minute 1 | **A** | UI flow |
| 3 | A campaign defeat gives only a generic line; Auto Climb and Replay end on a loss with no next step | Every player, from minute 2 | **C** | UI |
| 4 | The 3* -> 4* step is untaught and unassisted; Rank up all spends on bench heroes; a week-long plateau (days 5-14) with idle gold and 100 one-star heroes | Everyone, day 3-14 (the D7 retention window) | **D** (+ R3 Market sooner) | UI + tools |
| 5 | Act I bosses are tuned to one curated lineup: random teams 22-76% (2.2) | Everyone, every sixth stage | **E** | balance (owner) |
| 6 | Dungeon floors 8-10 read as a level wall (44-58 shown against a 40 cap) and floor 10's number is not its real level | Day 3 onward | **E** (display part has no balance change) | UI; balance |
| 7 | No "what's next": no unlock roadmap, Hard opens unexplained after 1-1, Titan unexplained, essence and Exchange never surfaced | Day 1-7 | **F** | UI |
| 8 | Skill Tomes ~0 for two weeks (3 by day 14) | Day 1-14 | Calendar/quests (stage 13) already add Tomes; optional: a first-clear Tome at 2-6 and 4-6 | balance (owner) |
| 9 | Economy model's week-1 profile (stage 15) is too slow | Design | Re-base on `-- ftue` (4.3) | doc |
| 10 | Welcome tip says "there is no shop" | When R3 ships | "Everything is earned by playing - nothing is sold for money." | copy |

### Change A - "First team": summons fill the team, the tutorial spends the gold (no balance change)

- A summon that lands while the team has an empty slot joins it (strongest first); the summon result shows
  "Joined your team" on that card. Existing players with a full team see no change.
- Tutorial gets two guided taps after the summon (the coach rings the real buttons, like step 1):
  "Add to team" (only when a slot is empty after the change above, e.g. the player removed someone) and
  **"Level up"**: open the starter and tap **Level up** a few times (a Common to its cap of 10 costs 1,935 gold; a Rare
  to 20 costs 15,295, more than the 5,000 start, so the coach stops at "spend what you have"). Then "Auto-equip" once the first gear drops (the gear tip becomes a coach
  step).
- Tests: tutorial order test; summon into an empty slot; a full team unchanged; save unchanged (team list only).

```
 SUMMON RESULTS                               HEROES > YSOLDE (tutorial step 5)
 +-----------+-----------+-----------+        +--------------------------------------+
 | [Rare]    | [Common]  | [Epic]    |        |  Ysolde Emberlash   ** Rare  Lv 1/20  |
 | Wren      | Bram      | Hilde     |        |  [ model ]                            |
 | NEW       | NEW       | NEW       |        |  XP [=----------------]  73 / 62      |
 |           |           | Joined    |        |                                       |
 |           |           | your team |        |  ( ring ) [ Level up 1,935 gold ]     |
 +-----------+-----------+-----------+        |           [ Level up to max ]         |
  "Hilde joined your team (slot 4)."          |  "Gold buys levels. You have 5,000."  |
               [ Summon again ]  [ Done ]     +--------------------------------------+
```

### Change B - Chapter 1 that the real start can win (balance: owner's OK)

Goal: a player who adds one summon and does nothing else wins 1-1 to 1-5 at 70%+ and 1-6 at 50%+ on auto; a player
who also trains wins 1-6 at 80%+. Options (pick one; numbers to be fitted with `-- ftue bosses 200`):
- B1: two enemies per wave through 1-4 (today: through 1-2), three from 1-5. Smallest change, keeps the curve.
- B2: a chapter-1 ease (`Curve.ChapterFix[0]`, e.g. 0.85) on top of B1 for 1-5 and 1-6.
- B3: the 1-6 boss at x1.6 HP in chapter 1 only (today x2.2 everywhere).
Act I's web-parity tests divide the Unity ease back out (`CampaignEase`), so B2/B3 go through the existing ease path.
After: `campaign 60`, `roles`, `campaign 200` on 1-3..1-6, `-- ftue` (day-1 median and first-loss minute), stage-enemy
fixture untouched for B2/B3 (B1 changes wave sizes, so the golden fixture is regenerated deliberately, L006).

### Change C - "Get stronger" on every defeat (no balance change)

The defeat card names the single biggest lever, in this order, each with a **Go** button that opens the right screen:

1. An empty team slot -> "Your team has 3 of 4 heroes" [Add a hero]
2. A team hero below the enemy level and not capped -> "Ysolde is Lv 18; this stage is Lv 24" [Level up]
3. A team hero at its cap with fodder ready -> "Hilde is at max level: rank up for +10 levels" [Rank up]
4. Capped without fodder -> "Hilde needs three 3* heroes to rank up" [Prepare] (change D)
5. Empty gear slots or gear below +N -> "4 empty gear slots" [Auto-equip]
6. Element: "Tide enemies: Gale heroes take extra damage. Try a Flame hero" [Edit team]
7. Otherwise -> "Replay 4-5 for XP and gold" [Replay 4-5]

Same panel on the Auto Climb / Replay summary when it ended on a loss. Pure logic in `Core` (a `StrengthAdvice(Game,
stage)` function) with a test per rule; UI in the existing results card, phone-scale and matrix shots (L083, L109, L139).

```
 +----------------------------- DEFEAT -------------------------------+
 |  Stage 4-6 · Light · Lv 24 boss                       1:42          |
 |  ---------------------------------------------------------------   |
 |  GET STRONGER                                                      |
 |  (!) Hilde and Ysolde are at max level (30/30).                    |
 |      Rank up for 10 more levels.                  [ Rank up  > ]   |
 |  (i) Jasper has 2 empty gear slots.               [ Auto-equip > ] |
 |  ---------------------------------------------------------------   |
 |  [ Back to Map ]      [ Edit Team ]      [ Retry ]                 |
 +--------------------------------------------------------------------+
```

### Change D - Rank-up helper: "Prepare fodder for <hero>" (no balance change)

- The hero page at the cap shows the next star as a goal with a progress line: "Rank up to 4*: 1 of 3 fodder ready ·
  6,000 gold". A first-cap tip explains fodder once.
- **Prepare** opens a plan built by the existing planner (`PlanRankAll` with a target): which spare Rares become 3*
  fodder, the gold, and what's missing ("2 more Rares"). One **Prepare all** tap carries it out (Undo as for release).
- Rank up all: team first, then saved teams, then the bench (today: strongest first, bench included).
- A "too many 1* heroes" nudge on the roster (over 40): release extras for essence or feed them to Commons.
- Tests: plan for a 3* team hero from a mixed roster; team-first order; never an Epic+ or last copy (existing rules).

```
 HEROES > HILDE · ***  Epic  Lv 30/30  MAX
 +---------------------------------------------------------------+
 |  NEXT STAR: ****  (level cap 40)                              |
 |  Fodder  [ 3*Wren ] [  ?  ] [  ?  ]   1/3 ready  · 6,000 gold  |
 |  ------------------------------------------------------------ |
 |  PREPARE 2 MORE                                               |
 |   Bram  2* -> 3*  needs Lv 20 (12,400 g) + 2 x 2* (have 5)  ok |
 |   Tamsin 2* -> 3* needs Lv 20 (15,295 g) + 2 x 2* (have 3)  ok |
 |   Total 35,695 gold (you have 126,892)                         |
 |                         [ Prepare all ]   [ Rank up Hilde ]    |
 +---------------------------------------------------------------+
```

### Change E - Boss and floor pacing (balance: owner's OK; the display part is not balance)

- **Gate on real teams:** add the random-collection column (`-- ftue bosses`) next to the curated one; target a random
  first-week team at 55%+ on every Act I boss at the probe's stars, level and gear (today 22-76%).
- Then ease the bosses below it (4-6, 5-6, 8-6, 9-6, 10-6) through `Curve.StageEase` (the existing per-stage path), or
  lower `Curve.BossHp` 2.2 -> ~1.8 for Act I only. Fitted at 200 runs; mid and strong curated teams must stay at or above
  today's numbers (they only get easier).
- **Floors:** show "Recommended ****" and team power instead of a bare level, and show the real enemy level (floor 10:
  Lv 50 ***** , not 58). Optional balance: remap `DungeonIdx` so floor 10 copies stage ~50 (Lv 50 shown and real) rather
  than 57. A web-parity fixture covers `DungeonIdx`; the remap would be a deliberate Unity-only change like `CampaignEase`.

```
 HALL OF ECHOES                    Today: Tide · 2 runs left
 +---------------------------------------------------------+
 |  Floor 7    Rec. ****  ·  power 18,400   [ cleared ] >  |
 |  Floor 8    Rec. ****  ·  power 23,900   [ Fight  ]  >  |
 |  Floor 9    Rec. ***** ·  power 31,000   your team 21,7k|
 |  Floor 10 * Rec. ***** ·  power 38,500   boss · 1 Tome  |
 +---------------------------------------------------------+
```

### Change F - "What's next" for the first week (no balance change)

- A thin **next-goal strip** on Home above Continue, one line, from a `Core` rule list: "Arena opens at stage 2-6 (3
  stages)", "Rank up Hilde: 1/3 fodder", "Titan: 3 tries today", "Trade 405 essence for 3 Mystic Shards".
- Locked modes visible with their unlock stage (Trials tab before stage 6 shows Dungeons "Opens at 1-6").
- Hard mode: a one-time tip the first time its toggle is shown, and Hard hidden until chapter 1 is cleared.

```
 +--------------------------------------------------+
 | SIGILBOUND          Renown 3  [==---]            |
 | [Login · Claim] [Quests 2/5] [Achievements 1]    |
 |                                                  |
 |            (team on the 3D stage)                |
 |                                                  |
 | > Next: Arena opens at 2-6 · 3 stages to go      |
 | [========  CONTINUE · STAGE 2-3  ========]       |
 | Home  Battle  Heroes  Summon  Trials  Friends    |
 +--------------------------------------------------+
```

## 6. Top 5 for the owner (in the lead's summary)

| Option | What the player gets | Balance? | Size |
|---|---|---|---|
| **A** First team | Summons fill the team; tutorial levels a hero with the starting gold | No | small (Core + Tutorial + summon card) |
| **B** Chapter 1 ease | 1-3..1-6 winnable by the real start | **Yes** | small (wave size / ease) + probes |
| **C** Get stronger | Every defeat says what to do, with a Go button | No | medium (Core rules + results card) |
| **D** Rank-up helper | The 4* wall becomes a visible goal with one-tap fodder prep | No | medium (planner exists) |
| **E** Boss and floor pacing | Bosses fair for real teams; floors show recommended stars and the real level | **Yes** (floor display: no) | medium; needs the probe gate first |

Recommended order: A + C first (one stage, no balance), then D, then B and E with the owner's numbers. Each ships as its
own release-train stage with phone-scale and matrix shots from a real build (L004, L083, L109, L139).

## 7. Reproduce

```
cd unity/Tools~/models && node prepare-models.mjs
cd unity/Tests~ && dotnet run -c Release -- ftue 20         # sections 1-2 (~25 s)
cd unity/Tests~ && dotnet run -c Release -- ftue bosses 200 # sections 1.1, 2.2 (~20 s)
cd unity/Tests~ && dotnet run -c Release -- ftue follower 300 [idx/ease/idx/ease ...] # section 8 (~1 min)
cd unity/Tests~ && dotnet run -c Release -- campaign 60     # section 0
cd unity/Tests~ && dotnet run -c Release -- roles
```

## 8. Built: "A smoother first hour" (changes A and C, no balance change)

| Change | Code | Tests |
|---|---|---|
| A: a summon joins an empty team slot, strongest first; a full team is never touched; the summon card says "<name> joined your team" | `Game.FillTeam` / `LastJoined` (Core/Game.cs), Screens.cs `DoSummon` | FtueTests "ftue A" (5 checks) |
| A: tutorial step 4 rings **Train** on the hero page until a level is bought (the Train row is reported in screen space from inside the scroll view) | Client/Tutorial.cs `NoteTrain` / `TrainRect`, Screens.cs `DrawHero` | source check |
| C: a campaign defeat shows the single biggest fix and a button: empty slot -> Edit Team; a much stronger bench hero -> Edit Team; spare gear for an empty slot -> Auto-equip (then Edit Team); under-levelled with gold -> Train (hero page); capped and ready -> Rank Up; capped without fodder -> Open Hero (says what the rank-up needs); else replay advice | Core/StrengthAdvice.cs, `Words.AdviceButton` (Core/UiLayout.cs), BattleController.cs campaign defeat, `App.OpenHero` | FtueTests "ftue C" (12 checks); UX rule 7 (Words vocabulary) |

| E (display): dungeon floors show the enemies' real level and the recommended stars (floor 10: "Lv 50 · Rec. 5★", was Lv 56 / boss 58); the enemies' level plates match | `Trials.FloorLevel / FloorStars / FloorLabel`, TrialsScreens.cs, dungeon `ShownLevel`; ParityTests skip the web's shown level for dungeons only | FtueTests "ftue E" (4 checks) |

No curve, roster, reward or speed change: `campaign 60` and `roles` are identical to section 0 (Act I 96.5 / 99.0, Act II 87.8 / 94.5; roles spread 6.7).

### 8.1 Sim: the tutorial follower (`-- ftue follower 300`)

A new player who does only what the tutorial says (summon every shard, train the hero it points at with the starting gold,
Auto-equip drops, claim quests, push the campaign, replay after a loss). 300 runs, first 60 minutes:

| | Chapters 1-2 done in the first hour | Median minute | Runs stuck (3+ losses) at 1-3 / 1-6 / 2-2 |
|---|---|---|---|
| Before (summons stay on the bench, generic defeat text) | **0 / 300** | - | 162 / 166 / - (never got there) |
| A only | 97 / 300 | 42 | 5 / 251 / 96 |
| A + C (taps the advice button) | **235 / 300** | **24** | 1 / 127 / 59 |

### 8.2 Why B (chapter 1 ease) was dropped

With A + C in, easing 1-3..1-6 (or only 1-6 and 2-2) moved the wall instead of removing it: the best variant (1-5 x0.9,
1-6 x0.8, 2-2 x0.85) took chapters 1-2 in the first hour from 162 to 172 of 200 runs, and 2-3 / 2-6 got the losses 1-6
lost. The remaining gap is team power (two Commons capped at 10, no rank-up), which D addresses. No balance change ships.

### 8.3 Proof still owed (L004)

Real-build shots at phone scale and the matrix (L083, L109, L139) of: the summon card with "joined your team", tutorial
step 4 ringing Train on a fresh save, and a campaign defeat card with each advice line (the strip wraps up to 90
characters). Requested from the lead / Release Captain with the next batched build; not dispatched by this session.

## 9. Built: balance pass B + E (own PR, owner's GO)

Numbers picked from the probes (owner rule 2026-12-05: agents choose, the owner gives the final GO). All through the
existing per-stage path `Curve.StageEase` (web parity divides it out; enemies and the stage-enemy fixture unchanged):

| Stage | Ease | Why |
|---|---|---|
| 1-6 (idx 5) | x0.85 | B: the first boss, the biggest first-hour wall for a tutorial follower after A + C |
| 2-2 (idx 7) | x0.90 | B: where the 1-6 wall moved to (chapter 2's x1.14 factor meets Commons capped at 10) |
| 4-6, 5-6 | x0.925, x0.90 | E: random first-week teams 39% / 33% |
| 8-6, 9-6 | x0.95, x0.95 | E: 42% / 43% |
| 10-6 | x0.85 | E: 23% (Act I finale) |

Fitted with `-- ftue fit 400` (gentlest ease, steps of 0.025, that lifts a random Common/Rare/Rare/Epic team at the
probe's stars, level and gear to 55%). B was first measured without A + C as "moves the wall" (8.2); with A + C in it
still helps the first hour a little and costs nothing elsewhere, so it ships in the smallest form (two stages).

**Before / after** (A + C in both):

| Measure | Before | After |
|---|---|---|
| Random first-week team on Act I bosses (`ftue bosses 400`) 4-6 / 5-6 / 8-6 / 9-6 / 10-6 | 39 / 33 / 42 / 43 / 23% | 56 / 60 / 56 / 57 / 60% |
| Curated mid team, `campaign 200`, same bosses | 90 / 73 / 92 / 97 / 89% | 98 / 98 / 96 / 100 / 100% |
| Real start + a Rare at 1-6 (probe stars/gear) | 34% | 76% |
| `campaign 60` Act I L/S / triangle (mid) | 96.5 / 99.0% | 98.9 / 99.2%; Act II unchanged (87.8 / 94.5) |
| `roles` | spread 6.7 | 6.7 (unchanged) |
| Tutorial follower + advice: chapters 1-2 in the first hour (`ftue follower 300`) | 235 / 300, minute 24 | 247 / 300, minute 23 |
| Engaged player (`ftue 20`), first loss | minute 17 (25/60 at 1-6) | minute 22 (10/60 at 1-6) |
| Engaged player, stage at 15 min / day 1 / day 3 / day 4 / day 7 / day 14 | 11 / 23 / 29 / 30 / 37 / 38 | 12 / 24 / 32 / 35 / 37 / 39 |
| Runs stuck (3+ losses) at 4-6 / 5-6 | 47 / 39 of 60 | 34 / 30 of 60 |

What it does not fix: the week-2 plateau (stage ~37-39 from day 6 to day 14) is the 3* -> 4* rank-up wall, not stage
difficulty; that is change D. Act II (13-6, 15-6) is untouched. Test change: RelicTests' boss-stage Hell's Puzzle check moved
from 1-6 to 2-6 (with 1-6 eased, two of the three seeded replays no longer opened the puzzle on the boss).

## 10. Built: rank-up helper (change D, no balance change)

| Change | Code | Tests |
|---|---|---|
| **Prepare fodder** on the Rank Up panel: when the safe fodder at the hero's star is short, plans making it from spare heroes, building up from 1-star duplicates where needed (spare Rares are mostly last copies, so a 3-star fodder usually starts as a Common: 1 -> 2 -> 3 stars), shows rank-ups, heroes used and gold, and carries it out on a confirm. All the usual protections hold | `Game.FodderReady`, `Game.PlanFodder` / `MakeFodder` (Core/Roster.cs), RankUpPanel.cs `DrawPrepare` / `AskPrepare` | FtueTests "ftue D" (7 checks) |
| Rank up all: team first, then saved teams, then the bench (was strongest first, bench included) | `PlanRankAll` order | "ftue D: Rank up all spends on the team first" |
| Hero page at the cap: counts **safe** fodder and always opens Rank Up ("Rank Up · Prepare fodder" when short). Before, the button's enabled state counted Epics a player could only pick by hand with a danger warning, so it looked ready when auto-fill could fill nothing (lesson L261) | Screens.cs `DrawHero` | source check |
| The defeat advice for a capped hero without fodder points at Prepare fodder | Core/StrengthAdvice.cs | |

**Sim** (`-- ftue 20`, 21 days, engaged player; the helper taps Prepare fodder when stuck on a stage, 3+ losses):

| Stage reached, median (p10) | Day 1 | Day 5 | Day 7 | Day 10 | Day 14 | Day 21 |
|---|---|---|---|---|---|---|
| Without (team rank-ups only) | 23 | 36 | 37 | 38 | 38 (30) | 39 (32) |
| With Prepare fodder | 23 | 29 | 35 | 38 | **41 (33)** | **43 (35)** |

It breaks the week-2 plateau (team heroes reach 4 stars; progress continues after day 10 instead of stopping at 38-39).
The cost is gold: used on the first wall (days 3-5) it competes with gear upgrades and that player is slower for a few days.
Gold stays the binding currency, which is RETENTION's intent for the Market. No balance change: `campaign 60` and `roles` unchanged.

## 11. Built: "What's next" on Home (change F, no balance change)

The line under the Home title (it showed "Campaign 23/90 · 47 heroes · 12 wins") shows the next goal while there is one, in
gold, and opens the place it names on a tap; otherwise the stats come back. Same rect in both orientations, so the Home
layout does not move. Rules, first that holds (`HomeNext.Goal`): an empty team slot with a spare hero -> Heroes; the next
mode to open and how many stages away ("Next: Dungeons open after stage 1-6 (6 stages to go)", then the Arena) -> Trials;
the strongest capped team hero below 6 stars and its safe fodder ("Next: rank up Hilde to 4 stars (1 of 3 fodder ready)")
-> its page (Rank Up and Prepare fodder); essence enough for a Mystic Shard -> Summon (the Exchange). No star glyph in the text.
Tests: FtueTests "ftue F" (8 checks). The existing Home shots (phone tour, every matrix shape) show it: a fresh save shows
the Dungeons line, the matrix save its rank-up line. Also from F (same stack, PR after #164): **Hard mode opens with chapter 1 cleared** (`Game.HardUnlock = 6`, `HardUnlocked`;
`HardOpen` requires it, so Auto Climb, the map switch, the Modes card and HomeNext all follow), and the Home line names it
with the Dungeons ("Dungeons and Hard mode open after stage 1-6"). **Locked-mode teasers already existed**: the Modes and
Trials screens show Dungeons and Arena as locked cards with "Clear stage 1-6 / 2-6 to unlock" and a progress bar (the audit
missed them); the Home line now adds the same teaser where the player looks first.

## 12. Owner card: Skill Tomes in week 1 (balance, for the owner's choice)

Today a new player gets about 3 Skill Tomes in the first two weeks, all from achievements (Hard and dungeon boss first
clears come later), so the skill upgrade system is effectively closed in week 1; stage 13 adds roughly 2 more in week 1
(weekly quests) and the calendar and Renown add more from day 10 on. A skill level costs level + 1 Tomes and adds 8% to
that skill (to +24% at Lv 4). Measured with `-- ftue tomes 20` (60 runs, engaged player spending every Tome on its
strongest hero's skills, last skill first): extra Tomes hardly change the pace (stage reached on day 7 / day 14 within
one stage of today, inside the probe's noise), so this is about the player having something to do with the system in
week 1, not about speed. All three are one-time grants that cannot be farmed.

| Option | Tomes by day 7 (median) | Stage day 7 / day 14 | Lifetime cost |
|---|---|---|---|
| Today | 3 | 39 / 39 | - |
| A. 1 Tome on each Act I boss first clear (1-6 ... 10-6) | 9 | 40 / 40 | 10 Tomes once |
| B. Welcome week: +1 Tome for finishing all dailies on days 1-7 | 7 | 38 / 39 | 7 Tomes once |
| C. 1 Tome on the 2-6, 4-6 and 6-6 first clears | 5 | 38 / 39 | 3 Tomes once |

Recommendation: **A**. It ties the first skill upgrades to the boss wins that already feel like milestones, and its 10
Tomes are under two weeks of a month-1 player's post-stage-13 Tome income (0.86 a day in RETENTION 5.2).
