"""Vorgrim's back from his portrait (plan D, L307): the old fused cape cloth is dropped and a modelled back from a
generated image (artgen/sources/vorgrim/vorgrim_back.glb, Gemini + fal TRELLIS, cape-less, from behind) fills the
space it was the only surface of: shoulder blades, back plate, belt and hip plates.

    python vorgrim_back.py SRC_HD.glb TRELLIS.glb CAPE_MASK.json OUT_DIR

1. Old cloth = faces on the cape mask that are not the tail (sb_30); the separate cape (sb_2x) and the tail stay.
2. The TRELLIS model is fitted to his rest pose: similarity ICP of its torso front onto his torso front, then a
   shrink-wrap: where his body surface is within 6 cm, its vertices go 6 mm inside it; the move is diffused over
   the rest of the mesh, so the new back meets the body smoothly.
3. Only the TRELLIS faces near the dropped cloth that are outermost in back/side views of his body (they show
   where his body has nothing) are kept, plus 2 rings under the body's edge (tucked, not welded).
4. Skin weights: the 8 nearest torso/hip body vertices (no arms, head, lower legs or chains), inverse-square blend.
5. Texture: a cylinder map around his spine in a new atlas column (albedo, normal, glow, AO widened like cape_swap),
   baked from the TRELLIS texture, dark steel matched to his armour; the lava cracks also go to the glow map.
Positions of everything else are unchanged; all old u are scaled into the narrower left part of the atlas.
"""
import sys, os, json
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
import struct, io

TORSO = ("pelvis", "spine", "neck", "clavicle", "thigh")
PADW = 512                          # new atlas column (px of albedo)
INSIDE, REACH = 0.006, 0.06         # shrink-wrap: 6 mm inside the body where it is within 6 cm
NEAR_OLD = 0.14                     # candidate TRELLIS faces lie within 10 cm of the dropped cloth
Y0, Y1 = 0.50, 1.62
SNAP = 0.035                        # zip reach
XUP = 0.22                          # half-width of the back above 1.25 m (between the pauldrons)
XMAX = 0.48                         # his hips/shoulder blades; beyond is TRELLIS's own arms and hands
VIEWS = [(a, e) for a in (90, 125, 155, 180, 205, 235, 270) for e in (-20, 0, 25, 55)]


def load_trellis(p):
    b = open(p, "rb").read(); jl = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + jl]); bb = b[20 + jl + 8:]
    def acc(i):
        a = j["accessors"][i]; bv = j["bufferViews"][a["bufferView"]]; o = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]; dt = np.dtype({5126: np.float32, 5125: np.uint32, 5123: np.uint16}[a["componentType"]])
        return np.frombuffer(bb[o:o + a["count"] * n * dt.itemsize], dt).reshape(a["count"], n)
    pr = j["meshes"][0]["primitives"][0]
    P = acc(pr["attributes"]["POSITION"]).astype(float); UV = acc(pr["attributes"]["TEXCOORD_0"]).astype(float)
    F = acc(pr["indices"]).reshape(-1, 3).astype(int)
    im = j["images"][0]; bv = j["bufferViews"][im["bufferView"]]; o = bv.get("byteOffset", 0)
    tex = np.asarray(Image.open(io.BytesIO(bb[o:o + bv["byteLength"]])).convert("RGB")).astype(float)
    return P, UV, F, tex


def rot(az, el):
    a, e = np.radians(az), np.radians(el)
    Ry = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    Rx = np.array([[1, 0, 0], [0, np.cos(e), -np.sin(e)], [0, np.sin(e), np.cos(e)]])
    return Rx @ Ry


def raster(X2, Z, F, W, H, zb, idb, fid0, front=None, fb=None):
    """z-buffer triangles (larger z = nearer); writes face ids (fid0 + i) and front flags."""
    for f in range(len(F)):
        vi = F[f]; xs, ys, zs = X2[vi, 0], X2[vi, 1], Z[vi]
        x0, x1 = int(max(0, xs.min())), int(min(W - 1, xs.max() + 1)); y0, y1 = int(max(0, ys.min())), int(min(H - 1, ys.max() + 1))
        if x0 > x1 or y0 > y1: continue
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-12: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        a = ((ys[1] - ys[2]) * (gx - xs[2]) + (xs[2] - xs[1]) * (gy - ys[2])) / den
        b = ((ys[2] - ys[0]) * (gx - xs[2]) + (xs[0] - xs[2]) * (gy - ys[2])) / den; g = 1 - a - b
        m = (a >= 0) & (b >= 0) & (g >= 0)
        if not m.any(): continue
        zz = (a * zs[0] + b * zs[1] + g * zs[2])[m]; yy, xx = gy[m].astype(int), gx[m].astype(int); ok = zz > zb[yy, xx]
        zb[yy[ok], xx[ok]] = zz[ok]; idb[yy[ok], xx[ok]] = fid0 + f
        if fb is not None: fb[yy[ok], xx[ok]] = front[f]


