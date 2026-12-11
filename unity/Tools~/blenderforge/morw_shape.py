"""Morwenna's generated body, before rigging: her seat stood 19 cm behind her spine and her hips 40 cm wide, so they came through
the skirt and held it off into her hands. Eased in smoothly between the waist and the upper thighs; nothing else moves.
    python morw_shape.py -- CLEAN.blend      (i3d_prep.py's output, changed in place)"""
import bpy, sys
f = sys.argv[sys.argv.index("--") + 1]; bpy.ops.wm.open_mainfile(filepath=f)
s = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(max((x - a) / (b - a), 0.0), 1.0))
for o in [o for o in bpy.data.objects if o.type == "MESH"]:
    iw = o.matrix_world.inverted(); n = 0; before = max((o.matrix_world @ v.co).y for v in o.data.vertices if 0.9 < (o.matrix_world @ v.co).z < 1.2)
    for v in o.data.vertices:
        p = o.matrix_world @ v.co; w = s(0.72, 0.95, p.z) * (1 - s(1.10, 1.26, p.z))
        if w <= 0 or abs(p.x) > 0.205 or (p.z > 1.0 and abs(p.x) > 0.215): continue
        if p.y > 0.045: p.y -= w * 0.62 * (p.y - 0.045)
        p.x *= 1 - 0.10 * w; v.co = iw @ p; n += 1
    print(f"[morw] {n} vertices eased in; seat {before:.3f} -> {max((o.matrix_world @ v.co).y for v in o.data.vertices if 0.9 < (o.matrix_world @ v.co).z < 1.2):.3f} m behind the spine")
bpy.ops.wm.save_mainfile(filepath=f)
