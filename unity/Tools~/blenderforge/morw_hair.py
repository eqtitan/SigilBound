"""Morwenna's hairline and hair colour, painted by position on the head (free; after project_paint and tex_fix): one smooth
arched hairline with a small peak, and violet lights in wavy strands as on her card.
    python morw_hair.py -- HERO.glb ALBEDO.jpg"""
import os, sys, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io
glb, f = sys.argv[sys.argv.index("--") + 1:][:2]; j, b = glb_io.load(glb); im = np.asarray(Image.open(f).convert("RGB")).astype(float); H, W = im.shape[:2]
skin = j["skins"][0]["joints"]; head = [i for i, n in enumerate(skin) if j["nodes"][n].get("name") in ("Head", "neck_01", "spine_03")]; hd = [i for i, n in enumerate(skin) if j["nodes"][n].get("name") == "Head"]; arms = [i for i, n in enumerate(skin) if j["nodes"][n].get("name", "").startswith(("upperarm", "lowerarm", "hand"))]
POS = np.full((H, W, 3), np.nan); NZ = np.zeros((H, W)); HD = np.zeros((H, W), bool); AR = np.zeros((H, W), bool); lerp = lambda a, c, t: a + (c - a) * np.clip(t, 0, 1)[..., None]
for m in j["meshes"]:
    for p in m["primitives"]:
        at = p["attributes"]; V = glb_io.acc(j, b, at["POSITION"]).astype(float); U = glb_io.acc(j, b, at["TEXCOORD_0"]).astype(float); Jn = glb_io.acc(j, b, at["JOINTS_0"]).astype(int); Wt = glb_io.acc(j, b, at["WEIGHTS_0"]).astype(float)
        if U.max() > 2: U = U / 65535
        if Wt.max() > 2: Wt = Wt / Wt.sum(1, keepdims=True)
        wh = (np.isin(Jn, head) * Wt).sum(1); w1 = (np.isin(Jn, hd) * Wt).sum(1)
        for t in glb_io.acc(j, b, p["indices"]).reshape(-1, 3).astype(int):
            if U[t, 0].max() > 2 / 3: continue
            isA = (np.isin(Jn[t], arms) * Wt[t]).sum(1).mean() > 0.5; isH = wh[t].min() >= 0.5 and w1[t].max() >= 0.1
            q = U[t] * (W, H); n = np.cross(V[t[1]] - V[t[0]], V[t[2]] - V[t[0]]); n /= np.linalg.norm(n) + 1e-12
            x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 2, 0); x1, y1 = np.ceil(q.max(0)).astype(int) + 2
            X, Y = np.meshgrid(np.arange(x0, min(x1, W)) + 0.5, np.arange(y0, min(y1, H)) + 0.5); M = np.array([[q[0, 0] - q[2, 0], q[1, 0] - q[2, 0]], [q[0, 1] - q[2, 1], q[1, 1] - q[2, 1]]]); D = np.linalg.det(M)
            if abs(D) < 1e-6: continue
            u = ((X - q[2, 0]) * M[1, 1] - (Y - q[2, 1]) * M[0, 1]) / D; v = (-(X - q[2, 0]) * M[1, 0] + (Y - q[2, 1]) * M[0, 0]) / D; e = 1.5 / np.sqrt(abs(D)); ok = (u > -e) & (v > -e) & (1 - u - v > -e)
            new = ok & np.isnan(POS[y0:y0 + X.shape[0], x0:x0 + X.shape[1], 0]) | ((u >= 0) & (v >= 0) & (u + v <= 1)); c = u[..., None] * V[t[0]] + v[..., None] * V[t[1]] + (1 - u - v)[..., None] * V[t[2]]
            POS[y0:y0 + X.shape[0], x0:x0 + X.shape[1]][new] = c[new]; NZ[y0:y0 + X.shape[0], x0:x0 + X.shape[1]][new] = n[2]; HD[y0:y0 + X.shape[0], x0:x0 + X.shape[1]][new] = isH; AR[y0:y0 + X.shape[0], x0:x0 + X.shape[1]][new] = isA
on = ~np.isnan(POS[..., 0]); k = on & HD; x, y, z = (np.nan_to_num(POS[..., i]) for i in range(3)); L = im.mean(2); ax = np.abs(x)
face = k & (z > 0.03) & (L > 130) & (y > 1.70) & (y < 1.80); skinc = np.median(im[face], 0); hairc = np.array([21.0, 18, 27])
top = 1.8035 - 0.043 * np.clip(ax / 0.068, 0, 1.4) ** 3.2 - 0.006 * np.exp(-(x / 0.006) ** 2)        # the arch, a small peak in the middle
reg = k & (z > 0.0) & (NZ > 0.1) & (y > 1.750) & (y < 1.825) & (ax < 0.085); ins = np.clip((top - y) / 0.0022 + 0.5, 0, 1)
brow = (y < 1.764) & (ax < 0.058)                                                                         # the brow tails stay as painted
circ = (z > 0.0) & (np.abs(y - 1.789) < 0.014) & (ax < 0.047) & (L < 125)                                             # the painted circlet stays
fix = reg & ~brow & ~circ & (L < 168) & (y < top); im[fix] = skinc * (0.97 + 0.03 * np.clip((top - y)[fix] / 0.02, 0, 1))[:, None]
im[reg & ~brow & ~circ] = lerp(hairc, im, ins)[reg & ~brow & ~circ]
hair = k & (im.mean(2) < 85) & ~circ & ((y > 1.76) | (z < 0.045)) & (y > 1.44) & ~((y < 1.60) & (z > -0.04))
ang = np.arctan2(x, -z - 0.02); w = ang * 17 + 1.6 * np.sin(y * 60 + ang * 2); st = (0.5 + 0.5 * np.sin(w)) ** 3 * 0.6 + (0.5 + 0.5 * np.sin(w * 2.7 + 1)) ** 4 * 0.4
im[hair] = im[hair] * 0.55 + (np.array([22, 17, 31]) + st[..., None] * np.array([30, 21, 46]))[hair] * 0.62
side = on & ~HD & ~AR & (ax > 0.092) & (y > 1.16) & (y < 1.425) & (z < 0.125) & (im.mean(2) > 24)                          # blotches on the bodice under the arms
im[side] = np.array([19.0, 16, 23]) * (0.9 + 0.2 * ((np.sin(ax * 310 + y * 90) * 0.5 + 0.5)[side]))[:, None]
bare = on & AR & (ax > 0.17) & (ax < 0.262); lum = im.mean(2); ok = bare & (lum > 150)                       # black smears along the bare upper arm:
fixa = bare & (lum < 140) & (y < 1.452)                                                                  # they take the arm's own colour, faded in at the glove
if ok.any(): im[fixa] = lerp(np.median(im[ok], 0)[None], im[fixa], (ax[fixa] - 0.245) / 0.017)
print(f"[morw] arm: {int(fixa.sum())} of {int(bare.sum())} texels, colour {np.median(im[ok], 0).round()}")
Image.fromarray(im.clip(0, 255).astype("uint8")).save(f, quality=94); print(f"[morw] hairline: {int(reg.sum())} texels, hair: {int(hair.sum())}")
