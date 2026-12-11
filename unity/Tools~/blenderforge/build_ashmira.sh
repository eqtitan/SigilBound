#!/usr/bin/env bash
# Rebuilds Ashmira Emberseed's shipped HD model from the raw TRELLIS parts (docs/sigilbound/art/concepts_new/ashmira).
#   bash build_ashmira.sh ../artgen/sources/ashmira [WORK_DIR]
#     that folder holds ashmira_body_hq.glb, cape2/ashmira_cape2.glb + cape2/ashmira_cape2_cut.png, ashmira_pomegranate.glb,
#     ashmira_blade.glb and closeup/*_paint.png; run from unity/Tools~/blenderforge
# Steps: i3d_prep -> i3d_rig (BATCH["ashmira"]) -> accessory_attach (cape chain mapped onto its painted image, pomegranate
# form1 + seed-blade form2 on swap bones; no tail) -> compress-hd -> lift_dark -> compress-textures ->
# heroes_hd -> bake-maps -> face-rig -> glow mask -> close-up detail pass (face, front hair, bust) -> horn / face-side
# denoise -> compress-textures -> solid_check, tear_check.
# Pythons: SB_BPY = a Python with bpy, or Blender itself (blender.exe: run as blender -b --python); SB_PY = a Python with
# Pillow, numpy and scipy for the image steps. Default: the bpyenv for both. Without a bpyenv, Blender 4.2 works when
# SB_BPY_PATH (used as PYTHONPATH for Blender only) points at a folder where Pillow and scipy were pip-installed for its
# Python 3.11 (--python-use-system-env).
# 2026-12-05 (regen-b): the cape is cape2, generated from her portrait, mapped straight onto its painted image (--planar:
# no TRELLIS atlas seams, gaps and fold cliffs closed: the old see-through corners); the tail's root cap is two-sided
# (the old grey plug); the close-up detail pass is project_paint.mjs from the stored paints (closeup/README.md).
# 2026-12-05 (regen-b, lead decision A): NO TAIL. Her portrait card shows none, and three real-build rounds of the tail
# failed (a stripe from the crotch in front, standing up through the cape face down, showing through the cape arms-up).
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"
PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"
[ -n "${SB_BPY:-}" ] && PY="$SB_BPY"
IPY="${SB_PY:-$PY}"
bpy() {   # bpy SCRIPT ARGS...: through a bpy-Python, or Blender in background mode
  local s="$1"; shift
  case "$(basename "$PY")" in
    blender|blender.exe) PYTHONPATH="${SB_BPY_PATH:-${PYTHONPATH:-}}" "$PY" -b --factory-startup --python-use-system-env --python "$s" -- "$@" ;;
    *) "$PY" "$s" -- "$@" ;;
  esac
}
W="$(wp "${2:-$(mktemp -d)}")"; rm -rf "$W"; mkdir -p "$W/prep" "$W/rig" "$W/acc"   # work dir outside the repo
bpy "$HERE/i3d_prep.py" "$P/ashmira_body_hq.glb" ashmira "$W/prep" | grep '^\[prep\]'
bpy "$HERE/i3d_rig.py" --hero ashmira --clean "$W/prep/ashmira_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
cp "$P/cape2/ashmira_cape2.glb" "$W/ashmira_cape.glb"   # the item keeps the key ashmira_cape
bpy "$HERE/accessory_attach.py" "$W/rig/SB_Hero_ashmira_HD.glb" "$W/acc" ashmira \
  "$W/ashmira_cape.glb:back:chain" "$P/ashmira_pomegranate.glb:hand_r:form1" "$P/ashmira_blade.glb:hand_r:form2" \
  --size ashmira_pomegranate=0.14 --grip ashmira_pomegranate=0.5 --aim ashmira_pomegranate=0,0 --aim ashmira_blade=0,0 --size ashmira_blade=0.62 --grip ashmira_blade=0.12 \
  --tris ashmira_pomegranate=1000 --tris ashmira_blade=1800 --hem 0.25 --yoke-seat --yoke-wide 1.5 \
  --planar "ashmira_cape=$P/cape2/ashmira_cape2_cut.png" | grep '^\[acc\]'
