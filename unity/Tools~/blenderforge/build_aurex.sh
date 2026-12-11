#!/usr/bin/env bash
# Aurex Lightsworn, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05,
# regen worker B; queue after Silas and Zephyrine). Template: build_zephyrine.sh (claude/regen-b-zephyrine-wip).
#   bash build_aurex.sh SOURCES_DIR [WORK_DIR] [--install]      SOURCES_DIR = unity/Tools~/artgen/sources/aurex
# Steps:
#   1. p0_part fast path on the A-pose body (from his portrait: white-silver plate trimmed in gold, sun emblems, dark trousers
#      between the plates, short golden hair off the face; TRELLIS --simplify 0.9 --steps 25, L131) and on the golden longsword
#   1b. subdivide_to.py: the body into the Legendary triangle band (simple subdivision, then decimate to 19.2k; L180)
#   2. i3d_prep -> i3d_rig (BATCH["aurex"]: joints measured, head rigid)
#   3. accessory_attach: the longsword in his right hand (portrait: sword in the right hand, held low), along his fist line (accessory_attach default, hero-solids 49bb5648; round 2 used --tilt 45)
#      (review round 1: straight forward, the blade stood in front of his face in Idle_Talking_Loop)
#   4. compress-hd, match_luma, lift_dark, lift_back, foot_weights, solid_check, tear_check (WORK_DIR/final); --install:
#      heroes_hd, bake-maps, face rig, hd_materials, close-up face pass. After a model change: physics_classify.py.
# Pythons: SB_BPY = a Python with bpy, or Blender itself (blender.exe, run as blender -b --python); SB_PY = a Python with
# Pillow for the image steps; SB_BPY_PATH = PYTHONPATH for Blender only (Pillow + scipy for its Python 3.11).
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
( cd "$M" && node p0_part.mjs "$P/aurex_body.glb" "$W/p0/aurex_body.glb" --hero aurex --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/aurex_sword.glb" "$W/p0/aurex_sword.glb" --hero aurex --tris 1000 --tex 512 | grep '^P0' )
bpy "$HERE/subdivide_to.py" "$W/p0/aurex_body.glb" "$W/p0/aurex_body_sub.glb" --tris 19200 | grep '^\[subdiv\]'   # TRELLIS keeps ~11k at most: into the Legendary band (19-24k)
bpy "$HERE/i3d_prep.py" "$W/p0/aurex_body_sub.glb" aurex "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero aurex --clean "$W/prep/aurex_clean.blend" --out "$W/rig" | grep -E '^\[(i3d|armpit|soften)\]'
for c in halo ribbons; do bpy "$HERE/card_parts.py" aurex_$c "$W/p0/aurex_$c.glb" | grep '^\[card\]'; done   # his card's sun and ribbons, built as geometry
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_aurex_HD.glb" "$W/acc" aurex "$W/p0/aurex_sword.glb:hand_r" "$W/p0/aurex_halo.glb:back" "$W/p0/aurex_ribbons.glb:back:chain" \
  --size aurex_sword=1.0 --grip aurex_sword=0.12 --tris aurex_sword=1000 \
  --size aurex_halo=1.045 --bone aurex_halo=spine_03 --lift aurex_halo=0.47 --fwd aurex_halo=0.15 --hem 0.1 --sheet aurex_ribbons --yoke-seat --chains 2 --bones 5 | grep '^\[acc\]'
cd "$M"
node compress-hd.mjs "$W/acc" | tail -1
ipy "$HERE/match_luma.py" "$W/acc/SB_Hero_aurex_HD_albedo.jpg" "$P/aurex_body_cut.png" --amount 0.8   # TRELLIS bakes cloth darker than its image (L171)
ipy "$HERE/lift_dark.py" "$W/acc/SB_Hero_aurex_HD_albedo.jpg"   # L104: no near-black texels
ipy "$HERE/lift_back.py" "$W/acc/SB_Hero_aurex_HD.glb" "$W/acc/SB_Hero_aurex_HD_albedo.jpg" --gain 1.35   # the invented back is darker than the front
cp "$W/acc/SB_Hero_aurex_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/acc/SB_Hero_aurex_HD.glb" "$W/final/SB_Hero_aurex_HD.glb" | tail -1
ipy "$HERE/smooth_patch.py" "$W/final/SB_Hero_aurex_HD.glb" "$W/final/SB_Hero_aurex_HD.glb" --box=-0.12,-0.045,1.65,1.74,0.01,0.13   # his right sideburn ended in a square step
node solid_check.mjs "$W/final/SB_Hero_aurex_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_aurex_HD.glb" | grep TEAR || true   # judged against the OLD model's line until --write-baseline
echo "built $W/final/SB_Hero_aurex_HD.glb"
if [ "${3:-}" = "--install" ]; then   # into the game: heroes_hd, q82 albedo, AO + derived normal, accessory material mask
  cp "$W/final/SB_Hero_aurex_HD.glb" "$W/final/SB_Hero_aurex_HD_albedo.jpg" heroes_hd/
  ipy compress-textures.py heroes_hd | tail -1
  rm -f heroes_hd/SB_Hero_aurex_HD_normal.jpg heroes_hd/SB_Hero_aurex_HD_ao.jpg heroes_hd/SB_Hero_aurex_HD_glow.png
  node bake-maps.mjs aurex | tail -1
  node face-rig.mjs aurex | tail -1   # Blink, JawOpen, Smile, Frown (MODEL_STANDARD section 9)
  ipy "$HERE/hd_materials.py" heroes_hd aurex | tail -1
  # close-up face pass (TRELLIS faces come out soft): the stored paints (closeup/, Gemini repaints
  # of the front render with his concept face attached) projected onto the
  # head with colour up to an 80 px radius
  C="$P/closeup"; V="$W/views"; mkdir -p "$V"; cp heroes_hd/SB_Hero_aurex_HD_albedo.jpg "$V/base.jpg"
  node project_paint.mjs render aurex "$V" face=0,0,0,1.70,0.03,0.15 --albedo "$V/base.jpg" > /dev/null
  node project_paint.mjs bake aurex "$V" "face=$C/face_paint.png@3@Head,neck_01@80" --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
  cp "$V/SB_Hero_aurex_HD_albedo.jpg" heroes_hd/SB_Hero_aurex_HD_albedo.jpg
  # his neck and jaw came out flushed red-orange: skin eased to the cheek's tone on a smooth curve, mouth kept
  ipy skin_tone.py heroes_hd/SB_Hero_aurex_HD.glb heroes_hd/SB_Hero_aurex_HD_albedo.jpg --keep=-0.022,0.022,1.631,1.651 --fade 0.008 | tail -1
  # the portrait's sun face on the breastplate (TRELLIS made a blurred winged crest): closeup/chest_paint.png is this chest
  # render with the crest cleared and the sun and trim point of his own concept image placed on it (no generation);
  # hue=360: the gold replaces white plate (L197)
  E="$W/chest"; mkdir -p "$E"; cp heroes_hd/SB_Hero_aurex_HD_albedo.jpg "$E/base.jpg"
  node project_paint.mjs render aurex "$E" chest=0,0,0,1.35,0.05,0.28 --albedo "$E/base.jpg" > /dev/null
  # only the emblem area of the stored paint goes over this fresh render: elsewhere the paint is an older skin and left a blotch on his neck
  ipy -c "import sys; from PIL import Image, ImageDraw, ImageFilter as F; r = Image.open(sys.argv[1]).convert('RGB'); p = Image.open(sys.argv[2]).convert('RGB'); m = Image.new('L', r.size, 0); ImageDraw.Draw(m).rounded_rectangle([300, 262, 716, 668], 40, fill=255); r.paste(p, (0, 0), m.filter(F.GaussianBlur(14))); r.save(sys.argv[3])" "$E/chest.png" "$C/chest_paint.png" "$E/paint.png"
  node project_paint.mjs bake aurex "$E" "chest=$E/paint.png@3@spine_03,spine_02,spine_01@240@hue=360" --radius 16 --size 2048 --albedo "$E/base.jpg" | tail -1
  cp "$E/SB_Hero_aurex_HD_albedo.jpg" heroes_hd/SB_Hero_aurex_HD_albedo.jpg
  ipy match_colour.py heroes_hd/SB_Hero_aurex_HD.glb heroes_hd/SB_Hero_aurex_HD_albedo.jpg --bone hand_r --zmin 0.35 --to 243,212,128 --glow heroes_hd/SB_Hero_aurex_HD_glow.png --glow-gain 0.22 | tail -1   # the portrait's golden blade, glowing
  ipy match_colour.py heroes_hd/SB_Hero_aurex_HD.glb heroes_hd/SB_Hero_aurex_HD_albedo.jpg --bone spine_03 --acc --ymin 1.52 --to 236,188,96 --glow heroes_hd/SB_Hero_aurex_HD_glow.png --glow-gain 0.4 | tail -1   # the card's shining sun
  ipy part_tone.py heroes_hd/SB_Hero_aurex_HD.glb heroes_hd/SB_Hero_aurex_HD_albedo.jpg --bones "^(spine_03|clavicle|upperarm|neck)" --box=-0.4,0.4,1.36,1.60,-0.3,0.3 --hue 8,33 --minsat 0.28 --to 168,166,172 | tail -1   # rust-coloured shoulder tops and upper back: plate, as on the card
  ipy part_tone.py heroes_hd/SB_Hero_aurex_HD.glb heroes_hd/SB_Hero_aurex_HD_albedo.jpg --bones "." --box=-0.2,0.2,1.42,1.615,-0.3,0.0 --hue 0,39 --minsat 0.1 --to 172,170,178 --feather 4 | tail -1   # what is left of it behind the collar
  ipy compress-textures.py heroes_hd | tail -1
  node forearm_twist.mjs aurex | tail -1   # last: without twist bones Sword_Attack wrings the plate below his elbow to a third
  node floor_ring.mjs aurex | tail -1   # the halo on its own bone: it lies flat on the floor when he does (Core/Rig/FloorRing.cs)
  node solid_check.mjs aurex | tail -1
fi
