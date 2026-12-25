#!/usr/bin/env bash
# Edda Ashoath, the Ash-Oath Warden, built from the owner's 18 pictures (2026-12-25): $0, no generator. Free to rerun, about 10 minutes.
#   bash build_edda.sh [WORK_DIR]      SB_BPY = a python 3.11 with bpy 4.2, numpy, scipy, pillow and scikit-image
#   MH = the "data" folder of MakeHuman's source (CC0): codeload.github.com/makehumancommunity/makehuman
# the approved sculpt (hand/edda/sculpt) -> light armour, head and solid braid on the game's skeleton (low, head) -> what no camera sees is
# cut and the rest lightened (cull) -> the sculpt painted onto the light model's sheet (bake) -> one GLB (export) -> phone sizes and AO.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; E="$HERE/hand/edda"; M="$HERE/../models"; PY="${SB_BPY:-python3}"; export EDDA_W="${1:-$(mktemp -d)}"; N=SB_Hero_edda_HD
mkdir -p "$EDDA_W/out" "$EDDA_W/final"; cd "$EDDA_W"
if [ -z "${SHIP_ONLY:-}" ]; then
  [ -f geo2.pkl ] || "$PY" "$E/sculpt/geo.py"
  [ -f braid.pkl ] || "$PY" "$E/sculpt/hair.py"
  "$PY" "$E/low.py"; "$PY" "$E/head.py"; "$PY" "$E/cull.py" 15000; "$PY" "$E/bake.py" 4096 5; "$PY" "$E/export.py" "$EDDA_W/out"
fi
rm -f final/*; cp "out/$N.glb" final/
"$PY" - "out/$N" "final/$N" <<'PYEOF'
import sys; from PIL import Image; a, b = sys.argv[1:3]; op = lambda n: Image.open(a + n).convert("RGB")
op("_albedo.png").save(b + "_albedo.jpg", quality=88, optimize=True, progressive=True, comment=b"sb-tex-v1")
op("_normal.png").resize((1024, 1024), Image.LANCZOS).save(b + "_normal.jpg", quality=90, optimize=True, progressive=True, comment=b"sb-tex-v1")
op("_mat.png").resize((512, 512), Image.BOX).save(b + "_mat.png", optimize=True)
PYEOF
cd "$M"; node compress-hd.mjs "$EDDA_W/final" | tail -1
node zero-normals.mjs --fix "$EDDA_W/final/$N.glb" | head -1
rm -f heroes_hd/${N}*; cp "$EDDA_W/final/"* heroes_hd/
node bake-maps.mjs edda --force --normal keep | tail -2
"$PY" "$HERE/ao_floor.py" heroes_hd/${N}_ao.jpg 120
[ -n "${SKIP_CLIPS:-}" ] || "$PY" "$HERE/hand/arm_clear.py" "$EDDA_W/out/$N.glb" "$HERE/hand/edda_arms.json" ubc_anims.glb
echo "built heroes_hd/$N.glb"
