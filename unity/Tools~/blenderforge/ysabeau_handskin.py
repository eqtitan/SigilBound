"""Ysabeau body pass 12, item 2 (after ysabeau_bodicecalm.py): her hands are plain bare skin, as on her card.

Real build 50793245030: blotchy, dark, claw-like hands. The generated texture has scraps of a dark glove, brown leather and
skin on every finger, and a noisy normal map under them; the dark scraps run along the fingers, so each finger reads as a
thin talon. Here every texel of the hand triangles (dominant bone hand_ or a finger, in the two arm parts) gets her face's
skin colour, a flat normal, no glow, and an ambient occlusion that is the old one blurred and lifted (soft shading in the
palm and between the fingers, no blotches). No vertex, weight or UV changes.

usage: python ysabeau_handskin.py HERO.glb albedo ao normal glow"""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation, gaussian_filter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import texels

HAND = ("hand_", "index_", "middle_", "ring_", "pinky_", "thumb_")
AO_FLOOR, AO_BLUR = 150.0, 1.5     # AO map texels (256 px map)
SKIN_SHADE = 0.96                  # hands a touch under the face's tone


def main():
    glb, alb_p, ao_p, nm_p, gl_p = sys.argv[1:6]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_bodicecalm"), "run ysabeau_bodicecalm.py first"
    assert not ex.get("ysabeau_handskin"), "this GLB already has this pass"
    V = h.V.astype(float); UV = h.UV.astype(float); F = h.F
    jn = list(h.jnames); dom = np.array([jn[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
    wingv = np.array([d.startswith("sb_3") or d.startswith("sb_7") for d in dom]); wf = wingv[F].any(1)
    lab = G.components(F, G.weld(V)); comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    arms = [c for c, (l, m, n) in comp.items() if n > 1500 and l[1] > 1.3 and m[1] < 1.52 and m[0] - l[0] > 0.6]
    head = [c for c, (l, m, n) in comp.items() if n > 800 and l[1] < 1.50 and m[1] > 1.75 and m[2] > 0.10 and m[0] - l[0] < 0.2]
    assert len(arms) == 2 and len(head) == 1, (arms, head)
    handf = np.isin(lab, arms) & (np.array([d.startswith(HAND) for d in dom])[F].sum(1) >= 2)

    alb_im = Image.open(alb_p); alb_im.load(); AL = np.asarray(alb_im.convert("RGB")).astype(float); H, W = AL.shape[:2]
    uvp = UV[F] * [W, H]
    def tri_mask(fs, outline):
        cv = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cv)
        for t in uvp[fs]: dr.polygon([tuple(p) for p in t], fill=255, outline=255 if outline else None)
        return np.asarray(cv) > 0
    hand = tri_mask(np.nonzero(handf)[0], True); other = tri_mask(np.nonzero(~handf)[0], False); used = tri_mask(np.arange(len(F)), True)
    paint = hand & ~other
    paint |= binary_dilation(paint, iterations=2) & ~used                       # padding into texels nothing uses
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(wf)[0], W, H); wing_tex = np.zeros((H, W), bool); wing_tex[wy, wx] = True
    mcu = lambda m: np.kron(m.reshape(H // 16, 16, W // 16, 16).any((1, 3)), np.ones((16, 16), bool))
    assert not (mcu(paint) & wing_tex).any(), "a wing texel would change"

    hy, hx, _, _ = texels(V, UV, F, np.nonzero(lab == head[0])[0], W, H); hc = AL[hy, hx]
    sk = hc[(hc[:, 0] > 180) & (hc[:, 0] > hc[:, 2] + 30)]; skin = np.median(sk, axis=0) * SKIN_SHADE
    before = AL[paint].mean(0)
    A2 = AL.copy(); A2[paint] = skin
    AL0 = AL.astype(int); save_like(alb_im, A2, paint, alb_p)

    # ambient occlusion: the old one, blurred inside the hands and lifted
    im = Image.open(ao_p); im.load(); AO = np.asarray(im.convert("L")).astype(float); k = W // AO.shape[1]
    pm = paint.reshape(H // k, k, W // k, k).any((1, 3)); core = (hand & ~other).reshape(H // k, k, W // k, k).any((1, 3))
    num = gaussian_filter(np.where(core, AO, 0.0), AO_BLUR); den = gaussian_filter(core.astype(float), AO_BLUR)
    sm = np.where(den > 1e-3, num / np.maximum(den, 1e-3), 255.0); sm = np.clip(AO_FLOOR + (sm - sm[core].min()) / max(sm[core].max() - sm[core].min(), 1.0) * (255.0 - AO_FLOOR), AO_FLOOR, 255.0)
    ao_before = AO[core].mean(); AO2 = AO.copy(); AO2[pm] = sm[pm]
    arr = np.asarray(im).copy(); new = np.clip(AO2, 0, 255).astype(np.uint8); arr = new if arr.ndim == 2 else np.repeat(new[..., None], arr.shape[2], 2)
    im.paste(Image.fromarray(arr).convert(im.mode), (0, 0), Image.fromarray((pm * 255).astype(np.uint8))); im.save(ao_p, quality="keep", subsampling="keep", optimize=True)

    # normal map flat, glow off
    im = Image.open(nm_p); im.load(); NM = np.asarray(im.convert("RGB")).copy(); s = NM.shape[1] / W
    yy, xx = np.nonzero(paint); nmk = np.zeros(NM.shape[:2], bool)
    for oy in (0.0, 0.999):
        for ox in (0.0, 0.999): nmk[np.minimum(((yy + oy) * s).astype(int), NM.shape[0] - 1), np.minimum(((xx + ox) * s).astype(int), NM.shape[1] - 1)] = True
    othn = np.zeros(NM.shape[:2], bool); oy_, ox_ = np.nonzero(other & ~paint); othn[np.minimum((oy_ * s).astype(int), NM.shape[0] - 1), np.minimum((ox_ * s).astype(int), NM.shape[1] - 1)] = True
    nmk &= ~othn
    NM[nmk] = (128, 128, 255); im.paste(Image.fromarray(NM).convert(im.mode), (0, 0), Image.fromarray((nmk * 255).astype(np.uint8))); im.save(nm_p, quality="keep", subsampling="keep", optimize=True)
    im = Image.open(gl_p); im.load(); GL = np.asarray(im).copy(); k2 = W // GL.shape[1]; gm = (hand & ~other).reshape(H // k2, k2, W // k2, k2).all((1, 3))
    glow_was = int((GL[gm][..., :3].max(-1) > 8).sum()) if GL.ndim == 3 else int((GL[gm] > 8).sum())
    if glow_was:
        if GL.ndim == 3: GL[gm, :3] = 0
        else: GL[gm] = 0
        Image.fromarray(GL, im.mode).save(gl_p, optimize=True)

    x1 = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1 - AL0).max(-1)
    print(f"[handskin] hand triangles {int(handf.sum())}; albedo texels painted {int(paint.sum())}: mean {before.round()} -> skin {skin.round()}; AO mean {ao_before:.0f} -> {AO2[core].mean():.0f} (floor {AO_FLOOR:.0f}); "
          f"normal texels flattened {int(nmk.sum())}; glow texels cleared {glow_was}; largest change on a wing texel {int(df[wing_tex].max())}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_handskin"] = 1
    G.save(glb, j, b)


if __name__ == "__main__":
    main()
