"""unbridge.py IN.glb OUT.glb --axis X,Y --radius R --wall W --box X0,X1,Y0,Y1,Z0,Z1 : cuts the faces that join a round part (a helm) to what
stands beside it. The P0 solidify step can weld two parts that nearly touch (Brega's right pauldron tip to his bucket helm); in the
strike those faces stretch from 2 to 20 cm and show as dark shards. Inside the box (metres at 1.85 m), faces with corners on both
sides of the cylinder of radius R about the axis X,Y go. Keep the box tight: a helm is not round, and a wide one takes its visor.
The open rims are filled, and the stub on the round part goes back to its wall. Run uv_unshare.py with the same --box next: the
filled faces have no texture place until then. Exits 1 if an edge stays open."""
import sys, bpy, bmesh, numpy as np
a = sys.argv[1:]; g = lambda k: [float(x) for x in a[a.index(k) + 1].split(",")]; ax, (R,), bx = g("--axis"), g("--radius"), g("--box")
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0]); o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); M = o.matrix_world
bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.active; bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)   # UVs live on the corners, so seams survive the weld
Z = [(M @ v.co).z for v in bm.verts]; z0 = min(Z); k = 1.85 / (max(Z) - z0); before = sum(e.is_boundary for e in bm.edges)
def rad(v): p = M @ v.co; return float(np.hypot(p.x * k - ax[0], p.y * k - ax[1]))
def hit(f):
    c = M @ f.calc_center_median(); q = (c.x * k, c.y * k, (c.z - z0) * k); r = [rad(v) for v in f.verts]
    return all(bx[2 * i] < q[i] < bx[2 * i + 1] for i in range(3)) and min(r) < R <= max(r)
cut = [f for f in bm.faces if hit(f)]; n = len(cut); bmesh.ops.delete(bm, geom=cut, context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
# walk each open rim against the direction of the face beside it, so a cap faces the right way and never joins two rims
nxt = {}
for e in bm.edges:
    if e.is_boundary: l = e.link_loops[0]; nxt.setdefault(l.link_loop_next.vert, []).append(l.vert)
loops = []
while any(nxt.values()):
    v = next(x for x, t in nxt.items() if t); path = [v]
    while nxt.get(path[-1]):
        w = nxt[path[-1]].pop()
        if w in path: q = path.index(w); loops.append(path[q:]); path = path[:q + 1]
        else: path.append(w)
new = []
for lp in loops:
    if len(lp) < 3 or bm.faces.get(lp): continue
    f = bm.faces.new(lp); f.normal_update(); new.append(f)
    for l in f.loops: l[uv].uv = (0, 0)   # uv_unshare.py gives them their own place
filled = len(new); print(f"[unbridge] rims of {[len(x) for x in loops]} corners"); bmesh.ops.triangulate(bm, faces=new)
# the stub the bridge left on the round part goes back to its wall (--wall: that wall's radius)
wall, ns_ = g("--wall")[0], 0
for v in bm.verts:
    p = M @ v.co; q = (p.x * k, p.y * k, (p.z - z0) * k); r = rad(v)
    if all(bx[2 * i] - .02 < q[i] < bx[2 * i + 1] + .02 for i in range(3)) and wall < r < R:
        t = wall / r; w = p.copy(); w.x = (ax[0] + (q[0] - ax[0]) * t) / k; w.y = (ax[1] + (q[1] - ax[1]) * t) / k; v.co = M.inverted() @ w; ns_ += 1
print(f"[unbridge] {ns_} stub corners set back to radius {wall}")
bm.normal_update(); left = sum(e.is_boundary for e in bm.edges) - before; bm.to_mesh(o.data); bm.free(); bpy.ops.export_scene.gltf(filepath=a[1], export_format="GLB")
print(f"[unbridge] {n} faces cut, {filled} filled, open edges {before} before, {left:+d} after"); sys.exit(1 if left > 0 else 0)