cd "$HERE/../models"
node compress-hd.mjs "$W/acc" | tail -1
"$IPY" "$HERE/lift_dark.py" "$W/acc/SB_Hero_ashmira_HD_albedo.jpg"   # L104: no near-black suit texels
"$IPY" compress-textures.py "$W/acc" | tail -1
cp "$W/acc/SB_Hero_ashmira_HD.glb" "$W/acc/SB_Hero_ashmira_HD_albedo.jpg" heroes_hd/
rm -f heroes_hd/SB_Hero_ashmira_HD_normal.jpg heroes_hd/SB_Hero_ashmira_HD_ao.jpg
node bake-maps.mjs ashmira | tail -1
node face-rig.mjs ashmira | tail -1
bpy "$HERE/paint_glow_mask.py" "$HERE/../models/heroes_hd/SB_Hero_ashmira_HD.glb" "$HERE/../models/heroes_hd/SB_Hero_ashmira_HD_glow.png" | grep "^\[glow\]"   # form 2 horn + hem glow mask
# close-up detail pass from the stored paints (they line up with these cameras), then the horn / face-side denoise
C="$P/closeup"; V="$W/views"; mkdir -p "$V/fix"; cp heroes_hd/SB_Hero_ashmira_HD_albedo.jpg "$V/base.jpg"
node project_paint.mjs render ashmira "$V" face=0,0,0,1.63,0.03,0.14 face_l=40,0,0,1.63,0.03,0.14 face_r=-40,0,0,1.63,0.03,0.14 \
  hairback=180,5,0,1.58,0,0.25 torso=0,0,0,1.2,0.05,0.3 --albedo "$V/base.jpg" > /dev/null
node project_paint.mjs bake ashmira "$V" "face=$C/face_paint.png@3@Head,neck_01" "face_l=$C/face_l_paint.png@1@Head,neck_01" \
  "face_r=$C/face_r_paint.png@0.7@Head,neck_01" "hairback=$C/hairback_paint.png@1@Head" "torso=$C/torso_paint.png@1@spine_03" \
  --radius 16 --size 2048 --albedo "$V/base.jpg" | tail -1
node project_paint.mjs denoise ashmira "$V/fix" --bones Head --hue 12,75 --radius 4 --sigma 32 --minsat 0.08 --albedo "$V/SB_Hero_ashmira_HD_albedo_2048.png" | tail -1
node project_paint.mjs denoise ashmira "$V/fix" --bones Head --hue 0,360 --radius 4 --sigma 30 --minsat 0 --maxsat 0.32 --albedo "$V/fix/SB_Hero_ashmira_HD_albedo.jpg" | tail -1
cp "$V/fix/SB_Hero_ashmira_HD_albedo.jpg" "$C/ashmira_albedo_2048.jpg"   # the 2048 master
"$IPY" -c "import sys; from PIL import Image; Image.open(sys.argv[1]).convert('RGB').resize((1536, 1024), Image.LANCZOS).save(sys.argv[2], quality=95)" \
  "$V/fix/SB_Hero_ashmira_HD_albedo.jpg" heroes_hd/SB_Hero_ashmira_HD_albedo.jpg
