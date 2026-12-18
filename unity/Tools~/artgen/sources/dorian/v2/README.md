# Dorian v2: rebuilt from a high-detail mesh, with an anchor on a chain (regen-a chain heroes, 2026-12-18)

Lead brief: rebuild Dorian Lowe (sea captain, Rare, LOD0 band 12-15k triangles, 1024 textures) from a TRELLIS-2
high-detail mesh, rig him on the humanoid skeleton and hang a small iron anchor from his right hand on a short chain held
out from his body (concept option B, `dorian_concept_b_1.png`). His portrait is the truth:
`unity/Assets/Resources/Portraits/portrait_dorian.jpg`.

## Paid calls
See the lead's log. This rebuild made no paid calls: the body and anchor meshes were made before it started, and
everything below runs offline.

The raw TRELLIS-2 mesh (`dorian_hi.glb`, about 20 MB) and the bake source are too large for the repo and stay in the
lead's scratch folder `ch/dorian/` (bake source: `ch/dorian/work/dorian_bake_source_tpose.glb`).

## Steps (blender = the bpyenv python; models = unity/Tools~/models; W = the work folder)
1. `blender hi_clean_dorian.py -- dorian_hi.glb W/dorian_hiclean.glb`: keeps every piece of 100 or more vertices (body plus two
   loose coat buttons), drops 52 speck vertices. hi_clean.py's rules are Aveline's and would drop the buttons.
2. Eye patch skipped: his eyes are squinted but open and painted, not sculpted lids.
3. `node p0_part.mjs W/dorian_hiclean.glb W/p0/dorian_body.glb --hero dorian --remesh --tris 12000`: P0 PASS, 12,000 triangles.
4. `blender rebake_dorian.py -- W/p0/dorian_body.glb W/dorian_hiclean.glb W/p0/dorian_body_rb.glb 0.008 0.025`: p0_part's
   remesh atlas had 369 triangles on folded (overlapping) UV charts, which showed as dark shards and ghost buttons. This
   re-unwraps (overlap 0), then bakes the high mesh's colour on (Cycles selected-to-active, emit pass).
5. `I3D_TURN=20 blender i3d_prep.py -- W/p0/dorian_body_rb.glb dorian W/PREP`: the concept stands three-quarters; the turn
   squares the hips and feet. The head stays turned about 20 degrees to his left, like the card (a head turn was tried and
   dropped: the far cheek went into the collar).
6. Bake source: `blender turn_dorian.py -- dorian_hi.glb W/hi_turn.glb 20`, then
   `blender hi_bake_source.py -- W/hi_turn.glb W/PREP/dorian_bbox.json W/BAKE_IN.glb 160000`.
7. `SB_BAKE_SRC="W/BAKE_IN.glb;W/dorian_bake_source_tpose.glb" blender i3d_rig.py -- --hero dorian --clean W/PREP/dorian_clean.blend --out W/RIG`
   (landmarks: `unity/Tools~/blenderforge/i3d_landmarks_hero_dorian.py`, `"armpits": 0.12` cuts the sleeves free, L409). Rig: 12,844 triangles, 66 bones, tore 0.
8. Anchor part: `blender parts_dorian.py -- dorian_anchor.glb W/PARTS/dorian_anchor.glb` (anchor turned ring-up,
   `--tris 1600`: 1,600 triangles re-baked from the full anchor, 0.45 m, four iron links of 5 cm, a rope grip; 1,832 in all;
   `dorian_anchor_part.glb` here).
9. `blender accessory_attach.py -- W/RIG/SB_Hero_dorian_HD.glb W/OUT dorian W/PARTS/dorian_anchor.glb:hand_r:swing
   --size dorian_anchor=0.6875 --grip dorian_anchor=0.9273 --swing dorian_anchor=0,-0.25,5 --along dorian_anchor --yaw dorian_anchor=90`:
   grip rigid in the right fist, chain and anchor on a 5-bone Chain spring (sb_64_0..4, tip sb_64_5). 14,829 triangles, 72 bones.
10. `node compress-hd.mjs W/SHIP`, then `node repack-glb.mjs IN heroes_hd/SB_Hero_dorian_HD.glb`; forehead mark painted out
    (`blender tex_fix_dorian.py -- W/SHIP/SB_Hero_dorian_HD.glb W/SHIP/SB_Hero_dorian_HD_albedo.jpg OUT.png --at 0.078,-0.149,1.747 --r 0.015 --feather 0.007`:
    a 3D clone stamp from the skin 2.5 cm beside it, `dorian_forehead_before_after.jpg`); albedo kept at the atlas's 1536x1024
    (JPEG q82, marked sb-tex-v1, as Ansel and Brega); `node bake-maps.mjs dorian` (AO 256, normal derived from the albedo at 512, until hero-shading
    bakes them from the bake source); `node face-rig.mjs dorian` (landmarks in face_rig.json, yaw -20). The glow map is black
    (no emissive parts).

## Checks
- P0 PASS (see 0, open 0); rig tore 0, 66 + 6 bones; LOD0 14,829 triangles (Rare band 12-15k).
- Sweep, all 13 clips he plays (clipcheck list), 8 frames a clip, battle_l, battle_r, front and back with the springs on
  (`dorian_sweep_battle_r.jpg`, `dorian_sweep_back.jpg`) plus 6 frames a clip front and back without springs: arms, legs and coat deform cleanly.
- Tear (offline): area 142 (old model 402), loose 0, still 0, float 0 (was 248), holes 1780 (was 8967). Before the armpit cut the
  coat flank stretched under the raised arm in Sword_Attack 2 (594); now the worst frames are Sword_Attack 2 and Jog 1/4 (~140,
  `dorian_tear_worst.jpg`, back view), not visible when textured.
  Death01 sinks without the ground clamp (RigProfiles.LegacyGroundClamp entry needed).
- gear_sim with the proposed `dorian:chain` settings and the clamp: inside 0 in every clip; the anchor hangs clear beside the right
  leg in Idle, swings in Jog and Sword_Attack and lies on the floor past the hand in Death01 and Defeat_Slump.
- Face: eyes open, no smears; Blink 41 vertices, JawOpen 146, Smile and Frown 75 (`dorian_face_check.jpg`).

## Hand-off
- hero-shading: normal and AO from `dorian_bake_source_tpose.glb`; the anchor reads near-black from behind.
- Fixed 2026-12-18 (lead review): the red scar between the brows (not on the card) is painted out; the albedo ships unsqueezed at
  1536x1024 (`dorian_atlas_check.jpg`: every island lines up, as the first build). Menu view against the card: `dorian_menu_vs_card.jpg`.
- Kept: the head glances about 20 degrees to his left, as on the card.
- Fixed 2026-12-18 (second lead review): the 1 cm dark stroke on the front of the crown. It was not a visible fold but a sliver
  face (0.35 cm2) whose UVs are a 0.4 px wedge on a chart edge, so it sampled the black atlas gutter; relaxing the geometry made
  it bigger. `node uv_sliver_fill_dorian.mjs heroes_hd/SB_Hero_dorian_HD.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg` paints the unused gutter
  texels round every such face (584 faces, 7,888 texels; no texel a proper face uses changes) with its neighbours' colour; then
  `bake-maps.mjs dorian --normal derive --force`. The GLB is unchanged (tear 142 offline). Sheet: `dorian_crown_before_after.png`
  (game Idle_Loop pose, smooth-shaded: crown close-up, crown, face, menu size).
