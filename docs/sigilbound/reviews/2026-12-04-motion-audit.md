# Hero motion audit at the stage 12 battle camera (2026-12-04)

Character mechanics and animation lead. Read: `.claude/agents/character-mechanics.md`, `character-td.md`, the character-td
playbook, MECHANICS.md, ANIMATION_STANDARD.md, lessons L036 L049 L118-L120 L127 L128 L143. Evidence: the stage 12 candidate's
smoke artifact (run 47398702070, commit 3f1be76e, the diagonal camera) - `beats/` frames at 60 steps per game second and
`beats.log` - plus the code paths in `Client/CharacterView.cs`, `HeroModels.cs`, `BattleController.cs` and the clip file
`unity/Tools~/models/ubc_anims.glb` (gait speeds measured by forward kinematics, same reader as `clip_contacts.mjs`).

Benchmark: RAID-class collectors at a close diagonal camera - every move reads in silhouette, the body carries weight
(anticipation, a planted contact, a settle), feet stick to the ground while travelling, and turns are never seen as a pop.

## What the frames show

| Area | Verdict | Evidence |
|---|---|---|
| Hit timing (contact, cues, holds) | **good** | L118/L119 work: every cue on its contact frame in the beat log; ultimate contacts read. |
| Hit-stop cap | **gap (fixed, PR A)** | 0.25 s per action was a constant nobody enforced. A 4-hit daggers flurry with a crit kill held 0.26 s, 5 hits 0.30 s; a counter during an action added its own stop on top. |
| Attacker hold on in-place ultimates | **gap (fixed, PR A)** | Ground Pound, Whirlwind and Overhead logged `melee=0`, so only the targets held (beats.log frames 405, 550, 695, 830: `hold` lines for targets only). The standard says attacker and target both hold. |
| Beat tour coverage | **gap (fixed, PR A)** | The 20 s tour logged 5 contacts, all ultimates (frames 181-830): no basic strike, counter, Solenne or Titan was ever measured. |
| Run-in (travel) | **ART gap** | Nyssa's dash, frames 128-134: the whole lane in about 8 frames. Travel is a fixed 0.26 s with an ease-in-out whatever the distance (4-6 m at the stage 12 lane), so the body moves at 15-23 m/s on average, peaking near 2x that, while `Jog_Fwd_Loop` plays at 1.4x: its feet push at 6.0 m/s x 1.4 = 8.4 m/s. Feet skate at 2-5x their stride. |
| Return (run home) | **ART gap** | Frames 210-224: she backs home still facing the foe while `Run_Back` (aliased to `Jog_Fwd_Loop`) plays forwards - a moonwalk, again in a fixed 0.25 s. |
| Turn-to-face | **ART gap** | `CharacterView.Face` / `FaceHome` set the rotation in one frame: Nyssa's wings flip 150 degrees between frames 224 and 226. Every melee action starts and ends with a pop; counters turn in 0.10 s (fine). |
| Idles and fidgets | partial | Idles are per role and phase-desynced (MECHANICS 5). No fidget state is played in battle yet (MECHANICS 3.1 Idle_Fidget); Home plays the generic idle, not the hero's battle idle (Fennick: brief item). |
| Wind-up / impact / recovery | mostly good | Measured windows hold (AnimStandardTests). Weak spots are clip-side: `Spell_Simple_Shoot` strikes (Solenne) have no wind-up of their own; the 0.26 s run lands the hero straight into the strike with no plant. Needs new clips or a plant beat: ART. |
| Hit reactions | good | Flinch vs stagger by crit/14% HP, reaction starts on the contact frame (L119). |
| Deaths / victory | acceptable | Death01 + ground clamp (L046/L125); one victory per role. Owner wants more personality: new victory clips are ART. |
| Camera beats on ultimates | good | Push-in and shake per MECHANICS 4.2; now covered for the Titan too by the beat tour's Titan segment. |

## Fixed here (PR A, non-art: timing rules and gates, auto-merge after gates)

1. **Hit-stop cap enforced:** `Impact.StopBudget` (0.25 s x speed^0.45 scaled per action; holds on one frame overlap and
   cost the budget once). Every hold in `ShowEvents` (contact, multi-hit, counter, fallback short holds) is granted from it;
   each action logs `SBBEAT action stop= cap=` and the smoke gate fails an action over its cap.
2. **Attacker holds on its in-place ultimates** whose clip has a contact frame (`HeroUlts.Impact`), as the standard requires.
   Visible effect: those heroes freeze 4-8 frames on the blow with their targets (the targets already did).
3. **Beat tour coverage:** two more segments after the unchanged first one (its frames still match older builds):
   `beats-basics` (Solenne, Bastian, Nyssa, Aldric; skills 2-3 on cooldown, the team holds Counter: basic strikes, reactions,
   counters, Solenne's cast-strike) and `beats-titan` (the Titan practice fight). Counters and the Titan's blows now log their
   contact on the blow's frame. The smoke gate requires 2 basic strikes, a counter, Solenne and a Titan blow, and pairs
   contacts with cues only inside a segment. Smoke limit 35 -> 40 min (26 s more game time to record).

## For the owner (ART: changes how heroes visibly move - before/after GIFs from the beat tour first)

A. **Foot-locked travel:** run-in time from the distance (about 12 m/s, 0.26-0.45 s) with a steady-speed profile, and the run
   clip's play speed set from the ground speed (Jog_Fwd_Loop pushes 6.0 m/s at 1x), so feet stick. Adds 0.05-0.15 s per melee
   action at 1x.
B. **Backpedal home:** the return plays the run clip backwards at the matched speed (or a hop back), never a forward jog
   while sliding backwards.
C. **Eased turns:** face the target over 0.12 s (ease-out) as the run starts, face home over 0.18 s after the return.
D. **Home idle = battle idle** for heroes with a family stance (Fennick first), so Home shows the hero's personality.
E. **Clip work (later, larger):** a plant beat before the strike after a run, idle fidgets (MECHANICS 3.1), per-role victory
   poses, a wind-up for Solenne's cast-strike.

A-C are code-only and ready to build once the owner wants them; they need one dispatch of this branch plus main's beat
tour for `beat_gif.mjs` (1x and 0.5x matched GIFs, ANIMATION_STANDARD 5).

**Owner decision 2026-12-04:** A-C approved from the before/after GIFs (art/motion-feel run 47435103975 against stage 12 run
47398702070). Follow-up: a glide clip for gown heroes on Walk_Formal_Loop (Vaelith), which still slide.
