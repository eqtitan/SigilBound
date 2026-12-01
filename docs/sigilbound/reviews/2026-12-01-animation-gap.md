# Animation and combat feel: gap report against ANIMATION_STANDARD.md (2026-12-01)

Reviewer: character-mechanics role (`.claude/agents/character-mechanics.md`). Measured against
`docs/sigilbound/standards/ANIMATION_STANDARD.md` (PR #34, branch `docs/aaa-standards`), every rule in order.
Nothing in the game was changed for this report.

**Evidence used**
- Code: main `0ddb949` (`Client/BattleController.cs` DoAct/ShowEvents, `CharacterView.cs`, `HeroModels.cs`, `HumanoidRig.cs`,
  `Vfx.cs`, `Core/Kit/Impact.cs`, `HeroAnim.cs`, `HeroUlts.cs`, `Rig/RigProfiles.cs`).
- Real build: smoke artifact of main run 46570702077 (`17a97ef`, the last main build; later main commits are docs only):
  `shots.log` SBMOVE lines (365 lines, 6 heroes).
- Clip measurements: `unity/Tools~/models/clip_contacts.mjs` (new, read only) runs forward kinematics over
  `ubc_anims.glb` at 60 fps and finds each strike's real contact frame: the full-extension frame of the weapon hand that
  follows its fastest frame. Frame counts below are at 60 fps (one frame = 16.7 ms).
- Tests: `unity/Tests~` (ImpactTests, HdClipTests, FlightTests, MechanicsTests, TitanMechanicsTests).

**Verdict:** the structure is there (hit-stop exists, is time-based and speed-scaled; clips exist for every state; the Titan
and creatures have their own clips). The standard fails on timing precision (impact times are per weapon family, not
per clip, so several strikes land 6-21 frames after the blow), on sync (sound, sparks, numbers and the reaction all
wait until hit-stop ends: 3-13 frames late on every hit), on the motion gates (SBMOVE allows 10 cm of foot slide and 8 cm of
interpenetration where the standard says 1 cm, and only covers 6 of 158 heroes), and on camera beats and faces (absent).

Legend: PASS, PARTIAL, FAIL, with **[test]** where the standard asks for an automated check, and whether one exists today.

---

## 1. Readable beats

### 1.1 Anticipation, contact, recovery; contact = the clip's impact event. [test] - FAIL (no test)

The game has no per-clip impact events. `Impact.ImpactTime(family)` gives one normalized time per weapon family, but
families rotate clips (Daggers: Jab, Cross, Sword_Attack; Shield: Cross, Sword_Attack), so one number serves clips whose
blows land at very different times. Measured contact against the time the game uses (play speed 1):

| Clip (len) | Measured contact | Used by | Game impact | Late by |
|---|---|---|---|---|
| Sword_Attack (1.50 s) | 0.289 = 0.433 s | Blade | 0.38 = 0.570 s | 0.137 s, **8 frames** |
| | | Heavy | 0.52 = 0.780 s | 0.347 s, **21 frames** |
| | | Shield (2nd strike) | 0.40 = 0.600 s | 0.167 s, **10 frames** |
| | | Daggers (3rd strike) | 0.30 = 0.450 s | 1 frame |
| Punch_Jab (0.83 s) | 0.280 = 0.233 s | Daggers / Unarmed | 0.30 / 0.33 | 1 / 2.5 frames |
| Punch_Cross (1.00 s) | 0.300 = 0.300 s | Daggers / Unarmed / Shield | 0.30 / 0.33 / 0.40 | 0 / 2 / **6 frames** |
| Spear_Thrust (0.90 s) | 0.426 = 0.383 s | Polearm | 0.45 | 1 frame |
| Ult_DashStrike (0.93 s) | 0.304 | HeroUlts | 0.36 | 3 frames |
| Ult_GroundPound (1.07 s) | 0.406 | HeroUlts | 0.47 | 4 frames |
| Ult_LeapSlam (1.33 s) | 0.587 | HeroUlts | 0.62 | 3 frames |
| Ult_Overhead (1.20 s) | 0.514 | HeroUlts | 0.55 | 3 frames |
| Ult_Uppercut (1.00 s) | 0.383 | HeroUlts | 0.45 | 4 frames |
| Ult_Whirlwind (1.67 s) | first pass 0.360 | HeroUlts | 0.50 | 14 frames after the first pass (multi-pass spin: judge frames) |

Ult_Channel, Ult_Blessing, Ult_Twirl, Ult_Volley and Ult_TwinFlurry are casts or flurries; the hand proxy does not find their
release, so they are judged frame by frame.

**Anticipation window (0.12-0.40 s, contact time from the clip start):**
- Jab 0.23 s, Cross 0.30 s and Spear_Thrust 0.38 s pass.
- Sword_Attack 0.43 s is just over the limit. It is the blade, heavy and shield strike.
- Casters, supports and bows: no body anticipation. `Spell_Simple_Shoot` and `Pistol_Shoot` start from idle, and their only
  release motion is the first 2-3 frames of the clip. The projectile leaves 0.35 s after the clip starts, about **18 frames
  after the release pose**, while the hand is already still. MECHANICS 3.1/3.2 asks for `Spell_Simple_Enter` (gather) →
  `Shoot`; the game skips the gather.
- Signature ultimates: contact at 0.28-0.78 s (LeapSlam 0.78, Overhead 0.62, Whirlwind 0.60, GroundPound 0.43). MECHANICS
  wants charged ultimates (Enter → Channel 0.5 s → Shoot), so these are longer than 0.40 s by design. **Needs a ruling:** does the
  0.12-0.40 s window apply to ultimates? Suggested: a separate ultimate band of 0.30-0.80 s.

**Recovery:** after contact the hero holds for hit-stop + 0.12 s per damage event + 0.20 s, then runs home in 0.25 s. That is
about 0.40-0.46 s for one target, the same for every family. Heavy weapons are not longer, as the standard asks. PARTIAL.

### 1.2 Hit-stop on every damaging contact, 0.04-0.14 s, scaled `speed^-0.55`, attacker and target hold. [test] - PARTIAL (a test exists for scaling only)

- PASS: hit-stop exists (`Impact.HitStop`, `CharacterView.FreezeFor`, `HeroModel.SetFrozen`). It is in scaled seconds ×
  `speed^0.45`, so real time is `speed^-0.55`, as ImpactTests checks. Melee: attacker and targets hold. Ranged: the target holds.
- FAIL, range: per-contact values go over 0.14 s. Base 0.05-0.12, +0.04 crit, +0.03 kill, ultimates 0.14, capped at 0.25:
  - Heavy crit 0.16, Heavy kill 0.15, Heavy crit + kill 0.19.
  - Daggers or Shield crit + kill 0.16.
  - Every ultimate crit 0.18, and with a kill 0.21.

  ImpactTests asserts the old 0.25 cap.
- FAIL, missing contacts:
  - The Titan's blows (`!u.Titan` skips it).
  - Counter-attacks (`CounterRoutine` strikes and `ShowEvents` shows the damage, with no stop).
  - Execute blows: shown as a DoT tick (review M1), so no stop.
  - Multi-hit skills: the family stop plays **before the first** hit and the last hit gets 0.04 s. MECHANICS 4.1 says the
    reverse: the last hit takes the family value.
- PARTIAL, snap: the pose freezes on the first frame after the impact crossing, not at the exact impact time (up to one
  frame off; at 30 fps up to 33 ms). MECHANICS 4.1 asks for a snap.

### 1.3 Hit reactions: flinch on light, stagger on heavy (crit or over 14% max HP), knock-back on ultimates; reaction on the contact frame - PARTIAL

- PASS: Hit_Chest flinch, Hit_Kneel/Hit_Head stagger on a crit or over 14% of max HP, a 0.20/0.34 m push.
- FAIL: no knock-back on ultimates. A non-crit ultimate hit under 14% plays the light flinch. (`KnockDown` only runs on
  ultimates that also Stun.)
- FAIL: the reaction starts when hit-stop **ends** (DoAct waits `stop` before `ShowEvents`, which calls `v.Hit`), so it is
  0.05-0.21 s late (3-13 frames at 1x).
- Known: the 14% threshold now fires on about 34% of hits (`Battle.Pace` 1.6, MECHANICS 3.1), and on the Titan it uses its
  placeholder 99,999,999 max HP (review M3). The random 50% block for Defense heroes (review M4) also applies.

### 1.4 VFX and sound within one frame of contact: sparks, number, hit sound, shake. [test: event times] - FAIL (no test)

| Cue | When it plays | Frames off at 1x (60 fps) |
|---|---|---|
| Swing whoosh | action start | n/a (a pre-contact cue, correct) |
| Slash trail (melee) | contact frame | 0 |
| Hit sound, impact sparks, signature motif | after hit-stop | **3-13** |
| Damage number, crit flash, crit shake | after hit-stop | **3-13** |
| Projectile arrival → hit cues (ranged) | arrival + hit-stop | **3-8** |
| Caster projectile launch | 0.35 s fixed | **~18 after the release pose** |
| Titan moves | clip events (TitanMechanicsTests) | 0 |

Shake: only crits (0.12) and Titan slams shake; there is no heavy-family or ultimate-impact shake (MECHANICS 4.2). Shakes
**add up** instead of taking the maximum (`Vfx.Sum`).

---

## 2. Motion quality

### 2.1 No pops: blends 0.10-0.25 s (idles 0.25, strike into recovery 0.10); joint speed per frame bounded. [test: SBPOSE joint speed] - FAIL (no test)

Fades in code (`HeroModels.cs`, `CharacterView.cs`, `HumanoidRig.cs`):

| Change | Fade | Verdict |
|---|---|---|
| Strike, Skill_n | 0.10 | PASS |
| Cast | 0.12 | PASS |
| Run, Ready, Stunned | 0.15 | PASS |
| Queued idle after a one-shot | 0.22 | PASS |
| Idle (default) | 0.25 | PASS |
| Idle after Recover / Revive / KnockDown | 0.20 | low for "idles 0.25" |
| **Hit** | **0.08** | FAIL |
| **Block** | **0.06** | FAIL |
| **PlayFrom** (knock-down, revive, knock hold) | **0.08** | FAIL |
| **Titan Jump_Land** | **0.08** | FAIL |
| **Defeat** | **0.30** | FAIL (over 0.25) |
| Die | 0.12 | PASS |

There is no joint-speed measure anywhere: SBPOSE logs head, top and width per frame, but not how far a joint moves
between frames. So a pop cannot be caught automatically.

### 2.2 Planted feet: slide under 1 cm in stance clips; feet never sink or float more than 2 cm. [test] - FAIL

- The SBMOVE gate is **10 cm** (`slide > 0.10f`). The standard says 1 cm.
- Real build: **12 of 25** stance clips are over 1 cm:

  | Hero | Clip | Slide |
  |---|---|---|
  | augustin | Spell_Simple_Idle_Loop | 3.3 cm |
  | augustin | Idle_Talking_Loop | 2.4 cm |
  | corran | Spell_Simple_Idle_Loop | 2.3 cm |
  | gloam | Spell_Simple_Idle_Loop | 2.3 cm |
  | augustin | Idle_Loop | 1.8 cm |
  | augustin | Idle_Torch_Loop | 1.8 cm |
  | gloam | Idle_Talking_Loop | 1.8 cm |
  | corran | Idle_Loop | 1.6 cm |
  | gloam, corran | 4 more clips | 1.2-1.3 cm |
- The measure is crude. It is the spread of the low foot samples (13 samples, 4 cm height band), so a deliberate weight
  shift counts as slide. It needs a planted-foot definition: a foot within 2 cm of its lowest height **and** slower than a
  threshold.
- Sink and float: not measured at all. No line logs foot height against the floor, and GroundClamp is on for Gloam only (L046).
- Coverage: SBMOVE runs only for heroes in `RigProfiles.Table`, which is 6 of 158 (ysolde, augustin, corran, nyssa, gloam,
  titan). The other 152 heroes play the same clips on the legacy path, unmeasured.

### 2.3 No interpenetration over 1 cm (SBMOVE intersect, standard colliders); props never through the head (headhit). [test] - FAIL

- The SBMOVE gate is **8 cm**. The standard says 1 cm.
- Real build: **10 clips over 1 cm**, 8 of them over 3 cm. Six are past 8 cm and accepted in `move_baseline.txt`:

  | Hero | Clip | Depth | Pair |
  |---|---|---|---|
  | titan | Punch_Cross | 9.9 cm | lowerarm_l / head |
  | titan | Titan_Slam | 9.5 cm | lowerarm_r / chest |
  | titan | Titan_Land | 9.3 cm | lowerarm_r / chest |
  | ysolde | Ult_TwinFlurry | 8.5 cm | forearms |
  | ysolde | Pistol_Aim_Down | 8.3 cm | forearms |
  | nyssa | Ult_TwinFlurry | 8.3 cm | forearms |
  | gloam | Pistol_Aim_Up | 8.0 cm | upperarm_r / head |
  | titan | Titan_Sweep | 5.5 cm | |
  | corran | Push_Loop | 2.7 cm | |
  | ysolde | Ult_Volley | 1.8 cm | |

  Before fixing, check which of these clips a hero really plays (L049): Pistol_Aim_Down/Up and Push_Loop are in no clip
  table.
- headhit: no check exists. No line measures a prop against the head.

### 2.4 Weight and personality: own idle, fidget, victory, defeat per role; heavy slower; casters gather - PARTIAL

- Idle per family plus a ±8% breathing desync: PASS.
- **Fidgets never play in battle.** `AnimStyle.Fidget` is only read by ShotsMode. FAIL.
- Victory: every Attack-role hero holds `Sword_Attack` at 0.5x, including bow, caster and dagger heroes. Defense uses
  Interact, HP Idle_Talking, Support Spell_Simple_Enter. PARTIAL.
- Defeat: one clip for all (Defeat_Slump, an owner decision). Accepted.
- Heavy heroes: the same strike clip and speed as blades. The only difference is a later impact time, which is actually a
  bug (section 1.1). FAIL.
- Casters gather before release: no (section 1.1). FAIL.

### 2.5 Secondary motion settles within 1 s, no jitter at rest - not measured

SpringBones and SBCAPE exist for capes (L042/L043), but nothing measures settle time or rest jitter. This belongs to the
model-standard rollout (MODEL_STANDARD 9). Flagged here; the AAA model sessions own the chains.

### 2.6 Facial animation: blinks every 3-6 s, pained face on hits, cheer on victory, eyes closed on death - FAIL

There are no face rigs (expected: the model rollout adds them) and no runtime hooks: nothing in `Client/` drives blend
shapes or face bones.

**Owner of the fix (lead, 2026-12-01):** the AAA model tooling session builds the face rig and its hooks: `Client/FaceRig.cs`
(does nothing without face blend shapes), blend shapes Blink/JawOpen/Smile/Frown from `Tools~/models/face-rig.mjs`,
`FaceRig.Expression` Neutral/Pain/Cheer/Dead, and `CharacterView` calls for hit (Pain 0.45 s), victory (Cheer, held) and death
(Dead, held), with automatic idle blinks every 3-6 s. This plan does not build a second copy. Once it merges, this work tunes
those timings against the standard (Pain on the contact frame, section 1.3).

---

## 3. Coverage

### 3.1 Every hero plays every reachable state from its family set or an approved override. [test: all-hero clip coverage] - PARTIAL

- PASS: HdClipTests checks that every clip named in `AnimStyle.Hd` exists for every hero and the Titan, and that every
  Legendary and Epic hero has a valid signature ultimate. HdClipFileTests checks the clip file.
- The test checks existence only. These states are reachable but not distinct:
  - **Ready:** Blade, Heavy, Polearm, Caster and Shield heroes fall back to idle at 1.1x. This is the allowed fallback, but
    it means half the roster has no stance change.
  - **Fidget:** never played (section 2.4).
  - **Skill 2:** a melee hero without its own `Skill_2` clip plays the next basic strike.
  - **Ultimate for Rare and Common heroes:** casters use `Spell_Simple_Shoot`, the same clip as the basic. Melee heroes use the
    strike rotation.
  - **Knock-back:** no state (section 1.3).
- Not a coverage test in the standard's sense: no test walks every hero through every state the battle can request
  (idle, ready, move, strike, cast, support, ult, hit, big hit, death, defeat, victory, fidgets, block) and checks that the
  resolved clip is right for its family or listed as an override.

### 3.2 Titan and creatures follow the same beat rules - PARTIAL

The Titan has its own clips and event times (MECHANICS 13, TitanMechanicsTests), but no hit-stop (section 1.2). The
spider-folk use `AnimStyle.Spider`; their beats are untested.

---

## 4. Camera and presentation

| Rule | State |
|---|---|
| Ultimate push-in | FAIL: none for heroes (only the Titan's breath focus and Hell's Puzzle close-up). |
| Kill punch | FAIL: none. |
| Boss arrival | PASS: LairReveal on boss stages, Titan intro. |
| Shake budget per second | FAIL: no budget, and shakes add up. |
| Shake follows Reduce Motion and the shake setting | PASS (`Access.Shake`, `Accessibility.EffectiveShake`). |
| Turn order visible, whose turn in under 0.5 s | PARTIAL: active ring highlight plus the turn strip. The read time has not been measured; the UI session owns the strip. |
| 1x/2x/3x readable | PARTIAL: hit-stop scales and idles stay at 1x, but **damage numbers age in scaled time**. They live 0.95 s at 1x but only 0.32 s at 3x, where MECHANICS 2.1 says 0.9 s unscaled. |

## 5. Sign-off

There is no matched before/after GIF tooling. The smoke tour shoots stills, and the laptop has no ffmpeg or ImageMagick.
Needed: a ShotsMode beat tour that records fixed-step frames from the battle camera at timeScale 1 and 0.5 (one attack per
weapon family, a crit, a kill, an ultimate, a multi-hit), plus a node GIF writer under `Tools~`.

---

## Fix plan (small PRs, each from the latest origin/main)

| PR | Scope | Tests added (from the [test] rules) | Visible |
|---|---|---|---|
| **A. Contact** | Per-clip impact table measured from the clips (family table as fallback). Cues and reaction on the contact frame, with hit-stop held over them. Hit-stop clamped to 0.04-0.14 s per contact. Hit-stop added to Titan blows and counters. The last hit of a multi-hit takes the family value. Beat tour and GIF tool. | A C# forward-kinematics check that every attack clip's impact is within one frame of its measured contact and inside the anticipation window. Hit-stop range for every family × crit × kill × ultimate. A contact schedule in Core with every cue at offset 0. | yes |
| **B. Blends** | Fade floor 0.10 and ceiling 0.25; idles 0.25. SBPOSE joint speed per frame in the clip tour. | A source scan of every fade literal. A smoke-check gate on joint speed. | subtle |
| **C. Casters** | Gather (`Spell_Simple_Enter`) → release, with the projectile launched on the release frame. Bow release on the shot frame. | Release-time table checked against the clips. | yes |
| **D. Feet and contact** | A planted-foot definition, a floor sink/float measure and headhit in SBMOVE, with the gates at the standard's 1 cm / 2 cm. `MoveOffsets` fixes for the clips heroes really play. | SBMOVE gates and RigLibraryTests. | yes |
| **E. Camera** | Ultimate push-in, kill punch, shake max-not-sum with a per-second budget, damage numbers on unscaled time. | Shake budget and Reduce Motion in Core tests. | yes |
| **F. Coverage** | Fidgets in battle, distinct Rare/Common ultimate and Skill 2 choices, per-family victories, ultimate knock-back. | An all-hero × all-state coverage test. | yes |

**Ruling needed from the lead or owner:** whether the 0.12-0.40 s anticipation window applies to ultimates. This report assumes
it does not, and suggests a band of 0.30-0.80 s for charged ultimates.

Not in scope here: hero meshes and weights (the AAA model sessions), the turn strip (UI session), and the review's rules
findings H1/H2/M5/M6 (balance, not feel).
