# Plan: image-to-3D heroes on a shared base body (2026-12-01)

Status: **paused by the owner 2026-12-02 to rethink, after pilot 1 (Benedict; section 8). PLAN step 159, lesson L166. Section 9 (2026-12-04) sorts all 40 heroes into groups for the owner to pick from; section 10 recentred Benedict and Brega; section 11 (2026-12-05) is the Wystan soft pilot (shipped).** Owner question (2026-12-01, after the Corran comparison): "How would a AAA
studio or indie do this? 1 skeleton. 1 base model from which male and female models are made."

## 1. How studios build characters

1. **One master skeleton** for every humanoid. Extra bones are added only where a character needs them (twist bones, face,
   tail, wing, hair or cape chains, reverse-knee legs). Creatures get their own skeleton with the same bone names where
   they match, so clips can be shared.
2. **Base bodies.** A male and a female body (plus blend shapes for build) are skinned ONCE by a rigger, with fixes at
   shoulders, elbows and hips. This is where fluid motion comes from.
3. **Characters are assembled, not sculpted as one block.** Head, hair and outfit pieces are modelled on the base body and
   copy their skin weights from the body underneath, so a sleeve bends exactly like the arm inside it. Body hidden under
   clothes is deleted so it can never poke through.
4. **Props are separate meshes** on hand sockets (staffs, swords, shields), never part of the body.
5. **Cloth, hair and tails** are their own pieces on bone chains or simulation.
6. **Concept art guides modelling.** A generated or scanned mesh is at most a blockout to model over.

Indies do the same with a bought or free base (Mixamo, Synty, Quaternius) and modular outfits.

## 2. What Sigilbound already has

| Studio step | In the repo |
|---|---|
| 1. One skeleton | Every hero is on the **Quaternius Universal Base Characters** skeleton (65 joints) and plays the shared Universal Animation Library clips (`ubc_anims.glb`). |
| 1. Extra bones / hybrids | `blenderforge/kit_rig.py`: neck, jaw, tail chain, wings, digitigrade legs on the UBC skeleton; `i3d_legs.py` for image-to-3D digitigrade legs (Corran, Tansy). Creature rigs for non-humanoids (Vessa). |
| 2. Base bodies | `godot/models/ubc/universal-base-characters`: **Regular_Male_FullBody, Regular_Female_FullBody** (+ heads and hair), CC0, already skinned on our skeleton by Quaternius. |
| 3. Modular outfits | `godot/models/ubc/modular-outfits-fantasy` (knight, noble, ranger, peasant, wizard pieces, CC0) and the kit builder `blenderforge/ubc.py` + `kit_cloth.py`, `kit_head.py`, `kit_acc.py`: the **~119 kit heroes** are built this way already. |
| 4. Props on sockets | `kit_props.py` + `Client/KitAssembler.cs` (bone sockets); `prop_rigid` / `rigid_comps` for image-to-3D props. |
| 5. Chains | The physics standard (`physics_rig.py`, spring chains with colliders and limits, L039). |
| Standard | `art/MODEL_STANDARD.md` (step 152): image-to-3D output is a blockout; props, wings, capes as their own pieces. |

