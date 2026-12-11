#!/usr/bin/env bash
# Ilsabet Cometheart, REGENERATED from her portrait (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, regen worker A, 2026-12-11).
#   bash build_ilsabet.sh SOURCES_DIR WORK_DIR      SOURCES_DIR = unity/Tools~/artgen/sources/ilsabet; then build_ilsabet_post.sh
# Only the body is generated. Flail, shoulder rims, chest gem and hip cloth are modelled in code (parts_ilsabet.py, cloth_ilsabet.py).
#   1. p0_part on the body (TRELLIS seed 21 faces front already: --yaw 0), i3d_prep, i3d_rig (BATCH["ilsabet"])
#   2. the armour to the card's blackened steel (the concept was lightened for TRELLIS)
#   3. the parts, fitted on the rigged body; accessory_attach: flail in the closed right fist (--palm: the fist's own middle), its chain and ball on 4 spring bones (:swing), rims and gem
#      `fitted`, red cloth as a front and a back panel on 3 x 4 skirt chains each
#   4. compress-hd, solid_check, tear_check. Result in WORK_DIR/final.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-$(command -v py || command -v python)}"   # a Python with numpy and Pillow
mkdir -p "$2"; W="$(wp "$(cd "$2" && pwd)")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/parts" "$W/final"
# 1
( cd "$M" && node p0_part.mjs "$P/ilsabet_body.glb" "$W/p0/ilsabet_body.glb" --hero ilsabet --yaw 0 2>/dev/null | grep '^P0' )
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/ilsabet_body.glb" ilsabet "$W/prep" 2>&1 | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero ilsabet --clean "$W/prep/ilsabet_clean.blend" --out "$W/rig" 2>&1 | grep '^\[i3d\]'
# 2
"$SYS_PY" - "$W/rig/SB_Hero_ilsabet_HD_albedo.jpg" <<'PYEOF'
import sys, numpy as np
from PIL import Image
f = sys.argv[1]; a = np.asarray(Image.open(f).convert("RGB")).astype(np.float32); mx = a.max(-1); s = (mx - a.min(-1)) / np.maximum(mx, 1)
warm = np.clip((a[..., 0] - a[..., 2]) / np.maximum(mx, 1) / .30, 0, 1)          # skin, bronze edges: kept
steel = np.clip(1 - warm, 0, 1)[..., None]; l = a.mean(-1, keepdims=True)
dark = (l * .55 + a * .45) * np.array([.80, .755, .735])                            # less blue, a third darker
Image.fromarray((a * (1 - steel) + dark * steel).clip(0, 255).astype(np.uint8)).save(f, quality=95); print("[steel] blackened, median", np.median(a).round(), "->", np.median(dark).round())
PYEOF
# 3
"$SYS_PY" "$HERE/cloth_ilsabet.py" "$W/parts/cloth.png"
"$PY" "$HERE/parts_ilsabet.py" -- "$W/rig/SB_Hero_ilsabet_HD.glb" "$W/parts" 2>&1 | grep '^\[parts\]'
# the generated orange glare round the old gem, after its place was measured
"$PY" "$HERE/spot_tone.py" -- "$W/rig/SB_Hero_ilsabet_HD.glb" "$W/rig/SB_Hero_ilsabet_HD_albedo.jpg" "$W/rig/SB_Hero_ilsabet_HD_albedo.jpg" "-0.05,0.05,1.43,1.56,0.09,0.3:any:54,52,49:0.5" "-0.035,0.035,1.09,1.15,-0.3,-0.05:any:60,58,55:0.2" --umax 1.0 2>&1 | grep '^\[spot\]'
( cd "$HERE" && "$PY" accessory_attach.py -- "$W/rig/SB_Hero_ilsabet_HD.glb" "$W/final" ilsabet "$W/parts/ilsabet_flail.glb:hand_r:swing" "$W/parts/ilsabet_plate.glb:fitted" \
  --size ilsabet_flail=0.758 --grip ilsabet_flail=0.8892 --tris ilsabet_flail=3000 --palm ilsabet_flail=0.043,-0.004 --swing ilsabet_flail=0.453,0.082,4 \
  --skirt "$W/parts/cloth.png" --skirt-panels 64,64 --skirt-top 1.12 --skirt-hem 0.42 --skirt-tuck 0.004 --skirt-flare 1.1 --skirt-k 3 --skirt-j 4 --skirt-tiles 1 --skirt-ragged 0.045 2>&1 | grep '^\[acc\]' )
# 4
cd "$M"; node compress-hd.mjs "$W/final" | tail -1
node solid_check.mjs "$W/final/SB_Hero_ilsabet_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_ilsabet_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_ilsabet_HD.glb"
