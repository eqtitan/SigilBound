"""Ysabeau body pass 15 (after ysabeau_earcover.py): small close-up leftovers of real build 50820975778, in paint.

  1. boots: the dotted pale edges on the cuffs are atlas neighbours bleeding in at a distance (86 bright texels sat within two
     texels of the boot islands). A 4-texel gutter of boot colour goes round every boot island, only where no triangle draws.
  2. skin that only ever sits under hair (the back of her head and neck, behind her ears; nearer the ear line it shows past the side locks from the front quarter, so that is left) showed pale between the hair
     strands from the rear. It is painted the hair's shadow colour: textured texels behind z = -0.05 (soft from -0.04).
     The flat-skin nape was tried too and dropped: with her head bowed it shows past the side locks from the front quarter.
  3. the spine seam painted in pass 14 read as a short dark mark: it is eased to a tenth.
  6. trousers: saturation x 0.80, so sun and shade stay one dark green.
Texels only. No wing or sail texel changes (asserted).

usage: python ysabeau_leftovers.py HERO.glb albedo"""
import sys, os, colorsys, numpy as np
from PIL import Image
from scipy import ndimage
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import texels, hsv

UNDER = np.array([58.0, 43.0, 31.0])
sm = lambda t: (lambda c: c * c * (3 - 2 * c))(np.clip(t, 0, 1))


def main():
    glb, p_alb = sys.argv[1:3]
    j, b = G.load(glb); h = G.Hero(glb); ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_earcover"), "run ysabeau_earcover.py first"
    assert not ex.get("ysabeau_leftovers"), "this GLB already has this pass"
    V, N, UV, J, Wt, F = h.V, h.N, h.UV, h.J, h.W, h.F; jn = list(h.jnames); Vf = V.astype(float); UVf = UV.astype(float)
    dom = np.array([jn[J[i][np.argmax(Wt[i])]] for i in range(len(V))]); fd = dom[F[:, 0]]
    isb = lambda *p: np.array([x.startswith(p) for x in fd])
    wingv = np.array([d.startswith(("sb_3", "sb_7")) for d in dom]); wingf = wingv[F].any(1)
    lab = G.components(F, G.weld(Vf)); uvp = UVf[F] * 1024; point = (uvp.max(1) - uvp.min(1)).max(1) < 1e-6; cen = Vf[F].mean(1)
    im = Image.open(p_alb); alb = np.asarray(im.convert("RGB")).astype(float); new = alb.copy(); ch = np.zeros(alb.shape[:2], bool)
    used = np.zeros_like(ch); ay, ax, _, _ = texels(Vf, UVf, F, np.nonzero(~point)[0], 1024, 1024); used[ay, ax] = True
    for f in np.nonzero(point)[0]: used[int(uvp[f, 0, 1]) - 8:int(uvp[f, 0, 1]) + 9, int(uvp[f, 0, 0]) - 8:int(uvp[f, 0, 0]) + 9] = True
    uvc = (UVf[F].mean(1) * 1024).astype(int).clip(0, 1023); fh, fs, fv = hsv(alb[uvc[:, 1], uvc[:, 0]])

    # 1 boots
    boot = isb("calf_", "foot_", "ball_") & ~point & (cen[:, 1] < 0.6) & ~((fh > 80) & (fh < 200))
    by, bx, _, _ = texels(Vf, UVf, F, np.nonzero(boot)[0], 1024, 1024); bm = np.zeros_like(ch); bm[by, bx] = True
    dist, (iy, ix) = ndimage.distance_transform_edt(~bm, return_indices=True); ring = (dist > 0) & (dist <= 4.5) & ~used
    n_bright = int((alb[ring].mean(1) > 150).sum()); new[ring] = alb[iy[ring], ix[ring]]; ch |= ring

    # 6 trousers
    tr = isb("thigh_", "calf_", "pelvis") & ~point & (fh > 80) & (fh < 150) & (cen[:, 1] < 1.08)
    ty, tx, _, _ = texels(Vf, UVf, F, np.nonzero(tr)[0], 1024, 1024); c = alb[ty, tx]; hh, ss_, vv = hsv(c); k = (hh > 80) & (hh < 150)
    new[ty[k], tx[k]] = np.array([colorsys.hsv_to_rgb(a / 360, s_ * 0.80, v_) for a, s_, v_ in zip(hh[k], ss_[k], vv[k])]) * 255; ch[ty[k], tx[k]] = True
    tr_rep = (c[k].mean(0).round(0), new[ty[k], tx[k]].mean(0).round(0))

    # 3 spine seam
    tun = [c_ for c_ in np.unique(lab) if (lab == c_).sum() > 1200 and Vf[np.unique(F[lab == c_])][:, 1].min() < 1.05 and Vf[np.unique(F[lab == c_])][:, 1].max() > 1.5 and np.ptp(Vf[np.unique(F[lab == c_])][:, 0]) < 0.5]
    assert len(tun) == 1; fn = np.cross(Vf[F[:, 1]] - Vf[F[:, 0]], Vf[F[:, 2]] - Vf[F[:, 0]]); fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
    sy, sx, sp, sf = texels(Vf, UVf, F, np.nonzero((lab == tun[0]) & ~point & (fn[:, 2] < -0.3))[0], 1024, 1024)
    zone = (sp[:, 1] > 1.29) & (sp[:, 1] < 1.50); c = alb[sy, sx]; lum = c @ np.array([0.30, 0.59, 0.11])
    ref = np.median(lum[zone & (np.abs(sp[:, 0]) > 0.02) & (np.abs(sp[:, 0]) < 0.06)]); seam = zone & (np.abs(sp[:, 0]) < 0.014) & (lum < 0.90 * ref)
    new[sy[seam], sx[seam]] = c[seam] * (0.90 * ref / np.maximum(lum[seam], 1))[:, None]; ch[sy[seam], sx[seam]] = True

    # 2 skin under the hair
    head = [c_ for c_ in np.unique(lab) if (lab == c_).sum() > 1000 and Vf[np.unique(F[lab == c_])][:, 1].min() > 1.4]; assert len(head) == 1
    hy, hx, hp, _ = texels(Vf, UVf, F, np.nonzero((lab == head[0]) & ~point)[0], 1024, 1024); c = alb[hy, hx]; hh, ss_, vv = hsv(c)
    w = sm((-0.04 - hp[:, 2]) / 0.01) * ((vv > 0.55) & (ss_ < 0.5) & (hp[:, 1] > 1.52)); k = w > 0
    new[hy[k], hx[k]] = c[k] + (UNDER - c[k]) * w[k][:, None]; ch[hy[k], hx[k]] = True; n_under = int((w > 0.5).sum())

    wy, wx, _, _ = texels(Vf, UVf, F, np.nonzero(wingf & ~point)[0], 1024, 1024); assert not ch[wy, wx].any(), "a wing texel would change"
    for f in np.nonzero(wingf & point)[0]: assert not ch[int(uvp[f, 0, 1]), int(uvp[f, 0, 0])], "a wing swatch would change"
    save_like(im, new, ch, p_alb)
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_leftovers"] = 1; G.save(glb, j, b)
    print(f"[leftovers] boots: gutter {int(ring.sum())} texels ({n_bright} were bright); trousers {tr_rep[0]} -> {tr_rep[1]}; spine seam texels eased {int(seam.sum())}; "
          f"skin under hair: {n_under} texels painted; no vertex or UV changes")


if __name__ == "__main__":
    main()