def fit(V, ref, P):
    s0 = (V[:, 1].max() - V[:, 1].min()) / (P[:, 1].max() - P[:, 1].min()); X = P * s0; X[:, 1] += V[:, 1].min() - X[:, 1].min()
    tor = lambda A: (A[:, 1] > 0.85) & (A[:, 1] < 1.5) & (np.abs(A[:, 0]) < 0.32)
    R0 = V[ref & tor(V)]; X[:, [0, 2]] += R0[:, [0, 2]].mean(0) - X[tor(X)][:, [0, 2]].mean(0)
    T = cKDTree(R0); cz = R0[:, 2].mean(); s, R, t = 1.0, np.eye(3), np.zeros(3)
    for _ in range(40):
        Y = s * X @ R.T + t; sel = tor(Y) & (Y[:, 2] > cz)
        d, k = T.query(Y[sel]); keep = d < np.percentile(d, 80); A = X[sel][keep]; B = R0[k[keep]]
        ma, mb = A.mean(0), B.mean(0); a, b = A - ma, B - mb; U, S_, Vt = np.linalg.svd(b.T @ a / len(A))
        Dg = np.eye(3); Dg[2, 2] = np.sign(np.linalg.det(U @ Vt)); R = U @ Dg @ Vt
        s = (S_ * np.diag(Dg)).sum() / (a ** 2).sum(1).mean(); t = mb - s * R @ ma
    print(f"[back] fit: median {np.median(d) * 1000:.0f} mm, scale {s * s0:.3f}")
    return s * X @ R.T + t


