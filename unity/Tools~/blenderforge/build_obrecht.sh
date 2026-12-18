#!/usr/bin/env bash
# Obrecht, the furnace golem, from his portrait card (2026-12-11). Free to rerun: the paid picture and model are in artgen/sources/obrecht.
#   bash build_obrecht.sh ../artgen/sources/obrecht [WORK_DIR]
# body (his limbs are solid stones: stone_joints.py) -> even stone colour -> chimney on his back and poker in his fist (obr_parts.py) -> glow map
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"; SPY="${SB_PY:-python3}"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"; H=SB_Hero_obrecht_HD
( cd "$M" && node p0_part.mjs "$P/obr_body.glb" "$W/p0/body.glb" --hero obrecht --tex 2048 | grep '^P0' )
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/body.glb" obrecht "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero obrecht --clean "$W/prep/obrecht_clean.blend" --out "$W/rig" | grep -E '^\[(i3d|stones)\]'
rm -f "$W/rig/${H}_glow.png"
"$SPY" "$HERE/obr_tone.py" "$W/rig/$H.glb" "$W/rig/${H}_albedo.jpg" stone
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/$H.glb" "$W/acc" obrecht "$P/obr_chimney.glb:back" "$P/obr_poker.glb:hand_r" \
  --size obr_chimney=0.92 --side obr_chimney=-0.20 --lift obr_chimney=0.50 --fwd obr_chimney=-0.25 --pitch obr_chimney=-12 --tris obr_chimney=1500 \
  --size obr_poker=1.62 --grip obr_poker=0.15 --side obr_poker=0.06 --tris obr_poker=1000 | grep '^\[acc\]'
