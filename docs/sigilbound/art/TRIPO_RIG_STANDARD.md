# Tripo to game skeleton: the standard

Goal (owner, 2026-12-07): a Tripo3D model becomes a hero on our skeleton that passes ten test poses the first time.

## The rule in one line

A hero is only posed once its **alignment gate** passes, and it is only generated in a way that lets it pass:
body without capes or long cloth, accessories as separate pieces, then Tripo rig, then conversion, then the gate,
then the ten poses.

## Steps

1. **Generate the body without capes, long hair sheets or long skirts.** Our rule since L018/L040 and the
   accessory pipeline (art-pipeline skill 1b). Capes and props are generated as separate pieces and hung on spring
   chains or hand sockets. A fused cape is the single biggest failure: on the demoness test it alone dropped the
   pose pass rate from Ysolde-level to 1 of 10.
   **Arms clear of the ribs up into the armpit** (lead, 2026-12-11; any NEW body, Tripo or TRELLIS). Ask the concept for both
   arms well away from the body (about 45 degrees) with empty background visible between arm and ribs all the way up.
   Image-to-3D fuses a hanging sleeve to the ribs; the model then has no armpit surface, and it stretches whenever the arm
   rises. Check the raw mesh before rigging: `blenderforge/armpit_check.py BODY.glb --shoulder H` (free, seconds).
   | Body | Arm angle | Arm parts from the ribs, below the shoulder joint | Ten poses |
   |---|---|---|---|
   | Ashmira | 21 deg | 4-5 cm | 6/10, 10/10 after softening |
   | Zephyrine | 9 deg | 4 and 13 cm | 5/10 |
   | Aurex | 18 deg | 15 cm | 2/10 |
   | Silas | 17 deg | 20-21 cm | 2/10 |

   The angle alone does not explain it (Silas and Ashmira are 4 degrees apart); the height of the gap does. Four bodies
   only, and a wider-arm body has not been generated yet to prove it.
   **A body that already has the fault** can be repaired without generating (`blenderforge/armpits.py`, opt-in per hero in the
   landmarks), after step 5b: `"armpits": 0.03` cuts the fused sleeve free to 3 cm under the joint and closes both sides with new skin;
   `"soften": (0.04, 0.26, 0.14)` spreads the weights by surface distance, widest at the shoulders. Silas, complete model:
   2 to 9 of the ten poses, worst real-clip frame 5.4 to 2.7%, bad triangles in the T-pose 151 to 5. `node armpit_depth.mjs HERO` measures
   a finished hero (over 10 cm = fused); `node armpit_fix.mjs HERO` repairs one that has no sources, if his skin is closed. Smoothing must go by
   distance: averaging neighbours whatever their distance made him worse and was first misread as "weights do not help".
   Compare the COUNT of bad triangles too: the gate is a share, and added triangles lower it without fixing anything.
2. **Tripo image-to-model**, HD v3.5, textured, about 20k triangles (Bramble: 19,186 at that setting). Multi-view
   and part-splitting need a higher Tripo plan; without them, step 1 is mandatory.
