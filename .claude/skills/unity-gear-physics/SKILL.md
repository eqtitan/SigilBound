---
name: unity-gear-physics
description: Sigilbound's rules for worn gear - capes, cloaks, cowls, hoods and rigid armour - on our heroes - collar attachment, the Mount_* sockets (Core/Rig/GearMounts.cs), body archetypes, colliders, and the cape settings in SpringRigs. Adapted from the owner's Unity gear-physics package (2026-12-13). Load when creating, rigging, mounting, tuning or debugging a hero's cape or armour.
when_to_use: When asked to add, rig, mount, tune or fix a cape, cloak, cowl, hood or armour piece on a Sigilbound hero.
---

# Gear and cape physics (Sigilbound)

The standard is `docs/sigilbound/standards/CAPE_STANDARD.md`; where this skill and the standard differ, the standard wins.
Our capes are cloth sheets on spring chains (`Core/SpringSolver.cs`, per-hero settings in `Core/Kit/SpringRigs.cs`), cut by
`unity/Tools~/blenderforge/cape_sheet.py`. Unity `Cloth` is an experiment pending the owner's choice (section 3).

## 1. The collar golden rule (rigid vs dynamic)
- **No simulation on the collar.** Collar, clasp, gorget and brooch vertices are 100% on the skeleton: spine_03 (the skill's
  UpperChest) for a single clasp, the clavicles for a dual-clasp mantle.
- **Dynamic cutoff** 5-10 cm below the collar rim: on our springs the strand roots sit there (cape_sheet `t_root`, 6 cm) and
  the stiffness gradient down the chain (SpringRig.StiffnessTip) is the ramp. On Cloth: max distance 0 at the collar, then a
  ramp of 0.05 / 0.15 / 0.35 m+.
- **Armour standoff** 2.5 cm (`GearMounts.ArmourStandoff`): collar mounts sit that far off the armour or body under them.

## 2. Sockets (`Mount_*`, Core/Rig/GearMounts.cs)
Made once per hero under their bones by `Client/SpringBones.MakeMounts` (never moved if already there). Offsets are glTF model
axes at the bind pose; our spine_03 sits about 10 cm below a Humanoid UpperChest, so sockets on it carry +0.10 m of height.
Full table with offsets: CAPE_STANDARD section 9.
- `Mount_Cape_Clasp_Center` (spine_03): the single clasp; cape_sheet.py hangs the collar line here.
- `Mount_Cape_Clasp_L` / `_R` (clavicles): dual clasps for wide heavy cloaks.
- `Mount_Cape_Gorget_Front` (spine_03): throat notch for cowls, wraps, circular cloaks.
- `Mount_Cape_Spine_Tether` (spine_02): anti-flap guide on the upper-mid back.
- `Mount_Hood_Base` (spine_03) / `Mount_Hood_Head` (Head): hood down / up.
- `Mount_Cape_Belt_Loop` (pelvis): waist retention for long cloaks.
- `Mount_Back_Gear`, `Mount_Pauldron_L/_R`, `Mount_Belt`, `Mount_Tasset_L/_R`, `Mount_Forearm_L/_R`.
Humanoid bone names map onto ours by `GearMounts.BoneAlias` (UpperChest = spine_03, Chest = spine_02, Hips = pelvis,
Shoulder = clavicle, UpperLeg = thigh, LowerArm = lowerarm, Tail_01 = sb_30_0).

## 3. Colliders, motion and resets
- Body colliders come from the physics standard (`BodyPhysics`, RigPhysics); a cape collides with hips, thighs, calves and
  ground, plus tail capsules (SpringRig.TailR) on a tailed hero.
- Motion: our solver carries the unit's travel (Inertia), capped by SpringRig.MaxPull (the owner's max horizontal pull) and
  CarryLimit (0.5 m / 60 degrees per frame: the teleport reset). Hem flutter is SpringRig.Flutter; no world wind in battle.
- **Unity Cloth (experiment):** Leofric's sheet on Cloth with the Heavy Wool preset (Client/ClothCape.cs on branch
  claude/cape-cloth-test only, never merged; build 49202454120). Do not add Cloth to any other hero until the owner chooses.

## 4. References and templates
- `references/collar-and-specialized-mounts.md`: collar styles, spine tether, hood sockets, belt loop.
- `references/archetype-mounting-maps.md`: Standard, Stout, HeavyBrute, Tailed (ours: `GearMounts.ArchetypeOf` / `For`;
  the hero list is in CAPE_STANDARD 9).
- `references/material-presets.md`: Silk, Heavy Wool, Heavy Leather (mapped onto SpringRigs in CAPE_STANDARD 4b).
- `templates/*.cs`: the owner's ArmorMountGenerator, CapePhysicsController and CapeMaterialPreset, kept as **reference
  only**. They are not compiled and must not be copied into `unity/Assets`: our versions are GearMounts.cs,
  SpringBones.MakeMounts and (for the Cloth test) ClothCape.cs.
