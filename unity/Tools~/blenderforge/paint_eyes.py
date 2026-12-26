"""Paint a pair of eyes onto an image-to-3D hero's face texture (Nettle, review 2026-12-05: the generator laid his hair
fringe over the eyes, so the face read as eyeless at menu distance while his portrait has clear green eyes).

Each eye is an almond (ellipse) on the frontmost surface of the face seen from the front: white, an iris of the given
colour with a darker rim, a dark pupil and a highlight, and a dark upper lash line, so it reads as an eye at menu
distance and as a dark dot at battle distance. Only texels of triangles that face the camera and are the frontmost
surface at that point are painted (a z-buffer of the head box), so the hood or ears behind are never touched. Only the
albedo changes; mesh, UVs and weights stay.

    python paint_eyes.py HERO.glb ALBEDO_IN ALBEDO_OUT --eyes XL,Y XR,Y [--size RX,RY] [--iris R,G,B]
      positions in the GLB's model space (metres, the hero facing +Z), as face_rig.json; size = one eye's half width
      and half height (default 0.013,0.0065)
"""
import sys, os, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst")
ap.add_argument("--eyes", nargs=2, required=True); ap.add_argument("--size", default="0.013,0.0065"); ap.add_argument("--iris", default="96,140,58")
a = ap.parse_args()
eyes = [tuple(float(v) for v in e.split(",")) for e in a.eyes]; rx, ry = (float(v) for v in a.size.split(",")); iris = np.array([float(v) for v in a.iris.split(",")])
h = G.Hero(a.glb); V, F, UV = h.V.astype(float), h.F, h.UV % 1.0
img = np.asarray(Image.open(a.src).convert("RGB")).astype(float).copy(); H, W = img.shape[:2]

# triangles near the eyes that face the camera (+Z)
fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fz = fn[:, 2] / (np.linalg.norm(fn, axis=1) + 1e-12)
C = V[F].mean(1); near = np.zeros(len(F), bool)
for ex, ey in eyes: near |= (np.abs(C[:, 0] - ex) < rx * 2.5) & (np.abs(C[:, 1] - ey) < ry * 4)
cand = np.nonzero(near & (fz > 0.2))[0]
# z-buffer over the eye boxes (1 mm cells) from those triangles
res = 0.0005; x0 = min(e[0] for e in eyes) - rx * 2; x1 = max(e[0] for e in eyes) + rx * 2; y0 = min(e[1] for e in eyes) - ry * 3; y1 = max(e[1] for e in eyes) + ry * 3
NX, NY = int((x1 - x0) / res) + 1, int((y1 - y0) / res) + 1; zb = np.full((NY, NX), -1e9)
def bary(p, a_, b_, c_):
    v0, v1, v2 = b_ - a_, c_ - a_, p - a_; d = v0[0] * v1[1] - v1[0] * v0[1]
    if abs(d) < 1e-14: return None
    l1 = (v2[0] * v1[1] - v1[0] * v2[1]) / d; l2 = (v0[0] * v2[1] - v2[0] * v0[1]) / d; return 1 - l1 - l2, l1, l2
for t in cand:
    P = V[F[t]]; lo = np.floor((P[:, :2].min(0) - [x0, y0]) / res).astype(int); hi = np.ceil((P[:, :2].max(0) - [x0, y0]) / res).astype(int)
    for j in range(max(lo[1], 0), min(hi[1], NY - 1) + 1):
        for i in range(max(lo[0], 0), min(hi[0], NX - 1) + 1):
            p = np.array([x0 + i * res, y0 + j * res]); b = bary(p, P[0, :2], P[1, :2], P[2, :2])
            if b and min(b) >= -1e-3: zb[j, i] = max(zb[j, i], b[0] * P[0, 2] + b[1] * P[1, 2] + b[2] * P[2, 2])

def colour(x, y, base):
    """The eye's colour at model point (x, y), or None outside both eyes."""
    for ex, ey in eyes:
        dx, dy = (x - ex) / rx, (y - ey) / ry; r = dx * dx + dy * dy
        if r > 1.0: continue
        if dy > 0.55 and r > 0.35: return np.array([30.0, 22.0, 20.0])                     # upper lash line
        ir = np.hypot((x - ex) / (ry * 1.05), (y - ey) / (ry * 1.05))
        if ir < 0.28: return np.array([18.0, 16.0, 14.0])                                    # pupil
        if ir < 1.0:
            hl = np.hypot((x - ex + ry * 0.35) / ry, (y - ey - ry * 0.4) / ry) < 0.22
            return np.array([250.0, 250.0, 245.0]) if hl else iris * (0.75 + 0.25 * (1 - ir)) if ir < 0.85 else iris * 0.55
        return np.array([236.0, 232.0, 226.0]) * (0.85 + 0.15 * (1 - r))                      # white, shaded at the corners
    return None

painted = 0
for t in cand:
    P = V[F[t]]; T = UV[F[t]] * [W, H]
    u0, v0_ = np.floor(T.min(0)).astype(int); u1, v1_ = np.ceil(T.max(0)).astype(int)
    for yy in range(max(v0_, 0), min(v1_, H - 1) + 1):
        for xx in range(max(u0, 0), min(u1, W - 1) + 1):
            b = bary(np.array([xx + 0.5, yy + 0.5]), T[0], T[1], T[2])
            if not b or min(b) < -0.02: continue
            q = b[0] * P[0] + b[1] * P[1] + b[2] * P[2]
            i, j = int((q[0] - x0) / res), int((q[1] - y0) / res)
            if not (0 <= i < NX and 0 <= j < NY) or q[2] < zb[j, i] - 0.004: continue   # not the frontmost surface here
            c = colour(q[0], q[1], img[yy, xx])
            if c is not None: img[yy, xx] = c; painted += 1
Image.fromarray(np.clip(img + 0.5, 0, 255).astype(np.uint8)).save(a.dst, quality=95)
print(f"{os.path.basename(a.glb)}: {painted} texels painted for {len(eyes)} eyes on {len(cand)} front triangles")
