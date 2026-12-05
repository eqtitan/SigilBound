#!/usr/bin/env bash
# Seraphine of the Seventh Bell, the steps after build_seraphine.sh (regen worker A, 2026-12-05): ship the built hero into
# heroes_hd and run the texture passes, from committed sources only.
#   bash build_seraphine_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_seraphine.sh wrote)
# Steps:
#   1. lift_dark + compress-textures on a copy of the built albedo, copy GLB + albedo into heroes_hd, bake-maps, face-rig
#      (landmarks in Tools~/models/face_rig.json, read off face-rig.mjs's 5 cm grid sheet)
#   2. face detail pass: the committed Gemini close-up (closeup/face_paint.png, closeup/prompt_face.txt) projected onto her
#      own UVs, view radius 40 (TRELLIS gave her half-closed smudged eyes and a gold blotch on the brow: broad shapes must
#      come from the paint, not only fine detail)
#   2b. the brown-taupe back of the robe top, tunic and hood to the front's ivory; the hood lining round the face to cream
#   3. compress-textures, bake-maps --force
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
cd "$M"
H=heroes_hd/SB_Hero_seraphine_HD_albedo.jpg
# 1 (on a copy: WORK_DIR/final stays as build_seraphine.sh left it, so this script can run again)
rm -rf "$W/ship"; mkdir -p "$W/ship"; cp "$W/final/SB_Hero_seraphine_HD.glb" "$W/final/SB_Hero_seraphine_HD_albedo.jpg" "$W/ship/"
"$PY" ../blenderforge/lift_dark.py "$W/ship/SB_Hero_seraphine_HD_albedo.jpg" 2>&1 | tail -1
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f heroes_hd/SB_Hero_seraphine_HD*
cp "$W/ship/SB_Hero_seraphine_HD.glb" "$W/ship/SB_Hero_seraphine_HD_albedo.jpg" heroes_hd/
node bake-maps.mjs seraphine 2>&1 | tail -1
node face-rig.mjs seraphine 2>&1 | tail -1
# 2a the face detail pass first: run after the recolour it registered against the changed hood and blurred her face (r4)
mkdir -p "$W/face"
node project_paint.mjs render seraphine "$W/face" face=0,0,0,1.69,0.02,0.13 | tail -1
node project_paint.mjs bake seraphine "$W/face" "face=$P/closeup/face_paint.png@3@Head,neck_01@40" --radius 16 --size 2048 | tail -1
cp "$W/face/SB_Hero_seraphine_HD_albedo.jpg" "$H"
# 2b (art reviews rounds 1-3). TRELLIS painted the back, sides, sleeves and hood of her robe a cool brown-taupe
#     (~84,59,40) against the warm ivory front; box-limited repaints left staircase seams where a box edge crossed the
#     cloth. One pass over the whole robe instead, front and back: every cloth texel of the robe top, tunic, sleeves
#     (bind T-pose) and hood takes the ivory with only its fine fold shading kept (--detail: the old dark/light split goes), gold trim and skin kept by colour, the face
#     excluded, the mask edge feathered. The gown below is the procedural skirt (its own swatch) and is not touched.
"$PY" ../blenderforge/hair_tone.py -- heroes_hd/SB_Hero_seraphine_HD.glb "$H" "$H"   -0.26,0.26,0.70,1.16,-0.3,0.3 -0.26,0.26,1.27,1.98,-0.3,0.3 -0.64,-0.18,1.26,1.58,-0.3,0.3 0.18,0.64,1.26,1.58,-0.3,0.3   --not "-0.095,0.095,1.58,1.80,0.03,0.3" --skip-prefix sb_ --bones any --keep-gold 1 --detail 12 --feather 3   --dull 1.01 --vlo 0.0 --vhi 1.01 --colour 226,216,196 --lo 0.72 --hi 1.12 2>&1 | grep hair_tone
#     The sash, gold at the front and brown at the back: the whole band, all round, one gold at its own lightness.
"$PY" ../blenderforge/hair_tone.py -- heroes_hd/SB_Hero_seraphine_HD.glb "$H" "$H" -0.26,0.26,1.16,1.27,-0.3,0.3   --bones any --detail 12 --feather 2 --dull 1.01 --vlo 0.0 --vhi 1.01 --colour 196,150,64 --lo 0.75 --hi 1.15 2>&1 | grep hair_tone
#     The hood lining round her face: the detail pass above kept TRELLIS's speckle there (round 4: mottled grey blocks),
#     so the lining in front (outside the face, including the hood's inside above the temples) is smoothed to the cream
#     with only very broad shading (--detail 90, lightness 0.95-1.04).
"$PY" ../blenderforge/hair_tone.py -- heroes_hd/SB_Hero_seraphine_HD.glb "$H" "$H" -0.27,0.27,1.24,1.95,-0.2,0.3   --not "-0.078,0.078,1.60,1.79,0.03,0.3" --skip-prefix sb_ --bones any --keep-gold 1 --detail 90 --feather 4   --dull 1.01 --vlo 0.0 --vhi 1.01 --colour 232,222,202 --lo 0.975 --hi 1.025 2>&1 | grep hair_tone
#     The neck slot under the chin, between the hood edges, was a stepped dark-brown triangle (and a dithered skin fill
#     after it): her portrait has a high gold collar there, so the slot's faces (picked in the front close-up) take the
#     collar gold with broad shading only.
node pick_paint.mjs seraphine "$H" "$H" --colour 200,152,62 --own-median --lo 0.9 --hi 1.06 "v=0,0,0,1.69,0.02,0.13@512,925,50@470,970,35@555,970,35"
# 3
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs seraphine --force 2>&1 | tail -1
echo "shipped heroes_hd/SB_Hero_seraphine_HD.glb"
