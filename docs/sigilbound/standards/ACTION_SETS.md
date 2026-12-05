# Action sets by rarity

Owner direction (2026-12-05): "Make part of the review process the action sequences of each hero. Common can share most action
sequences; as the rarity goes up, the more unique and dynamic the actions should be." This file is the standard: what each rarity
tier's heroes must play, how it is checked, and the tools that make it. It sits beside `ANIMATION_STANDARD.md` (how every
clip must feel) and `MECHANICS.md` (timings, families, roles). The hero review flow (`../art/HERO_PIPELINE.md` phase P5, the hero-solids lane)
checks each hero's action set against its tier here. Owned by the character-mechanics lane.

## 1. Where we start (audit, 2026-12-05)

Every hero's clip choices as the game computes them (`AnimStyle.Hd`, `HeroAnim.HdOverrides`, `HeroUlts`), probed for all 159:

| Rarity | Heroes | Distinct action sets | Same basic set as a Common hero | Own ultimate clip |
|---|---|---|---|---|
| Common | 34 | 12 | (all) | 0 |
| Rare | 50 | 18 | 32 | 0 |
| Epic | 45 | 27 | 36 | 45, but shared |
| Legendary | 29 | 24 | 14 | 29, but shared |
| Mythical | 1 | 1 | 1 | 1, plus her form swap |

- The roster plays **29 clips**. Basic attacks come in 7 strike sets; `Sword_Attack` is the strike of 66 heroes and `Sword_Idle`
  the idle of 96. What a hero plays depends on its weapon family and role, never its rarity.
- Rarity adds one thing today: from Epic up, a signature ultimate. Those are shared too: `Ult_Blessing` by 24 Epic and Legendary
  heroes, `Ult_DashStrike` by 11, `Ult_Whirlwind` by 9, `Ult_Overhead` by 7 (5 of them Legendary).
- The gaps: **Rares have nothing of their own; half the Legendaries are a Common at heart.**

## 2. The tiers

The **base set** is what a weapon family and role play today (MECHANICS 3.2 and 5): idle, ready, strike, cast, support, hit, big
hit, death, defeat, victory, fidgets, locomotion. Every tier keeps the shared **reactions** (hits, deaths, defeat) and
**locomotion** (with the foot-locked travel of MECHANICS 4.4); uniqueness is spent where a player looks: the idle, the attacks,
the ultimate, the victory.

| Tier | Plays | Unique to the hero | Rule a check can count |
|---|---|---|---|
| **Common** | the base set of its family and role | nothing required | meets ANIMATION_STANDARD; desynced idle |
| **Rare** | the base set **plus two signature touches** | the combination of touches | at least 2 touches; no two Rares of one family with the same touches |
| **Epic** | its own **basic attack** and its own **ultimate**, base set for the rest | strike (or the finisher of a 2-hit chain) and ultimate | no Epic strike or ultimate clip used by more than 2 heroes; none shared with a Legendary |
| **Legendary** | **fully its own**: idle, ready, a 2-3 hit strike chain, skill or cast, ultimate, victory | everything but reactions and locomotion | no clip shared with any other hero except reactions and locomotion; VFX and sound keyed to the clip's events; an ultimate camera beat |
| **Mythical** | Legendary, **per form**, plus the **form showpieces** | the transformation and each form's set | each form has its own idle, strike and ultimate; the swap is a staged sequence (camera, VFX, the form props swapping on a beat) |

**The strike chain** (Legendary, Mythical) is 2-3 of the hero's own strike clips in rotation: one basic attack plays one clip,
`Style.Strike` rotates through them across attacks, each with its own measured contact. **Casters are exempt** (they attack with a
cast: Seraphine, Kaelith, Ashmira in form 1); their own cast and support clips stand in for the chain. A Legendary's **flourish**
(`HeroActions` Flourish) counts as its idle beat.

**Signature touches** (Rare: pick two; any tier may add more):
- a **stance**: a bearing layer on the idle (`HeroStance`: chest, shoulders, head, weapon planted or held), as Maelis has;
- a **personal fidget**: a 1-2 s idle beat of its own (a weapon twirl, a glance at a pet, a shield knock), hand-authored;
- a **strike variant**: the family strike with its own anticipation and recovery (a timing warp plus an added pose at the clip's
  events: a flourish after the cut, a spin into the guard), from the procedural strike layer (section 4);
- a **signature effect on the strike**: the hero's motif (`HeroSignatures`) on its basic hit, timed to the contact frame;
- a **victory of its own**: a pose or a short beat instead of the role's shared one.

