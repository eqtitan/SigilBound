"""Morwenna's generated body, before rigging: her seat stood 19 cm behind her spine and her hips 40 cm wide, so they came through
the skirt and held it off into her hands. Her hair hung to her waist as a flat board (the card: shoulder length, wavy) and her
shoulder feathers were half the card's size. Eased in smoothly between the waist and the upper thighs; nothing else moves.
    python morw_shape.py -- CLEAN.blend      (i3d_prep.py's output, changed in place)"""
import bpy, math, sys
f = sys.argv[sys.argv.index("--") + 1]; bpy.ops.wm.open_mainfile(filepath=f)
s = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(max((x - a) / (b - a), 0.0), 1.0))
for o in [o for o in bpy.data.objects if o.type == "MESH"]:
    iw = o.matrix_world.inverted(); n = 0; before = max((o.matrix_world @ v.co).y for v in o.data.vertices if 0.9 < (o.matrix_world @ v.co).z < 1.2)
    for v in o.data.vertices:
        p = o.matrix_world @ v.co; w = s(0.72, 0.95, p.z) * (1 - s(1.10, 1.26, p.z))
        if w <= 0 or abs(p.x) > 0.205 or (p.z > 1.0 and abs(p.x) > 0.215): continue
        if p.y > 0.045: p.y -= w * 0.62 * (p.y - 0.045)
        p.x *= 1 - 0.10 * w; v.co = iw @ p; n += 1
    for v in o.data.vertices:
        p = o.matrix_world @ v.co; a = math.atan2(p.x, p.y)
        if p.y > 0.055 and 1.28 < p.z < 1.62 and abs(p.x) < 0.135 and v.normal.length and p.y > 0.055 + 0.05 * s(1.52, 1.40, p.z):   # the hanging hair: half as long
            p.z = 1.62 - (1.62 - p.z) * 0.52; h = 1
        else: h = 0
        if (h or p.z > 1.60) and (p.y > 0.01 or abs(p.x) > 0.075) and p.z < 1.76:                # and wavy, its ends turned out
            w = s(1.76, 1.60, p.z); k = 1 + w * (0.07 * math.sin(p.z * 68 + a * 2.2) + 0.10 * s(1.54, 1.46, p.z)); p.x *= k; p.y *= k
        if abs(p.x) > 0.165 and p.z > 1.465:                                                      # the shoulder feathers: 1.6 times as long
            q = (1 if p.x > 0 else -1); e = 1 + 0.6 * s(0.165, 0.20, abs(p.x)); p.x = q * (0.165 + (abs(p.x) - 0.165) * e); p.z = 1.49 + (p.z - 1.49) * e
        v.co = iw @ p
    print(f"[morw] {n} vertices eased in; seat {before:.3f} -> {max((o.matrix_world @ v.co).y for v in o.data.vertices if 0.9 < (o.matrix_world @ v.co).z < 1.2):.3f} m behind the spine")
bpy.ops.wm.save_mainfile(filepath=f)
