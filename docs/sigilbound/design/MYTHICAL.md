# Mythical rarity (design draft for owner approval)

Owner decision 2 Dec 2026: Ashmira Emberseed is the game's first **Mythical** hero, a new tier above Legendary.
This draft lists what a new tier touches. Nothing is coded until the owner approves it. The economy designer
checks the numbers before the build.

## What exists today (code facts)
- `Rarity { Common, Rare, Epic, Legendary }` (`Core/GameData.cs:11`). Stats scale with `RarityMult`: 1.0 / 1.15 / 1.32 / 1.5.
- Summons: Worn shards give 70/27/3/0, Mystic 0/82.5/15/2.5 with Legendary pity at 60, Radiant 0/0/85/15 with pity at 10 (`ShardRates`, `ShardPity`).
- Level cap = stars x 10, up to 6 stars. Legendary has a battle aura (`CharacterView.cs:365`), a summon fanfare and a
  "LEGENDARY!" modal (`Screens.cs:616-621`), and rarity letters in `Ui.cs:188`, `RosterUi.cs:187` and `SettingsScreen.cs:169`.
- The game is fully free: no shop and no paid summons (ROSTER.md section 2).

## Proposal
| Item | Proposal | Why |
|---|---|---|
| Enum | `Rarity.Mythical` added after Legendary, so `>= Legendary` checks still include it | Saves stay compatible (rarity is stored by hero id, not by value) |
| Stat multiplier | 1.7 (Legendary 1.5) | The same step as Epic to Legendary (+0.18) plus a little, so she isn't a must-have |
| Frame colour | Ember crimson `#ff3b5c` with a gold inner rim (Legendary `#ffb02e`) | Readable beside Legendary's gold; not an element colour |
| Card and battle look | Legendary aura plus a slow ember-orbit ring; summon fanfare "MYTHICAL!" in crimson | Rarity reads as finish (ART_DIRECTION 1.4) |
| How you get her | **Not from random shards.** Earned: a Mythical quest line ("The Ember Orchard"), finished across Act 2 chapter 14 (The Ember Groves), costing 1 Mythical Seed per step over about 3-4 weeks of play | A free game shouldn't hide its top tier behind a lottery; earned keeps it fair and fits the chapter |
| Duplicates and stars | Starts at 5 stars; the 6th star from Mythical Seeds (no duplicates needed) | No duplicate grind for a one-of-a-kind hero |
| Short label | "M" / "Myth." | Matches the C/R/E/L letters |

## Options for the owner
1. **Earned only (recommended):** the quest line above.
2. A Radiant shard rate of 0.5% with its own pity: more exciting, but a lottery for the top tier.
3. Both: earned for sure, with a small shard chance for an early copy.

## Touches
GameData (enum, RarityMult, rates if option 2), Game (pity counters if option 2), Ui/RosterUi/SettingsScreen labels,
Screens summon modal, CharacterView aura, the portrait frame and the rarity frame colour, roster.py targets,
balance sims (`-- campaign 60`, `-- roles`), tests for the enum order and save load. The economy designer signs off the
seed income and the stat multiplier.

## Owner approval (2 Dec 2026)
Approved: earned quest line, crimson #ff3b5c frame with a gold rim, ember-orbit aura, "MYTHICAL!" fanfare, multiplier 1.7 (the economy designer checks it in the sims), the switch by ultimate ("Ripen", 3 of her turns), the form 2 look and skills as drafted. The 3D build starts now; engineering follows after the model.

## Owner decision: the Ember Orchard (2 Dec 2026, asked by the systems session with the question tool)
The open points of the quest line, answered by the owner: **when the player wins 14-6, a secret part of the map opens with
100 stages; each stage gives 1 Mythical Seed, and 100 Seeds build the Mythical hero.** Her 6th star: **"ranked up the same way
as all other ranking up"** (fodder of the same stars and gold; no Seeds).

## As built (branch aaa/ashmira-systems)
- `Rarity.Mythical` after Legendary (`>= Legendary` and `>= Epic` include it); `RarityMult` 1.7; natural stars 5; essence value
  1000 (never paid out: see below); labels M / Myth.; colours by palette mode: #ff3b5c (default and red-green) and mint #2affb0
  in the blue-yellow mode, where Epic is the crimson (Tests~ a11y keeps every tier at least 10 / 15 apart).
- Never summoned: `GameData.Summonable` and `Game.SummonPool` leave Mythical out; the shard rates are unchanged.
- One of a kind: `Game.Release` refuses her and `IsProtected` always protects her ("Mythical"), whatever the danger toggles, so she
  is never released or used as rank-up fodder.
