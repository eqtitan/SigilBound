"""Fit a perspective camera (yaw, pitch, distance, scale, centre) of the concept image to the generated mesh by silhouette IoU.
   python camfit_vorgrim.py P0_BODY.glb CONCEPT_CLEAN.png OUT_DIR [head]   -> OUT_DIR/cam_body.npy (or cam_head.npy, which starts
   from cam_body.npy and fits the head alone) and an overlay png to look at. The fits used for the shipped model are kept in
   artgen/sources/vorgrim/v3 (IoU 0.93 body, 0.82 head)."""
import sys, numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, sys.argv[0].replace("\\", "/").rsplit("/", 1)[0])
import glbmesh_min as glbmesh
from scipy import ndimage as ndi
from scipy.optimize import minimize
SRC, CON, OUT = sys.argv[1:4]; HEAD = len(sys.argv) > 4
m = glbmesh.load(SRC); P = m["P"]; I = m["I"]
con = np.asarray(Image.open(CON).convert("RGB")).astype(np.float32)
mask = np.abs(con - 228).max(2) > 26; lab, n = ndi.label(mask); mask = lab == 1 + np.argmax(ndi.sum(mask, lab, range(1, n + 1)))
H, W = mask.shape
def proj(p, P=P):
    yaw, pitch, d, s, cx, cy = p
    cyw, syw, cp, sp = np.cos(yaw), np.sin(yaw), np.cos(pitch), np.sin(pitch)
    x = P[:, 0] * cyw + P[:, 2] * syw; z = -P[:, 0] * syw + P[:, 2] * cyw; y = P[:, 1]
    y2 = y * cp - z * sp; z2 = y * sp + z * cp
    k = d / (d - z2)
    return np.stack([cx + s * x * k, cy - s * y2 * k, z2], 1)
if HEAD:
    base = np.load(OUT + "/cam_body.npy"); sel = P[:, 1] > 0.33; tri = I[sel[I].all(1)]
    q = proj(base); win = (int(q[sel, 0].min()) - 25, int(q[sel, 1].min()) - 25, int(q[sel, 0].max()) + 25, int(q[sel, 1].max()) - 6)
    print("head window", win)
else: tri = I; win = (0, 0, W, H)
x0, y0, x1, y1 = win; mk = mask[y0:y1, x0:x1]
def sil(p):
    q = proj(p); im = Image.new("L", (x1 - x0, y1 - y0), 0); d = ImageDraw.Draw(im); X = q[:, 0] - x0; Y = q[:, 1] - y0
    for t in tri: d.polygon([(X[t[0]], Y[t[0]]), (X[t[1]], Y[t[1]]), (X[t[2]], Y[t[2]])], fill=255)
    return np.asarray(im) > 0
def cost(p):
    if p[2] < 1.2: return 1.0
    sm = sil(p); return 1 - (sm & mk).sum() / max(1, (sm | mk).sum())
if HEAD: p0 = base.copy()
else:
    # start: straight on, 4 m away, the mesh's height on the silhouette's height and their centres together
    ys, xs = np.nonzero(mask); s0 = (ys.max() - ys.min()) / (P[:, 1].max() - P[:, 1].min())
    p0 = np.array([0.0, 0.0, 4.0, s0, xs.mean() - s0 * P[:, 0].mean(), (ys.max() + ys.min()) / 2 + s0 * (P[:, 1].max() + P[:, 1].min()) / 2])
best = (cost(p0), p0); print("start", best[0])
if not HEAD:
    for yaw in (-0.12, -0.06, 0, 0.06, 0.12):
        for pitch in (0.0, 0.08, 0.16, 0.24):
            for d in (2.0, 3.0, 5.0):
                p = p0.copy(); p[0], p[1], p[2] = yaw, pitch, d
                # recentre/scale to the bbox
                q = proj(p); ys, xs = np.where(mask); sc = (ys.max() - ys.min()) / (q[:, 1].max() - q[:, 1].min()); p[3] *= sc
                q = proj(p); p[4] += (xs.min() + xs.max()) / 2 - (q[:, 0].min() + q[:, 0].max()) / 2; p[5] += (ys.min() + ys.max()) / 2 - (q[:, 1].min() + q[:, 1].max()) / 2
                c = cost(p)
                if c < best[0]: best = (c, p)
    print("coarse", best[0], best[1].round(3))
r = minimize(cost, best[1], method="Nelder-Mead", options={"maxiter": 500, "xatol": 1e-3, "fatol": 1e-5, "initial_simplex": best[1] + np.vstack([np.zeros(6), np.diag([0.03, 0.03, 0.4, 10, 4, 4])])})
print("fit iou %.4f" % (1 - r.fun), r.x.round(4))
sm = sil(r.x); ov = con[y0:y1, x0:x1].copy(); ov[sm & ~mk] = (255, 0, 0); ov[mk & ~sm] = (0, 0, 255)
Image.fromarray(ov.astype(np.uint8)).save(OUT + ("/camfit_head.png" if HEAD else "/camfit_body.png"))
np.save(OUT + ("/cam_head.npy" if HEAD else "/cam_body.npy"), r.x)
