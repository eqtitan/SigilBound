#!/usr/bin/env bash
# Rebuilds the 2026-12-03 remodels (owner picks from their portraits: Brega B, Holt B, Barley A, Odo A) from the raw TRELLIS
# parts in ../artgen/sources/<id>/ (base body at simplify 0.9 / 25 steps, separate accessory meshes).
#   bash build_remodels_1203.sh [brega holt barley odo]      (run from unity/Tools~/blenderforge; work dir outside the repo)
# Steps per hero: i3d_prep -> i3d_repaint_pale (the sides TRELLIS guessed: Holt's pale right side and pelt back, Odo's black
# hood back and bare back, Barley's grey fleece back; L098) -> i3d_rig (BATCH[<id>]) -> i3d_refit (pelvis rest = library)
# -> accessory_attach -> compress-hd -> lift_dark (Brega, Odo; L104) -> compress-textures -> heroes_hd -> hd_materials
# -> face_lock -> bake-maps -> face-rig. Colliders: physics_classify.py per hero into Core/Rig/BodyColliderData.cs.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; SRC="$HERE/../artgen/sources"
PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"
# the bpy module needs `import bpy` before mathutils (i3d_landmarks_portrait imports mathutils lazily)
run() { "$PY" -c "import bpy, runpy, sys; sys.argv = sys.argv[1:]; sys.path.insert(0, '$HERE'); runpy.run_path(sys.argv[0], run_name='__main__')" "$@"; }
W="$(wp "$(mktemp -d)")"
for H in "${@:-brega holt barley odo}"; do
  for H1 in $H; do
  P="$SRC/$H1"; mkdir -p "$W/$H1/prep" "$W/$H1/rig" "$W/$H1/fit" "$W/$H1/acc"
  # Holt: the body without his fur mantle (holt_body2, 2026-12-04); the mantle is its own item below
  BODY="$P/${H1}_body.glb"; [ "$H1" = holt ] && BODY="$P/holt_body2.glb"
  run "$HERE/i3d_prep.py" -- "$BODY" "$H1" "$W/$H1/prep" | grep '^\[prep\] tris'
  C="$W/$H1/prep/${H1}_clean.blend"
  case $H1 in
    holt) run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -1 1 -1 1 1.05 1.63 --box -1 -0.3 -1 1 0.55 1.05 --box 0.3 1 -1 1 0.55 1.05 \
            --keep -0.13 0.13 -1 -0.08 1.42 1.63 --keep -0.36 0.36 -1 1 0.88 1.07 --keep 0.38 0.7 -1 1 0.84 1.16 \
            --ref -0.22 0.22 -1 -0.1 1.15 1.42 --vmin 0.18 --smax 0.42 ;;
    odo) run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -1 1 0.04 1 1.12 1.9 --ref -0.45 0.45 -1 -0.1 1.2 1.85 --green --dark 0.22
         run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -0.42 0.42 0.06 1 0.86 1.14 --keep -1 1 -1 1 0.72 0.88 --ref -0.2 0.2 -1 -0.2 0.9 1.1 --ref-all --dark 0.2
         run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box 0.36 0.7 0.0 1 1.04 1.3 --box -0.7 -0.36 0.0 1 1.04 1.3 --ref -0.2 0.2 -1 -0.2 0.9 1.1 --ref-all --dark 0.2 ;;
    barley) run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -1 1 0.02 1 1.22 1.75 --keep -0.13 0.13 -1 1 1.56 1.9 \
              --ref -0.42 -0.18 -1 -0.12 1.38 1.62 --ref-all --vmin 0.12 --smax 0.3 ;;
  esac
  run "$HERE/i3d_rig.py" -- --hero "$H1" --clean "$C" --out "$W/$H1/rig" | grep '^\[i3d\]'
  (cd "$HERE/../models" && node i3d_refit.mjs "$H1" "$W/$H1/rig/SB_Hero_${H1}_HD.glb" "$W/$H1/fit/SB_Hero_${H1}_HD.glb" | grep -E "pelvis|dropped")
  cp "$W/$H1/rig/SB_Hero_${H1}_HD_albedo.jpg" "$W/$H1/fit/"
  case $H1 in
    # Brega: the shield on the OUTER forearm, face out (owner rule 2026-12-04, socket shield; shield_arm had it at the hand, L181)
    brega) ITEMS=("$P/brega_shield.glb:shield" "$P/brega_hammer.glb:hand_r"); OPTS=(--size brega_shield=0.76 --shield-gap 0.09 --shield-tilt 10 --shield-body 0.225 --crumb 0.005 --shield-out brega_shield=0,0.372,0.928 --size brega_hammer=0.75 --grip brega_hammer=0.15 --rise brega_hammer=-0.012 --reach brega_hammer=0.05 --tris brega_shield=2800 --tris brega_hammer=1000) ;;
    # the cauldron is turned (holt_cauldron_hang.glb: top toward the world-up of his left forearm in Sword_Idle) so it hangs upright from the fist
    # the fur mantle: a ring round the neck, rigid on spine_03 (bone heat split the fused pelt over clavicle and spine: it tore
    # into shards in Sword_Attack, runs 47257375069 and 47268870062)
    holt) ITEMS=("$P/holt_cauldron_hang.glb:shield_arm" "$P/holt_ladle.glb:hand_r" "$P/holt_pelt.glb:mantle"); OPTS=(--size holt_cauldron_hang=0.55 --size holt_ladle=0.85 --grip holt_ladle=0.15 --tris holt_cauldron_hang=2000 --tris holt_ladle=800 --tris holt_pelt=1800 --size holt_pelt=1.1 --fwd holt_pelt=0.05 --lift holt_pelt=0.06) ;;
    barley) ITEMS=("$P/barley_shears.glb:hand_r"); OPTS=(--size barley_shears=0.6 --grip barley_shears=0.15 --tris barley_shears=1000) ;;
    odo) ITEMS=("$P/odo_club.glb:hand_r"); OPTS=(--size odo_club=0.85 --grip odo_club=0.12 --tris odo_club=1000) ;;
  esac
  run "$HERE/accessory_attach.py" -- "$W/$H1/fit/SB_Hero_${H1}_HD.glb" "$W/$H1/acc" "$H1" "${ITEMS[@]}" "${OPTS[@]}" | grep '^\[acc\]'
  cd "$HERE/../models"
  node compress-hd.mjs "$W/$H1/acc" | tail -1
  case $H1 in brega) "$PY" "$HERE/lift_dark.py" "$W/$H1/acc/SB_Hero_${H1}_HD_albedo.jpg" ;; odo) "$PY" "$HERE/lift_dark.py" "$W/$H1/acc/SB_Hero_${H1}_HD_albedo.jpg" --knee 0.22 --gain 0.6 ;; esac
  "$PY" compress-textures.py "$W/$H1/acc" | tail -1
  rm -f heroes_hd/SB_Hero_${H1}_HD_*
  cp "$W/$H1/acc/SB_Hero_${H1}_HD.glb" "$W/$H1/acc/SB_Hero_${H1}_HD_albedo.jpg" heroes_hd/
  "$PY" "$HERE/hd_materials.py" heroes_hd "$H1"
  # hd_materials rewrites index_mat.txt only when run for every hero: keep this hero's line in step with its map
  node -e "const f=require('fs'),p='heroes_hd/index_mat.txt';let l=f.readFileSync(p,'utf8').split(/\r?\n/).filter(x=>x&&x!=='${H1}');if(f.existsSync('heroes_hd/SB_Hero_${H1}_HD_mat.png'))l.push('${H1}');l.sort();f.writeFileSync(p,l.join('\n')+'\n')"
  mkdir -p "$W/$H1/fl"; "$PY" "$HERE/face_lock.py" "$HERE/face_lock.json" heroes_hd "$W/$H1/fl" "$H1" && cp "$W/$H1/fl/SB_Hero_${H1}_HD.glb" heroes_hd/
  # Holt: smooth the armpit and back-flank weights across the arm seam (weight_smooth.json; Sword_Attack strip, run 47364382958)
  if [ "$H1" = holt ]; then node weight_smooth.mjs holt | tail -1; fi
  node bake-maps.mjs "$H1" --force | tail -1
  node face-rig.mjs "$H1" | tail -1
  [ "$H1" = brega ] && node forearm_twist.mjs brega --plate 0,0.72,1 | tail -1   # forearm twist bones last (#207, after face-rig)
  # again now the wheel has its own bone: in the bind pose it lies over his pauldron and baked a black patch there
  [ "$H1" = brega ] && node bake-maps.mjs brega --force --normal keep --apart lowerarm_roll_l | tail -1
  [ "$H1" = brega ] && "$PY" "$HERE/ao_floor.py" heroes_hd/SB_Hero_brega_HD.glb heroes_hd/SB_Hero_brega_HD_ao.jpg --bone Head --top 0.05 --floor 0.85 | grep "^\[ao\]"
  cd "$HERE"
  done
done
