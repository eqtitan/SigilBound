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