3. **Tripo auto-rig**, `topology: biped`, `spec: unity` (10 seconds; 67 Unity-humanoid joints with fingers and eyes).
4. **`unity/Tools~/blenderforge/tripo_to_ubc.py`** (Blender, automatic):
   - face the library's forward (-Y), scale to the hero's height, feet on the floor;
   - weight repair: any vertex whose bone is far away (cape or hair given to a finger: 3,256 vertices on the
     demoness) is re-weighted to its two nearest body bones;
   - merge Tripo-only joints (eyes into `Head`, `Neck_Twist_A` into `neck_01`);
   - pose to the T-pose and make it the rest pose (the game's avatar takes the rest as its T-pose);
   - rename to the exact UBC 65 joints (`root`, `pelvis`, `spine_01-03`, `neck_01`, `Head`, clavicles, fingers
     `_01-_03` plus `_04_leaf`, `ball`, `ball_leaf`) and copy the **clip library's rest rotations** onto every
     bone, so the game's re-expression is identity and every shared clip plays as authored (the L180 and L065 fault).
   - Result on the demoness: 65 of 65 joints, none missing, none extra.
5. **Alignment gate** (`unity/Tools~/blenderforge/pose_check.py`, first section). All must pass or the hero is not posed:
   - every UBC role present;
   - every trunk and limb joint inside the body;
   - pelvis and trunk leans within 10 degrees of the clip library (pelvis 14.2, spine 3.6, chest -1.0, upper chest -15.2, neck 14.6).
5b. **Joint places in the limbs** (`node joint_place.mjs HERO`, seconds; regen-a and regen-b, 2026-12-11), after the trunk and
   BEFORE any weights work or armpit repair:
   - shoulder joint: aim for 2 cm from the middle of the arm, look again over 4.5 cm. Wynn's sat about 10 cm higher than it should: 2 of 10 poses, and spreading
     the weights alone made him worse; lowered, 6 of 10;
   - collarbone within 10 degrees of the library's (13.9 down, clavicle joint to shoulder joint, seen from the front). When a shoulder is lowered, lay
     the collarbone to it: `"clav_z"` in the landmarks;
   - hip joint from 5 cm behind to 8 cm in front of the middle of the thigh; 2 to 8 in front kneels best. A tunic or coat front pulls it too far (Wynn and
     Seraphine, 13 cm): pin it with a three-number hip, `(x, y, z)`.
   These are warnings, not a gate: Nettle passes ten of ten with the shoulder 5.5 cm high, Ashmira with the collarbone 16 degrees off.
   Inside these limits a small sweep still pays. Silas's hip 4 cm forward and 8 cm lower took his kneel from 1.05 to 0.31%, which no
   weight setting had done; his shoulder, 1 to 2 cm nearer the middle, only helped the cast (0.38 to 0.30%).
   **A hero with bat-wing arms gets all of it, in this order** (must-fix-models, Nettle, 2026-12-11, `art/holt-nettle-arms` 66b4b945: 2 to 10 of 10 on the bare
   body, tear area 148 to 15). No single step is enough: joint alone 2, cut alone 3, joint and cut 2, joint and spreading 7, all three 10.
     1. pelvis and spine on the library's lean: `_libspine(..., pelvis=16.4)`;
     2. shoulder joint from the arm's outer edge into its middle (Nettle 1.29 to 1.26 m high and 2.5 cm out), collarbone level with it (`"clav_z": 1.28`);
     3. sleeve cut free of the ribs to 3 cm under the joint: `"armpits": 0.03`;
     4. weights spread by surface distance: `"soften": (0.03, 0.18, 0.10)`, smaller than Silas's because Nettle is smaller;
     5. forearm twist bones as the last build step;
     6. colliders measured again (`physics_classify.py`), and the prop-through-body test run again: a moved shoulder moves the hand, and Nettle's
        first ten-of-ten version pushed a dagger through his thigh at idle. That test must print how many prop triangles it measured; zero is a failure, not "clear".
6. **Ten poses** (`pose_check.py`), set by directions in the hero's own body frame so they mean the same on any rig:
   T-pose, idle, walk, run, overhead strike, thrust, cast, crouch, kneel, lying.
   A pose passes when fewer than **0.5%** of triangles stretch past 1.8x or squash below 0.45x of the idle shape,
   and nothing sinks more than 3 cm under the floor after the ground clamp. Every pose is also rendered front and
   side for a human look.
   **The body alone is judged** (lead, 2026-12-11). A cape or a held prop adds triangles that do not stretch, and the share went
   under the limit without the skin being any better: Ashmira passed 10 of 10 with her cape and 6 of 10 without it. The whole-model
   share is printed beside it (`whole=`) for information. What is left out is decided by geometry and weights, never by a name, and
   every piece left out is printed (`PART` lines: kind, triangles, bones, place, its own stretched triangles):
   - *item*: a separate piece, not the largest, whose every point rides ONE bone at 99% or more (sword, shield, helmet, buckle). It
     cannot stretch, so leaving it out can only make the gate stricter;
   - *cape*: a separate piece, not the largest, at least 30% on spring chains, hung from the chest, collarbones or neck only.
   Sleeves, skirts, tails, hair on chains, and anything joined to the skin are body. A cape line with stretched triangles still needs a look.
   **Folds are a second number.** The gate measures stretch; skin can keep its size and still crumple into shards. Run
   `node crease_check.mjs HERO` before and after any weights change: the folded length on the trunk must not rise (L205).
7. Then the usual: real-build clip tour, fresh reviewer, owner sheet.

## Calibration (why these numbers)

| Model | Alignment | Poses |
|---|---|---|
| Ysolde (shipped remodel, owner-approved) | pass | 10/10; body alone 8/10 |
| Ashmira before the fix (tail-free regen-b) | **fail: spine 32 deg, neck 41 deg off the library** | 10/10 |
| Ashmira with the trunk fixed, pelvis left upright | **fail: pelvis 14 deg off** | 10/10, but tear_check had 49% of her under the floor in Death01 |
| Ashmira fixed, pelvis included | pass (every lean within 1 deg) | 10/10; body alone 6/10; 20% (line 27%) |
| Demoness, Tripo, converted | leans pass (measured before the pelvis was in the gate) | 1/10: the fused cape stretches with arms and legs |

Pose scores in this table are with every part counted, as measured then, unless it says body alone.
Ashmira again (2026-12-11): hip 2 cm forward and `"soften": (0.04, 0.26, 0.14)`, no armpit cut: body alone 6 to 10 of 10, torn area in the real
clips 338 to 0.
The ten poses alone never caught Ashmira's fault: the alignment gate and tear_check on the real clips did. Run all three.

## Worked example: Nettle, 2 to 10 of 10 (2026-12-11)

A hero whose sleeves stretch like a bat's wing when an arm rises. Nothing was generated: his existing body was rigged again.
Body alone, new gate, finished model (`art/nettle`, 30957088):

| | Before | After |
|---|---|---|
| Alignment | fail, pelvis 14.5 deg off | pass, every lean within 1 deg |
| Poses | 2 of 10 | 10 of 10 (kneel closest, 0.435%) |
| Bad triangles: T-pose, overhead, cast, kneel | 102, 100, 150, 62 | 15, 38, 28, 44 |
| Folds over five clips (`crease_check.mjs`) | 602 cm | 398 cm |
| Sleeve fused below the joint (`armpit_depth.mjs`) | 14.8 cm | 8 cm |
| `tear_check` area | 148 | 15 |

**Do the steps in this order, and score after each one.**

1. **Measure first** (about a minute): `pose_check.py --only-score`, `joint_place.mjs`, `armpit_depth.mjs`, `crease_check.mjs`,
   `prop_through.mjs`. Keep the output: it is the "before" column, and it says which of the steps below the hero needs.
2. **Trunk.** If ALIGN fails: `**_libspine((pelvis, spine_01, spine_02, spine_03, neck, head, head_top), y, pelvis=16.4)`. Only the
   heights are read off the body; the leans come from the clip library. Score again until alignment passes.
3. **Shoulder joint** (and hip). Only if `joint_place` says LOOK. Nettle's sat on the outer edge of the arm: lowered 3 cm (z 1.29 to
   1.26), with `"clav_z": 1.28` so the collarbone follows. If `joint_place` says ok, leave the joint alone.
