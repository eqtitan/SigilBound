#!/usr/bin/env bash
# Seraphine of the Seventh Bell, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05, regen worker A). Template: build_azura.sh.
#   bash build_seraphine.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/seraphine
# Why regenerated: the shipped model's gown was a rigid cone fused into the body, open down the centre back, with a gap at
# the waist when she arched and dark smudges on the white dress (real build 47514402612, action-sets reviewers on
# 47546367580). Owner rule: every gown gets the physics standard, so the gown is its own part on cloth chains.
# Steps:
#   1. p0_part fast path on the body (hooded robe top, sash, short tunic, leggings and boots, generated with the gown off,
#      symmetric A-pose, open hands) and on the bell staff
#   2. the bell halo is modelled (halo_seraphine.py: TRELLIS breaks a thin ring of bells into beads)
#   3. i3d_prep -> i3d_rig (BATCH["seraphine"]: P0-body recipe, hood part-way on the head, tunic on the pelvis)
#   4. accessory_attach: the staff in the right hand, the halo on head_top, and the gown from her cloth swatch: a FULL
#      ring (no gap: a split skirt opens round the legs), its top inside the gold sash band (y 1.16-1.27; round 1 sat at 1.12, below it, showing a ragged rim) and tucked
#      into it (no ring gap or shelf at the waist), to the floor, on 8 x 4 Skirt chains (Core/Kit/SpringRigs.cs seraphine:skirt)
#   5. piece_tilt: the halo down and back behind the head, kept on Head
#   6. compress-hd, solid_check, tear_check. Result in WORK_DIR/final; build_seraphine_post.sh ships it.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"
( cd "$M" && node p0_part.mjs "$P/seraphine_body.glb" "$W/p0/seraphine_body.glb" --hero seraphine --tris 19000 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/seraphine_staff.glb" "$W/p0/seraphine_staff.glb" --hero seraphine --tris 3200 --tex 512 | grep '^P0' )
"$PY" "$HERE/halo_seraphine.py" -- "$W/p0/seraphine_halo.glb" | grep '^\[halo\]'
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/seraphine_body.glb" seraphine "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero seraphine --clean "$W/prep/seraphine_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_seraphine_HD.glb" "$W/acc" seraphine \
  "$W/p0/seraphine_staff.glb:hand_r" "$W/p0/seraphine_halo.glb:head_top" \
  --size seraphine_staff=0.85 --grip seraphine_staff=0.3 --tris seraphine_staff=3200 --size seraphine_halo=0.40 --tris seraphine_halo=6000 \
  --skirt "$P/seraphine_skirt_swatch.png" --skirt-top 1.19 --skirt-hem 0.06 --skirt-gap 0 --skirt-tuck 0.008 \
  --skirt-tint 222,212,190 --skirt-trim 205,160,60 --skirt-k 8 --skirt-j 4 | grep '^\[acc\]'
cd "$M"
cp "$W/acc/SB_Hero_seraphine_HD_albedo.jpg" "$W/final/"
node piece_tilt.mjs "$W/acc/SB_Hero_seraphine_HD.glb" "$W/final/SB_Hero_seraphine_HD.glb" Head 0 0 -0.19 -0.14 | tail -1   # 5 cm higher than round 1: its lowest bells sat beside her jaw inside the hood opening
node compress-hd.mjs "$W/final" | tail -1
# the hand closes round what it holds with the hero's own fingers (hero-solids' fist_wrap.mjs)
node fist_wrap.mjs "$W/final/SB_Hero_seraphine_HD.glb" "$W/final/SB_Hero_seraphine_HD.glb" --knuckle 0.055 --shaft 0.017 --half 0.007 --stretch 1.2 --thumb-from 0.07 --thumb-below -0.02 --thumb-in 0.02 --thumb-drop 0.02 --gather 0.4 --seat 0.01 --level 1 | tail -1
node fist_wrap.mjs "$W/final/SB_Hero_seraphine_HD.glb" --check | tail -1
node solid_check.mjs "$W/final/SB_Hero_seraphine_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_seraphine_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_seraphine_HD.glb"
