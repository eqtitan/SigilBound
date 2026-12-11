#!/usr/bin/env bash
# Silas Penumbra, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05, regen worker B). Template: build_maelis.sh.
#   bash build_silas.sh SOURCES_DIR [WORK_DIR] [--install]      SOURCES_DIR = unity/Tools~/artgen/sources/silas
# Steps:
#   1. p0_part fast path on the A-pose body (from his portrait: dark fitted jacket cut at the belt, scarf collar with a
#      medallion, long hair tied back off the face; TRELLIS --simplify 0.9 --steps 25, L131) and on the shield and key
#   2. i3d_prep -> i3d_rig (BATCH["silas"]: P0-body recipe, head and tied hair rigid on the head)
#   3. accessory_attach: the moon-face shield on the OUTER left forearm (shield socket, owner rule 2026-12-04), the iron
#      key in the right hand (portrait: key in his right hand, shield on his left arm)
#   4. compress-hd, match_luma (body brightness to the concept), lift_dark, lift_back, foot_weights, solid_check,
#      tear_check (WORK_DIR/final); --install: heroes_hd, bake-maps, hd_materials.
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
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W"; rm -rf "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/final"   # start clean: Blender exits 0 when a script crashes, and the build went on with the last run's files
( cd "$M" && node p0_part.mjs "$P/silas_body.glb" "$W/p0/silas_body.glb" --hero silas --tex 2048 | grep '^P0' )
for c in shield cloak dagger; do bpy "$HERE/card_parts.py" silas_$c "$W/p0/silas_$c.glb" --from "$P" | grep '^\[card\]'; done   # the card's crescent shield (his generated moon face in it), cloak and belt dagger, built as geometry
( cd "$M" && node p0_part.mjs "$P/silas_key.glb" "$W/p0/silas_key.glb" --hero silas --tris 1000 --tex 512 | grep '^P0' )
bpy "$HERE/i3d_prep.py" "$W/p0/silas_body.glb" silas "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero silas --clean "$W/prep/silas_clean.blend" --out "$W/rig" | grep -E '^\[(i3d|armpit|soften)\]'
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_silas_HD.glb" "$W/acc" silas "$W/p0/silas_cloak.glb:back:chain" "$W/p0/silas_key.glb:hand_r" "$W/p0/silas_shield.glb:shield" "$W/p0/silas_dagger.glb:hip_l" \
  --size silas_key=0.88 --flip silas_key --rings silas_key --grip silas_key=0.36 --palm silas_key=0.10 --tris silas_key=1000 --tint silas_key=64,60,82 --tint-max 1.25 --size silas_shield=0.74 --tris silas_shield=2400 --lift silas_shield=-0.01 --size silas_dagger=0.34 --lift silas_dagger=-0.01 --side silas_dagger=0.022 --fwd silas_dagger=-0.09 --hem 0.35 --yoke-seat --flare 0.3 --cape-top 0.10 --planar "silas_cloak=$W/p0/silas_cloak_paint.png" --dark-back silas_shield=44,41,58 | grep '^\[acc\]'