**The gap:** the **~39 image-to-3D heroes** (TRELLIS meshes made to match their portraits) skip steps 2-5. Each is one fused
shell (body, clothes, props, hands melted together, posed like the portrait) and we skin the whole shell to the skeleton.
Every tear we keep patching (Corran's board and slivers, Benedict's shield, Saskia's skirt splinters) comes from that, not
from the skeleton. A better skeleton cannot fix it: the same bones pull the same fused triangles apart.

## 3. Proposed route: "base body + generated look"

The generated mesh keeps supplying the **look** (silhouette, clothes, colours, face); the UBC base body supplies the
**motion**. Per hero:

1. **Fit the base body.** Pick the male or female UBC body, then scale its bones to the hero's blockout from the
   landmarks we already measure (height, shoulder and hip width, limb lengths, head size). Add the hero's extra bones with
   `kit_rig.py` (digitigrade legs for Corran, tail, wings). The base body's rigger-made weights come along for free.
2. **Split the blockout into pieces** (the hard step): head, exposed skin, each garment layer, hair, cape or skirt, each prop.
   Start from loose pieces and the measure.py cross-section sheets, then a per-hero selection list (as `i3d_refit` "pieces"
   already does), reviewed on a coloured split sheet before anything is rigged.
3. **Garments and head follow the body.** Each garment is pulled onto the fitted body (inside parts pushed out to a small
   offset) and **copies its weights from the nearest point of the base body** (Blender Data Transfer), then smoothed.
   Skirts and robes get the kit gown falloff (pelvis to thighs) or chains; capes and long hair get chains.
4. **Delete the body under the clothes** so nothing pokes through; keep the base body only where skin shows.
5. **Exposed skin:** either the base body re-textured from the blockout (a bake projects the blockout's colours onto it),
   or the blockout's own skin with copied weights. Pick per hero on the sheets (fur, scales and goat heads keep the blockout).
6. **Props come off the body.** Cut each prop out, close it, close the hand, and attach it to the hand socket as a rigid
   piece turned to the idle grip (as kit weapons already are).
7. **Joins hidden by overlap** (collar over neck, glove over wrist, boot over shin), per MODEL_STANDARD rule 3.
8. **Then the existing finish:** weld/normals (step 133), maps (step 154), face lock, physics colliders, LOD1, audit.

## 4. Pilot, then rollout

- **Pilot 1, Benedict** (plain humanoid, shield and mace): proves steps 1-8 on the simplest case.
- **Pilot 2, Corran** (hybrid: human body, goat legs, staff): proves extra bones and a held prop.
- **Pass criteria:** no tear, sliver or floating piece in any clip from front and back (the matched sheet sweep, L008),
  `model_audit.mjs` clean, props 100% on one hand bone, gates green, and one real build with smoke shots. The owner signs
  each pilot off on matched before/after sheets before anything is pushed.
- **Rollout** (only if both pilots pass): MODEL_STANDARD gets a rule "image-to-3D heroes are rebuilt on the base body", and
  the rest follow its order of work (Legendary first), a few heroes per PR, each with its own sweep and real build.

## 5. Cost

- **Pilots and rollout: no paid generation.** They use the meshes we already have and the CC0 base bodies in the repo.
- **Optional, per hero, owner's call:** where a blockout hides what a garment looks like (an arm fused into a robe, a prop
  through a hand), a new concept in an A-pose with empty hands (Gemini or fal) and a new TRELLIS mesh. That costs money,
  so I would check the current price and ask with it before each one.

## 6. Risks

- **Splitting fused garments from skin** has no clean edge on a TRELLIS mesh. Expect hand work per hero, and some heroes
  where it fails; those keep their current rig or go to the optional regeneration.
- **Texture seams** where base-body skin meets blockout clothing: hidden by overlap; a projection bake to match colours.
- **Triangle budget:** body plus clothes is two layers; deleting the hidden body keeps it near today's count.
- **Time:** the first pilot is the slow one (tooling); later heroes should take a fraction of it.
- **Portrait match:** proportions come from the fitted base body, so a very stylised build (huge head, tiny legs) may
  drift from its portrait; checked on the sheets beside the portrait.

## 7. Owner decisions (2026-12-02)

1. Both pilots approved (Benedict, then Corran), no paid generation.
2. PR #18 closed; the pilots replace its re-rigs.
3. This plan committed as PLAN step 157 (renumbered 159 after main took 157 and 158).
4. After pilot 1 (section 8): paused to rethink before any more pilots.
5. 2026-12-04: sort the heroes into groups first (section 9), before any more rigging.

## 8. Pilot 1 result: Benedict (2026-12-02)

Branch `pilot/benedict-base-body` (tools only; the shipped model is unchanged). Measured as the share of triangles whose
longest edge grows past 2x (and 3x) its bind length, 12 time points of each clip, against his shipped rig:

| Version | Effect on stretch |
|---|---|
| Base-body weights (fit + transfer + smoothing) | about **2x worse** in every clip |
| Same, weights sharpened (blocks follow one bone) | worse still |
| His own weights, base-body only where a bone was clearly wrong | worse |
| **Joints moved to the body centre + stray pieces dropped, his own weights** | **30-55% better** in most clips (Sword_Idle 1.53 -> 1.01 %, Jog 1.46 -> 1.01 %, Death01 1.01 -> 0.64 %); Hit_Kneel slightly worse (0.24 -> 0.42 %) |

Why: Benedict is a sandstone golem; smooth human weights bend each rock block across a joint, where his shipped rig moved
whole blocks with one bone. His real fault was where the skeleton sat: the spine 13-19 cm in front of his trunk's centre,
on its front surface, and the head joint 7.6 cm off his head block. What no rig fixes: holes in the generated shell at his
shoulders, the mace shaft fused into his fist, his left arm hidden inside the shield.

Groups to decide between (owner):
1. **Hard-surface heroes** (golems, plate armour): rigid blocks per bone, like a mech, not base-body weights.
2. **Soft heroes** (cloth, robes): base-body weights, still untested (Corran would be the test).
3. **Source-mesh problems** (fused props, hidden limbs, holes): regenerate in an A-pose with empty hands and separate
   props; paid, approved per hero with its price.

Joint centring and cleanup help every group.

## 9. All 40 heroes sorted into groups (2026-12-04)

Measured with `blenderforge/i3d_group_audit.py` (every hero with the `rest_fit` marker, about 45 s), plus front, side and
bone-coloured sheets of each. Columns:
- **Stretch:** share of triangles stretched past 2x, mean over 7 battle clips (Sword_Idle, Jog, Sword_Attack,
  Spell_Simple_Shoot, Hit_Chest, Death01, Ult_Whirlwind), and the worst clip. Lower is better; Benedict's shipped rig is
  0.94.
- **Gap:** the smallest depth from a spine or neck joint to the front of the chest. Under 4 cm means the joint sits on the
  surface (Benedict's fault); negative means it sits in front of the body.

**Hard-surface** (armour plates or stone; blocks should move with one bone each, like a mech):

| Hero | Stretch % (worst) | Gap cm | What the sheets show |
|---|---|---|---|
| obrecht | 2.35 (3.71) | 6.3 | Stone golem; a bar across both shoulders spans both arms (check whether it is a fused prop); loose chips |
| aurex | 2.35 (3.63) | **-30.1** | spine_01 sits in front of the body; blades hang on one bone each (fine) |
| vorgrim | 1.96 (2.83) | 8.9 | Dark plate with cape and tail; 58 loose pieces |
| hartwin | 1.65 (2.66) | 12.7 | White plate; cape shreds fused along both arms |
| maelis | 1.36 (2.24) | 12.3 | Sleek armour; trident on one bone (fine) |
| crusk | 1.28 (2.00) | 6.1 | Armoured bear, one closed shell |
| titan | 1.28 (2.42) | 6.0 | Rock giant; back spikes on one bone |
| benedict | 0.94 (1.82) | **2.0** | Pilot 1 (section 8): shoulder holes, mace fused into his fist, left arm inside the shield |
| brega | 0.54 (1.11) | **-13.8** | Mossy plate; spine in front of the body, arms in fragments, 162 loose pieces |
| augustin | 0.24 (0.47) | 15.6 | Plate and cape (cape on chains); fine |

**Soft** (cloth, fur, skin; smooth weights, or base-body weights where a garment follows the wrong bone):

| Hero | Stretch % (worst) | Gap cm | What the sheets show |
|---|---|---|---|
| wystan | **3.73 (4.96)** | **-1.8** | Worst of all 40: his long coat is owned by the upper-arm bones down to the knees, so it swings with his arms |
| corran | 3.25 (4.28) | 3.9 | Goat legs are solved at runtime, so offline numbers read high; staff and a dark mass fused at the right hand |
| neve | 3.19 (4.24) | **-8.8** | spine_03 in front of the body; a big hair mass on the back |
| vex | 2.28 (3.95) | 11.1 | Long robe |
| barley | 2.25 (3.23) | 7.0 | Fur cape; 220 loose pieces |
| brannoc | 2.01 (3.00) | 12.7 | Fur cape |
| lazlo | 1.93 (3.74) | 16.0 | Long coat, weights very soft (10% of vertices on one bone) |
| saskia | 1.93 (2.81) | **2.9** | Leaf dress; loose splinters (28% of triangles outside the body) |
| lune | 1.81 (3.10) | **1.5** | Big cloak; spine on the chest surface |
| odo | 1.67 (2.32) | **3.3** (neck) | 153 loose pieces |
| nettle | 1.51 (1.99) | 10.6 | Backpack and tail; 150 loose pieces |
| fennick | 1.43 (1.82) | 6.9 | Rocket backpack on one bone (fine) |
| holt | 1.43 (2.62) | 6.3 | Pot helmet (rigid); 114 loose pieces |
| rook | 1.40 (2.55) | 14.1 | Feather cloak; 186 loose pieces |
| gloam | 1.23 (1.67) | 25.2 | Heavy pauldrons (rigid) over a robe; a pet on its own bone |
| aveline, morvoren, astrid, poppy, jasper, tansy, kharra, ashmira, marrow, caspian, nyssa | 0.19-0.83 | 2.8-16.9 | Low stretch. Poppy (gap 2.8) is the only one with a surface joint |
| perpetua | 0.68 (1.25) | 7.1 | **Her right arm is not in the mesh**: its joints hang in the air |
| wenna | 0.34 (0.51) | 6.2 | Turtle shell on one bone (rigid, fine) |
| nell | 0.22 (0.43) | **3.0** | Prop arc on one hand bone; 108 loose pieces |
| talvo | 0.17 (0.32) | **1.7** (neck) | Tail on a chain; fine apart from the neck joint |

**Source-mesh problems** (no rig fixes these; regenerating is paid, and the owner approves each one with its price):
- Confirmed: **perpetua** (arm missing), **benedict** (arm inside the shield, mace fused, shoulder holes).
- Suspected from the sheets; to check close up before deciding: hartwin (cape shreds on the arms), brega (arms in
  fragments), obrecht (bar across both arms), corran (mass at the staff hand).

### Recommended order (all free, each hero measured before and after with the tool and checked on matched sheets)

1. **Recentre the joints, drop stray pieces** (the pass that helped Benedict) on the 12 with a joint on or in front of the
   chest: aurex, brega, neve and wystan first (in front of the body), then lune, talvo, benedict, poppy, saskia, nell,
   odo, corran. Also the splinter-heavy heroes (barley, rook, odo, nettle, holt, nell).
2. **Soft pilot on Wystan instead of Corran:** the worst stretch, a garment plainly on the wrong bone, and a plain biped.
   Corran's runtime goat legs make his offline numbers unreliable.
3. **Hard-surface pilot on Obrecht:** rigid blocks per bone, compared against his current rig.
4. **Source-mesh:** price a regeneration for Perpetua and Benedict only when the owner asks.
5. **Leave alone:** nyssa, caspian, marrow, wenna, ashmira, kharra and augustin (low stretch, joints inside the body).

## 10. Step 1 result: trunk joints recentred (2026-12-04, branch `rig/i3d-recentre`)

Only the depth (z) of the pelvis, spine, neck and head joints changes (`i3d_refit.mjs recentre:HERO`, every other joint
pinned, weights and mesh untouched). New depth = the middle of the first solid stretch (6 cm or thicker) that rays along z
meet through each joint (Lune's and Saskia's rays failed: not tried). Measured on old vs new, then judged on matched frames
(the worst and most-changed frames, both battle sides, stretched triangles painted red):

| Hero | Torn area (tear_check) | > 3x stretch share | Frames | Verdict |
|---|---|---|---|---|
| benedict (pilot 1's depths) | 4595 -> 2689 (-41%) | 0.176 -> 0.106 | clearly less torn in Sword_Attack, Jog, Death01 | **SHIP** |
| brega | 5942 -> 3787 (-36%) | 0.209 -> 0.106 | less torn back in Sword_Attack, hip in Punch_Cross | SHIP, then dropped 2026-12-20 (see below) |
| odo | 12412 -> 9904 | 0.760 -> 0.598 | no visible difference | not shipped |
| neve | 16160 -> 13184 | 1.793 -> 1.587 | the big tears are the gown split by her legs (weights) | not shipped |
| wystan | 23988 -> 21096 | 1.584 -> 1.466 | small; Defeat_Slump end worse; his coat is on his arm bones | not shipped alone; shipped with trunk weights (section 11) |
| poppy, aurex | unchanged | unchanged | no change | not shipped |
| talvo, corran (neck), nell | - | stretch up 8-18% or unchanged | - | not shipped |

Why the split: the hard-surface pair had blocky weights (whole blocks on one bone), so where the bone pivots decides how
they tear. On the soft heroes the weights blend across the trunk, so moving the pivot changes little; their tears come from
weights (Neve's gown, Wystan's coat): step 2's soft pilot. Both shipped heroes' body colliders were re-measured
(`physics_classify.py`), and their tear_baseline lines were lowered.

Update 2026-12-20: main remodelled Brega (and Odo, Barley, Holt) from their portraits as separate parts (aaa/remodels-4) while
this branch waited, so Brega's recentre of the old fused mesh was dropped: main's model, colliders and tear line stand.
Benedict's model is unchanged on main, so his recentre still ships.

## 11. Step 2 result: soft pilot on Wystan (2026-12-05, branch `rig/wystan-soft`)

Wystan (the owl scholar, worst stretch of the 40) after bone heat: his upper arms owned most of his chest and upper back,
his thighs split his long coat down the back, and the Head owned his feather mantle down to mid-back. In the game his
coat back shredded and opened holes in Jog, Hit_Kneel and Death01.

New tool `blenderforge/i3d_soft.py` (designed weights blended in by smooth ramps, never a hard edge): a **trunk** part
(chest, back and mantle below the neck to the spine chain, graded by height, ramping to the arm weights at 12-36 cm
sideways) and a **coat** part (pelvis at the belt to the thighs at the hem, by distance from the leg axes). Hand and
forearm vertices are never touched: a 70 cm coat strip rigid on his left hand reads as his staff in the game.

What each try showed (visible tear = share of his on-screen pixels on triangles stretched past 3x, 13 clips x 8 times,
battle cameras +-70, front, back and back diagonals; numbers for the whole set):

| Try | Visible tear | Frames | Verdict |
|---|---|---|---|
| shipped | 4.81 % | coat back shredded in Jog, Hit_Kneel, Death01 | - |
| coat on the pelvis (any blend, back panel only, wide split) | worse in Jog and Death01 | coat back whole, but the coat tore where TRELLIS fused it to the trousers and the legs came through it | rejected |
| blurring his own weights (Laplacian, 10-80 passes) | stretch up | - | rejected |
| trunk weights alone | -21 % | Hit_Kneel back clean; Jog tear moved up to the shoulder blades | rejected |
| recentre alone (section 10) | -20 % on these cameras | small gain, as before | - |
| **recentre + trunk weights** | **4.81 -> 2.99 % (-38 %)**, every clip better, 1 of 624 views worse by > 1 point | Jog back whole, Hit_Kneel and Death01 backs clean, mantle reads as one piece | **SHIP** |

Why the pair works: his spine joints sat on his chest, 30 cm in front of his arm pivots. Any blend between spine and arm
then tore when the arms swung. With the spine moved back to the body's middle, both rotate about nearly the same place.
tear_check torn area 23595 -> 19254 (-18 %), sunk 99 -> 64; group audit stretch 3.73 -> 3.54 % (it counts every triangle,
hidden inner layers included, so it understates the visible change, L478). Body colliders re-measured (chest, spine,
hips now 0.25-0.30 m: measured from the body's middle); tear_baseline line lowered.

Left as they were: the coat front and sides (the coat is fused to his legs, a weight fix cannot free it: L018); in the
lying ends of Death01 the coat under him still stretches (as before) and a small sliver shows on his white bib.
Measure any weight change with `blenderforge/visible_tear.py HERO OLD NEW --sheet` (this table's numbers). Sheets:
`docs/sigilbound/art/soft_pilot/` (every clip both battle sides and back, most changed views with torn faces red, Death01 re-framed).
Rebuild: `node i3d_refit.mjs recentre:wystan SHIPPED OUT`, `node compress-hd.mjs DIR`, `python3 blenderforge/i3d_soft.py OUT OUT wystan`.

Lesson for the other soft heroes: recentre first when the spine sits on the chest, then move the chest and back off the
arm bones; judge on visible tear from the game's cameras, then on matched frames.

## 12. Neve, Poppy and Aurex (2026-12-24, branch `claude/project-thread-qdwtwt`)

Section 10 moved their trunk joints and saw no gain, so they were left. Listing the torn faces by the bones they join showed
why: the big sheets were not the trunk. Bone heat had left the backs of Neve's and Aurex's calves and feet on the **pelvis**,
Neve's hair on the chest while fused to her gown, Aurex's cape corners on his floating blades, and his halo split between
the head and the chest. Poppy's whole skeleton stood 12 cm beside her body and her hips 20 cm in front of it.

Both together, as for Wystan: `i3d_refit.mjs recentre:HERO` -> `compress-hd` -> `i3d_soft.py HERO` (new parts `legs`, `move`,
`cut`; trunk options `cx`, `behind`).

| Hero | Visible tear | Views better / worse by > 1 point | tear_check area |
|---|---|---|---|
| neve | 6.83 -> 0.34 % | 570 / 0 of 624 | 16160 -> 3074 |
| aurex | 7.58 -> 0.95 % | 606 / 0 of 672 | 15645 -> 5004 |
| poppy | 0.10 -> 0.02 % | 6 / 0 of 576 | 1578 -> 233 |

Poppy hardly tore, so no tear number showed her real fault; the owner saw it in the film. She was generated mid-step, and the rig
took that pose as her rest: knees bent 30 degrees, pelvis rest 77 degrees off the clip library's, right hand and forearm on the
**pelvis** and raised about a wrong elbow. The clips play relative to the rest, so each one added the crouch again: she leaned, a leg stuck out and
both feet left the ground. `blenderforge/i3d_straight.py SRC DST poppy` (from her old GLB), then `i3d_soft.py`, replaces her recentring:
it takes the T-pose step back off the arm, puts joints on measured points, turns both legs straight and equally long, gives every
bone the library's own rest rotation (0 degrees off on all, as on the hand-built heroes) and closes the hole torn in her right thigh.

Left as they were: chips and holes in Aurex's waist and arms
(source mesh). Body colliders re-measured; tear_baseline lines lowered.
