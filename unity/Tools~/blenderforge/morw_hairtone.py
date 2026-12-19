# morw_hairtone.py - Morwenna's hair toned to her card: near-black with a violet sheen (lead, after the fresh review of real
# build 50342553263: "hair clearly purple where the card is near-black with a purple sheen"; portraits are truth).
# The card's hair reads (19,10,24) in shadow to (72,37,96) in its sheen: violet with little green. Her albedo's hair was
# (33,25,46) at the median with green close to red, so under the battle lights it read as a mid grey-purple. Every texel of
# the faces carried mostly by Head or neck_01, outside the face (FACE_* as in morw_flatnormal.py), keeps its brightness
# pattern (the strands and sheen) at DARK of its level, in the card's hue; texels as bright as skin (her neck, ears) blend
# out between SKIN_LO and SKIN_HI. The crown has its own bone and is not touched. Run after morw_hair.py.
#   python morw_hairtone.py HD.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from PIL import Image, ImageDraw

CARD = np.array([19.0, 10.0, 24.0]); TINT = 0.6 * CARD / CARD.mean() + 0.4   # the card's hair hue at unit brightness, 40% toward grey: the shader's rim and kicker add their own violet (review 2, run 50434593712: full hue read lilac from behind)
DARK = 0.55                                                        # the hair's brightness, as a share of what it was (0.8 still read mid purple in the build)
SKIN_LO, SKIN_HI = 90.0, 130.0                                     # texel brightness: full tone below, none above
FACE_X, FACE_Y = 0.08, (1.60, 1.785)

def main(glb, ain, aout):
    h = G.Hero(glb); F, UV, V = h.F, h.UV, h.V
    dom = h.J[np.arange(len(h.J)), h.W.argmax(1)]
    hb = [h.jnames.index(n) for n in ("Head", "neck_01") if n in h.jnames]
    cen = V[F].mean(1); headf = np.isin(dom[F], hb).sum(1) >= 2
    face = headf & (cen[:, 2] > 0) & (np.abs(cen[:, 0]) < FACE_X) & (cen[:, 1] > FACE_Y[0]) & (cen[:, 1] < FACE_Y[1])
    hair = np.where(headf & ~face)[0]
    im = Image.open(ain).convert("RGB"); W, H = im.size
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
    for t in hair: d.polygon([(UV[k, 0] * W, UV[k, 1] * H) for k in F[t]], fill=255, outline=255)
    M = np.asarray(m) > 0
    a = np.asarray(im).astype(float); L = a.mean(2, keepdims=True)
    k = (np.clip((SKIN_HI - L) / (SKIN_HI - SKIN_LO), 0, 1)) * M[..., None]
    toned = np.clip(L * DARK * TINT, 0, 255)
    out = a * (1 - k) + toned * k
    Image.fromarray(out.clip(0, 255).astype("uint8")).save(aout, quality=94)
    sel = M & (L[..., 0] < SKIN_LO)
    print(f"[morw_hairtone] {len(hair)} hair faces, {int(M.sum())} texels; median hair {np.median(a[sel], 0).round()} -> {np.median(out[sel], 0).round()}")

if __name__ == "__main__":
    if len(sys.argv) != 4: print("usage: morw_hairtone.py HD.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg"); sys.exit(1)
    main(*sys.argv[1:])