4. **Free the sleeve:** `"armpits": 0.03`.
5. **Spread the weights:** `"soften": (0.03, 0.18, 0.10)` = metres along the skin: everywhere, at the shoulders, at the hips. He is small;
   for grown heroes start from `(0.04, 0.26, 0.14)` (Ashmira, Silas, Aurex) and sweep: Aelira needed `(0.05, 0.28, 0.16)`. A hand-drawn `"blend"` box over the chest undid it on Maelis: score without it; head and hair boxes do no harm.
6. **Score again.** If one pose is left, sweep the joint by 1 to 2 cm before touching the weights.
7. **Props:** `node prop_through.mjs HERO`. A moved joint changes where the hands hang. Nettle's first ten-of-ten rig had a dagger
   through his thigh at idle; moving the joint 2.5 cm further out kept the score and cleared it.
8. **Rebuild the whole hero**, forearm twist bones last (`forearm_twist.mjs`, PR 207), run steps 1 and 7 again on the finished GLB,
   `tear_check`, re-measure his body colliders, then step 7 of the standard.

**Do not stop after one repair that does nothing.** Each alone looked useless on him (bare body, trunk already fixed):

| Repair | Poses |
|---|---|
| none | 2 |
| shoulder joint only | 2 |
| sleeve freed only | 3 |
| joint + sleeve | 2 |
| joint + spread weights | 7 |
| joint + sleeve + spread weights | **10** |

**What it does not prove.** Offline only until run 48789711482 is judged. When he lies dead his left dagger still crosses his hood (it did
before). His shoulder joint is still 5.5 cm off the middle on one side.

### Where Odo and Stormbearer should start

Measured the same way on `claude/hero-solids-1c4b62` (53d0ace9). **Not tried yet**: this is a diagnosis, not a result.

| | Odo, 3 of 10 | Stormbearer, 2 of 10 |
|---|---|---|
| Alignment | fail: pelvis 19, upper chest 15, spine 8 deg off | fail: pelvis 14, upper chest 15, neck 15 deg off (trunk bolt upright) |
| Shoulder and hip joints | ok | ok |
| Sleeve fused | 10 to 11 cm | 14 cm |
| Folds | 2,923 cm | 765 cm |
| Bad triangles mostly on | thighs and pelvis (kneel 135), collarbones | upper arms (cast 360, overhead 225) |
| **So** | steps 2, 4, 5; **skip 3** | steps 2, 4, 5; **skip 3** |

- Both rigs lack `"armpits"` and `"soften"`, and both type their trunk joints by hand instead of using `_libspine`.
- Odo: his `"blend"` boxes (belly, chest, shoulder tops) were each added for a reviewed fault. Try without the chest ones, but look at
  Hit_Kneel and Defeat_Slump for the belly shards they cured.
- Both already have the weapon through the body offline (`prop_through.mjs`): Odo's club in Idle_Loop (hip), Jog_Fwd_Loop (head), the casts
  and the hits; Stormbearer's polearm in Idle_Loop (thigh), Jog_Fwd_Loop and Ult_Overhead (head). Look at the frames, then clear it with
  `piece_seat.mjs` in the same rebuild. The tool reads the clips a hero plays from `clipcheck.txt`: run it on the branch that has his
  current list (Odo's differs between this branch and hero-solids).

## What this found on the Mythical

Ashmira's trunk joints had been read off her cross-sections, so they followed her S-curve: spine 36 degrees forward,
neck 26 back, where the library has 3.6 and 14.6. Fixed 2026-12-10 on `art/ashmira-trunk` with
`_libspine(..., pelvis=16.4)` in i3d_landmarks_portrait.py and a rebuild (build_ashmira.sh).

## Honest limits

- "Passes 100% first time" holds only for models that follow step 1. A fused cape or long skirt cannot pass by any
  rig setting; the gate catches it before anyone spends a build.
- The ten poses are a stand-in for the real clips; the real-build clip tour stays the final word.
- Tripo needs credits for every model and rig; the account ran out during this test.
