#!/usr/bin/env bash
# Clemence Brightlens, built by hand from her card (2026-12-23, owner decision clemence-quote: $0, no generator). Free to rerun.
#   bash build_clemence.sh [WORK_DIR] [--cut]      SB_BPY = a python 3.11 with bpy 4.2, numpy, scipy and pillow
# sword and shield (clemence_parts) -> head, body and armour (clemence_blockout, _head, _armour) -> hidden faces (cut_hidden: about
# 10 minutes on 4 cores, only with --cut or when WORK_DIR has no seen.npz) -> one GLB on the game's skeleton (export_hero) -> phone
# sizes, AO and face -> her own clips (arm_clear). Run it from anywhere; it writes models/heroes_hd and models/ubc_anims.glb.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; H="$HERE/hand"; M="$HERE/../models"; PY="${SB_BPY:-python3}"; W="${1:-$(mktemp -d)}"; N=SB_Hero_clemence_HD
mkdir -p "$W/parts" "$W/a" "$W/out" "$W/final"
[ -f "$W/parts/clemence_shield.glb" ] || blender -b --python "$H/clemence_parts.py" -- "$W/parts"
if [ ! -f "$W/a/seen.npz" ] || [ "${2:-}" = "--cut" ]; then "$PY" "$H/clemence_armour.py" "$W/a" "$W/parts" --moves; "$PY" "$H/cut_hidden.py" "$W/a"; fi
"$PY" "$H/export_hero.py" clemence "$W/out" "$W/parts" --cut "$W/a/seen.npz"
rm -f "$W/final/"*; cp "$W/out/$N.glb" "$W/final/"
# colour at the full 2048, the other two maps at 1024: compress-textures would take the normal map down to 768 and lose the engraving
"$PY" - "$W/out/$N" "$W/final/$N" <<'PYEOF'
import sys; from PIL import Image; a, b = sys.argv[1:3]
Image.open(a + "_albedo.png").convert("RGB").save(b + "_albedo.jpg", quality=86, optimize=True, progressive=True, comment=b"sb-tex-v1")
Image.open(a + "_normal.png").convert("RGB").resize((1024, 1024), Image.LANCZOS).save(b + "_normal.jpg", quality=90, optimize=True, progressive=True, comment=b"sb-tex-v1")
Image.open(a + "_mat.png").convert("RGB").resize((1024, 1024), Image.BOX).save(b + "_mat.png", optimize=True)
PYEOF
cd "$M"; node compress-hd.mjs "$W/final" | tail -1
node zero-normals.mjs --fix "$W/final/$N.glb" | head -1
rm -f heroes_hd/${N}*; cp "$W/final/"* heroes_hd/
node bake-maps.mjs clemence --force --normal keep | tail -2
"$PY" "$HERE/ao_floor.py" heroes_hd/${N}_ao.jpg 135   # what the diamond and the plates cover in the bind pose showed as jagged dark patches
[ -n "${SKIP_FACE:-}" ] || node face-rig.mjs clemence
"$PY" "$H/arm_clear.py" "$W/out/$N.glb" "$H/clemence_arms.json" ubc_anims.glb
echo "built heroes_hd/$N.glb"
