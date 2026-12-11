#!/usr/bin/env bash
# Rebuilds the portrait-card heroes from the raw TRELLIS parts in ../artgen/sources/<id>/ (one case line per hero).
#   bash build_remodels_r1.sh WORK_DIR HERO...     (run from unity/Tools~/blenderforge)
#   STAGE=rig stops after accessory_attach (WORK_DIR/<id>/acc); STAGE=ship (default) also compresses, copies into
#   ../models/heroes_hd and makes the maps.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; SRC="$HERE/../artgen/sources"
PY="${PY:-$HERE/bpyenv/bin/python}"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"   # PY=... to use a bpy python from another checkout
run() { "$PY" -c "import bpy, runpy, sys; sys.argv = sys.argv[1:]; sys.path.insert(0, '$HERE'); runpy.run_path(sys.argv[0], run_name='__main__')" "$@"; }
W="$(wp "$1")"; shift
STAGE="${STAGE:-ship}"
for H1 in "$@"; do
  P="$SRC/$H1"; mkdir -p "$W/$H1/prep" "$W/$H1/rig" "$W/$H1/fit" "$W/$H1/acc"
  BODY="$P/${H1}_body.glb"; case $H1 in aurelia) BODY="$P/p0/${H1}_body.glb" ;; esac
  # the apron fused into Aurelia's generated body is cut off; --strips hangs separate ones (2026-12-11)
  [ "$H1" = aurelia ] && { run "$HERE/card_finish_aurelia.py" "$BODY" "$W/$H1/body.glb" | grep '^\[card\]'; run "$HERE/card_finish_aurelia.py" "$P/p0/aurelia_helm.glb" "$W/$H1/aurelia_helm.glb" --helm | grep '^\[card\]'; run "$HERE/card_finish_aurelia.py" "$P/p0/aurelia_shield.glb" "$W/$H1/aurelia_shield.glb" --shield | grep '^\[card\]'; BODY="$W/$H1/body.glb"; }
  run "$HERE/i3d_prep.py" -- "$BODY" "$H1" "$W/$H1/prep" | grep -E '^\[prep\] tris'
  C="$W/$H1/prep/${H1}_clean.blend"
  run "$HERE/i3d_rig.py" -- --hero "$H1" --clean "$C" --out "$W/$H1/rig" | grep '^\[i3d\]'
  (cd "$HERE/../models" && node i3d_refit.mjs "$H1" "$W/$H1/rig/SB_Hero_${H1}_HD.glb" "$W/$H1/fit/SB_Hero_${H1}_HD.glb" | grep -E "pelvis|dropped")
  cp "$W/$H1/rig/SB_Hero_${H1}_HD_albedo.jpg" "$W/$H1/fit/"
  rm -f "$W/$H1/fit/SB_Hero_${H1}_HD_glow.png"; [ -f "$W/$H1/rig/SB_Hero_${H1}_HD_glow.png" ] && cp "$W/$H1/rig/SB_Hero_${H1}_HD_glow.png" "$W/$H1/fit/"
  case $H1 in
    # the fused apron is cut off (above) and replaced by separate strips on chains (--strips front,back,top front,top back,hem)
    aurelia) ITEMS=("$W/$H1/aurelia_shield.glb:shield" "$P/p0/aurelia_sword.glb:hand_r" "$W/$H1/aurelia_helm.glb:head_top"); OPTS=(--size aurelia_shield=0.95 --size aurelia_sword=0.86 --flip aurelia_sword --grip aurelia_sword=0.14 --size aurelia_helm=0.60 --lift aurelia_helm=-0.262 --tris aurelia_shield=2000 --tris aurelia_sword=700 --tris aurelia_helm=2000 --strips 5,5,1.108,1.215,0.60) ;;
  esac
  run "$HERE/accessory_attach.py" -- "$W/$H1/fit/SB_Hero_${H1}_HD.glb" "$W/$H1/acc" "$H1" "${ITEMS[@]}" "${OPTS[@]}" | grep '^\[acc\]'
  [ "$STAGE" = rig ] && continue
  cd "$HERE/../models"
  node compress-hd.mjs "$W/$H1/acc" | tail -1
  "$PY" compress-textures.py "$W/$H1/acc" | tail -1
  rm -f heroes_hd/SB_Hero_${H1}_HD_*
  cp "$W/$H1/acc/SB_Hero_${H1}_HD.glb" "$W/$H1/acc/SB_Hero_${H1}_HD_albedo.jpg" heroes_hd/
  [ -f "$W/$H1/acc/SB_Hero_${H1}_HD_glow.png" ] && cp "$W/$H1/acc/SB_Hero_${H1}_HD_glow.png" heroes_hd/
  "$PY" "$HERE/hd_materials.py" heroes_hd "$H1"
  node -e "const f=require('fs'),p='heroes_hd/index_mat.txt';let l=f.readFileSync(p,'utf8').split(/\r?\n/).filter(x=>x&&x!=='${H1}');if(f.existsSync('heroes_hd/SB_Hero_${H1}_HD_mat.png'))l.push('${H1}');l.sort();f.writeFileSync(p,l.join('\n')+'\n')"
  mkdir -p "$W/$H1/fl"; "$PY" "$HERE/face_lock.py" "$HERE/face_lock.json" heroes_hd "$W/$H1/fl" "$H1" && cp "$W/$H1/fl/SB_Hero_${H1}_HD.glb" heroes_hd/
  node bake-maps.mjs "$H1" --force | tail -1
  node face-rig.mjs "$H1" | tail -1
  cd "$HERE"
done
