#!/usr/bin/env bash
# Odo, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05).
#   bash build_odo.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/odo
# Steps: p0_part fast path (keeps the generator's own mesh, weld + decimate) -> i3d_prep -> i3d_rig (BATCH["odo"]: no
# tearing, arm_reach off, belly and shoulder-top blends) -> accessory_attach (club on the back socket) -> piece_tilt
# (club upright between the shoulder blades on spine_02, sawn end to wood) -> club moss toned to dull olive ->
# skin_tone (dots and pale tops off the upper arms) -> foot_weights (heel on the calf, toes on the toe bone) ->
# compress-hd -> prop_clearance (the club at least 3 cm from arms, head and legs in every clip). The result is in WORK_DIR/final; copying it into heroes_hd,
# bake-maps, face-rig, the physics colliders and the tear line are separate steps after the reviewer's PASS.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-python}"                             # any Python with Pillow, for the moss tone
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/tilt" "$W/final"
( cd "$M" && node p0_part.mjs "$P/odo_body.glb" "$W/p0/odo_body.glb" --hero odo --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/odo_club.glb" "$W/p0/odo_club.glb" --hero odo --tris 1500 --tex 1024 | grep '^P0' )
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/odo_body.glb" odo "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero odo --clean "$W/prep/odo_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_odo_HD.glb" "$W/acc" odo "$W/p0/odo_club.glb:back" \
  --size odo_club=0.70 --tris odo_club=1500 | grep '^\[acc\]'
cd "$M"
cp "$W/acc/SB_Hero_odo_HD_albedo.jpg" "$W/tilt/"
node piece_tilt.mjs "$W/acc/SB_Hero_odo_HD.glb" "$W/tilt/SB_Hero_odo_HD.glb" spine_03 0 0 -0.18 0 1.5 --cap-wood --to spine_02   # accessory_attach now seats a back item on the back surface itself (wave R1), so no extra depth shift; 0.70 m, upright between the shoulder blades: slung across at 1.02 m its low end went through the left forearm in the walk (seventh review)
"$SYS_PY" - "$W/tilt/SB_Hero_odo_HD_albedo.jpg" <<'PYEOF'
# the club's moss (atlas right third) from lime to dull olive, as on his portrait
import sys, colorsys
from PIL import Image
im = Image.open(sys.argv[1]).convert("RGB"); px = im.load(); W, H = im.size
for y in range(H):
    for x in range(int(W * 0.667), W):
        r, g, b = px[x, y]; h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
        if 0.17 < h < 0.42 and s > 0.35 and v > 0.3:
            k = min(1.0, (s - 0.35) / 0.3)
            r2, g2, b2 = colorsys.hsv_to_rgb(h + (0.20 - h) * 0.5 * k, s * (1 - 0.45 * k), v * (1 - 0.35 * k))
            px[x, y] = (int(r2 * 255), int(g2 * 255), int(b2 * 255))
im.save(sys.argv[1], quality=90)
PYEOF
node skin_tone.mjs "$W/tilt/SB_Hero_odo_HD.glb" "$W/tilt/SB_Hero_odo_HD_albedo.jpg" "$W/tilt/SB_Hero_odo_HD_albedo.jpg" --bones upperarm_l,upperarm_r --pale 0.5
# portrait match (lead, 2026-12-05): his cream chest, belly and flanks take the warm tan of his arms and back (skin hues only)
node tex_fix.mjs "$W/tilt/SB_Hero_odo_HD.glb" "$W/tilt/SB_Hero_odo_HD_albedo.jpg" "$W/tilt/SB_Hero_odo_HD_albedo.jpg" "$P/odo_tex_fix.json" | tail -1
node compress-hd.mjs "$W/tilt" | tail -1
cp "$W/tilt/SB_Hero_odo_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/tilt/SB_Hero_odo_HD.glb" "$W/final/SB_Hero_odo_HD.glb" | tail -1
# the scowl from his card: one painted close-up of his face (closeup/face_paint.png from closeup/prompt_face.txt with
# artgen/gemini_edit.mjs, 0.04) projected onto his own UVs
mkdir -p "$W/paint"
node project_paint.mjs render odo "$W/paint" face=0,0,0,1.60,0.02,0.15 --glb "$W/final/SB_Hero_odo_HD.glb" --albedo "$W/final/SB_Hero_odo_HD_albedo.jpg" | tail -1
node project_paint.mjs bake odo "$W/paint" "face=$P/closeup/face_paint.png@3@Head,neck_01@80" --radius 16 --size 2048 --glb "$W/final/SB_Hero_odo_HD.glb" --albedo "$W/final/SB_Hero_odo_HD_albedo.jpg" | tail -1 | cut -c1-60
cp "$W/paint/SB_Hero_odo_HD_albedo.jpg" "$W/final/"
node solid_check.mjs "$W/final/SB_Hero_odo_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_odo_HD.glb" | grep TEAR
node prop_clearance.mjs "$W/final/SB_Hero_odo_HD.glb" --n 24 --min 3 | tail -1
echo "built $W/final/SB_Hero_odo_HD.glb"