cd "$M"
node compress-hd.mjs "$W/acc" | tail -1
ipy "$HERE/match_luma.py" "$W/acc/SB_Hero_silas_HD_albedo.jpg" "$P/silas_body_cut.png" --amount 0.8   # TRELLIS bakes dark cloth darker than its image (L171)
ipy "$HERE/lift_dark.py" "$W/acc/SB_Hero_silas_HD_albedo.jpg"   # L104: no near-black texels
ipy "$HERE/lift_back.py" "$W/acc/SB_Hero_silas_HD.glb" "$W/acc/SB_Hero_silas_HD_albedo.jpg" --gain 1.35   # the back TRELLIS invented is darker than the front it saw
cp "$W/acc/SB_Hero_silas_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/acc/SB_Hero_silas_HD.glb" "$W/final/SB_Hero_silas_HD.glb" | tail -1
node fist_wrap.mjs "$W/final/SB_Hero_silas_HD.glb" "$W/final/SB_Hero_silas_HD.glb" --seat --knuckle 0.105 --shaft 0.018 --half 0.015 | tail -1   # the key down into his curled fingers (it lay on the back of the hand)
node fist_wrap.mjs "$W/final/SB_Hero_silas_HD.glb" --check
node solid_check.mjs "$W/final/SB_Hero_silas_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_silas_HD.glb" | grep TEAR || true   # judged against the OLD model's line until tear_check --write
echo "built $W/final/SB_Hero_silas_HD.glb"
if [ "${3:-}" = "--install" ]; then   # into the game: heroes_hd, q82 albedo, AO + derived normal, accessory material mask
  cp "$W/final/SB_Hero_silas_HD.glb" "$W/final/SB_Hero_silas_HD_albedo.jpg" heroes_hd/
  ipy compress-textures.py heroes_hd | tail -1
  rm -f heroes_hd/SB_Hero_silas_HD_normal.jpg heroes_hd/SB_Hero_silas_HD_ao.jpg heroes_hd/SB_Hero_silas_HD_glow.png
  node bake-maps.mjs silas | tail -1
  ipy "$HERE/hd_materials.py" heroes_hd silas | tail -1
  # close-up face pass (review round 1: eyes closed slits, beard a brown smear): the stored paints (closeup/, Gemini repaints
  # of these renders: the front with his concept face attached, the 3/4 side from its own render only) projected onto the
  # head with colour up to an 80 px radius
  C="$P/closeup"; V="$W/views"; mkdir -p "$V"; cp heroes_hd/SB_Hero_silas_HD_albedo.jpg "$V/base.jpg"
  node project_paint.mjs render silas "$V" face=0,0,0,1.68,0.0,0.16 face_l=40,0,0,1.68,0.0,0.16 --albedo "$V/base.jpg" > /dev/null
  node project_paint.mjs bake silas "$V" "face=$C/face_paint.png@3@Head,neck_01@80" "face_l=$C/face_l_paint.png@1@Head,neck_01@80"     --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
  cp "$V/SB_Hero_silas_HD_albedo.jpg" heroes_hd/SB_Hero_silas_HD_albedo.jpg
  # the collar medallion came out a flat pale disc (portrait: dark with a silver rim): its centre darkened, the rim kept
  ipy darken_spot.py heroes_hd/SB_Hero_silas_HD.glb heroes_hd/SB_Hero_silas_HD_albedo.jpg --at=-0.111,1.495,0.131 --r 0.03 --core 0.9 --gain 0.4 --pale 70 | tail -1
  # real-build review (48713050888): near-black cloth, face lost, a blotch on the back; the card's blue-violet, folds kept
  ipy "$HERE/card_cloth.py" heroes_hd/SB_Hero_silas_HD_albedo.jpg --hue 35,32,53 --lo 30 --hi 78 --mix 0.35 --skin 1.4 --keep 90 --glb heroes_hd/SB_Hero_silas_HD.glb
  # the card's dark gloves, and its cool skin (TRELLIS gave him bare orange-brown hands)
  ipy part_tone.py heroes_hd/SB_Hero_silas_HD.glb heroes_hd/SB_Hero_silas_HD_albedo.jpg --bones "^(hand|thumb|index|middle|ring|pinky)" --to 50,47,64
  ipy part_tone.py heroes_hd/SB_Hero_silas_HD.glb heroes_hd/SB_Hero_silas_HD_albedo.jpg --bones "^(hand|lowerarm)" --hue 0,45 --minsat 0.1 --to 50,47,64   # the strip of wrist under the sleeve
  ipy part_tone.py heroes_hd/SB_Hero_silas_HD.glb heroes_hd/SB_Hero_silas_HD_albedo.jpg --bones "^(Head|neck)" --hue 5,40 --minsat 0.25 --to 104,82,84 --amount 0.55
  ipy compress-textures.py heroes_hd | tail -1
  node solid_check.mjs silas | tail -1
fi
