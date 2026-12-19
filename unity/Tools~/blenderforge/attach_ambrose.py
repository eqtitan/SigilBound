"""accessory_attach.py for Ambrose: the key ring hangs from his belt at the FRONT left, below the buckle, as on his card and
the owner's concept B (regen worker A, 2026-12-18).

    bpyenv python attach_ambrose.py -- SWING_DEG FRONT_X FRONT_Z <the accessory_attach.py arguments>

accessory_attach's hip_l:hang puts the anchor at the side of the hip (pelvis + 0.17 x, pushed out of the hip band); on Ambrose
the ring then hung against the coat's flare and read as at the back hip in the build, and stuck up off his back when he lay
face down. This wrapper runs accessory_attach with two changes, applied to a copy of its source text in memory (the shared
file is untouched):
  1. the hip_l:hang anchor is moved to the front surface of the body at (FRONT_X, FRONT_Z) (Blender frame: his left = +x,
     front = -y), 1.2 cm proud of it, and the chain swings forward (-y), not sideways;
  2. the swing search tries only SWING_DEG (its 3 degree steps; SWING_DEG < 0 keeps the tool's own search).
If a second hero needs a front hang, accessory_attach should take a hip_l:front socket instead."""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
i = sys.argv.index("--")
deg, fx, fz = float(sys.argv[i + 1]), float(sys.argv[i + 2]), float(sys.argv[i + 3]); del sys.argv[i + 1:i + 4]
src = open(os.path.join(HERE, "accessory_attach.py"), encoding="utf-8").read()
A1 = "            N = a.links; PITCH, RMAJ, RMIN = 0.024, 0.0075, 0.0024\n"
B1 = ("            if sock == 'hip_l':\n"
      f"                _b = [p for p in BP if abs(p.z - {fz}) < 0.03 and abs(p.x - {fx}) < 0.03]\n"
      f"                anc = Vector(({fx}, min(p.y for p in _b) - 0.012, {fz})); sx = 0; _front = True\n"
      "            else: _front = False\n" + A1)
A2 = "            out_dir = Vector((sx, 0, 0)) if sx else Vector((0, 1, 0))\n"
B2 = "            out_dir = Vector((sx, 0, 0)) if sx else Vector((0, -1 if _front else 1, 0))\n"
A3 = "            for step in range(0, 21):\n"
B3 = A3 if deg < 0 else f"            for step in [{int(round(deg / 3))}]:\n"
for a_, b_ in ((A1, B1), (A2, B2), (A3, B3)):
    assert src.count(a_) == 1, a_
    src = src.replace(a_, b_)
g = {"__name__": "__main__", "__file__": os.path.join(HERE, "accessory_attach.py")}
exec(compile(src, "accessory_attach.py (attach_ambrose)", "exec"), g)
