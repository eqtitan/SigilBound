#!/usr/bin/env bash
# Solenne, REGENERATED from her portrait card through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b,
# 2026-12-11): her shipped kit model was not the blonde, silver and gold sun knight on her card.
#   bash build_solenne.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/solenne
# The body is generated without skirt, hip plates, cape, hammer and shield. Her skirt is a built two-panel ring (open front and
# back, knee length: Juno's long closed skirt let a stepping leg through the back, run 48714488947) that carries the hip
# plates as paint; the cape is the built sheet Stormbearer uses with her own swatch; the sun shield sits on her back over it.
# heroes_hd, compress-textures, bake-maps, face-rig, SpringRigs and the tear line follow after the reviews.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/final" "$W/paint"
if [ ! -f "$W/rig/SB_Hero_solenne_HD.glb" ]; then
  ( cd "$M" && node p0_part.mjs "$P/sol_body.glb" "$W/p0/sol_body.glb" --hero solenne --tex 2048 --tris 15000 | grep '^P0' )
  ( cd "$M" && node p0_part.mjs "$P/sol_hammer.glb" "$W/p0/sol_hammer.glb" --hero solenne --tris 1500 --tex 1024 | grep '^P0' )
  ( cd "$M" && node p0_part.mjs "$P/sol_shield.glb" "$W/p0/sol_shield.glb" --hero solenne --tris 1800 --tex 1024 | grep '^P0' )
  "$PY" "$HERE/i3d_prep.py" -- "$W/p0/sol_body.glb" solenne "$W/prep" | grep '^\[prep\]'
  "$PY" "$HERE/eye_dense.py" "$W/prep/solenne_clean.blend" 0.0385 1.7245 0.026 0.017 2 | grep "^.eyes."   # 11 vertices round both eyes: the blink crumpled
  "$PY" "$HERE/i3d_rig.py" -- --hero solenne --clean "$W/prep/solenne_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
fi
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_solenne_HD.glb" "$W/final" solenne \
  "$W/p0/sol_hammer.glb:hand_r" "$P/p0/sol_cape.glb:back:chain" "$W/p0/sol_shield.glb:back" \
  --chains 6 --bones 6 --planar "sol_cape=$P/sol_cape_swatch.png" --cloth-grid sol_cape=22x38 --yoke-seat --chain-clear ${CC:-0.11} --drape ${DR:-0.06} --hem 0.55 \
  --skirt "$P/sol_skirt_swatch.png" --skirt-top ${KT:-1.095} --skirt-thigh ${TH:-0.75} --skirt-hem ${KH:-0.53} --skirt-gap ${KG:-14} --skirt-vent ${KV:-20} --skirt-tuck 0.010 --skirt-enclose 1.07 \
  --skirt-k 4 --skirt-j 3 --skirt-flare 1.15 --skirt-clear 0.045 --skirt-round 0.06 \
  --size sol_hammer=1.25 --slim sol_hammer=${HF:-0.72} --lift sol_hammer=${HL:-0.018} --side sol_hammer=${HS:-0.026} --grip sol_hammer=${HG:-0.17} --tris sol_hammer=1500 --size sol_shield=${SS:-0.95} --tris sol_shield=1800 --yaw sol_shield=${SY:-90} --lift sol_shield=${SL:-0.22} --side sol_shield=${SX:--0.14} --fwd sol_shield=${SF:-0.06} | grep '^\[acc\]'
