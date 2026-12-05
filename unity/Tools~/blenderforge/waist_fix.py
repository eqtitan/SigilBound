"""Brega's front waist plate (follow-up 2026-12-05, owner "fix old faults next"): the plate under the belt buckle was split
between the pelvis, the spine and BOTH thighs, so a lunge pulled it into a pale sliver (Sword_Attack 1-2, real build
47492662575). Vertices in the box (glTF metres: |x| < X, front z > Z, Y0 < y < Y1) give their thigh weights to the pelvis,
all of it at the middle of the box and fading to none at its edges.
In place, nothing else changes.
    python waist_fix.py SRC DST [X Z Y0 Y1 YT]        (brega: the defaults, 0.08 0.12 0.90 1.02 1.04)"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc, save

def fix(src, dst, X=0.08, Z=0.12, Y0=0.90, Y1=1.02, YT=1.04, YB=0.0):
    h = glbio.Hero(src); j, b = glbio.load(src); binb = bytearray(b)
    V, W, J = h.V, h.W.copy(), h.J.copy()
    pel = h.jnames.index("pelvis"); th = [h.jnames.index("thigh_l"), h.jnames.index("thigh_r")]
    sel = (np.abs(V[:, 0]) < X) & (V[:, 2] > Z) & (V[:, 1] > Y0) & (V[:, 1] < Y1)
    n = 0
    yc, yh = (Y0 + Y1) / 2, (Y1 - Y0) / 2
    for v in np.nonzero(sel)[0]:
        m = np.isin(J[v], th) & (W[v] > 0)
        if not m.any(): continue
        # all of the thigh share at the middle of the box, none at its sides, top and bottom: no hard edge in the weights
        f = max(0.0, 1 - abs(V[v, 0]) / X) * max(0.0, 1 - abs(V[v, 1] - yc) / yh)
        f = f * f * (3 - 2 * f)
        w = (W[v][m] * f).sum(); W[v][m] *= (1 - f)
        k = np.nonzero((J[v] == pel) & (W[v] > 0))[0]
        if len(k): W[v][k[0]] += w
        else:
            z = np.nonzero(W[v] <= 0)[0]
            if len(z): J[v][z[0]] = pel; W[v][z[0]] = w
            else: W[v] /= W[v].sum()
        n += 1
    # the flanks above the belt (y > YT) also carried a thigh share (10-15% at chest height, bone heat): a lunge pulled them
    # into pale slivers at the hips. Faded out over 8 cm above YT onto the vertex's own spine or pelvis weight.
    sp = [h.jnames.index(b) for b in ("spine_01", "spine_02", "spine_03", "pelvis")]; up = 0
    for v in np.nonzero(V[:, 1] > YT)[0]:
        m = np.isin(J[v], th) & (W[v] > 0)
        if not m.any(): continue
        f = min(1.0, (V[v, 1] - YT) / 0.08)
        w = (W[v][m] * f).sum(); W[v][m] *= (1 - f)
        k = [i for i in range(4) if J[v][i] in sp and W[v][i] > 0]
        if k: W[v][max(k, key=lambda i: W[v][i])] += w
        else: W[v] /= W[v].sum()
        up += 1
    # the hip plates (tassets) just above the hip joints, YB..YT: led by the thighs, they swung out past the hip silhouette in a
    # lunge as pale blades (Sword_Attack 1-2, real builds 47492662575 and 47503583797). Their thigh share fades onto the pelvis
    # from nothing at YB to all of it 10 cm higher, so the plates stay on the hips.
    # Optional (YB > 0) and NOT used on Brega: it raised his stretch area 425 -> 614 and the slivers turned out to be hole caps.
    tas = 0
    for v in (np.nonzero((V[:, 1] > YB) & (V[:, 1] <= YT))[0] if YB > 0 else []):
        m = np.isin(J[v], th) & (W[v] > 0)
        if not m.any(): continue
        f = min(1.0, (V[v, 1] - YB) / 0.10)
        w = (W[v][m] * f).sum(); W[v][m] *= (1 - f)
        k = np.nonzero((J[v] == pel) & (W[v] > 0))[0]
        if len(k): W[v][k[0]] += w
        else:
            z = np.nonzero(W[v] <= 0)[0]
            if len(z): J[v][z[0]] = pel; W[v][z[0]] = w
            else: W[v] /= W[v].sum()
        tas += 1
    n = (n, up, tas)
    at = j["meshes"][0]["primitives"][0]["attributes"]
    write_acc(binb, j, at["JOINTS_0"], J); write_acc(binb, j, at["WEIGHTS_0"], W); save(dst, j, binb)
    return n

if __name__ == "__main__":
    a = sys.argv; print(fix(a[1], a[2], *[float(x) for x in a[3:9]]))
