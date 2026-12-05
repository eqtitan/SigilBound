#!/usr/bin/env bash
# Juno, REGENERATED from her portrait card through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05): her shipped kit model had a white veil and orange hair that her card does not show.
#   bash build_juno.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/juno
# Steps: p0_part fast path (generator mesh, weld + decimate, turned -90 to face forward) -> i3d_face_project (face
# repainted from the generation image) -> i3d_prep -> i3d_rig (BATCH["juno"]) -> accessory_attach --skirt (the long
# robe skirt: a built two-layer ring, open 50 degrees at the front as on her card, on 8 x 3 skirt chains sb_0..7; the
# swatch juno_skirt_swatch.png is made from her concept's own cloth colour, no paid call) -> compress-hd -> solid and
# tear measures. The result is in WORK_DIR/final; heroes_hd, compress-textures, bake-maps, face-rig, colliders, the
# spring entry (Core/Kit/SpringRigs.cs juno:skirt) and the tear line follow after the reviewer's PASS.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/final"
( cd "$M" && node p0_part.mjs "$P/juno_body.glb" "$W/p0/juno_body.glb" --hero juno --tex 2048 --yaw -90 | grep '^P0' )
"$PY" "$HERE/i3d_face_project.py" "$W/p0/juno_body.glb" "$P/juno_body_cut.png" "$W/p0/juno_body_face.glb" \
  --zmin 0.855 --zmax 0.97 --xmax 0.055 --facing 0.0 --full 0.3 --soften 5   # round 2: up to the hairline and onto oblique faces, relaxed first (round 1 left a dark streak on the forehead) | grep '^\[face\]' | cut -c1-80
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/juno_body_face.glb" juno "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero juno --clean "$W/prep/juno_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_juno_HD.glb" "$W/final" juno \
  --skirt "$P/juno_skirt_swatch.png" --skirt-top 1.08 --skirt-hem 0.20 --skirt-gap 50 --skirt-tuck 0.014 \
  --skirt-k 8 --skirt-j 3 --skirt-flare 1.5 | grep '^\[acc\]'
cp "$W/rig/SB_Hero_juno_HD_glow.png" "$W/final/" 2>/dev/null || true
cd "$M"
# generator marks her card does not have: a grey emblem on the upper back, grey-white flecks in the hair (round 1 review)
node tex_fix.mjs "$W/final/SB_Hero_juno_HD.glb" "$W/final/SB_Hero_juno_HD_albedo.jpg" "$W/final/SB_Hero_juno_HD_albedo.jpg" "$P/juno_tex_fix.json"
node compress-hd.mjs "$W/final" | tail -1
node solid_check.mjs "$W/final/SB_Hero_juno_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_juno_HD.glb" | grep TEAR || true
echo "built $W/final/SB_Hero_juno_HD.glb"
