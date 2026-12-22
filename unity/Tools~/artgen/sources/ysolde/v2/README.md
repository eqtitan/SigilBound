# Ysolde v2 (TRELLIS-2 rebuild, 2026-12-18, draft)

Fighter in red leather with a two-handled chain whip (concept A: the chain hangs in one slack loop in front of her knees).

## Paid calls
See the lead's log. The rebuild steps below made no paid calls.

## Inputs
- Body: TRELLIS-2 hi mesh from ysolde_body_cut.png (not committed, 20 MB; scratch).
- Handle: TRELLIS-2 mesh from ysolde_handle_cut.png (wooden handle, brass ferrule, ring).
- Chain: procedural (blenderforge/ysolde_chain.py), 33 oval iron links.

## Recipe (Aveline v3 order, plus Ysolde's own steps)
1. hi_clean_ysolde.py (keeps every piece >= 40 verts; the shared rule dropped belt and vest panels).
2. eye_patch_hi.py (eyes were slits), p0_part --remesh to 11,500 tris, then `SB_FACE=2 rebake_outer_ysolde.py` (p0's UV
   charts overlapped, L458: overlaps removed, face islands scaled x2, outer-ray re-bake from the hi paint).
3. i3d_prep -> hi_bake_source -> i3d_rig with SB_BAKE_SRC (landmarks: blenderforge/i3d_landmarks_hero_ysolde.py).
4. parts_ysolde.py (ring up; left handle mirrored) -> accessory_attach (handle_r on hand_r, handle_l on hand_l, 0.26 m, grip 0.4).
5. compress-hd -> ysolde_atlas.py (accessory atlas folded into the 1024 albedo).
6. Face: ysolde_eyes.py (open eyes painted by 3D position on the clean re-bake).
7. ysolde_chain_frame.mjs + ysolde_chain.py (chain sb_64_0..12 on hand_r, a Chain-kind spring chain) -> repack-glb.
8. bake-maps --normal derive, compress-textures, normal 768, black glow.
9. Rig fixes: ysolde_lift.py 0.05 (soles under the floor), ysolde_hipsmooth.py (skirt-to-thigh tear), ysolde_pelvis.py
    with qclip.txt (pelvis frame = clip rest, so Death01 lies on the floor).

## Files here
- chain_frame.json: the Idle_Loop:0 hand/leg frames the chain was laid out in.
- qclip.txt: the clip skeleton's pelvis rest rotation used by ysolde_pelvis.py.
- ysolde_bbox.json: i3d_prep's bounding box. physics_classify.json: classifier output for the final GLB.
- Concept, body and handle images with their prompts.

## Known limits
- The long chain hangs from the right handle only (the solver has one anchor); its free end rests near the left handle.
- 2026-12-21: ysolde_chain2.py + repack-glb.mjs gave the left handle its own 0.7 m chain (sb_65_0..7 on hand_l), as on the portrait, and drew
  both chains with 36-triangle, 6 cm links to stay inside a Rare hero's 15,000 triangles (14,966 -> 14,786). Runs last, on the shipped GLB.
- Landmarks grade the bodice's spine_03 share out across the flanks (a hard edge tore the waist in Sword_Attack).
- A small wrist stretch in Defeat_Slump's last frame.

## v2.2 (2026-12-18): face detail, strand cut, skin tone (free)
- `py face_hd_ysolde.py RIG.glb BAKE_SRC_TPOSE.glb RIGHD.glb RIG_ALBEDO.jpg`: splits the face triangles (449-tri patch), projects them onto the hi mesh, sets the face-crossing strand (340 welded verts) onto a depth membrane spanned by the surrounding skin (push max 16 mm), smooths the head normals.
- Handles: accessory_attach `--tris 200` each. Chain: `SB_LINK=8,3 bash finish.sh` (1584 tris). Total 14,914 tris.
- `py ysolde_faceskin.py AT.glb albedo_atlas.jpg OUT.jpg` (tone 186,124,100, hairline arc 1.756-1.6x^2): strand texels repainted to skin, cheek patch evened to the card tone; then ysolde_eyes.py.
- face-rig (scratch copy, not committed): `"ysolde": {"eyes": [[-0.0336, 1.758], [0.0336, 1.758]], "eye": [0.020, 0.013], "mouth": [0.0, 1.689], "mouthW": 0.048, "chin": 1.660}` gives Blink 116, JawOpen 312, Smile 67, Frown 67 vertices; both eyes close.
- tear 91 (unchanged), gear_sim inside 0 on all clips.

