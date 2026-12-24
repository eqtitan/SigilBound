#!/usr/bin/env bash
# Gorrum Slagheart, built by hand from his card (2026-12-24, owner decision four-heroes-route: $0, no generator). Free to rerun.
#   bash build_gorrum.sh [WORK_DIR]      SB_BPY = a python 3.11 with bpy 4.2, numpy, scipy and pillow
# all of him as formula plates (hand/gorrum_armour) -> one GLB on the game's skeleton (hand/export_hero) -> phone sizes and AO.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; H="$HERE/hand"; M="$HERE/../models"; PY="${SB_BPY:-python3}"; W="${1:-$(mktemp -d)}"; N=SB_Hero_gorrum_HD
mkdir -p "$W/out" "$W/final"
"$PY" "$H/export_hero.py" gorrum "$W/out" none --size 2048
rm -f "$W/final/"*; cp "$W/out/$N.glb" "$W/final/"
"$PY" - "$W/out/$N" "$W/final/$N" <<'PYEOF'
import sys; from PIL import Image; a, b = sys.argv[1:3]; op = lambda n: Image.open(a + n).convert("RGB")
op("_albedo.png").resize((1024, 1024), Image.LANCZOS).save(b + "_albedo.jpg", quality=88, optimize=True, progressive=True, comment=b"sb-tex-v1")
op("_normal.png").resize((1024, 1024), Image.LANCZOS).save(b + "_normal.jpg", quality=88, optimize=True, progressive=True, comment=b"sb-tex-v1")
op("_mat.png").resize((512, 512), Image.BOX).save(b + "_mat.png", optimize=True); op("_glow.png").resize((512, 512), Image.LANCZOS).save(b + "_glow.png", optimize=True)
PYEOF
cd "$M"; node compress-hd.mjs "$W/final" | tail -1
node zero-normals.mjs --fix "$W/final/$N.glb" | head -1
rm -f heroes_hd/${N}*; cp "$W/final/"* heroes_hd/
node bake-maps.mjs gorrum --force --normal keep | tail -2
"$PY" "$HERE/ao_floor.py" heroes_hd/${N}_ao.jpg 120
[ -n "${SKIP_CLIPS:-}" ] || "$PY" "$H/arm_clear.py" "$W/out/$N.glb" "$H/gorrum_arms.json" ubc_anims.glb
echo "built heroes_hd/$N.glb"
