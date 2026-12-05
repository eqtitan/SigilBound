# Nettle re-rig sources (2026-12-03)

The shipped GLB before this re-rig (commit 67603590) held a rig whose joints missed his body by 10 cm, so his arms tore
in Sword_Attack. `i3d_unpose.py` rebuilt his mesh in its generated pose from that GLB; the result is kept here because the
re-rigged GLB can no longer be unposed with the old joints.

- `nettle_genpose.npz` - the generated-pose mesh (glTF coords, recentred: x -0.09, z +0.185): V, UV, F.
  Made with `i3d_unpose.py -- nettle SB_Hero_nettle_HD.glb@67603590 nettle_genpose.npz --dx -0.09`
  (with `PREV_JOINTS["nettle"]` = the 11-27 joints).
- `nettle_tail.npy` - the tail's vertices in that mesh (Blender coords), picked by their orange/white fur texels below
  0.97 m; `_nt_tail` in `i3d_landmarks_portrait.py` uses them.

Rebuild (unity/Tools~/blenderforge, bpy venv; the bpy module needs `import bpy` before mathutils, so run the scripts
through a runner that imports bpy first):
1. `i3d_unpose.py -- --blend nettle_genpose.npz ../models/heroes_hd/SB_Hero_nettle_HD_albedo.jpg nettle_clean.blend`
2. `i3d_rig.py -- --hero nettle --clean nettle_clean.blend --out OUT`
3. `node ../models/i3d_refit.mjs nettle OUT/SB_Hero_nettle_HD.glb FIT/SB_Hero_nettle_HD.glb` then `node compress-hd.mjs FIT`
4. `face_lock.py face_lock.json FIT DST nettle`, then `physics_rig.py DST.glb heroes_hd/SB_Hero_nettle_HD.glb nettle` (last)
5. `node bake-maps.mjs nettle --force`, `node face-rig.mjs nettle`
Keep the committed albedo (i3d_rig re-encodes its own copy; UVs are unchanged).

# Regenerated 2026-12-05 (stage 17 art gate, lesson L213)

The 12-03 mesh above was rebuilt from an already torn model (loose triangles), so his arms and torso stayed shards
whatever the weights. He is now built from new parts made from his portrait (Gemini images, fal TRELLIS meshes):
`nettle_body3.glb` (body without accessories: the fox hood pushed back like a cap so his face is open, closed fists), `nettle_pack.glb`,
`nettle_dagger2.glb` (+ `nettle_dagger2_l.glb`, a copy for the left hand) and `nettle_tail.glb`; prompts and cut-outs
beside them, concept picks in `nettle_options*.jpg`. Earlier bodies (a black visor over the face and open hands; then the
hood's snout hiding his eyes) and the first dagger (its thin blade was lost in 3D) failed review and were dropped.
Rebuild: `bash ../../../blenderforge/build_nettle_1205.sh` (run from unity/Tools~/blenderforge).
