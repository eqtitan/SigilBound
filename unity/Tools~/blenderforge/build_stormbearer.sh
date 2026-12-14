#!/usr/bin/env bash
# Stormbearer, REGENERATED from his portrait card through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-05; lead decision A): his shipped kit model had near-black armour, a closed helm with a halo and a wooden shield,
# where his card shows bright silver plate, a bare head with brown hair and a gold swirl shield.
#   bash build_stormbearer.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/stormbearer
# Steps: p0_part fast path on the body (v2: no hanging tassets; v1's opened up as the legs moved) and the shield and spear
# -> i3d_prep -> i3d_rig (BATCH["stormbearer"]) -> accessory_attach: a built cape on 6 x 6 cape chains sb_20..25 (15 cm segments; top 8 cm on spine_03 and the clavicles; joints 15 cm off his back, outside his 19 cm chest collider) (the names
# the gear and action-sets lanes key on; the sheet made in code from sb_cape_swatch.png, 22 x 38 grid, top band seated on
# the shoulders), the spear in the right hand, the shield on the outer left forearm -> tex_fix (grey flyaway hair) ->
# project_paint (his face from one painted close-up) -> compress-hd -> solid and tear measures. The result is in WORK_DIR/final;
# heroes_hd, compress-textures, bake-maps, face-rig, colliders, ground clamp and the tear line follow after the reviews.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/final" "$W/paint"
( cd "$M" && node p0_part.mjs "$P/sb_body.glb" "$W/p0/sb_body.glb" --hero stormbearer --tex 2048 --tris 15000 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/sb_shield.glb" "$W/p0/sb_shield.glb" --hero stormbearer --tris 1500 --tex 1024 --yaw 180 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/sb_spear.glb" "$W/p0/sb_spear.glb" --hero stormbearer --tris 1200 --tex 1024 --remesh | grep '^P0' || true )
# the spear head TRELLIS made fat and fish-shaped: slimmed toward the card (review 1 and 2)
( cd "$M" && node part_slim.mjs "$W/p0/sb_spear.glb" "$W/p0/sb_spear.glb" 0.80 0.55 0.04 )
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/sb_body.glb" stormbearer "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero stormbearer --clean "$W/prep/stormbearer_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_stormbearer_HD.glb" "$W/final" stormbearer \
  "$P/p0/sb_cape.glb:back:chain" "$W/p0/sb_spear.glb:hand_r" "$W/p0/sb_shield.glb:shield" \
  --chains 6 --bones 6 --planar "sb_cape=$P/sb_cape_swatch.png" --cloth-grid sb_cape=22x38 --yoke-seat --chain-clear 0.15 \
  --size sb_spear=1.9 --grip sb_spear=0.2 --tris sb_spear=1200 --size sb_shield=0.68 --tris sb_shield=1500 --grip sb_shield=${SG:-0.62} --lift sb_shield=${SL:-0} --hem 0.55 | grep '^\[acc\]'
cd "$M"
node tex_fix.mjs "$W/final/SB_Hero_stormbearer_HD.glb" "$W/final/SB_Hero_stormbearer_HD_albedo.jpg" "$W/final/SB_Hero_stormbearer_HD_albedo.jpg" "$P/sb_tex_fix.json" | tail -1
# his face: one painted close-up (closeup/face_paint.png from closeup/prompt_face.txt with artgen/gemini_edit.mjs, 0.04)
node project_paint.mjs render stormbearer "$W/paint" face=0,0,0,1.66,0.02,0.15 --glb "$W/final/SB_Hero_stormbearer_HD.glb" --albedo "$W/final/SB_Hero_stormbearer_HD_albedo.jpg" | tail -1
node project_paint.mjs bake stormbearer "$W/paint" "face=$P/closeup/face_paint.png@3@Head,neck_01@80" --radius 16 --size 2048 --glb "$W/final/SB_Hero_stormbearer_HD.glb" --albedo "$W/final/SB_Hero_stormbearer_HD_albedo.jpg" | tail -1 | cut -c1-60
cp "$W/paint/SB_Hero_stormbearer_HD_albedo.jpg" "$W/final/"
node compress-hd.mjs "$W/final" | tail -1
# his own gauntlet fingers closed round the spear (L304: the hand is skinned to one bone, the game cannot close it)
# thumb and cuff skin fused to the hip plate in the source picture hung as blades under both hands (L317)
node web_pull.mjs "$W/final/SB_Hero_stormbearer_HD.glb" "$W/final/SB_Hero_stormbearer_HD.glb" --share 0.05
node fist_wrap.mjs "$W/final/SB_Hero_stormbearer_HD.glb" "$W/final/SB_Hero_stormbearer_HD.glb" --knuckle 0.085 --shaft 0.024 --half 0.026 --stretch 1.5 --thumb-from 0.08 --thumb-below -0.03 --thumb-drop -0.035 --thumb-in 0.03 | tail -1
node fist_wrap.mjs "$W/final/SB_Hero_stormbearer_HD.glb" --check
# cape chains in the cloth (gear physics, GEAR_PHYSICS.md 8): before wear_fix, which hangs the rolled collar on the same bones
F="$W/final/SB_Hero_stormbearer_HD"
${PY:-python} ../blenderforge/chain_strip.py "$F.glb" "$W/strip.glb" --kind cape && ${PY:-python} ../blenderforge/physics_rig.py "$W/strip.glb" "$F.glb" stormbearer
# owner sheet faults 2026-12-11: the shield laid on the outer forearm with straps round it, a rolled cape collar with clasps over
# the cut edge, the stiff side tuft drawn in, the near-black collar bands lifted to steel; then the shield hand closed on its grip
node wear_fix.mjs "$F.glb" "${F}_albedo.jpg" "$F.glb" "${F}_albedo.jpg" --shield -15,0.75,0.015 --straps 0.036 --cape-up 1.575,0.07 --cape-corner 0.035 --cape-roll 0.018 --hair 0.12,0.45,0.35 --hips 1.15 \
  --lift '[{"bones":["clavicle_l","clavicle_r"],"box":[-0.2,0.2,1.36,1.62,-0.2,0.16],"below":78,"to":[84,100,126]},{"bones":["Head"],"box":[-0.3,0.3,1.55,1.9,-0.2,0.2],"below":34,"to":[62,50,42]}]'
node fist_wrap.mjs "$F.glb" "$F.glb" --side l --bar --knuckle 0.085 --shaft 0.012 --half 0.023 --stretch 1.9 --thumb-from 0.08 --thumb-below -0.03 --thumb-drop -0.035 --thumb-in 0.03 | tail -1
# cape hem up 16 cm, to just below the knee (build 49141405498 checks, L332): the bottom 15 cm of the mid-calf cape sat inside
# his legs in Hit_Chest/Hit_Kneel/Hit_Head/Defeat_Slump and his kneeling foot came through it; colliders could not move it
${PY:-python} ../blenderforge/cape_hem.py "$F.glb" "$F.glb" --lift 0.16 && node cape_legs.mjs stormbearer | tail -1
node solid_check.mjs "$W/final/SB_Hero_stormbearer_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_stormbearer_HD.glb" | grep TEAR || true
echo "built $W/final/SB_Hero_stormbearer_HD.glb"
