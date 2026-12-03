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

## As built (branch aaa/ashmira-systems)
- **The switch**: Ripen lays `FxType.Form` on her for 3 of her own turns (laid fresh, so the casting turn doesn't count; a turn lost
  to Stun does). Entering swaps in the Ember Queen's skills (`HeroDef.FormSkills`, a form-2 template with the same id) and her
  cooldowns (form 2's start ready the first time), applies ATK x1.3 and DEF x0.85, and adds 10% turn meter. At the end of her third
  turn she is back (event "Back to Orchard Warden"); a fallen Ember Queen is back in form 1. Cleanse and Strip leave the form alone.
  The away form's cooldowns keep counting, so Ripen's 6 runs on through her Ember Queen turns.
- **Revive** uses the game's existing Revive effect (as Solenne's Dawn Vigil): for 3 turns, an ally who would fall comes back at 20%.
- **AI**: Ripen waits until someone is below 65% HP (cast at full HP it wasted the heal and the Revive ran out unused).
- **Heart of the Pyre**: +25% damage per Burn stack on the target (up to 3 stacks: +75%).
- **Numbers tuned** with `-- ashmira` against the RosterTests yardstick for a top-tier Support (Seraphine, raised to Mythical, both
  teams filled with the classic Legendaries): the first numbers won 22-30%; shipped: Seed Toss 1.2x, Pomegranate Grace heals 40%,
  Ripen heals 30%, Seed-Blade 1.6x, Orchard Blaze 1.1x x2, Heart of the Pyre 3.6x: 49%. Her edge over Legendaries is the 1.7
  rarity multiplier, not her kit. Form stats (+30% / -15% / +10%) are as drafted.
- **Text**: Ripen's line says "then becomes the Ember Queen for 3 of her turns (Attack skills, ATK +30%, DEF -15%, Turn Meter +10%),
  then back to Orchard Warden"; the battle shows "Ripen · Ember Queen!" as the banner and the floating texts above; the hero page has a
  Forms line and lists the Ember Queen's skills (they share the slot's Skill Tome levels). SkillTextTests checks the numbers.
- **Client**: `HeroForms.Show` scales the inactive swap bone (`acc_form1` / `acc_form2` under `hand_r`) to zero; every model starts
  in form 1; the battle view follows the unit and plays a one-second beat (flame burst and a small rise) on each switch; the level
  badge carries a form dot (green leaf / flame with the turns left); form 2's attack ultimate plays `Ult_Overhead` and its
  single-target hits are melee. Form 2's horn, tail-tip and cape-hem glow are art work still to do (art hand-over).
