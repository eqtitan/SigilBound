#!/usr/bin/env bash
# Kaelith, REGENERATED through the hero pipeline (docs/sigilbound/art/HERO_PIPELINE.md, P0 route b, 2026-12-05, regen worker A).
#   bash build_kaelith.sh SOURCES_DIR [WORK_DIR]      SOURCES_DIR = unity/Tools~/artgen/sources/kaelith
# Why regenerated (real build 47546367580, action-sets reviewers): her gown was fully rigid and split over the legs when
# she lay down, the bodice sat in a ring gap at the waist, her left hand was a stiff claw, and the eclipse behind her
# head was a flat purple disc. Owner rule: every gown gets the physics standard.
# Steps:
#   1. p0_part fast path on the body (bodice, leggings, boots; gown and front veil off; open hands) and on the wings
#   2. the wings split into two closed halves (gear-physics' wing chains need each wing as its own island), joined into
#      one part; the crescent staff and the eclipse ring are modelled (props_kaelith.py: TRELLIS filled the crescent)
#   3. i3d_prep -> i3d_rig (BATCH["kaelith"]: P0-body recipe, back hair graded, sleeves stripped of hip weight)
#   4. accessory_attach: staff in the right hand, the ring on head_top, the wings on the back, and the gown from her
#      cloth swatch: a FULL ring from just under the bodice's point, tucked in, to the floor, on 8 x 3 Skirt chains
#      (the joint total stays under 48 with the wings' 8)
#   5. piece_tilt: the ring down and back behind the head (kept on Head)
#   6. compress-hd; then gear-physics' physics_rig.py adds the soft-wing chains sb_35/sb_36 (overrides.json "kaelith")
#      LAST; solid_check, tear_check. Result in WORK_DIR/final; build_kaelith_post.sh ships it.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SB_PY:-$(command -v py || command -v python)}"
W="$(wp "${2:-$(mktemp -d)}")"; mkdir -p "$W/p0" "$W/prep" "$W/rig" "$W/acc" "$W/t1" "$W/final"
( cd "$M" && node p0_part.mjs "$P/kaelith_body.glb" "$W/p0/kaelith_body.glb" --hero kaelith --tris 19000 | grep '^P0' )
( cd "$M" && node p0_part.mjs "$P/kaelith_wings.glb" "$W/p0/kaelith_wings_whole.glb" --hero kaelith --tris 3000 --tex 1024 | grep '^P0' )
"$PY" - "$W/p0/kaelith_wings_whole.glb" "$W/p0/kaelith_wings.glb" <<'PYEOF'
import bpy, bmesh, sys, math
src, dst = sys.argv[-2], sys.argv[-1]
SWEEP = float(__import__('os').environ.get('KAELITH_WING_SWEEP', '20'))   # degrees
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.data.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
# cut at the centre plane and cap each side: two closed islands (left and right wing) that just touch at the root
r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0))
cut = set(e for e in r["geom_cut"] if isinstance(e, bmesh.types.BMEdge))
bmesh.ops.split_edges(bm, edges=list(cut))
edges = [e for e in bm.edges if e.is_boundary]
if edges: bmesh.ops.holes_fill(bm, edges=edges, sides=0)
bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
# open a 1 cm gap between the halves: touching caps at x = 0 get welded back into one island by a later weld
seen = set()
for f in bm.faces:
    if f in seen: continue
    isl, stack = set(), [f]
    while stack:
        g = stack.pop()
        if g in isl: continue
        isl.add(g); stack.extend(h for e in g.edges for h in e.link_faces if h not in isl)
    seen |= isl
    vs = {v for g in isl for v in g.verts}; cx = sum(v.co.x for v in vs) / len(vs)
    for v in vs: v.co.x += 0.005 if cx > 0 else -0.005
    # sweep each wing back from its root (rotation about the vertical through the centre plane): flat in the body's
    # plane, the wing chain's line from root (waist) to tip (above the shoulder) crossed the upper arm in the bind T-pose
    # (PhysicsTests: sb_35_2 2.9 cm inside upperarm_l); swept back it clears the arms, as wings sit behind the shoulders
    ang = math.radians(SWEEP) * (1 if cx > 0 else -1); ca, sa = math.cos(ang), math.sin(ang)
    for v in vs: x, y = v.co.x, v.co.y; v.co.x, v.co.y = x * ca - y * sa, x * sa + y * ca
