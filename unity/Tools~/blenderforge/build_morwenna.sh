#!/usr/bin/env bash
# Morwenna Abyss-Crowned from her portrait card (2026-12-11). Free to rerun: every paid picture and model is in artgen/sources/morwenna.
#   bash build_morwenna.sh ../artgen/sources/morwenna [WORK_DIR]
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"; SPY="${SB_PY:-python3}"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/paint" "$W/final"; H=SB_Hero_morwenna_HD
( cd "$M" && node p0_part.mjs "$P/morw_body_hq.glb" "$W/p0/body.glb" --hero morwenna --tex 2048 | grep '^P0' )
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/body.glb" morwenna "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/morw_shape.py" -- "$W/prep/morwenna_clean.blend" | grep '^\[morw\]'
"$PY" "$HERE/i3d_rig.py" -- --hero morwenna --clean "$W/prep/morwenna_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
# crown of thorns (floats over her head), star orb (floats at her left fingertips), feather skirt: all built in code (morw_parts.py)
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/$H.glb" "$W/acc" morwenna "$P/morw_crown.glb:head_top" "$P/morw_orb.glb:hand_l" \
  --size morw_crown=0.46 --lift morw_crown=0.05 --pitch morw_crown=12 --fwd morw_crown=0.02 --tris morw_crown=2800 \
  --size morw_orb=0.15 --grip morw_orb=0.5 --lift morw_orb=-0.07 --side morw_orb=0.13 --tris morw_orb=700 \
  --skirt "$P/morw_skirt_swatch.png" --skirt-top 1.18 --skirt-hem 0.14 --skirt-gap 0 --skirt-tuck 0.014 --skirt-k 8 --skirt-j 3 \
  --skirt-enclose 1.14 --skirt-flare 2.7 --skirt-clear 0.15 --skirt-points 10,0.10 | grep '^\[acc\]'
A="$W/final/${H}_albedo.jpg"; cd "$M"
"$SPY" "$HERE/morw_tone.py" "$W/acc/${H}_albedo.jpg" dark
node project_paint.mjs render morwenna "$W/paint" face=0,0,0,1.70,0.02,0.135 sidel=60,0,0.02,1.70,0.02,0.13 --glb "$W/acc/$H.glb" --albedo "$W/acc/${H}_albedo.jpg" | tail -1
node project_paint.mjs bake morwenna "$W/paint" "face=$P/closeup/face_bake.png@3@Head,neck_01@80" "sidel=$P/closeup/side_bake.png@3@Head,neck_01@80" --radius 16 --size 2048 --glb "$W/acc/$H.glb" --albedo "$W/acc/${H}_albedo.jpg" | tail -1 | cut -c1-60
cp "$W/acc/$H.glb" "$W/final/"; cp "$W/paint/${H}_albedo.jpg" "$A"
"$SPY" "$HERE/morw_tone.py" "$A" dark; "$SPY" "$HERE/morw_tone.py" "$A" skin
node tex_fix.mjs "$W/final/$H.glb" "$A" "$A" "$P/morw_tex_fix.json" | tail -1
"$PY" "$HERE/morw_hair.py" -- "$W/final/$H.glb" "$A" | grep "^\[morw\]"
"$SPY" "$HERE/morw_tone.py" "$A" glow "$W/final/${H}_glow.png"
node compress-hd.mjs "$W/final" | tail -1
# the crown gets its own bone, so it can tip flat on the floor when she falls (Core/Rig/FallPose.cs has the numbers this prints)
"$PY" "$HERE/own_bone.py" -- "$W/final/$H.glb" Head crown | grep "^\[own_bone\]"
# the right shoulder feathers come down over the arm top: no open V there when her arm drops (morw_notch.py, L330)
"$SPY" "$HERE/morw_notch.py" "$W/final/$H.glb" "$W/final/$H.glb" "$A"
# ...and the V-shaped dip in the pale band's top rim under them is closed by a small pale fan (morw_vfill.py; real build
# 49176665108 still showed the dip as a near-black window with the arm hanging; rim saved from that build's dump)
"$SPY" "$HERE/morw_vfill.py" "$W/final/$H.glb" "$W/final/$H.glb" "$HERE/../models/physics/morwenna_vfill_rim.json"
node solid_check.mjs "$W/final/$H.glb" | cut -c1-80
node tear_check.mjs "$W/final/$H.glb" | grep TEAR || true
echo "built $W/final/$H.glb"
# The shipped model then has in-place patches on top of this build, in this order (each "script SRC_HD.glb DST_HD.glb ...",
# see each file's header): morw_unfold.py, morw_dropvfill.py, morw_pocket.py twice, then morw_flatnormal.py on the normal map and morw_hairtone.py on the albedo
# (flat normal on the upper-arm skin and face; hair toned to the card; real build 50342553263), then morw_skinpatch.py on the
# model and all its maps (upper-arm skin drawn from one plain skin patch; real build 50434593712), morw_armsmooth.py on the
# model (upper-arm hollow and fin smoothed, round-arm normals; real build 50517912215), then violet eyes as on her card: the
# stored paint closeup/eyes_paint.png (paint_irises.py --iris 158,84,224 --pupil 0.36 --irisr 1.3 --sclera 178,158,176
# --lash 22,8,26 --eye 198,528,142,46 --eye 810,535,142,46 on "node project_paint.mjs render morwenna DIR eyes=0,0,0,1.742,0.03,0.06")
# baked with "project_paint.mjs bake morwenna DIR eyes=PAINT@3@Head@60 --radius 16 --size 2048", then morw_eyeglow.py
# (albedo before the eye bake, albedo after, the glow PNG, gain 0.3: a soft violet tint; at 1.0, run 50572878310 drew
# pale lamps over the whole eye; the irises glow like her card's; real build 50568930996
# showed them dark under the brow without it), and compress-textures.py.
