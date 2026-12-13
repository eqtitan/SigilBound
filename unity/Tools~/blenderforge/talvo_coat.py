# talvo_coat.py - Talvo's coat skirt rebuilt by hand as its own layer over whole trousers (owner: "Rebuild by hand", L334).
# The generator fused his coat skirt into his thighs: one-sided coat sheets wrapped the right leg from 0.93 m down to the
# hem, the leg tubes opened into them above 0.77 m, and the back panels hung on the tail bones. This script, on the shipped
# soup (numpy, no Blender round trip; glb_io.set_geometry keeps the layout):
#   1. deletes the old coat skirt (faces below CUT that are not leg tube or tail) and the fused leg tops above LEGTOP;
#   2. builds closed trousers: per leg a tube lofted from the old leg tube (3 mm inside it, from LEG0 up) to the body's own
#      section just above the cut, clamped at the centre plane so the two legs meet in a closed crotch; texture mirrored up
#      from the old thigh, weights from the old leg below blending to the pelvis at the top;
#   3. (talvo_skirt.py) the new coat skirt.
#   python talvo_coat.py SRC.glb OUT.glb
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G

CUT, LEGTOP, LEG0, TOP = 0.95, 0.78, 0.52, 0.985   # m: coat cut, old leg tube kept below, loft start, loft top
KNEE = 0.045                                     # m: the trousers run this far down inside the old calf
PANTS = (412, 36, 64, 64)                       # atlas px (1024): the trousers' own cloth tile (talvo_skirt paints it)
CROTCH = 0.07                                    # m: the crotch weight band either side of the centre plane
NA = 28                                                # ring points per leg


def pants_uv(u, v):
    x, y, w, h = PANTS; u = 0.03 + 0.94 * u; v = 0.03 + 0.94 * v; return np.array([(x + u * w) / 1024.0, (y + v * h) / 1024.0])


def segd(c, a, b):
    d = b - a; t = np.clip(((c - a) @ d) / (d @ d), 0, 1); return np.linalg.norm(c - (a + t[:, None] * d), axis=1), t


def classify(h):
    V, F = h.V, h.F; C = V[F].mean(1); jn = np.array(h.jnames)
    dom = jn[h.J[np.arange(len(V)), h.W.argmax(1)]][F]
    JP = {n: np.linalg.inv(h.IBM[i])[:3, 3] for i, n in enumerate(h.jnames)}
    # the generator posed the leg meshes off their bones (left leg ~7 cm inboard of thigh_l, right ~5 cm outboard of
    # thigh_r, both legs shifted toward -x): every leg axis below is the leg mesh's own centre line, measured on the
    # clean shin just under the knee and carried up along the bone direction
    for s_ in ('l', 'r'):
        a_, b_ = JP['thigh_' + s_], JP['calf_' + s_]; lf = F[np.isin(dom, ['thigh_' + s_, 'calf_' + s_]).all(1)]; off = []
        for y in (0.50, 0.55, 0.60):
            P_ = contour(V, lf, y); t_ = (a_[1] - y) / (a_[1] - b_[1]); bx = a_ + (b_ - a_) * t_
            off.append([(P_[:, 0].min() + P_[:, 0].max()) / 2 - bx[0], 0.0, (P_[:, 2].min() + P_[:, 2].max()) / 2 - bx[2]])
        off = np.mean(off, 0); JP['thigh_' + s_] = a_ + off; JP['calf_' + s_] = b_ + off
    dleg = np.minimum(segd(C, JP['thigh_l'], JP['calf_l'])[0], segd(C, JP['thigh_r'], JP['calf_r'])[0])
    tp = [JP[f'sb_30_{i}'] for i in range(6)]; tp.append(tp[5] + (tp[5] - tp[4]) * 2.0)
    dtail = np.min([segd(C, tp[i], tp[i + 1])[0] for i in range(6)], 0)
    tailw = np.char.startswith(dom.astype(str), 'sb_30').any(1)
    cls = np.zeros(len(F), int)                     # 0 body kept, 1 leg, 2 tail, 3 old coat skirt
    cls[V[F, 1].max(1) < CUT + 0.004] = 3          # a face reaching above the cut stays (its low corners are lifted onto it)
    cls[(C[:, 1] < 0.80) & (dleg < 0.125)] = 1
    cls[C[:, 1] < 0.45] = 1
    cls[tailw & ((dtail < 0.16) | (C[:, 0] > 0.30))] = 2
    # a leg face whose normal points in toward its leg axis is the inside of a coat sheet that hugged the thigh
    n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    for s in ('l', 'r'):
        d, t = segd(C, JP['thigh_' + s], JP['calf_' + s]); ax = JP['thigh_' + s] + (JP['calf_' + s] - JP['thigh_' + s]) * t[:, None]
        ow = C - ax; ow[:, 1] = 0; inward = (n * ow).sum(1) < 0
        cls[(cls == 1) & (C[:, 1] > 0.50) & (C[:, 1] < 0.80) & inward & (d <= np.minimum(segd(C, JP['thigh_l'], JP['calf_l'])[0], segd(C, JP['thigh_r'], JP['calf_r'])[0]) + 1e-9)] = 3
    return cls, JP, C