bm.to_mesh(ob.data); bm.free()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO"); print("[wings] split into two closed halves, 1 cm apart")
PYEOF
"$PY" "$HERE/props_kaelith.py" -- staff "$W/p0/kaelith_staff.glb" | grep '^\[props\]'
"$PY" "$HERE/props_kaelith.py" -- ring "$W/p0/kaelith_ring.glb" | grep '^\[props\]'
"$PY" "$HERE/props_kaelith.py" -- fist "$W/p0/kaelith_fist.glb" | grep '^\[props\]'
"$PY" "$HERE/i3d_prep.py" -- "$W/p0/kaelith_body.glb" kaelith "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero kaelith --clean "$W/prep/kaelith_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_kaelith_HD.glb" "$W/acc" kaelith \
  "$W/p0/kaelith_staff.glb:hand_r" "$W/p0/kaelith_fist.glb:fist_r" "$W/p0/kaelith_ring.glb:head_top" "$W/p0/kaelith_wings.glb:back" \
  --size kaelith_staff=1.5 --grip kaelith_staff=0.12 --tris kaelith_staff=2100 --size kaelith_fist=0.11 --size kaelith_ring=0.42 --tris kaelith_ring=4300 \
  --size kaelith_wings=1.3 --tris kaelith_wings=3200 \
  --skirt "$P/kaelith_skirt_swatch.png" --skirt-tint 52,30,74 --skirt-top 1.20 --skirt-hem 0.06 --skirt-gap 0 --skirt-tuck 0.008 --skirt-enclose 1.0 --skirt-enclose-top 0.13 --skirt-tiles 2 \
  --skirt-k 8 --skirt-j 3 | grep '^\[acc\]'
cd "$M"
cp "$W/acc/SB_Hero_kaelith_HD_albedo.jpg" "$W/t1/"; cp "$W/acc/SB_Hero_kaelith_HD_albedo.jpg" "$W/final/"
# the staff in her hand. In battle she plays her own action set (Sig_Kaelith_Idle, Glide, ShadowOrb, Regalia, EclipseTide,
# Hit, BigHit, Defeat, Win, Flourish; claude/action-sets-916fd3), animated to hold the staff along this bind-world line:
# 5-26 degrees off upright in idle, glide, hits, defeat and casts (the ult swings to 41), nothing under the floor in her
# defeat (models/grip_sweep.mjs --grip 0.12 --len 1.5). The shared clips it replaces (Walk, the hits, Defeat_Slump) held
# a hanging arm that no single direction suits (motion reviews r1-r4). Held 12% up from the butt so the butt clears the
# gown; every piece on the hand turns together (--all); the grip sits 7 cm past the wrist, on the line through her
# modelled fist's curled fingers (--out 0.070). The bind T-pose is never shown in game.
"$SYS_PY" "$HERE/prop_turn.py" "$W/acc/SB_Hero_kaelith_HD.glb" "$W/acc/turned.glb" hand_r 0.12 --all --dir -0.198,0.078,0.977 --out 0.070 && mv "$W/acc/turned.glb" "$W/acc/SB_Hero_kaelith_HD.glb"
node piece_tilt.mjs "$W/acc/SB_Hero_kaelith_HD.glb" "$W/t1/SB_Hero_kaelith_HD.glb" Head 0 0 -0.20 -0.14 | tail -1
# her tiara as the card has it, spikes and a violet gem (the generated one was rounded lumps), modelled at her brow and
# appended rigid on Head (the old lumps pulled inside it); its colours come from the staff's texels already in the atlas
# (black, gunmetal, violet; glTF v of the part: black 0.12, gunmetal 0.38, violet 0.62)
"$PY" "$HERE/props_kaelith.py" -- tiara "$W/p0/kaelith_tiara.glb" | grep '^\[props\]'
node append_part.mjs "$W/t1/SB_Hero_kaelith_HD.glb" "$W/t1/SB_Hero_kaelith_HD_albedo.jpg" "$W/p0/kaelith_tiara.glb" "$W/t1/SB_Hero_kaelith_HD.glb" Head   --inside 1.745,1.86,1.786,0.095,0.114 "0.0-0.2=20,17,25" "0.3-0.45=62,62,75" "0.5-0.7=110,35,160" | grep '^\[append\]'
# her veil (the card; the lead: no exception): a dark violet drape over the back of her head to the top of her shoulder
# blades, built round her own head and hair (models/veil_kaelith.mjs), on Head above the neck and spine_03 below it
node veil_kaelith.mjs "$W/t1/SB_Hero_kaelith_HD.glb" "$W/p0/kaelith_veil.glb" | grep '^\[veil\]'
node append_part.mjs "$W/t1/SB_Hero_kaelith_HD.glb" "$W/t1/SB_Hero_kaelith_HD_albedo.jpg" "$W/p0/kaelith_veil.glb" "$W/t1/SB_Hero_kaelith_HD.glb" Head   --blend spine_03:1.62,1.70 "0.7-1=56,31,80" "0.2-0.5=150,90,200" | grep '^\[append\] [0-9]'
node compress-hd.mjs "$W/t1" | tail -1
"$SYS_PY" "$HERE/physics_rig.py" "$W/t1/SB_Hero_kaelith_HD.glb" "$W/final/SB_Hero_kaelith_HD.glb" kaelith --keep-chains 2>&1 | tail -3
node solid_check.mjs "$W/final/SB_Hero_kaelith_HD.glb" | cut -c1-80
node tear_check.mjs "$W/final/SB_Hero_kaelith_HD.glb" | grep TEAR
echo "built $W/final/SB_Hero_kaelith_HD.glb"
