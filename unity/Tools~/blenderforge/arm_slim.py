"""Slims the root of very thick arms on a cleaned image-to-3D body, before i3d_rig (Holt, 2026-12-11).
An arm as deep as its own swing cannot pass a raised-arm pose whatever the weights: the skin under it has to squash and stretch by
about radius x angle / blend width. This lifts the underside of the upper arm (and the armpit with it) by a smooth field of position
only, so nothing tears and the top of the shoulder, the bracers and the hands stay where they are.
    run arm_slim.py -- IN.blend OUT.blend --shoulder 0.33,1.41 --elbow 0.57,1.25 --keep 0.68 [--depth 0.22]"""
import bpy, sys, argparse
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
ap.add_argument("--shoulder", required=True); ap.add_argument("--elbow", required=True)
ap.add_argument("--keep", type=float, default=0.7, help="how much of the underside's depth is left")
ap.add_argument("--depth", type=float, default=0.22, help="metres from the arm's axis down to the armpit")
ap.add_argument("--front", type=float, default=1.0, help="how much of the depth front to back is left"); ap.add_argument("--y", type=float, default=0.09)
ap.add_argument("--top", type=float, default=1.0, help="how much of the height above the axis is left")
ap.add_argument("--knee", help="z,y,keep: the back of the trouser at knee height z, behind y, keeps this share of its depth (+-16 cm)")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
sx, sz = map(float, a.shoulder.split(",")); ex, ez = map(float, a.elbow.split(","))
def ss(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)
bpy.ops.wm.open_mainfile(filepath=a.src); ob = next(o for o in bpy.data.objects if o.type == "MESH"); mw = ob.matrix_world; mi = mw.inverted(); n = 0; top = 0
for v in ob.data.vertices:
    p = mw @ v.co; x = abs(p.x); axis = sz + (x - sx) / (ex - sx) * (ez - sz) if x > sx else sz
    below = axis - p.z
    along = ss((x - (sx - 0.07)) / 0.10) * (1 - ss((x - (ex - 0.10)) / 0.14))          # in from the ribs, out before the bracer
    near = 1 - ss((below - a.depth) / 0.22)                                              # nothing sideways on the flank
    if a.front < 1 and along * near > 1e-4: p.y = a.y + (p.y - a.y) * (1 - (1 - a.front) * along * near); v.co = mi @ p
    if below <= 0:
        if a.top < 1 and along > 1e-4: p.z = axis + (p.z - axis) * (1 - (1 - a.top) * along); v.co = mi @ p
        continue
    fall = below if below < a.depth else a.depth * (1 - ss((below - a.depth) / 0.22))     # the flank under the armpit eases back
    d = (1 - a.keep) * fall * along
    if d > 1e-5: p.z += d; v.co = mi @ p; n += 1; top = max(top, d)
if a.knee:
    kz, ky, kk = map(float, a.knee.split(",")); m = 0
    for v in ob.data.vertices:
        p = mw @ v.co; w = ss(1 - abs(p.z - kz) / 0.16)
        if w > 0 and p.y > ky: p.y = ky + (p.y - ky) * (1 - (1 - kk) * w); v.co = mi @ p; m += 1
    print(f"[slim] back of the knees: {m} vertices")
bpy.ops.wm.save_as_mainfile(filepath=a.dst); print(f"[slim] {n} vertices lifted, most {top * 100:.1f} cm")
