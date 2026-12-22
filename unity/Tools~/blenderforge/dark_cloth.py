"""Dark cloth that reads dark in game light (HeroModels.ClothLiftOf, L518). The shader lifts dark paint by a fixed grey in battle, so no repaint
makes near-black cloth dark in sunlight. This marks a hero's dark cloth with green 0 in the mesh colour (the shader then keeps only the hero's
ClothLiftOf share of the lift there), multiplies its paint by GAIN and prints the sunlit colour to expect before and after.

    py dark_cloth.py bastian --calm   only marks his cape with blue 0 for the calm edge lights (HeroModels.CalmMarkOf, L519); nothing else changes
    py dark_cloth.py HERO [--hem]     in place, models/heroes_hd; run it ONCE per paint (the gain is applied each time), then models/compress-textures.py heroes_hd. --hem: Bastian's ragged hem

SUN = displayed linear luminance / lifted paint luminance, measured on four heroes' backs in the turntable of builds 50862509185 and 50862357931.
"""
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
import glb_io as G
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "heroes_hd"); SUN, SHARE = 1.75, .15
Y = np.array([.2126, .7152, .0722]); lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
def game(rgb, share):   # shader: midtone lift, then the dark paint lift
    a = lin(np.asarray(rgb, float) / 255); l = np.maximum(a @ Y, 1e-4); lt = l + .17 * share * np.clip(1 - l / .25, 0, 1) * .25; ls = np.minimum(lt / l, 3)
    a = a * ls[..., None] + (lt - l * ls)[..., None]; t = np.clip((lt - .012) / .058, 0, 1); d = share * (1 - t * t * (3 - 2 * t))
    return np.round(255 * srgb(np.clip(SUN * a * (1 + d * (np.clip(.05 / lt, 1, 2.8) - 1))[..., None], 0, 1)))
# which triangles are dark cloth, by their mean paint c (sRGB 0..255), piece number and place; gain on the paint (linear) and saturation kept
def rule(h, c, piece, uv, y):
    r, g, b = c.T; l = lin(c / 255) @ Y
    if h == "bastian": return (piece == "cape") | (piece == "cowl")
    if h == "ambrose": return (uv[:, 0] < .665) & (uv[:, 1] < .80) & (b >= r * .98) & (l < .16)               # coat, capelet, sleeves, gloves; not boots, straps, steel, face
    if h == "ysolde": return (uv[:, 0] < .60) & (l < .10) & (r < 125) & (y < 1.58)                            # leather and trousers; not skin, hair, chain
    if h == "ansel": return (uv[:, 0] < .665) & (r > 2.0 * g) & (r > 1.9 * b) & (l < .12)                     # the red robe; not gold, skin, boots
GAIN = {"ambrose": (.62, .8), "bastian": (.46, .7), "ysolde": (.75, 1.15), "ansel": (.68, 1.)}

