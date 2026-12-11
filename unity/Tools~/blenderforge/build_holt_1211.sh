#!/usr/bin/env bash
# Rebuilds Holt from his 2026-12-11 body (holt_body3: thick sculpted fur from his card, arms clear of the ribs, closed fists) with his
# 2026-12-03 pot and ladle. No separate fur mantle any more: the fur is the body's own (holt_pelt sinks into this bulkier body).
#   bash build_holt_1211.sh      (run from unity/Tools~/blenderforge; work dir outside the repo)
# i3d_prep -> arm_slim (arm roots and the backs of the knees: too deep to bend) -> i3d_rig (BATCH["holt"]) -> i3d_refit ->
# accessory_attach -> compress-hd -> compress-textures -> heroes_hd -> hd_materials -> face_lock -> bake-maps -> face-rig ->
# piece_seat -> hang_piece (the pot on a spring chain) -> forearm_twist (last)
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; P="$HERE/../artgen/sources/holt"
PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"
run() { "$PY" -c "import bpy, runpy, sys; sys.argv = sys.argv[1:]; sys.path.insert(0, '$HERE'); runpy.run_path(sys.argv[0], run_name='__main__')" "$@"; }
W="$(wp "$(mktemp -d)")"; H1=holt; mkdir -p "$W/prep" "$W/rig" "$W/fit" "$W/acc" "$W/fl"; C="$W/prep/${H1}_clean.blend"
run "$HERE/i3d_prep.py" -- "$P/holt_body3.glb" $H1 "$W/prep" | grep '^\[prep\] tris'
run "$HERE/arm_slim.py" -- "$C" "$C" --shoulder 0.33,1.41 --elbow 0.57,1.25 --keep 0.5 --front 0.85 --top 0.9 --knee 0.40,0.0,0.5 | grep -F '[slim]'
# his eyes and nose, sharp again from the concept image (TRELLIS blurred them away under the rim)
run "$HERE/face_project.py" -- "$C" "$C" "$P/holt_body3.png" --cx 507 --scale 480 --half 0.10 --front -0.08 \
  --anchors 1.70:166,1.655:181,1.605:201,1.57:229,1.527:242,1.44:272 --eyes 0.058,1.657,0.03 --lift 1.15 | grep -F '[face]'
run "$HERE/bear_face.py" -- "$C" "$C" | grep -F '[bear]'      # broad muzzle, black nose, ruff; dark paws and bracers
run "$HERE/i3d_rig.py" -- --hero $H1 --clean "$C" --out "$W/rig" | grep -E '^\[(i3d|soften)\]'
(cd "$HERE/../models" && node i3d_refit.mjs $H1 "$W/rig/SB_Hero_${H1}_HD.glb" "$W/fit/SB_Hero_${H1}_HD.glb" | grep -E "pelvis|dropped")
cp "$W/rig/SB_Hero_${H1}_HD_albedo.jpg" "$W/fit/"
run "$HERE/accessory_attach.py" -- "$W/fit/SB_Hero_${H1}_HD.glb" "$W/acc" $H1 "$P/holt_cauldron_hang.glb:shield_arm" "$P/holt_ladle.glb:hand_r" \
  --size holt_cauldron_hang=0.56 --size holt_ladle=0.80 --grip holt_ladle=0.32 --dim holt_ladle=0.6 --tris holt_cauldron_hang=2000 --tris holt_ladle=800 | grep '^\[acc\]'
cd "$HERE/../models"
node compress-hd.mjs "$W/acc" | tail -1
"$PY" compress-textures.py "$W/acc" | tail -1
rm -f heroes_hd/SB_Hero_${H1}_HD_*
cp "$W/acc/SB_Hero_${H1}_HD.glb" "$W/acc/SB_Hero_${H1}_HD_albedo.jpg" heroes_hd/
"$PY" "$HERE/hd_materials.py" heroes_hd $H1
node -e "const f=require('fs'),p='heroes_hd/index_mat.txt';let l=f.readFileSync(p,'utf8').split(/\r?\n/).filter(x=>x&&x!=='${H1}');if(f.existsSync('heroes_hd/SB_Hero_${H1}_HD_mat.png'))l.push('${H1}');l.sort();f.writeFileSync(p,l.join('\n')+'\n')"
"$PY" "$HERE/face_lock.py" "$HERE/face_lock.json" heroes_hd "$W/fl" $H1 && cp "$W/fl/SB_Hero_${H1}_HD.glb" heroes_hd/
node bake-maps.mjs $H1 --force | tail -1
{ node face-rig.mjs $H1 || true; } | tail -1   # no entry for him yet: says so and goes on
node cap_colour.mjs $H1 --box 0.165,0.186,1.57,1.61,-0.035,0.02 --like 0.165,1.608,0.047      # a fur-brown cap on his steel cheek guard
node add_shape.mjs $H1 bowl --at -0.872,1.382,0.362 --radius 0.105 --depth 0.085 --cut z,0.262 --thick 1.45 --stub 0.008 --like -0.881,1.382,0.2 --uv 0.8438,0.5693      # the ladle's round bowl, before the ladle turns
for s in 0.166 -0.166; do node add_shape.mjs $H1 ring --at $s,1.764,0.002 --radius 0.025 --tube 0.0120 --normal 0,0,1 --like ${s/0.166/0.140},1.70,0.0; done      # the pot helmet's loop handles
node piece_seat.mjs $H1 | tail -1      # the ladle tipped forward, its rod through the fist
node hang_piece.mjs $H1 --bone lowerarm_l --hand hand_l --fist 0.97,1.385,-0.150 --grip 0,0,1 --up -0.672,0.629,0.390      # the pot hangs from his fist by its handle
node bake-maps.mjs $H1 --force | tail -1
node forearm_twist.mjs $H1 | tail -1   # last: twist bones, so the bracers keep their width in the swing
