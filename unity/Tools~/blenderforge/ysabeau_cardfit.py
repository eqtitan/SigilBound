"""Ysabeau, body pass 11 (L367), after ysabeau_haircalm.py: patches the GLB and its four maps IN PLACE, once.
  python ysabeau_cardfit.py HERO.glb HERO_albedo.jpg HERO_ao.jpg HERO_normal.jpg HERO_glow.png

Her model against her card (Resources/Portraits/portrait_ysabeau.jpg, review of real build 50779383497): the card has a
tall standing teal collar with a gold edge, open at the front; teal cloth with a gold edge in an open V between the
brown bodice panels; dark layered shoulder caps with a gold trim line. The model had one plain brown jerkin with a round
neck. Wing vertices and wing texels are never touched (asserted). What it does:
  - Collar: a closed standing collar (outer wall, gold top band and rim, inner wall, underside, two front ends) around
    the jerkin's old neck ring, open over the front. It follows the jerkin's own bones (the nearest neck-ring weights),
    its top leaning a little on neck_01, so it neither stretches nor rides up into the jaw; its radius stays outside the
    neck and jaw and inside the hair at every height (measured on the mesh, per direction).
  - The old neck ring becomes the teal shirt's neckband (flat teal texel) and sits inside the collar.
  - Chest: the jerkin's front triangles get one chart of their own (baked from the old texels, texel for texel density
    as before or finer), and the teal V with its gold edge is painted there.
  - Shoulder caps: darker leather, a gold trim line all round the rim, and a second, smaller plate with its own gold lip
    on top of each.
  - Crown: the open slit in the top hair (a missing wall where the parting steps down) is closed, so no scalp or sky
    shows through it.
  - Behind her left ear: the two loose outer hair layers that showed as ragged near-black pieces past her front lock are
    removed; the back hair's own outline is what shows there now."""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
from scipy.ndimage import binary_dilation, distance_transform_edt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import unit, texels, ss

AX = np.array([-0.004, -0.043])          # the neck's axis in x, z (as passes 8 and 9)
NSEG, OPEN = 24, np.radians(33.0)        # collar columns; half-angle of the front opening
WALL, GOLD_H = 0.005, 0.007              # collar wall thickness; height of its gold top band
TOP_FRONT, TOP_SIDE = 1.533, 1.574       # the collar's top edge at its front ends and from the sides round the back
NECK_LEAN = 0.3                          # share of neck_01 at the collar's top edge
TEAL = np.array([36.0, 79.0, 70.0])      # the sleeves' teal (median texel)
CHEST_SC = 420.0                         # chest chart, texels per metre
V_TOP, V_APEX, V_HALF, V_GOLD = 1.497, 1.300, 0.046, 0.0065
CAP_DARK = 0.62                          # shoulder cap leather: this share of its old value
PLATE_R, PLATE_UP, PLATE_LIP = 0.092, 0.007, 0.006


