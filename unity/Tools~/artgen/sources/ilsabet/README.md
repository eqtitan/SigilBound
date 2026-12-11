# Ilsabet Cometheart, rebuild plan (regen-a, 2026-12-11)
Card: `portrait_ilsabet.jpg`. The card wins over the older text in NEW_HEROES.md (dark skin, braid, cape).
- Body: generated once (concept, then TRELLIS). Right hand a closed fist, left hand relaxed, arms clear into the armpits.
- Flail: modelled in code, no generation. Right hand; the chain leaves the fist on the little-finger side (action-sets' `flail()`).
- Red cloth between the hip plates: built in code on skirt chains if the card check asks for it.
- Limit: $0.38 in all, then stop and ask. Order: card check by a fresh reviewer, raw-mesh armpit check, body-only pose gate.

## Flail (from action-sets, 2026-12-11)
- All seven Sig_Ilsabet_ clips: right hand, chain on the little-finger side (along -blade), stiff on hand_r. No swing bones in the first version.
- Wrist joint to the far side of the ball: 0.68 m, never over 0.75 m. Lowest clearance is CometLash, 8 cm at the slam (Starfall 12, MeteorRing 14, others 29-30).
- Short free end on the handle: her left hand comes close in the CometLash and Starfall slams.
- Re-measure on the new rig, and check the shared clips too (walk, run, hits, Death01, Defeat_Slump): the flail was never measured there.

## Paid calls (limit $0.38)
1. ilsabet_concept_1.png, nano-banana with her card: about $0.04. Face and armour match; arms too close to the ribs (gap closed about 10 cm under the armpit).
2. ilsabet_v2_concept_1.png, nano-banana edit: about $0.04. Asked for 45 degrees, got a T-pose.
Then free: ilsabet_apose.png = v2 with its arms turned down 45 degrees in the picture:
`py ../../../blenderforge/pose_arms_2d.py ilsabet_v2_concept_1.png ilsabet_apose.png 45 --cut 293 --ribs 340 --under 296 --pivot 335,272 --mid 431`
3. Body, TRELLIS (--simplify 0.9 --steps 25) from ilsabet_cut.png (the A-pose, shadows lifted), three tries at $0.02: no seed
   (a skin-coloured thorn at the hair parting, half-shut eyes, torn hair edge: dropped), seed 7 (torn hair edge, dropped), seed 21
   (clean hairline and profile: kept as ilsabet_body.glb). Total about $0.14. ilsabet_raw_check.png shows the first, dropped body.
   Seed 21 faces front already: `p0_part.mjs ilsabet_body.glb OUT --hero ilsabet --yaw 0` (P0 PASS, 9,968 triangles).
Body-only pose gate (pose_reach.mjs, BATCH["ilsabet"]): all ten poses pass, worst kneel 0.32%; worst clip Death01 1.39%; tear ok
(area 9). Picture: ilsabet_body_gate.png (knees, MeteorRing, Death01, Defeat_Slump).
Card check by a fresh reviewer: PASS WITH NOTES. Still to add in code: raised rims on the shoulder plates, flail, red hip cloth. Eyes and skin need the painted face pass.
