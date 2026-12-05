# G1 gown wave (aurelia, hilde, imogen, liora, lyra): state on aaa/remodel-g1 (2026-12-05)

Branch aaa/remodel-g1 (from aaa/remodel-r1b at ed09f61d; merge the later r1b head before rigging, it has the rig fixes).
Record: docs/sigilbound/art/remodels/g1/README.md (picks, sheets, spend).

## Done
- Concepts, two per hero; picks agreed by an independent art-director reviewer: Aurelia B, Hilde B, Imogen B, Liora A, Lyra B.
- T-pose base bodies (skirt off, nothing held, helm/shield/bedroll/drum/cape off): sources/<id>/<id>_body.png and .glb.
- Part images and TRELLIS meshes: aurelia helm, shield, sword; hilde shield, sword, bedroll; imogen drum, stick; liora harp, trident; lyra harp.
- P0 solidify on all five bodies: PASS (see 0 to 0.06 %, open 0, 15,200 triangles each). The outputs sit in sources/<id>/p0/ in the
  scratch worktree and are NOT committed yet: re-run `node p0_part.mjs ../artgen/sources/<id>/<id>_body.glb` (71-170 s each).

## Not done
- P0 on the 11 parts. Skirt fabric swatches (one per hero, see lune_robe_swatch_prompt.txt). Rig entries (BATCH) for the five.
- Lyra's harp came out as a tall concert harp; her card shows a smaller curved harp. Regenerate it.
- Lyra's cape (on her card) has no part yet.

## Recipe that worked (Lune)
1. i3d_prep, i3d_xsec for joints; BATCH entry with "arm_reach": None; hands rigid past the wrist with a short grade.
2. accessory_attach: --skirt SWATCH --skirt-top (just below the belt) --skirt-hem --skirt-gap 0 --skirt-tint (body cloth RGB)
   --skirt-trim (gold RGB) --skirt-k 8 --skirt-j 3. Shields on the "shield" socket (outer forearm). Small things that sit on a
   staff tip: a second hand item with a grip below 0 (it seats on the previous item's tip).
3. SpringRigs.cs "<id>:skirt" as lune:skirt; RigProfiles.LegacyGroundClamp for anyone whose legs lie under the floor in Death01.
4. Real-build faults to check for, all seen on Lune: skirt splitting round the legs (use a full ring), a prop over the face in
   Idle_Talking (grip lower), legs under the floor when dead.
5. Owner rules: the model must match the portrait card; shields on the outer forearm; production ready; reviewer PASS before
   anything reaches the lead; the owner sees only the final real-build before/after.
