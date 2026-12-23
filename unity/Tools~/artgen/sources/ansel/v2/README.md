# Ansel v2: rebuilt from a high-detail mesh, brass censer on a chain (regen worker A, 2026-12-18)

Lead brief: rebuild Brother Ansel (Rare monk) from the TRELLIS-2 mesh of his picked concept A, with the brass censer hanging
from his LEFT hand on a short chain, clear of his leg. His portrait is the truth:
`unity/Assets/Resources/Portraits/portrait_ansel.jpg`.

## Paid calls
See the lead's log (concepts A/B, body image, censer image, the two TRELLIS-2 meshes). No paid call was made in the
rebuild below: the face fix is a free paint (paint_irises.py + project_paint.mjs bake).

The raw TRELLIS-2 meshes (`ansel_hi.glb`, 20 MB, 494k triangles; `ansel_censer.glb`, 5.5 MB) are too large for the repo and
stay outside it (lead's scratch `ch/ansel/`). `raw/` has their front/side/back renders; `*_mesh.log` the request ids.

## Steps (blender = the bpyenv python; models = unity/Tools~/models; BF = unity/Tools~/blenderforge)
1. `blender BF/hi_clean_ansel.py -- ansel_hi.glb hi_clean.glb`: re-export only. hi_clean.py would drop the 1,021-vertex chest
   medallion (its own piece); Ansel has no stray bits to drop.
2. No eye patch: the sockets are smooth, not sculpted closed lids. The texture paints squinting slits (step 7 fixes them).
3. `node models/p0_part.mjs hi_clean.glb p0/ansel_body.glb --hero ansel --remesh --tris 12600` (P0 PASS see 0 open 0).
4. `blender BF/rebake_outer_ansel.py -- hi_clean.glb p0/ansel_body.glb p0/ansel_body_v2.glb 0.04 0.02`: the remesh atlas had
   1,073 overlapping triangle pairs (the gold stola shared texels with the robe behind it: gold and red shards, L458). Keeps
   p0's UVs, lifts the hidden face of each overlapping pair to its own island, repacks, and re-bakes colour by a ray walk from
   outside (first surface facing the ray within 2 cm; 99.4% of texels) so the thin stola does not take the robe under it.
5. `blender BF/i3d_prep.py -- p0/ansel_body_v2.glb ansel PREP`; `blender BF/hi_bake_source.py -- hi_clean.glb PREP/ansel_bbox.json
   BAKE_IN.glb 160000`; `SB_BAKE_SRC="BAKE_IN.glb;ansel_bake_source_tpose.glb" blender BF/i3d_rig.py -- --hero ansel --clean
   PREP/ansel_clean.blend --out RIG` (landmarks: `BF/i3d_landmarks_hero_ansel.py`). **`ansel_bake_source_tpose.glb` is
   hero-shading's bake source** (160k triangles, T-pose, body weights).
6. `blender BF/accessory_attach.py -- RIG/SB_Hero_ansel_HD.glb ACC ansel ansel_censer.glb:hand_l:swing --along ansel_censer
   --size ansel_censer=0.42 --grip ansel_censer=0.965 --tris ansel_censer=1800 --swing ansel_censer=0.43,-0.497,1`: the censer
   (ring, chains and pot, one rigid piece) hangs from the fist on one Chain-kind bone sb_64_0 (+ tip sb_64_1): a pendulum
   from the ring, so chain and pot swing together and never stretch.
7. Face: `node models/project_paint.mjs render ansel PP face=0,0,0,1.72,0,0.14,1024 --glb ACC/... --albedo ACC/...`,
   `py BF/face_prep_ansel.py face.png face_prep.png` (creases out, beard to stubble, neutral mouth), `py BF/paint_irises.py
   face_prep.png face_paint.png --iris 92,58,40 --eye 372,440,72,19 --eye 652,440,72,19 --irisr 1.15`, then `bake ... 
   "face=face_paint.png@1@@1500@hue=180@feather=0.15" --size 2048` and the 2048 master resized to 1536x1024 by PIL (the
   tool's own downsized JPEG lost the change). Two passes (`closeup/face_paint2.png`, eye opening 74x24). Radius 1500 = take
   the picture's colour, not only its detail.
8. `node models/compress-hd.mjs ACC` (keeps sb_64_1), `node models/repack-glb.mjs`, `node models/bake-maps.mjs ansel --normal
   derive --force` (AO + albedo-derived normal; hero-shading re-bakes both from step 5's source), `compress-textures.py` on a
   folder with only Ansel's maps, glow = black 512 PNG (no glowing part; the censer embers are a shading/FX job), face-rig
   (landmarks below).

9. Face fix (free): `py BF/face_hd_ansel.py RIG/SB_Hero_ansel_HD.glb ansel_bake_source_tpose.glb RIG_HD.glb` (face patch split 1-to-4 and
   projected onto the bake source: smooth face, more blink vertices), step 6 again on it with `--tris ansel_censer=1200`, then
   `py BF/face_skin_ansel.py ACC/SB_Hero_ansel_HD.glb ALBEDO ALBEDO_OUT` (bald scalp + crown tonsure tuft as the card, card skin tone on
   face, neck, wrists and hands only), step 8 again. `closeup/face_menu_check.png`: old / first rebuild / now / card.

## Checks
- LOD0 14,992 triangles (body 13,792 with the denser face + censer 1,200; Rare band 12-15k). 68 bones (66 + sb_64_0/1). Rig tore 0, holes 0.
- tear_check (offline, not prepared): area 71 sunk 10 float 0 still 0 (old model: 425 / 16 / 256 / 310); --all 77 / 16.
  Worst frame Sword_Attack 2 (71 cm2, lunge); sunk only on knees/lying (Hit_Kneel 5%, Defeat_Slump 10%). Pelvis rest fix 0 deg.
- gear_sim (shipped settings): runs; censer inside 0 cm in every clip. With the proposed `ansel:chain` entry it swings
  14 cm in Idle, hangs below the fist in the cast, lies on the floor in Death01 (low 0.12 m).
- Swept front + back, 8 frames: Idle_Loop, Sword_Idle, Walk_Loop, Jog_Fwd_Loop, Sword_Attack, Spell_Simple_Shoot/Enter,
  Hit_Chest, Hit_Kneel, Hit_Head, Death01, Defeat_Slump, Idle_Talking_Loop (before = old kit-era model).

## Hand-off / still open
- Face (fixed 2026-12-18): smooth denser face, card skin tone, bald scalp with the crown tonsure, both eyes close on Blink.
  Left: the head chart is small (the face is soft in an extreme close-up); a few pale specks on the back of the left hand.
- Looks.cs still says Prop "sword" (Blade family: Sword_Idle + Sword_Attack). A censer reads better as Support
  (Idle_Loop + Spell_Simple_Shoot): lead's call.
- The robe is classified "skirt" (pelvis, 0.63-1.04 m) and left without chains (graded on the pelvis, as Lune's); no frame
  showed legs through it.

## v2.1 censer chain (2026-12-18, free)
- `py blenderforge/censer_chain_ansel.py SHIPPED.glb OUT.glb --links 4 --pitch 0.028 --scale 0.75 --tris 1040`: 4 brass links (fist link on hand_l, three on sb_64_0), censer on sb_64_1 (old tip made a joint) with tip sb_64_2; censer 0.75 size, 1,040 tris. Hero 14,976 tris, 69 joints. Then repack-glb, quantize without prune, repack-glb, face-rig.
- tear 6 (--all 77), gear_sim inside 0 (cast: hangs under the fist; Death01 low 0.08 m). SpringRigs ansel:chain unchanged.

## v2.1 hip slit (2026-12-18, free)
- Real build run 50414128313 showed a black slit under the belt at his right hip in every back frame. Cause: bake-maps bakes AO on the bind T-pose, where the bell-sleeve drapes hang a few cm beside the flared robe; the drapes' inner faces and the robe's side seams baked at AO 3-25/255, and the hero shader multiplies the ambient by AO, so once the arms move these faces show black (albedo there is ordinary robe red; a flat albedo render has no slit, albedo x AO does). Not an open mesh or a UV gutter.
- `py blenderforge/ao_floor_ansel.py SB_Hero_ansel_HD.glb ao_in.jpg SB_Hero_ansel_HD_ao.jpg --floor 0.55`: AO of arm faces and the robe hip band (y 0.6-1.1) floored at 0.55, feathered. Geometry, albedo, UVs, tunic length unchanged: tear 6, gear_sim inside 0.
- Sheet: scratch ch/ansel/work/H/ansel_hip_ao.png. Needs a real-build recheck of the back frames.

## v2.1 robe reweight (2026-12-18, free)
- Real build run 50434836797 (his own Sig_Ansel_* clips): a torn red strip from the left sleeve to the hip when the censer arm lifts (Win, Ult, Cast) and the robe sides lifting like fins in Support. Cause: the fused T-pose robe carried up to 44% upper-arm/forearm weight down to the hem (the arms were what pulled its flared sides in), and thin drape webs joined each forearm's underside to the robe side.
- `py blenderforge/robe_weights_ansel.py SB_Hero_ansel_HD.glb OUT.glb --ref <arms-down frame>` (ref = Sig_Ansel_Idle u 0.3 posed with the old weights: positions + joint matrices): arm share stripped from the robe below the armpit (feathered y 1.12-1.28, sleeve bells |x| > 0.33 keep theirs), handed to the vertex's own spine/pelvis/thigh bones; robe bind shape rebuilt from the idle drape; 470 web triangles cut and the 7 openings capped with 104 triangles on copies of the loop vertices (118 freed web vertices reused, set to one plain robe texel). Vertex count 12,760 and order kept; UVs unchanged except those 118 reused vertices; 14,610 tris; 71 nodes. Then repack-glb -> quant.mjs -> repack-glb -> face-rig (Blink 64).
- Tear 6 offline (our clips, line 7), 0 on his clips; holes 0; gear_sim censer inside 0 on our clips and on Sig_Ansel Idle/Win/Ult/Support/Cast/Strike/Death.
- Side curls (review 2): from behind, the robe's thin side curls at both hips showed their inside as a dark vertical strip. `py blenderforge/robe_curls_ansel.py SB_Hero_ansel_HD.glb OUT.glb artgen/sources/ansel/v2/robe_curls_tris.txt` flattens those 435 triangles' vertices into the surrounding robe (Laplacian, 40 rounds, bind positions only); then repack -> quant -> repack. The list comes from z-buffer back-face visibility in back views (az 140-220) of shoulder-lowered poses. Tried and dropped: re-opening the flattened creases (spikes at the hips) and adding front views to the list (tear 32).
- Tear 6 (our clips), 0 (his clips); censer inside 0 on both sets.
- Sheet: scratch ctd/ansel/robe_reweight_before_after.png (build frames; before/after in the build's arm poses; hip close-ups). 
- Front-left hip slit (review 3): `py blenderforge/robe_curls_ansel.py <v2.1 after pass 1> OUT.glb artgen/sources/ansel/v2/robe_curls_front_tris.txt 20 <pre-reweight v2.1 GLB> 0.34` flattens the 123 inside-out edge triangles found in front views and reopens edges shrunk under 0.34x (tear stays 6; without the reopening tear went to 15). Sheet adds a front-left-hip row (Win-3, Support-3). Left: a few sub-pixel speckles where the trouser and robe-lining surfaces meet under that hem edge in a 0.45 m close-up; not visible at battle distance. Needs a real-build recheck.

## v2.1 scalp tuft and robe-slit slivers (2026-12-19, free)
- Real build run 50564851276 (gear-physics review): a dark oval on his crown read as a hole (front frames, e.g. 232, 307), and pale torn slivers stuck out of the robe's side slits in Support and HitHead (270-273, 292-297).
- Slivers: thin folded-back fins in the bind mesh at the slit tops and side trim (there at rest, not a pose fault). `py blenderforge/robe_curls_ansel.py SHIPPED.glb OUT.glb artgen/sources/ansel/v2/robe_spikes_tris.txt 30 SHIPPED.glb 0.34` (378 welded vertices, max 10 cm), then `node models/repack-glb.mjs`. Vertex count, UVs, weights and face morphs unchanged.
- Hem and tuft: `py blenderforge/robe_hem_ansel.py OUT.glb ALBEDO_IN ALBEDO_OUT`. It smooths the painted sawtooth hem under the slits (3 passes), paints thigh faces hidden under the robe trouser dark (the red drips), and repaints the crown tuft as brown hair with a soft edge, as on the card. Albedo 1536x1024, q88, sb-tex-v1.
- Checks: tear 6 (unchanged; Sig_Ansel clips 0 before and after); gear_sim censer inside 0; `--all` worst frame 153 -> 175 cm2 only in Crouch/Roll/Kneel clips he never plays. Shader colour-path check of the tuft (hue from the 4x4 blur). Left: a few small dark notches along the hem on his right side in a 0.5 m close-up.
