"""Ambrose's greatcoat skirt as a vertex set (regen worker A, 2026-12-18), for the weight rules in i3d_landmarks_hero_ambrose.py.

    bpyenv python coat_ambrose.py -- PREP/ambrose_clean.blend OUT.npy [TOP_Z]

Below TOP_Z (default 0.86 m: under the belt, where the open coat and the trousers are separate surfaces) every vertex goes
to the nearer, along the surface, of two seed sets: the trouser legs (below the coat hem, z < 0.30) and the coat (more than
20 cm from the leg line). Box or distance tests cannot tell them apart (the lining sits 1-3 cm off the trousers at the knee),
and the voxel remesh joined coat and trousers in a few places, so plain connectivity cannot either: the surface distance
splits each join in its middle. Writes the positions of the coat vertices (Blender metres, prep frame)."""
import bpy, bmesh, sys, heapq, numpy as np
argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = argv[0], argv[1]; TOP = float(argv[2]) if len(argv) > 2 else 0.86
bpy.ops.wm.open_mainfile(filepath=src)
ob = bpy.data.objects["Body"]
bm = bmesh.new(); bm.from_mesh(ob.data); bm.transform(ob.matrix_world); bm.verts.ensure_lookup_table()
H, K, A = np.array([0.13, 0.04, 0.89]), np.array([0.235, 0.06, 0.47]), np.array([0.275, 0.08, 0.11])   # the leg line (landmarks)
def legd(p):
    x = abs(p[0]); z = p[2]
    a = K + (H - K) * (z - K[2]) / (H[2] - K[2]) if z > K[2] else A + (K - A) * (z - A[2]) / (K[2] - A[2])
    return float(np.hypot(x - a[0], p[1] - a[1]))
low = {v.index for v in bm.verts if v.co.z < TOP}
dist, lab, pq = {}, {}, []
for i in low:
    p = bm.verts[i].co
    s = "leg" if p.z < 0.30 else "coat" if legd(p) > 0.20 and p.z < 0.80 else None
    if s: dist[i] = 0.0; lab[i] = s; heapq.heappush(pq, (0.0, i, s))
while pq:
    d, i, s = heapq.heappop(pq)
    if d > dist.get(i, 1e9) or lab[i] != s: continue
    v = bm.verts[i]
    for e in v.link_edges:
        w = e.other_vert(v)
        if w.index not in low: continue
        nd = d + e.calc_length()
        if nd < dist.get(w.index, 1e9): dist[w.index] = nd; lab[w.index] = s; heapq.heappush(pq, (nd, w.index, s))
P = np.array([tuple(bm.verts[i].co) for i in low if lab.get(i) == "coat"])
n_leg = sum(1 for i in low if lab.get(i) == "leg")
print(f"[coat] below {TOP} m: {len(P)} coat vertices, {n_leg} leg vertices, {len(low) - len(P) - n_leg} unreached")
np.save(dst, P); print(f"[coat] -> {dst}")
