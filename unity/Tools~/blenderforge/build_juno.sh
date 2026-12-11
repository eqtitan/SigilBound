#!/usr/bin/env bash
# Juno, REGENERATED from her portrait card through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05): her shipped kit model had a white veil and orange hair that her card does not show.
#   bash build_juno.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/juno
# Steps: p0_part fast path (generator mesh, weld + decimate, turned -90 to face forward) -> i3d_prep -> i3d_rig (BATCH["juno"]) -> accessory_attach --skirt (the long
# robe skirt: a built two-layer ring, open 80 degrees at the front with a gold edge, as on her card (at 50 her left leg cut through the panel in the idle), on 8 x 3 skirt chains sb_0..7; the
# swatch juno_skirt_swatch.png is made from her concept's own cloth colour, no paid call) -> tex_fix (hair flecks) ->
# project_paint (the face from two painted close-ups, front and her left) -> compress-hd -> solid and
# tear measures. The result is in WORK_DIR/final; heroes_hd, compress-textures, bake-maps, face-rig, colliders, the
# spring entry (Core/Kit/SpringRigs.cs juno:skirt) and the tear line follow after the reviewer's PASS.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/final"
( cd "$M" && node p0_part.mjs "$P/juno_body.glb" "$W/p0/juno_body.glb" --hero juno --tex 2048 --yaw -90 | grep '^P0' )
cp "$W/p0/juno_body.glb" "$W/p0/juno_body_face.glb"   # body v2: the face is painted later by project_paint (i3d_face_project left a hard edge at her hairline)
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/juno_body_face.glb" juno "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero juno --clean "$W/prep/juno_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_juno_HD.glb" "$W/final" juno \
  --skirt "$P/juno_skirt_swatch.png" --skirt-top 1.08 --skirt-hem 0.225 --skirt-edge 176,132,48 --skirt-gap 80 --skirt-tuck 0.014 \
  --skirt-k 8 --skirt-j 3 --skirt-flare 1.9 --skirt-enclose 0.9 --skirt-clear 0.14 | grep '^\[acc\]'
cd "$M"
# generator marks her card does not have, filled from the texels around them: the back emblem, hair flecks, the temple
# scratch and a line from eye to ear (round 1 and 2 reviews; one flat colour left a dark rectangle on her back in round 2)
node tex_fix.mjs "$W/final/SB_Hero_juno_HD.glb" "$W/final/SB_Hero_juno_HD_albedo.jpg" "$W/final/SB_Hero_juno_HD_albedo.jpg" "$P/juno_tex_fix.json"
# face detail pass (round 3, the method regen-a used on Azura): a front close-up of the head repainted by one image edit
# (closeup/face_paint.png from closeup/prompt_face.txt with artgen/gemini_edit.mjs, 0.04) and projected back onto her own UVs;
# round 4: a second close-up from her left (closeup/side_paint.png, prompt_side.txt) for the temple and jaw faces the front
# camera cannot see, and radius 80 so the broad skin colour comes from the paintings too (radius 40 kept the old mouth smear)
#   node project_paint.mjs render juno OUT face=0,0,0,1.70,0.02,0.135 --glb ... --albedo ...
mkdir -p "$W/paint"
node project_paint.mjs render juno "$W/paint" face=0,0,0,1.70,0.02,0.135 sidel=60,0,0.02,1.70,0.02,0.13 --glb "$W/final/SB_Hero_juno_HD.glb" --albedo "$W/final/SB_Hero_juno_HD_albedo.jpg" | tail -1
node project_paint.mjs bake juno "$W/paint" "face=$P/closeup/face_paint.png@3@Head,neck_01@80" "sidel=$P/closeup/side_paint.png@3@Head,neck_01@80" --radius 16 --size 2048   --glb "$W/final/SB_Hero_juno_HD.glb" --albedo "$W/final/SB_Hero_juno_HD_albedo.jpg" | tail -1 | cut -c1-60
cp "$W/paint/SB_Hero_juno_HD_albedo.jpg" "$W/final/"
# pale strips where her hair meets her temples, left by the paintings (first real build, 47580014465)
node tex_fix.mjs "$W/final/SB_Hero_juno_HD.glb" "$W/final/SB_Hero_juno_HD_albedo.jpg" "$W/final/SB_Hero_juno_HD_albedo.jpg" "$P/juno_tex_fix_after_paint.json" | tail -2
node compress-hd.mjs "$W/final" | tail -1
node solid_check.mjs "$W/final/SB_Hero_juno_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_juno_HD.glb" | grep TEAR || true
echo "built $W/final/SB_Hero_juno_HD.glb"
