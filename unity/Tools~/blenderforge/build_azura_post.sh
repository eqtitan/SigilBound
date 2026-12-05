#!/usr/bin/env bash
# Azura Deepstar, the steps after build_azura.sh (regen worker A, 2026-12-05): ship the built hero into heroes_hd and
# run every texture pass the reviews asked for, in order, from committed sources only.
#   bash build_azura_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_azura.sh wrote; result goes to heroes_hd)
# Steps:
#   1. lift_dark + compress-textures on a copy of the built albedo, copy GLB + albedo into heroes_hd, bake-maps, face-rig
#   2. face detail pass: the committed Gemini close-up (closeup/face_paint.png) projected onto her own UVs, view radius 40
#      (at the default 16 her dark smudged eye area stayed dark: only finer detail came from the paint)
#   3. bodice and boots from royal toward midnight blue (the body's blue texels in the left two thirds, x0.72), before
#      the crown is painted (its pale blue would count)
#   4. colour passes from the round-1 art review (hair_tone.py boxes, glTF space; heights read against face_rig.json's
#      eye line 1.638, not off a render's frame): the pale forehead patch -> her skin FIRST (central box, front), then the
#      crown -> pale blue crystal (boxes that stop at the forehead top in front), then the grey-lilac streaks in the hair
#      at both temples -> black. The crown is fused into the head mesh and its UV chart runs into the face's, so it is
#      chosen by position; moving its charts (uv_regrow) shrank the face's texels and blurred her eyes.
#   5. compress-textures, bake-maps --force
# (The star cape needs no pass: build_azura.sh maps it straight onto its painted cut-out, --planar.)
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-$(command -v py || command -v python)}"   # a Python with numpy and Pillow
cd "$M"
H=heroes_hd/SB_Hero_azura_HD_albedo.jpg; G=heroes_hd/SB_Hero_azura_HD.glb
# 1 (on a copy: WORK_DIR/final stays as build_azura.sh left it, so this script can run again)
rm -rf "$W/ship"; mkdir -p "$W/ship"; cp "$W/final/SB_Hero_azura_HD.glb" "$W/final/SB_Hero_azura_HD_albedo.jpg" "$W/ship/"
"$PY" ../blenderforge/lift_dark.py "$W/ship/SB_Hero_azura_HD_albedo.jpg" 2>&1 | tail -1
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f heroes_hd/SB_Hero_azura_HD*
cp "$W/ship/SB_Hero_azura_HD.glb" "$W/ship/SB_Hero_azura_HD_albedo.jpg" heroes_hd/
node bake-maps.mjs azura 2>&1 | tail -1
node face-rig.mjs azura 2>&1 | tail -1
# 2
mkdir -p "$W/face"
node project_paint.mjs render azura "$W/face" face=0,0,0,1.62,0.02,0.14 | tail -1
node project_paint.mjs bake azura "$W/face" "face=$P/closeup/face_paint.png@3@Head,neck_01@40" --radius 16 --size 2048 | tail -1
cp "$W/face/SB_Hero_azura_HD_albedo.jpg" "$H"
# 3 (before the crown pass: its pale blue would count as body blue)
"$SYS_PY" - "$H" <<'PYEOF'
import sys, numpy as np
from PIL import Image
f = sys.argv[1]; a = np.array(Image.open(f).convert("RGB")).astype(np.float32); W = a.shape[1]
r, g, b = a[..., 0], a[..., 1], a[..., 2]; mx = a.max(-1); sat = (mx - a.min(-1)) / np.maximum(mx, 1)
blue = (b > 1.3 * r) & (b > 1.15 * g) & (sat > 0.3); blue[:, int(W * 2 / 3):] = False   # the body only, not the parts
a[blue] *= 0.72
Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(f, quality=95); print("[midnight] %d body texels darkened" % blue.sum())
PYEOF
# 4
"$PY" ../blenderforge/hair_tone.py -- "$G" "$H" "$H" -0.08,0.08,1.615,1.698,0.03,0.2   --dull 0.3 --vlo 0.45 --vhi 1.01 --colour 214,170,140 --lo 0.85 --hi 1.05 2>&1 | grep hair_tone
"$PY" ../blenderforge/hair_tone.py -- "$G" "$H" "$H" -0.2,0.2,1.665,1.9,-0.2,0.03 -0.2,-0.08,1.672,1.9,0.03,0.2   0.08,0.2,1.672,1.9,0.03,0.2 -0.08,0.08,1.698,1.9,0.03,0.2   --dull 0.3 --vlo 0.3 --vhi 1.01 --colour 150,200,236 --lo 0.7 --hi 1.15 2>&1 | grep hair_tone
"$PY" ../blenderforge/hair_tone.py -- "$G" "$H" "$H" 0.03,0.14,1.45,1.70,-0.08,0.09 -0.14,-0.03,1.45,1.70,-0.08,0.09   --bones Head,neck_01,spine_03 --dull 0.3 --vlo 0.25 --vhi 1.01 --colour 24,22,30 --lo 0.8 --hi 1.5 2>&1 | grep hair_tone
# 5
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs azura --force 2>&1 | tail -1
echo "shipped $G"
