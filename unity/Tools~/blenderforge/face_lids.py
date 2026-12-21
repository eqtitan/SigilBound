"""Eyelids for a hero whose eyes are painted flat on the face (round 4: Ansel, Ysolde, Dorian). Their Blink pulled the skin down and
stretched the eye and brow paint into dark bands. Each eye gets a small curved patch, painted from the skin round it, that rests
hidden inside the head; Blink brings it forward over the eye. Dorian also gets open eyes (his paint read as shut).

    py face_lids.py ansel|ysolde|dorian|bastian SRC.glb DST.glb --alb IN OUT --ao IN OUT --nrm IN OUT [--shut SHUT.glb]     --shut: a copy with the blink baked in, to look at"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
# az: the way the face looks (degrees, as shadow_view's --az); eyes: middle x, y (seen from there) and half width, half height, metres; tilt: lift of the outer corner
WHO = {"ansel": dict(az=0, eyes=[(-.0335, 1.7405, .0165, .0105), (.0325, 1.7405, .0165, .0105)], grid=(4, 2), size=(96, 64)),
       "ysolde": dict(az=0, eyes=[(-.0340, 1.7575, .0180, .0095), (.0330, 1.7575, .0180, .0095)], grid=(4, 2), size=(100, 60)),
       "dorian": dict(az=-30, eyes=[(-.0465, 1.7195, .0155, .0062), (.0270, 1.7190, .0135, .0058)], grid=(3, 1), size=(88, 48), open=True),
       # Bastian's lids lie on his eyeballs and skin, under his brow bars; the hidden back halves of the eyeballs make room for them
       "bastian": dict(az=0, eyes=[(-.0365, 1.6965, .0135, .0066), (.0365, 1.6965, .0135, .0066)], grid=(4, 2), size=(96, 64), most=19000, balls=True, depth=(.0690, .0825), hide=.024)}
ap = argparse.ArgumentParser(); ap.add_argument("who"); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--shut")
for k in ("--alb", "--ao", "--nrm"): ap.add_argument(k, nargs=2, required=True)
a = ap.parse_args(); C = WHO[a.who]; h = G.Hero(a.src); F, V, U = h.F, h.V.astype(float), h.UV.astype(float); alb = np.asarray(Image.open(a.alb[0]).convert("RGB")).astype(float); H, W = alb.shape[:2]
t = np.radians(-C["az"]); fwd = np.array([np.sin(t), 0, np.cos(t)]); right = np.array([np.cos(t), 0, -np.sin(t)])       # toward the viewer, and the viewer's right
# shadow_view: camera at az looks along (-sin(-az), 0, -cos(-az)); fwd is the other way round
P = np.c_[V @ right, V[:, 1], V @ fwd]; Q = P[F]; ss = lambda lo, hi, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - lo) / (hi - lo), 0, 1))
on_face, keep = np.ones(len(F), bool), np.ones(len(F), bool)
if C.get("balls"):
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    k_ = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel()[F]; cc = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[k_[:, 0], k_[:, 1]], np.r_[k_[:, 1], k_[:, 2]])), (k_.max() + 1,) * 2), False)[1][k_[:, 0]]
    hf = (((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5)[F].all(1); on_face = cc == np.bincount(cc[hf]).argmax()
    loose, ball = np.zeros(len(F), bool), np.zeros(len(F), bool)
    for i in np.unique(cc[hf]):
        m = cc == i; lo, hi = V[F[m]].reshape(-1, 3).min(0), V[F[m]].reshape(-1, 3).max(0)
        if lo[1] > 1.70 and hi[2] < .030 and hi[1] > 1.80 and m.sum() < 60: loose[m] = True; continue                      # hair splinters under the hair: at low quality they float over his head
        if m.sum() < 30 or not (lo[1] > 1.675 and hi[1] < 1.7145 and lo[2] > .045 and hi[2] < .086 and hi[0] - lo[0] < .036 and hi[2] - lo[2] < .020): continue
        if hi[2] < .070: keep[m] = False
        elif hi[1] - lo[1] > .015: on_face |= m; ball |= m                                 # lower ones are lashes
    print((~keep).sum(), "hidden eyeball faces dropped"); assert (~keep).sum() == 76; print(loose.sum(), "hair splinters dropped"); keep &= ~loose
    lash = np.zeros(len(V), bool)                                                          # loose lash and corner pieces: they go back into the head with the blink
    for i in np.unique(cc[hf]):
        m = cc == i; v_ = V[F[m]].reshape(-1, 3); lo, hi = v_.min(0), v_.max(0)
        if not on_face[m].any() and lo[1] > 1.680 and hi[1] < 1.7145 and lo[2] > .060 and hi[2] < .086 and np.abs(v_[:, 0]).max() < .060: lash[F[m & keep]] = True
    balls = np.zeros(len(V), bool); balls[F[ball & keep]] = True; print(lash.sum(), "lash points,", balls.sum(), "on the eyeballs")
    kv = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel(); has = {(kv[f[a_]], kv[f[b_]]) for f in F for a_, b_ in ((0, 1), (1, 2), (2, 0))}; nxt = {}      # holes in the inner ear
    for f in F:
        for a_, b_ in ((0, 1), (1, 2), (2, 0)):
            e = V[f[[a_, b_]]]; e = np.c_[np.abs(e[:, 0]), e[:, 1:]]
            if (kv[f[b_]], kv[f[a_]]) not in has and (e > [.069, 1.6745, -.0130]).all() and (e < [.0840, 1.6945, .0065]).all(): nxt[kv[f[b_]]] = (kv[f[a_]], f[b_])
    loops = []
    while nxt:
        s0 = next(iter(nxt)); L_ = []; c_ = s0
        while c_ in nxt: d_ = nxt.pop(c_); L_.append(d_[1]); c_ = d_[0]
        if c_ == s0 and len(L_) >= 3: loops.append(L_)
    print("ear holes closed:", [len(l_) for l_ in loops]); assert len(loops) == 4
def front(x, y):                                                                      # the face surface seen from the front: depth, triangle, weights
    best = np.full(x.shape, -9.); tri = np.full(x.shape, -1); bw = np.zeros(x.shape + (3,))
    lo, hi = Q[..., :2].min(1), Q[..., :2].max(1); near = np.where((lo[:, 0] < x.max()) & (hi[:, 0] > x.min()) & (lo[:, 1] < y.max()) & (hi[:, 1] > y.min()) & on_face)[0]
    for i in near:
        A, B, D = Q[i]; den = (B[1] - D[1]) * (A[0] - D[0]) + (D[0] - B[0]) * (A[1] - D[1])
        if den < 1e-12: continue
        l1 = ((B[1] - D[1]) * (x - D[0]) + (D[0] - B[0]) * (y - D[1])) / den; l2 = ((D[1] - A[1]) * (x - D[0]) + (A[0] - D[0]) * (y - D[1])) / den; l3 = 1 - l1 - l2
        z = l1 * A[2] + l2 * B[2] + l3 * D[2]; m = (l1 >= -1e-6) & (l2 >= -1e-6) & (l3 >= -1e-6) & (z > best); best[m] = z[m]; tri[m] = i; bw[m] = np.stack([l1, l2, l3], -1)[m]
    return best, tri, bw
occ = Image.new("L", (W, H), 0); d = ImageDraw.Draw(occ)
for f in F: d.polygon([tuple(q) for q in U[f] * [W, H]], fill=255, outline=255)
occ = ndimage.binary_dilation(np.asarray(occ) > 0, iterations=5)
def room(w, q):
    I = np.pad(occ.astype(int).cumsum(0).cumsum(1), ((1, 0), (1, 0))); s = I[q:, w:] - I[:-q, w:] - I[q:, :-w] + I[:-q, :-w]; s = s[::8, ::8]; y, x = np.where(s == 0); assert len(x), "no free texture room"
    x0, y0 = x[-1] * 8, y[-1] * 8; occ[y0:y0 + q + 4, x0:x0 + w + 4] = True; return int(x0), int(y0)
ao = np.asarray(Image.open(a.ao[0]).convert("L")).copy(); nI = Image.open(a.nrm[0]).convert("RGB"); nrm = np.asarray(nI).copy(); pw, ph = C["size"]; nx, ny = C["grid"]; add = []
def patch(cx, cy, hw, hh, kind):
    ex, ey = hw * 1.32, hh * (1.55 if a.who != "ysolde" else 1.42); x0, y0 = room(pw, ph); s = max(2 * ex / (pw - 4), 2 * ey / (ph - 4))
    px, py = np.meshgrid(np.arange(pw) + .5, np.arange(ph) + .5); X, Y = (px - pw / 2) * s, (ph / 2 - py) * s; z, tri, bw = front(cx + X, cy + Y); ok = tri >= 0; uv = (U[F[tri]] * bw[..., None]).sum(2) * [W, H] - .5
    col = np.stack([ndimage.map_coordinates(alb[..., k], [uv[..., 1], uv[..., 0]], order=1, mode="nearest") for k in range(3)], 2); r = np.hypot(X / hw, Y / hh)
    ring = ok & (r > 1.05); L = col @ [.3, .6, .1]; ring &= np.abs(L - np.percentile(L[ring], 78)) < 24; q = np.c_[X.ravel() / ex, Y.ravel() / ey]; B = np.c_[np.ones(len(q)), q, q[:, :1] * q[:, 1:], q ** 2]
    skin = np.stack([B @ np.linalg.lstsq(B[ring.ravel()], col[ring][:, k], rcond=None)[0] for k in range(3)], 1).reshape(ph, pw, 3); u = X / hw; v = Y / hh; mm = s * 1000
    if kind == "lid":
        w = 1 - ss(1.02, 1.28, r)
        if "depth" in C: w = np.maximum(w, ndimage.gaussian_filter(((~ok | (np.abs(col - skin).max(2) > 26)) & (u * np.sign(cx) > .3) | (Y > .4 * hh) & (u * np.sign(cx) > -.9)).astype(float), 1.5).clip(0, 1))      # no scrap of lash or brow in the skin round the lid
        c = col * (1 - w[..., None]) + skin * w[..., None]
        line = -.42 - .38 * (1 - u ** 2); on = np.clip(1.15 - np.abs(u), 0, .15) / .15                      # the shut lashes, sagging in the middle; and the fold above
        c *= (1 - .06 * w * ss(-.2, .9, v))[..., None]; c = c * (1 - (.82 * on * (1 - ss(.35, 1.0, np.abs(Y - line * hh) * 1000)))[..., None]) + np.array([38, 22, 20]) * (.82 * on * (1 - ss(.35, 1.0, np.abs(Y - line * hh) * 1000)))[..., None]
        fold = .62 - .22 * u ** 2; c *= (1 - .13 * (1 - ss(.35, .8, np.abs(u))) * (1 - ss(.3, 1.6, np.abs(Y - fold * hh) * 1000)))[..., None]     # fades out well before the corners, or the two lines read as spectacles
    else:                                                                                  # an open eye under a heavy brow
        up, dn = .62 - .55 * u ** 2, -.80 + .70 * u ** 2; m = ss(-.12, .12, up - v) * ss(-.12, .12, v - dn) * (np.abs(u) < 1); e = np.ones(col.shape) * [150, 138, 128] * (1 - .35 * ss(.4, 1, np.abs(u)))[..., None]
        R = np.hypot(X - .0006, Y + .1 * hh); mix = lambda c, g, w: c * (1 - w[..., None]) + np.array(g, float) * w[..., None]
        e = mix(e, (30, 24, 22), 1 - ss(.0043, .0049, R)); e = mix(e, (74, 92, 104), 1 - ss(.0033, .0041, R)); e = mix(e, (10, 9, 10), 1 - ss(.0016, .0021, R)); e *= (1 - .55 * ss(-.75, 0, v - up))[..., None]
        e = mix(e, (220, 215, 205), 1 - ss(.0006, .0011, np.hypot(X - .0021, Y - .0009))); w = 1 - ss(1.02, 1.28, r); c = col * (1 - w[..., None]) + skin * w[..., None]; c = c * (1 - .30 * w * ss(.0, .9, v))[..., None]
        c = c * (1 - m[..., None]) + e * m[..., None]; edge = (1 - ss(.25, .9, np.abs(Y - up * hh) * 1000)) * (np.abs(u) < 1.02); c = mix(c, (30, 20, 18), .85 * edge); c = mix(c, (90, 56, 50), .45 * (1 - ss(.2, .8, np.abs(Y - dn * hh) * 1000)) * (np.abs(u) < .95))
    alb[y0:y0 + ph, x0:x0 + pw] = c.clip(0, 255)
    for im in (ao, nrm): hh_, ww_ = im.shape[:2]; im[int(y0 * hh_ / H):int((y0 + ph) * hh_ / H) + 1, int(x0 * ww_ / W):int((x0 + pw) * ww_ / W) + 1] = 210 if im is ao else (128, 128, 255)
    gx, gy = np.meshgrid(np.linspace(-1, 1, nx + 1), np.linspace(1, -1, ny + 1)); gx, gy = gx * ex, gy * ey; gz = front(cx + gx, cy + gy)[0]; gz = np.where(gz > -8, gz, np.median(gz[gz > -8]))
    if "depth" in C: gz = np.clip(np.where(gz < C["depth"][0] - .004, np.median(gz), gz), *C["depth"])
    fx, fy = (X / ex + 1) / 2 * nx, (1 - Y / ey) / 2 * ny; inside = ok & (np.abs(X) <= ex) & (np.abs(Y) <= ey) & (z > np.median(z[ok]) - .02) & ((r < 1.05) | ("depth" not in C) | (Y < 0)) & (z < C.get("depth", (0, 9))[1] + .002)
    for _ in range(60):                                                                    # lift the grid until the face stays under it
        zi = ndimage.map_coordinates(gz, [fy.clip(0, ny), fx.clip(0, nx)], order=1); gap = np.where(inside, z + (.0004 if kind == "eye" else .0009 if C.get("open") else .0005) - zi, -1)
        if gap.max() <= 1e-5: break
        iy, ix = np.unravel_index(gap.argmax(), gap.shape); g = gap[iy, ix]
        for yy in (int(fy[iy, ix].clip(0, ny - 1e-6)), int(fy[iy, ix].clip(0, ny - 1e-6)) + 1):
            for xx in (int(fx[iy, ix].clip(0, nx - 1e-6)), int(fx[iy, ix].clip(0, nx - 1e-6)) + 1): gz[yy, xx] += g * .7
    print(kind, (x0, y0), f"{mm:.2f} mm a texel, at most {(zi - z)[inside].max() * 1000:.1f} mm off the face")
    pos = (cx + gx)[..., None] * right + (cy + gy)[..., None] * [0, 1, 0] + gz[..., None] * fwd; uvn = np.stack([(x0 + pw / 2 + gx / s) / W, (y0 + ph / 2 - gy / s) / H], -1)
    du, dv = np.gradient(gz, axis=1) / np.gradient(gx, axis=1), np.gradient(gz, axis=0) / np.gradient(gy, axis=0); n = -du[..., None] * right - dv[..., None] * [0, 1, 0] + fwd; n /= np.linalg.norm(n, axis=-1, keepdims=True)
    if "depth" in C:                                                                      # the rim takes the light of the skin under it, or the lid ends in a hard line
        _, t_, w_ = front(cx + gx, cy + gy); N0 = G.acc(*G.load(a.src), G.load(a.src)[0]["meshes"][0]["primitives"][0]["attributes"]["NORMAL"]).astype(float); under = (N0[F[t_]] * w_[..., None]).sum(2); under /= np.maximum(np.linalg.norm(under, axis=-1, keepdims=True), 1e-9)
        rim_ = ((np.hypot(gx / hw, gy / hh) > 1.1) & (t_ >= 0) & (gy <= 0))[..., None]; n = np.where(rim_, under, n)
    q = np.arange((nx + 1) * (ny + 1)).reshape(ny + 1, nx + 1); tr = [(q[i, k], q[i + 1, k], q[i + 1, k + 1]) for i in range(ny) for k in range(nx)] + [(q[i, k], q[i + 1, k + 1], q[i, k + 1]) for i in range(ny) for k in range(nx)]
    if not C.get("open"):                                                                 # a back, so the lid is a closed shell and not an open sheet (Dorian has no triangles left for it)
        rim = [*q[0, :], *q[1:, -1], *q[-1, -2::-1], *q[-2:0:-1, 0]]; tr += [(rim[0], rim[i], rim[i + 1]) for i in range(1, len(rim) - 1)]
    add.append((pos.reshape(-1, 3), n.reshape(-1, 3), uvn.reshape(-1, 2), np.array(tr), kind == "lid"))
if C.get("open"):
    for e in C["eyes"]: patch(*e, "eye")
if C.get("balls"):
    for L_ in loops: v_ = V[L_]; n_ = np.cross(v_[1] - v_[0], v_[2] - v_[0]); n_ /= np.linalg.norm(n_); add.append((v_, np.repeat(n_[None], len(v_), 0), np.repeat([[640 / W, 1180 / H]], len(v_), 0), np.array([(0, i, i + 1) for i in range(1, len(v_) - 1)]), False))
skin0 = alb.copy()
for e in C["eyes"]: patch(*e, "lid")
HIDE = C.get("hide", .016); nv = len(V); new = [np.concatenate([x[k] for x in add]) for k in range(3)]; lid = np.concatenate([np.full(len(x[0]), x[4]) for x in add]); off = np.cumsum([0] + [len(x[0]) for x in add]); Fn = np.concatenate([x[3] + o for x, o in zip(add, off)]) + nv
hd = h.jnames.index("Head"); own = np.where((h.J == hd) & (h.W > .97))[0]; row = own[np.argmin([np.linalg.norm(V[i] - new[0][0]) for i in own])]
j, b = G.load(a.src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
def view(raw, **kw):
    while len(b) % 4: b.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(raw), **kw}); b.extend(raw); return len(j["bufferViews"]) - 1
for k, i in A.items():                                                                     # raw rows, so quantised data stays as it is; the new ones copy a rigid head vertex's joints
    ac = j["accessors"][i]; bv = j["bufferViews"][ac["bufferView"]]; es = CT[ac["componentType"]]().nbytes * NC[ac["type"]]; st = bv.get("byteStride", es); o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0)
    R = np.stack([np.frombuffer(bytes(b[o + r * st:o + r * st + es]), np.uint8) for r in range(nv)]); R = np.concatenate([R, np.repeat(R[row:row + 1], len(lid), 0)]); w4 = (es + 3) // 4 * 4
    ac["bufferView"] = view(np.pad(R, ((0, 0), (0, w4 - es))).tobytes(), byteStride=w4, target=34962); ac["byteOffset"] = 0; ac["count"] = nv + len(lid)
rest = new[0] - np.where(lid, HIDE, 0)[:, None] * fwd
for k, tail in (("POSITION", rest), ("NORMAL", new[1]), ("TEXCOORD_0", new[2])): x = G.acc(j, b, A[k]).astype(float).copy(); x[nv:] = tail; G.write_acc(b, j, A[k], x)
ic = j["accessors"][p["indices"]]; allF = np.concatenate([F[keep], Fn]); ic["componentType"] = 5123 if nv + len(lid) < 65536 else 5125; ic["bufferView"] = view(allF.ravel().astype(CT[ic["componentType"]]).tobytes(), target=34963); ic["byteOffset"] = 0; ic["count"] = allF.size
names = j["meshes"][0]["extras"]["targetNames"]
for n, T in zip(names, p["targets"]):
    for sem, ti in T.items():
        ac = j["accessors"][ti]; ac["count"] = nv + len(lid)
        if n != "Blink": continue
        ix = nv + np.where(lid)[0]; dlt = np.repeat(HIDE * fwd[None], len(ix), 0) if sem == "POSITION" else np.zeros((len(ix), 3))
        if C.get("balls"): lv = np.where(lash | balls)[0]; dlt = np.concatenate([np.where(lash[lv], -.020, -.007)[:, None] * fwd * (sem == "POSITION"), dlt]); ix = np.r_[lv, ix]
        sp = ac["sparse"]; sp["count"] = len(ix); assert ac["componentType"] == 5126
        sp["indices"] = {"bufferView": view(ix.astype(np.uint16).tobytes()), "byteOffset": 0, "componentType": 5123}; sp["values"] = {"bufferView": view(dlt.astype(np.float32).tobytes()), "byteOffset": 0}
        if "min" in ac: ac["min"] = [float(v) for v in np.minimum(dlt.min(0), 0)]; ac["max"] = [float(v) for v in np.maximum(dlt.max(0), 0)]
refs = [x for x in j["accessors"] if "bufferView" in x] + [q for x in j["accessors"] if "sparse" in x for q in (x["sparse"]["indices"], x["sparse"]["values"])] + [x for x in j.get("images", []) if "bufferView" in x]
def pack(j, b, refs):
    nb, vs, mp = bytearray(), [], {}
    for k in sorted({r["bufferView"] for r in refs}):
        v = dict(j["bufferViews"][k]); o = v.get("byteOffset", 0); nb.extend(b"\0" * (-len(nb) % 4)); v["byteOffset"] = len(nb); nb += b[o:o + v["byteLength"]]; mp[k] = len(vs); vs.append(v)
    for r in refs: r["bufferView"] = mp[r["bufferView"]]
    j["bufferViews"] = vs; j["buffers"][0]["byteLength"] = len(nb); return nb
b = bytearray(pack(j, b, refs)); G.save(a.dst, j, b)
if a.shut: x = G.acc(j, b, A["POSITION"]).astype(float).copy(); x[nv:] = new[0]; G.write_acc(b, j, A["POSITION"], x); G.save(a.shut, j, b)
print(len(F), "->", len(allF), "triangles"); assert len(allF) <= C.get("most", 15000)
Image.fromarray(alb.round().astype(np.uint8)).save(a.alb[1], "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
Image.fromarray(ao).save(a.ao[1], "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1"); Image.fromarray(nrm).save(a.nrm[1], "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1")
