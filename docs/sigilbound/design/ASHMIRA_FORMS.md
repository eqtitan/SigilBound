# Ashmira Emberseed: two forms (design draft for owner approval)

Owner decision 2 Dec 2026: Ashmira has two forms. **Form 1, Orchard Warden (Support)** and **form 2, Ember Queen
(Attack)**. She is Flame and Mythical (see MYTHICAL.md), uses concept D, and looks the same as drawn. This is a new
battle mechanic: nothing is coded until the owner approves it.

## The switch
| Option | How it works | Feel |
|---|---|---|
| **A. Ultimate switches (recommended)** | Her third skill in form 1, "Ripen", heals the team, then she becomes the Ember Queen for 3 of her turns, then returns | The player sees the switch coming and can plan around it |
| B. Low HP | At 50% HP she switches for the rest of the fight | Dramatic, but can't be controlled |
| C. An ally falls | When any ally falls she switches for the rest of the fight | A "vengeance" moment; can't be controlled |

## Skills (first numbers; the economy designer and the sims set the final ones)
**Form 1: Orchard Warden (Support, scales with ATK for healing)**
1. Seed Toss: one enemy, 1.0x ATK, 50% chance to Burn for 2 turns.
2. Pomegranate Grace: all allies, Heal 30% and Cleanse, cooldown 4.
3. Ripen: all allies, Heal 20% and Revive (a fallen ally comes back at 20% HP, 3 turns), then switches to form 2 for 3 turns, cooldown 6.

**Form 2: Ember Queen (Attack)**
1. Seed-Blade: one enemy, 1.3x ATK, Burn for 2 turns.
2. Orchard Blaze: all enemies, 0.8x ATK, 2 hits, 50% chance of DefDown for 2 turns, cooldown 3.
3. Heart of the Pyre: one enemy, 3.0x ATK; more damage per Burn stack on the target, cooldown 4.
While in form 2: ATK +30% and DEF -15%; her turn meter fills 10% when she switches.

## What the game needs (engineering)
- `HeroDef.FormSkills` (the second skill set) plus `FormStat` changes; a `FxType.Form` effect that holds the form for N
  of her turns; `Battle.cs` picks skills from the active form. Skill text, the AI target picker, the turn bar and the
  save don't change (forms only exist in battle).
- UI: her bar's level badge gets a small form icon; a "Ember Queen!" banner and a one-second transformation beat.
- Tests: switching, the timer counting her own turns only, the revive plus switch in one action, Titan fights.

## Art (one rig, swappable parts; built after this is approved)
- Base model: concept D, same body and skeleton in both forms.
- Form 2 parts on the same rig: the horns ignite (an emissive horn material plus ember VFX at the tips), the tail tip
  burns, the pomegranate (right-hand socket) is swapped for a flaming seed-blade (a separate mesh on the same socket),
  and the cape hem glows (the material swaps; no new cloth chain).
- Clips: one shared idle and hit set, and form-specific strike, cast and ultimate clips; the transformation as one
  0.8-second clip. Every frame is checked in both forms.
- Readability: form 2 must read at 70 px from the horns, blade and glow alone.

## Store note
Concept D as drawn was approved by the owner on 2 Dec 2026, accepting a likely rating change (the visible cleavage).
`docs/sigilbound/store/READINESS.md` item 10 needs a "suggestive themes: mild" answer before launch, so the rating may
become PEGI 12 or ESRB Teen.

## Owner approval (2 Dec 2026)
Approved: earned quest line, crimson #ff3b5c frame with a gold rim, ember-orbit aura, "MYTHICAL!" fanfare, multiplier 1.7 (the economy designer checks it in the sims), the switch by ultimate ("Ripen", 3 of her turns), the form 2 look and skills as drafted. The 3D build starts now; engineering follows after the model.