def main(src, trellis, mask_path, out_dir):
    h = G.Hero(src); j, b = G.load(src); V, N, UV, J, W, F = h.V, h.N, h.UV, h.J, h.W, h.F; jn = h.jnames; nv = len(V)
    dom = np.array([jn[J[i][np.argmax(W[i])]] for i in range(nv)])
    mask = np.array(json.load(open(mask_path))); inm = np.zeros(nv, bool); inm[mask[mask < nv]] = True
    vt = np.char.startswith(dom, "sb_30"); T3o = V[F]
    elen = np.linalg.norm(T3o - np.roll(T3o, 1, 1), axis=2).max(1)
    tail = vt[F].any(1)                                     # the tail root stays whole (its only join to the body)
    mixed = tail & ~vt[F].all(1)                            # ... but its non-tail corners ride the tail, not a leg (needles)
    chain = np.char.startswith(dom, "sb_")[F].any(1)
    old = inm[F].any(1) & ~tail; keepF = ~old
    bodyF = keepF & ~chain                                   # occluders and the shrink-wrap target: no cape, no tail
    torso_v = np.array([d.startswith(TORSO) for d in dom])
    print(f"[back] old cloth {old.sum()} triangles dropped; body {bodyF.sum()}, chains {chain.sum()}")

    P, TUV, TF, tex = load_trellis(trellis)
    refv = np.zeros(nv, bool); refv[F[bodyF].ravel()] = True
    X = fit(V, refv, P)

    # weld TRELLIS by position for adjacency
    key = np.round(X / 1e-5).astype(np.int64); _, wid, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.ravel()
    nw = len(wid); Xw = X[wid]; Fw = inv[TF]
    E = np.concatenate([Fw[:, [0, 1]], Fw[:, [1, 2]], Fw[:, [2, 0]]]); E = np.unique(np.sort(E, 1), axis=0); E = E[E[:, 0] != E[:, 1]]
    deg = np.bincount(E.ravel(), minlength=nw).astype(float)

    # shrink-wrap
    bv = np.unique(F[bodyF].ravel()); Tb = cKDTree(V[bv]); d, k = Tb.query(Xw); q = V[bv][k]; n = N[bv][k]
    radial = q.copy(); radial[:, 1] = 0; radial[:, 2] -= V[refv][:, 2].mean(); n = n * np.sign((n * radial).sum(1) + 1e-9)[:, None]
    near = d < REACH; D0 = np.where(near[:, None], q - INSIDE * n - Xw, 0.0); D = D0.copy(); c = near * 4.0
    for _ in range(80):
        S = np.zeros_like(D); np.add.at(S, E[:, 0], D[E[:, 1]]); np.add.at(S, E[:, 1], D[E[:, 0]])
        D = (S + c[:, None] * D0) / (deg + c + 1e-9)[:, None]
    Xw = Xw + D; Xf = Xw[inv]
    print(f"[back] shrink-wrap: {near.mean() * 100:.0f}% of vertices within {REACH * 100:.0f} cm, move median {np.median(np.linalg.norm(D, axis=1)) * 1000:.0f} mm")

    # candidates near the dropped cloth
    Told = cKDTree(V[np.unique(F[old].ravel())]); cen = Xw[Fw].mean(1)
    oy = V[np.unique(F[old].ravel())][:, 1].max()
    cand = (Told.query(cen)[0] < NEAR_OLD) & (cen[:, 1] > Y0) & (cen[:, 1] < min(Y1, oy + 0.02)) & (np.abs(cen[:, 0]) < XMAX) \
        & ~((cen[:, 1] > 1.25) & (np.abs(cen[:, 0]) > XUP))   # up top only the shoulder blades: his own pauldrons stay his
    # outermost in back/side views of the body
    S = 900; hits = np.zeros(len(TF), int)
    Fb = F[bodyF]; fnb = np.cross(V[Fb[:, 1]] - V[Fb[:, 0]], V[Fb[:, 2]] - V[Fb[:, 0]])
    for az, el in VIEWS:
        R = rot(az, el); Yb = V @ R.T; Yt = Xw @ R.T; sc = S / 2.2
        p2b = np.c_[Yb[:, 0] * sc + S / 2, S / 2 - (Yb[:, 1] - 0.95) * sc]; p2t = np.c_[Yt[:, 0] * sc + S / 2, S / 2 - (Yt[:, 1] - 0.95) * sc]
        zb = np.full((S, S), -np.inf); idb = np.full((S, S), -1); fb = np.zeros((S, S), bool)
        front = (fnb @ R.T)[:, 2] > 0
        raster(p2b, Yb[:, 2], Fb, S, S, zb, idb, 0, front, fb)
        zt = np.full((S, S), -np.inf); idt = np.full((S, S), -1); ci = np.where(cand)[0]
        raster(p2t, Yt[:, 2], Fw[ci], S, S, zt, idt, 0)
        vis = (idt >= 0) & ((idb < 0) | ~fb | (zt > zb + 0.003))
        np.add.at(hits, ci[idt[vis]], 1)
    sel = cand.copy()                                       # all of it: what is hidden at rest shows in the roll
    for _ in range(2):                                      # tuck margin under the body edge
        vs = np.zeros(nw, bool); vs[Fw[sel].ravel()] = True; sel = sel | (cand & vs[Fw].any(1))
    # drop small islands
    lab = np.arange(nw)
    def find(x):
        while lab[x] != x: lab[x] = lab[lab[x]]; x = lab[x]
        return x
    for f in np.where(sel)[0]:
        a0, a1, a2 = [find(v) for v in Fw[f]]; lab[a1] = a0; lab[a2] = a0
    roots = np.array([find(v) for v in Fw[sel][:, 0]]); u, cnt = np.unique(roots, return_counts=True)
    big = set(u[cnt >= 30]); si = np.where(sel)[0]; sel[si[[r not in big for r in roots]]] = False
    pf = np.where(sel)[0]; print(f"[back] new back: {len(pf)} triangles of {cand.sum()} candidates")

    # weights
    tv = np.unique(F[bodyF].ravel()); tv = tv[torso_v[tv]]; Tt = cKDTree(V[tv])
    PV = Xw[Fw[pf]].reshape(-1, 3); dd, kk = Tt.query(PV, k=8); wgt = 1 / (dd + 0.01) ** 2
    nj = len(jn); acc = np.zeros((len(PV), nj))
    for c_ in range(8):
        src_i = tv[kk[:, c_]]
        for s_ in range(4): np.add.at(acc, (np.arange(len(PV)), J[src_i, s_].astype(int)), wgt[:, c_] * W[src_i, s_])
    top = np.argsort(-acc, 1)[:, :4]; PW = np.take_along_axis(acc, top, 1); PW /= PW.sum(1, keepdims=True); PJ = top

    # atlas
    stem = src[:-4]; alb = Image.open(stem + "_albedo.jpg").convert("RGB"); W0, H = alb.size; WN = W0 + PADW; fu = W0 / WN
    zc = V[refv][:, 2].mean(); ang = np.arctan2(PV[:, 0], -(PV[:, 2] - zc)); r = np.median(np.hypot(PV[:, 0], PV[:, 2] - zc))
    arc = ang * r; uspan = np.ptp(arc); vspan = np.ptp(PV[:, 1]); sc = min((PADW - 8) / uspan, (H - 8) / vspan)
    px = W0 + 4 + (arc - arc.min()) * sc; py = 4 + (PV[:, 1].max() - PV[:, 1]) * sc
    NUV = np.c_[px / WN, py / H]
    print(f"[back] texture: {sc:.0f} px/m in a {PADW}x{H} column ({uspan:.2f} x {vspan:.2f} m)")
    # bake: per texel, TRELLIS uv by barycentrics
    th, tw = tex.shape[:2]; TU = TUV[TF[pf]].reshape(-1, 2)
    col = np.zeros((H, PADW, 3)); got = np.zeros((H, PADW), bool)
    X2 = np.c_[px - W0, py]
    for f in range(len(pf)):
        i3 = np.arange(3 * f, 3 * f + 3); xs, ys = X2[i3, 0], X2[i3, 1]
        x0, x1 = int(max(0, xs.min() - 1)), int(min(PADW - 1, xs.max() + 1)); y0, y1 = int(max(0, ys.min() - 1)), int(min(H - 1, ys.max() + 1))
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-12: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        a = ((ys[1] - ys[2]) * (gx - xs[2]) + (xs[2] - xs[1]) * (gy - ys[2])) / den
        bb = ((ys[2] - ys[0]) * (gx - xs[2]) + (xs[0] - xs[2]) * (gy - ys[2])) / den; g = 1 - a - bb
        m = (a >= -0.05) & (bb >= -0.05) & (g >= -0.05)
        if not m.any(): continue
        tu = a[m] * TU[i3[0], 0] + bb[m] * TU[i3[1], 0] + g[m] * TU[i3[2], 0]; tv_ = a[m] * TU[i3[0], 1] + bb[m] * TU[i3[1], 1] + g[m] * TU[i3[2], 1]
        yy, xx = gy[m].astype(int), gx[m].astype(int)
        col[yy, xx] = tex[np.clip((tv_ * th).astype(int), 0, th - 1), np.clip((tu * tw).astype(int), 0, tw - 1)]; got[yy, xx] = True
    _, (iy, ix) = distance_transform_edt(~got, return_indices=True); col = col[iy, ix]
    ember = (col[..., 0] > 150) & (col[..., 0] > col[..., 1] * 1.4) & (col[..., 0] - col[..., 2] > 100)
    yt = PV[:, 1].max() - (np.arange(H) - 4) / sc                       # texel row -> height
    ember &= (yt < 1.24)[:, None]                                       # no lava above the cape collar
    col[ember] = col[ember] * 0.7
    # dark steel matched to his armour (dark texels under the torso body faces)
    A = np.asarray(alb).astype(float); tf = F[bodyF & torso_v[F].all(1)]; tuv = UV[tf].mean(1)
    sa = A[np.clip((tuv[:, 1] * H).astype(int), 0, H - 1), np.clip((tuv[:, 0] * W0).astype(int), 0, W0 - 1)]
    sa = sa[sa.mean(1) < 90]; sb_ = col[got & ~ember & (col.mean(2) < 90)]
    # per-channel quantile match of the new back's plate texels to his own dark plate (TRELLIS bakes lighter, bluer steel)
    sa = A[np.clip((tuv[:, 1] * H).astype(int), 0, H - 1), np.clip((tuv[:, 0] * W0).astype(int), 0, W0 - 1)]
    sa = sa[(sa.mean(1) < 110) & ~((sa[:, 0] > 120) & (sa[:, 0] > 1.6 * sa[:, 1]))]
    m_ = got & ~ember; qs = np.linspace(0, 1, 101)
    for c_ in range(3):
        src_q = np.quantile(col[m_][:, c_], qs); dst_q = np.quantile(sa[:, c_], qs)
        col[..., c_] = np.where(~ember, np.interp(col[..., c_], src_q, dst_q), col[..., c_])
    print(f"[back] plate colour matched (median {np.round(np.median(col[m_], 0))} vs his {np.round(np.median(sa, 0))}); ember texels {ember.mean() * 100:.1f}%")
    col = np.clip(col, 0, 255).astype(np.uint8)
    col[H - 24:, PADW - 24:] = np.median(sa, 0).astype(np.uint8)          # a plain dark-steel block for the bridge walls
    dark_uv = np.array([(W0 + PADW - 12) / WN, (H - 12) / H])

    def widen(name, fill, patch=None, keep=False, half=False):
        p = stem + "_" + name
        im = Image.open(p).convert("RGB"); w0, h0 = im.size; wn = round(w0 * WN / W0)
        out = Image.new("RGB", (wn, h0), fill); out.paste(im, (0, 0))
        if patch is not None: out.paste(Image.fromarray(patch).resize((wn - w0, h0), Image.LANCZOS), (w0, 0))
        if keep: out = out.resize((w0, h0), Image.LANCZOS)
        return out
    os.makedirs(out_dir, exist_ok=True); ob = os.path.join(out_dir, os.path.basename(stem))
    widen("albedo.jpg", (40, 36, 36), col).save(ob + "_albedo.png")
    widen("normal.jpg", (128, 128, 255)).save(ob + "_normal.png")
    widen("ao.jpg", (255, 255, 255), keep=True).save(ob + "_ao.jpg", quality=95)
    glow = np.where(ember[..., None], col, 0).astype(np.uint8)
    widen("glow.png", (0, 0, 0), glow).save(ob + "_glow.png")

    # geometry: kept soup + new soup (flat normals, outward)
    kf = F[keepF]; V2k = V[kf].reshape(-1, 3); idx = kf.ravel()
    UVk = UV[idx].copy(); UVk[:, 0] *= fu
    T3 = PV.reshape(-1, 3, 3); fn = np.cross(T3[:, 1] - T3[:, 0], T3[:, 2] - T3[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    rc = T3.mean(1); rad = rc.copy(); rad[:, 1] = 0; rad[:, 2] -= zc
    out_frac = ((fn * rad).sum(1) > 0).mean(); print(f"[back] outward-facing fraction {out_frac:.2f}")
    PVo = PV.reshape(-1, 3, 3); NUVo = NUV.reshape(-1, 3, 2); PJo = PJ.reshape(-1, 3, 4); PWo = PW.reshape(-1, 3, 4)
    if out_frac < 0.5: PVo, NUVo, PJo, PWo, fn = PVo[:, ::-1], NUVo[:, ::-1], PJo[:, ::-1], PWo[:, ::-1], -fn
    V2 = np.r_[V2k, PVo.reshape(-1, 3)]; N2 = np.r_[N[idx], np.repeat(fn, 3, 0)]; UV2 = np.r_[UVk, NUVo.reshape(-1, 2)]
    Jk = J[idx].copy().reshape(-1, 3, 4); Wk = W[idx].copy().reshape(-1, 3, 4); mk = mixed[keepF]; vtk = vt[kf]
    r0 = [jn.index("sb_30_0"), 0, 0, 0]
    for f in np.where(mk)[0]:
        Jk[f] = r0; Wk[f] = [1, 0, 0, 0]          # the whole join rides the tail root rigidly: no fanning needles
    print(f"[back] {mk.sum()} tail-root triangles: non-tail corners take the tail's weights")
    J2 = np.r_[Jk.reshape(-1, 4), PJo.reshape(-1, 4)]; W2 = np.r_[Wk.reshape(-1, 4), PWo.reshape(-1, 4)]
    # zip: open patch-edge corners within SNAP of an open body edge move onto it and take its weights, so the two
    # share edges (no open seam in the bind pose, none opening in motion); faces that collapse go
    nk = len(V2k); key = np.round(V2 / 1e-4).astype(np.int64); _, wv, inv2 = np.unique(key, axis=0, return_index=True, return_inverse=True); inv2 = inv2.ravel()
    Fw2 = inv2.reshape(-1, 3); Eall = np.sort(np.concatenate([Fw2[:, [0, 1]], Fw2[:, [1, 2]], Fw2[:, [2, 0]]]), 1)
    _, ei, ec = np.unique(Eall, axis=0, return_inverse=True, return_counts=True); openE = Eall[ec[ei.ravel()] == 1]
    ov = np.zeros(inv2.max() + 1, bool); ov[openE.ravel()] = True
    kb = np.unique(inv2[:nk][ov[inv2[:nk]]]); pb_ = np.where(ov[inv2] & (np.arange(len(V2)) >= nk))[0]
    rep = np.full(inv2.max() + 1, -1); rep[inv2[:nk][::-1]] = np.arange(nk)[::-1]
    dz, kz = cKDTree(V2[rep[kb]]).query(V2[pb_]); hit = dz < SNAP; src_v = rep[kb][kz[hit]]; dst = pb_[hit]
    V2[dst] = V2[src_v]; J2[dst] = J2[src_v]; W2[dst] = W2[src_v]
    T2 = V2.reshape(-1, 3, 3); area = np.linalg.norm(np.cross(T2[:, 1] - T2[:, 0], T2[:, 2] - T2[:, 0]), axis=1)
    live = (area > 1e-9) | (np.arange(len(T2)) < nk // 3); sel3 = np.repeat(live, 3)
    print(f"[back] zip: {hit.sum()} patch corners onto the body edge (within {SNAP * 100:.1f} cm), {(~live).sum()} collapsed faces dropped")
    V2, N2, UV2, J2, W2 = V2[sel3], N2[sel3], UV2[sel3], J2[sel3], W2[sel3]
    # bridge: each body edge the dropped cloth left open gets a wall down to the nearest new-back corners (one dark
    # texel), so the plate edge reads as armour thickness, not a slot, and the edge is closed
    okey = set(map(tuple, np.round(V[F[old]].reshape(-1, 3) / 1e-4).astype(np.int64)))
    nk2 = int(live[:nk // 3].sum()) * 3; key = np.round(V2 / 1e-4).astype(np.int64); _, inv2 = np.unique(key, axis=0, return_inverse=True); inv2 = inv2.ravel()
    Fw2 = inv2.reshape(-1, 3); Eall = np.concatenate([Fw2[:, [0, 1]], Fw2[:, [1, 2]], Fw2[:, [2, 0]]]); Es = np.sort(Eall, 1)
    _, ei, ec = np.unique(Es, axis=0, return_inverse=True, return_counts=True); op = ec[ei.ravel()] == 1
    ef = np.tile(np.arange(len(Fw2)), 3); corner = np.r_[np.zeros(len(Fw2), int), np.ones(len(Fw2), int), np.full(len(Fw2), 2)]
    rep = np.full(inv2.max() + 1, -1); rep[inv2[::-1]] = np.arange(len(V2))[::-1]
    pv = np.arange(nk2, len(V2)); Tp = cKDTree(V2[pv])
    nf = []
    for e in np.where(op & (ef < nk2 // 3))[0]:
        f = ef[e]; c0 = corner[e]; ia, ib = 3 * f + c0, 3 * f + (c0 + 1) % 3
        if tuple(key[ia]) not in okey or tuple(key[ib]) not in okey: continue
        da, ka = Tp.query(V2[ia]); db, kb_ = Tp.query(V2[ib])
        if max(da, db) > 0.06: continue
        ca, cb = pv[ka], pv[kb_]
        nf.append((ib, ia, cb)) if ca == cb else nf.extend([(ib, ia, cb), (ia, ca, cb)])   # reversed body edge: shared, closed
    nf = np.array(nf, int).reshape(-1, 3); BV = V2[nf].reshape(-1, 3); BJ = J2[nf].reshape(-1, 4); BW = W2[nf].reshape(-1, 4)
    T3b = BV.reshape(-1, 3, 3); bn = np.cross(T3b[:, 1] - T3b[:, 0], T3b[:, 2] - T3b[:, 0]); bn /= np.linalg.norm(bn, axis=1, keepdims=True) + 1e-12
    V2 = np.r_[V2, BV]; N2 = np.r_[N2, np.repeat(bn, 3, 0)]; UV2 = np.r_[UV2, np.tile(dark_uv, (len(BV), 1))]; J2 = np.r_[J2, BJ]; W2 = np.r_[W2, BW]
    print(f"[back] bridge: {len(nf)} wall triangles along the opened body edge")
    F2 = np.arange(len(V2)).reshape(-1, 3)
    nb = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2); G.save(ob + ".glb", j, nb)
    print(f"[back] {os.path.basename(ob)}.glb: {len(F2)} triangles ({keepF.sum()} kept + {len(pf)} new), atlas {WN}x{H}")


if __name__ == "__main__":
    main(*sys.argv[1:5])
