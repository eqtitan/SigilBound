# Take the hidden inner wall out of a hollow body, between i3d_prep and i3d_rig (regen worker A, Fabian, 2026-12-11).
#   python outer_skin.py -- IN_clean.blend OUT_clean.blend [--rays 160] [--share 0.06]
# TRELLIS makes thick clothes as two walls a few cm apart. Nobody can see the inner one, but it is skinned too, it takes
# its weights from whatever bone is near, and in motion it comes out through the outer wall (Fabian's flanks).
# A face is kept when at least --share of the rays from it get away from the body (a sliver seen up a sleeve is not enough). Kept and dropped areas are smoothed first, so the edge
# between them is a clean ring. Each ring left open is capped, with its own rim's paint, so the body is closed again.
import bpy, bmesh, sys, math, argparse
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--rays", type=int, default=160); ap.add_argument("--share", type=float, default=0.06)
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
bpy.ops.wm.open_mainfile(filepath=a.src)
ob = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons))
bm = bmesh.new(); bm.from_mesh(ob.data); n0 = len(bm.faces); uvl = bm.loops.layers.uv.active
open0 = sum(len(e.link_faces) != 2 for e in bm.edges); bm.faces.ensure_lookup_table(); bm.normal_update(); tree = BVHTree.FromBMesh(bm)
g = math.pi * (3 - math.sqrt(5)); D = [Vector((math.cos(i * g) * math.sqrt(1 - z * z), math.sin(i * g) * math.sqrt(1 - z * z), z)) for i in range(a.rays) for z in (1 - 2 * (i + .5) / a.rays,)]
seen = {}
for f in bm.faces:
    o = f.calc_center_median() + f.normal * 1e-4
    H = [d for d in D if d.dot(f.normal) > 0.05]; seen[f] = sum(tree.ray_cast(o, d)[0] is None for d in H) >= a.share * len(H)
raw = sum(not v for v in seen.values())
for _ in range(3):   # single faces deep in a fold stay with their neighbours
    new = {}
    for f in bm.faces:
        nb = [seen[h] for e in f.edges for h in e.link_faces if h is not f]; k = sum(nb)
        new[f] = True if k == len(nb) else False if k == 0 else seen[f] or (k * 2 > len(nb))
    seen = new
# hidden patches smaller than 60 faces are folds, not a wall: kept
left = {f for f in bm.faces if not seen[f]}; drop = set()
while left:
    q = [left.pop()]; part = set(q)
    while q:
        for e in q.pop().edges:
            for h in e.link_faces:
                if h in left: left.discard(h); part.add(h); q.append(h)
    if len(part) >= 60: drop |= part; print("[outer] hidden wall of %d faces" % len(part))
while True:   # where the edge of the wall touches itself in one point, that point's faces go too, so every rim is a plain loop
    more = {f for v in {v for f in drop for v in f.verts} if sum(len({h in drop for h in e.link_faces}) == 2 for e in v.link_edges) > 2 for f in v.link_faces} - drop
    if not more: break
    drop |= more
bmesh.ops.delete(bm, geom=list(drop), context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
rim = {e for e in bm.edges if len(e.link_faces) == 1}; caps = 0
while rim:
    e0 = rim.pop(); loop = [e0]; v = e0.verts[1]
    while v is not e0.verts[0]:
        e = next(e for e in v.link_edges if e in rim); rim.discard(e); loop.append(e); v = e.other_vert(v)
    vs = {v for e in loop for v in e.verts}; c = bm.verts.new(sum((v.co for v in vs), Vector()) / len(vs)); z = [v.co.z for v in vs]
    print("[outer] rim of %d edges capped, z %.2f..%.2f" % (len(loop), min(z), max(z)))
    for e in loop:
        l = e.link_loops[0]; u, w = l.vert, l.link_loop_next.vert; uu, uw = l[uvl].uv.copy(), l.link_loop_next[uvl].uv.copy()
        f = bm.faces.new((w, u, c)); f.smooth = True; f.material_index = l.face.material_index; caps += 1
        for k, t in zip(f.loops, (uw, uu, uu)): k[uvl].uv = t
bm.to_mesh(ob.data); opn = sum(len(e.link_faces) != 2 for e in bm.edges); ob.data.update()
print("[outer] %d faces, %d unseen, %d dropped, %d caps -> %d faces; open edges %d -> %d" % (n0, raw, len(drop), caps, len(bm.faces), open0, opn))
bpy.ops.wm.save_as_mainfile(filepath=a.dst)
