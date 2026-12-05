"""Tip a generated hood (or hat brim) back, smoothly, so it stops covering the face (Nettle, review 2026-12-05: his fox
hood's snout sat on his brow and hid his eyes from the battle camera, 33 degrees above; the portrait has the snout above
his forehead). Run between i3d_prep.py and i3d_rig.py on the cleaned mesh (Blender coords: -y = front, z up).

Every vertex above --z0 turns about an axis along x through (--pivot-y, --pivot-z), by --deg times a weight that rises
smoothly from 0 at z0 to 1 at --z1: the face and neck below z0 stay exactly where they are, the hood's top and snout
turn back as one, and nothing tears in between. --front FRONT_Y keeps vertices in front of that y and below z1 (the
face itself) still. Positive degrees tip the top backward (the snout rises).

    python i3d_hood_tilt.py CLEAN.blend OUT.blend --z0 1.44 --z1 1.56 --pivot-y 0.05 --pivot-z 1.42 --deg 14 [--front -0.10]
"""
import sys, math, argparse
import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
ap.add_argument("--z0", type=float, required=True); ap.add_argument("--z1", type=float, required=True)
ap.add_argument("--pivot-y", type=float, required=True); ap.add_argument("--pivot-z", type=float, required=True)
ap.add_argument("--deg", type=float, required=True); ap.add_argument("--front", type=float, default=None)
a = ap.parse_args(argv)
bpy.ops.wm.open_mainfile(filepath=a.src)
o = next(x for x in bpy.data.objects if x.type == "MESH"); mw = o.matrix_world; inv = mw.inverted()
th = math.radians(a.deg); moved = 0; rise = None
for v in o.data.vertices:
    p = mw @ v.co
    if p.z <= a.z0: continue
    if a.front is not None and p.y < a.front and p.z < a.z1: continue
    t = min(1.0, (p.z - a.z0) / (a.z1 - a.z0)); w = t * t * (3 - 2 * t); ang = -th * w   # -angle about +x: the top goes to +y (back)
    dy, dz = p.y - a.pivot_y, p.z - a.pivot_z
    ny, nz = dy * math.cos(ang) - dz * math.sin(ang), dy * math.sin(ang) + dz * math.cos(ang)
    q = p.copy(); q.y, q.z = a.pivot_y + ny, a.pivot_z + nz
    if rise is None or p.y < rise[0].y: rise = (p.copy(), q.copy())
    v.co = inv @ q; moved += 1
o.data.update()
bpy.ops.wm.save_as_mainfile(filepath=a.dst)
fr = f"; frontmost hood point y {rise[0].y:.3f} z {rise[0].z:.3f} -> y {rise[1].y:.3f} z {rise[1].z:.3f}" if rise else ""
print(f"[hood] {moved} vertices tipped back up to {a.deg:.0f} deg about y {a.pivot_y}, z {a.pivot_z}{fr}")
