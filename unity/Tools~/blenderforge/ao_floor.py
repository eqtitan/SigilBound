"""Lifts the darkest texels of a hero's baked AO map to a floor.
bake-maps.mjs bakes AO in the bind pose. A hero built from solid pieces (Obrecht's stones: stone_joints.py) has each limb
stone's cupped end and the top of each shoulder stone sunk inside its neighbour there, so those texels bake near black.
Once he moves, those surfaces show, and in the real build (48857772484) they read as black slabs on his shoulders, open
rings round his shins and open cuffs at his joints. Above the floor the bake is kept as it is.
    python ao_floor.py SB_Hero_<id>_HD_ao.jpg FLOOR      (FLOOR 0-255; Obrecht 150)
    python ao_floor.py SB_Hero_<id>_HD_ao.jpg FLOOR --hero ID --regions "shoulder,upper arm" --region-floor N
        also lifts every texel of those regions' faces to N. Obrecht pass 2 (real build 48929082354, L329): hull_fill pushed
        the shoulder and upper-arm stones out, so their once-hidden inner faces now show under a raised arm, still baked at
        the floor, and read as a dark pocket.
Writes the JPEG in place with the "sb-tex-v1" comment that compress-textures.py and ApkSizeTests expect.
"""
import sys, numpy as np
from PIL import Image
args = sys.argv[1:]
def opt(k):
    if k in args: i = args.index(k); v = args[i + 1]; del args[i:i + 2]; return v
hero, regions, rfloor = opt("--hero"), opt("--regions"), opt("--region-floor")
p, floor = args[0], int(args[1])
a = np.asarray(Image.open(p).convert("L")).astype(np.int32)
low = (a < floor).mean()
if hero and regions and rfloor:
    import os
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models"))
    import black_fill as bf
    from normal_fix import region
    P, UV, F, J, Wt, names = bf.load(hero)
    reg = np.array([region(names[int(J[v, Wt[v].argmax()])]) for v in F[:, 0]])
    H, W = a.shape; mask = np.zeros((H, W), bool)
    for t in np.where(np.isin(reg, regions.split(",")))[0]:
        uv = UV[F[t]] * [W, H]; x0, y0 = np.floor(uv.min(0)).astype(int) - 1; x1, y1 = np.ceil(uv.max(0)).astype(int) + 1
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, W)), np.arange(max(y0, 0), min(y1, H)))
        q = np.stack([xs.ravel() + 0.5, ys.ravel() + 0.5], 1)
        T = np.array([[uv[0, 0] - uv[2, 0], uv[1, 0] - uv[2, 0]], [uv[0, 1] - uv[2, 1], uv[1, 1] - uv[2, 1]]])
        if abs(np.linalg.det(T)) < 1e-9: continue
        l = np.linalg.solve(T, (q - uv[2]).T).T; b = np.c_[l, 1 - l.sum(1)]
        ok = (b > -0.6 / max(1, np.abs(T).max())).all(1)
        mask[ys.ravel()[ok], xs.ravel()[ok]] = True
    rf = int(rfloor); print(f"[ao_floor] {regions}: {(mask & (a < rf)).sum()} texels lifted to {rf}")
    a = np.where(mask, np.maximum(a, rf), a)
Image.fromarray(np.maximum(a, floor).astype(np.uint8)).save(p, quality=90, comment=b"sb-tex-v1")
print(f"[ao_floor] {p}: {low * 100:.1f}% of texels lifted to {floor}")
