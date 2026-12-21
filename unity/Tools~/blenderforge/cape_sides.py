"""Widen a cape that cuts through the ribs, so the skin at the armpits stays under it (Bastian, round 3, real build cf01315b).

    py cape_sides.py SRC.glb DST.glb [--margin 0.010] [--y0 1.12] [--y1 1.44] [--iters 6]

cape_clear.py pushes straight back, which does nothing where the cape wraps round the side of the body. Here every cape
vertex between y0 and y1 is pushed out from the body's axis until it stands `margin` outside the torso (the outer layer of
the cloth by its thickness more). Only POSITION and NORMAL change: order, UVs, weights and chains stay.

--maps: cloth that sat inside the body was baked near black (albedo and AO). Texels of the cape's faces that were inside, or
within 1.5 cm of it, and darker than 80 % of the clean cape round them (same height, 40 nearest) take that colour; AO the same."""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
ap.add_argument("--margin", type=float, default=0.010); ap.add_argument("--y0", type=float, default=1.12); ap.add_argument("--y1", type=float, default=1.44)
ap.add_argument("--top", type=float, default=0.022, help="most push at y 1.42 and up")
ap.add_argument("--maps", nargs=4, metavar=("ALB", "AO", "ALB_OUT", "AO_OUT"), help="repaint the cloth that was inside the body")
ap.add_argument("--iters", type=int, default=6); a = ap.parse_args()
h = G.Hero(a.src); j, b = G.load(a.src); b = bytearray(b); A = j["meshes"][0]["primitives"][0]["attributes"]
V = h.V.astype(float); F = h.F; wid = G.weld(h.V); comp = G.components(F, wid); nw = wid.max() + 1
dn = np.array([h.jnames[d] for d in h.J[np.arange(len(V)), h.W.argmax(1)]])
sb = np.array([n.startswith("sb_") for n in dn])
cid = np.bincount(comp[sb[F].any(1)]).argmax(); cape = comp == cid                 # the cape: the piece with most chain faces
tor = np.array([n in ("spine_01", "spine_02", "spine_03") for n in dn])
tid = max((k for k in np.unique(comp) if k != cid), key=lambda k: (np.ptp(V[F[comp == k]].reshape(-1, 3)[:, 1]) > 0.4) * tor[F[comp == k]].sum())
body = F[comp == tid]; print("cape piece", cid, cape.sum(), "faces; torso piece", tid, len(body))
ZC = -0.015                                                                        # the body's axis (x 0) in z
def section(y):                                                                    # torso radius by angle at height y (farthest crossing)
    ang = np.linspace(-np.pi, np.pi, 181); r = np.zeros(181); p = V[body]; s = p[:, :, 1] - y
    for q, t in zip(p[(s.min(1) < 0) & (s.max(1) > 0)], s[(s.min(1) < 0) & (s.max(1) > 0)]):
        e = [q[i] + (q[k] - q[i]) * (t[i] / (t[i] - t[k])) for i, k in ((0, 1), (1, 2), (2, 0)) if t[i] * t[k] < 0]
        if len(e) < 2: continue
        for u in np.linspace(0, 1, 6):
            v = e[0] + (e[1] - e[0]) * u; k = int(round((np.arctan2(v[0], v[2] - ZC) + np.pi) / (2 * np.pi) * 180)); r[k] = max(r[k], np.hypot(v[0], v[2] - ZC))
    ok = r > 0; return np.interp(ang, ang[ok], r[ok])
ys = np.arange(a.y0 - 0.02, a.y1 + 0.02, 0.01); R = np.minimum(np.array([section(y) for y in ys]), 0.235)
cv = np.unique(F[cape]); W0 = np.zeros((nw, 3)); cnt = np.bincount(wid, minlength=nw); np.add.at(W0, wid, V); W0 /= cnt[:, None]
cw = np.unique(wid[cv]); q = W0[cw]; rad = np.hypot(q[:, 0], q[:, 2] - ZC); th = np.arctan2(q[:, 0], q[:, 2] - ZC)
fy = np.clip((q[:, 1] - ys[0]) / 0.01, 0, len(ys) - 1.001); i0 = fy.astype(int); fy = fy - i0
fa = (th + np.pi) / (2 * np.pi) * 180; k0 = np.minimum(fa.astype(int), 179); fa = fa - k0
Rt = (R[i0, k0] * (1 - fa) + R[i0, k0 + 1] * fa) * (1 - fy) + (R[i0 + 1, k0] * (1 - fa) + R[i0 + 1, k0 + 1] * fa) * fy
fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); N = np.zeros((nw, 3))
for k in range(3): np.add.at(N, wid[F[cape][:, k]], fn[cape])
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
out = (N[cw] * np.c_[np.sin(th), 0 * th, np.cos(th)]).sum(1) > 0
fade = np.clip((q[:, 1] - a.y0) / 0.06, 0, 1) * np.clip((a.y1 - q[:, 1]) / 0.01, 0, 1)
need = np.clip(Rt + a.margin + np.where(out, 0.007, 0) - rad, 0, np.interp(q[:, 1], [1.36, 1.42], [0.06, a.top])) * fade
idx = -np.ones(nw, int); idx[cw] = np.arange(len(cw)); fw = idx[wid[F[cape]]]
nb = [set() for _ in cw]
for t in fw:
    for i in range(3): nb[t[i]].update(t)
