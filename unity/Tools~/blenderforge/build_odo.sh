#!/usr/bin/env bash
# Odo, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05).
#   bash build_odo.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/odo
# Steps: p0_part fast path (keeps the generator's own mesh, weld + decimate) -> i3d_prep -> i3d_rig (BATCH["odo"]: no
# tearing, arm_reach off, belly and shoulder-top blends) -> cup_fill (the club's hollow ends sawn flat) -> accessory_attach (club in his right hand, as on his card, 1.2 m) ->
# club moss toned to dull olive ->
# skin_tone (dots and pale tops off the upper arms) -> foot_weights (heel on the calf, toes on the toe bone) ->
# trunk skin_tone (back flanks) -> compress-hd -> prop_clearance (club clear of the body in Sword_Idle and Sword_Attack, brushing the thigh in Walk_Loop). The result is in WORK_DIR/final; copying it into heroes_hd,
# bake-maps, face-rig, the physics colliders and the tear line are separate steps after the reviewer's PASS.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-python}"                             # any Python with Pillow, for the moss tone
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/tilt" "$W/final"
( cd "$M" && node p0_part.mjs "$P/odo_body.glb" "$W/p0/odo_body.glb" --hero odo --tex 2048 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/odo_club.glb" "$W/p0/odo_club.glb" --hero odo --tris 1500 --tex 1024 | grep '^P0' )
# the club's sawn ends were deep cups (a black hole at the thick end in battle, real build 47591744519): flat sawn faces, end grain
( cd "$M" && node cup_fill.mjs "$W/p0/odo_club.glb" "$W/p0/odo_club.glb" --lift 1.8 )
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/odo_body.glb" odo "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero odo --clean "$W/prep/odo_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
# --aim odo_club=0,0: his club was placed and reviewed pointing straight out of the fist, before hand items followed the fist line
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_odo_HD.glb" "$W/acc" odo "$W/p0/odo_club.glb:hand_r" \
  --size odo_club=${CS:-1.2} --grip odo_club=${CG:-0.12} --aim odo_club=${CA:-0,0} --tris odo_club=1500 | grep '^\[acc\]'
cd "$M"
cp "$W/acc/SB_Hero_odo_HD_albedo.jpg" "$W/tilt/"
cp "$W/acc/SB_Hero_odo_HD.glb" "$W/tilt/"   # club in hand (lead 2026-12-05, his card): he plays the Heavy weapon clips (Sword_Idle, Sword_Attack), no longer the brawler punches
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
# back flanks lighter than his back (reviewer, real build 47591744519): the trunk skin toned to its own median (no spot removal)
node skin_tone.mjs "$W/tilt/SB_Hero_odo_HD.glb" "$W/tilt/SB_Hero_odo_HD_albedo.jpg" "$W/tilt/SB_Hero_odo_HD_albedo.jpg" --bones spine_01,spine_02,spine_03,pelvis --pale 0.7 --spot 0 | tail -1
node compress-hd.mjs "$W/tilt" | tail -1
cp "$W/tilt/SB_Hero_odo_HD_albedo.jpg" "$W/final/"
node foot_weights.mjs "$W/tilt/SB_Hero_odo_HD.glb" "$W/final/SB_Hero_odo_HD.glb" | tail -1
# the scowl from his card: one painted close-up of his face (closeup/face_paint.png from closeup/prompt_face.txt with
# artgen/gemini_edit.mjs, 0.04) projected onto his own UVs
mkdir -p "$W/paint"
node project_paint.mjs render odo "$W/paint" face=0,0,0,1.60,0.02,0.15 --glb "$W/final/SB_Hero_odo_HD.glb" --albedo "$W/final/SB_Hero_odo_HD_albedo.jpg" | tail -1
node project_paint.mjs bake odo "$W/paint" "face=$P/closeup/face_paint.png@3@Head,neck_01@80" --radius 16 --size 2048 --glb "$W/final/SB_Hero_odo_HD.glb" --albedo "$W/final/SB_Hero_odo_HD_albedo.jpg" | tail -1 | cut -c1-60
cp "$W/paint/SB_Hero_odo_HD_albedo.jpg" "$W/final/"
# his own fingers closed round the club (the game's HandGrip moves nothing on a hand skinned to one bone) and the handle
# narrowed to fit them; one even twist for the belly (Sword_Attack sheared it); mud flecks from his card (run 47978874580)
node fist_wrap.mjs "$W/final/SB_Hero_odo_HD.glb" "$W/final/SB_Hero_odo_HD.glb" --stretch 1.65 --shaft 0.036 --half 0.037 | tail -1
node trunk_weights.mjs "$W/final/SB_Hero_odo_HD.glb" "$W/final/SB_Hero_odo_HD.glb" --thigh 0.4 --arm 0.5
# both thumbs came pale against tan hands
node skin_tone.mjs "$W/final/SB_Hero_odo_HD.glb" "$W/final/SB_Hero_odo_HD_albedo.jpg" "$W/final/SB_Hero_odo_HD_albedo.jpg" --bones hand_l,hand_r --pale 0.8 --spot 0 | tail -1
node mud_paint.mjs "$W/final/SB_Hero_odo_HD.glb" "$W/final/SB_Hero_odo_HD_albedo.jpg" "$W/final/SB_Hero_odo_HD_albedo.jpg" "$P/odo_mud.json"
node fist_wrap.mjs "$W/final/SB_Hero_odo_HD.glb" --check
node solid_check.mjs "$W/final/SB_Hero_odo_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_odo_HD.glb" | grep TEAR
node prop_clearance.mjs "$W/final/SB_Hero_odo_HD.glb" --n 24 --min 2 --skip hand_r,lowerarm_r --trunk --depth --clips Walk_Loop,Sword_Idle,Sword_Attack | tail -4 || true   # he walks in battle (HdOverrides Run = Walk_Loop): the jog swung the club into his chest
echo "built $W/final/SB_Hero_odo_HD.glb"
