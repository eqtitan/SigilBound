# talvo_sabre.py - Talvo's sabre rebuilt as a steel sabre with a flame-edge glow, as on his card (L334).
# The generator gave him no blade: a flat one-sided dark strip hanging from the wrist and a 1 m orange flame lump past the
# fist (1482 faces led by hand_r more than 16 cm from the hand joint). Both go. The new sabre is built in the grip frame the
# kit heroes' weapons use (ubc.py grip_frame: Z from the little-finger knuckle to the index knuckle, X toward the palm, the
# origin in the fist under the middle knuckle), so the shared sword clips hold it like every other sword:
#   a curved single-edge blade (76 cm, 3.4 cm wide, edge on the knuckle side, convex), a gold guard, a gold knuckle bow
#   round the fist (as on his card), a leather grip and a gold pommel; rigid on hand_r.
# Texture: its own tiles in free atlas space (steel blade with a bright bevel and edge; gold; leather). The glow map lights
# the cutting edge orange (his Flame element), brightest toward the tip.
#   python talvo_sabre.py IN.glb OUT.glb MAPDIR_IN MAPDIR_OUT
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G

RECT = {"blade": (734, 704, 42, 116), "gold": (28, 130, 32, 80), "leather": (62, 130, 32, 80)}
L, W, T = 0.76, 0.046, 0.0095          # blade length, width, spine thickness
Z0 = 0.058                              # blade root above the grip origin
CURVE = 0.085                           # m: the tip sits this far back toward the spine side


def frame(JP):
    h = JP["hand_r"]; i1, p1, m1, th = JP["index_01_r"], JP["pinky_01_r"], JP["middle_01_r"], JP["thumb_02_r"]
    z = (i1 - p1) / np.linalg.norm(i1 - p1); along = (m1 - h) / np.linalg.norm(m1 - h)
    palm = np.cross(z, along); palm /= np.linalg.norm(palm)
    if palm @ (th - h) < 0: palm = -palm
    edge = along - z * (along @ z); edge /= np.linalg.norm(edge)          # the cutting edge faces the knuckles
    o = m1 + palm * 0.028 - along * 0.012
    return o, palm, edge, z


def tile_uv(name, u, v):
    x, y, w, h = RECT[name]; u = np.clip(u, 0.03, 0.97); v = np.clip(v, 0.03, 0.97)
    return np.c_[(x + u * w) / 1024.0, (y + v * h) / 1024.0]


def tube(path, radii, sides, name):
    """Rings along a polyline (local coords), capped; returns tris (n,3,3) and uvs (n,3,2)."""
    path = np.asarray(path, float); n = len(path); tris, uvs = [], []
    tang = np.gradient(path, axis=0); tang /= np.linalg.norm(tang, axis=1, keepdims=True)
    ref = np.array([1.0, 0, 0]) if abs(tang[0][0]) < 0.9 else np.array([0, 1.0, 0])
    rings = []
    for i in range(n):
        a = np.cross(tang[i], ref); a /= np.linalg.norm(a); b = np.cross(tang[i], a)
        ang = np.linspace(0, 2 * np.pi, sides, endpoint=False)
        rings.append(path[i] + radii[i] * (np.outer(np.cos(ang), a) + np.outer(np.sin(ang), b)))
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides; q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            uq = tile_uv(name, np.array([k, k + 1, k + 1, k]) / sides, np.array([i, i, i + 1, i + 1]) / (n - 1))
            tris += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]; uvs += [uq[[0, 1, 2]], uq[[0, 2, 3]]]
    for i, s in ((0, -1), (n - 1, 1)):
        c = path[i]; uc = tile_uv(name, np.array([0.5]), np.array([0.5]))[0]
        for k in range(sides):
            k2 = (k + 1) % sides; tris.append([c, rings[i][k], rings[i][k2]]); uvs.append(np.array([uc, uc, uc]))
    return np.array(tris), np.array(uvs)


