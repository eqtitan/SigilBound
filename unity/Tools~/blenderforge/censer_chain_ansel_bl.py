"""Blender half of censer_chain_ansel.py (regen-a, 2026-12-18): collapse-decimate the censer piece to N triangles.
Run with Blender's python:  censer_chain_ansel_bl.py IN.npz OUT.npz N   (IN: V, UV per vertex, F; OUT: V, UV, N, F).
The TRELLIS-2 censer's UV charts are split every few triangles, and Blender's collapse will not cross a UV seam (it left
1,124 of 1,200), so the geometry is decimated without UVs and every new triangle takes its UVs from the affine map of the
nearest original triangle that faces the same way (corners per face; normals smooth by position)."""
import sys, numpy as np, bpy
from mathutils.kdtree import KDTree

src, dst, n = sys.argv[1], sys.argv[2], int(sys.argv[3])
d = np.load(src); V, UV, F = d["V"], d["UV"], d["F"]
key = np.round(V / 1e-5).astype(np.int64); _, wid = np.unique(key, axis=0, return_inverse=True); wid = wid.ravel()
WV = np.zeros((wid.max() + 1, 3)); WV[wid] = V
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("c"); me.from_pydata([tuple(p) for p in WV], [], [tuple(int(wid[x]) for x in f) for f in F]); me.update()
o = bpy.data.objects.new("c", me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
m = o.modifiers.new("d", "DECIMATE"); m.ratio = n / len(me.polygons); m.use_collapse_triangulate = True
print("[censer-bl] polys in", len(me.polygons)); bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); me2 = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); me2.calc_loop_triangles()
NV = np.array([v.co[:] for v in me2.vertices]); NN = np.array([v.normal[:] for v in me2.vertices])
NF = np.array([[me2.loops[li].vertex_index for li in t.loops] for t in me2.loop_triangles])
# original triangles: centroids, normals, affine 3D -> UV maps
T = V[F]; C = T.mean(1); fn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-15
kd = KDTree(len(C))
for i, c in enumerate(C): kd.insert(c, i)
kd.balance()
out_v, out_uv, out_n, out_f = [], [], [], []
for f in NF:
    P3 = NV[f]; c = P3.mean(0); nf = np.cross(P3[1] - P3[0], P3[2] - P3[0]); nf /= np.linalg.norm(nf) + 1e-15
    best = None
    for co, i, dist in kd.find_n(c, 8):
        s = dist - 0.01 * (fn[i] @ nf)
        if best is None or s < best[0]: best = (s, i)
    i = best[1]; t = T[i]; e1, e2 = t[1] - t[0], t[2] - t[0]; nn = np.cross(e1, e2)
    M = np.linalg.inv(np.c_[e1, e2, nn])
    b = (M @ (P3 - t[0]).T).T[:, :2]
    uv = UV[F[i, 0]] + b[:, :1] * (UV[F[i, 1]] - UV[F[i, 0]]) + b[:, 1:2] * (UV[F[i, 2]] - UV[F[i, 0]])
    base = len(out_v)
    for k in range(3): out_v.append(P3[k]); out_uv.append(uv[k]); out_n.append(NN[f[k]])
    out_f.append([base, base + 1, base + 2])
np.savez(dst, V=np.array(out_v), UV=np.array(out_uv), N=np.array(out_n), F=np.array(out_f))
print("[censer-bl] decimated", len(F), "->", len(out_f), "tris")
