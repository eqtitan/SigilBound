# Plan: image-to-3D heroes on a shared base body (2026-12-01)

Status: **paused by the owner 2026-12-02 to rethink, after pilot 1 (Benedict; section 8). PLAN step 157, lesson L118.** Owner question (2026-12-01, after the Corran comparison): "How would a AAA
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
3. This plan committed as PLAN step 157.
4. After pilot 1 (section 8): paused to rethink before any more pilots.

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