def blade():
    """The blade in grip coords (x palm, y edge, z up): stations along z, a wedge section (spine at -y, edge at +y)."""
    ns = 24; tris, uvs = [], []
    zs = Z0 + np.linspace(0, L, ns); s = (zs - Z0) / L
    off = -CURVE * s ** 2                                   # curves back: the edge side is convex
    w = W * np.where(s < 0.86, 1 - 0.18 * s, (1 - s) / 0.14 * 0.85)
    w = np.maximum(w, 0.0015)
    # section: spine (-y) to edge (+y); u across the blade for the texture
    sec_y = np.array([-0.5, -0.5, 0.15, 0.5, 0.15]); sec_x = np.array([0.5, -0.5, -0.32, 0.0, 0.32]); sec_u = np.array([0.0, 0.0, 0.62, 1.0, 0.62])
    tip_shift = np.where(s > 0.86, (s - 0.86) / 0.14, 0) * 0.5   # the point sits toward the edge (a sabre's clipped tip)
    P = np.zeros((ns, 5, 3))
    for i in range(ns):
        th_ = T * (1 - 0.55 * s[i])
        P[i, :, 0] = sec_x * th_
        P[i, :, 1] = off[i] + sec_y * w[i] + tip_shift[i] * w[i] * 0.5
        P[i, :, 2] = zs[i]
    for i in range(ns - 1):
        for k in range(5):
            k2 = (k + 1) % 5; q = [P[i, k], P[i, k2], P[i + 1, k2], P[i + 1, k]]
            u = np.array([sec_u[k], sec_u[k2], sec_u[k2], sec_u[k]])
            if k == 0: u = np.array([0.0, 0.04, 0.04, 0.0])       # the flat spine face
            uq = tile_uv("blade", u, np.array([s[i], s[i], s[i + 1], s[i + 1]]))
            tris += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]; uvs += [uq[[0, 1, 2]], uq[[0, 2, 3]]]
    c = P[0].mean(0); uc = tile_uv("blade", np.array([0.3]), np.array([0.02]))[0]
    for k in range(5): tris.append([c, P[0, (k + 1) % 5], P[0, k]]); uvs.append(np.array([uc, uc, uc]))
    tip = P[-1].mean(0); uc = tile_uv("blade", np.array([0.9]), np.array([0.98]))[0]
    for k in range(5): tris.append([tip, P[-1, k], P[-1, (k + 1) % 5]]); uvs.append(np.array([uc, uc, uc]))
    return np.array(tris), np.array(uvs)


def hilt():
    parts = []
    # leather grip
    zg = np.linspace(-0.078, 0.045, 7); parts.append(tube(np.c_[np.zeros(7), np.zeros(7), zg], np.full(7, 0.0145), 10, "leather"))
    # gold guard: a short flattened tube across the blade root (edge direction) with rounded ends
    yy = np.linspace(-0.040, 0.046, 7); parts.append(tube(np.c_[np.zeros(7), yy, np.full(7, 0.050)], 0.014 - 0.005 * np.abs(np.linspace(-1, 1, 7)) ** 2, 8, "gold"))
    # gold knuckle bow: from the guard's edge end round the fist to the pommel
    t = np.linspace(0, 1, 11); by = 0.040 + 0.045 * np.sin(np.pi * t); bz = 0.050 + (-0.088 - 0.050) * t
    parts.append(tube(np.c_[np.zeros(11), by, bz], np.full(11, 0.008), 8, "gold"))
    # pommel
    a = np.linspace(-1, 1, 5); parts.append(tube(np.c_[np.zeros(5), np.zeros(5), -0.088 + 0.018 * a], 0.024 * np.sqrt(1 - a ** 2 * 0.85), 10, "gold"))
    # ferrule at the blade root
    parts.append(tube(np.c_[np.zeros(3), np.zeros(3), np.array([0.046, 0.052, 0.060])], np.array([0.016, 0.017, 0.012]), 10, "gold"))
    return parts


