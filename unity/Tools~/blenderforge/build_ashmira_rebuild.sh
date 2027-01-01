#!/usr/bin/env bash
# Ashmira Emberseed, rebuilt in code (2026-12-24, $0, no generator): her ordinary model and her close-up model from the same parts.
#   bash build_ashmira_rebuild.sh [WORK_DIR]      SB_BPY = a python 3.11 with bpy 4.2, numpy, scipy and pillow; about 15 minutes
# body, face and the suit's layers on the library body, fitted to her close-up painting (base, body) -> folds of gloves, boots and suit as simulated
# cloth, pressed back into the body (folds, body again) -> cloak (cloth) -> hair, horns, boots, eyes, mouth and
# props (geo) -> one painted sheet (paint, suit, face) -> AO -> export with a hand closed on each prop (hands) and the face shapes (morph).
# Her pomegranate and seed-blade meshes are still the first build's: they are taken from the model main had before this rebuild.
# build_ashmira.sh is that first build; don't run it over this one.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; H="$HERE/hand/ashmira"; PY="${SB_BPY:-python3}"; W="${1:-$(mktemp -d)}"; mkdir -p "$W/bt"
git -C "$HERE" show 2b250aa19419854dfc6331668d90c4f59dd244a3:unity/Tools~/models/heroes_hd/SB_Hero_ashmira_HD.glb > "$W/before.glb"
cd "$W"; cc -O2 -shared -fPIC -o ras.so "$H/ras.c" -lm
for s in body folds body cloth geo paint ao; do echo "== $s"; "$PY" "$H/$s.py"; done
"$PY" "$H/export.py" CU.glb model.pkl 365000   # her close-up model
BATTLE=1 "$PY" "$H/geo.py"
"$PY" "$H/export.py" BT.glb model_b.pkl 29900     # the ordinary model, inside the Mythical band
"$PY" "$H/ship.py"                                # heroes_hd/ and heroes_cu/, then: node prepare-models.mjs
SB_PY="$PY" bash "$HERE/build_ashmira_hair.sh"   # her long hair, in place of the shoulder-length one (2027-01-01)
