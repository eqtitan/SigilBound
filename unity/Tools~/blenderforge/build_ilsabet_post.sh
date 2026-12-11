#!/usr/bin/env bash
# Ilsabet Cometheart, the steps after build_ilsabet.sh (regen worker A, 2026-12-11): ship her into heroes_hd, from committed sources only.
#   bash build_ilsabet_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_ilsabet.sh wrote)
#   1. compress-textures on a copy, GLB + albedo + glow into heroes_hd, bake-maps, face-rig (landmarks in models/face_rig.json)
#   2. the painted face (closeup/face_paint_1.png, lined up by artgen/paint_warp.py into face_paint.png) baked onto her own UVs, view
#      radius 60: TRELLIS left dark smudges for eyes, so the broad shapes come from the paint too
#   3. compress-textures, bake-maps --force
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
cd "$M"; N=SB_Hero_ilsabet_HD
# 1
rm -rf "$W/ship"; mkdir -p "$W/ship" "$W/face"; cp "$W/final/$N.glb" "$W/final/${N}_albedo.jpg" "$W/final/${N}_glow.png" "$W/ship/"
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f heroes_hd/${N}*; cp "$W/ship/$N"* heroes_hd/
node bake-maps.mjs ilsabet 2>&1 | tail -1
node face-rig.mjs ilsabet 2>&1 | tail -1
# 2
node project_paint.mjs render ilsabet "$W/face" face=0,0,0,1.69,0.02,0.15 | tail -1
node project_paint.mjs bake ilsabet "$W/face" "face=$P/closeup/face_paint.png@3@Head,neck_01@60" --radius 16 --size 2048 | tail -1
cp "$W/face/${N}_albedo.jpg" heroes_hd/
# 2b. hair strands, steel depth, gauntlet fingers, sabaton plates (detail_ilsabet.py), on a copy kept at full quality
"$PY" ../blenderforge/detail_ilsabet.py -- heroes_hd/$N.glb heroes_hd/${N}_albedo.jpg "$W/face/detail.jpg" 2>&1 | grep '^\[detail\]'
cp "$W/face/detail.jpg" heroes_hd/${N}_albedo.jpg
# 3
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs ilsabet --normal derive --force 2>&1 | tail -1
echo "shipped heroes_hd/$N.glb"