cp "$W/acc/$H.glb" "$W/acc/${H}_albedo.jpg" "$W/final/"; cd "$M"
"$SPY" "$HERE/obr_tone.py" "$W/final/$H.glb" "$W/final/${H}_albedo.jpg" glow "$W/final/${H}_glow.png"
# the gutter between UV islands was near-black and bled into the shoulder stones as black shards (real build 48842626843):
# pad it from the islands, then lift the dark crevice paint left on the outside of the shoulder stones
"$SPY" "$HERE/uv_pad.py" "$W/final/$H.glb" "$W/final/${H}_albedo.jpg"
node tex_fix.mjs "$W/final/$H.glb" "$W/final/${H}_albedo.jpg" "$W/final/${H}_albedo.jpg" "$HERE/../artgen/sources/obrecht/obr_tex_fix.json" | grep '^tex_fix'
"$SPY" -c "from PIL import Image; import sys; p=sys.argv[1]; Image.open(p).convert('RGB').save(p, quality=82, optimize=True)" "$W/final/${H}_albedo.jpg"
node compress-hd.mjs "$W/final" | tail -1
node solid_check.mjs "$W/final/$H.glb" | cut -c1-80
node tear_check.mjs "$W/final/$H.glb" | grep TEAR || true
echo "built $W/final/$H.glb"
# After bake-maps.mjs obrecht: the bind-pose AO paints each stone's sunk-in surfaces black, which show once he moves as black
# shoulder slabs, open shin rings and open cuffs (real build 48857772484):
#   python ao_floor.py ../models/heroes_hd/SB_Hero_obrecht_HD_ao.jpg 150
# Shoulders and arms (L330, L331), after the steps above on the shipped GLB; each patches in place, run from ../models:
#   python black_fill.py --fix obrecht                                          (black-only triangles 112 -> 0)
#   python black_fill.py --dark 40 --regions "shoulder,upper arm,forearm" --fix obrecht   (dark arm bands the portrait lacks)
#   python ../blenderforge/hull_fill.py heroes_hd/SB_Hero_obrecht_HD.glb heroes_hd/SB_Hero_obrecht_HD.glb 1.0 0.005 clavicle_l,clavicle_r,upperarm_l,upperarm_r
#   python ../blenderforge/hull_fill.py heroes_hd/SB_Hero_obrecht_HD.glb heroes_hd/SB_Hero_obrecht_HD.glb 1.0 0.0 clavicle_l,clavicle_r,upperarm_l,upperarm_r
#   python ../blenderforge/arm_plates.py heroes_hd/SB_Hero_obrecht_HD_albedo.jpg heroes_hd/SB_Hero_obrecht_HD_albedo.jpg 0.22 0.004 3 ALBEDO_BEFORE_BAND_FILL.jpg
#   python normal_fix.py --fix obrecht && python compress-textures.py heroes_hd
# Pass 2 (real build 48929082354: the plates ran onto the shoulder cap as a pale straight-edged slab; L331). The pass-1 arm
# plates stay; only the cap gets its pre-plate paint back (six offline rounds of re-plating the arms never passed review):
#   keep the shipped pass-1 albedo (50890aae) as PASS1.jpg; from the band-filled albedo (ALBEDO_BEFORE_PLATES.jpg) run
#   python black_fill.py --dark 55 --regions shoulder --fix obrecht   (on a copy: CAP.jpg)
#   python ../blenderforge/cap_restore.py obrecht PASS1.jpg CAP.jpg heroes_hd/SB_Hero_obrecht_HD_albedo.jpg --region shoulder --fade "upper arm" --feather 0.04
#   python ../blenderforge/ao_floor.py heroes_hd/SB_Hero_obrecht_HD_ao.jpg 150 --hero obrecht --regions "shoulder,upper arm" --region-floor 205
# Pass 3 (real build 49147488201, L333): the Interact wedge was UV chips at different tones; the Ult_Whirlwind flecks pale specks
# in dark bands. On the pass-2 albedo:
#   python ../blenderforge/tone_even.py obrecht ALB ALB --regions "upper arm" --near "upper arm:shoulder" --within 0.12
#   then fill specks on shoulder/upper-arm/torso faces: texels > 21 px median luma + 45 where that median < 90, saturation < 45,
#   no glow within 5 px, blobs <= 60 texels; dilate 1, fill from a normalised Gaussian (sigma 3) of the texels outside
#   python compress-textures.py heroes_hd; check with dump_relight.py and tour_render.py (every clip at tour size) on the last build
# Pass 4 (L333, L336): the chips survived pass 3 (real build 49147488201, Interact back 2-3), so the left upper arm and the
# back of that shoulder stop using them: one cylinder unwrap round the arm bone in a new 256 px atlas column, painted with
# fresh stone plates (periodic Voronoi; colours and spread measured from his forearm); pale old faces touching the set
# join it. All maps widen 1536 -> 1792; geometry and weights unchanged.
#   python ../blenderforge/obrecht_arm.py heroes_hd/SB_Hero_obrecht_HD.glb OUT && cp OUT/* heroes_hd/ && python compress-textures.py heroes_hd
# Pass 5 (L371; real build 49199841973 back Interact 2-3: a flat grey block was left where the arm meets the shoulder blade,
# old-atlas chips of the cap, joint and shoulder-blade faces): those faces get their own stone too, in a second column
# (maps 1792 -> 2304), with a conformal (LSCM, Blender) unwrap - a planar one stretched the faces wrapping over the shoulder.
# The column also takes every non-front old-atlas face of his spine, clavicles and upper arms above the belt (real builds
# 50226316072 and 50235254504: jagged pale chips, a ragged dark line down the spine groove, a ragged edge under the chimney):
#   rm heroes_hd/SB_Hero_obrecht_HD_{albedo,normal}.jpg after copying OUT/* (compress-textures keeps a marked JPEG over a new PNG)
#   python ../blenderforge/obrecht_joint.py heroes_hd/SB_Hero_obrecht_HD.glb OUT && cp OUT/* heroes_hd/ && python compress-textures.py heroes_hd
# Pass 6 (L371; real build 50241312390: every pass moved the boundary with the old paint and the boundary showed again;
# the chimney's bottom course was cut by his back in a wavy line visible at battle size): one whole-body re-texture from
# his card - a new unwrap of the whole model, the stone painted from 3D rest position (Voronoi plates, so no seam can
# show), glowing seams where the old glow map had them, the face keeping its old light and shade, chimney and poker
# resampled - plus a rounded stone mound round the chimney base (foot on his back, a bead where the course hangs clear of
# it; real build 50362412242: a flat-bottomed collar and rubble read as a plate and spikes). Supersedes passes 4 and 5.
#   python ../blenderforge/obrecht_stone.py heroes_hd/SB_Hero_obrecht_HD.glb OUT
#   rm heroes_hd/SB_Hero_obrecht_HD_{albedo,normal}.jpg heroes_hd/SB_Hero_obrecht_HD_{glow,mat}.png heroes_hd/SB_Hero_obrecht_HD_ao.jpg && cp OUT/* heroes_hd/
#   node bake-maps.mjs obrecht --normal derive --force
#   python ../blenderforge/ao_floor.py heroes_hd/SB_Hero_obrecht_HD_ao.jpg 150 --hero obrecht --regions "shoulder,upper arm" --region-floor 205
#   python ../blenderforge/ao_floor.py heroes_hd/SB_Hero_obrecht_HD_ao.jpg 150 --hero obrecht --regions "torso,hips" --region-floor 180   # dark waist smudges, run 50338004735
#   python compress-textures.py heroes_hd; node tear_check.mjs heroes_hd/SB_Hero_obrecht_HD.glb   (holes 0, float 0)
