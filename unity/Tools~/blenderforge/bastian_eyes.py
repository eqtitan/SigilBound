"""Bastian, round 4: two matching eyes, and no background through his hairline.

    py bastian_eyes.py SRC.glb DST.glb X0 Y0 --alb IN OUT --ao IN OUT --nrm IN OUT        (X0 Y0: free atlas corner, albedo pixels, 184 x 88)

Eyes: each eyeball was 38 triangles on their own texture chips, so the two irises broke up differently (one a brown smudge). The
eyeballs also had holes: a loose speck of his becomes a backing behind each. The
eyeballs get one front projection each and one painted eye, the same on both sides; past the lids they are painted skin.
Hairline: the backstop inside the head (bastian_hair.py, the last 22 vertices) leaned back and narrowed upward, so it missed the
temple corners. The same vertices now follow the hairline. No triangle is added: he is 3 under his band."""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("x0", type=int); ap.add_argument("y0", type=int)
for k in ("--alb", "--ao", "--nrm"): ap.add_argument(k, nargs=2, required=True)
a = ap.parse_args(); h = G.Hero(a.src); F, V, U = h.F, h.V.copy(), h.UV.astype(float).copy(); alb = Image.open(a.alb[0]).convert("RGB"); W, H = alb.size
P, S = 88, 80 / 0.034                                                                # patch pitch and pixels per metre: 0.43 mm a texel
CX, CY = 0.034, 1.6985                                                               # an eyeball's middle (his left at +x)
_, k = np.unique((h.V * 1e5).round().astype(int), axis=0, return_inverse=True); k = k.ravel(); f = k[F]; n = k.max() + 1
_, cc = connected_components(coo_matrix((np.ones(2 * len(f)), (np.r_[f[:, 0], f[:, 1]], np.r_[f[:, 1], f[:, 2]])), (n, n)), False); fc = cc[f[:, 0]]; found = 0
for i in np.unique(fc):
    v = np.unique(F[fc == i]); lo, hi = h.V[v].min(0), h.V[v].max(0); s = 1 if lo[0] > 0 else -1
    if not (lo[1] > 1.682 and hi[1] < 1.7145 and lo[2] > 0.049 and hi[2] < 0.0815 and hi[2] - lo[2] < 0.017 and max(abs(lo[0]), abs(hi[0])) < 0.0495 and min(abs(lo[0]), abs(hi[0])) > 0.018): continue
    found += 1; U[v] = (np.c_[(h.V[v, 0] - s * CX) * S, (CY - h.V[v, 1]) * S] + [a.x0 + P / 2 + (P + 8 if s > 0 else 0), a.y0 + P / 2]) / [W, H]
print(found, "eye pieces"); assert found == 6
c = h.V[F].mean(1); d = (np.abs(np.abs(c[:, 0]) - .0313) < .0015) & (np.abs(c[:, 1] - 1.7063) < .001) & (np.abs(c[:, 2] - .0852) < .001)         # a loose black splinter over each lash: lid skin
q = np.unique(F[d]); q = q[~np.isin(q, F[~d])]; U[q] = [(a.x0 + P / 2) / W, (a.y0 + 6) / H]; print(d.sum(), "splinters,", len(q), "vertices")
once = np.bincount(F.ravel(), minlength=len(V)); near = lambda p, r=.0006: [np.where((np.abs(c - np.array(p) * [m, 1, 1]).max(1) < r) & (once[F] == 1).all(1))[0] for m in (-1, 1)]
for i in np.concatenate(near((.0211, 1.6979, .0779))): U[F[i]] = [(a.x0 + P / 2) / W, (a.y0 + 6) / H]       # the grey and purple corner chips
N = h.N.astype(float).copy()
for m, i in zip((-1, 1), near((.0261, 1.7014, .0806))):                               # the eyeballs have holes: a loose speck becomes the backing behind each
    assert len(i) == 1, i; v = F[i[0]]; T = np.array([(.024, 1.690, .0755), (.046, 1.690, .0725), (.0335, 1.7085, .0765)]) * [m, 1, 1]
    if np.cross(T[1] - T[0], T[2] - T[0])[2] < 0: T = T[[0, 2, 1]]
    V[v] = T; N[v] = (0, 0, 1); U[v] = (np.c_[(T[:, 0] - m * CX) * S, (CY - T[:, 1]) * S] + [a.x0 + P / 2 + (P + 8 if m > 0 else 0), a.y0 + P / 2]) / [W, H]