## v2.3 (2026-12-18): hairline repaint (free)
- ysolde_faceskin.py now paints every pale texel above a swept hairline `HL = 1.756 + 0.49x - 0.86x^2 + 1.2 mm wave - 2.5*max(0, -x-0.058)` (bind frame, before lift) with a hair-colour field plus fine streaks, feathered 6 mm; dark texels keep their detail. The v2.2 skin wedge at the top centre and her right temple is now fringe, like the card. Geometry unchanged (14,914 tris).
- Face shading check: `rend_pose.py` (scratch) renders the hero smooth-shaded in Cycles at the game's Idle_Loop pose, with vertex positions from tear_check's skin path (`dump_pose.mjs`). Blender's own armature rest is NOT the game pose for this rig (rest fix), and its renders mislead. Sheet: work/rev/solid_cmp.png.
- face_rig entry is unchanged (Blink 116, JawOpen 312); tear 91; gear_sim inside 0.

## v2.4 (2026-12-18): face on its own UV island (free; replaces the v2.2/v2.3 face repaints)
- `py face_uv_ysolde.py HERO.glb ALBEDO.jpg BAKE_IN.glb BAKE_SRC_TPOSE.glb HI.glb OUT.glb OUT_ALBEDO.jpg --nz 0.12 --box=-0.1,0.1,1.57,1.875,0.0` (Blender half `face_uv_ysolde_bl.py`): the front of the head and neck (1,755 tris) gets a new front-planar UV island in a 512 x 1024 strip (albedo 1024 -> 1536 x 1024; old UVs scaled in u, old texels unchanged) and is re-baked by an outer ray from the TRELLIS-2 paint through the T-pose bake source (99.3% ray hits); small dark specks evened; then `ysolde_eyes.py --eyes=-0.0336,0.0336,1.758`. No vertex moved.
- Quantize with compress-hd's settings but without prune (prune deletes the chain tip sb_64_12), then face-rig, bake-maps --force --normal derive.
- face_rig entry unchanged: Blink 106 (both eyes close), JawOpen 301. tear 91; gear_sim inside 0.
- The patchy look in the hard-sun Cycles render was partly the hair shell's cast shadow on the face, not texture (a no-shadow render is clean).

## v2.4 shadow check (2026-12-18): how the game shades the face (no model change)
- Hero page / menu: SigilCharacterPainted.shader sets `atten = lerp(atten, 1, _SigilStudio)`, and App.HeroCamera sets _SigilStudio = 1 on the page, so heroes get NO cast shadows (no self-shadow) there. Lights: studio key (-0.5,0.7,-0.55) x1.35 and kicker (0.6,0.45,0.75).
- Battle: heroes cast shadows (HeroModels ShadowCastingMode.On) and receive them (receiveShadows default, the shader uses shadowAttenuation): Low off, Medium hard 1024 px over 16 m (about 3 cm texels), High/Ultra soft 2048/4096. Sun BattleLight 44/35, strength 0.82.
- The hard hair-shaped blotches came from our zero-angle Cycles sun only. Game-light renders (scratch rend_game.py: menu = studio lights, no shadows; battle = sun 44/35, soft shadows, 33 deg camera): clean face in the menu, no visible hair shadow on the face in battle. Sheet: scratch ch/ysolde/work/V25/ysolde_game_light.png. Geometry not touched: tear stays 91 offline (prepared not run here).

## v2.5 (2026-12-18): mouth smear in Hit fixed in the AO map (free; no geometry or albedo change)
- Real build 50434836797 showed a dark smear from her right mouth corner to the chin in Hit-0..2 (also Ult/Win frames whenever the face turns to the camera); the menu close-up was clean.
- Cause: the AO map. bake-maps reaches 14% of the bind-pose extent; her T-pose chain makes that 2.1 m, so 30 cm: hair and collar baked AO 0.37-0.5 beside the mouth, and the shader puts AO fully on ambient, so the shaded side of the face read dark in battle. Ruled out: JawOpen (Pain weight 0.25, about 2 degrees), lip stretch, mouth interior or back faces (none), gutter slivers (the whole lower face is on the v2.4 strip), hair dragged by the mouth (no hair vertex moves over 1 mm; lower face is 100% Head; no spring chain near the face).
- `node ao_face_ysolde.mjs heroes_hd/SB_Hero_ysolde_HD.glb <shipped AO> heroes_hd/SB_Hero_ysolde_HD_ao.jpg 0.03` (unity/Tools~/models; input = the 7a387f66 AO): AO re-baked at reach 0.03 (6 cm) and used only on the face/neck strip (u >= 2/3); the rest of the atlas is unchanged. AO beside the mouth 95-200 -> 190-245 of 255.
- Albedo (v2.4 face island), normal map, GLB and face_rig entry unchanged. Tear 91 offline (unchanged, GLB byte-identical).
- Sheet: ysolde_mouth_before_after.jpg (real Hit-1 crop; Hit-1 pose with the Pain face, jaw fully open, at rest; soft key light, albedo x AO, normal map).