- The Ember Orchard (`Core/Orchard.cs`, client `OrchardScreen.cs`): opens when 14-6 is won (a one-time "A secret path opens"
  pop-up, then a card on the campaign list and on the world map); 100 stages in ten groves, played in order, a boss every 10th;
  enemies from the frozen Act II pool (L006), half of them Flame; each first clear gives 1 Mythical Seed and guaranteed gear
  (5 stars on bosses, 4 otherwise), and a boss's first clear triple gold; replays pay what replaying the Ember Groves pays (owner decision 2026-12-03,
  below); "Awaken Ashmira" spends 100 Seeds once, with the "MYTHICAL!" fanfare in crimson. Saved under an optional
  `"orchard"` key (cleared, seeds, built), absent until started.
- Battle look: the Legendary aura plus an ember-orbit ring of three crimson and gold embers (`SkillFx.EmberOrbit`).

### Orchard difficulty (`-- orchard 100`)
Enemies are 14-1's (as eased) times 0.82 at stage 1, rising 0.0032 a stage (+39% by stage 100). Teams at 6 stars, level 60,
Mythic +10 gear; "strong+Ashmira" is after she is built:
    ORCHARD   1      mul 1.696: mid 100%  strong 100%  strong+Ashmira 100%
    ORCHARD   5      mul 1.723: mid  96%  strong 100%  strong+Ashmira 100%
    ORCHARD  10 boss mul 1.756: mid 100%  strong 100%  strong+Ashmira 100%
    ORCHARD  20 boss mul 1.822: mid  26%  strong 100%  strong+Ashmira 100%
    ORCHARD  30 boss mul 1.888: mid  90%  strong 100%  strong+Ashmira 100%
    ORCHARD  40 boss mul 1.955: mid  64%  strong 100%  strong+Ashmira 100%
    ORCHARD  50 boss mul 2.021: mid  19%  strong  95%  strong+Ashmira 100%
    ORCHARD  60 boss mul 2.087: mid  56%  strong 100%  strong+Ashmira 100%
    ORCHARD  70 boss mul 2.153: mid   0%  strong  97%  strong+Ashmira  99%
    ORCHARD  80 boss mul 2.219: mid   8%  strong  91%  strong+Ashmira 100%
    ORCHARD  90 boss mul 2.286: mid   6%  strong  95%  strong+Ashmira 100%
    ORCHARD  99      mul 2.345: mid  70%  strong  98%  strong+Ashmira 100%
    ORCHARD 100 boss mul 2.352: mid   0%  strong  85%  strong+Ashmira  99%
A strong team finishes all 100; a mid team gets a fair way and then needs to grow. Campaign 60 is unchanged (identical output
before and after) and roles moved by noise only (spread 6.8 -> 6.7 points).

## Owner decision: Orchard rewards on the first clear only (3 Dec 2026)
The in-house test of stage 11 (build 628, `docs/sigilbound/qa/inhouse-2026-12-03-36004c5.md` 2c item 7) found that every Orchard win
paid guaranteed gear and every boss replay triple gold, so Orchard 10 was the best gold and 5-star gear farm in the game. The owner
decided: **triple gold and guaranteed gear (5 stars on bosses) on the FIRST clear of each stage only; replays pay normal campaign
rewards.** As built (`Game.OrchardRewards`, `CompleteOrchard`): a first clear pays 3x 14-6's replay gold (16,416), its XP, the
Seed and a 4-star item (5 stars on every tenth stage); a replay pays 14-6's replay gold (5,472) and XP and the campaign's gear roll
(90% on a boss stage, 45% otherwise, mixed rarity, as 14-6 and 14-5). AshmiraTests checks both.

`-- orchard 60` after the change (difficulty is unchanged by it; the probe plays fixed teams, L115):
    ORCHARD   1      mul 1.696: mid 100%  strong 100%  strong+Ashmira 100%
    ORCHARD   5      mul 1.723: mid  95%  strong 100%  strong+Ashmira 100%
    ORCHARD  10 boss mul 1.756: mid 100%  strong 100%  strong+Ashmira 100%
    ORCHARD  20 boss mul 1.822: mid  27%  strong 100%  strong+Ashmira 100%
    ORCHARD  30 boss mul 1.888: mid  88%  strong 100%  strong+Ashmira 100%
    ORCHARD  40 boss mul 1.955: mid  60%  strong 100%  strong+Ashmira 100%
    ORCHARD  50 boss mul 2.021: mid  17%  strong  97%  strong+Ashmira 100%
    ORCHARD  60 boss mul 2.087: mid  63%  strong 100%  strong+Ashmira 100%
    ORCHARD  70 boss mul 2.153: mid   0%  strong  97%  strong+Ashmira 100%
    ORCHARD  80 boss mul 2.219: mid  10%  strong  87%  strong+Ashmira 100%
    ORCHARD  90 boss mul 2.286: mid   2%  strong  97%  strong+Ashmira 100%
    ORCHARD  99      mul 2.345: mid  67%  strong  97%  strong+Ashmira 100%
    ORCHARD 100 boss mul 2.352: mid   0%  strong  88%  strong+Ashmira 100%

