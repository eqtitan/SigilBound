# Aveline v3: remodel with high-detail bakes (regen worker A, 2026-12-13)

Lead brief: she was flat (no normal or AO maps), and maps derived from her painted texture failed two reviews. Rebuilt
from a high-detail TRELLIS-2 mesh, so hero-shading can bake real normal and AO maps. Her portrait is the truth:
`unity/Assets/Resources/Portraits/portrait_aveline.jpg`.

## Paid calls (fal.ai)
| Step | Call | Cost |
|---|---|---|
| Body image, first try (hair flew out, feet crossed) | nano-banana edit, portrait as reference: `aveline_body_prompt.txt` -> `aveline_body_concept_1.png` | $0.04 |
| Body image v2 (feet still crossed: legs mirrored in 2D, `aveline_apose.png`) | nano-banana edit: `aveline_body_v2_prompt.txt` -> `aveline_body_v2_1.png` | $0.04 |
| High-detail mesh | `fal_trellis2.py` (fal-ai/trellis-2, 1536, 4096 textures, 500k, seed 21) on `aveline_cut.png` | $0.35 |
| Face repaint | nano-banana edit: `closeup/prompt_face.txt` on `closeup/face_render2.png` -> `closeup/face_paint_1.png` | $0.04 |
| Gown swatch | nano-banana edit: `aveline_gown_swatch_prompt.txt` -> `aveline_gown_swatch_1.png` | $0.04 |
| Wing sheet | nano-banana edit: `aveline_wings_prompt.txt` -> `aveline_wings_1.png` | $0.04 |
| **Total** | | **$0.55** |

The raw TRELLIS-2 mesh (`aveline_hi.glb`, 21.6 MB, 479k triangles) and its eye-patched copy (`aveline_hi_eyes.glb`, 18.7 MB)
are too large for the repo. They are kept outside it, in the lead's shared notes folder `aveline_v3_hi/`. Everything
the game and the bakes need is committed here.

## Steps (blender = the bpyenv python; models = unity/Tools~/models)
1. `blender hi_clean.py -- aveline_hi.glb hi_clean.glb`: drops the stray bits round the hair; pieces are found by position.
2. `blender eye_patch_hi.py -- hi_clean.glb aveline_hi_eyes.glb -0.0182,0.4257,0.019,0.0095 0.0320,0.4257,0.019,0.0095`:
   TRELLIS-2 sculpted her painted open eyes as closed lids under a brow ledge, so they are patched before anything else.
3. `node p0_part.mjs aveline_hi_eyes.glb p0/aveline_body.glb --hero aveline --remesh` at 17,000 triangles (the raw path tore at 33x decimation).
4. `blender i3d_prep.py -- p0/aveline_body.glb aveline PREP`, then `SB_BAKE_SRC="BAKE_IN.glb;aveline_bake_source_tpose.glb" blender i3d_rig.py -- --hero aveline --clean PREP/aveline_clean.blend --out RIG`
   (`BATCH["aveline"]` in i3d_landmarks_portrait.py). BAKE_IN is `blender hi_bake_source.py -- aveline_hi_eyes.glb p0/aveline_bbox.json BAKE_IN.glb 160000`.
   **`aveline_bake_source_tpose.glb` is hero-shading's bake source**: 160k triangles, carried into the T-pose with the body's own
   weights; it is within 0.3 cm (median) of the game mesh.
5. Face: `project_paint.mjs` inpaint (base texture's green specks at the eye corners) then bake `closeup/face_paint.png` (front, `@200@1@@hue=180`)
   and `closeup/side_clean.png` (her right side) at 2048.
6. Parts: `py parts_aveline_tex.py aveline_wings_1.png PARTS`, `blender parts_aveline.py -- RIG/SB_Hero_aveline_HD.glb PARTS PARTS`, then
   `blender accessory_attach.py -- RIG/SB_Hero_aveline_HD.glb OUT aveline PARTS/aveline_wings.glb:fitted PARTS/aveline_hoop.glb:fitted
   --fitted-bone aveline_wings=spine_03 --fitted-bone aveline_hoop=pelvis --fitted-strands aveline_hoop=PARTS/aveline_hoop_strands.json
   --skirt aveline_gown_swatch_tinted.png --skirt-top 1.10 --skirt-hem 0.10 --skirt-gap 34 --skirt-tuck 0.008 --skirt-flare 2.4 --skirt-ragged 0.03 --skirt-tiles 2 --skirt-tile-shift 0.25`
   (the swatch tinted to her bodice green 28,100,34).
7. Ship: `compress-hd.mjs` on step 6's output, then the chains on the compressed GLB: `py wing_chain.py` (wings, sb_35..38) and
   `py hoop_chain.py` (hoop, sb_64 along its axis), then `node repack-glb.mjs IN OUT` (drops the old weights the chain tools leave;
   compress-hd after them would prune the chain tips), step 5's bake on the shipped atlas, `compress-textures.py`, `face-rig.mjs aveline`
   (landmarks in face_rig.json). The hem is at 0.10 m (was 0.06: it cut the floor grid, 2026-12-14).

## Checks
- P0 PASS (see 0, open 0); rig 66 bones, tore 0; LOD0 22,872 triangles (Legendary band 19-24k).
- Pose gate: all ten poses pass on stretch (worst kneel 0.37%). Crouch and kneel put the floor-length gown under the floor, as with every
  kit gown (RigProfiles.LegacyGroundClamp). Clip worsts: Sword_Attack 1.50%, Defeat_Slump 1.01% (hair at the shoulder), Jog 0.81%, Death01 0.79%.
- Tear (offline, prepared): area 37 (was 1989), sunk 19 (was 58), float 0; baseline updated.
- gear-system review fixes (2026-12-14, L318): the hoop lies flat round her in Death01 and Defeat_Slump and stays level standing and
  after Hit_Kneel (gear_sim); the hem clears the grid. Tear unchanged; GLB 0.95 MB.
- Fresh reviewer (2026-12-13): FAIL on the first pass. Fixed: glowing threads hand to hoop and across it, wound hoop, gown flare,
  front slit and ragged hem, larger wings. Still open: see the hand-off notes below.

## Hand-off
- hero-shading: normal + AO from `aveline_bake_source_tpose.glb` onto the shipped mesh; the wings read grey from behind
  (two-sided sheets, back copy lit from the front): translucency/rim belongs to the shading pass; the thread glow is in `_glow.png`.
- gear-system: the gown is 8x3 skirt chains (sb_0..7) and needs leg colliders. Offline, unsimulated, the legs cut through it in Jog,
  Sword_Attack, Hit_Kneel and Death01. Also wing chains (wings are rigid on spine_03; the old `aveline:softwings` SpringRigs entry is for
  the old model) and hair chains (Defeat_Slump bows the head into the shoulder locks).
- Open: the face morphs are shallow (Blink 7 vertices, the 17k mesh is coarse round the eyes and lips).

## Next pass (lead, 2026-12-14): after PR #223 reaches main, with the gown
Her owner sheet waits until the whole hero has no known faults. Real build 49208615352 (f14bbb8a) passed the hoop and hem fix,
but two faults remain:
- Death01, back camera (clip-aveline-back-Death01-5): the hoop, now lying, tilts through her legs and gown. The sb_64 axis bone
  meets nothing (Mask 1024), so the ring takes no account of her legs.
- Her legs show through the gown in Jog, Sword_Attack, Hit_Kneel and Death01: the gown's 8x3 skirt chains need the leg
  colliders from PR #223.
Do both in one pass on this branch once #223 is in main, then a real build and her owner sheet.

