#!/usr/bin/env bash
# Kaelith, Eclipse Oracle, the steps after build_kaelith.sh (regen worker A, 2026-12-05): ship the built hero into
# heroes_hd and run the texture passes, from committed sources only.
#   bash build_kaelith_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_kaelith.sh wrote)
# Steps:
#   1. lift_dark + compress-textures on a copy of the built albedo, copy GLB + albedo into heroes_hd, bake-maps, face-rig
#      (landmarks in Tools~/models/face_rig.json, read off face-rig.mjs's 5 cm grid sheet)
#   2. face detail pass (when SOURCES_DIR/closeup/face_paint.png exists): the committed close-up projected onto her own
#      UVs, view radius 40, run before any other recolour (after one, the registration blurs the face: Seraphine r4)
#   3. compress-textures, bake-maps --force
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SYS_PY:-py}"; command -v "$SYS_PY" >/dev/null || SYS_PY=python3   # PIL + numpy
cd "$M"
H=heroes_hd/SB_Hero_kaelith_HD_albedo.jpg
# 1 (on a copy: WORK_DIR/final stays as build_kaelith.sh left it, so this script can run again)
rm -rf "$W/ship"; mkdir -p "$W/ship"; cp "$W/final/SB_Hero_kaelith_HD.glb" "$W/final/SB_Hero_kaelith_HD_albedo.jpg" "$W/ship/"
"$PY" ../blenderforge/lift_dark.py "$W/ship/SB_Hero_kaelith_HD_albedo.jpg" 2>&1 | tail -1
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f heroes_hd/SB_Hero_kaelith_HD*
cp "$W/ship/SB_Hero_kaelith_HD.glb" "$W/ship/SB_Hero_kaelith_HD_albedo.jpg" heroes_hd/
node bake-maps.mjs kaelith 2>&1 | tail -1
node face-rig.mjs kaelith 2>&1 | tail -1
# 2
if [ -f "$P/closeup/face_paint.png" ]; then
  mkdir -p "$W/face"
  node project_paint.mjs render kaelith "$W/face" face=0,0,0,1.69,0.02,0.13 | tail -1
  # her portrait's eyes glow: the irises of the committed paint brightened and saturated on a work copy (art review r1:
  # "violet but not glowing"), without a new paid generation
  "$SYS_PY" - "$P/closeup/face_paint.png" "$W/face/face_paint_eyes.png" <<'PYEOF'
import sys, numpy as np
from PIL import Image
a = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(np.float32)
H, W_ = a.shape[:2]; yy, xx = np.mgrid[0:H, 0:W_]
mx = a.max(2); mn = a.min(2); sat = (mx - mn) / np.maximum(mx, 1)
violet = (a[..., 2] > a[..., 1] * 1.25) & (a[..., 0] > a[..., 1] * 1.05) & (sat > 0.2)
for cx, cy in ((370, 410), (640, 410)):
    m = (((xx - cx) ** 2 + (yy - cy) ** 2) < 34 ** 2) & violet
    a[m] = np.clip((a[m] - a[m].mean(1, keepdims=True)) * 1.35 + a[m].mean(1, keepdims=True) * 1.3 + np.array([10, 0, 25]), 0, 255)
Image.fromarray(a.astype(np.uint8)).save(sys.argv[2]); print("[eyes] irises brightened")
PYEOF
  node project_paint.mjs bake kaelith "$W/face" "face=$W/face/face_paint_eyes.png@3@Head,neck_01@40" --radius 16 --size 2048 | tail -1
  cp "$W/face/SB_Hero_kaelith_HD_albedo.jpg" "$H"
