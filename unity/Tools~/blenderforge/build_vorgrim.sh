#!/usr/bin/env bash
# Rebuilds Vorgrim Ashscale's shipped HD model from his raw TRELLIS parts (owner option B, 2026-12-13, L307, L308): a cape-less,
# tail-less, weaponless base body from his portrait, his greatsword and his concept cape, all in artgen/sources/vorgrim.
# vorgrim_sword.glb is the TRELLIS sword turned point-up (y, z negated), as accessory_attach expects.
#   bash build_vorgrim.sh ../artgen/sources/vorgrim [WORK_DIR]      (run from unity/Tools~/blenderforge)
# Steps: i3d_prep (TRELLIS returned him turned: I3D_TURN=-35) -> i3d_rig (BATCH["vorgrim_acc"]) -> mesh_fix islands -> accessory_attach (sword
# rigid in hand_r, cape on chains sb_20..24 x 4, procedural tail sb_30_*) -> compress-hd -> compress-textures -> heroes_hd
# -> tail_cap -> bake-maps -> face-rig. Blender: bpyenv, or BLENDER=path/to/blender.exe (needs Pillow on PYTHONPATH).
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"
if [ -n "${BLENDER:-}" ]; then RUN() { "$BLENDER" -b --python-use-system-env --python-exit-code 1 --python "$1" -- "${@:2}"; }
else PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"; RUN() { "$PY" "$1" -- "${@:2}"; }; fi
W="$(wp "${2:-$(mktemp -d)}")"; rm -rf "$W"; mkdir -p "$W/prep" "$W/rig" "$W/acc"
I3D_TURN=-35 RUN "$HERE/i3d_prep.py" "$P/vorgrim_body.glb" vorgrim_acc "$W/prep" | grep '^\[prep\]'
RUN "$HERE/i3d_rig.py" --hero vorgrim_acc --clean "$W/prep/vorgrim_acc_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
RUN "$HERE/mesh_fix.py" "$W/rig/SB_Hero_vorgrim_acc_HD.glb" "$W/rig/SB_Hero_vorgrim_acc_HD.glb" | grep -i "island\|removed" || true   # the torn pauldron-spike specks (tear_check float)
RUN "$HERE/accessory_attach.py" "$W/rig/SB_Hero_vorgrim_acc_HD.glb" "$W/acc" vorgrim \
  "$P/vorgrim_sword.glb:hand_r" "$P/vorgrim_cape.glb:back:chain" \
  --size vorgrim_sword=1.15 --grip vorgrim_sword=0.18 --tris vorgrim_sword=1800 --hem 0.0 --cape-std --chains 6 --cape-slit 0.95 --cape-cliff 0.12 --cape-fill 6 --back-x 0.14 --cape-w 0.50 --cape-clear 0.022 --cape-hug 0.10 --flare 0.35 --bones 5 --tail 150,32,34 --tail-r 0.10,0.03 --tail-len 0.84 --tail-bones 5 --tail-sweep 0.6 --tail-side 0.15 | grep '^\[acc\]'
cd "$HERE/../models"
node compress-hd.mjs "$W/acc" | tail -1
PYTHONPATH= "${SYSPY:-python}" compress-textures.py "$W/acc" | tail -1
cp "$W/acc/SB_Hero_vorgrim_HD.glb" "$W/acc/SB_Hero_vorgrim_HD_albedo.jpg" "$W/acc/SB_Hero_vorgrim_HD_glow.png" heroes_hd/
node tail_cap.mjs vorgrim | tail -1   # accessory_attach's two-face root cap does not survive the clean-up: close the tube end (L460)
rm -f heroes_hd/SB_Hero_vorgrim_HD_normal.jpg heroes_hd/SB_Hero_vorgrim_HD_ao.jpg
node bake-maps.mjs vorgrim | tail -1
node face-rig.mjs vorgrim | tail -1
