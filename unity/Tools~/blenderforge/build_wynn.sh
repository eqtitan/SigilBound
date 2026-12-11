#!/usr/bin/env bash
# Wynn Brightfeather, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05,
# regen worker A). Template: build_odo.sh.
#   bash build_wynn.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/wynn
# Steps:
#   1. p0_part fast path on the v2 body (the generator's own mesh and paint; TRELLIS faced it sideways: --yaw -90)
#   2. the generator-grey lining in both tunic side slits repainted from the cloth round it (mid-grey neutral patches)
#   3. quiver and falcon through p0_part; the bow too, then TRELLIS's invented crossing rod (an "arrow") cut off, the
#      bow closed again with p0_part, and a bowstring added (add_string.py)
#   4. i3d_prep -> i3d_rig (BATCH["wynn"]: P0-body recipe, tunic skirt graded onto the pelvis)
#   5. accessory_attach: quiver on the back, bow in the right hand, falcon on head_top (it stands the bird upright)
#   6. piece_tilt: quiver slung 15 deg and rebound to spine_02 (spine_03 swung it into the head); falcon moved down onto the
#      left pauldron and rebound to spine_03 (on the fist it lay sideways whenever the arm hung; on clavicle_l it tipped
#      into his hair when the arm rose)
#   7. compress-hd, solid_check, tear_check. Result in WORK_DIR/final; heroes_hd, bake-maps, face-rig and colliders follow.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-$(command -v py || command -v python)}"   # a Python with numpy, scipy and Pillow (the slit repaint)
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/t1" "$W/final"