def paint(md_in, md_out):
    rng = np.random.default_rng(3)
    def steel(w, h):
        u = (np.arange(w) + 0.5) / w; v = (np.arange(h) + 0.5) / h; U, Vv = np.meshgrid(u, v)
        base = np.array([150.0, 156, 166])
        lum = 0.78 + 0.22 * np.exp(-((U - 0.62) / 0.05) ** 2) + 0.28 * np.exp(-((U - 0.95) / 0.05) ** 2) - 0.12 * (U < 0.08)
        lum = lum * (1 + 0.04 * rng.normal(size=U.shape))
        hot = np.clip((U - 0.62) / 0.38, 0, 1)[..., None] * 0.6              # the cutting edge glows hot in the albedo too
        return base[None, None] * lum[..., None] * (1 - hot) + np.array([255.0, 130, 40]) * hot
    def glow(w, h):
        u = (np.arange(w) + 0.5) / w; v = (np.arange(h) + 0.5) / h; U, Vv = np.meshgrid(u, v)
        e = 0.7 * np.clip((U - 0.55) / 0.45, 0, 1) ** 1.3 * (0.6 + 0.4 * np.clip(Vv * 1.3, 0, 1))   # modest: under the element rim, no bloom   # the whole edge bevel burns, hottest at the edge and tip
        flick = 0.85 + 0.15 * np.sin(Vv * 40 + rng.uniform(0, 6)) ; e = e * flick
        col = np.array([255.0, 120, 28]) * e[..., None] + np.array([255.0, 210, 120]) * (e[..., None] ** 3) * 0.5
        return col
    gold = lambda w, h: np.array([200.0, 158, 72])[None, None] * (0.9 + 0.2 * rng.random((h, w, 1)))
    leather = lambda w, h: np.array([58.0, 38, 26])[None, None] * (0.85 + 0.3 * ((np.arange(h)[:, None, None] % 6) < 2) * 0.5 + 0.08 * rng.random((h, w, 1)))
    alb = {"blade": steel, "gold": gold, "leather": leather}
    for nm, ext, kind in (("albedo", "jpg", "alb"), ("ao", "jpg", "ao"), ("normal", "jpg", "nrm"), ("glow", "png", "glow")):
        p = f"{md_in}/SB_Hero_talvo_HD_{nm}.{ext}"; im = np.asarray(Image.open(p).convert("RGB")).copy(); S_ = im.shape[0] / 1024.0
        for t, (x, y, w, h) in RECT.items():
            X0, Y0, X1, Y1 = int(x * S_), int(y * S_), int(np.ceil((x + w) * S_)), int(np.ceil((y + h) * S_))
            ww, hh = X1 - X0, Y1 - Y0
            if kind == "alb": src = alb[t](ww, hh)
            elif kind == "ao": src = np.full((hh, ww, 3), 225.0)
            elif kind == "nrm": src = np.tile(np.array([128.0, 128, 255]), (hh, ww, 1))
            else: src = glow(ww, hh) if t == "blade" else np.zeros((hh, ww, 3))
            im[Y0:Y1, X0:X1] = src.clip(0, 255).astype(np.uint8)
        out = f"{md_out}/SB_Hero_talvo_HD_{nm}.{ext}"
        Image.fromarray(im).save(out, quality=95) if ext == "jpg" else Image.fromarray(im).save(out)


