"""Ysabeau body pass 11b (after ysabeau_cardfit.py): two faults the owner's reviewer saw on the pass 11 chest.

  - Thin pale lines on the chest (one level across the upper bust, one upright by the shoulder strap). They are not the
    chest chart's edges: the same lines are there before pass 11 and with the albedo blurred to its third mip. The jerkin
    has 5 mm wide sliver triangles - a ledge that faces straight up across the bust, and the walls of the groove along
    the sculpted shoulder strap - whose normals lean 40-70 degrees away from the leather on either side, so from the
    front they are at a grazing angle and the warm edge light (_SigilEdge) draws them as a white hairline. Here every
    vertex of such a sliver takes the normal of the wide triangles that meet it, so the sliver shades as the leather
    beside it, and a sliver whose corners all have a chest chart vertex is drawn from the chart (seen from the front it
    is a line there, so it takes the very texels of the leather it lies between) instead of its own 4-texel chart,
    whose colour differed a little. No vertex moves and none is added.
  - The chest buckle had no strap. A brown leather strap is painted on the chest chart from her right shoulder down
    across the chest to her left side at the belt, along the buckle's short axis and through its centre, darker than
    the bodice, with a thin gold-brown edge line, over the teal V as on the card.

usage: python ysabeau_chestline.py HERO.glb albedo.jpg"""
import sys, os, numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import unit, ss

CHEST_SC, CX = 420.0, 0.135              # the chest chart of ysabeau_cardfit.py: texels per metre, half width
SLIVER, ASPECT, LEAN = 0.0075, 3.0, 30.0 # a sliver: shortest edge under this, longest over ASPECT times it; fixed when it leans this many degrees
ZONE_Y = (1.36, 1.49)                    # bust ledge up to the shoulder strap
STRAP_W, STRAP_EDGE, STRAP_DARK = 0.046, 0.0034, 0.56


