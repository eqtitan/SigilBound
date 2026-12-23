#!/usr/bin/env bash
# Rebuilds Vorgrim Ashscale's shipped HD model (body regenerated from his card, owner decision 2026-12-21; the regen-a recipe).
#   bash build_vorgrim.sh ../artgen/sources/vorgrim [WORK_DIR]      (run from unity/Tools~/blenderforge)
# Inputs in artgen/sources/vorgrim: v3/vorgrim_body_p0.glb (the TRELLIS-2 body of v3/vorgrim_body_a2_clean.png, cleaned with
# hi_clean_vorgrim.py and remeshed with `node ../models/p0_part.mjs HI.glb OUT.glb --hero vorgrim --remesh --tris 16800 --tex 2048`),
# v3/cam_body.npy and cam_head.npy (camfit_vorgrim.py), and the 2026-12-13 parts: vorgrim_sword.glb (point up), vorgrim_cape.glb
# with cape_cutout.png. Steps: i3d_prep -> i3d_rig (i3d_landmarks_hero_vorgrim.py) -> paint_vorgrim (concept projected on the
# front, game-light grade, glow and metal maps) -> accessory_attach (sword rigid in hand_r, cape on chains sb_20..25 x 5 as a
# 36x41 sheet, its hem cut along the painting, so the whole hero stays inside the Legendary band, procedural tail sb_30_*) -> atlas_maps_vorgrim -> compress-hd
# -> compress-textures -> heroes_hd -> tail_cap -> forearm_twist -> bake-maps.
# Blender: bpyenv, or BLENDER=path/to/blender.exe (needs Pillow on PYTHONPATH). SYSPY = a python with numpy, scipy and Pillow.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; V="$P/v3"; SYSPY="${SYSPY:-python}"
if [ -n "${BLENDER:-}" ]; then RUN() { "$BLENDER" -b --python-use-system-env --python-exit-code 1 --python "$1" -- "${@:2}"; }
else PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"; RUN() { "$PY" "$1" -- "${@:2}"; }; fi
W="$(wp "${2:-$(mktemp -d)}")"; rm -rf "$W"; mkdir -p "$W/prep" "$W/rig" "$W/paint" "$W/acc"
RUN "$HERE/i3d_prep.py" "$V/vorgrim_body_p0.glb" vorgrim "$W/prep" | grep '^\[prep\]'
RUN "$HERE/i3d_rig.py" --hero vorgrim --clean "$W/prep/vorgrim_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
PYTHONPATH= $SYSPY "$HERE/paint_vorgrim.py" "$V/vorgrim_body_p0.glb" "$V/vorgrim_body_a2_clean.png" "$V/cam_body.npy" "$W/paint" "$V/cam_head.npy" | grep '^\[paint\]'
cp "$W/paint/body_albedo.jpg" "$W/rig/SB_Hero_vorgrim_HD_albedo.jpg"; cp "$W/paint/body_glow.png" "$W/rig/SB_Hero_vorgrim_HD_glow.png"
# --tail: the head scales' median colour as paint_vorgrim prints it. No --cape-slit: the slit read as a black line down the cape, and
# the tail no longer needs it: --tail-path runs it out of the body, down close under the cape and out below the hem (L513, L514).
# --size 1.12: at 1.15 the point went 3 cm into the floor in the lunge
RUN "$HERE/accessory_attach.py" "$W/rig/SB_Hero_vorgrim_HD.glb" "$W/acc" vorgrim \
  "$P/vorgrim_sword.glb:hand_r" "$P/vorgrim_cape.glb:back:chain" \
  --size vorgrim_sword=1.12 --grip vorgrim_sword=0.18 --tris vorgrim_sword=1700 --hem 0.0 --cape-std --chains 6 --cape-cliff 0.12 --cape-fill 6 --back-x 0.14 --cape-w 0.50 --cape-clear 0.022 --cape-hug 0.10 --yoke-seat --flare 0.35 --bones 5 \
  --cape-grid 36x41 --planar "vorgrim_cape=$P/cape_cutout.png" --planar-hem 0.28 \
  --tail 87,35,31 --tail-r 0.08,0.02 --tail-bones 7 \
  --tail-path "0,-0.13,0.05;0,-0.02,0;0.01,0.045,-0.12;0.02,0.03,-0.26;0.04,0.07,-0.39;0.08,0.18,-0.48;0.13,0.32,-0.51" | grep '^\[acc\]'
PYTHONPATH= $SYSPY "$HERE/atlas_maps_vorgrim.py" "$W/acc" "$W/paint/body_mat.png" 87,35,31
cd "$HERE/../models"
node compress-hd.mjs "$W/acc" | tail -1
PYTHONPATH= $SYSPY compress-textures.py "$W/acc" | tail -1
rm -f heroes_hd/SB_Hero_vorgrim_HD.glb heroes_hd/SB_Hero_vorgrim_HD_*
cp "$W/acc/SB_Hero_vorgrim_HD.glb" "$W/acc/SB_Hero_vorgrim_HD_albedo.jpg" "$W/acc/SB_Hero_vorgrim_HD_glow.png" "$W/acc/SB_Hero_vorgrim_HD_mat.png" heroes_hd/
node tail_cap.mjs vorgrim | tail -1   # accessory_attach's two-face root cap does not survive the clean-up: close the tube end (L507)
node forearm_twist.mjs vorgrim | tail -1   # the shared strike rolls his forearm: without twist bones the right elbow narrowed to a neck (L376)
node bake-maps.mjs vorgrim | tail -1
# calmer edge light on the large flat leg and collar plates (HeroModels.CalmMarkOf): they turned cream when he knelt (L505)
PYTHONPATH= $SYSPY "$HERE/calm_mark.py" heroes_hd/SB_Hero_vorgrim_HD.glb "^(thigh|calf|foot|ball)_:0.12" "^(clavicle|neck_01|spine_03):0.25:1.30" "^(pelvis|spine_0[12])$:0.3"
grep -qx vorgrim heroes_hd/index_mat.txt || echo "add vorgrim to heroes_hd/index_mat.txt (his metal map is only loaded for listed heroes)"
echo "built: heroes_hd/SB_Hero_vorgrim_HD.glb (+ albedo, glow, mat, normal, ao). Gates: node prepare-models.mjs && node tear_check.mjs --prepared vorgrim"