fi
# 2b (art review r1) her corset, sleeves and pendant were navy and sapphire against the violet gown (two garments at every
#    size): the blue band of the whole atlas moves to the gown's violet; skin, lips, black hair and the staff have no hue there
"$SYS_PY" ../blenderforge/hue_shift.py "$H" "$H" --from 195,268 --to 282 | tail -1
#    and the gown swatch's hem band, which kept its red-magenta under the tint (art review r2: a colour break at the hem)
"$SYS_PY" ../blenderforge/hue_shift.py "$H" "$H" --from 276,340 --to 271 | tail -1
# 2c the grey-white hair tips at her sides and the pale patch between the wings at the back go black (pale near-grey texels
#    only: the violet corset and the skin beside them are left as they are). The cleavage streak is left: repainted it read
#    as a pale pink blob, worse than the streak
node pick_paint.mjs kaelith "$H" "$H" --colour 30,24,38 --only grey --lo 0.8 --hi 1.6   "v=90,0,0,1.1,0,0.3@735,100,90@735,300,90@735,420,40" "v=60,5,0,1.4,0,0.32@810,700,65@810,840,65"   "v=-60,5,0,1.4,0,0.32@235,700,90@235,860,80" "v=0,5,0,1,0,1.05@450,395,16@580,395,16"   "v=180,0,0,1.1,0,0.3@515,400,40" "v=180,5,0,1.4,0,0.32@525,905,45"
#    (art review r2) the lavender-grey side strands and the grey streaks in the back hair: a looser grey test
node pick_paint.mjs kaelith "$H" "$H" --colour 30,24,38 --only grey --greysat 0.3 --lo 0.8 --hi 1.6   "v=90,0,0,1.1,0,0.3@655,395,30@820,185,40" "v=60,5,0,1.4,0,0.32@790,750,110" "v=-60,5,0,1.4,0,0.32@230,750,110"   "v=180,5,0,1.4,0,0.32@500,410,70"
# 2d the old generated tiara's lumps, pulled inside her modelled tiara, kept their silver paint as grey patches on the
#    hair above it: pale texels there go hair-black. The tiara itself is never repainted: its triangles' UVs all sit on
#    one atlas texel each (shared with the staff), and pick_paint skips triangles with no UV area
node pick_paint.mjs kaelith "$H" "$H" --colour 30,24,38 --only pale --lo 0.8 --hi 1.6   "v=0,0,0,1.75,0.02,0.16@400,300,90@620,300,90@510,250,80@330,370,40@700,370,40" "v=40,10,0,1.77,0.02,0.16@655,420,55@820,420,60@600,330,90"   "v=-40,10,0,1.77,0.02,0.16@369,420,55@204,420,60@424,330,90"
# 2d2 (review of real build 48789694128) her hair's pale tips under the wings showed as a white strip at the back of the waist when
#    she bends forward: hair-black; the orange streak in her cleavage takes the shaded tone of her own skin
"$PY" ../blenderforge/spot_tone.py -- heroes_hd/SB_Hero_kaelith_HD.glb "$H" "$H" "-0.2,0.2,0.98,1.22,-0.3,0.03:pale:30,24,38:0.6" \
  "-0.05,0.05,1.24,1.50,0.02,0.3:red:128,98,100:0.7" 2>&1 | grep '^\[spot\]'
# 2e her veil (the card; the lead: no exception): a dark violet drape over the back of her head to her shoulder blades,
#    built round her own head and hair (veil_kaelith.mjs), on Head above the neck and spine_03 below it, textured with
#    her gown swatch (its folds and dark lace hem). It goes on after every paint pass above: it shares the gown's texels,
#    and a pass that picked a veil triangle would repaint the gown (art r5: a dark band across her hips)
node veil_kaelith.mjs heroes_hd/SB_Hero_kaelith_HD.glb "$W/kaelith_veil.glb" | grep '^\[veil\]'
node append_part.mjs heroes_hd/SB_Hero_kaelith_HD.glb "$H" "$W/kaelith_veil.glb" heroes_hd/SB_Hero_kaelith_HD.glb Head   --blend spine_03:1.62,1.70 --uvlike "^sb_[0-7]_" | grep '^\[append\]'
# 3
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs kaelith --force 2>&1 | tail -1
echo "shipped heroes_hd/SB_Hero_kaelith_HD.glb"
