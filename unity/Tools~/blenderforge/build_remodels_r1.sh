#!/usr/bin/env bash
# Rebuilds remodel wave R1 (repairs; owner picks 2026-12-04: Wenna A, Fennick A, Lune B, Marrow A, Astrid B, Caspian A;
# REMODEL_PROGRAMME.md) from the raw TRELLIS parts in ../artgen/sources/<id>/. Their 11-28 re-rigs tore in stage 14's real
# build (run 47431487172): the shell, rocket pack, feather mantle, pillar, wings and trident were fused into the body.
#   bash build_remodels_r1.sh WORK_DIR [wenna fennick lune marrow astrid caspian]     (run from unity/Tools~/blenderforge)
#   STAGE=rig stops after accessory_attach (WORK_DIR/<id>/acc); STAGE=ship (default) also compresses, copies into
#   ../models/heroes_hd and makes the maps, like build_remodels_w1.sh. Astrid's wings then get soft-wing chains from
#   physics_rig.py (models/physics/overrides.json).
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; SRC="$HERE/../artgen/sources"
PY="${PY:-$HERE/bpyenv/bin/python}"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"   # PY=... to use a bpy python from another checkout
run() { "$PY" -c "import bpy, runpy, sys; sys.argv = sys.argv[1:]; sys.path.insert(0, '$HERE'); runpy.run_path(sys.argv[0], run_name='__main__')" "$@"; }
W="$(wp "$1")"; shift
STAGE="${STAGE:-ship}"
for H1 in ${@:-wenna fennick lune marrow astrid caspian}; do
  P="$SRC/$H1"; mkdir -p "$W/$H1/prep" "$W/$H1/rig" "$W/$H1/fit" "$W/$H1/acc"
  BODY="$P/${H1}_body.glb"; case $H1 in aurelia|hilde|imogen|liora|lyra) BODY="$P/p0/${H1}_body.glb" ;; esac
  run "$HERE/i3d_prep.py" -- "$BODY" "$H1" "$W/$H1/prep" | grep -E '^\[prep\] tris'
  C="$W/$H1/prep/${H1}_clean.blend"
  # Marrow's T-pose body (R1 fix): TRELLIS guessed his hidden back as a red molten wash (L165): back to the front's stone,
  # the brighter crack lines kept (i3d_repaint_pale --hot)
  case $H1 in
    marrow) run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -1.2 1.2 0.02 1 0.9 1.75 --ref -0.75 0.75 -1 -0.05 1.3 1.5 --ref-all --hot 0.55 | grep '^\[repaint\]' ;;
  esac
  run "$HERE/i3d_rig.py" -- --hero "$H1" --clean "$C" --out "$W/$H1/rig" | grep '^\[i3d\]'
  (cd "$HERE/../models" && node i3d_refit.mjs "$H1" "$W/$H1/rig/SB_Hero_${H1}_HD.glb" "$W/$H1/fit/SB_Hero_${H1}_HD.glb" | grep -E "pelvis|dropped")
  cp "$W/$H1/rig/SB_Hero_${H1}_HD_albedo.jpg" "$W/$H1/fit/"
  # Lune (R1b review 2026-12-05): her head cap read blue-purple and gold; her card shows tan-brown feathers round the white face
  [ "$H1" = lune ] && "$PY" "$HERE/i3d_tint_region.py" "$W/$H1/fit/SB_Hero_${H1}_HD.glb" "$W/$H1/fit/SB_Hero_${H1}_HD_albedo.jpg" "$W/$H1/fit/SB_Hero_${H1}_HD_albedo.jpg" --bone Head --target 150,112,74 --lum-max 0.52 | grep -F '[tint]'
  rm -f "$W/$H1/fit/SB_Hero_${H1}_HD_glow.png"; [ -f "$W/$H1/rig/SB_Hero_${H1}_HD_glow.png" ] && cp "$W/$H1/rig/SB_Hero_${H1}_HD_glow.png" "$W/$H1/fit/"
  case $H1 in
    # shell, rocket pack and wings were generated seen from behind and TRELLIS laid each its own way (--pitch / --yaw); each is
    # rigid and seated on the back surface (accessory_attach "back"); the weapons are rigid in the right hand
    wenna) ITEMS=("$P/wenna_club.glb:hand_r"); OPTS=(--size wenna_club=0.85 --grip wenna_club=0.04 --tris wenna_club=700) ;;
    fennick) ITEMS=("$P/fennick_pack.glb:back" "$P/fennick_pole.glb:hand_r"); OPTS=(--yaw fennick_pack=-90 --size fennick_pack=0.75 --lift fennick_pack=0.15 --fwd fennick_pack=-0.03 --size fennick_pole=1.4 --grip fennick_pole=0.4 --tris fennick_pack=1800 --tris fennick_pole=500) ;;
    # body v2 (2026-12-05, review 3 route B): the card's studded leather strips are part of the generated body (rigged to the hips); no procedural skirt; open-face helm v2
    aurelia) ITEMS=("$P/p0/aurelia_shield.glb:shield" "$P/p0/aurelia_sword.glb:hand_r" "$P/p0/aurelia_helm.glb:head_top"); OPTS=(--size aurelia_shield=0.95 --size aurelia_sword=0.86 --flip aurelia_sword --grip aurelia_sword=0.14 --size aurelia_helm=0.60 --lift aurelia_helm=-0.23 --tris aurelia_shield=2000 --tris aurelia_sword=700 --tris aurelia_helm=2000) ;;
    imogen) cp "$P/p0/imogen_stick.glb" "$W/$H1/imogen_stick_l.glb"
            ITEMS=("$P/p0/imogen_stick.glb:hand_r" "$W/$H1/imogen_stick_l.glb:hand_l" "$P/p0/imogen_drum.glb:hip_r"); OPTS=(--size imogen_stick=0.42 --size imogen_stick_l=0.42 --grip imogen_stick=0.2 --grip imogen_stick_l=0.2 --size imogen_drum=0.42 --nudge imogen_drum=0.13,-0.34,0.04 --tris imogen_stick=300 --tris imogen_stick_l=300 --tris imogen_drum=1800 --skirt "$P/imogen_skirt_swatch.png" --skirt-top 1.03 --skirt-hem 0.52 --skirt-gap 0 --skirt-tuck --skirt-k 8 --skirt-j 3) ;;
    liora) ITEMS=("$P/p0/liora_trident.glb:hand_r" "$P/p0/liora_harp.glb:hand_l"); OPTS=(--size liora_trident=1.75 --grip liora_trident=0.42 --aim liora_trident=0.67,0.04,0.74 --size liora_harp=0.62 --grip liora_harp=0.30 --tris liora_trident=900 --tris liora_harp=1600 --skirt "$P/liora_skirt_swatch.png" --skirt-top 0.93 --skirt-hem 0.10 --skirt-gap 0 --skirt-tuck --skirt-tint 28,96,108 --skirt-k 8 --skirt-j 4) ;;
    lune) ITEMS=("$P/lune_mantle.glb:mantle" "$P/lune_shaft.glb:hand_r" "$P/lune_owl.glb:hand_r"); OPTS=(--size lune_mantle=0.55 --lift lune_mantle=0.02 --front-rise lune_mantle=1.17 --size lune_shaft=1.40 --grip lune_shaft=0.36 --aim lune_shaft=0.86,0.32,0.40 --item-tint lune_shaft=150,108,66 --size lune_owl=0.36 --grip lune_owl=-1.95 --aim lune_owl=0.86,0.32,0.40 --tris lune_mantle=2200 --tris lune_shaft=500 --tris lune_owl=1400 --skirt "$P/lune_robe_swatch.png" --skirt-top 0.99 --skirt-hem 0.45 --skirt-gap 0 --skirt-tint 30,32,52 --skirt-trim 205,160,60 --skirt-k 8 --skirt-j 3) ;;
    marrow) ITEMS=("$P/marrow_pillar.glb:hand_r"); OPTS=(--size marrow_pillar=1.15 --grip marrow_pillar=0.12 --tris marrow_pillar=1200) ;;
    astrid) ITEMS=("$P/astrid_wings.glb:back" "$P/astrid_spear.glb:hand_r"); OPTS=(--yaw astrid_wings=180 --size astrid_wings=1.9 --lift astrid_wings=0.08 --size astrid_spear=1.9 --grip astrid_spear=0.4 --tris astrid_wings=3000 --tris astrid_spear=1200) ;;
    caspian) ITEMS=("$P/caspian_trident.glb:hand_r"); OPTS=(--size caspian_trident=1.55 --grip caspian_trident=0.4 --tris caspian_trident=1200) ;;
  esac
  run "$HERE/accessory_attach.py" -- "$W/$H1/fit/SB_Hero_${H1}_HD.glb" "$W/$H1/acc" "$H1" "${ITEMS[@]}" "${OPTS[@]}" | grep '^\[acc\]'
  # Wenna's fists leave two small chips that the T-pose throws 1 m past the hands: dropped (mesh_fix --hand-gap)
  [ "$H1" = wenna ] && "$PY" "$HERE/mesh_fix.py" "$W/$H1/acc/SB_Hero_${H1}_HD.glb" "$W/$H1/acc/SB_Hero_${H1}_HD.glb" --hand-gap 0.3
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