## Owner decision: triple gold on boss first clears only (3 Dec 2026, second)
The re-check of build 631 (`docs/sigilbound/qa/inhouse-2026-12-03-4b60cd1.md` 2c item 3) noted that triple gold on every first
clear raised the Orchard's first-clear gold from about 656,640 to 1,641,600. The owner decided: **triple gold on BOSS first clears only,
like the campaign; every first clear still gets the guaranteed gear (4 stars, 5 on bosses); replays stay normal.** As built: a normal
stage's first clear pays 5,472 gold (14-6's replay gold), a boss's 16,416; first-clear gold over the 100 stages is 656,640 again.
AshmiraTests checks it.

`-- orchard 60` after the change (difficulty unchanged):
    ORCHARD   1      mul 1.696: mid 100%  strong 100%  strong+Ashmira 100%
    ORCHARD   5      mul 1.723: mid  95%  strong 100%  strong+Ashmira 100%
    ORCHARD  10 boss mul 1.756: mid 100%  strong 100%  strong+Ashmira 100%
    ORCHARD  20 boss mul 1.822: mid  27%  strong 100%  strong+Ashmira 100%
    ORCHARD  30 boss mul 1.888: mid  88%  strong 100%  strong+Ashmira 100%
    ORCHARD  40 boss mul 1.955: mid  60%  strong 100%  strong+Ashmira 100%
    ORCHARD  50 boss mul 2.021: mid  17%  strong  97%  strong+Ashmira 100%
    ORCHARD  60 boss mul 2.087: mid  63%  strong 100%  strong+Ashmira 100%
    ORCHARD  70 boss mul 2.153: mid   0%  strong  97%  strong+Ashmira 100%
    ORCHARD  80 boss mul 2.219: mid  10%  strong  87%  strong+Ashmira 100%
    ORCHARD  90 boss mul 2.286: mid   2%  strong  97%  strong+Ashmira 100%
    ORCHARD  99      mul 2.345: mid  67%  strong  97%  strong+Ashmira 100%
    ORCHARD 100 boss mul 2.352: mid   0%  strong  88%  strong+Ashmira 100%

## The Orchard screen's layout (QA B7, build 631)
The current grove (the one with the next stage, "Grove N · next stage") is drawn first, straight under the Seeds card, then the other
groves in order. On opening, the screen scrolls only as far as that grove needs to show whole, never past the Seeds card's top, and not
at all when 100 Seeds are ready (Awaken is on the card). `Core/Orchard.cs OrchardLayout` holds the numbers; AshmiraTests checks the rule
for tap heights 48 and 56 and view heights 300-1000. The tours shoot both the opened view ("orchard") and scroll 0 ("orchard-top").

## Orchard XP (owner, build 638, 3 Dec 2026)
Stages 1, 2 and 10 all paid 16,675 XP each (14-6's replay XP), so climbing the Orchard felt like it gave nothing more. The owner asked
for XP that rises with the stage. As built (`Game.OrchardXp`): the campaign's own reward curve carried on past 14-6, so Orchard stage
k pays what campaign stage 14-6 + k + 1 would: the level-60 base (60 + 60² x 3.2 = 11,580) times 1 + 2% per stage past the reward cap
(`Curve.Act2RewardPerStage`, `RewardCapIdx` 61). The same XP on a first clear and a replay; gold and gear keep the owner's rules above.

| Orchard stage | 1 | 2 | 10 | 25 | 50 | 75 | 100 |
|---|---|---|---|---|---|---|---|
| XP each (was 16,675) | 16,907 | 17,138 | 18,991 | 22,465 | 28,255 | 34,045 | 39,835 |

Economy check: the 100 first clears pay about 2.84 million XP per hero (flat 16,675 paid 1,667,500); taking a 6-star hero from level 50 to 60 needs
357,920, so the first clears carry about eight heroes through Act II's last levels, and heroes at their cap gain nothing either way. A
replay of Orchard 100 pays 2.4x a 14-6 replay, the best XP farm in the game, but at level 70 foes that only a strong team clears
(`-- orchard 60`, unchanged by this: strong 88% at stage 100, a mid team 0%). Gold per stage is unchanged (5,472, bosses 16,416 on the first
clear), so the gold economy and the gear rules the owner set stay as they were.
