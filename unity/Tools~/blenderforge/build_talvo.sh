#!/usr/bin/env bash
# Talvo Brassfang, hand rebuild of his coat, trousers, tail root and sabre on the shipped model (2026-12-13, owner answer
# "Rebuild by hand", no paid generation: he is an Epic). Patches the model as it shipped before this pass, in numpy:
#   bash build_talvo.sh SRC_DIR OUT_DIR
# SRC_DIR holds the pre-pass SB_Hero_talvo_HD.glb and its four maps (git show 3be38559:unity/Tools~/models/heroes_hd/...).
# coat skirt and old thigh tubes out, whole trousers in (talvo_coat) -> coat skirt as its own two-panel layer with a lining,
# gold-piped hem and front edges, back vent for the tail (talvo_skirt) -> steel sabre with a gold knuckle bow and a flame
# edge in place of the strip and flame lump (talvo_sabre) -> closed tail root (talvo_tail) -> flat soup normals for the game's weld (talvo_finish) -> stronger gold trim (gold_trim)
# Weights on the skirt hem are left for gear-physics' cloth chain.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
SRC="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; SPY="${SB_PY:-python3}"
O="$(wp "$2")"; mkdir -p "$O/w"; H=SB_Hero_talvo_HD
"$SPY" "$HERE/talvo_coat.py" "$SRC/$H.glb" "$O/w/t1.glb"
"$SPY" "$HERE/talvo_skirt.py" "$O/w/t1.glb" "$O/w/t2.glb" "$SRC" "$O"
"$SPY" "$HERE/talvo_sabre.py" "$O/w/t2.glb" "$O/w/t3.glb" "$O" "$O"
"$SPY" "$HERE/talvo_tail.py" "$O/w/t3.glb" "$O/w/t4.glb"
"$SPY" "$HERE/talvo_finish.py" "$O/w/t4.glb" "$O/w/t5.glb"
# skirt top tucked up under the jacket: no open shelf at the hip (gear-physics, real build 49169900581; positions only)
"$SPY" "$HERE/talvo_waist.py" "$O/w/t5.glb" "$O/$H.glb"
"$SPY" "$HERE/gold_trim.py" "$O/$H.glb" "$O/${H}_albedo.jpg" "$O/${H}_albedo.jpg" 0.5
# colours to the card (lead review of build 49169900581): scales lifted to orange-gold, coat warmed to black, trim pulled further
"$SPY" "$HERE/talvo_colour.py" "$O/${H}_albedo.jpg" "$O/${H}_albedo.jpg"
"$SPY" "$HERE/gold_trim.py" "$O/$H.glb" "$O/${H}_albedo.jpg" "$O/${H}_albedo.jpg" 0.8
echo "built $O/$H.glb (then: copy the GLB and maps to heroes_hd, python compress-textures.py heroes_hd)"
