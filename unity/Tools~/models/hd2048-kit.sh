#!/usr/bin/env bash
# Sharper hero art for a KIT hero, start to finish (needs Blender 4.2+ on PATH or BLENDER=path):
#   bash hd2048-kit.sh <heroId> [workDir]
# 1. rebuilds the hero from the kit with a 2048 px bake (blenderforge/ubc.py --tex 2048),
# 2. moves that bake onto the SHIPPED model's UV layout (blenderforge/hd2048_transfer.py),
# 3. builds the 2048 map and the manifest (hd2048-make.mjs; refuses a map that is not visibly sharper).
# The hero needs a recipe in hd2048.json: { "regions": [ { "name": "atlas", "rect": [0, 0, W, H], "src": "work:<id>_transfer.png", "perPixel": true } ] }
set -euo pipefail
ID="$1"; HERE="$(cd "$(dirname "$0")" && pwd)"; W="${2:-$(mktemp -d)}"; mkdir -p "$W"
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
B="${BLENDER:-blender}"; command -v "$B" >/dev/null 2>&1 || B="/c/Program Files/Blender Foundation/Blender 4.2/blender.exe"
DESIGN=""; for f in new_heroes.json concepts.json; do
  if grep -q "\"id\": *\"$ID\"" "$HERE/../../../docs/sigilbound/concepts/$f" 2>/dev/null; then DESIGN="$HERE/../../../docs/sigilbound/concepts/$f"; fi
done
[ -n "$DESIGN" ] || { echo "$ID: no design in docs/sigilbound/concepts (not a kit hero?)"; exit 1; }
"$B" --background --python "$(wp "$HERE/../blenderforge/ubc.py")" -- --design "$(wp "$DESIGN")" --hero "$ID" --out "$(wp "$W")" --tex 2048 2>&1 | grep -E "^\[ubc\] $ID|Error" || true
[ -f "$W/SB_Hero_${ID}_HD.glb" ] || { echo "$ID: the kit build wrote no model"; exit 1; }
"$B" --background --python "$(wp "$HERE/../blenderforge/hd2048_transfer.py")" -- "$(wp "$W/SB_Hero_${ID}_HD.glb")" "$(wp "$W/SB_Hero_${ID}_HD_albedo.png")" \
  "$(wp "$HERE/heroes_hd/SB_Hero_${ID}_HD.glb")" "$(wp "$W/${ID}_transfer.png")" 2048 2>&1 | grep -E "^\[transfer\]|Error" || true
cd "$HERE" && node hd2048-make.mjs "$ID" --work "$(wp "$W")" --preview "$(wp "$W")"
