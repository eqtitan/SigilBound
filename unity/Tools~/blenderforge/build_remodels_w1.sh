#!/usr/bin/env bash
# Rebuilds remodel wave 1 (owner picks 2026-12-04: Hask B, Pell A, Ysolde A, Wren A, Kettle A, Mira A; REMODEL_PROGRAMME.md)
# from the raw TRELLIS parts in ../artgen/sources/<id>/ (base body at simplify 0.9 / 25 steps, separate accessory meshes).
#   bash build_remodels_w1.sh WORK_DIR [hask pell ysolde wren kettle mira]     (run from unity/Tools~/blenderforge)
#   STAGE=rig stops after accessory_attach (WORK_DIR/<id>/acc) for review; STAGE=ship (default) also compresses and copies
#   into ../models/heroes_hd with the maps (hd_materials, face_lock, bake-maps, face-rig) like build_remodels_1203.sh.
# Steps: i3d_prep -> i3d_rig (BATCH[<id>] in i3d_landmarks_portrait.py; joints from i3d_xsec.py cross-sections) ->
# i3d_refit (pelvis rest = library) -> accessory_attach (Ysolde's chains: :lash, procedural links on Chain-kind springs).
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; SRC="$HERE/../artgen/sources"
PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"
run() { "$PY" -c "import bpy, runpy, sys; sys.argv = sys.argv[1:]; sys.path.insert(0, '$HERE'); runpy.run_path(sys.argv[0], run_name='__main__')" "$@"; }
W="$(wp "$1")"; shift
STAGE="${STAGE:-ship}"
for H1 in ${@:-hask pell ysolde wren kettle mira}; do
  P="$SRC/$H1"; mkdir -p "$W/$H1/prep" "$W/$H1/rig" "$W/$H1/fit" "$W/$H1/acc"
  TURN=""; [ "$H1" = ysolde ] && TURN=180   # her TRELLIS body came back facing +Y, its back to the front camera (L048)
  B="$P/${H1}_body.glb"; [ "$H1" = kettle ] && B="$P/kettle_body_v4.glb"
  I3D_TURN="$TURN" run "$HERE/i3d_prep.py" -- "$B" "$H1" "$W/$H1/prep" | grep -E '^\[prep\] (tris|turned)'
  C="$W/$H1/prep/${H1}_clean.blend"
  # the sides TRELLIS guessed (L165): Wren's hood back came out pale lilac and her habit back purple
  case $H1 in
    wren) run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -1 1 0.0 1 1.40 1.9 --ref -0.24 -0.12 -1 0.0 1.45 1.75 --ref -0.24 0.24 -1 1 1.76 1.9 --ref-all --vmin 0.3 --smax 0.45
          run "$HERE/i3d_repaint_pale.py" -- "$C" "$C" --box -1 1 0.05 1 0.26 1.40 --ref -0.15 0.15 -1 -0.1 0.40 1.10 --ref-all --vmin 0.12 --smax 0.65 ;;
  esac
  run "$HERE/i3d_rig.py" -- --hero "$H1" --clean "$C" --out "$W/$H1/rig" | grep '^\[i3d\]'
  (cd "$HERE/../models" && node i3d_refit.mjs "$H1" "$W/$H1/rig/SB_Hero_${H1}_HD.glb" "$W/$H1/fit/SB_Hero_${H1}_HD.glb" | grep -E "pelvis|dropped")
  cp "$W/$H1/rig/SB_Hero_${H1}_HD_albedo.jpg" "$W/$H1/fit/"
  rm -f "$W/$H1/fit/SB_Hero_${H1}_HD_glow.png"; [ -f "$W/$H1/rig/SB_Hero_${H1}_HD_glow.png" ] && cp "$W/$H1/rig/SB_Hero_${H1}_HD_glow.png" "$W/$H1/fit/"
  case $H1 in
    hask) ITEMS=("$P/hask_shield.glb:shield" "$P/hask_sword.glb:hand_r"); OPTS=(--size hask_shield=0.85 --size hask_sword=0.9 --grip hask_sword=0.12 --tris hask_shield=1800 --tris hask_sword=700) ;;
    pell) ITEMS=("$P/pell_taper.glb:hand_r"); OPTS=(--size pell_taper=0.7 --grip pell_taper=0.3 --tris pell_taper=400) ;;
    # two chain flails: the handles rigid in the fists, 10 iron links each on a Chain-kind spring chain (sb_64, sb_65)
    ysolde) cp "$P/ysolde_flail.glb" "$W/$H1/ysolde_flail_l.glb"   # the left-hand copy (item names come from the file name)
            ITEMS=("$P/ysolde_flail.glb:hand_r:lash" "$W/$H1/ysolde_flail_l.glb:hand_l:lash"); OPTS=(--size ysolde_flail=0.32 --size ysolde_flail_l=0.32 --grip ysolde_flail=0.35 --grip ysolde_flail_l=0.35 --tris ysolde_flail=600 --tris ysolde_flail_l=600) ;;
    wren) ITEMS=("$P/wren_crook.glb:hand_r" "$P/wren_lantern.glb:hand_l"); OPTS=(--size wren_crook=1.7 --grip wren_crook=0.45 --size wren_lantern=0.32 --grip wren_lantern=0.92 --along wren_lantern --tris wren_crook=700 --tris wren_lantern=1000) ;;
    # his hands are closed fists of their own (owner/lead 2026-12-05: proper fist parts, not the folded fingers); the open
    # hands are cut away at rig time (BATCH trim) and the left fist is the right one mirrored
    kettle) cp "$P/kettle_fist_tan.glb" "$W/$H1/kettle_fist.glb"; cp "$P/kettle_hook_iron.glb" "$W/$H1/kettle_hook.glb"; cp "$P/kettle_hook_iron.glb" "$W/$H1/kettle_hook_l.glb"; run "$HERE/mirror_glb.py" -- "$P/kettle_fist_tan.glb" "$W/$H1/kettle_fist_l.glb" | grep '^\[mirror\]'
            ITEMS=("$W/$H1/kettle_hook.glb:hand_r" "$W/$H1/kettle_hook_l.glb:hand_l" "$W/$H1/kettle_fist.glb:fist_r" "$W/$H1/kettle_fist_l.glb:fist_l")
            OPTS=(--size kettle_hook=0.75 --size kettle_hook_l=0.75 --grip kettle_hook=0.15 --grip kettle_hook_l=0.15 --tris kettle_hook=900 --tris kettle_hook_l=900
                  --size kettle_fist=0.19 --size kettle_fist_l=0.19 --fwd kettle_fist=-0.018 --fwd kettle_fist_l=-0.018 --lift kettle_fist=0.023 --lift kettle_fist_l=0.023 --rise kettle_fist=-0.010 --rise kettle_fist_l=-0.010 --yaw kettle_fist=-90 --yaw kettle_fist_l=90 --tris kettle_fist=1600 --tris kettle_fist_l=1600) ;;
    mira) ITEMS=("$P/mira_shield.glb:shield" "$P/mira_sword.glb:hand_r"); OPTS=(--size mira_shield=0.75 --size mira_sword=0.7 --grip mira_sword=0.15 --tris mira_shield=1600 --tris mira_sword=600) ;;
  esac
  run "$HERE/accessory_attach.py" -- "$W/$H1/fit/SB_Hero_${H1}_HD.glb" "$W/$H1/acc" "$H1" "${ITEMS[@]}" "${OPTS[@]}" | grep '^\[acc\]'
  [ "$STAGE" = rig ] && continue
  cd "$HERE/../models"
  node compress-hd.mjs "$W/$H1/acc" | tail -1
  [ "$H1" = kettle ] && "$PY" "$HERE/lift_dark.py" "$W/$H1/acc/SB_Hero_${H1}_HD_albedo.jpg" --knee 0.20 --gain 0.9   # the card's charcoal coat read pure black in the real build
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
