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
# 2b. the robe in one pass (robe_tone.py, 2026-12-11): cream cloth and gold trim told apart by hue, bracers, sash and placket gold
#     all round. It replaces three box-by-box hair_tone passes that left ragged white blotches and ate her gold trims.
"$PY" ../blenderforge/robe_tone.py -- heroes_hd/SB_Hero_seraphine_HD.glb "$H" "$H" --hue 28,34 --sat 0.40,0.52 \
  --face "-0.095,0.095,1.56,1.82,0.06,0.3" --clothbox "-0.3,0.3,1.27,1.75,-0.3,-0.02;0.065,0.2,1.50,1.68,-0.02,0.2;-0.2,-0.065,1.50,1.68,-0.02,0.2" \
  --skin 208,160,134 --bands "cloth:0,0.11,1.25,1.43,0.05,0.4;gold:0,0.047,1.25,1.43,0.05,0.4,0,0.055;gold:0.084,0.089,1.25,1.43,0.05,0.4,0.068,0.073;gold:0,0.3,1.168,1.262,-0.3,0.4;cloth:0,0.3,0.60,1.168,-0.3,0.4;gold:0.385,0.622,1.1,1.6,-0.3,0.3;skin:0.622,1.0,1.1,1.6,-0.3,0.3" 2>&1 | grep '^\[robe\]'
#     The neck slot under the chin, between the hood edges, was a stepped dark-brown triangle (and a dithered skin fill
#     after it): her portrait has a high gold collar there, so the slot's faces (picked in the front close-up) take the
#     collar gold with broad shading only.
node pick_paint.mjs seraphine "$H" "$H" --colour 200,152,62 --own-median --lo 0.9 --hi 1.06 "v=0,0,0,1.69,0.02,0.13@512,925,50@470,970,35@555,970,35"
# 2c. the underside of her jaw and her cheeks' edges were dark red with a jagged edge (seen when she lies on her back, real build
#     48789694128): skin there takes the face's own tone
"$PY" ../blenderforge/spot_tone.py -- heroes_hd/SB_Hero_seraphine_HD.glb "$H" "$H" "-0.1,0.1,1.56,1.655,-0.02,0.3:red:182,132,104:0.45" \
  "0.035,0.11,1.63,1.75,-0.02,0.3:red:188,138,110:0.45" "-0.11,-0.035,1.63,1.75,-0.02,0.3:red:188,138,110:0.45" 2>&1 | grep '^\[spot\]'
# 3
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs seraphine --force 2>&1 | tail -1
echo "shipped heroes_hd/SB_Hero_seraphine_HD.glb"
