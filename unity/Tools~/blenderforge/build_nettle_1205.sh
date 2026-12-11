#!/usr/bin/env bash
# Rebuilds Nettle from his 2026-12-05 regenerated parts in ../artgen/sources/nettle/ (stage 17 art gate, lesson L226: the
# 12-03 source was rebuilt from an already torn model, so arms and torso stayed shards whatever the weights).
#   bash build_nettle_1205.sh      (run from unity/Tools~/blenderforge; work dir outside the repo)
# i3d_prep -> i3d_rig (BATCH["nettle"], the regenerated entry) -> i3d_refit -> accessory_attach (pack on the back turned to
# face out, a dagger in each hand, the generated tail on Tail chain sb_30) -> compress-hd -> compress-textures -> heroes_hd
# -> hd_materials -> face_lock -> bake-maps -> face-rig. The tail chain is built by accessory_attach, so physics_rig adds none.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; P="$HERE/../artgen/sources/nettle"
PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"
run() { "$PY" -c "import bpy, runpy, sys; sys.argv = sys.argv[1:]; sys.path.insert(0, '$HERE'); runpy.run_path(sys.argv[0], run_name='__main__')" "$@"; }
W="$(wp "$(mktemp -d)")"; H1=nettle; mkdir -p "$W/prep" "$W/rig" "$W/fit" "$W/acc" "$W/fl"
run "$HERE/i3d_prep.py" -- "$P/nettle_body3.glb" $H1 "$W/prep" | grep '^\[prep\] tris'
# the hood: tip its top back so the fox snout sits above his brow and both eyes show from the battle camera (review
# 2026-12-05: the snout hid them at 33 degrees); the face below z 1.50 does not move (i3d_hood_tilt.py)
run "$HERE/i3d_hood_tilt.py" -- "$W/prep/${H1}_clean.blend" "$W/prep/${H1}_clean.blend" --z0 1.50 --z1 1.60 --pivot-y 0.15 --pivot-z 1.46 --deg 12 | grep -F '[hood]'
# the back of the hood: TRELLIS guessed it pale grey; repaint it as the hood's orange fur (the ears' white fronts and the
# face ruff are in front of y 0.06 and stay)
run "$HERE/i3d_repaint_pale.py" -- "$W/prep/${H1}_clean.blend" "$W/prep/${H1}_clean.blend" --box -0.3 0.3 0.06 1 1.33 1.72   --ref -0.12 0.12 -0.10 0.05 1.68 1.80 --all --flat 0.35 | grep -F '[repaint]'
run "$HERE/i3d_rig.py" -- --hero $H1 --clean "$W/prep/${H1}_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
(cd "$HERE/../models" && node i3d_refit.mjs $H1 "$W/rig/SB_Hero_${H1}_HD.glb" "$W/fit/SB_Hero_${H1}_HD.glb" | grep -E "pelvis|dropped")
cp "$W/rig/SB_Hero_${H1}_HD_albedo.jpg" "$W/fit/"
run "$HERE/accessory_attach.py" -- "$W/fit/SB_Hero_${H1}_HD.glb" "$W/acc" $H1 "$P/nettle_pack.glb:back" "$P/nettle_dagger2.glb:hand_r" \
  "$P/nettle_dagger2_l.glb:hand_l" "$P/nettle_tail.glb:tail" --size nettle_pack=0.48 --yaw nettle_pack=90 --fwd nettle_pack=0.06 \
  --size nettle_dagger2=0.44 --grip nettle_dagger2=0.17 --size nettle_dagger2_l=0.44 --grip nettle_dagger2_l=0.17 --size nettle_tail=0.80 \
  --tilt nettle_tail=40 --fwd nettle_tail=-0.05 --lift nettle_tail=0.05 --tris nettle_pack=1400 --tris nettle_dagger2=600 --tris nettle_dagger2_l=600 --tris nettle_tail=1200 | grep '^\[acc\]'
