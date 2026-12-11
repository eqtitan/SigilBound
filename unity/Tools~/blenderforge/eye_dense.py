"""More triangles round a hero's eyes, so the Blink shape closes them smoothly (an image-to-3D face has 5-10 vertices per
eye and the lid crumples: Solenne, 2026-12-11). Splits the edges inside a box round each eye on i3d_prep's clean blend, flat
(the surface does not move; UVs are interpolated), neighbours re-triangulated so no crack opens.

    python eye_dense.py HERO_clean.blend X Z RX RZ [ROUNDS]     eye centre +-X, height Z, box half sizes, metres (hero faces -Y)"""
import bpy, bmesh, sys
a = [x for x in sys.argv[1:] if x != "--"]; f = a[0]; X, Z, RX, RZ = map(float, a[1:5]); rounds = int(a[5]) if len(a) > 5 else 2
bpy.ops.wm.open_mainfile(filepath=f)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons)); mw = o.matrix_world
bm = bmesh.new(); bm.from_mesh(o.data); n0 = len(bm.verts)
ymin = min((mw @ v.co).y for v in bm.verts if abs((mw @ v.co).z - Z) < RZ * 2)
for _ in range(rounds):
    ed = []
    for e in bm.edges:
        m = mw @ ((e.verts[0].co + e.verts[1].co) / 2)
        if abs(abs(m.x) - X) < RX and abs(m.z - Z) < RZ and m.y < ymin + 0.06 and e.calc_length() > 0.003: ed.append(e)
    bmesh.ops.subdivide_edges(bm, edges=ed, cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f_ for f_ in bm.faces if len(f_.verts) > 3])
bm.to_mesh(o.data); print(f"[eyes] {n0} -> {len(bm.verts)} verts, {len(o.data.polygons)} tris"); bm.free()
bpy.ops.wm.save_mainfile()