push = need.copy()
for _ in range(a.iters):
    push = np.array([0.4 * push[i] + 0.6 * np.mean([push[k] for k in n]) for i, n in enumerate(nb)]); push = np.maximum(push, need)
d = np.zeros((nw, 3)); d[cw] = np.c_[np.sin(th), 0 * th, np.cos(th)] * push[:, None]
V2 = V.copy(); V2[cv] += d[wid[cv]]
fn = np.cross(V2[F[:, 1]] - V2[F[:, 0]], V2[F[:, 2]] - V2[F[:, 0]]); N2 = np.zeros((nw, 3)); N1 = N * 0
for k in range(3): np.add.at(N2, wid[F[cape][:, k]], fn[cape])
N2 /= np.maximum(np.linalg.norm(N2, axis=1, keepdims=True), 1e-12)
Nn = G.acc(j, b, A["NORMAL"]).astype(float); mv = cv[np.linalg.norm(d[wid[cv]], axis=1) > 5e-4]
Nn[mv] += N2[wid[mv]] - N[wid[mv]]; Nn[mv] /= np.maximum(np.linalg.norm(Nn[mv], axis=1, keepdims=True), 1e-9)   # keep the split edges
G.write_acc(b, j, A["POSITION"], V2.astype(np.float32)); G.write_acc(b, j, A["NORMAL"], Nn.astype(np.float32)); G.save(a.dst, j, b)
print(f"{(push > 5e-4).sum()} of {len(cw)} cape vertices moved, at most {push.max() * 1000:.0f} mm")

if a.maps:
    from PIL import Image, ImageDraw
    from scipy import ndimage
    from scipy.spatial import cKDTree
    inside = np.zeros(nw, bool); inside[cw] = need > 0
    fi = np.where(cape & inside[wid[F]].any(1))[0]; band = np.where(cape & (V[F].mean(1)[:, 1] > a.y0 - 0.25) & ~inside[wid[F]].any(1))[0]
    for src, dst, mode, q_, kw in ((a.maps[0], a.maps[2], "RGB", 82, dict(progressive=True)), (a.maps[1], a.maps[3], "L", 88, {})):
        im = np.asarray(Image.open(src).convert(mode)).astype(np.float32); H, W = im.shape[:2]
        im = im.reshape(H, W, -1); uv = h.UV * [W, H]; lum = im.mean(2)
        def tex(faces, grow=0):                                                    # texels of the faces, with their place on the cape
            ys_, xs_, ps_ = [], [], []
            for t in faces:
                c3 = uv[F[t]]; lo = np.maximum(np.floor(c3.min(0)).astype(int) - 1, 0); hi = np.minimum(np.ceil(c3.max(0)).astype(int) + 2, [W, H])
                m = Image.new("L", tuple(int(v) for v in hi - lo), 0); ImageDraw.Draw(m).polygon([tuple(v) for v in c3 - lo], fill=255)
                y_, x_ = np.where(np.asarray(m) > 0); y_ = y_ + lo[1]; x_ = x_ + lo[0]
                T = np.c_[c3, np.ones(3)]
                if abs(np.linalg.det(T)) < 1e-9: continue
                l = np.clip(np.c_[x_ + .5, y_ + .5, np.ones(len(x_))] @ np.linalg.inv(T), 0, 1); ys_.append(y_); xs_.append(x_); ps_.append(l @ V2[F[t]])
            return np.concatenate(ys_), np.concatenate(xs_), np.concatenate(ps_)
        by, bx, bp = tex(band); good = lum[by, bx] > np.percentile(lum[by, bx], 35); tree = cKDTree(bp[good]); gc = im[by, bx][good]
        ty, tx, tp = tex(fi); _, k = tree.query(tp, k=60); ref = gc[k].mean(1); w = np.clip((0.92 - lum[ty, tx] / np.maximum(ref.mean(1), 1)) / 0.12, 0, 1)[:, None]
        im[ty, tx] = im[ty, tx] * (1 - w) + ref * w
        done = np.zeros((H, W), bool); done[ty, tx] = True; cov = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cov)
        for t in F: dr.polygon([tuple(v) for v in uv[t]], fill=255)
        dd, (iy, ix) = ndimage.distance_transform_edt(~done, return_indices=True); g = (np.asarray(cov) == 0) & (dd <= 4)
        im[g] = im[iy[g], ix[g]]
        Image.fromarray(im.squeeze().round().clip(0, 255).astype(np.uint8)).save(dst, "JPEG", quality=q_, optimize=True, comment=b"sb-tex-v1", **kw)
        print(f"{os.path.basename(dst)}: {int((w > 0.5).sum())} of {len(ty)} texels relit")
