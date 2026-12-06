# Brega: body rebuild through P0, state on aaa/brega-specks (2026-12-05, art-pipeline session)

Shipped on that branch: the approved model plus speck removal and the Crouch_Idle_Loop defeat pose. The P0 rebuild is NOT shipped.

## Why a rebuild
His pale waist slivers are the rig's flat hole caps (263 of them, lesson L235 on that branch). Patching cannot remove them.

## What is in place
- sources/brega/brega_body_raw.glb = the original TRELLIS body; sources/brega/p0/brega_body.glb = P0 output (PASS see=0 open=0 tris=11000). To build from it: copy p0/brega_body.glb over brega_body.glb, then `bash build_remodels_1203.sh brega`, then waist_fix.py and mesh_fix.py on heroes_hd/SB_Hero_brega_HD.glb.
- i3d_rig.py on the branch is aaa/remodel-r1b's (needed: it takes the albedo from the body's own material).
- BATCH["brega"] carries the recipe: "tear" 99, "fill_holes" False, "arm_reach" None.

## Results so far (offline, none reviewed)
| Variant | caps | holes cm | tear area | Note |
|---|---|---|---|---|
| shipped model | 263 | 27 | 425 | pale slivers in the real build |
| recipe + split_limbs off | 0 | 0 | 1899 | a sheet from the right hand to the hip in Sword_Attack 2-3, big stretch in Defeat_Slump |
| recipe (split_limbs on) | 0 | 457 | 653 | the hand-to-hip sheet is thinner but still there |
| + hands and forearm cuffs rigid | 0 | 457 | 770 | worse; reverted |

## Next
- The hand-to-hip sheet comes from the source pose: his hands hang against the thighs, so P0 fuses hand and thigh. A T-pose body image from his concept (route b, about 6 c) avoids it, as it did for Lune, Marrow and Wenna's arms.
- Canon note from the narrative lead: his helm carries moss and freshwater shells, not sea barnacles.
- Then: shield on the "shield" socket with --shield-out brega_shield=0,0.372,0.928, hammer on hand_r, RigProfiles.LegacyFootPlant (0.134, 0.082) re-measured on the new rest mesh, defeat = Crouch_Idle_Loop, one proof, reviewer, one sheet.