# 1-3. parts
( cd "$M" && node p0_part.mjs "$P/wynn_body_v2.glb" "$W/p0/wynn_body_v2.glb" --hero wynn --yaw -90 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/wynn_quiver.glb" "$W/p0/wynn_quiver.glb" --hero wynn --tris 900 --tex 512 | grep '^P0' )
# the falcon: TRELLIS stood it on a perch bar that floated above the pauldron (round-3 review). The bar was cut once and the
# bird closed again (p0_part --remesh, see 0.12%); that result is kept as a source (p0/wynn_falcon2.glb) because a fresh
# remesh of the cut mesh is not repeatable (one re-run closed at 1.07% and failed the gate)
# round 6: the falcon is modelled (falcon_wynn.py). TRELLIS's bird was thin feather plates: mirrored, re-closed and
# cored it still showed slits at the neck and wings on the hero page (rounds 3-5). Closed solids by construction.
"$PY" "$HERE/falcon_wynn.py" -- "$W/p0/wynn_falcon.glb" | grep '^\[falcon\]'
( cd "$M" && node p0_part.mjs "$P/wynn_bow.glb" "$W/p0/wynn_bow.glb" --hero wynn --tris 1000 --tex 512 --remesh | grep '^P0' )
# the slit lining: extract the body texture, repaint, put it back
( cd "$M" && node -e "
const {NodeIO}=require('@gltf-transform/core');
(async()=>{const d=await new NodeIO().read('$W/p0/wynn_body_v2.glb'); require('fs').writeFileSync('$W/p0/body_tex.png', d.getRoot().listTextures()[0].getImage());})()" )
"$SYS_PY" - "$W/p0/body_tex.png" <<'PYEOF'
# mid-grey neutral patches (60+ texels): the slit lining the generator never saw; diffuse the warm cloth round them in
import sys, numpy as np
from PIL import Image
from scipy import ndimage
f = sys.argv[1]; im = np.array(Image.open(f).convert("RGB")).astype(np.float32) / 255
mx = im.max(-1); mn = im.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3)
neutral = (sat < 0.12) & (mx > 0.30) & (mx < 0.75)
lab, n = ndimage.label(neutral); sizes = ndimage.sum(np.ones_like(mx), lab, range(1, n + 1))
grey = np.isin(lab, np.nonzero(sizes >= 60)[0] + 1)
out = im.copy(); known = ~grey
for _ in range(200):
    if known.all(): break
    acc = np.zeros_like(out); cnt = np.zeros(mx.shape)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        k = np.roll(np.roll(known, dy, 0), dx, 1); acc += np.roll(np.roll(out, dy, 0), dx, 1) * k[..., None]; cnt += k
    new = (~known) & (cnt > 0); out[new] = acc[new] / cnt[new][:, None]; known |= new
for _ in range(20):
    blur = ndimage.uniform_filter(out, (3, 3, 1)); out[grey] = blur[grey]
Image.fromarray((out * 255).clip(0, 255).astype(np.uint8)).save(f)
print("[slits] repainted %d texels" % grey.sum())
PYEOF
( cd "$M" && node -e "
const {NodeIO}=require('@gltf-transform/core'); const fs=require('fs');
(async()=>{const io=new NodeIO(); const d=await io.read('$W/p0/wynn_body_v2.glb'); d.getRoot().listTextures()[0].setImage(new Uint8Array(fs.readFileSync('$W/p0/body_tex.png'))).setMimeType('image/png'); await io.write('$W/p0/wynn_body_v2.glb', d);})()" )
# the bow: cut TRELLIS's crossing rod (faces near mid-height away from the grip), close it again
"$PY" - "$W/p0/wynn_bow.glb" "$W/p0/wynn_bow_norod.glb" <<'PYEOF'
import bpy, bmesh, sys, numpy as np
src, dst = sys.argv[-2], sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o = [o for o in bpy.data.objects if o.type == "MESH"][0]
bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
V = np.array([v.co[:] for v in bm.verts]); x, z = V[:, 0], V[:, 2]
gx = np.median(x[(np.abs(z) > 0.06) & (np.abs(z) < 0.12)])
rod = (np.abs(z) < 0.045) & (np.abs(x - gx) > 0.055)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if any(rod[v.index] for v in f.verts)], context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.to_mesh(o.data); bm.free()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB")
print("[bow] crossing rod cut: %d vertices" % rod.sum())
PYEOF
( cd "$M" && node p0_part.mjs "$W/p0/wynn_bow_norod.glb" "$W/p0/wynn_bow2.glb" --hero wynn --tris 900 --tex 512 --remesh | grep '^P0' )
# the bowstring TRELLIS left out (round-4 reviews): a thin cord between the limb tips (same stem, so --size/--grip keys hold)
mkdir -p "$W/p0s"; "$PY" "$HERE/add_string.py" -- "$W/p0/wynn_bow2.glb" "$W/p0s/wynn_bow2.glb" | grep '^\[string\]'

# 4-5. rig and parts
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/wynn_body_v2.glb" wynn "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero wynn --clean "$W/prep/wynn_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_wynn_HD.glb" "$W/acc" wynn "$W/p0/wynn_quiver.glb:back" "$W/p0s/wynn_bow2.glb:hand_r" \
  "$W/p0/wynn_falcon.glb:head_top" --size wynn_quiver=0.55 --size wynn_bow2=1.05 --grip wynn_bow2=0.5 --size wynn_falcon=0.118 \
  --tris wynn_quiver=900 --tris wynn_bow2=950 --tris wynn_falcon=1700 | grep '^\[acc\]'

# 6. quiver slung on spine_02, falcon onto the left pauldron
cd "$M"
cp "$W/acc/SB_Hero_wynn_HD_albedo.jpg" "$W/t1/"; cp "$W/acc/SB_Hero_wynn_HD_albedo.jpg" "$W/final/"
node piece_tilt.mjs "$W/acc/SB_Hero_wynn_HD.glb" "$W/t1/SB_Hero_wynn_HD.glb" spine_03 15 0 0 0.015 --to spine_02 | tail -1
# on spine_03, not clavicle_l: the clavicle tipped the bird into his hair when the left arm rose (round-3 rig review);
# smaller and further out and back so it sits below his eye line from the battle-left camera (round-3 art review)
node piece_tilt.mjs "$W/t1/SB_Hero_wynn_HD.glb" "$W/final/SB_Hero_wynn_HD.glb" Head 0 ${BIRD:-0.205 -0.350 -0.045} --to spine_03 | tail -1
# own bones for the two back parts (anim-polish's floor rule swings acc_ bones clear of the ground in lying clips: the
# quiver cut through the floor in Death01, lead's check on run 47546412323). Nothing moves until the client drives them.
mv "$W/final/SB_Hero_wynn_HD.glb" "$W/t1/t2.glb"
node acc_bone.mjs "$W/t1/t2.glb" "$W/t1/t3.glb" spine_02 acc_quiver h:0.7 | tail -1
node acc_bone.mjs "$W/t1/t3.glb" "$W/final/SB_Hero_wynn_HD.glb" spine_03 acc_falcon bottom | tail -1

# 7. compress and check
node compress-hd.mjs "$W/final" | tail -1
# the hand closes round what it holds with the hero's own fingers (hero-solids' fist_wrap.mjs)
node fist_wrap.mjs "$W/final/SB_Hero_wynn_HD.glb" "$W/final/SB_Hero_wynn_HD.glb" --knuckle 0.075 --shaft 0.018 --half 0.013 --stretch 1.3 --thumb-from 0.05 --thumb-below -0.01 --level 1 --seat 0.006 | tail -1
node fist_wrap.mjs "$W/final/SB_Hero_wynn_HD.glb" --check | tail -1
node solid_check.mjs "$W/final/SB_Hero_wynn_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_wynn_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_wynn_HD.glb"
# After heroes_hd (copy, lift_dark, compress-textures, bake-maps, face-rig): the face detail pass, from the committed paint
# (artgen/sources/wynn/closeup/face_paint.png, made by artgen/gemini_edit.mjs with closeup/prompt_face.txt on the render):
#   node project_paint.mjs render wynn OUT face=0,0,0,1.70,0.02,0.14
#   node project_paint.mjs bake wynn OUT face=<sources>/closeup/face_paint.png@3@Head,neck_01 --radius 16 --size 2048
#   then OUT/SB_Hero_wynn_HD_albedo.jpg through compress-textures.py (q82 + sb-tex-v1) into heroes_hd, bake-maps --force.
# Then the grey strips in the tunic side slits on the final atlas (the round-3 review found the slit lining still grey;
# texels located by rendering side_l/side_r with triangle ids):
#   python models/seed_repaint.py heroes_hd/SB_Hero_wynn_HD_albedo.jpg 0.483,0.476 0.475,0.448 0.474,0.438 0.477,0.430 0.542,0.219
#   then compress-textures.py and bake-maps --force.
# And the pale flecks on the hair crown (located by a top-down triangle-id render of the head):
#   python models/seed_repaint.py heroes_hd/SB_Hero_wynn_HD_albedo.jpg 0.198,0.025 0.195,0.028 0.428,0.034 0.431,0.033 \
#     0.246,0.991 0.248,0.987 0.539,0.325 0.540,0.319 0.545,0.323 0.542,0.318 0.543,0.321 0.532,0.306 --sat 0.24 --hi 0.62
