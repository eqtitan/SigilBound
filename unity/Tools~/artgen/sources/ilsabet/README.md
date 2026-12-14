# Ilsabet Cometheart, rebuild plan (regen-a, 2026-12-11)
Card: `portrait_ilsabet.jpg`. The card wins over the older text in NEW_HEROES.md (dark skin, braid, cape).
- Body: generated once (concept, then TRELLIS). Right hand a closed fist, left hand relaxed, arms clear into the armpits.
- Flail: modelled in code, no generation. Right hand; the chain leaves the fist on the little-finger side (action-sets' `flail()`).
- Red cloth between the hip plates: built in code on skirt chains if the card check asks for it.
- Limit: $0.38 in all, then stop and ask. Order: card check by a fresh reviewer, raw-mesh armpit check, body-only pose gate.

## Flail (from action-sets, 2026-12-11)
- All seven Sig_Ilsabet_ clips: right hand, chain on the little-finger side (along -blade), aimed by the clip; the chain and ball now hang on 4 spring bones (L261).
- Wrist joint to the far side of the ball: 0.68 m, never over 0.75 m. Lowest clearance is CometLash, 8 cm at the slam (Starfall 12, MeteorRing 14, others 29-30).
- Short free end on the handle: her left hand comes close in the CometLash and Starfall slams.
- Grip flipped (2026-12-14, owner on art 3 build 49209217255: "held upside down"): `py blenderforge/flail_grip.py IN OUT --shift 0.14`
  slides the flail and its chain bones 14 cm along the handle, so the fist holds the chain end (as on her card) and the long haft
  stands out of the thumb side. The far haft keeps 1.4 cm or more from her body in all 16 of her clips (it was 0.5 cm on the old side).
  Her plate keeps its approved black under the hero lighting upgrade: HeroModels.DarkLiftOf["ilsabet"] = 0 and MidLiftOf["ilsabet"] = 0 (no battle midtone lift; that lift was most of the grey) (L357).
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
4. Face paint, nano-banana edit over face.png of project_paint.mjs with her card (closeup/prompt_face.txt): about $0.04. It came back in
   its own frame, so closeup/face_points.json and paint_warp.py line it up. Total about $0.18.

## Build
`bash blenderforge/build_ilsabet.sh artgen/sources/ilsabet WORK` then `bash blenderforge/build_ilsabet_post.sh artgen/sources/ilsabet WORK` (from unity/Tools~).

## Review (fresh reviewer, 2026-12-11)
PASS WITH NOTES, no blockers. Fixed after it, in code (detail_ilsabet.py, parts_ilsabet.py, --skirt-ragged): hood-like hair, fingerless gauntlets, flat grey steel, small dark eyes, brown plank rims, straight hem, belt blotch, plain feet. Left: the chain arches over the upright handle in the defeat slump, and in death the ball rests against her upper arm (Chain kind has no arm colliders); chain shorter than the card (the clips allow 0.75 m from the wrist). Picture: ilsabet_ready.jpg.

Real build 48817855661 (fresh reviewer, all 192 frames): FAIL, two blockers with one cause: the Flame rim light turned the lower back, forearm and lifted cloth flesh pink. Fixed with her own rim row (HeroModels.RimOf, L263) and stronger hair strands; needs a new build to confirm.

Real build 48842616834 (fresh reviewer, all 192 frames): FAIL. Armour fixed (L263). Lifted hip cloth still flat salmon: two crossing spring chains fold the strip between them inside out and the two-sided shader lit it as facing away; the shader now keeps such a face's normal (L264), offline proof only. Defeat_Slump's floating ball is the tour's pose jump: played at normal speed it rests 5 cm above the floor at 85% and 100% of the clip. Notes for her card, not fixed: helmet-like bob (card hair is looser and side-swept), hose-like rear leg in the deep lunges, thin rim outline in Death01.
