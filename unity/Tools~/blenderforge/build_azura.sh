#!/usr/bin/env bash
# Azura Deepstar, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05,
# regen worker A). Template: build_odo.sh.
#   bash build_azura.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/azura
# Steps:
#   1. p0_part fast path on the v2 body (bodice over leggings and boots: the generator's own mesh and paint, 9.4k tris, not
#      subdivided - the band counts the whole hero) and on the spear
#   2. i3d_prep -> i3d_rig (BATCH["azura"]: P0-body recipe, long hair graded onto spine_03)
#   3. accessory_attach: the star cape on back:chain (5 x 4 cape chains sb_20..24), the spear in the right hand, and a
#      procedural skirt from her cloth swatch (--skirt: closed two-layer ring on 8 x 3 skirt chains sb_0..7, 20-degree
#      front slit). The chains only move in the game (Core/Kit/SpringRigs.cs azura:cape / azura:skirt).
#   4. compress-hd, solid_check, tear_check. Result in WORK_DIR/final; heroes_hd, bake-maps, face-rig and colliders follow.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-$(command -v py || command -v python)}"   # a Python with numpy and Pillow
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/final"
( cd "$M" && node p0_part.mjs "$P/azura_body_v2.glb" "$W/p0/azura_body_v2.glb" --hero azura --tris 11000 | grep '^P0' )
# the spear and the mantle are modelled (round-1 art review): TRELLIS made the spear head an axe blade 40% of its length
# (spear_azura.py builds it to the spear concept; committed as azura_spear2.glb), and the cape had no front, no gold
# border and no star clasp, so she read bare-shouldered (mantle_azura.py: a capelet round the shoulders, star clasp).
# Both are closed solids by construction (P0 PASS, see 0, open 0), so no p0_part pass.
cp "$P/azura_spear2.glb" "$W/p0/azura_spear.glb"
"$PY" "$HERE/mantle_azura.py" -- "$W/p0/azura_mantle.glb" | grep '^\[mantle\]'
# the skirt cloth (round-2 art review: the generated satin swatch had lighting streaks painted in, read brighter than
# the bodice, and its trim tiled as uneven gold blocks): plain midnight cloth matched to the shipped bodice, soft
# vertical fold shading, one even gold hem band
"$SYS_PY" - "$W/p0/skirt_flat.png" <<'PYEOF'
import sys, numpy as np
from PIL import Image
N = 512; x = np.linspace(0, 1, N)[None, :]; y = np.linspace(0, 1, N)[:, None]
fold = 1 + 0.10 * np.cos(x * 2 * np.pi * 3) * (0.4 + 0.6 * y)          # three soft folds per tile, deeper toward the hem
a = np.array([17, 21, 48], np.float32)[None, None, :] * fold[..., None] * 1.0
b0 = int(N * 0.93); a[b0:] = np.array([205, 160, 60]); a[b0 - 3:b0] = np.array([120, 90, 30]); a[-3:] = np.array([120, 90, 30])
Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(sys.argv[1])
PYEOF
# the cape cloth toward the mantle's midnight (round-3 art review: the painted cape was brighter and bluer, 30,47,79
# against 18,25,49, and read as a second cloth): its blue cloth x0.62, the gold border and silver stars kept
"$SYS_PY" - "$P/azura_cape_cut.png" "$W/p0/cape_midnight.png" <<'PYEOF'
import sys, numpy as np
from PIL import Image
a = np.array(Image.open(sys.argv[1]).convert("RGBA")).astype(np.float32); r, g, b = a[..., 0], a[..., 1], a[..., 2]
cloth = (b > r * 1.25) & (b > g * 1.1) & (a[..., :3].max(-1) < 150)
a[cloth, :3] *= 0.62
Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(sys.argv[2])
PYEOF
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/azura_body_v2.glb" azura "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero azura --clean "$W/prep/azura_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
# --fwd: the mantle is seated from the neck joint, which the library trunk moved 7.4 cm forward (it left the cape)
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_azura_HD.glb" "$W/final" azura "$P/azura_cape.glb:back:chain" "$W/p0/azura_spear.glb:hand_r" \
  "$W/p0/azura_mantle.glb:mantle" --planar "azura_cape=$W/p0/cape_midnight.png" --size azura_mantle=0.52 --fwd azura_mantle=0.074 --tris azura_mantle=2000 \
  --size azura_spear=1.45 --grip azura_spear=0.2 --tris azura_spear=1500 --hem 0.3 \
  --skirt "$W/p0/skirt_flat.png" --skirt-top 1.12 --skirt-hem 0.52 --skirt-gap 8 --skirt-tuck 0.008 --skirt-back 0.055 \
  --skirt-k 8 --skirt-j 3 | grep '^\[acc\]'
cd "$M"
node compress-hd.mjs "$W/final" | tail -1
# the hand closes round what it holds with the hero's own fingers (hero-solids' fist_wrap.mjs)
node fist_wrap.mjs "$W/final/SB_Hero_azura_HD.glb" "$W/final/SB_Hero_azura_HD.glb" --knuckle 0.065 --shaft 0.014 --half 0.011 --stretch 1.6 --thumb-from 0.05 --thumb-below -0.01 --gather 0.4 --level 1 | tail -1
node fist_wrap.mjs "$W/final/SB_Hero_azura_HD.glb" --check | tail -1
node solid_check.mjs "$W/final/SB_Hero_azura_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_azura_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_azura_HD.glb"
# After heroes_hd (copy, lift_dark, compress-textures, bake-maps, face-rig): the face detail pass from the committed paint
# (artgen/sources/azura/closeup/face_paint.png, made by artgen/gemini_edit.mjs with closeup/prompt_face.txt). Radius 40 on
# the view: at the default 16 her dark smudged eye area stayed dark, since only finer detail comes from the paint.
#   node project_paint.mjs render azura OUT face=0,0,0,1.62,0.02,0.14
#   node project_paint.mjs bake azura OUT face=<sources>/closeup/face_paint.png@3@Head,neck_01@40 --radius 16 --size 2048
#   then OUT/SB_Hero_azura_HD_albedo.jpg through compress-textures.py into heroes_hd, bake-maps --force.
