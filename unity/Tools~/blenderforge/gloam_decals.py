"""Paints Gloam Barrowgate's 2048 x 1024 atlas from gloam_parts.py's bake.npz (plain python3: numpy, cv2, fontTools).

    python3 gloam_decals.py BODY_ALBEDO.jpg WISP_TEX.png PARTS_DIR [--sources DIR]

- left half: the body's albedo (i3d_rig, 1024 px);
- the tabard's front panel (PANEL_RECT): the model's own velvet re-baked from the body albedo through the old UVs,
  then monogram A and the dedication embroidered in old-gold thread from the vector art, exactly as the approved
  concept (sources: artgen/sources/gloam/monogram_A_alpha.png / _gold.png rendered from monogram_A.svg; the two lines
  "Sam Kieth" and "1963 - 2026" with an EN DASH, U+2013, set in Liberation Serif Bold from glyph outlines, as
  dedication.svg). Placement in the concept's own pixels: monogram 140 px wide at y 537, text block below it;
- the left heel (heel_rect): dark sole rubber with "R.I.P." debossed (three stops, no other dots);
- Wisp's TRELLIS texture (WISP_RECT); key-ring swatches (silver, bronze bell, dark iron);
- glow (half size): the visor's pale-cyan eye slit and Wisp's paper-lantern belly.
Writes PARTS_DIR/SB_Hero_gloam_HD_albedo.jpg and _glow.png, and closeup_panel.png (the panel at atlas resolution).
"""
import sys, os, math
import numpy as np, cv2
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glyph_geom import text_line, mask, dil, ero

AW, AH = 2048, 1024
LINE1, LINE2 = "Sam Kieth", "1963 – 2026"
assert LINE1 == "Sam " + "K" + "i" + "e" + "t" + "h" and "–" in LINE2 and "-" not in LINE2
GOLD = np.array([201, 161, 74], np.float32) / 255; DARK = np.array([110, 80, 32], np.float32) / 255
HI = np.array([246, 222, 150], np.float32) / 255


