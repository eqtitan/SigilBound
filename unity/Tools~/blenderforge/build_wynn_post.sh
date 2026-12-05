#!/usr/bin/env bash
# Wynn Brightfeather, the steps after build_wynn.sh (regen worker A, 2026-12-05): ship the built hero into heroes_hd and
# run every texture pass the reviews asked for, in order, from committed sources only.
#   bash build_wynn_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_wynn.sh wrote; result goes to heroes_hd)
# Steps:
#   1. lift_dark + compress-textures on the built albedo, copy GLB + albedo into heroes_hd, bake-maps, face-rig
#   2. face detail pass: the committed Gemini close-up (closeup/face_paint.png) projected onto his own UVs
#   3. tunic slit grey strips and pale hair-crown flecks: seeded repaints (texels found by triangle-id renders)
#   4. hair tone: the tan/olive generator streaks on the back and sides of his hair pulled to the hair's brown
#      (round-4 art review: a pale band across his right temple from battle-right)
#   4b. the slit strips the seeded repaint misses: greyish texels in a band round each slit take the tunic gold
#   4c. hair flaps at the temples and under the ear painted as hair, faces picked from the close-up views
#   5. compress-textures, bake-maps --force
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-$(command -v py || command -v python)}"
cd "$M"
H=heroes_hd/SB_Hero_wynn_HD_albedo.jpg
# 1 (on a copy: WORK_DIR/final stays as build_wynn.sh left it, so this script can run again)
rm -rf "$W/ship"; mkdir -p "$W/ship"; cp "$W/final/SB_Hero_wynn_HD.glb" "$W/final/SB_Hero_wynn_HD_albedo.jpg" "$W/ship/"
A="$W/ship/SB_Hero_wynn_HD_albedo.jpg"
"$PY" ../blenderforge/lift_dark.py "$A" 2>&1 | tail -1
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f heroes_hd/SB_Hero_wynn_HD*
cp "$W/ship/SB_Hero_wynn_HD.glb" "$A" heroes_hd/
node bake-maps.mjs wynn 2>&1 | tail -1
node face-rig.mjs wynn 2>&1 | tail -1
# 2
mkdir -p "$W/face"
node project_paint.mjs render wynn "$W/face" face=0,0,0,1.70,0.02,0.14 | tail -1
node project_paint.mjs bake wynn "$W/face" "face=$P/closeup/face_paint.png@3@Head,neck_01@40" --radius 16 --size 2048 | tail -1
cp "$W/face/SB_Hero_wynn_HD_albedo.jpg" "$H"
# 3
"$SYS_PY" seed_repaint.py "$H" 0.483,0.476 0.475,0.448 0.474,0.438 0.477,0.430 0.542,0.219
"$SYS_PY" seed_repaint.py "$H" 0.198,0.025 0.195,0.028 0.428,0.034 0.431,0.033 0.246,0.991 0.248,0.987 \
  0.539,0.325 0.540,0.319 0.545,0.323 0.542,0.318 0.543,0.321 0.532,0.306 --sat 0.24 --hi 0.62
# 4 (boxes in glTF space: the crown above the brow line, and the back and sides behind the ears)
"$PY" ../blenderforge/hair_tone.py -- heroes_hd/SB_Hero_wynn_HD.glb "$H" "$H" \
  -0.2,0.2,1.79,1.97,-0.25,0.2 -0.2,0.2,1.61,1.97,-0.25,-0.01 2>&1 | grep hair_tone
# 4b. what the seeded repaint leaves of the slit strips (round-4 review: grey on both sides): greyish mid-tone texels of
#     the faces in a band round each slit take the tunic gold (dark trousers through the slit stay: --vlo)
"$PY" ../blenderforge/hair_tone.py -- heroes_hd/SB_Hero_wynn_HD.glb "$H" "$H" \
  0.12,0.34,0.6,0.97,-0.07,0.07 -0.34,-0.12,0.6,0.97,-0.07,0.07 --bones any --dull 0.33 --vlo 0.22 --vhi 0.95 \
  --colour 108,82,35 --lo 0.8 --hi 1.05 2>&1 | grep hair_tone
# 4c. stray flaps of mesh in the hair (rounds 4-5: a skin-coloured flap at his right temple, pale shards under his right
#     ear, a near-black flap at his left temple). A box repaint caught his forehead, so the faces are picked from the
#     close-up views at the reviewer's pixels (pick_paint.mjs) and painted as locks of hair.
node pick_paint.mjs wynn "$H" "$H" --colour 95,65,42 --only skin   "v=-40,0,0,1.70,0.02,0.14@385,255,22@400,225,14@160,560,40@190,620,30" "v=0,0,0,1.70,0.02,0.14@256,268,18"
node pick_paint.mjs wynn "$H" "$H" --colour 95,65,42 --only dark --lo 0.8 "v=40,0,0,1.70,0.02,0.14@250,240,26"
node pick_paint.mjs wynn "$H" "$H" --colour 80,52,34 --only pale --lo 0.8 --hi 1.1 "v=-40,0,0,1.70,0.02,0.14@140,590,55@95,530,30"
# 5
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs wynn --force 2>&1 | tail -1
echo "shipped heroes_hd/SB_Hero_wynn_HD.glb"