cd "$M"
# the shield's atlas has texels no triangle of the source covered (black): the two lowest rays sampled them. They take the
# shield's own median gold.
"$PY" - "$W/final/SB_Hero_solenne_HD_albedo.jpg" <<'PYEOF'
import sys, numpy as np
from PIL import Image
f = sys.argv[1]; a = np.asarray(Image.open(f).convert("RGB")).astype(np.float32).copy(); H, W, _ = a.shape
c = a[H // 2:H * 3 // 4, W * 5 // 6:]; dark = c.max(2) < 45; gold = (c[..., 0] > c[..., 2] + 40) & (c.max(2) > 120)
from PIL import ImageFilter   # 2 texels wider than the holes: their soft dark rims go too
m = (np.asarray(Image.fromarray((dark * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))) > 0) & ~((c[..., 2] > c[..., 0]) & ~dark); n = int(m.sum())
c[m] = np.median(c[gold], 0)
Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(f, quality=95, subsampling=0); print(f"[fill] shield: {n} black texels painted gold")
PYEOF
# her face: one painted close-up (closeup/face_paint.png from closeup/prompt_face.txt with artgen/gemini_edit.mjs, 0.04).
# A wide radius: the generated face's BROAD colour was wrong too (orange neck, dark smudges for eyes).
node project_paint.mjs render solenne "$W/paint" face=0,0,0,1.69,0.02,0.16 --glb "$W/final/SB_Hero_solenne_HD.glb" --albedo "$W/final/SB_Hero_solenne_HD_albedo.jpg" | tail -1
node project_paint.mjs bake solenne "$W/paint" "face=$P/closeup/face_paint.png@3@Head,neck_01,spine_03@${FR:-160}@hue=180" --radius 16 --size 2048 --glb "$W/final/SB_Hero_solenne_HD.glb" --albedo "$W/final/SB_Hero_solenne_HD_albedo.jpg" | tail -1 | cut -c1-200
# The shield and cape hang from spine_03 too, so the face picture's background also landed on them (a pale patch beside her
# head): everything in the atlas's accessory columns keeps its own paint.
keep() { "$PY" - "$W/final/SB_Hero_solenne_HD_albedo.jpg" "$1/SB_Hero_solenne_HD_albedo.jpg" <<'PYEOF'
import sys, numpy as np
from PIL import Image
a, b = (np.asarray(Image.open(f).convert("RGB")) for f in sys.argv[1:3]); assert a.shape == b.shape, (a.shape, b.shape)
x = a.shape[1] * 2 // 3; b = b.copy(); b[:, x:] = a[:, x:]; Image.fromarray(b).save(sys.argv[1], quality=95, subsampling=0)
PYEOF
}
keep "$W/paint"
# shoulder suns and throat: drawn by paint_suns.py over renders of the model itself (free); front pair, then rear pair
G="$W/final/SB_Hero_solenne_HD.glb"; A="$W/final/SB_Hero_solenne_HD_albedo.jpg"; rm -rf "$W/suns" "$W/suns2"
node project_paint.mjs render solenne "$W/suns" pl=60,30,0.27,1.50,0,0.13 pr=-60,30,-0.27,1.50,0,0.13 neck=0,0,0,1.56,0,0.08 --glb "$G" --albedo "$A" | tail -1
"$PY" "$P/paint_suns.py" "$W/suns"
node project_paint.mjs bake solenne "$W/suns" "pl=$W/suns/pl_paint.png@1@upperarm_l,clavicle_l@120@hue=180" "pr=$W/suns/pr_paint.png@1@upperarm_r,clavicle_r@120@hue=180" \
  "neck=$W/suns/neck_paint.png@1@Head,neck_01,spine_03@120@hue=180" --size 2048 --glb "$G" --albedo "$A" | tail -1; keep "$W/suns"
node project_paint.mjs render solenne "$W/suns2" bl=120,30,0.27,1.50,-0.07,0.13 br=-120,30,-0.27,1.50,-0.07,0.13 --glb "$G" --albedo "$A" | tail -1
"$PY" "$P/paint_suns.py" "$W/suns2"
node project_paint.mjs bake solenne "$W/suns2" "bl=$W/suns2/bl_paint.png@1@upperarm_l,clavicle_l@120@hue=180" "br=$W/suns2/br_paint.png@1@upperarm_r,clavicle_r@120@hue=180" \
  --size 2048 --glb "$G" --albedo "$A" | tail -1; keep "$W/suns2"
node finger_lines.mjs "$G" "$A" "$W/suns2/fist.jpg" --umax 0.667 && cp "$W/suns2/fist.jpg" "$A"   # the generated fists are smooth mitts
node compress-hd.mjs "$W/final" | tail -1
node solid_check.mjs "$W/final/SB_Hero_solenne_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_solenne_HD.glb" | grep TEAR || true
echo "built $W/final/SB_Hero_solenne_HD.glb"