def raster_tris(dst, filled, src, new, old):
    """copy src texels (old UV, v up) onto dst (atlas px) triangle by triangle, barycentric."""
    sh, sw = src.shape[:2]
    for tn, to in zip(new, old):
        x0, y0 = np.floor(tn.min(0)).astype(int) - 1; x1, y1 = np.ceil(tn.max(0)).astype(int) + 1
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, dst.shape[1] - 1), min(y1, dst.shape[0] - 1)
        if x1 < x0 or y1 < y0: continue
        yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]; px = xx + 0.5; py = yy + 0.5
        (ax, ay), (bx, by), (cx, cy) = tn
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-9: continue
        l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den
        l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den
        l3 = 1 - l1 - l2
        m = (l1 > -0.02) & (l2 > -0.02) & (l3 > -0.02)
        if not m.any(): continue
        u = l1 * to[0, 0] + l2 * to[1, 0] + l3 * to[2, 0]; v = l1 * to[0, 1] + l2 * to[1, 1] + l3 * to[2, 1]
        mx = (u * sw - 0.5).astype(np.float32); my = ((1 - v) * sh - 0.5).astype(np.float32)
        col = cv2.remap(src, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
        dst[yy[m], xx[m]] = col[m]; filled[yy[m], xx[m]] = 1


def fill_gaps(img, filled, rect):
    x, y, w, h = rect
    reg = img[y:y + h, x:x + w].copy(); f = filled[y:y + h, x:x + w]
    if (f == 0).any():
        reg = cv2.inpaint(reg, (f == 0).astype(np.uint8), 5, cv2.INPAINT_TELEA)
    img[y:y + h, x:x + w] = reg


def embroider(base, alpha, gold, x0, y0, up, period=3.0):
    """gold-thread look (as the approved concept composite): bevel from the alpha relief, satin stitch, fold shading,
    soft drop shadow, dark outline thread."""
    h, w = alpha.shape; reg = base[y0:y0 + h, x0:x0 + w].astype(np.float32) / 255
    L = cv2.GaussianBlur(reg.mean(2), (0, 0), 3 * up); fold = np.clip(L / (np.median(L) + 1e-3), 0.72, 1.3)
    sh = cv2.GaussianBlur(alpha, (0, 0), 1.6 * up / 3 + 1); sh = np.roll(np.roll(sh, 2, 0), 2, 1)
    reg = reg * (1 - 0.45 * sh[..., None])
    relief = cv2.GaussianBlur(alpha, (0, 0), 1.2 + up / 3)
    gy, gx = np.gradient(relief); bevel = np.clip(0.5 + 2.2 * (-gx - gy), 0, 1)
    yy, xx = np.mgrid[0:h, 0:w]; satin = 0.5 + 0.5 * np.sin((xx + yy) * 2 * np.pi / period)
    col = GOLD * (0.78 + 0.30 * bevel[..., None]) * (0.92 + 0.10 * satin[..., None])
    col = col + (HI - col) * (np.clip(bevel - 0.62, 0, 1)[..., None] * 1.3)
    col = col * fold[..., None]
    c = DARK * fold[..., None] * 0.9 * (1 - gold[..., None]) + col * gold[..., None]
    reg = reg * (1 - alpha[..., None]) + c * alpha[..., None]
    base[y0:y0 + h, x0:x0 + w] = (reg.clip(0, 1) * 255).astype(np.uint8)


def text_layers(W, H, lines, ss=4):
    """lines: [(text, cap_h_px, cx_px, baseline_px)] -> (alpha, gold) float maps W x H (4x supersampled)"""
    S = max(W, H) * ss; cont = []
    for t, cap, cx, bl in lines: cont += text_line("serif_b", t, cap * ss, cx * ss, bl * ss, tracking=0.04)
    m = mask(cont, S, 1.0)[:H * ss, :W * ss]
    ow = max(1, round(0.07 * lines[-1][1] * ss / 2))
    o, g = dil(m, ow // 2), ero(m, ow - ow // 2)
    dn = lambda a: cv2.resize(a.astype(np.float32), (W, H), interpolation=cv2.INTER_AREA)
    return dn(o), dn(g)


def main():
    a = sys.argv[1:]
    body_alb, wisp_tex, D = a[0], a[1], a[2]
    src_dir = a[a.index("--sources") + 1] if "--sources" in a else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "artgen", "sources", "gloam")
    B = np.load(os.path.join(D, "bake.npz"))
    body = np.array(Image.open(body_alb).convert("RGB").resize((1024, 1024), Image.LANCZOS))
    atlas = np.zeros((AH, AW, 3), np.uint8); atlas[:] = (90, 90, 96); atlas[:, :1024] = body
    filled = np.zeros((AH, AW), np.uint8)

    # ---- tabard front panel ----
    PR = [int(x) for x in B["panel_rect"]]; PI = B["panel_img"]
    raster_tris(atlas, filled, body, B["panel_new"], B["panel_old"])
    fill_gaps(atlas, filled, PR)
    k = PR[2] / (PI[1] - PI[0])                       # atlas px per concept px (uniform)
    def to_atlas(px, py): return PR[0] + (px - PI[0]) * k, PR[1] + (py - PI[2]) * k
    al = np.asarray(Image.open(os.path.join(src_dir, "monogram_A_alpha.png")), np.float32) / 255
    gd = np.asarray(Image.open(os.path.join(src_dir, "monogram_A_gold.png")), np.float32) / 255
    n = int(round(140 * k)); mx, my = to_atlas(511 - 70, 537)
    embroider(atlas, cv2.resize(al, (n, n), interpolation=cv2.INTER_AREA), cv2.resize(gd, (n, n), interpolation=cv2.INTER_AREA),
              int(round(mx)), int(round(my)), up=k, period=2.6)
    tw, th = int(round(168 * k)), int(round(62 * k)); tx0, ty0 = to_atlas(511 - 84, 537 + 140 + 6)
    ta, tg = text_layers(tw, th, [(LINE1, 17.5 * k, tw / 2, 23 * k), (LINE2, 14.5 * k, tw / 2, 50 * k)])
    embroider(atlas, ta, tg, int(round(tx0)), int(round(ty0)), up=k, period=2.2)
    Image.fromarray(atlas[PR[1]:PR[1] + PR[3], PR[0]:PR[0] + PR[2]]).save(os.path.join(D, "closeup_panel.png"))

    # ---- R.I.P. heel ----
    hx, hy, hw, hh = [int(x) for x in B["heel_rect"]]
    raster_tris(atlas, filled, body, B["heel_new"], B["heel_old"])
    rub = np.array([38, 38, 42], np.float32)
    rng = np.random.default_rng(3); grain = cv2.GaussianBlur(rng.normal(0, 1, (hh, hw)).astype(np.float32), (0, 0), 0.8)
    reg = np.clip(rub[None, None] * (1 + 0.06 * grain[..., None]), 0, 255)
    # stitched welt round the heel
    st = np.zeros((hh, hw), np.uint8); m_ = max(4, hh // 10)
    tcx_, tw0 = [float(x) for x in B["heel_text"]]
    cv2.rectangle(st, (int(hw * (tcx_ - tw0 * 0.45)), int(hh * 0.62)), (int(hw * (tcx_ + tw0 * 0.45)), hh - m_), 1, 1)   # stitched welt round the heel
    dash = (np.add.outer(np.arange(hh), np.arange(hw)) // 6) % 2 == 0
    reg[(st > 0) & dash] = (150, 148, 140)
    tcx, tw_ = [float(x) for x in B["heel_text"]]
    cap = min(hh * 0.13, hw * tw_ * 0.15)     # "R.I.P." is about 5.2 cap heights wide: keep it inside the heel
    ta, _ = text_layers(hw, hh, [("R.I.P.", cap, hw * tcx, hh * 0.78 + cap / 2)])   # on the heel: the back quarter of the sole
    gy, gx = np.gradient(cv2.GaussianBlur(ta, (0, 0), 1.0))
    deb = reg * (1 - 0.55 * ta[..., None]) + (np.clip(gx + gy, 0, 1) * 140)[..., None] * 0.6   # debossed: dark well, lit lower-right rim
    atlas[hy:hy + hh, hx:hx + hw] = np.clip(deb, 0, 255).astype(np.uint8)

    # ---- Wisp and swatches ----
    wx, wy, ww, wh = [int(x) for x in B["wisp_rect"]]
    atlas[wy:wy + wh, wx:wx + ww] = np.array(Image.open(wisp_tex).convert("RGB").resize((ww, wh), Image.LANCZOS))
    for (sx, sy, sw, sh), col in zip(B["swatch"].astype(int), [(196, 202, 210), (176, 132, 62), (70, 74, 82)]):
        atlas[sy:sy + sh, sx:sx + sw] = col
    Image.fromarray(atlas).save(os.path.join(D, "SB_Hero_gloam_HD_albedo.jpg"), quality=90, optimize=True)

    # ---- glow: eye slit (body) and the lantern belly (Wisp) ----
    hsv = cv2.cvtColor(atlas, cv2.COLOR_RGB2HSV)
    h_, s_, v_ = hsv[..., 0].astype(int) * 2, hsv[..., 1].astype(int), hsv[..., 2].astype(int)
    eye = (h_ >= 125) & (h_ <= 160) & (s_ > 40) & (v_ > 150); eye[:, 1024:] = False   # the slit reads green-cyan in the bake
    belly = (h_ >= 140) & (h_ <= 200) & (s_ > 25) & (v_ > 170); belly[:, :wx] = False; belly[wy + wh:, :] = False
    belly = cv2.morphologyEx(belly.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)) > 0
    nlab, lab, stats, _ = cv2.connectedComponentsWithStats(belly.astype(np.uint8))
    belly = np.isin(lab, [i for i in range(1, nlab) if stats[i, cv2.CC_STAT_AREA] >= 400])
    g = ((eye | belly) * 255).astype(np.uint8)
    g = cv2.resize(cv2.dilate(g, np.ones((3, 3), np.uint8)), (AW // 2, AH // 2), interpolation=cv2.INTER_AREA)
    Image.fromarray(np.dstack([g, g, g])).save(os.path.join(D, "SB_Hero_gloam_HD_glow.png"))
    print(f"[decals] atlas {AW}x{AH}; panel {PR[2]}x{PR[3]} at {k:.2f}x the concept; monogram {n}px, text {tw}x{th}px; heel {hw}x{hh}; glow px {int((eye | belly).sum())}")


if __name__ == "__main__":
    main()
