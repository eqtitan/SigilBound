#!/usr/bin/env bash
# Magister Fabian Orrery, rebuilt from his v4 body without new generation (regen worker A, 2026-12-11). Template: build_wynn.sh.
#   bash build_fabian.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/fabian
# Steps:
#   1. i3d_prep on the committed P0 body (p0/fabian_body_v4.glb)
#   2. outer_skin.py: the jacket is two walls a few cm apart; the hidden one is taken out (it came through the flanks in motion)
#   3. part_head.py: head, hair and beard cut free of the collar along the crease, both sides closed
#   4. i3d_rig (BATCH["fabian"])
#   5. the orrery, floating by his left shoulder as in the portrait, on its own bone
#   6. compress-hd and the checks. Result in WORK_DIR/final; build_fabian_post.sh ships it.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
W="${2:-$(mktemp -d)}"; mkdir -p "$W/prep" "$W/rig" "$W/acc" "$W/t1" "$W/final"; W="$(wp "$(cd "$W" && pwd)")"
"$PY" "$HERE/i3d_prep.py" -- "$P/p0/fabian_body_v4.glb" fabian "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/outer_skin.py" -- "$W/prep/fabian_clean.blend" "$W/prep/fabian_outer.blend" --share 0.15 | grep '^\[outer\]' | tail -1
"$PY" "$HERE/part_head.py" -- "$W/prep/fabian_outer.blend" "$W/prep/fabian_parted.blend" --zmin 1.05 \
  --head=-0.4,0.4,-0.5,0.5,1.58,2 --head=-0.08,0.08,-0.5,-0.22,1.22,1.6 --head=-0.1,0.1,0.28,0.5,1.36,1.6 | grep '^\[head\]'
"$PY" "$HERE/i3d_rig.py" -- --hero fabian --clean "$W/prep/fabian_parted.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_fabian_HD.glb" "$W/acc" fabian "$P/p0/fabian_orrery.glb:head_top" \
  --size fabian_orrery=${ORB_SIZE:-0.42} --tris fabian_orrery=${ORB_TRIS:-2600} | grep '^\[acc\]'
cd "$M"
cp "$W/acc/SB_Hero_fabian_HD_albedo.jpg" "$W/final/"
node piece_tilt.mjs "$W/acc/SB_Hero_fabian_HD.glb" "$W/t1/t2.glb" Head 0 ${ORB:-0.56 -0.22 -0.42} --to spine_03 | tail -1
node acc_bone.mjs "$W/t1/t2.glb" "$W/final/SB_Hero_fabian_HD.glb" spine_03 acc_orrery bottom | tail -1
node compress-hd.mjs "$W/final" | tail -1
node solid_check.mjs "$W/final/SB_Hero_fabian_HD.glb" | cut -c1-120
node tear_check.mjs "$W/final/SB_Hero_fabian_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_fabian_HD.glb"