def contour(V, F, y):
    """Points where the triangles cross the plane at height y."""
    a = V[F, 1] - y; P = []
    for i in range(3):
        j = (i + 1) % 3; m = (a[:, i] > 0) != (a[:, j] > 0)
        s = a[m, i] / (a[m, i] - a[m, j]); P.append(V[F[m, i]] + (V[F[m, j]] - V[F[m, i]]) * s[:, None])
    return np.concatenate(P) if P else np.zeros((0, 3))


def radial(P, cx, cz, th, half=np.radians(9), far=True):
    """Distance from (cx, cz) to the section in each direction th (the farthest point within +-half, or nan)."""
    d = P[:, [0, 2]] - [cx, cz]; r = np.linalg.norm(d, axis=1); a = np.arctan2(d[:, 1], d[:, 0]); out = np.full(len(th), np.nan)
    for k, t in enumerate(th):
        m = np.abs((a - t + np.pi) % (2 * np.pi) - np.pi) < half
        if m.any(): out[k] = r[m].max() if far else r[m].min()
    return out


def fillnan(r):
    """Close gaps in a periodic profile by linear interpolation."""
    n = len(r); ok = ~np.isnan(r)
    if ok.all(): return r
    x = np.arange(n); xo = x[ok]; return np.interp(x, np.r_[xo - n, xo, xo + n], np.r_[r[ok], r[ok], r[ok]])


def smooth_periodic(r, k=2):
    for _ in range(k): r = 0.25 * np.roll(r, 1) + 0.5 * r + 0.25 * np.roll(r, -1)
    return r


