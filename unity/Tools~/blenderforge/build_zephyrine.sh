#!/usr/bin/env bash
# Zephyrine, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05, regen
# worker B, lead decision A: the old kit model missed her portrait - grey skin, halo, crown, short hair, vest and trousers,
# a white scarf, straight daggers). Template: build_silas.sh.
#   bash build_zephyrine.sh SOURCES_DIR [WORK_DIR] [--install]      SOURCES_DIR = unity/Tools~/artgen/sources/zephyrine
# Steps:
#   1. p0_part fast path on the A-pose body (from her portrait: sleeveless teal wrap tunic with gold trim, cream sash, teal
#      trousers, dark boots, teal bracers, white-silver high ponytail behind her back, all hair pulled back off the face:
#      zephyrine_body_concept_b.png, an edit of _a that removed two side locks which stood off her temple as a flat card; TRELLIS --simplify 0.9 --steps 25, L131)
#      and on the curved sword
#   1b. subdivide_to.py: the body into the Legendary triangle band (simple subdivision, then decimate to 19.2k)
#   2. i3d_prep -> i3d_rig (BATCH["zephyrine"]: head rigid, ponytail on spine_03)
#   3. accessory_attach: one slim scimitar in each hand, turned 15 deg outward (--tilt), along her fists' index_01-pinky_01 lines, which her own clips aim along (action-sets, 2026-12-05: at 35 deg her TwinCut and ThousandWinds swung the blades past her face) (hand_r, hand_l: the bones her TwinCut / ThousandWinds moves use)
#   4. compress-hd, match_luma, lift_dark, lift_back, foot_weights, solid_check, tear_check (WORK_DIR/final); --install:
#      heroes_hd, bake-maps, hd_materials. After a model change: physics_classify.py (BodyColliderData).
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
( cd "$M" && node p0_part.mjs "$P/zephyrine_body.glb" "$W/p0/zephyrine_body.glb" --hero zephyrine --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/zephyrine_sword.glb" "$W/p0/zephyrine_sword.glb" --hero zephyrine --tris 1000 --tex 512 | grep '^P0' )
cp "$W/p0/zephyrine_sword.glb" "$W/p0/zephyrine_sword_l.glb"   # the same sword for the left hand (its own item key)
bpy "$HERE/subdivide_to.py" "$W/p0/zephyrine_body.glb" "$W/p0/zephyrine_body_sub.glb" --tris 19200 | grep '^\[subdiv\]'   # TRELLIS keeps ~11k at most: into the Legendary band (19-24k)
bpy "$HERE/i3d_prep.py" "$W/p0/zephyrine_body_sub.glb" zephyrine "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero zephyrine --clean "$W/prep/zephyrine_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_zephyrine_HD.glb" "$W/acc" zephyrine "$W/p0/zephyrine_sword.glb:hand_r" "$W/p0/zephyrine_sword_l.glb:hand_l"   --size zephyrine_sword=0.85 --grip zephyrine_sword=0.1 --tris zephyrine_sword=1000 --size zephyrine_sword_l=0.85 --grip zephyrine_sword_l=0.1 --tris zephyrine_sword_l=1000 \
  --tilt zephyrine_sword=15 --tilt zephyrine_sword_l=15 | grep '^\[acc\]'
cd "$M"
node compress-hd.mjs "$W/acc" | tail -1
ipy "$HERE/match_luma.py" "$W/acc/SB_Hero_zephyrine_HD_albedo.jpg" "$P/zephyrine_body_cut.png" --amount 0.8   # TRELLIS bakes cloth darker than its image (L171)
ipy "$HERE/lift_dark.py" "$W/acc/SB_Hero_zephyrine_HD_albedo.jpg"   # L104: no near-black texels
ipy "$HERE/lift_back.py" "$W/acc/SB_Hero_zephyrine_HD.glb" "$W/acc/SB_Hero_zephyrine_HD_albedo.jpg" --gain 1.35   # the invented back is darker than the front
cp "$W/acc/SB_Hero_zephyrine_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/acc/SB_Hero_zephyrine_HD.glb" "$W/final/SB_Hero_zephyrine_HD.glb" | tail -1
node solid_check.mjs "$W/final/SB_Hero_zephyrine_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_zephyrine_HD.glb" | grep TEAR || true   # judged against the OLD model's line until --write-baseline
echo "built $W/final/SB_Hero_zephyrine_HD.glb"
if [ "${3:-}" = "--install" ]; then   # into the game: heroes_hd, q82 albedo, AO + derived normal, accessory material mask
  cp "$W/final/SB_Hero_zephyrine_HD.glb" "$W/final/SB_Hero_zephyrine_HD_albedo.jpg" heroes_hd/
  ipy compress-textures.py heroes_hd | tail -1
  rm -f heroes_hd/SB_Hero_zephyrine_HD_normal.jpg heroes_hd/SB_Hero_zephyrine_HD_ao.jpg heroes_hd/SB_Hero_zephyrine_HD_glow.png
  node bake-maps.mjs zephyrine | tail -1
  node face-rig.mjs zephyrine | tail -1   # Blink, JawOpen, Smile, Frown (MODEL_STANDARD section 9)
  ipy "$HERE/hd_materials.py" heroes_hd zephyrine | tail -1
  # close-up face pass (the generated face had smudged eyes and a dark side lock): the stored paints (closeup/, Gemini repaints
  # of the front render with her concept face attached; closeup/v1/ holds the first body's paints) projected onto the
  # head with colour up to an 80 px radius
  C="$P/closeup"; V="$W/views"; mkdir -p "$V"; cp heroes_hd/SB_Hero_zephyrine_HD_albedo.jpg "$V/base.jpg"
  node project_paint.mjs render zephyrine "$V" face=0,0,0,1.65,0.04,0.15 --albedo "$V/base.jpg" > /dev/null
  node project_paint.mjs bake zephyrine "$V" "face=$C/face_paint.png@3@Head,neck_01@80" --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
  cp "$V/SB_Hero_zephyrine_HD_albedo.jpg" heroes_hd/SB_Hero_zephyrine_HD_albedo.jpg
  # teal irises as in her portrait (review round 2: the face paint's teal did not carry, the irises sampled grey-brown, with a
  # smear over her left eye): the stored eye paint (closeup/eyes_paint.png, drawn by paint_irises.py --iris 40,172,150 --pupil 0.42
  # --irisr 1.2 --eye 205,445,130,44 --eye 787,445,130,44 on this eye render) projected onto the head, colour up to 60 px;
  # hue=360: the bake rejects paint whose hue is over 70 deg from the model's, and teal over a brown iris is exactly that
  E="$W/eyes"; mkdir -p "$E"; cp heroes_hd/SB_Hero_zephyrine_HD_albedo.jpg "$E/base.jpg"
  node project_paint.mjs render zephyrine "$E" eyes=0,0,0,1.66,0.04,0.06 --albedo "$E/base.jpg" > /dev/null
  node project_paint.mjs bake zephyrine "$E" "eyes=$C/eyes_paint.png@3@Head@60@hue=360" --radius 16 --size 2048 --albedo "$E/base.jpg" | tail -1
  # the ponytail's strand tips kept the generator's dark grey ends (a "small skull" at her shoulder in round 2): dark texels on
  # the strands behind her back (well behind the tunic's surface) take the nearest white texel
  I="$W/inpaint"; mkdir -p "$I"
  node project_paint.mjs inpaint zephyrine "$I" --bones Head,spine_03,spine_02,neck_01 --box -0.10,0.34,1.25,1.60,-0.45,-0.12 --minsat 0 --minv 0.62 --albedo "$E/SB_Hero_zephyrine_HD_albedo.jpg" | tail -1
  cp "$I/SB_Hero_zephyrine_HD_albedo.jpg" heroes_hd/SB_Hero_zephyrine_HD_albedo.jpg
  ipy compress-textures.py heroes_hd | tail -1
  node solid_check.mjs zephyrine | tail -1
fi
