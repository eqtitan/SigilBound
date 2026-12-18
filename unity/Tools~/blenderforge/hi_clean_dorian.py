"""TRELLIS-2 clean-up for Dorian (regen-a, 2026-12-18), after hi_clean.py (Aveline v3). His mesh came back as one body
shell, two coat buttons as their own pieces and two specks of under 40 vertices: keep every piece of 100 vertices or more
(the buttons sit on the coat), drop the rest. Pieces are found by POSITION (the generator splits vertices along UV seams).
Textures are written as JPEG (TRELLIS-2 sends WebP, which p0_part cannot read).
    blender -b --python hi_clean_dorian.py -- IN.glb OUT.glb"""
import bpy, bmesh, sys
import numpy as np
src, dst = sys.argv[-2], sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
me = ob.data; n = len(me.vertices)
co = np.zeros(n * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
key = np.round(co * 1e5).astype(np.int64); _, pid = np.unique(key, axis=0, return_inverse=True); pid = pid.ravel()
tri = np.zeros(len(me.polygons) * 3, np.int64); me.polygons.foreach_get('vertices', tri); tri = tri.reshape(-1, 3)
a = pid[tri]; m = pid.max() + 1
e0 = np.r_[a[:, 0], a[:, 1]]; e1 = np.r_[a[:, 1], a[:, 2]]
lab = np.arange(m)
while True:   # min-label propagation with pointer jumping
    lo = np.minimum(lab[e0], lab[e1]); new = lab.copy(); np.minimum.at(new, e0, lo); np.minimum.at(new, e1, lo)
    new = new[new]; new = new[new]
    if (new == lab).all(): break
    lab = new
_, lab = np.unique(lab, return_inverse=True); vl = lab[pid]
cnt = np.bincount(vl); drop = cnt[vl] < 100
print("pieces", len(cnt), "sizes", sorted(cnt.tolist(), reverse=True)[:8], "dropped verts", int(drop.sum()))
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.where(drop)[0]], context='VERTS'); bm.to_mesh(me)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=95)