def main(h, hem, calm_only=False):
    p = os.path.join(D, f"SB_Hero_{h}_HD.glb"); ap = p.replace(".glb", "_albedo.jpg"); H = G.Hero(p); V, F, U = H.V.astype(float), H.F, H.UV
    im = Image.open(ap).convert("RGB"); A = np.asarray(im).astype(float); hh, w = A.shape[:2]
    k = np.unique(np.round(V, 4), axis=0, return_inverse=True)[1].ravel(); n = k.max() + 1
    lab = connected_components(coo_matrix((np.ones(len(F) * 2), (np.r_[k[F[:, 0]], k[F[:, 1]]], np.r_[k[F[:, 1]], k[F[:, 2]]])), (n, n)), False)[1][k]
    piece = np.full(len(F), "", object)
    if h == "bastian":   # the cape is the piece with the lowest back hem under the shoulders, the cowl the one on the 0.45,0.30 cloth patch
        for i in np.unique(lab):
            m = lab == i; q = U[m]
            if m.sum() > 600 and V[m, 1].min() < .45 and V[m, 1].max() > 1.4: piece[lab[F[:, 0]] == i] = "cape"
            elif m.sum() > 300 and q[:, 0].min() > .43 and q[:, 0].max() < .47 and q[:, 1].max() < .34: piece[lab[F[:, 0]] == i] = "cowl"
        assert {"cape", "cowl"} <= set(piece)
    if calm_only:
        j, bb = G.load(p); bb = bytearray(bb); P = j["meshes"][0]["primitives"][0]["attributes"]; col = np.round(G.acc(j, bytes(bb), P["COLOR_0"]) * 255) / 255
        col[:, 2] = 1; col[np.unique(F[piece == "cape"]), 2] = 0; G.write_acc(bb, j, P["COLOR_0"], col); G.save(p, j, bb); print(h, "calm points", int((col[:, 2] == 0).sum())); return
    # mean paint of a triangle: seven places on it
    B = np.array([[1, 1, 1], [4, 1, 1], [1, 4, 1], [1, 1, 4], [3, 3, 1], [1, 3, 3], [3, 1, 3]], float); B /= B.sum(1, keepdims=True)
    at = np.einsum("bk,fkc->fbc", B, U[F]); c = A[np.clip((at[..., 1] * hh).astype(int), 0, hh - 1), np.clip((at[..., 0] * w).astype(int), 0, w - 1)].mean(1)
    on = rule(h, c, piece, U[F].mean(1), V[F][:, :, 1].mean(1)).astype(float)
    ar = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1) / 2
    if h != "bastian":   # single odd triangles follow their neighbours; Bastian's are whole pieces
        for _ in range(3):
            s, t = np.zeros(n), np.zeros(n)
            for q in range(3): np.add.at(s, k[F[:, q]], on * ar); np.add.at(t, k[F[:, q]], ar)
            on = ((s / np.maximum(t, 1e-12))[k[F]].mean(1) > .5).astype(float)
    s, t = np.zeros(n), np.zeros(n)
    for q in range(3): np.add.at(s, k[F[:, q]], on * ar); np.add.at(t, k[F[:, q]], ar)
    mark = (s / np.maximum(t, 1e-12))[k]; mark = np.where(mark > .98, 1, np.where(mark < .02, 0, mark))
    # paint
    def ras(sel):
        m = Image.new("L", (w, hh)); d = ImageDraw.Draw(m)
        for f in F[sel]: d.polygon([(U[i, 0] * w, U[i, 1] * hh) for i in f], fill=255)
        return m
    a, b = ras(on > .5), ras(on < .5); keep = np.asarray(b) > 0; M = np.asarray(a.filter(ImageFilter.MaxFilter(9))) > 0
    print("texels both", (np.asarray(a) > 0)[keep].sum(), "of", (np.asarray(a) > 0).sum()); M &= ~keep
    gain, sat = GAIN[h]; L = lin(A / 255); lum = (L @ Y)[..., None]; g = gain * (lum if h != "bastian" else (lum ** .7) * np.median(lum[M]) ** .3)   # the cape's pale patches are evened out
    N = 255 * srgb(np.clip((L - lum) / np.maximum(lum, 1e-5) * sat * g + g, 0, 1)); O = np.where(M[..., None], N, A)
    Image.fromarray(np.clip(np.round(O), 0, 255).astype(np.uint8)).save(ap, quality=95, subsampling=0)
    c2 = O[np.clip((at[..., 1] * hh).astype(int), 0, hh - 1), np.clip((at[..., 0] * w).astype(int), 0, w - 1)].mean(1)
    for nm, s_ in (("all marked", on > .5), ("back, y > 1.35", (on > .5) & (V[F][:, :, 2].mean(1) < -.05) & (V[F][:, :, 1].mean(1) > 1.35)), ("back, y < 1.35", (on > .5) & (V[F][:, :, 2].mean(1) < -.05) & (V[F][:, :, 1].mean(1) <= 1.35))):
        o = np.argsort(c[s_] @ Y); cs = np.cumsum(ar[s_][o]); i = [np.searchsorted(cs, cs[-1] * x) for x in (.2, .5, .8)]
        print(f"{h} {nm}: {ar[s_].sum() / ar.sum():.0%} of the surface; sunlit 20/50/80%", *[f"{game(c[s_][o][x], 1).astype(int)}->{game(c2[s_][o][x], SHARE).astype(int)}" for x in i])
    # mesh colour
    j, bb = G.load(p); bb = bytearray(bb); P = j["meshes"][0]["primitives"][0]["attributes"]; ac = j["accessors"][P["COLOR_0"]]; assert ac["count"] == len(V)
    col = np.round(G.acc(j, bytes(bb), P["COLOR_0"]) * 255) / 255; col[:, 1] = 1 - mark; G.write_acc(bb, j, P["COLOR_0"], col)
    if hem:   # ragged hem: the lowest rows move up by a jagged amount across the width, fading out by 0.72 m; no vertex, weight or bone changes
        idx = np.unique(F[piece == "cape"]); X, Yv = V[idx, 0], V[idx, 1]
        kx = [-.30, -.265, -.235, -.20, -.165, -.13, -.095, -.05, -.01, .035, .06, .10, .13, .165, .20, .24, .27, .30]; ky = [.03, .03, .035, .035, .035, .03, .0, .10, .01, .12, .03, .0, .10, .0, .07, .0, .08, .02]
        up = np.interp(X, kx, ky) * np.clip((.72 - Yv) / .26, 0, 1); q = V.copy(); q[idx, 1] += up; G.write_acc(bb, j, P["POSITION"], q)
        Nn = np.asarray(H.N, float).copy(); down = idx[(Nn[idx, 1] < -.4) & (Yv < .72)]; side = idx[np.abs(Nn[idx, 1]) < .4]   # the hem's thin underside caught the rim light in every notch: it takes the cloth's own direction
        Nn[down] = Nn[side[cKDTree(q[side]).query(q[down])[1]]]; G.write_acc(bb, j, P["NORMAL"], Nn); print(len(down), "underside points turned"); print("hem raised up to %.0f mm" % (up.max() * 1000))
    G.save(p, j, bb)

if __name__ == "__main__": main(sys.argv[1], "--hem" in sys.argv, "--calm" in sys.argv)