# the pack: TRELLIS painted it salmon; darken it to the portrait's leather brown (its texture is the atlas's first item
# square: x from the body width, the top half), keeping its shading
"$PY" -c "
from PIL import Image; import numpy as np, sys
p = sys.argv[1]; im = np.asarray(Image.open(p).convert('RGB')).astype(float); H, AW = im.shape[:2]; W = AW * 2 // 3
sq = im[0:H // 2, W:W + W // 2]; m = sq.sum(2) > 30
lum = sq.mean(2, keepdims=True); tgt = np.array([64.0, 41.0, 26.0]); ref = np.median(lum[m])
out = np.clip(tgt * np.clip(0.55 + 0.45 * lum / max(ref, 1), 0, 1.35), 0, 255); green = (sq[..., 1] > sq[..., 0] * 0.95)   # the bedroll stays green
sq[m & ~green] = out[m & ~green]; im[0:H // 2, W:W + W // 2] = sq
Image.fromarray((im + 0.5).astype('uint8')).save(p, quality=90); print('[pack] recoloured', int((m & ~green).sum()), 'texels')
" "$W/acc/SB_Hero_${H1}_HD_albedo.jpg"
cd "$HERE/../models"
node compress-hd.mjs "$W/acc" | tail -1
"$PY" compress-textures.py "$W/acc" | tail -1
rm -f heroes_hd/SB_Hero_${H1}_HD_*
cp "$W/acc/SB_Hero_${H1}_HD.glb" "$W/acc/SB_Hero_${H1}_HD_albedo.jpg" heroes_hd/
"$PY" "$HERE/hd_materials.py" heroes_hd $H1
node -e "const f=require('fs'),p='heroes_hd/index_mat.txt';let l=f.readFileSync(p,'utf8').split(/\r?\n/).filter(x=>x&&x!=='${H1}');if(f.existsSync('heroes_hd/SB_Hero_${H1}_HD_mat.png'))l.push('${H1}');l.sort();f.writeFileSync(p,l.join('\n')+'\n')"
"$PY" "$HERE/face_lock.py" "$HERE/face_lock.json" heroes_hd "$W/fl" $H1 && cp "$W/fl/SB_Hero_${H1}_HD.glb" heroes_hd/
node bake-maps.mjs $H1 --force | tail -1
node face-rig.mjs $H1 | tail -1
# review of run 47600774275: the hood's muzzle hid his face, the daggers were gripped at the wrist, the satchel read as a second tail
G="heroes_hd/SB_Hero_${H1}_HD.glb"; FORGE=../blenderforge
"$PY" $FORGE/hood_short.py $G $G --y0 1.48 --z0 0.10 --keep 0.3 --lift 0.09
node piece_seat.mjs $H1 | tail -1
"$PY" $FORGE/squash_spike.py $G --bones thigh_r --side -1 --at 0.20 --y 0.69,0.82 --z -0.06,0.09
paint() { "$PY" $FORGE/repaint_box.py heroes_hd $H1 --body "$@" | tail -1; }   # satchel tip and glove specks to leather; the spike's dark patch and a lilac patch to tunic orange
paint --box=0.06,0.34,0.55,1.02,-0.35,0.16 --lum 80 --sat 0.6 --to 92,52,30
paint --box=0.50,0.83,1.15,1.45,-0.2,0.1 --box=-0.83,-0.50,1.15,1.45,-0.2,0.1 --to 92,52,30
paint --box=-0.27,-0.185,0.745,0.83,-0.08,0.11 --dark 30 --to 119,48,19
paint --box=-0.25,0.05,0.76,0.93,-0.30,-0.02 --lum 30 --sat 0.78 --to 119,48,19
paint --box=0.55,0.83,1.15,1.45,-0.2,0.1 --box=-0.83,-0.55,1.15,1.45,-0.2,0.1 --lum 20 --tint 0.10 --to 82,47,27   # pink skin inside the fists
paint --box=0.68,0.83,1.15,1.45,-0.2,0.1 --box=-0.83,-0.68,1.15,1.45,-0.2,0.1 --lum 62 --sat 1.1 --to 82,47,27
paint --box=-0.29,-0.06,0.69,0.87,-0.25,0.03 --lum 35 --tint 0.12 --to 119,48,19   # lilac patch, back of the right hip
node bake-maps.mjs $H1 --force | tail -1
node forearm_twist.mjs $H1 | tail -1   # last: twist bones, so the right sleeve keeps its width in Sword_Attack (pinched to a point in run 48720522687)
