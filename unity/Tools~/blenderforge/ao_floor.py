"""ao_floor.py HERO.glb AO.jpg --bone B --top M --floor V : the up-facing faces within M metres of the top of bone B's mesh get at
least AO value V. Brega's open, flat helm lid baked three near-black texels on its rim with nothing above them."""
import sys, bpy, numpy as np
from PIL import Image
a = sys.argv[1:]; g = lambda k: a[a.index(k) + 1]; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0]); n = 0
im = Image.open(a[1]).convert("L"); A = np.array(im); H, W = A.shape; o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); gi = o.vertex_groups[g("--bone")].index; uv = o.data.uv_layers.active.data; M = o.matrix_world
on = [any(x.group == gi and x.weight > .9 for x in v.groups) for v in o.data.vertices]; top = max((M @ v.co).z for v, k in zip(o.data.vertices, on) if k)
for p in o.data.polygons:
    if not all(on[i] for i in p.vertices) or (M @ p.center).z < top - float(g("--top")) or (M.to_3x3() @ p.normal).normalized().z < .7: continue
    u = np.array([[uv[l].uv[0] * W, (1 - uv[l].uv[1]) * H] for l in p.loop_indices][:3]); d = np.linalg.det(np.array([u[1] - u[0], u[2] - u[0]]))
    if abs(d) < 1e-9: continue
    for y in range(max(0, int(u[:, 1].min()) - 1), min(H, int(u[:, 1].max()) + 2)):
        for x in range(max(0, int(u[:, 0].min()) - 1), min(W, int(u[:, 0].max()) + 2)):
            b = ((x + .5 - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y + .5 - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y + .5 - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x + .5 - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = 1 / abs(d) ** .5
            if b > -e and c > -e and b + c < 1 + e and A[y, x] < 255 * float(g("--floor")): A[y, x] = int(255 * float(g("--floor"))); n += 1
Image.fromarray(A).save(a[1], quality=92); print(f"[ao] {n} texels raised")