def main():
    glb, alb_p, ao_p, nm_p, gl_p = sys.argv[1:6]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_haircalm"), "run ysabeau_haircalm.py first"
    assert not ex.get("ysabeau_cardfit"), "this GLB already has this pass"
    rect = ex["ysabeau_calm_rect"]
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F.copy()
    J = h.J.copy(); Wt = h.W.astype(float).copy(); nv0 = len(V); nf0 = len(F); V0, UV0, F0 = V.copy(), UV.copy(), F.copy()
    jn = list(h.jnames); nj = len(jn); dom = np.array([jn[J[i][np.argmax(Wt[i])]] for i in range(nv0)])
    wingv = np.array([d.startswith("sb_3") or d.startswith("sb_7") for d in dom]); wf0 = wingv[F].any(1)
    wid = G.weld(V); lab = G.components(F, wid)
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    pick = lambda test: [c for c, (lo, hi, n) in comp.items() if test(lo, hi, n)]
    tunic = pick(lambda lo, hi, n: n > 1200 and lo[1] < 1.05 and hi[1] > 1.5 and hi[0] - lo[0] < 0.5)
    head = pick(lambda lo, hi, n: n > 800 and lo[1] < 1.50 and hi[1] > 1.75 and hi[2] > 0.10 and hi[0] - lo[0] < 0.2)
    neck = pick(lambda lo, hi, n: 300 < n < 600 and lo[1] > 1.44 and hi[1] < 1.56 and hi[0] - lo[0] < 0.2 and hi[2] < 0.03)
    caps = pick(lambda lo, hi, n: n == 40 and lo[1] > 1.39 and hi[1] < 1.52 and abs(lo[0]) > 0.08)
    assert len(tunic) == 1 and len(head) == 1 and len(neck) == 1 and len(caps) == 2, (tunic, head, neck, caps)
    tunic, head, neck = tunic[0], head[0], neck[0]
    uvp = UV[F] * 1024.0
    hair_uv = (uvp.min(1) >= [rect[0] * 1024, 550]).all(1) & (uvp.max(1) <= [rect[2] * 1024, rect[3] * 1024]).all(1)
    hair_parts = [c for c in np.unique(lab[hair_uv]) if hair_uv[lab == c].all()]
    fnr = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn = unit(fnr); fc = V[F].mean(1)

    def samples(faces, n=5):
        bc = np.array([[a, c_, n - a - c_] for a in range(n + 1) for c_ in range(n + 1 - a)]) / n
        return np.einsum("sk,fkd->fsd", bc, V[F[faces]]).reshape(-1, 3)
    pol = lambda P: (np.hypot(P[:, 0] - AX[0], P[:, 2] - AX[1]), np.arctan2(P[:, 0] - AX[0], P[:, 2] - AX[1]))
    adiff = lambda a, t: np.abs((a - t + np.pi) % (2 * np.pi) - np.pi)

    maps = {}
    for key, p in (("alb", alb_p), ("ao", ao_p), ("nm", nm_p), ("gl", gl_p)):
        im = Image.open(p); im.load(); maps[key] = [im, np.asarray(im).copy(), np.zeros(im.size[::-1], bool), p]
    AL = np.asarray(maps["alb"][0].convert("RGB")).astype(float); H, W = AL.shape[:2]; A2 = AL.copy(); ach = maps["alb"][2]
    AO = maps["ao"][1]; ka = W // AO.shape[1]
    point = (uvp.max(1) - uvp.min(1)).max(1) < 1e-6
    cv = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cv)
    for t in uvp: dr.polygon([tuple(p) for p in t], fill=255, outline=255)
    used = np.asarray(cv) > 0
    for x, y in np.unique(np.round(uvp[point][:, 0]).astype(int), axis=0): used[y - 8:y + 8, x - 8:x + 8] = True
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(wf0)[0], W, H); wing_tex = np.zeros((H, W), bool); wing_tex[wy, wx] = True
    mcu = lambda m: np.kron(m.reshape(H // 16, 16, W // 16, 16).any((1, 3)), np.ones((16, 16), bool))
    wing_mcu = mcu(wing_tex)
    busy = binary_dilation(used, iterations=4) | wing_mcu
    busy[int(rect[1] * H) - 8:int(rect[3] * H) + 8, int(rect[0] * W) - 8:int(rect[2] * W) + 8] = True     # the calm rect is its own business
    def free_block(bw, bh):
        ii = np.pad(np.cumsum(np.cumsum(busy, 0), 1), ((1, 0), (1, 0)))
        s = ii[bh:, bw:] - ii[:-bh, bw:] - ii[bh:, :-bw] + ii[:-bh, :-bw]
        for by, bx in np.argwhere(s == 0):
            if by % 16 == 0 and bx % 16 == 0 and by > 16 and bx > 16:
                busy[by - 4:by + bh + 4, bx - 4:bx + bw + 4] = True; return int(bx), int(by)
        raise AssertionError("no free atlas block")
    def flat_maps(x0, y0, w_, h_, ao):
        kn = maps["nm"][1].shape[1] / W; kg = maps["gl"][1].shape[1] / W
        maps["ao"][1][y0 // ka:-(-(y0 + h_) // ka), x0 // ka:-(-(x0 + w_) // ka)] = ao; maps["ao"][2][y0 // ka:-(-(y0 + h_) // ka), x0 // ka:-(-(x0 + w_) // ka)] = True
        sl = (slice(int(y0 * kn), int((y0 + h_) * kn) + 1), slice(int(x0 * kn), int((x0 + w_) * kn) + 1))
        maps["nm"][1][sl] = (128, 128, 255); maps["nm"][2][sl] = True
        sl = (slice(int(y0 * kg), int((y0 + h_) * kg) + 1), slice(int(x0 * kg), int((x0 + w_) * kg) + 1))
        maps["gl"][1][sl] = 0; maps["gl"][2][sl] = True
    rx0, ry0, rx1, ry1 = int(rect[0] * W), int(rect[1] * H), int(rect[2] * W), int(rect[3] * H)
    in_rect = binary_dilation(used, iterations=4); taken = []
    def calm_block():      # a flat texel of its own INSIDE the calm rect: what uses it takes no edge light (HeroModels.CalmEdgeOf)
        for y0 in range(ry0 + 8, ry1 - 24, 4):
            for x0 in range(rx0 + 8, rx1 - 24, 4):
                if not in_rect[y0 - 2:y0 + 18, x0 - 2:x0 + 18].any() and not in_rect[H - y0 - 18:H - y0 + 2, x0 - 2:x0 + 18].any():
                    in_rect[y0 - 4:y0 + 20, x0 - 4:x0 + 20] = True; in_rect[H - y0 - 20:H - y0 + 4, x0 - 4:x0 + 20] = True; return x0, y0
        raise AssertionError("no room in the calm rect")
    def swatch(rgb, ao, calm=True):
        x0, y0 = calm_block() if calm else free_block(16, 16); A2[y0:y0 + 16, x0:x0 + 16] = rgb; ach[y0:y0 + 16, x0:x0 + 16] = True; flat_maps(x0, y0, 16, 16, ao)
        return np.array([(x0 + 8) / W, (y0 + 8) / H])

    # the caps' two flat texels: leather and gold
    cf = np.nonzero(np.isin(lab, caps))[0]; cuv = np.unique(np.round(UV[F[cf]].reshape(-1, 2) * [W, H]).astype(int), axis=0)
    cols = np.array([AL[y, x] for x, y in cuv]); assert len(cuv) == 2, cuv
    gi = int(np.argmax(cols[:, 0] + cols[:, 1])); gold_uv = cuv[gi] / [W, H]; gold = cols[gi]; leather_old_uv = cuv[1 - gi] / [W, H]; leather = cols[1 - gi]
    tun_f = np.nonzero(lab == tunic)[0]
    ty, tx, _, _ = texels(V, UV, F, tun_f[~point[tun_f]], W, H); tun_ao = int(np.median(AO[ty // ka, tx // ka]))
    uv_teal = swatch(TEAL, tun_ao); uv_teal_in = swatch(TEAL * 0.72, max(tun_ao - 40, 0)); uv_cap = swatch(leather * CAP_DARK, tun_ao)
    gold_chart = gold; gold_uv = swatch(gold, tun_ao)                         # the collar's and caps' gold, calm too

    newV, newN, newUV, newJ, newW, newF = [], [], [], [], [], []
    base = [len(V)]
    def add(P, Nn, uv, jj, ww, faces):
        o = base[0]; newV.append(P); newN.append(Nn); newUV.append(np.broadcast_to(uv, (len(P), 2)).copy()); newJ.append(jj); newW.append(ww)
        newF.append(np.asarray(faces, int).reshape(-1, 3) + o); base[0] += len(P)
    D = np.zeros((nv0, nj))
    for k in range(4): np.add.at(D, (np.arange(nv0), J[:, k]), Wt[:, k])
    D /= D.sum(1, keepdims=True)
    def top4(d):
        d = np.asarray(d, float); i4 = np.argsort(-d, axis=1)[:, :4]; w4 = np.take_along_axis(d, i4, 1); w4 /= w4.sum(1, keepdims=True)
        return i4.astype(J.dtype), w4

    # ================= the collar =================
    tv = np.unique(F[tun_f]); tr_, ta_ = pol(V[tv]); ring_v = tv[(tr_ < 0.115) & (V[tv, 1] > 1.47)]
    tp = samples(tun_f[(fc[tun_f, 1] > 1.44)]); tpr, tpa = pol(tp)
    skin = samples(np.nonzero(np.isin(lab, [head, neck]))[0]); skr, ska = pol(skin)
    hp = samples(np.nonzero(np.isin(lab, hair_parts))[0], 3); hpr, hpa = pol(hp)
    th = np.linspace(OPEN, 2 * np.pi - OPEN, NSEG + 1); a_front = np.minimum(th, 2 * np.pi - th)       # 0 = front
    rb = np.zeros(len(th)); yb = np.zeros(len(th))
    for i, t in enumerate(th):
        m = (adiff(tpa, t) < 0.16) & (tpr < 0.105); ytop = tp[m, 1].max(); mm = m & (tp[:, 1] > ytop - 0.006)
        rb[i] = tpr[mm].max() + 0.004; yb[i] = ytop - 0.013
    sm = lambda a: np.convolve(np.r_[a[0], a[0], a, a[-1], a[-1]], [0.1, 0.2, 0.4, 0.2, 0.1], "valid")
    rb, yb = sm(rb), sm(yb)
    yt = TOP_FRONT + (TOP_SIDE - TOP_FRONT) * ss(np.radians(35), np.radians(85), a_front)
    def clear(t, y0, y1, r):
        """push r outside the neck and jaw, keep it inside the hair"""
        m = (adiff(ska, t) < 0.2) & (skin[:, 1] > y0 - 0.004) & (skin[:, 1] < y1 + 0.006)
        if m.any(): r = max(r, skr[m].max() + 0.011)
        m = (adiff(hpa, t) < 0.2) & (hp[:, 1] > y0 - 0.01) & (hp[:, 1] < y1 + 0.01) & (hpr > 0.07)
        if m.any(): r = min(r, max(hpr[m].min() - 0.006, rb[np.argmin(np.abs(th - t))] - 0.004))
        return r
    flare = 0.007 + 0.006 * ss(np.radians(40), np.radians(90), a_front) * (1 - 0.5 * ss(np.radians(120), np.radians(170), a_front))
    rt = np.array([clear(t, (yb[i] + yt[i]) / 2, yt[i], rb[i] + flare[i]) for i, t in enumerate(th)])
    rm_ = np.array([clear(t, yb[i], (yb[i] + yt[i]) / 2, rb[i] + 0.45 * flare[i]) for i, t in enumerate(th)])
    rt, rm_ = sm(rt), sm(rm_)
    P3 = lambda r, y: np.c_[AX[0] + r * np.sin(th), y, AX[1] + r * np.cos(th)]
    rad = np.c_[np.sin(th), np.zeros(len(th)), np.cos(th)]; up = np.tile([0.0, 1.0, 0.0], (len(th), 1))
    ym = (yb + yt) / 2; yg = yt - GOLD_H; rg = rm_ + (rt - rm_) * (yg - ym) / np.maximum(yt - ym, 1e-6)
    rings = dict(B=P3(rb, yb), M=P3(rm_, ym), G=P3(rg, yg), T=P3(rt, yt), Ti=P3(rt - WALL, yt), Mi=P3(rm_ - WALL, ym), Bi=P3(rb - WALL, yb))
    lean = dict(B=0.0, M=0.5, G=0.9, T=1.0, Ti=1.0, Mi=0.5, Bi=0.0)
    rtree = cKDTree(V[ring_v]); k_neck = jn.index("neck_01")
    def ring_w(P, t):
        d = D[ring_v[rtree.query(P)[1]]].copy() * (1 - NECK_LEAN * t); d[:, k_neck] += NECK_LEAN * t; return top4(d)
    def strip(a, b_, na, nb, uv):
        Pa, Pb = rings[a], rings[b_]; n_ = len(th); P = np.vstack([Pa, Pb]); Nn = unit(np.vstack([na, nb]))
        ja, wa = ring_w(Pa, lean[a]); jb, wb = ring_w(Pb, lean[b_])
        fs = []
        for i in range(n_ - 1): fs += [[i, i + 1, n_ + i], [i + 1, n_ + i + 1, n_ + i]]
        fs = np.array(fs); q = P[fs]; nrm = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); want = Nn[fs].mean(1)
        flip = (nrm * want).sum(1) < 0; fs[flip] = fs[flip][:, ::-1]
        add(P, Nn, uv, np.vstack([ja, jb]), np.vstack([wa, wb]), fs)
    strip("B", "M", rad, rad, uv_teal); strip("M", "G", rad, rad, uv_teal); strip("G", "T", rad, rad, gold_uv)
    strip("T", "Ti", up, up, gold_uv); strip("Ti", "Mi", -rad, -rad, uv_teal_in); strip("Mi", "Bi", -rad, -rad, uv_teal_in); strip("Bi", "B", -up, -up, uv_teal_in)
    for e, sgn in ((0, -1.0), (len(th) - 1, 1.0)):             # the two front ends, gold like the edge
        order = ["B", "M", "G", "T", "Ti", "Mi", "Bi"]; P = np.array([rings[k][e] for k in order]); tang = np.array([np.cos(th[e]), 0.0, -np.sin(th[e])]) * sgn
        js, ws = zip(*[ring_w(rings[k][e:e + 1], lean[k]) for k in order])
        fs = np.array([[0, 1, 6], [1, 5, 6], [1, 2, 5], [2, 4, 5], [2, 3, 4]]); q = P[fs]; nrm = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        flip = (nrm @ tang) < 0; fs[flip] = fs[flip][:, ::-1]
        add(P, np.tile(tang, (7, 1)), gold_uv, np.vstack(js), np.vstack(ws), fs)
    n_collar = sum(len(f) for f in newF); collar_v = (nv0, base[0])

    # ---- the old neck ring is the shirt's teal neckband ----
    ringf = tun_f[(fc[tun_f, 1] > 1.488) & (pol(fc[tun_f])[0] < 0.105)]
    old = np.unique(F[ringf]); new = np.arange(base[0], base[0] + len(old)); mp = np.full(len(V) + 100000, -1); mp[old] = new
    newV.append(V[old]); newN.append(N[old]); newUV.append(np.tile(uv_teal_in, (len(old), 1))); newJ.append(J[old]); newW.append(Wt[old]); base[0] += len(old)
    F[ringf] = mp[F[ringf]]

    # ================= the chest chart and its V =================
    cx = 0.135; cy0, cy1 = 1.20, float(V0[np.unique(F0[tun_f])][:, 1].max()) + 0.002
    chest = tun_f[(fn[tun_f, 2] > 0.12) & (fc[tun_f, 1] > cy0) & (np.abs(fc[tun_f, 0]) < cx) & (fc[tun_f, 2] > 0.0) & ~np.isin(tun_f, ringf)]
    chest = chest[(np.abs(V0[F0[chest]][:, :, 0]).max(1) < cx) & (V0[F0[chest]][:, :, 1].min(1) > cy0)]
    oy, ox, op, _ = texels(V0, UV0, F0, chest[~point[chest]], W, H); ocol = AL[oy, ox]; otree = cKDTree(op)
    bw, bh = int(2 * cx * CHEST_SC) + 8, int((cy1 - cy0) * CHEST_SC) + 8; bw += -bw % 16; bh += -bh % 16
    bx, by = free_block(bw, bh)
    old = np.unique(F[chest]); new = np.arange(base[0], base[0] + len(old)); mp[:] = -1; mp[old] = new
    cuvs = np.c_[(bx + 4 + (V[old, 0] + cx) * CHEST_SC) / W, (by + 4 + (cy1 - V[old, 1]) * CHEST_SC) / H]
    newV.append(V[old]); newN.append(N[old]); newUV.append(cuvs); newJ.append(J[old]); newW.append(Wt[old]); base[0] += len(old)
    F[chest] = mp[F[chest]]
    Vc = np.vstack([V] + newV); UVc = np.vstack([UV] + newUV)
    cyy, cxx, cp, _ = texels(Vc, UVc, F, chest, W, H)
    d, i = otree.query(cp, k=4); w = 1.0 / np.maximum(d, 1e-4) ** 2; bake = (w[..., None] * ocol[i]).sum(1) / w.sum(1)[:, None]
    blk = np.zeros((H, W), bool); blk[by:by + bh, bx:bx + bw] = True
    tex = np.zeros((H, W, 3)); kn = np.zeros((H, W), bool); tex[cyy, cxx] = bake; kn[cyy, cxx] = True
    gi_ = distance_transform_edt(~kn, return_distances=False, return_indices=True); tex = tex[gi_[0], gi_[1]]
    gy, gx = np.mgrid[by:by + bh, bx:bx + bw]; qx = (gx + 0.5 - bx - 4) / CHEST_SC - cx; qy = cy1 - (gy + 0.5 - by - 4) / CHEST_SC
    half = V_HALF * np.clip((qy - V_APEX) / (V_TOP - V_APEX), 0, 1.15); e = 0.6 / CHEST_SC
    inside = ss(-e, e, half - np.abs(qx)) * ss(-e, e, qy - V_APEX)
    teal_m = ss(-e, e, half - V_GOLD - np.abs(qx)) * ss(-e, e, qy - V_APEX - V_GOLD * 1.6)
    sub = tex[by:by + bh, bx:bx + bw]
    shade = (0.86 + 0.14 * np.clip(1 - np.abs(qx) / np.maximum(half, 1e-3), 0, 1))[..., None]            # a little darker under the panels' edges
    seam = (np.abs(qx) < 0.7 / CHEST_SC)[..., None] * 0.25
    tealc = TEAL * shade * (1 - seam)
    for yb_ in np.arange(V_APEX + 0.035, V_TOP - 0.02, 0.032):                                            # small gold studs down the front
        stud = ss(0.0045, 0.0030, np.hypot(qx, qy - yb_))[..., None]; tealc = tealc * (1 - stud) + gold * 1.05 * stud
    sub = sub * (1 - inside[..., None]) + gold * inside[..., None]
    sub = sub * (1 - teal_m[..., None]) + tealc * teal_m[..., None]
    A2[by:by + bh, bx:bx + bw] = sub; ach[by:by + bh, bx:bx + bw] = True; flat_maps(bx, by, bw, bh, tun_ao)

    # ================= shoulder caps: darker leather, gold all round the rim, a second plate =================
    n_cap_new = 0
    for c in caps:
        f = np.nonzero(lab == c)[0]; vs = np.unique(F[f]); w_ = wid[vs]; u, cnt = np.unique(wid[F[f]], return_counts=True)
        pole_w = u[np.argmax(cnt)]; pole = V[vs[w_ == pole_w][0]]; ctr = V[vs].mean(0)
        dist = np.linalg.norm(V[F[f]] - pole, axis=2)                      # per face corner
        rim = dist.min(1) > 0.10                                           # the lowest band of the cap
        isleather = np.linalg.norm(UV[F[f]] - leather_old_uv, axis=2).max(1) < 1e-4
        # every vertex gets its own copy per colour, so the swatches can differ
        for sel, uv in ((f[rim], gold_uv), (f[~rim & isleather], uv_cap), (f[~rim & ~isleather], gold_uv)):
            if not len(sel): continue
            old = np.unique(F[sel]); new = np.arange(base[0], base[0] + len(old)); mp[:] = -1; mp[old] = new
            newV.append(V[old]); newN.append(N[old]); newUV.append(np.tile(uv, (len(old), 1))); newJ.append(J[old]); newW.append(Wt[old]); base[0] += len(old)
            F[sel] = mp[F[sel]]
        # the second plate: the cap's crown, lifted, with a gold lip turned down round it
        pf = f[dist.max(1) < PLATE_R]
        pw = np.unique(wid[F0[pf]]); rep = {w__: vs[w_ == w__][0] for w__ in pw}
        nrm_w = {w__: unit(fnr[f][(wid[F0[f]] == w__).any(1)].sum(0)[None])[0] for w__ in pw}
        outw = unit(ctr[None] * 0 + (pole - ctr)[None])[0]
        P = np.array([V[rep[w__]] + (0.6 * nrm_w[w__] + 0.4 * outw) * PLATE_UP for w__ in pw]); ix = {w__: k for k, w__ in enumerate(pw)}
        fs = np.array([[ix[x] for x in wid[t]] for t in F0[pf]])
        jj, ww = J[[rep[w__] for w__ in pw]], Wt[[rep[w__] for w__ in pw]]
        add(P, np.array([nrm_w[w__] for w__ in pw]), uv_cap, jj, ww, fs); n_cap_new += len(fs)
        e_ = np.sort(np.r_[fs[:, [0, 1]], fs[:, [1, 2]], fs[:, [2, 0]]], axis=1); ue, ec = np.unique(e_, axis=0, return_counts=True); bd = ue[ec == 1]
        lipP, lipN, lipF = [], [], []
        for a_, b_2 in bd:
            down = [P[k] - (0.6 * np.array(nrm_w[pw[k]]) + 0.4 * outw) * (PLATE_UP + 0.001) + unit((P[k] - pole)[None])[0] * PLATE_LIP * 0.5 for k in (a_, b_2)]
            o = len(lipP); lipP += [P[a_], P[b_2], down[0], down[1]]; nn = unit(((P[a_] + P[b_2]) / 2 - pole)[None])[0]; lipN += [nn] * 4
            q = [[o, o + 1, o + 2], [o + 1, o + 3, o + 2]]
            for t in q:
                tri = np.array([lipP[k] for k in t]); nr = np.cross(tri[1] - tri[0], tri[2] - tri[0])
                lipF.append(t if nr @ nn > 0 else t[::-1])
        lj = np.vstack([jj[[a_, b_2, a_, b_2]] for a_, b_2 in bd]); lw = np.vstack([ww[[a_, b_2, a_, b_2]] for a_, b_2 in bd])
        add(np.array(lipP), np.array(lipN), gold_uv, lj, lw, lipF); n_cap_new += len(lipF)

    # ================= crown: close the slit =================
    n_fill = 0
    for c in hair_parts:
        f = np.nonzero(lab == c)[0]
        if comp[c][1][1] < 1.78: continue
        wf_ = wid[F0[f]]; e_ = np.sort(np.r_[wf_[:, [0, 1]], wf_[:, [1, 2]], wf_[:, [2, 0]]], axis=1); ue, ec = np.unique(e_, axis=0, return_counts=True); bd = ue[ec == 1]
        adj = {}
        for a_, b_2 in bd: adj.setdefault(a_, []).append(b_2); adj.setdefault(b_2, []).append(a_)
        seen = set()
        for s in list(adj):
            if s in seen: continue
            loop = [s]; seen.add(s); cur = s
            while True:
                nx = [x for x in adj[cur] if x not in seen]
                if not nx: break
                cur = nx[0]; seen.add(cur); loop.append(cur)
            if not 3 <= len(loop) <= 10: continue
            vs = np.unique(F0[f]); rep = [vs[wid[vs] == w__][0] for w__ in loop]; P = V[rep]; cen = P.mean(0)
            nrm = unit(np.cross(P[1] - P[0], P[2] - P[0])[None])[0]
            for sgn in (1.0, -1.0):                              # both sides: whichever way the wall is seen, it is hair
                fs = [[0, k, k + 1] if sgn > 0 else [0, k + 1, k] for k in range(1, len(loop) - 1)]
                add(P, N[rep], UV[rep], J[rep], Wt[rep], fs)                 # the neighbours' own normals: the wall shades as the hair beside it
                newUV[-1] = UV[rep].copy(); n_fill += len(fs)

    # ================= behind the left ear: the two loose outer layers go =================
    loose = [c for c in hair_parts if comp[c][0][0] > -0.02 and comp[c][1][2] < 0.0 and comp[c][2] < 400]
    assert len(loose) == 2, [(c, comp[c]) for c in loose]
    keepf = ~np.isin(lab, loose); n_loose = int((~keepf).sum())

    V = np.vstack([V] + newV); N = unit(np.vstack([N] + newN)); UV = np.vstack([UV] + newUV); J = np.vstack([J] + [np.asarray(x, J.dtype) for x in newJ]); Wt = np.vstack([Wt] + newW)
    F = np.vstack([F[keepf]] + newF)
    keep = np.zeros(len(V), bool); keep[F.ravel()] = True; keep[:nv0] |= wingv
    idx = np.cumsum(keep) - 1; V, N, UV, J, Wt = V[keep], N[keep], UV[keep], J[keep], Wt[keep]; F = idx[F]

    # ---- save the maps ----
    AL0 = AL.astype(int); assert not (mcu(ach) & wing_tex).any(), "a wing texel would change"
    save_like(maps["alb"][0], A2, ach, alb_p)
    for key in ("ao", "nm"):
        im, arr, chg, p = maps[key]; im.paste(Image.fromarray(arr).convert(im.mode), (0, 0), Image.fromarray((chg * 255).astype(np.uint8)))
        im.save(p, quality="keep", subsampling="keep", optimize=True)
    im, arr, chg, p = maps["gl"]; Image.fromarray(arr, im.mode).save(p, optimize=True)
    x1_ = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1_ - AL0).max(-1)

    # ---- checks: the calm rect holds what it held less the removed hair; the wings are as they were ----
    ins = (UV[:, 0] >= rect[0]) & (UV[:, 0] <= rect[2]) & (((UV[:, 1] >= rect[1]) & (UV[:, 1] <= rect[3])) | ((1 - UV[:, 1] >= rect[1]) & (1 - UV[:, 1] <= rect[3])))
    fin = ins[F]; assert not ((fin.sum(1) > 0) & (fin.sum(1) < 3)).any()
    wv = np.nonzero(wingv)[0]; nw = idx[wv]
    assert np.array_equal(V[nw], V0[wv]) and np.array_equal(UV[nw], UV0[wv]) and np.array_equal(J[nw], h.J[wv])
    kf0 = np.nonzero(keepf)[0]; assert np.array_equal(V[F[:len(kf0)]][wf0[kf0]], V0[F0[kf0]][wf0[kf0]])
    print(f"[cardfit] collar {n_collar} triangles (top {TOP_FRONT}-{TOP_SIDE}, radius {rb.min()*100:.1f}-{rt.max()*100:.1f} cm); neckband {len(ringf)} triangles to teal; "
          f"chest chart {len(chest)} triangles, {bw}x{bh} at ({bx}, {by}); caps +{n_cap_new} triangles; crown fill {n_fill}; loose hair layers -{n_loose}")
    print(f"[cardfit] triangles {nf0} -> {len(F)}; vertices {nv0} -> {len(V)}; albedo texels written {int(ach.sum())}; largest change on a wing texel {int(df[wing_tex].max())}; calm rect vertices {int(ins.sum())}")
    if os.environ.get("CARDFIT_DEBUG"): np.save(os.environ["CARDFIT_DEBUG"], idx[np.arange(collar_v[0], collar_v[1])])
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_cardfit"] = 1
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