def main():
    glb, alb_p = sys.argv[1:3]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_cardfit"), "run ysabeau_cardfit.py first"
    assert not ex.get("ysabeau_chestline"), "this GLB already has this pass"
    V = h.V.astype(float); N = unit(h.N.astype(float)); N0 = N.copy(); UV = h.UV.astype(float); F = h.F
    im = Image.open(alb_p); AL = np.asarray(im.convert("RGB")).astype(float); H, W = AL.shape[:2]

    # ---- the chest chart, read back from the model ----
    wid = G.weld(V); lab = G.components(F, wid)
    px, py = UV[:, 0] * W, UV[:, 1] * H
    resx = px - (V[:, 0] + CX) * CHEST_SC
    bx = None
    for x0 in range(0, W, 16):                                   # the block's left edge: the chart is x-affine at CHEST_SC
        m = np.abs(resx - x0 - 4) < 0.02
        if m.sum() > 300: bx = x0; chartv = m; break
    assert bx is not None, "chest chart not found"
    off = py[chartv] + V[chartv, 1] * CHEST_SC; by4 = np.median(off); chartv &= np.abs(py + V[:, 1] * CHEST_SC - by4) < 0.02
    chest = chartv[F].all(1); tun = np.bincount(lab[chest]).argmax(); tunf = lab == tun
    cv = np.nonzero(chartv)[0]; x_lo, x_hi = px[cv].min(), px[cv].max(); y_lo, y_hi = py[cv].min(), py[cv].max()
    bw = int(2 * CX * CHEST_SC) + 8; bw += -bw % 16; by = int(np.floor(y_lo / 16) * 16); bh = int(np.ceil((y_hi + 4 - by) / 16) * 16)
    assert int(chest.sum()) > 300 and x_lo >= bx + 3 and x_hi <= bx + bw - 3

    # ---- 1. slivers that lean away from the leather beside them take its normals ----
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); ar = np.linalg.norm(fn, axis=1) / 2; fn = unit(fn)
    E = np.linalg.norm(V[F] - V[F][:, [1, 2, 0]], axis=2); fc = V[F].mean(1)
    sliv = tunf & (E.min(1) < SLIVER) & (E.max(1) > ASPECT * E.min(1))
    wide = tunf & ~sliv
    WF = wid[F]; nw = int(wid.max()) + 1
    acc = np.zeros((nw, 3))
    for k in range(3): np.add.at(acc, WF[wide, k], fn[wide] * ar[wide][:, None])
    zone = sliv & (fc[:, 1] > ZONE_Y[0]) & (fc[:, 1] < ZONE_Y[1]) & (fc[:, 2] > 0.0) & (np.abs(fc[:, 0]) < CX) & ((fc[:, 1] < 1.465) | (np.abs(fc[:, 0]) > 0.06))
    ref = unit(acc[WF].sum(1)); lean = np.degrees(np.arccos(np.clip((fn * ref).sum(1), -1, 1)))
    has = np.linalg.norm(acc[WF], axis=2).min(1) > 0
    target = zone & has & (lean > LEAN)
    acc2 = np.zeros((nw, 3)); rest = tunf & ~target
    for k in range(3): np.add.at(acc2, WF[rest, k], fn[rest] * ar[rest][:, None])
    tw = np.unique(WF[target]); tw = tw[np.linalg.norm(acc2[tw], axis=1) > 0]
    tunv = np.zeros(len(V), bool); tunv[F[tunf].ravel()] = True
    setv = tunv & np.isin(wid, tw)
    N[setv] = unit(acc2[wid[setv]])
    turned = np.degrees(np.arccos(np.clip((N[setv] * N0[setv]).sum(1), -1, 1)))
    cvert = -np.ones(nw, int); cvert[wid[cv]] = cv                # a chest chart vertex at each welded position, if any
    F = F.copy(); move = np.nonzero(target & ~chest & (cvert[WF] >= 0).all(1))[0]
    same = (np.abs(V[cvert[WF[move]]] - V[F[move]]).max((1, 2)) < 2e-4) & (h.J[cvert[WF[move]]] == h.J[F[move]]).all((1, 2)) & (np.abs(h.W[cvert[WF[move]]] - h.W[F[move]]).max((1, 2)) < 1e-6)
    move = move[same]; F[move] = cvert[WF[move]]

    # ---- 2. the strap, on the chest chart ----
    comp_f = {c: np.nonzero(lab == c)[0] for c in np.unique(lab)}
    buckle = None
    for c, fs in comp_f.items():                                 # the chest buckle's frame: 24 triangles on her right breast
        if len(fs) != 24: continue
        vs = V[np.unique(F[fs])]; m = vs.mean(0)
        if -0.12 < m[0] < -0.03 and 1.33 < m[1] < 1.46 and m[2] > 0.05: buckle = vs
    assert buckle is not None, "chest buckle not found"
    bc = buckle.mean(0); _, s_, vt = np.linalg.svd(buckle - bc, full_matrices=False)
    d = vt[1, :2] / np.linalg.norm(vt[1, :2]); d = d if d[1] < 0 else -d   # the buckle's short axis, seen in the chart plane, pointing down
    assert d[0] > 0.3, "the buckle does not lean the card's way"
    nrm = np.array([-d[1], d[0]])
    cy1 = (by4 - 4 - by) / CHEST_SC                                  # py = by + 4 + (cy1 - y) * CHEST_SC
    gy, gx = np.mgrid[by:by + bh, bx:bx + bw]; qx = (gx + 0.5 - bx - 4) / CHEST_SC - CX; qy = cy1 - (gy + 0.5 - by - 4) / CHEST_SC
    sd = (qx - bc[0]) * nrm[0] + (qy - bc[1]) * nrm[1]; al = (qx - bc[0]) * d[0] + (qy - bc[1]) * d[1]
    e = 0.6 / CHEST_SC; hw = STRAP_W / 2
    inside = ss(-e, e, hw - np.abs(sd))
    line = ss(-e, e, hw - 0.0015 - np.abs(sd)) * ss(-e, e, np.abs(sd) - (hw - 0.0015 - STRAP_EDGE))
    sub = AL[by:by + bh, bx:bx + bw].copy()
    chart_px = np.zeros((H, W), bool)
    uvp = np.c_[px, py]
    mk = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mk)
    for f in np.nonzero(chest)[0]: dr.polygon([tuple(p) for p in uvp[F[f]]], fill=255, outline=255)
    chart_px = np.asarray(mk) > 0
    cm = chart_px[by:by + bh, bx:bx + bw]
    gold_like = (sub[..., 0] > 135) & (sub[..., 1] > 95) & (sub[..., 2] < sub[..., 0] * 0.6); teal_like = sub[..., 1] > sub[..., 0] + 8
    leather = np.median(sub[cm & ~gold_like & ~teal_like], axis=0)
    gold = np.median(sub[cm & gold_like], axis=0) if (cm & gold_like).sum() > 20 else np.array([170.0, 125.0, 50.0])
    grain = (sub.mean(-1) / max(leather.mean(), 1.0)); grain = np.where(teal_like | gold_like, 1.0, np.clip(grain, 0.8, 1.2))
    body = leather * STRAP_DARK * (0.9 + 0.1 * ss(hw, hw * 0.3, np.abs(sd)))[..., None] * grain[..., None]
    shadow = ss(hw + 0.006, hw, np.abs(sd)) * (1 - inside) * 0.22                       # the strap sits on the bodice
    out = sub * (1 - shadow[..., None])
    out = out * (1 - inside[..., None]) + body * inside[..., None]
    edge_col = gold * 0.62 + leather * 0.15
    out = out * (1 - (line * 0.9)[..., None]) + edge_col * (line * 0.9)[..., None]
    A2 = AL.copy(); A2[by:by + bh, bx:bx + bw] = out
    ach = np.zeros((H, W), bool); ach[by:by + bh, bx:bx + bw] = (np.abs(out - sub).max(-1) > 0.5)
    # the block holds nothing but the chest chart: no other triangle's texel lies in it
    chest2 = chartv[F].all(1)
    oth = ~chest2 & (((px[F] >= bx) & (px[F] < bx + bw) & (py[F] >= by) & (py[F] < by + bh)).any(1))
    assert not oth.any(), "another chart shares the chest block"
    AL0 = AL.astype(int)
    save_like(im, A2, ach, alb_p)
    x1 = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1 - AL0).max(-1)
    far = np.ones((H, W), bool); far[by:by + bh, bx:bx + bw] = False
    jn = list(h.jnames); dom = np.array([jn[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
    wingf = np.array([x.startswith("sb_3") or x.startswith("sb_7") for x in dom])[F].any(1)
    mk = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mk)
    for f in np.nonzero(wingf)[0]: dr.polygon([tuple(p) for p in uvp[F[f]]], fill=255, outline=255)
    wing_tex = np.asarray(mk) > 0

    top = bc[:2] + d * ((qy.max() - bc[1]) / d[1]); bot = bc[:2] + d * ((qy.min() - bc[1]) / d[1])
    print(f"[chestline] slivers on the jerkin {int(sliv.sum())}, in the chest zone {int(zone.sum())}, leaning over {LEAN:.0f} deg {int(target.sum())}; "
          f"normals set on {int(setv.sum())} vertices, {len(move)} slivers now drawn from the chest chart (turned median {np.median(turned):.0f}, max {turned.max():.0f} deg)")
    print(f"[chestline] chest block {bw}x{bh} at ({bx}, {by}); buckle centre ({bc[0]:.3f}, {bc[1]:.3f}); strap direction ({d[0]:.2f}, {d[1]:.2f}), "
          f"{STRAP_W*100:.1f} cm wide, from x {top[0]:.3f} at the chart top to x {bot[0]:.3f} at its foot; leather {leather.round()} gold {gold.round()}; "
          f"texels written {int(ach.sum())}; texels outside the block changed by the JPEG re-save: {int((df[far] > 0).sum())}, largest {int(df[far].max())}, on a wing texel {int(df[wing_tex].max())}")
    assert not (ach & wing_tex).any() and df[wing_tex].max() <= 2, "a wing texel would change"
    ex2 = j.setdefault("asset", {}).setdefault("extras", {}); ex2["ysabeau_chestline"] = 1
    outb = G.set_geometry(j, b, h.V, N.astype(h.N.dtype), h.UV, h.J, h.W, F); G.save(glb, j, outb)


if __name__ == "__main__":
    main()
