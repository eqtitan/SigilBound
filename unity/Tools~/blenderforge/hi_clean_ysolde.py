"""TRELLIS-2 clean-up for Ysolde (regen-a, 2026-12-18). hi_clean.py's keep rule is Aveline's (one 100k-vertex body, the
shoes, face bits): on Ysolde it dropped her belt, buckle, pouches and the vest's side panels (pieces of 1-5k vertices
lying ON the body). Here every piece of 40 vertices or more is kept (all of hers lie on the body: belt, lacing, lips,
fingers); only crumbs go. Same position-based piece search as hi_clean.py (TRELLIS-2 splits vertices along UV seams).
    blender -b --python hi_clean_ysolde.py -- IN.glb OUT.glb"""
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
while True:
    lo = np.minimum(lab[e0], lab[e1]); new = lab.copy(); np.minimum.at(new, e0, lo); np.minimum.at(new, e1, lo)
    new = new[new]; new = new[new]
    if (new == lab).all(): break
    lab = new
_, lab = np.unique(lab, return_inverse=True); nc = lab.max() + 1; vl = lab[pid]
cnt = np.bincount(vl); drop = cnt[vl] < 40
print("pieces", nc, "dropped verts", int(drop.sum()), "pieces dropped", int((cnt < 40).sum()))
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.where(drop)[0]], context='VERTS'); bm.to_mesh(me)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=95)