B = V[-22:]; assert np.allclose(B[:11, 1], 1.700, atol=1e-3) and np.allclose(B[11:, 1], 1.797, atol=1e-3)      # the backstop
bot = np.array([(.069, 1.700, -.012), (.066, 1.700, .012), (.056, 1.700, .030), (.039, 1.700, .0405), (.021, 1.700, .050)]); top = np.array([(.064, 1.775, -.004), (.058, 1.777, .023), (.049, 1.780, .039), (.036, 1.786, .047), (.020, 1.790, .051)])
for o, q, mid in ((0, bot, (0, 1.700, .0736)), (11, top, (0, 1.791, .053))): B[o:o + 5] = q * [-1, 1, 1]; B[o + 5] = mid; B[o + 6:o + 11] = q[::-1]
j, b = G.load(a.src); b = bytearray(b); A = j["meshes"][0]["primitives"][0]["attributes"]; G.write_acc(b, j, A["POSITION"], V.astype(np.float32)); G.write_acc(b, j, A["TEXCOORD_0"], U); G.write_acc(b, j, A["NORMAL"], N); G.save(a.dst, j, b)
# ---- the painted eye, 4 x oversampled; x, y in mm from the eyeball's middle, x toward the nose
im = np.asarray(alb).astype(float).copy(); Q = 4
ss = lambda lo, hi, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1)); mix = lambda c, d, w: c * (1 - w[..., None]) + np.array(d, float) * w[..., None]
for s in (-1, 1):
    g = (np.arange(P * Q) + .5) / Q - P / 2; X, Y = np.meshgrid(g / S * 1000, -g / S * 1000); nose = -s * X
    c = np.ones(X.shape + (3,)) * [132., 88., 90.]
    lid = -0.5 - 0.030 * np.clip(nose, 0, None) ** 2 - 0.012 * np.clip(nose, None, 0) ** 2; low = -8.0 + 0.045 * (nose + 1) ** 2      # upper and lower lid
    c = mix(c, (92, 56, 54), ss(-12.5, -8.5, Y) * (1 - ss(1, 5, Y)) * 0.16)                                        # the socket's own shade
    r = np.hypot(X, Y + 3.4); e = mix(np.ones(X.shape + (3,)) * [146, 128, 121], (98, 74, 70), ss(5, 13, np.abs(X)))                     # white, darker in the corners
    e = mix(e, (34, 20, 15), 1 - ss(4.7, 5.3, r)); e = mix(e, (84, 50, 30), (1 - ss(3.7, 4.6, r)) * 0.9); e = mix(e, (12, 8, 8), 1 - ss(1.8, 2.3, r))
    e *= (1 - 0.5 * ss(-3.0, 0, Y - lid))[..., None]                                                                                    # the upper lid's shade on the ball
    e = mix(e, (214, 200, 188), 1 - ss(0.7, 1.15, np.hypot(X - 1.7, Y + 1.9)))                                                           # one light, on the same side of both
    m = ss(-0.25, 0.25, lid - Y) * ss(-0.25, 0.25, Y - low); c = c * (1 - m[..., None]) + e * m[..., None]
    c = mix(c, (52, 30, 28), (1 - ss(0.25, 0.8, np.abs(Y - low))) * (Y < lid) * 0.75)                                                    # lower lash line
    c = c.reshape(P, Q, P, Q, 3).mean((1, 3)); x = a.x0 + (P + 8 if s > 0 else 0); im[a.y0:a.y0 + P, x:x + P] = c
Image.fromarray(im.round().clip(0, 255).astype(np.uint8)).save(a.alb[1], "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
for (src, dst), fill in ((a.ao, 215), (a.nrm, (128, 128, 255))):
    I = Image.open(src); q = np.asarray(I).copy(); sx, sy = I.width / W, I.height / H; q[int(a.y0 * sy):int((a.y0 + P) * sy) + 1, int(a.x0 * sx):int((a.x0 + 2 * P + 8) * sx) + 1] = fill
    Image.fromarray(q).save(dst, "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1")