def main(src, out):
    h = G.Hero(src); j, b = G.load(src); V, F, UV, Jn, W, N = h.V, h.F, h.UV, h.J, h.W, h.N
    cls, JP, C = classify(h)
    keep = (cls == 0) | (cls == 2) | ((cls == 1) & (C[:, 1] < LEG0 + 0.015))
    body_above = (cls == 0) & (C[:, 1] > CUT - 0.01)
    # the waist ring at 1.00 m (a clean closed section); kept faces between the cut and it that stand off that ring by more
    # than 2.5 cm are the coat's flare and a pocket flap of the old skirt: they go with it
    domf = np.array(h.jnames)[Jn[np.arange(len(V)), W.argmax(1)]][F[:, 0]]
    torso = np.array([d.startswith(("pelvis", "spine")) for d in domf])     # not the blade hanging from the right hand
    ring = contour(V, F[(cls == 0) & (C[:, 1] > 0.97) & torso], 1.0); cz_ = 0.10
    def rring(P_):
        a_ = np.arctan2(P_[:, 2] - cz_, P_[:, 0]); ra = np.arctan2(ring[:, 2] - cz_, ring[:, 0]); rr = np.hypot(ring[:, 0], ring[:, 2] - cz_)
        o = np.argsort(ra); return np.interp(a_, ra[o], rr[o], period=2 * np.pi)
    flap = (cls == 0) & (C[:, 1] > CUT - 0.01) & (V[F, 1].max(1) < 0.985) & (np.hypot(C[:, 0], C[:, 2] - cz_) > rring(C) + 0.025)
    cls[flap] = 3; keep = keep & ~flap; body_above = body_above & ~flap
    th = np.linspace(-np.pi, np.pi, NA, endpoint=False)
    ylo = np.linspace(LEG0, LEGTOP, 8); ys = np.r_[LEG0 - KNEE, ylo, np.linspace(LEGTOP + 0.03, TOP, 8)]
    secT = ring
    jl = {n: i for i, n in enumerate(h.jnames)}
    newV, newUV, newJ, newW, newF, lids, lidup = [], [], [], [], [], [], []
    nF = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    XM = (JP['calf_l'][0] + JP['calf_r'][0]) / 2          # the crotch plane, half way between the two leg centre lines
    for s, sx in (('l', 1), ('r', -1)):
        a, bb = JP['thigh_' + s], JP['calf_' + s]
        def axis(y): t = (a[1] - y) / (a[1] - bb[1]); return a + (bb - a) * t
        # this leg's own old surface: outward-facing faces near its axis (the coat sheets that hugged it face inward)
        d_, t_ = segd(C, a, bb); ax_ = a + (bb - a) * t_[:, None]; ow_ = C - ax_; ow_[:, 1] = 0
        legs = (d_ < 0.15) & ((nF * ow_).sum(1) > 0) & (C[:, 1] > LEG0 - 0.03) & (C[:, 1] < LEGTOP + 0.03) & (cls != 2) & (sx * (C[:, 0] - XM) > -0.02)
        LF = F[legs]; Lc = V[LF].mean(1)
        Rl = np.array([fillnan(radial(contour(V, LF, y), axis(y)[0], axis(y)[2], th)) for y in ylo])
        Rl = np.array([smooth_periodic(r, 2) for r in Rl]); Rl[1:-1] = 0.25 * Rl[:-2] + 0.5 * Rl[1:-1] + 0.25 * Rl[2:]
        Rl -= 0.002
        c0 = axis(CUT); P2 = secT[np.linalg.norm(secT[:, [0, 2]] - [c0[0], c0[2]], axis=1) > 0.03]
        rT = smooth_periodic(fillnan(radial(P2, c0[0], c0[2], th, far=False)), 2) - 0.006
        P = np.zeros((len(ys), NA, 3))
        for k, y in enumerate(ys):
            c = axis(min(y, a[1]))
            if k == 0: r = Rl[0] - 0.006            # a sleeve down inside the old calf: a bent knee opens the seam onto it, not onto the calf's inside
            elif k <= len(ylo): r = Rl[k - 1]
            else:
                u = (y - LEGTOP) / (TOP - LEGTOP); u = u * u * (3 - 2 * u); r = (1 - u) * Rl[-1] + u * rT
            x = c[0] + r * np.cos(th); z = c[2] + r * np.sin(th)
            x = np.where(sx * (x - XM) < 0.0, XM, x)   # the two legs meet on the plane half way between them: a closed crotch
            P[k, :, 0], P[k, :, 1], P[k, :, 2] = x, y, z
        # weights: old leg below, pelvis at the top, the centre plane shared by both legs
        def weights(p):
            y = p[1]; u = np.clip((y - 0.70) / (TOP - 0.02 - 0.70), 0, 1); u = u * u * (3 - 2 * u)
            i = np.argmin(np.linalg.norm(Lc - p, axis=1)); vi = LF[i][np.argmax(W[LF[i]].max(1))]
            w = {}
            for q in range(4):
                if W[vi, q] > 0: w[h.jnames[Jn[vi, q]]] = w.get(h.jnames[Jn[vi, q]], 0) + W[vi, q] * (1 - u)
            w['pelvis'] = w.get('pelvis', 0) + u
            # the crotch: within CROTCH of the centre plane the weights blend toward pelvis 0.4 + each thigh 0.3, the same for
            # both legs' corners, so a lunge spreads the seam over the band instead of tearing one row of faces (tear_check)
            f_ = max(0.0, 1 - abs(p[0] - XM) / CROTCH) * min(1.0, max(0.0, (p[1] - 0.74) / 0.10)); f_ = f_ * f_ * (3 - 2 * f_)   # only at the crotch, not the knees
            if f_ > 0:
                w = {k_: v * (1 - f_) for k_, v in w.items()}
                for k_, v in (('pelvis', 0.4), ('thigh_l', 0.3), ('thigh_r', 0.3)): w[k_] = w.get(k_, 0) + v * f_
            it = sorted(w.items(), key=lambda kv: -kv[1])[:4]; tot = sum(v for _, v in it)
            return [jl[k_] for k_, _ in it] + [0] * (4 - len(it)), [v / tot for _, v in it] + [0] * (4 - len(it))
        # UVs: mirror the old thigh up from LEGTOP (continuous at the seam), one source face per new face
        def src_face(p):
            y = p[1]; ym = y if y <= LEGTOP else max(LEGTOP - (y - LEGTOP), LEG0 + 0.04)
            k_ = int(np.clip(np.searchsorted(ylo, ym), 0, len(ylo) - 1)); c = axis(ym); d = p - axis(y); d[1] = 0
            q2 = c + d / (np.linalg.norm(d) + 1e-9) * np.interp(np.arctan2(d[2], d[0]), np.r_[th, th[0] + 2 * np.pi], np.r_[Rl[k_], Rl[k_][0]]); q2[1] = ym
            return np.argmin(np.linalg.norm(Lc - q2, axis=1)), ym
        def bary_uv(fi, p):
            A_, B_, C_ = V[LF[fi]]; e0, e1 = B_ - A_, C_ - A_; nrm = np.cross(e0, e1); nrm /= np.linalg.norm(nrm) + 1e-12
            p = p - nrm * ((p - A_) @ nrm); M = np.array([e0, e1]).T; l = np.linalg.lstsq(M, p - A_, rcond=None)[0]
            l = np.clip(l, -0.3, 1.3); return UV[LF[fi][0]] + l[0] * (UV[LF[fi][1]] - UV[LF[fi][0]]) + l[1] * (UV[LF[fi][2]] - UV[LF[fi][0]])
        for k in range(len(ys) - 1):
            for m in range(NA):
                m2 = (m + 1) % NA; quad = [P[k, m], P[k, m2], P[k + 1, m2], P[k + 1, m]]
                if sx > 0: tris = [(0, 2, 1), (0, 3, 2)]
                else: tris = [(0, 2, 1), (0, 3, 2)]
                # UVs: the trousers' own tile, a quarter of it per quad so it repeats every 4 columns and 4 rings without a seam
                # (copying the old thigh's texels brought the old coat hem's gold onto the knee)
                cu = [(m % 4) / 4, (m % 4 + 1) / 4, (m % 4 + 1) / 4, (m % 4) / 4]; cv = [(k % 4) / 4, (k % 4) / 4, (k % 4 + 1) / 4, (k % 4 + 1) / 4]
                for t in tris:
                    for i in t:
                        p = quad[i]; newV.append(p); newUV.append(pants_uv(cu[i], cv[i])); jj, ww = weights(p); newJ.append(jj); newW.append(ww)
                    newF.append([len(newV) - 3, len(newV) - 2, len(newV) - 1])
        # a lid on the waist ring: where the skirt swings off the torso (a lean, a lunge) the eye looks down into the
        # trousers' open top, seen from inside (build-free sweep, Sword_Idle at the battle camera)
        # and one at the foot of the sleeve inside the calf (no open edge left on the new trousers)
        for ring, up in ((P[-1], 1.0), (P[0], -1.0)):
            cc = ring.mean(0)
            for m in range(NA):
                pts = [cc, ring[m], ring[(m + 1) % NA]]
                for p, (u_, v_) in zip(pts, ((0.5, 0.5), (0.3, 0.3), (0.7, 0.3))):
                    newV.append(p); newUV.append(pants_uv(u_, v_)); jj, ww = weights(p); newJ.append(jj); newW.append(ww)
                newF.append([len(newV) - 3, len(newV) - 2, len(newV) - 1]); lids.append(len(newF) - 1); lidup.append(up)
    newV = np.array(newV); newF = np.array(newF)
    # winding: outward from the leg axis (the waist lids face up, the sleeve-foot lids down)
    lidset = dict(zip(lids, lidup))
    for f in range(len(newF)):
        p = newV[newF[f]]; n = np.cross(p[1] - p[0], p[2] - p[0]); c = p.mean(0)
        s = 1 if c[0] >= XM else -1; ax = JP["thigh_l" if s > 0 else "thigh_r"]; ow = c - ax; ow[1] = 0
        if f in lidset: ow = np.array([0.0, lidset[f], 0.0])
        if n @ ow < 0: newF[f] = newF[f][[0, 2, 1]]
    nn = np.cross(newV[newF[:, 1]] - newV[newF[:, 0]], newV[newF[:, 2]] - newV[newF[:, 0]]); nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-12
    vn = np.zeros_like(newV)
    for f in range(len(newF)): vn[newF[f]] += nn[f]
    # smooth: average normals of corners at the same position
    key = np.round(newV / 1e-4).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    acc = np.zeros((inv.max() + 1, 3)); np.add.at(acc, inv, vn); vn = acc[inv]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    # loose scraps of the old coat left at the waist (a flap that hung off the left hip): pieces under 40 faces
    wid = G.weld(V, 2e-4); ki = np.where(keep)[0]; lab = G.components(F[ki], wid); cnt = np.bincount(lab)
    scrap = np.zeros(len(F), bool); scrap[ki] = (cnt[lab] < 40) & (C[ki, 1] > 0.85) & (C[ki, 1] < 1.15); keep = keep & ~scrap; cls[scrap] = 3
    # a clean cut: corners of the kept body faces that hang below the cut (the soup's triangles straddle it as jagged teeth
    # over the trousers in the coat's front opening) are lifted onto the cut line
    V = V.copy(); body_k = keep & (cls == 0); low = np.unique(F[body_k]); low = low[V[low, 1] < CUT]; V[low, 1] = CUT
    KF = F[keep]; idx = np.unique(KF); remap = -np.ones(len(V), int); remap[idx] = np.arange(len(idx))
    V2 = np.r_[V[idx], newV]; N2 = np.r_[N[idx], vn]; UV2 = np.r_[UV[idx], np.array(newUV)]
    J2 = np.r_[Jn[idx], np.array(newJ)]; W2 = np.r_[W[idx], np.array(newW)]
    F2 = np.r_[remap[KF], newF + len(idx)]
    nb = G.set_geometry(j, b, V2, N2, np.clip(UV2, 0, 1), J2, W2, F2); G.save(out, j, nb)
    np.save(out + '.newfaces.npy', np.arange(len(KF), len(F2)))
    print(f'[talvo_coat] removed {int((~keep).sum())} faces (coat skirt {int((cls == 3).sum())}, old trouser legs above the knee {int(((cls == 1) & (C[:, 1] >= LEG0 + 0.015)).sum())}); trousers +{len(newF)} faces; {len(V2)} vertices')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