"$IPY" compress-textures.py heroes_hd | tail -1   # q82 + the sb-tex-v1 mark on the new albedo
# real-build review 2026-12-05: the pale spot on the ear lump inside each horn curl and a white patch on the left glove
# at the elbow (generator mottle) take the nearest clean texel
I="$W/inpaint"; mkdir -p "$I/1" "$I/2" "$I/3"
node project_paint.mjs inpaint ashmira "$I/1" --bones Head --box -0.26,-0.065,1.58,1.78,-0.12,0.12 --minsat 0.3 --minv 0.28 --albedo heroes_hd/SB_Hero_ashmira_HD_albedo.jpg | tail -1
node project_paint.mjs inpaint ashmira "$I/2" --bones Head --box 0.065,0.26,1.58,1.78,-0.12,0.12 --minsat 0.3 --minv 0.28 --albedo "$I/1/SB_Hero_ashmira_HD_albedo.jpg" | tail -1
node project_paint.mjs inpaint ashmira "$I/3" --bones lowerarm_l,upperarm_l --box 0.25,0.75,1.2,1.5,-0.3,0.3 --minsat 0 --minv 0 --maxv 0.5 --grow 4 --albedo "$I/2/SB_Hero_ashmira_HD_albedo.jpg" | tail -1
mkdir -p "$I/4"; node project_paint.mjs inpaint ashmira "$I/4" --bones lowerarm_l,upperarm_l,clavicle_l --box 0.16,0.34,1.30,1.45,-0.3,0.3 --minsat 0.2 --minv 0 --maxv 1 --grow 5 --albedo "$I/3/SB_Hero_ashmira_HD_albedo.jpg" | tail -1   # white speck under the left sleeve (2026-12-11)
cp "$I/4/SB_Hero_ashmira_HD_albedo.jpg" heroes_hd/SB_Hero_ashmira_HD_albedo.jpg
"$IPY" compress-textures.py heroes_hd | tail -1
# gold eyes as in her portrait (lead, 2026-12-05): the stored paint (closeup/eyes_paint.png, drawn by paint_irises.py
#   --iris 255,128,8 --pupil 0.34 --irisr 1.3 --sclera 196,140,120 --eye 168,180,116,46 --eye 810,180,116,46 on this eye render; larger and deeper since 2026-12-11: at 60 px radius less the skin and the white mixed it to olive in the real build) projected onto the head, colour up to a 60 px radius
E="$W/eyes"; mkdir -p "$E"; cp heroes_hd/SB_Hero_ashmira_HD_albedo.jpg "$E/base.jpg"
node project_paint.mjs render ashmira "$E" eyes=0,0,0,1.655,0.03,0.06 --albedo "$E/base.jpg" > /dev/null
node project_paint.mjs bake ashmira "$E" "eyes=$C/eyes_paint.png@3@Head@60" --radius 16 --size 2048 --albedo "$E/base.jpg" | tail -1
cp "$E/SB_Hero_ashmira_HD_albedo.jpg" heroes_hd/SB_Hero_ashmira_HD_albedo.jpg
# her card's cape (regen-b, 2026-12-11): cloth over both shoulders, two gold clasps in front, built from her own body; then the
# sword hand: closed round the blade in form 2, open under the pomegranate in form 1 (sizes measured on her 14 cm hand)
node shoulder_cape.mjs ashmira | tail -1
node form_hands.mjs ashmira --knuckle 0.055 --shaft 0.018 --half 0.015 --stretch 1.4 --thumb-from 0.035 --thumb-in 0.025 --thumb-drop 0.012 --thumb-below 0.02 --taper 0.06 | tail -1
"$IPY" compress-textures.py heroes_hd | tail -1
node bake-maps.mjs ashmira --normal derive --force | tail -1
# both cloth layers share the wrap's atlas block, so the bake gives the outside the inside's shadow: lift that block
"$IPY" -c "import sys, numpy as np; from PIL import Image; p=sys.argv[1]; a=np.asarray(Image.open(p)).astype(float).copy(); H,W=a.shape[:2]; b=a[H*3//4+2:,W*2//3+2:]; b[:]=170+85*(b/255)**.5; Image.fromarray(a.round().clip(0,255).astype('uint8')).save(p,quality=90,comment=b'sb-tex-v1')" \
  heroes_hd/SB_Hero_ashmira_HD_ao.jpg
node solid_check.mjs ashmira | tail -1
node tear_check.mjs ashmira | tail -1
