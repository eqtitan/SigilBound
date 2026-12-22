# Ambrose v2: remodel with high-detail bakes (regen worker A, 2026-12-18)

Lead brief: rebuild the warden (Epic: LOD0 15,000-19,000 triangles, 2048 textures) from a high-detail TRELLIS-2 mesh, with his
key ring at the left hip on a short spring chain and an iron cargo hook in his right hand (owner decision: option B, hanging
clear of the leg and coat). His heavy grey greatcoat falls to mid-calf and must not tear with the legs. His portrait is the truth.

## Paid calls
See the lead's log.

## Sources here
- `ambrose_concept_a/b_*`: the two concepts (B chosen). `ambrose_keys_*`, `ambrose_hook_*`: part images and prompts.
- `ambrose_body_*` (first body): its mesh lacked the right forearm and fused the left arm to the coat (`ambrose_hi_raw_views.jpg`), L456.
- `ambrose_body_v3_*`: the A-pose body the mesh was made from (TRELLIS-2 1024, seed 21). Arms clear of the coat; no shoulder strap.
- `ambrose_coat.npy`: the coat's vertices on the remeshed body (coat_ambrose.py), used by the landmarks file.
- `ambrose_keys_built.glb`, `ambrose_hook_built.glb`: the parts as attached (parts_ambrose.py output).

## Recipe (Aveline v3 order)
1. `hi_clean.py` on the high-detail mesh (open painted eyes: no eye patch).
2. `node p0_part.mjs ambrose_body.glb p0b/ambrose_body.glb --hero ambrose --remesh --tris 10800 --tex 2048` (10,800 leaves room for
   the armpit cut and the parts inside the band).
3. `blender i3d_prep.py -- p0b/ambrose_body.glb ambrose PREP`, then `blender coat_ambrose.py -- PREP/ambrose_clean.blend ambrose_coat.npy`:
   the coat and legs are one voxel-remeshed surface, so the coat is found by surface distance (two-seed Dijkstra from the ankles
   and from cloth far from the leg line), not by connectivity.
4. `SB_BAKE_SRC="BAKE_IN.glb;ambrose_bake_source_tpose.glb" blender i3d_rig.py -- --hero ambrose --clean PREP/ambrose_clean.blend --out RIG`
   (`i3d_landmarks_hero_ambrose.py`): P0 recipe, the coat on a graded pelvis share 0.75 at the belt to 0 at the hem (L243), shell and
   lining as one layer, the hips above the coat set (0.80-1.06 m) on a pelvis share 0.6 fading to the belt and the crotch (bone heat gave them 50-60% thigh: Roll and Crouch tore there), soften 0.06, jaw graded onto the head, rigid gloves, and `"armpits": 0.08` (the sleeve parted from the ribs 20 cm under
   the shoulder; the flank under the raised arm stretched in Sword_Attack, tear area 1569 -> 526). BAKE_IN is
   `hi_bake_source.py` at 160k. **`ambrose_bake_source_tpose.glb` (kept in the worker's scratch) is the bake source.**
5. Albedo: the 2048 p0 texture replaces i3d_rig's 1024 copy, with `repaint_ambrose.py` softening light streaks on the sleeves.
   After the attach, `retouch_ambrose.py` darkens the hair to the card's near-black and evens a pale patch on the left shoulder cape.
6. Parts: `parts_ambrose.py` (key ring 0.52 m (the card's size) on its own bone; hook 0.30 m with three procedural links above its eye), then
   `attach_ambrose.py -- 6 -0.09 0.99 ... ambrose_keys.glb:hip_l:hang ... --yaw ambrose_keys=0 ...`
   (accessory_attach with the key ring's anchor moved to the belt front below the buckle, on the side the card and concept B show it (image left, his right), hanging 6 degrees forward, ring face-on; the tool's side-hip anchor read as a back-hip ring in the build and stuck up off his back face down).
7. `compress-hd.mjs`, `repack-glb.mjs`, `maps_ambrose.py` (Cycles normal and AO from the bake source; island rims refilled from inside and padded, so no seam lines; parts third flat), `compress-textures.py`,
   `face-rig.mjs ambrose`.

## Result
18,650 triangles, 75 joints, atlas 3072x2048 (body 2048 + parts slot), normal 768x512, AO 384x256, black glow.
tear_check (battle clips, 12 frames) area 167 (still 216: the front ring barely moves offline in Jog_Fwd_Loop; springs move it in game), all clips 1009, tore 0. Blink 21 vertices (eye radii 0.022 x 0.013). No coat chains: a fused coat over the legs tears on chains (L018); the key
ring (sb_64) and hook (sb_65) are the only spring chains.

## Known faults
- Crouch_Idle_Loop (stun/defeat): the coat back drapes over the heels like a shell (no hole). Face down (Defeat_Slump) the ring goes into the floor (accepted by the lead).

## Face fix (2026-12-19, real-build review of run 50517909329)
His left half-face (+x: eye, forehead, hair) sat on a long coat chart at 2.1 px2/cm2 against 15.4 on the right half: in
every clip it read as a smeared slit eye, brown hair and a hard diagonal seam over the forehead (the shader takes hue
from the mip-2 blur, so a 16 px patch is all neighbour colour). `uv_grow.mjs` moved those 218 faces into their own
168x176 px chart at the right half's density (23 vertices split at the new seam; shape, skin and face rig unchanged;
albedo, normal and AO re-baked into the new place), then `face_mirror.mjs` painted it from the right half, mirrored,
above the nose (blended out by the mouth). Vertices 26,863 -> 26,886; tear_check unchanged (area 205, still 216).

**2026-12-21, coat as cloth:** `blenderforge/coat_springs.py SRC DST`, then `models/repack-glb.mjs`. The greatcoat below the belt hangs on
ten Skirt chains (`ambrose:skirt`) instead of leg weights, the back slit is drawn shut and the boot shafts are slimmer under the hem.
Run it last: it needs a GLB without the chains, so redo it from the version before it after any other change to the body.
