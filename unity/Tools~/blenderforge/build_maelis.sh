#!/usr/bin/env bash
# Maelis Deepcurrent, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05, regen worker B). Template: build_odo.sh.
#   bash build_maelis.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/maelis
# Steps:
#   1. p0_part fast path on the A-pose body (from his portrait; no weapon, no skirt) and on the trident
#   2. i3d_prep -> i3d_rig (BATCH["maelis"]: P0-body recipe, chest and belly blended to the spine)
#   3. accessory_attach: the trident in the LEFT hand held mid-shaft (anim-polish's stance binds it to hand_l), layered
#      2026-12-07: 2.10 m, was 1.75 (the lead's sheet review via anim-polish: in her portrait the prongs rise well above her
#      head; at 1.75 they reached her ear). Scaled about the same grip fraction, so her hand holds the same spot.
#      scale pauldrons grown from his own shoulder surface (--pauldrons: three plates a side with the body's skin weights; a
#      generated pauldron part failed four reviews - it slid, hooped or gapped; sources kept in maelis_pauldron*), a
#      procedural scale skirt (--skirt: closed two-layer ring on 8 x 3 Skirt-kind chains sb_0..7; the swatch is a drawn
#      gunmetal fish-scale pattern in his armour colours). No tail: the portrait and concept have none (review 2026-12-05).
#   4. compress-hd, match_luma (body brightness to the concept), lift_dark, foot_weights, solid_check, tear_check (WORK_DIR/final), then heroes_hd, bake-maps, hd_materials.
#      After a model change: physics_classify.py (BodyColliderData) and weapon_rest.mjs (back > reach: gripped near the head).
# Pythons: SB_BPY = a Python with bpy, or Blender itself (blender.exe, run as blender -b --python); SB_BPY_PATH = PYTHONPATH
# for Blender only (Pillow + scipy for its Python 3.11); SB_PY = a Python with Pillow for the image steps.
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
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"
( cd "$M" && node p0_part.mjs "$P/maelis_body.glb" "$W/p0/maelis_body.glb" --hero maelis --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/maelis_trident.glb" "$W/p0/maelis_trident.glb" --hero maelis --tris 1500 --tex 512 | grep '^P0' )
bpy "$HERE/i3d_prep.py" "$W/p0/maelis_body.glb" maelis "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero maelis --clean "$W/prep/maelis_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_maelis_HD.glb" "$W/acc" maelis "$W/p0/maelis_trident.glb:hand_l"   --size maelis_trident=2.10 --grip maelis_trident=0.56 --aim maelis_trident=0,0 --tris maelis_trident=1500   --skirt "$P/maelis_skirt_swatch.png" --skirt-top 0.99 --skirt-hem 0.58 --skirt-gap 0 --skirt-k 8 --skirt-j 3   --pauldrons "$P/maelis_skirt_swatch.png" --pauldron-rim 62,68,102 | grep '^\[acc\]'
cd "$M"
node compress-hd.mjs "$W/acc" | tail -1
ipy "$HERE/match_luma.py" "$W/acc/SB_Hero_maelis_HD_albedo.jpg" "$P/maelis_body_cut.png" --amount 0.8   # TRELLIS baked his armour near-black
ipy "$HERE/lift_dark.py" "$W/acc/SB_Hero_maelis_HD_albedo.jpg"   # L104: no near-black texels
cp "$W/acc/SB_Hero_maelis_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/acc/SB_Hero_maelis_HD.glb" "$W/final/SB_Hero_maelis_HD.glb" | tail -1
node solid_check.mjs "$W/final/SB_Hero_maelis_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_maelis_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_maelis_HD.glb"
# into the game: heroes_hd, q82 albedo, AO + derived normal, accessory material mask (no face rig: shark head, face-rig.mjs skips it)
cp "$W/final/SB_Hero_maelis_HD.glb" "$W/final/SB_Hero_maelis_HD_albedo.jpg" heroes_hd/
ipy compress-textures.py heroes_hd | tail -1
rm -f heroes_hd/SB_Hero_maelis_HD_normal.jpg heroes_hd/SB_Hero_maelis_HD_ao.jpg
node bake-maps.mjs maelis | tail -1
ipy "$HERE/hd_materials.py" heroes_hd maelis | tail -1
# close-up face pass (review 2026-12-05: the face read as a pale mask with dark eye slits): the stored paints
# (closeup/, Gemini repaint of these renders with his concept face) projected back onto his UVs; the front view carries
# colour up to an 80 px radius (eyes, brows, the face blended into the skull), the side view detail only
C="$P/closeup"; V="$W/views"; mkdir -p "$V"; cp heroes_hd/SB_Hero_maelis_HD_albedo.jpg "$V/base.jpg"
node project_paint.mjs render maelis "$V" face=0,0,0,1.62,0.03,0.16 face_l=40,0,0,1.62,0.03,0.16 --albedo "$V/base.jpg" > /dev/null
node project_paint.mjs bake maelis "$V" "face=$C/face_paint.png@3@Head,neck_01@80" "face_l=$C/face_l_paint.png@0.5@Head,neck_01" \
  --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
ipy -c "import sys; from PIL import Image; Image.open(sys.argv[1]).convert('RGB').resize((1536, 1024), Image.LANCZOS).save(sys.argv[2], quality=95)" \
  "$V/SB_Hero_maelis_HD_albedo_2048.png" heroes_hd/SB_Hero_maelis_HD_albedo.jpg
ipy compress-textures.py heroes_hd | tail -1
node solid_check.mjs maelis | tail -1
