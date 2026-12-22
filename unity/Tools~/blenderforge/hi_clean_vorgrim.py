"""TRELLIS-2 clean-up for Vorgrim's v3 body (character TD, 2026-12-21; hi_clean.py's method). Pieces are found by POSITION
(the generator splits vertices along UV seams). The body and every piece of 40 or more welded points is kept (the eyes, teeth and claws are their own small shells: 50-330 points; the
first try at 300 dropped both eyes); smaller floating chips are dropped. Textures are
written as JPEG (TRELLIS-2 sends WebP, which p0_part cannot read).
    blender -b --python hi_clean_vorgrim.py -- IN.glb OUT.glb [--list]"""
import bpy, bmesh, sys
import numpy as np
a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[0], a[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
me = ob.data; n = len(me.vertices)
co = np.zeros(n * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
key = np.round(co * 1e5).astype(np.int64); _, pid = np.unique(key, axis=0, return_inverse=True); pid = pid.ravel()
tri = np.zeros(len(me.polygons) * 3, np.int64); me.polygons.foreach_get('vertices', tri); tri = tri.reshape(-1, 3)
t = pid[tri]; m = pid.max() + 1
e0 = np.r_[t[:, 0], t[:, 1]]; e1 = np.r_[t[:, 1], t[:, 2]]
lab = np.arange(m)
while True:   # min-label propagation with pointer jumping
    lo = np.minimum(lab[e0], lab[e1]); new = lab.copy(); np.minimum.at(new, e0, lo); np.minimum.at(new, e1, lo)
    new = new[new]; new = new[new]
    if (new == lab).all(): break
    lab = new
_, lab = np.unique(lab, return_inverse=True); nc = lab.max() + 1; vl = lab[pid]
cnt = np.bincount(lab, minlength=nc)   # welded points per piece
drop = np.zeros(n, bool)
for c in np.argsort(-cnt):
    s = vl == c
    if "--list" in a and cnt[c] >= 50: print("piece", int(cnt[c]), co[s].min(0).round(3), co[s].max(0).round(3))
    if cnt[c] < 40: drop |= s
print("pieces", nc, "kept", int((cnt >= 40).sum()), "dropped verts", int(drop.sum()), "of", n)
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.where(drop)[0]], context='VERTS'); bm.to_mesh(me)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=95)
