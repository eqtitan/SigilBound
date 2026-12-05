#!/usr/bin/env bash
# Pike Saltgrave, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05, regen worker B). Template: build_maelis.sh.
#   bash build_pike.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/pike/v2
# Steps:
#   1. p0_part fast path on the A-pose body (from his portrait: jacket cut at the belt, steel hook on his RIGHT hand,
#      tricorn on; no weapon, no coat tails) and on the boat-hook
#   2. i3d_prep -> i3d_rig (BATCH["pike"]: P0-body recipe, hook rigid on hand_r, hat rigid on the head)
#   3. accessory_attach: the boat-hook in the LEFT hand as in his portrait, held mid-shaft; the coat's tails as a
#      procedural skirt (--skirt: two-layer ring on 8 x 3 Skirt-kind chains sb_0..7, open at the front like his coat; the
#      swatch is drawn in his jacket's measured teal-grey with the tan trim at the hem)
#   4. compress-hd, match_luma (body brightness to the concept), lift_dark, foot_weights, solid_check, tear_check
#      (WORK_DIR/final), then heroes_hd, bake-maps, hd_materials.
#      After a model change: physics_classify.py (BodyColliderData) and weapon_rest.mjs.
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
( cd "$M" && node p0_part.mjs "$P/pike_body.glb" "$W/p0/pike_body.glb" --hero pike --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/pike_weapon.glb" "$W/p0/pike_weapon.glb" --hero pike --tris 1500 --tex 512 | grep '^P0' )
bpy "$HERE/i3d_prep.py" "$W/p0/pike_body.glb" pike "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero pike --clean "$W/prep/pike_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_pike_HD.glb" "$W/acc" pike "$W/p0/pike_weapon.glb:hand_l:lash" --lash-at 0.82 --lash-links 12 --lash-pitch 0.05 --lash-gauge 1.5 \
  --size pike_weapon=1.8 --grip pike_weapon=0.52 --tris pike_weapon=1500 \
  --skirt "$P/pike_coat_swatch.png" --skirt-top 1.19 --skirt-hem 0.66 --skirt-gap 110 --skirt-vent 14 --skirt-underlap 0.02 --skirt-tuck 0.03 --skirt-tuck-to 1.10 --skirt-side 0.205 --skirt-flare 1.0 --skirt-clear 0.0 --skirt-round 0.05 --skirt-rag 0.022 --skirt-k 8 --skirt-j 3 --hook hand_r | grep '^\[acc\]'
cd "$M"
node compress-hd.mjs "$W/acc" | tail -1
ipy "$HERE/match_luma.py" "$W/acc/SB_Hero_pike_HD_albedo.jpg" "$P/pike_body_cut.png" --amount 0.8   # TRELLIS bakes dark cloth darker than its image (L171)
ipy "$HERE/lift_dark.py" "$W/acc/SB_Hero_pike_HD_albedo.jpg"   # L104: no near-black texels
ipy "$HERE/lift_back.py" "$W/acc/SB_Hero_pike_HD.glb" "$W/acc/SB_Hero_pike_HD_albedo.jpg"   # the back TRELLIS invented is darker than the front it saw
cp "$W/acc/SB_Hero_pike_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/acc/SB_Hero_pike_HD.glb" "$W/final/SB_Hero_pike_HD.glb" | tail -1
node solid_check.mjs "$W/final/SB_Hero_pike_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_pike_HD.glb" | grep TEAR || true   # judged against the OLD model's line until tear_check --write
echo "built $W/final/SB_Hero_pike_HD.glb"
if [ "${3:-}" = "--install" ]; then   # into the game: heroes_hd, q82 albedo, AO + derived normal, accessory material mask
  cp "$W/final/SB_Hero_pike_HD.glb" "$W/final/SB_Hero_pike_HD_albedo.jpg" heroes_hd/
  ipy compress-textures.py heroes_hd | tail -1
  rm -f heroes_hd/SB_Hero_pike_HD_normal.jpg heroes_hd/SB_Hero_pike_HD_ao.jpg
  node bake-maps.mjs pike | tail -1
  ipy "$HERE/hd_materials.py" heroes_hd pike | tail -1
  # close-up face pass (review round 1: eyes smeared, no scar or stubble): the stored paint (closeup/face_paint.png, a Gemini
  # repaint of this render with his concept face) projected onto the head, colour up to an 80 px radius
  C="$P/closeup"; V="$W/views"; mkdir -p "$V"; cp heroes_hd/SB_Hero_pike_HD_albedo.jpg "$V/base.jpg"
  node project_paint.mjs render pike "$V" face=0,0,0,1.64,0.03,0.15 --albedo "$V/base.jpg" > /dev/null
  node project_paint.mjs bake pike "$V" "face=$C/face_paint.png@3@Head,neck_01@80" --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
  cp "$V/SB_Hero_pike_HD_albedo.jpg" heroes_hd/SB_Hero_pike_HD_albedo.jpg
  ipy compress-textures.py heroes_hd | tail -1
  node solid_check.mjs pike | tail -1
fi