**Dynamic** (Epic and up) means the action moves the body through space and time, not only the arms: weight shifts into the blow,
a step or travel, a turn, an air beat, a held pose at the peak; VFX and sound land on the clip's own event frames (impact, release,
peak) within one frame (ANIMATION_STANDARD 1). Legendary ultimates also get a camera beat (the Titan's shot kinds or the hero
ultimate camera).

## 3. How it is checked

- **The per-hero data is `Core/Kit/HeroActions.cs`** (the action-sets builder lane): each hero's set, form sets and timings, applied at
  the end of `AnimStyle.Hd(id, form)`; kept apart from `HeroAnim.HdOverrides`, which holds model-safety clip swaps (gowns).
  **`Tests~/HeroActionTests.cs`** checks that every built hero's set holds what its tier requires here and that the game plays it.

- **ActionSetTests** (Tests~), roster-wide, reads the computed action set of every hero and counts the rules in the table: Rare touches, Epic and
  Legendary clip sharing, Legendary event-keyed VFX. It starts as a **ratchet**: today's numbers are the baseline, a change that
  makes any tier less unique fails, and each rollout step lowers the baseline. It becomes a hard gate when a tier is complete.
- **The animated mockup is the real build.** Each hero's review uses the build's clip tour (`clip_heroes=<id>`): a GIF of idle,
  ready, strike, ultimate, a hit and the victory from the battle camera, and the hero page. Offline renders are for working, never
  for sign-off (L004).
- **Review:** an independent reviewer agent votes PASS or FAIL on the GIFs against this tier and ANIMATION_STANDARD (every frame,
  L008). The owner sees one thing per change: the final real-build before/after, for GO / NO-GO before it joins a release build.

## 4. Tooling

| Need | Tool | Status |
|---|---|---|
| Shared base clips | Quaternius **Universal Animation Library**, free tier, **CC0** (`public/game/models/CREDITS.md`), retargeted onto the HD rig (`ubc_anims.glb`; `tools/anim-retarget` for the older rig) | in use |
| Hand-authored clips | `unity/Tools~/blenderforge/make_clips.py` (shared clips: 11 ultimates, Spear_Thrust, Hit_Kneel, Defeat_Slump) and `make_hero_clips.py` (per-hero sets; the same world-space pose builder plus a two-bone leg solver for planted feet), merged into `ubc_anims.glb` by `unity/Tools~/models/merge_clips.mjs`, which keeps the shared clips byte-exact (a Blender re-export moved Ult_Whirlwind's contact by 2 frames and renamed the clips). Impact times in `HeroUlts.Impact` / `Impact.ClipImpact`, re-measured by AnimStandardTests | in use |
| Bearing and idle life | runtime layers after the animation: `StanceLayer` (HeroStance; art/maelis-stance), `HomeLife` (Home; art/home-titan), `Travel` (foot-locked travel; art/motion-feel), `HandGrip`, body physics and springs | in use or in review |
| Strike variants for Rares | a **procedural strike layer**: per-hero timing warp of the family strike (anticipation longer or shorter, a held contact) plus added poses keyed to the clip's events | to build (rollout step 3) |
| More base and signature clips | UAL paid tier (more clips, same author; **check its licence text before buying**); more hand-authored clips in make_clips.py | to source |
| Physics-assisted keyframing | Cascadeur, for Legendary chains and ultimates (export FBX, retarget like UAL); **check the licence tier for commercial use first** | to evaluate |
| Not used | Mixamo and AI text-to-motion: their terms or training data do not give a clean licence for a shipped game; only with a written licence the owner approves | rule |
| VFX timing | clip events (`ULTS` in make_clips.py -> `Core/Kit/HeroUlts.cs`, `TitanSpec` events) drive `SkillFx` and sound | in use |

Every clip records its source and licence in `public/game/models/CREDITS.md` (L007). Every new clip passes ANIMATION_STANDARD's
checks (planted feet, no interpenetration, readable beats) in the clip tour before a hero uses it.

## 5. Rollout

1. **ActionSetTests as a ratchet** and the clip-tour GIF in the hero review (with hero-solids' HERO_PIPELINE.md).
2. **Legendaries** (29): the 14 on a Common's basic set first. Each gets its own idle, strike chain and victory; their shared
   ultimates are split so none is used twice among Legendaries.
3. **Epic ultimates**: no ultimate clip used by more than 2 Epics (Ult_Blessing: 19 Epics today); new ultimates from make_clips.py.
4. **Rares**: the procedural strike layer, then two touches each (stance, fidget, strike variant, motif, victory).
5. **Mythical**: Ashmira's form showpiece (the swap staged) and per-form strike and ultimate.

Each step is its own art change: built, reviewed by a reviewer agent, and shown to the owner as the final real-build before/after.
