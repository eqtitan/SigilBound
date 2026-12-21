"""Ysabeau, body pass after real build 50573054358 (L367): patches the GLB and its maps IN PLACE.
  python ysabeau_bodyfit.py HERO.glb HERO_albedo.jpg HERO_ao.jpg [HERO_normal.jpg]

Wing vertices and wing texels are never touched: every part is picked by its bounding box, the new parts' texels go in
a free block of the atlas (checked against every chart of the given GLB), and the script refuses a GLB it has already
patched (a mark in the glTF's asset.extras).

Paint (a function of the rest position, as ysabeau_closeup.py):
  - torso: bodice and waist brown leather (the waist darker through AO), peplum teal with a thin antique-gold hem, belt and
    chest strap dark leather (darker than the bodice), the V at her collar one clean wedge; the painted buckle plates are gone (they are geometry now).
  - bracers: brown leather with gold end bands.
  - trousers: near-black paint (linear 0.006) gets up to 3.2x the element rim in battle, which is what lit her thigh
    pale mint when it points at the camera in death; now their own dark green just above the dark band, with the AO
    lowered so they read as dark as before.
  - skin on the neck, jaw and cheeks (below the eyes, outside lips and nose): one smooth tone; chart-to-chart steps
    read as patches. Round lips and nose a 0.8 cm mean takes out single saturated texels; the neck is one flat tone.
Geometry:
  - hair: 124 faces carried normals pointing INTO the lock (rim-lit grey-green shards, dark ticks): normals rebuilt from
    the faces; lock ends that face outward and undersides high on the crown move from the underside's texels to the lit
    ones; the undersides behind her head lean their normals to the front, where they are seen from.
  - head and neck: the stored normals were up to 60-70 degrees off the surface (jagged shading on neck and jaw); rebuilt
    smooth. The neck filler under the tunic's back is skinned like the tunic, pulled in 1.4 cm and uses leather texels, so
    nothing pale can show below the nape.
  - two bevelled bronze frame buckles with a pin (chest strap, belt), rigid with the cloth under them.
  - a low-poly leather shoulder cap with a gold rim on each shoulder (clavicle + upper arm); YS_CAPS=0 leaves them out."""
import sys, os, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import binary_dilation, distance_transform_edt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like
from ysabeau_look import used_mask
from ysabeau_hair import RECT_LIT, RECT_DARK