def fill_holes(V, F, UV, Jn, W, keep, centre, reach=0.2):
    """The old strip ran through the fist and was fused into the wrist and the front of the fist: cutting it out leaves
    closed open-edge loops there. Each loop near the hand gets a slightly domed cap (centre + a mid ring), outward
    away from the hand joint, UVs from the nearest kept face, weights from the loop's own vertices."""
    wid = G.weld(V, 2e-4); KF = F[keep]; Fw = wid[KF]
    E = np.r_[Fw[:, [0, 1]], Fw[:, [1, 2]], Fw[:, [2, 0]]]; Eo = np.r_[KF[:, [0, 1]], KF[:, [1, 2]], KF[:, [2, 0]]]
    _, inv, c = np.unique(np.sort(E, 1), axis=0, return_inverse=True, return_counts=True); one = c[inv.ravel()] == 1
    bnd, bo = E[one], Eo[one]; mid = (V[bo[:, 0]] + V[bo[:, 1]]) / 2; near = np.linalg.norm(mid - centre, axis=1) < reach
    bnd, bo = bnd[near], bo[near]; vof = {}
    for (a, b), (oa, ob) in zip(bnd, bo): vof[a] = oa; vof[b] = ob
    nxt = {}
    for a, b in bnd: nxt.setdefault(a, []).append(b)
    seen, loops = set(), []
    for a, b in bnd:
        if (a, b) in seen: continue
        loop = [a]; nx = b; seen.add((a, b))
        while nx != a and len(loop) < 200:
            loop.append(nx); cand = [y for y in nxt.get(nx, []) if (nx, y) not in seen]
            if not cand: break
            seen.add((nx, cand[0])); nx = cand[0]
        if nx == a and len(loop) >= 3: loops.append([vof[w] for w in loop])
    Kc = V[KF].mean(1); tris, uvs, js, ws = [], [], [], []
    for lp in loops:
        P = V[lp]; c0 = P.mean(0); _, _, vt = np.linalg.svd(P - c0); n = vt[2]
        if n @ (c0 - centre) < 0: n = -n
        rad = np.linalg.norm(P - c0, axis=1).mean(); cen = c0 + n * rad * 0.25
        M = (P + cen) / 2 + n * rad * 0.06
        L = len(lp)
        for k in range(L):
            k2 = (k + 1) % L
            for t in ([cen, M[k], M[k2]], [M[k], P[k], P[k2]], [M[k], P[k2], M[k2]]):
                t = np.array(t); nn = np.cross(t[1] - t[0], t[2] - t[0])
                if nn @ n < 0: t = t[[0, 2, 1]]
                tris.append(t)
        for t in tris[len(uvs) // 3:]:
            fi = KF[np.argmin(np.linalg.norm(Kc - t.mean(0), axis=1))]; A_, B_, C_ = V[fi]; Mx = np.array([B_ - A_, C_ - A_]).T
            for q in t:
                l = np.clip(np.linalg.lstsq(Mx, q - A_, rcond=None)[0], -0.3, 1.3); uvs.append(UV[fi[0]] + l[0] * (UV[fi[1]] - UV[fi[0]]) + l[1] * (UV[fi[2]] - UV[fi[0]]))
                vi = lp[int(np.argmin(np.linalg.norm(P - q, axis=1)))]; js.append(Jn[vi]); ws.append(W[vi])
    return (np.array(tris).reshape(-1, 3, 3) if tris else np.zeros((0, 3, 3))), np.array(uvs).reshape(-1, 2), np.array(js).reshape(-1, 4), np.array(ws).reshape(-1, 4), len(loops)


def main(src, dst, md_in, md_out):
    h = G.Hero(src); j, b = G.load(src); V, F = h.V, h.F; C = V[F].mean(1)
    JP = {n: np.linalg.inv(h.IBM[i])[:3, 3] for i, n in enumerate(h.jnames)}
    domv = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
    old = (domv[F] == "hand_r").any(1) & (np.linalg.norm(C - JP["hand_r"], axis=1) > 0.16)
    keep = ~old
    o, xa, ya, za = frame(JP); Rm = np.stack([xa, ya, za], 1)      # local (x palm, y edge, z up) -> world
    tris, uvs = [], []
    bt, bu = blade(); tris.append(bt); uvs.append(bu)
    for t_, u_ in hilt(): tris.append(t_); uvs.append(u_)
    T3 = np.concatenate(tris); U3 = np.concatenate(uvs)
    Wp = (T3.reshape(-1, 3) @ Rm.T + o).reshape(-1, 3, 3)
    # outward winding per part: from each triangle toward its part's local axis is inward; use the centroid of all parts
    nn = np.cross(Wp[:, 1] - Wp[:, 0], Wp[:, 2] - Wp[:, 0])
    # local axis point for each triangle: the nearest point on the blade/grip axis (z line) or the bow/guard path
    loc = T3.mean(1); ax = np.zeros_like(loc); ax[:, 2] = loc[:, 2]
    ax[:, 1] = np.where(loc[:, 2] > Z0, -CURVE * ((loc[:, 2] - Z0) / L).clip(0, 1) ** 2, 0)
    bow = (np.abs(loc[:, 1]) > 0.03) & (loc[:, 2] < 0.045)
    t_b = np.clip((loc[:, 2] - 0.050) / (-0.138), 0, 1); ax[bow, 1] = 0.040 + 0.045 * np.sin(np.pi * t_b[bow])
    guard = (np.abs(loc[:, 2] - 0.050) < 0.016) & (np.abs(loc[:, 1]) <= 0.047); ax[guard, 1] = loc[guard, 1]; ax[guard, 2] = 0.050
    ow = (loc - ax) @ Rm.T
    flip = (nn * ow).sum(1) < 0; Wp[flip] = Wp[flip][:, [0, 2, 1]]; U3[flip] = U3[flip][:, [0, 2, 1]]
    nv = Wp.reshape(-1, 3); fn = np.cross(Wp[:, 1] - Wp[:, 0], Wp[:, 2] - Wp[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    key = np.round(nv / 2e-5).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    acc = np.zeros((inv.max() + 1, 3)); np.add.at(acc, inv, np.repeat(fn, 3, 0)); vn = acc[inv]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    hr = h.jnames.index("hand_r"); n_new = len(nv)
    KF = F[keep]; idx = np.unique(KF); remap = -np.ones(len(V), int); remap[idx] = np.arange(len(idx))
    HT, HU, HJ, HW, nloops = fill_holes(V, F, h.UV, h.J, h.W, keep, JP["hand_r"])
    hv = HT.reshape(-1, 3); hn = np.cross(HT[:, 1] - HT[:, 0], HT[:, 2] - HT[:, 0]); hn /= np.linalg.norm(hn, axis=1, keepdims=True) + 1e-12
    hn = np.repeat(hn, 3, 0)
    V2 = np.r_[V[idx], nv, hv]; N2 = np.r_[h.N[idx], vn, hn]; UV2 = np.r_[h.UV[idx], U3.reshape(-1, 2), HU]
    J2 = np.r_[h.J[idx], np.tile([hr, 0, 0, 0], (n_new, 1)), HJ]; W2 = np.r_[h.W[idx], np.tile([1.0, 0, 0, 0], (n_new, 1)), HW]
    F2 = np.r_[remap[KF], np.arange(n_new + len(hv)).reshape(-1, 3) + len(idx)]
    nb = G.set_geometry(j, b, V2, N2, np.clip(UV2, 0, 1), J2, W2, F2); G.save(dst, j, nb)
    np.save(dst + ".newfaces.npy", np.arange(len(KF), len(KF) + n_new // 3))
    paint(md_in, md_out)
    tip = (np.array([0, -CURVE, Z0 + L]) @ Rm.T + o)
    print(f"[talvo_sabre] old weapon {int(old.sum())} faces removed; {nloops} holes it left in the wrist and fist capped (+{len(HT)} faces); sabre +{n_new // 3} faces, tip at {tip.round(2)} (rest); {len(V2)} vertices")


if __name__ == "__main__":
    main(*sys.argv[1:5])
