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
# 2
mkdir -p "$W/face"
node project_paint.mjs render seraphine "$W/face" face=0,0,0,1.69,0.02,0.13 | tail -1
node project_paint.mjs bake seraphine "$W/face" "face=$P/closeup/face_paint.png@3@Head,neck_01@40" --radius 16 --size 2048 | tail -1
cp "$W/face/SB_Hero_seraphine_HD_albedo.jpg" "$H"
# 2b (round-1 art review). The back of her robe top and tunic, and the back of the hood, came out a brown-taupe
#     (~84,59,40) against the ivory front: the tunic all round, the back above the sash and the sleeves (bind T-pose)
#     take the ivory where darker than 62%.
"$PY" ../blenderforge/hair_tone.py -- heroes_hd/SB_Hero_seraphine_HD.glb "$H" "$H"   -0.24,0.24,0.78,1.16,-0.3,0.3 -0.24,0.24,1.27,1.95,-0.3,-0.02 -0.62,-0.2,1.28,1.56,-0.3,0.3 0.2,0.62,1.28,1.56,-0.3,0.3 -0.24,-0.12,1.27,1.55,-0.3,0.3 0.12,0.24,1.27,1.55,-0.3,0.3 --bones any --dull 1.01 --vlo 0.0 --vhi 0.62   --colour 226,216,196 --lo 0.85 --hi 1.05 2>&1 | grep hair_tone
#     (texels darker than 62%: the taupe is saturated, so a dull-only pass left it patchy; gold trim and ivory are brighter)
#     The hood lining round her face was a muddy brown smear: the lining faces picked in the front close-up, beside and
#     below the face (clear of its outline), take the cream of the hood (every texel: a darker-only pass left it patchy).
node pick_paint.mjs seraphine "$H" "$H" --colour 232,222,202 --lo 0.8 --hi 1.05   "v=0,0,0,1.69,0.02,0.13@170,480,70@170,720,70@200,880,60@860,480,70@860,720,70@830,880,60"
# 3
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs seraphine --force 2>&1 | tail -1
echo "shipped heroes_hd/SB_Hero_seraphine_HD.glb"
