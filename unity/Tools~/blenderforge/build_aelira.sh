#!/usr/bin/env bash
# Aelira Tidecrowned, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-11,
# regen worker B). Template: build_aurex.sh.
#   bash build_aelira.sh SOURCES_DIR [WORK_DIR] [--install]      SOURCES_DIR = unity/Tools~/artgen/sources/aelira
# Parts: A-pose body from her card in bodice and leggings (TRELLIS --simplify 0.9 --steps 25), the coral crown (head_top), the
# conch horn (left hand, as on her card) and a closed two-layer gown skirt on 12 spring chains (--skirt, cloth from the card).
# The crown is a closed ring round the hairline; nothing stands on a hat stalk.
# Pythons: as build_aurex.sh (SB_BPY, SB_BPY_PATH, SB_PY).
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
bpy() {
  local s="$1"; shift
  case "$(basename "$PY")" in
    blender|blender.exe) PYTHONPATH="${SB_BPY_PATH:-${PYTHONPATH:-}}" "$PY" -b --factory-startup --python-use-system-env --python "$s" -- "$@" ;;
    *) "$PY" "$s" -- "$@" ;;
  esac
}
ipy() { if [ -n "${SB_PY:-}" ]; then "$SB_PY" "$@"; else py -3 "$@"; fi; }
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W"; rm -rf "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"   # start clean: Blender exits 0 when a script crashes, and the build went on with the last run's files
A=aelira
( cd "$M" && node p0_part.mjs "$P/${A}_body.glb" "$W/p0/${A}_body.glb" --hero $A --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/${A}_crown.glb" "$W/p0/${A}_crown.glb" --hero $A --tris 2200 --tex 512 | grep '^P0' )
( cd "$M" && node stretch_top.mjs "$W/p0/${A}_crown.glb" "$W/p0/${A}_crown.glb" --from 0.35 --by 1.35 --flare 1.4 )   # the card's prongs are tall
( cd "$M" && node p0_part.mjs "$P/${A}_conch.glb" "$W/p0/${A}_conch.glb" --hero $A --tris 1400 --tex 512 | grep '^P0' )
bpy "$HERE/subdivide_to.py" "$W/p0/${A}_body.glb" "$W/p0/${A}_body_sub.glb" --tris 16500 | grep '^\[subdiv\]'
bpy "$HERE/i3d_prep.py" "$W/p0/${A}_body_sub.glb" $A "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero $A --clean "$W/prep/${A}_clean.blend" --out "$W/rig" | grep -E '^\[(i3d|armpit|soften)\]'
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_${A}_HD.glb" "$W/acc" $A "$W/p0/${A}_crown.glb:head_top" "$W/p0/${A}_conch.glb:hand_l" \
  --size ${A}_crown=0.315 --lift ${A}_crown=-0.035 --fwd ${A}_crown=0.022 --tint ${A}_crown=222,96,66 --tint ${A}_conch=226,138,104 --tris ${A}_crown=2200 --size ${A}_conch=0.42 --flip ${A}_conch --grip ${A}_conch=0.30 --tris ${A}_conch=1400 \
  --skirt "$P/${A}_skirt_swatch.png" --skirt-top 1.13 --skirt-hem 0.34 --skirt-gap 0 --skirt-tuck 0.008 --skirt-seat 0.055 --skirt-clear 0.04 --skirt-flare 1.7 \
  --skirt-tint 18,104,108 --skirt-trim 214,96,66 --skirt-k 12 --skirt-j 4 | grep '^\[acc\]'
ipy "$HERE/ring_blend.py" "$W/acc/SB_Hero_${A}_HD.glb" "$W/acc/ring.glb" && mv "$W/acc/ring.glb" "$W/acc/SB_Hero_${A}_HD.glb"   # the back seam blends like the rest of the ring
cd "$M"
node compress-hd.mjs "$W/acc" | tail -1
ipy "$HERE/match_luma.py" "$W/acc/SB_Hero_${A}_HD_albedo.jpg" "$P/${A}_body_cut.png" --amount 0.8
ipy "$HERE/lift_dark.py" "$W/acc/SB_Hero_${A}_HD_albedo.jpg"
ipy "$HERE/lift_back.py" "$W/acc/SB_Hero_${A}_HD.glb" "$W/acc/SB_Hero_${A}_HD_albedo.jpg" --gain 1.35
cp "$W/acc/SB_Hero_${A}_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/acc/SB_Hero_${A}_HD.glb" "$W/final/SB_Hero_${A}_HD.glb" | tail -1
node solid_check.mjs "$W/final/SB_Hero_${A}_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_${A}_HD.glb" | grep TEAR || true
echo "built $W/final/SB_Hero_${A}_HD.glb"
if [ "${3:-}" = "--install" ]; then
  cp "$W/final/SB_Hero_${A}_HD.glb" "$W/final/SB_Hero_${A}_HD_albedo.jpg" heroes_hd/
  ipy compress-textures.py heroes_hd | tail -1
  rm -f heroes_hd/SB_Hero_${A}_HD_normal.jpg heroes_hd/SB_Hero_${A}_HD_ao.jpg heroes_hd/SB_Hero_${A}_HD_glow.png
  node bake-maps.mjs $A | tail -1
  node face-rig.mjs $A | tail -1   # Blink, JawOpen, Smile, Frown
  ipy "$HERE/hd_materials.py" heroes_hd $A | tail -1
  # close-up pass (TRELLIS faces come out soft): the stored paints (closeup/, Gemini repaints of these two renders with her card and
  # concept attached) projected back; hue=360: eyes, necklace and coral replace colours that disagree (L197)
  C="$P/closeup"; V="$W/views"; mkdir -p "$V"; cp heroes_hd/SB_Hero_${A}_HD_albedo.jpg "$V/base.jpg"
  node project_paint.mjs render $A "$V" face=0,0,0,1.665,0.03,0.13 torso=0,0,0,1.36,0.05,0.24 --albedo "$V/base.jpg" > /dev/null
  node project_paint.mjs bake $A "$V" "face=$C/face_paint.png@3@Head,neck_01@80@hue=360" "torso=$C/torso_paint.png@1@spine_03,spine_02,spine_01,pelvis,neck_01@80@hue=360" --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
  cp "$V/SB_Hero_${A}_HD_albedo.jpg" heroes_hd/SB_Hero_${A}_HD_albedo.jpg
  # her left earring came out skin-coloured in a lock of hair: the card's coral; the hip above the waistband: the bodice's teal
  ipy part_tone.py heroes_hd/SB_Hero_${A}_HD.glb heroes_hd/SB_Hero_${A}_HD_albedo.jpg --bones "." --box=0.103,0.15,1.55,1.665,-0.1,0.10 --hue 5,45 --minsat 0.15 --to 206,88,62 --feather 2 | tail -1
  ipy part_tone.py heroes_hd/SB_Hero_${A}_HD.glb heroes_hd/SB_Hero_${A}_HD_albedo.jpg --bones "^thigh" --box=-0.3,0.3,0.97,1.16,-0.3,0.3 --hue 150,210 --to 17,82,87 --min-weight 0.2 --feather 4 | tail -1
  # front locks: the card's blue-black
  ipy part_tone.py heroes_hd/SB_Hero_${A}_HD.glb heroes_hd/SB_Hero_${A}_HD_albedo.jpg --bones "^(Head|neck|spine_03|clavicle)" --box=-0.25,0.3,1.25,1.80,-0.3,0.3 --hue 205,255 --minsat 0.45 --to 20,27,38 --amount 1 --min-weight 0.2 --feather 2 | tail -1
  ipy part_tone.py heroes_hd/SB_Hero_${A}_HD.glb heroes_hd/SB_Hero_${A}_HD_albedo.jpg --bones "^(Head|neck|spine_03|clavicle)" --box=-0.25,0.3,1.2,1.80,-0.35,-0.02 --hue 195,345 --minsat 0.1 --to 20,27,38 --amount 1 --min-weight 0.2 --feather 2 | tail -1
  ipy compress-textures.py heroes_hd | tail -1
  node solid_check.mjs $A | tail -1
fi