TEAL = np.array([36.0, 79.0, 71.0])         # the sleeves' teal (linear 0.063)
# The shader takes paint of hue <= 36 deg, saturation 0.18-0.75 and value over 0.38 for SKIN and adds a warm scatter: leather
# at (128, 88, 56) came out orange and blotchy. So brown leather keeps its largest channel at or under 94 (value 0.37), and the
# lighter leathers and the metals sit at hue 43-45 deg (past the skin guess; gold only where the gold guess is wanted).
LEATHER = np.array([94.0, 62.0, 40.0])      # bodice, waist, bracers, shoulder caps: linear 0.060
WAIST_AO = 150.0                             # the waist is the same leather, darker through the AO map
STRAPC = np.array([64.0, 42.0, 28.0]); STRAP_AO = 120.0   # belt and strap: darker leather than the bodice, and darker AO under them
GOLD = np.array([146.0, 118.0, 62.0])       # antique gold, toward the sword guard's darker tones
PANTS = np.array([52.0, 70.0, 52.0]); PANTS_AO = 30.0     # her leggings' own dark green, as dark on screen as before
SW_BRONZE = np.array([150.0, 122.0, 62.0]); SW_BRONZE_LO = np.array([104.0, 84.0, 42.0]); SW_LEATHER = LEATHER
STRAP_TOP = (-0.105, 1.470); STRAP_HIP_X = 0.070; STRAP_HW = 0.020; BUCKLE_Y = 1.400
HEM = 0.022                                  # gold hem: 4 texels
CAPS = os.environ.get("YS_CAPS", "1") == "1"
YW = np.array([0.2126, 0.7152, 0.0722])
lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def ss(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def texels(V, UV, F, faces, w, h):
    yy, xx, pp, ff, _ = raster_pts(V, UV, F, faces, w, h, 0.0)
    _, first = np.unique(yy * w + xx, return_index=True)
    return yy[first], xx[first], pp[first], ff[first]


def unit(a):
    a = np.asarray(a, float); return a / (np.linalg.norm(a, axis=-1, keepdims=True) + 1e-12)


def main():
    glb, alb_p, ao_p = sys.argv[1:4]
    nm_p = sys.argv[4] if len(sys.argv) > 4 else alb_p.replace("_albedo", "_normal")
    j, b = G.load(glb); h = G.Hero(glb)
    assert not j.get("asset", {}).get("extras", {}).get("ysabeau_bodyfit"), "this GLB already has the body pass"
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F.copy()
    J = h.J.copy(); Wt = h.W.astype(float).copy(); jn = list(h.jnames); nv0, nf0 = len(V), len(F)
    lab = G.components(F, G.weld(V))
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    pick = lambda test: [c for c, (lo, hi, n) in comp.items() if test(lo, hi, n)]
    tor = pick(lambda lo, hi, n: n > 1000 and 1.50 < hi[1] < 1.53 and lo[1] < 1.0 and hi[0] < 0.3)
    head = pick(lambda lo, hi, n: n > 800 and lo[1] < 1.50 and hi[1] > 1.75 and hi[2] > 0.10 and lo[0] < -0.08 and 0.08 < hi[0] < 0.12)
    arms = pick(lambda lo, hi, n: n > 1500 and max(abs(lo[0]), abs(hi[0])) > 0.8 and hi[1] < 1.5 and lo[1] > 1.3)
    neck = pick(lambda lo, hi, n: 300 < n < 600 and lo[1] > 1.44 and hi[1] < 1.56 and hi[0] - lo[0] < 0.2 and hi[2] < 0.03)
    pants = pick(lambda lo, hi, n: n > 800 and lo[1] < 0.5 and 1.0 < hi[1] < 1.1 and hi[0] - lo[0] < 0.5)
    brc = pick(lambda lo, hi, n: min(abs(lo[0]), abs(hi[0])) > 0.40 and max(abs(lo[0]), abs(hi[0])) < 0.695 and lo[1] > 1.33 and hi[1] < 1.49 and lo[0] * hi[0] > 0)
    wings = pick(lambda lo, hi, n: hi[0] - lo[0] > 0.3 and hi[1] - lo[1] > 0.5 and hi[2] < 0)
    assert len(tor) == 1 and len(head) == 1 and len(arms) == 2 and len(neck) == 1 and len(pants) == 1 and len(brc) >= 4, (tor, head, arms, neck, pants, brc)
    tor, head, neck, pants = tor[0], head[0], neck[0], pants[0]
    uvc = UV[F].mean(1) * 1024
    inr = lambda r: (uvc[:, 0] >= r[0]) & (uvc[:, 0] < r[0] + r[2]) & (uvc[:, 1] >= r[1]) & (uvc[:, 1] < r[1] + r[3])
    f_lit, f_dark = inr(RECT_LIT), inr(RECT_DARK)
    hair = np.isin(lab, np.unique(lab[f_lit | f_dark]))
    fnr = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn = unit(fnr); fc = V[F].mean(1)

    im = Image.open(alb_p); im.load(); AL = np.asarray(im.convert("RGB")).astype(float); H, W = AL.shape[:2]
    ia = Image.open(ao_p); ia.load(); AO = np.asarray(ia.convert("L")).astype(float); ah, aw = AO.shape; ka = W // aw
    A2 = AL.copy(); O2 = AO.copy(); ch = np.zeros((H, W), bool); cha = np.zeros((ah, aw), bool)
    uy, ux, _, _ = texels(V, UV, F, np.arange(len(F)), W, H)
    total = np.zeros((ah, aw)); np.add.at(total, (uy // ka, ux // ka), 1)
    def put(yy, xx, col, m=None):
        if m is not None: yy, xx, col = yy[m], xx[m], (col[m] if np.ndim(col) == 2 else col)
        A2[yy, xx] = col; ch[yy, xx] = True
    def put_ao(yy, xx, val, share=0.6):
        own_ = np.zeros((ah, aw)); np.add.at(own_, (yy // ka, xx // ka), 1)
        ay, ax = np.nonzero((own_ > 0) & (own_ >= share * total)); O2[ay, ax] = val; cha[ay, ax] = True

    # ---- torso ----
    tf = np.nonzero(lab == tor)[0]; ty, tx, tp, tfid = texels(V, UV, F, tf, W, H); tc = AL[ty, tx]
    tv = np.unique(F[tf]); ry = V[tv, 1]; ra = np.degrees(np.arctan2(V[tv, 0], V[tv, 2] + 0.03))
    ang = np.degrees(np.arctan2(tp[:, 0], tp[:, 2] + 0.03))
    y_lo = float(np.median(ry[(ry > 1.095) & (ry < 1.118)])); y_hi = float(np.median(ry[(ry > 1.255) & (ry < 1.275)]))
    cen = np.arange(-180, 180, 30) + 15.0
    def ring(lo, hi, dflt, fnc=np.median):
        val = []
        for c0 in cen:
            m = (ry > lo) & (ry < hi) & (np.abs((ra - c0 + 180) % 360 - 180) < 25); val.append(fnc(ry[m]) if m.sum() >= 3 else dflt)
        return np.interp(ang, np.r_[cen[-1] - 360, cen, cen[0] + 360], np.r_[val[-1], val, val[0]])
    r_lo = ring(1.095, 1.118, y_lo); r_hi = ring(1.255, 1.275, y_hi); hem = ring(0.9, 1.06, float(ry.min()), np.min)
    skin = (tc[:, 0] > 140) & (tc[:, 0] > 1.2 * tc[:, 1]) & (tp[:, 1] > 1.40) & (tp[:, 2] > 0.0)      # the V at her collar, front only
    out = np.repeat(LEATHER[None], len(tp), 0)
    pep = ss(r_lo + 0.004, r_lo - 0.004, tp[:, 1])[:, None]; out = out * (1 - pep) + TEAL[None] * pep
    g = ss(hem + HEM + 0.004, hem + HEM - 0.004, tp[:, 1])[:, None]; out = out * (1 - g) + GOLD[None] * g
    a_ = (y_lo - STRAP_TOP[1]) / (STRAP_HIP_X - STRAP_TOP[0]); b_ = STRAP_TOP[1] - a_ * STRAP_TOP[0]
    dist = (a_ * tp[:, 0] - tp[:, 1] + b_) / np.hypot(a_, 1.0)
    front = (np.abs(ang) < 100) & (fn[tfid, 2] > -0.35)
    dom = (front & (tp[:, 1] > r_lo)) | (tp[:, 1] > 1.43)
    strap = (dom * ss(STRAP_HW + 0.003, STRAP_HW - 0.003, np.abs(dist)))[:, None]; out = out * (1 - strap) + STRAPC[None] * strap
    belt = ss(0.024, 0.018, np.abs(tp[:, 1] - (r_lo + 0.016)))[:, None]; out = out * (1 - belt) + STRAPC[None] * belt
    # the V at her collar: one clean wedge in one skin tone (the old paint's edge was torn: texel-by-texel colour test)
    if skin.sum() > 8:
        sx, sy_ = tp[skin, 0], tp[skin, 1]; apex = float(np.percentile(sy_, 3)); top = float(np.percentile(sy_, 97)); half = float(np.percentile(np.abs(sx - np.median(sx)), 95))
        xc = float(np.median(sx)); vtone = np.median(tc[skin], 0)
        wv = ss(-0.003, 0.003, (tp[:, 1] - apex) * half / max(top - apex, 1e-3) - np.abs(tp[:, 0] - xc)) * ss(top + 0.012, top + 0.004, tp[:, 1]) * (tp[:, 2] > 0.0) * (tp[:, 1] > 1.40)
        out = out * (1 - wv[:, None]) + vtone[None] * wv[:, None]
    put(ty, tx, out)
    sb = (strap[:, 0] > 0.5) | (belt[:, 0] > 0.5); put_ao(ty[sb], tx[sb], STRAP_AO, 0.45)
    wm = (tp[:, 1] > r_lo + 0.045) & (tp[:, 1] < r_hi) & (strap[:, 0] < 0.05); put_ao(ty[wm], tx[wm], WAIST_AO)

    # ---- bracers: brown leather, gold end bands on the big pieces ----
    for c in brc:
        by_, bx_, bp, _ = texels(V, UV, F, np.nonzero(lab == c)[0], W, H)
        if not len(by_): continue
        Y = lin(AL[by_, bx_] / 255) @ YW; k = np.clip((np.maximum(Y, 1e-4) / np.median(Y)) ** 0.35, 0.6, 1.0)
        col = LEATHER[None] * k[:, None]
        if comp[c][2] > 300:
            ax_ = np.abs(bp[:, 0]); x0, x1 = min(abs(comp[c][0][0]), abs(comp[c][1][0])), max(abs(comp[c][0][0]), abs(comp[c][1][0]))
            gb = np.maximum(ss(x0 + 0.028, x0 + 0.020, ax_), ss(x1 - 0.028, x1 - 0.020, ax_))[:, None]; col = col * (1 - gb) + GOLD[None] * gb
        put(by_, bx_, np.clip(col, 0, 255))

    # ---- trousers: out of the dark band, AO lowered instead ----
    py_, px_, _, _ = texels(V, UV, F, np.nonzero(lab == pants)[0], W, H)
    Y = lin(AL[py_, px_] / 255) @ YW; k = np.clip((np.maximum(Y, 1e-4) / np.median(Y)) ** 0.2, 0.85, 1.2)
    put(py_, px_, np.clip(PANTS[None] * k[:, None], 0, 255)); put_ao(py_, px_, PANTS_AO)

    # ---- skin under the jaw and on the neck: one smooth tone ----
    hy, hx, hp, _ = texels(V, UV, F, np.nonzero(lab == head)[0], W, H); hc = AL[hy, hx]
    tree = cKDTree(hp); d, idx = tree.query(hp, k=160, distance_upper_bound=0.06); ok = np.isfinite(d); idx = np.where(ok, idx, 0)
    wgt = np.exp(-0.5 * (np.where(ok, d, 1) / 0.022) ** 2) * ok
    sm = (wgt[..., None] * hc[idx]).sum(1) / np.maximum(wgt.sum(1), 1e-9)[:, None]
    # ... and on her cheeks and jaw, below the eyes and outside the lips (the smear past her mouth's corner goes with it)
    lips = ss(0.031, 0.023, np.abs(hp[:, 0])) * ss(1.594, 1.600, hp[:, 1]) * ss(1.630, 1.624, hp[:, 1]) * (hp[:, 2] > 0.05)
    nose = ss(0.022, 0.014, np.abs(hp[:, 0])) * ss(1.622, 1.630, hp[:, 1]) * (hp[:, 2] > 0.07)
    wn = np.maximum(ss(1.600, 1.580, hp[:, 1]), ss(1.660, 1.648, hp[:, 1]) * (1 - np.maximum(lips, nose)))[:, None]
    # round lips and nose the paint holds single saturated texels (orange under the skin scatter): a 0.8 cm mean there
    w2 = np.exp(-0.5 * (np.where(ok, d, 1) / 0.008) ** 2) * ok; sm2 = (w2[..., None] * hc[idx]).sum(1) / np.maximum(w2.sum(1), 1e-9)[:, None]
    lowface = ((hp[:, 1] < 1.660) & (hp[:, 2] > 0.03))[:, None]; base = np.where(lowface, sm2, hc)
    # the neck is one flat tone, the same as the filler's under it (two skins lie on each other there and showed as patches)
    low = hp[:, 1] < 1.56; ntone = np.median(sm[low], 0); wf = ss(1.580, 1.555, hp[:, 1])[:, None]
    res = (base * (1 - wn) + sm * wn) * (1 - wf) + ntone[None] * wf
    put(hy, hx, res, (wn[:, 0] > 0.02) | lowface[:, 0])
    ny, nx, _, _ = texels(V, UV, F, np.nonzero(lab == neck)[0], W, H)
    if len(ny): put(ny, nx, ntone)

    # ---- a free block for the new parts' flat colours: 3 swatches of 16 x 16 ----
    known = used_mask(V, UV, F, np.arange(len(F)), W, H)
    for r in (RECT_LIT, RECT_DARK): known[r[1]:r[1] + r[3], r[0]:r[0] + r[2]] = True
    busy = binary_dilation(known, iterations=8); sw = None
    for y0 in range(8, H - 32, 8):
        for x0 in range(8, W - 64, 8):
            if not busy[y0 - 4:y0 + 20, x0 - 4:x0 + 52].any(): sw = (x0, y0); break
        if sw: break
    assert sw, "no free atlas block"
    sw_uv = []
    for i, col in enumerate((SW_BRONZE, SW_BRONZE_LO, SW_LEATHER)):
        x0 = sw[0] + 16 * i; A2[sw[1]:sw[1] + 16, x0:x0 + 16] = col; ch[sw[1]:sw[1] + 16, x0:x0 + 16] = True
        sw_uv.append(((x0 + 8) / W, (sw[1] + 8) / H))
    O2[sw[1] // ka:(sw[1] + 16) // ka, sw[0] // ka:(sw[0] + 48) // ka] = 235; cha[sw[1] // ka:(sw[1] + 16) // ka, sw[0] // ka:(sw[0] + 48) // ka] = True
    known[sw[1]:sw[1] + 16, sw[0]:sw[0] + 48] = True
    if os.path.exists(nm_p):
        nm = Image.open(nm_p); nm.load(); kx = nm.size[0] / W
        box = (int(sw[0] * kx) - 1, int(sw[1] * kx) - 1, int((sw[0] + 48) * kx) + 2, int((sw[1] + 16) * kx) + 2)
        nm.paste((128, 128, 255), box); nm.save(nm_p, quality="keep", subsampling="keep", optimize=True)

    # ---- gutters, save the maps ----
    gi = distance_transform_edt(~known, return_distances=False, return_indices=True)
    gm = (~known) & binary_dilation(ch, iterations=8); A2[gm] = A2[gi[0][gm], gi[1][gm]]; ch_all = ch | gm
    save_like(im, A2, ch_all, alb_p)
    ia.paste(Image.fromarray(np.clip(O2, 0, 255).astype(np.uint8)).convert(ia.mode), (0, 0), Image.fromarray((cha * 255).astype(np.uint8)))
    ia.save(ao_p, quality="keep", subsampling="keep", optimize=True)
    for nm_, a0, p_, m_ in (("albedo", AL, alb_p, ch_all), ("ao", AO[..., None], ao_p, cha)):
        x1 = np.asarray(Image.open(p_).convert("RGB")).astype(int); df = np.abs(x1 - a0.astype(int)).max(-1)
        print(f"[bodyfit] {nm_}: {int(m_.sum())} texels changed; outside them (and their JPEG blocks) the largest change is {int(df[~binary_dilation(m_, iterations=16)].max())}")

    # ================= geometry =================
    def own(faces):
        """give these faces their own vertices (copies); returns the new vertex ids, shape (n, 3)"""
        nonlocal V, N, UV, J, Wt
        old = F[faces].ravel(); new = np.arange(len(V), len(V) + len(old))
        V = np.vstack([V, V[old]]); N = np.vstack([N, N[old]]); UV = np.vstack([UV, UV[old]]); J = np.vstack([J, J[old]]); Wt = np.vstack([Wt, Wt[old]])
        F[faces] = new.reshape(-1, 3); return F[faces]

    # ---- hair: lock ends that face outward but use the underside's texels -> the lit texels ----
    hc0 = (comp[head][0] + comp[head][1]) / 2; outw = (fn * unit(fc - hc0)).sum(1)
    ends = np.nonzero(hair & f_dark & ((outw > 0.3) | (fc[:, 1] > hc0[1] + 0.07)))[0]   # and the undersides high on her crown: dark ticks from above
    if len(ends):
        nvx = own(ends).ravel(); u = UV[nvx] * [W, H]
        u = (u - [RECT_DARK[0], RECT_DARK[1]]) / [RECT_DARK[2], RECT_DARK[3]] * [RECT_LIT[2], RECT_LIT[3]] + [RECT_LIT[0], RECT_LIT[1]]
        UV[nvx] = u / [W, H]
    high_in = np.nonzero(hair & (fc[:, 1] > hc0[1] + 0.07) & (outw < 0))[0]             # lock roots' inward faces on her crown
    # ---- hair normals from the faces; a corner whose faces disagree gets its own vertex ----
    hf = np.nonzero(hair)[0]; n_bad0 = int(((fn[hf] * unit(N[F[hf]].sum(1))).sum(1) < 0).sum())
    hv = np.unique(F[hf]); acc = np.zeros((len(V), 3)); np.add.at(acc, F[hf].ravel(), np.repeat(fnr[hf], 3, axis=0)); N[hv] = unit(acc[hv])
    badf = hf[((fn[hf][:, None, :] * N[F[hf]]).sum(2) < 0.3).any(1)]
    if len(badf): nvx = own(badf); N[nvx.ravel()] = np.repeat(fn[badf], 3, axis=0)
    # the locks' undersides behind her head show from the front past her neck, at a grazing angle: the rim lit them as pale
    # shards on the dark paint. Their normals lean to the front, where they are seen from.
    if len(high_in): hvx = own(high_in).ravel(); N[hvx] = unit(V[hvx] - hc0)           # shade with the crown round them: no dark mark
    inner = np.nonzero(hair & (outw < 0) & (fc[:, 2] < -0.02) & (fn[:, 2] > -0.2) & (fc[:, 1] <= hc0[1] + 0.07))[0]
    if len(inner): ivx = own(inner).ravel(); N[ivx] = unit(0.35 * N[ivx] + np.array([0.0, 0.1, 1.0]))

    # ---- neck and jaw: smooth normals; the neck under the tunic's back follows the tunic ----
    nf = np.nonzero((lab == neck) | (lab == head))[0]; nvs = np.unique(F[nf]); wid = G.weld(V[nvs], 1e-5)
    loc = np.zeros(len(V), int); loc[nvs] = wid
    acc = np.zeros((wid.max() + 1, 3)); np.add.at(acc, loc[F[nf]].ravel(), np.repeat(fnr[nf], 3, axis=0)); smn = unit(acc[wid])
    isneck = np.isin(nvs, np.unique(F[lab == neck]))
    wj = np.ones((len(nvs), 1))
    N[nvs] = unit(N[nvs] * (1 - wj) + smn * wj)
    tt = cKDTree(V[tv])
    under = nvs[isneck & (V[nvs, 1] < 1.482) & (V[nvs, 2] < -0.02)]
    _, ii = tt.query(V[under]); J[under] = J[tv[ii]]; Wt[under] = Wt[tv[ii]]
    r = V[under] - [0.0, 0.0, -0.045]; r[:, 1] = 0
    V[under] -= unit(r) * (0.014 * ss(1.482, 1.465, V[under, 1]))[:, None]
    # ... and what lies wholly under the collar takes the leather's texels: if a pose ever opens the tunic there (a folded
    # face is culled), leather shows through it, not pale skin
    nfa = np.nonzero(lab == neck)[0]; lowf = nfa[V[F[nfa]][:, :, 1].max(1) < 1.468]
    lowv = own(lowf).ravel(); UV[lowv] = sw_uv[2]

    # ---- new parts ----
    newV, newN, newUV, newJ, newW, newF = [], [], [], [], [], []
    nv_base = lambda: len(V) + len(newV)
    def add_poly(p, uv, jw, facing):
        p = np.asarray(p, float); n = unit(np.cross(p[1] - p[0], p[2] - p[0]))
        if n @ facing < 0: p = p[::-1]; n = -n
        b0 = nv_base(); newV.extend(p); newN.extend([n] * len(p)); newUV.extend([uv] * len(p)); newJ.extend([jw[0]] * len(p)); newW.extend([jw[1]] * len(p))
        for k in range(1, len(p) - 1): newF.append([b0, b0 + k, b0 + k + 1])
    tfn = fn[tf]; tfc = fc[tf]

    def surface(x, y):
        """the torso's front surface point and smooth normal at (x, y)"""
        m = (tfn[:, 2] > 0.2) & (tfc[:, 2] > 0.0); d2 = (tfc[m, 0] - x) ** 2 + (tfc[m, 1] - y) ** 2; i = np.argsort(d2)[:6]
        c = tfc[m][i].mean(0); c[0], c[1] = x, y; return c, unit(tfn[m][i].mean(0))

    def buckle(c, n, ex, hx, hy, bw, th):
        """frame with its pin along ex (the strap's run); hx along the strap, hy across it"""
        ex = unit(ex - n * (ex @ n)); ey = np.cross(n, ex)
        vi = tv[tt.query(c)[1]]; jw = (J[vi], Wt[vi])
        P = lambda u, v, d: c + ex * u + ey * v + n * d
        rings = [[P(sx * a, sy * b2, d) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for a, b2, d in
                 ((hx, hy, -0.005), (hx - 0.002, hy - 0.002, th), (hx - bw + 0.002, hy - bw + 0.002, th), (hx - bw, hy - bw, -0.002))]
        for s, uvk in ((0, 1), (1, 0), (2, 1)):
            for q in range(4):
                quad = [rings[s][q], rings[s][(q + 1) % 4], rings[s + 1][(q + 1) % 4], rings[s + 1][q]]
                ctr = np.mean(quad, 0) - c; rad = unit(ctr - n * (ctr @ n))
                add_poly(quad, sw_uv[uvk], jw, n * 0.6 + rad * (1 - s))
        pw, pt = 0.0035, th + 0.003; a, b2 = -(hx - bw / 2), hx - 0.001          # the pin, standing a little proud
        add_poly([P(a, -pw, pt), P(b2, -pw, pt), P(b2, pw, pt), P(a, pw, pt)], sw_uv[0], jw, n)
        add_poly([P(a, -pw, 0), P(b2, -pw, 0), P(b2, -pw, pt), P(a, -pw, pt)], sw_uv[1], jw, -ey + n * 0.2)
        add_poly([P(a, pw, 0), P(b2, pw, 0), P(b2, pw, pt), P(a, pw, pt)], sw_uv[1], jw, ey + n * 0.2)

    c, n = surface((BUCKLE_Y - b_) / a_, BUCKLE_Y); buckle(c, n, np.array([1.0, a_, 0.0]), 0.022, 0.027, 0.008, 0.008)
    c, n = surface(0.0, y_lo + 0.016); buckle(c, n, np.array([1.0, 0.0, 0.0]), 0.024, 0.030, 0.009, 0.009)
    n_buckle = len(newF)

    # ---- shoulder caps: a shell 1.2 cm over whatever lies under each direction from the arm's centre line ----
    if CAPS:
        bvid = np.unique(F[np.isin(lab, [tor] + arms)]); bV = V[bvid]
        for side, sfx in ((-1, "_r"), (1, "_l")):
            ju, jc = jn.index("upperarm" + sfx), jn.index("clavicle" + sfx)
            arm = [a for a in arms if (comp[a][0][0] + comp[a][1][0]) * side > 0][0]
            av = np.unique(F[lab == arm]); near = av[(np.abs(V[av, 0]) > 0.15) & (np.abs(V[av, 0]) < 0.21)]
            cc = V[near].mean(0); cc[0] = side * 0.175
            dirs = [(0.0, 0.0)] + [(th_, 2 * np.pi * k / 8) for th_ in np.radians([42, 86, 98]) for k in range(8)]
            pts = []
            for th_, ph in dirs:
                dvec = np.array([np.sin(th_) * np.cos(ph), np.cos(th_), np.sin(th_) * np.sin(ph)])
                rel = bV - cc; along = rel @ dvec; perp = np.linalg.norm(rel - along[:, None] * dvec, axis=1)
                m = (along > 0) & (perp < 0.025 + 0.25 * along) & (along < 0.14)
                rr = (along[m].max() if m.any() else 0.06) + 0.009
                pts.append(cc + dvec * min(max(rr, 0.05), 0.115))
            pts = np.array(pts)
            def tri(i0, i1, i2, uv):
                p = pts[[i0, i1, i2]]; n_ = unit(np.cross(p[1] - p[0], p[2] - p[0]))
                if n_ @ (p.mean(0) - cc) < 0: p = p[::-1]; n_ = -n_
                b0 = nv_base()
                for q in p:
                    wa = 0.55 * float(ss(-0.03, 0.06, side * (q[0] - cc[0])))    # the neck side with the clavicle, the arm side half with the arm
                    jj = np.zeros(4, J.dtype); ww = np.zeros(4); jj[0], jj[1] = jc, ju; ww[0], ww[1] = 1 - wa, wa
                    newV.append(q); newN.append(unit(0.12 * n_ + 0.88 * unit(q - cc))); newUV.append(uv); newJ.append(jj); newW.append(ww)
                newF.append([b0, b0 + 1, b0 + 2])
            R = lambda r_, k: 1 + 8 * r_ + (k % 8)
            for k in range(8): tri(0, R(0, k), R(0, k + 1), sw_uv[2])
            for r_ in range(2):
                uv = sw_uv[2] if r_ == 0 else sw_uv[0]                          # the lowest band is the gold rim
                for k in range(8): tri(R(r_, k), R(r_, k + 1), R(r_ + 1, k + 1), uv); tri(R(r_, k), R(r_ + 1, k + 1), R(r_ + 1, k), uv)
    V = np.vstack([V, np.array(newV)]); N = np.vstack([N, np.array(newN)]); UV = np.vstack([UV, np.array(newUV)])
    J = np.vstack([J, np.array(newJ).astype(J.dtype)]); Wt = np.vstack([Wt, np.array(newW)]); F = np.vstack([F, np.array(newF, F.dtype)])

    # ---- nothing else moved: the wings and every other part keep their vertices exactly ----
    wingv = np.unique(h.F[np.isin(lab, wings)]); touched = np.zeros(nv0, bool); touched[np.r_[hv[hv < nv0], nvs]] = True
    assert len(wingv) and not touched[wingv].any()
    assert np.array_equal(V[:nv0][~touched], h.V.astype(float)[~touched]) and np.array_equal(UV[:nv0], h.UV.astype(float)) and np.array_equal(J[:nv0][~touched], h.J[~touched])
    keepf = ~hair; keepf[lowf] = False; assert np.array_equal(F[:nf0][keepf], h.F[keepf])
    j.setdefault("asset", {}).setdefault("extras", {})["ysabeau_bodyfit"] = 1
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)
    print(f"[bodyfit] triangles {nf0} -> {len(F)} (buckles {n_buckle}, caps {len(newF) - n_buckle}), vertices {nv0} -> {len(V)}; hair faces with inward normals {n_bad0} -> 0 "
          f"({len(badf)} faces split), lock ends moved to the lit texels {len(ends)}, neck vertices under the tunic re-skinned {len(under)} ({len(lowf)} faces on leather texels), swatches at {sw}")


if __name__ == "__main__":
    main()
