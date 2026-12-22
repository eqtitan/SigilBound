"""rib_lift.py - lift helm ribs that sit level with the dome and clear their baked-in shadow (L476).

Ulfgar's two side ribs rose about 1 mm over the dome (the front rib 2-5 mm) and their occlusion texels were near black, because the
map was baked with the ribs half buried: in the game only dark slivers came through and read as cracks in the helm.
Each rib vertex near or above the dome moves out from the helm's centre by LIFT; the buried underside stays, so no gap opens.
The occlusion is raised to at least AO on the ribs' own texels only (a texel another piece uses is left alone).
Usage: python rib_lift.py SRC.glb DST.glb AO_IN.jpg AO_OUT.jpg --dome A:B --ribs A:B,A:B [--lift 0.0025] [--ao 200] [--light A:B,A:B]
(vertex ranges, end included; --light pieces are not moved, only their occlusion is raised: his cheek plates)
"""
import argparse, io, sys
import numpy as np
from PIL import Image
import glb_io as G

p = argparse.ArgumentParser()
for a in ("src", "dst", "ao_in", "ao_out"): p.add_argument(a)
p.add_argument("--dome", required=True); p.add_argument("--ribs", required=True); p.add_argument("--lift", type=float, default=0.0025); p.add_argument("--ao", type=int, default=200); p.add_argument("--light", default="")
o = p.parse_args(); rng = lambda s: tuple(int(x) for x in s.split(":"))
H = G.Hero(o.src); inr = lambda r: (H.F >= r[0]).all(1) & (H.F <= r[1]).all(1); d0 = rng(o.dome); ribs = [rng(x) for x in o.ribs.split(",")]
T = H.V[H.F[inr(d0)]]; dv = H.V[d0[0]:d0[1] + 1]; C = (dv.min(0) + dv.max(0)) / 2; C[1] = dv[:, 1].min()
def dome_r(d):
    e1, e2, s = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0], C - T[:, 0]; q0 = np.cross(d, e2); det = (e1 * q0).sum(1)
    with np.errstate(all="ignore"): u = (s * q0).sum(1) / det; q = np.cross(s, e1); v = (q @ d) / det; t = (e2 * q).sum(1) / det
    k = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 0); return t[k].max() if k.any() else np.nan
V = H.V.copy(); own = np.zeros(len(H.F), bool)
for r in ribs:
    own |= inr(r); i = np.arange(r[0], r[1] + 1); q = H.V[i] - C; l = np.linalg.norm(q, axis=1); d = q / l[:, None]; g = l - np.array([dome_r(x) for x in d])
    # full lift for the outer face, none for the underside (6 mm and more below the dome), blended between so the sides stay closed
    k = np.nan_to_num(np.clip((g + 0.004) / 0.003, 0, 1)); V[i] = H.V[i] + d * (k * o.lift)[:, None]
    print(f"rib {r}: outer face {np.nanmedian(g[g > 0]) * 1000:.1f} mm over the dome -> {np.nanmedian((g + k * o.lift)[g > 0]) * 1000:.1f}, {int((k > 0).sum())} of {len(i)} vertices moved")
for x in filter(None, o.light.split(",")): own |= inr(rng(x))
im = Image.open(o.ao_in); A = np.asarray(im.convert("L")).copy(); h, w = A.shape
def mask(F, pad):
    m = np.zeros((h, w), bool)
    for uv in H.UV[F] * [w, h]:
        lo = np.maximum(np.floor(uv.min(0)).astype(int) - pad, 0); hi = np.minimum(np.ceil(uv.max(0)).astype(int) + pad, [w - 1, h - 1]); gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5)
        e = []; a1, a2 = uv[1] - uv[0], uv[2] - uv[0]; ar = a1[0] * a2[1] - a1[1] * a2[0]; s = np.sign(ar) or 1
        for a, b in ((0, 1), (1, 2), (2, 0)): n = uv[b] - uv[a]; e.append(s * (n[0] * (gy - uv[a][1]) - n[1] * (gx - uv[a][0])) / max(np.hypot(*n), 1e-9) >= -pad)
        m[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1] |= e[0] & e[1] & e[2]
    return m
mine = mask(H.F[own], 2) & ~mask(H.F[~own], 1); B = A.copy(); B[mine] = np.maximum(A[mine], o.ao)
print(f"occlusion: {int(mine.sum())} texels at {A[mine].mean():.0f} -> {B[mine].mean():.0f}; {int((mask(H.F[own], 0) & ~mine).sum())} texels shared with other pieces left alone")
im2 = Image.fromarray(B); im2 = im2.convert(im.mode); im2.save(o.ao_out, quality=95, subsampling=0)
j, b = G.load(o.src); b = bytearray(b); G.write_acc(b, j, j["meshes"][0]["primitives"][0]["attributes"]["POSITION"], V.astype(np.float32)); G.save(o.dst, j, b)
