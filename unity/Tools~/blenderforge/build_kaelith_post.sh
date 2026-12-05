#!/usr/bin/env bash
# Kaelith, Eclipse Oracle, the steps after build_kaelith.sh (regen worker A, 2026-12-05): ship the built hero into
# heroes_hd and run the texture passes, from committed sources only.
#   bash build_kaelith_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_kaelith.sh wrote)
# Steps:
#   1. lift_dark + compress-textures on a copy of the built albedo, copy GLB + albedo into heroes_hd, bake-maps, face-rig
#      (landmarks in Tools~/models/face_rig.json, read off face-rig.mjs's 5 cm grid sheet)
#   2. face detail pass (when SOURCES_DIR/closeup/face_paint.png exists): the committed close-up projected onto her own
#      UVs, view radius 40, run before any other recolour (after one, the registration blurs the face: Seraphine r4)
#   3. compress-textures, bake-maps --force
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
cd "$M"
H=heroes_hd/SB_Hero_kaelith_HD_albedo.jpg
# 1 (on a copy: WORK_DIR/final stays as build_kaelith.sh left it, so this script can run again)
rm -rf "$W/ship"; mkdir -p "$W/ship"; cp "$W/final/SB_Hero_kaelith_HD.glb" "$W/final/SB_Hero_kaelith_HD_albedo.jpg" "$W/ship/"
"$PY" ../blenderforge/lift_dark.py "$W/ship/SB_Hero_kaelith_HD_albedo.jpg" 2>&1 | tail -1
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f heroes_hd/SB_Hero_kaelith_HD*
cp "$W/ship/SB_Hero_kaelith_HD.glb" "$W/ship/SB_Hero_kaelith_HD_albedo.jpg" heroes_hd/
node bake-maps.mjs kaelith 2>&1 | tail -1
node face-rig.mjs kaelith 2>&1 | tail -1
# 2
if [ -f "$P/closeup/face_paint.png" ]; then
  mkdir -p "$W/face"
  node project_paint.mjs render kaelith "$W/face" face=0,0,0,1.69,0.02,0.13 | tail -1
  node project_paint.mjs bake kaelith "$W/face" "face=$P/closeup/face_paint.png@3@Head,neck_01@40" --radius 16 --size 2048 | tail -1
  cp "$W/face/SB_Hero_kaelith_HD_albedo.jpg" "$H"
fi
# 3
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs kaelith --force 2>&1 | tail -1
echo "shipped heroes_hd/SB_Hero_kaelith_HD.glb"
