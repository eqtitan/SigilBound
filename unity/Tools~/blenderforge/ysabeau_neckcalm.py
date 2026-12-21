"""Ysabeau body pass 12, item 3b (after ysabeau_hairhem.py): no thin pale line across her neck.

Real build 50793245030, head shots: a thin pale line from under the ear to under the chin, and pale streaks down the side of
the neck. Both are the edge light and rim on faces seen edge-on: the sides of the neck column, and the narrow strip of
the head's faces just under the jawline. Leaning their normals down did not help (tried: the rim does not depend on the
sun, and it left a dark patch), so they go where every other edge-on part of her went, into the calm rect:
  1. the neck's flat skin swatch moves to a free 16x16 block inside the calm rect (all four maps);
  2. the head's triangles under the jawline whose texture is plain skin (every sample within SKIN_TOL of the swatch) are
     mapped to that block too; vertices they share with textured triangles are doubled (same place, normal, weights).
No vertex moves and no normal changes; the lips, nose, chin front and anything with painted detail stay as they are.

usage: python ysabeau_neckcalm.py HERO.glb albedo ao normal glow"""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import unit

BLOCK, SKIN_TOL = 16, 16
JAW_Y, JAW_SLOPE = 1.60, 0.45      # under the jaw: y below JAW_Y - JAW_SLOPE * z, which leaves the lips, nose and chin front alone


def main():
    glb, p_alb, p_ao, p_nrm, p_glow = sys.argv[1:6]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_hairhem"), "run ysabeau_hairhem.py first"
    assert not ex.get("ysabeau_neckcalm"), "this GLB already has this pass"
    rect = ex["ysabeau_calm_rect"]
    V = h.V.astype(float); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F
    jn = list(h.jnames); dom = np.array([jn[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
    wingv = np.array([d.startswith(("sb_3", "sb_7")) for d in dom])
    wid = G.weld(V); lab = G.components(F, wid); comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    uvp = UV[F] * 1024; point = (uvp.max(1) - uvp.min(1)).max(1) < 1e-6
    fil = [c for c, (l, m, n) in comp.items() if l[1] > 1.40 and m[1] < 1.56 and 300 < n < 420 and abs(l[0]) < 0.12 and point[lab == c].all()]
    assert len(fil) == 1, fil
    sw = np.median(uvp[lab == fil[0], 0], axis=0); on = (np.abs(uvp - sw).max((1, 2)) < 1.5)
    assert on[lab == fil[0]].all() and not wingv[F[on]].any()

    # a free block in the calm rect: no triangle's texel box (grown by 4) touches it
    x0, x1 = int(np.ceil(rect[0] * 1024)), int(np.floor(rect[2] * 1024)); y0, y1 = int(np.ceil(rect[1] * 1024)), int(np.floor(rect[3] * 1024))
    used = np.zeros((1024, 1024), bool); lo = np.floor(uvp.min(1)).astype(int) - 4; hi = np.ceil(uvp.max(1)).astype(int) + 4
    for a, c in zip(lo, hi): used[max(a[1], 0):c[1] + 1, max(a[0], 0):c[0] + 1] = True
    spot = None
    for by in range((y0 + 15) // 16 * 16 + 16, y1 - 2 * BLOCK, 16):
        for bx in range((x0 + 15) // 16 * 16 + 16, x1 - 2 * BLOCK, 16):
            if not used[by:by + BLOCK, bx:bx + BLOCK].any(): spot = (bx, by); break
        if spot: break
    assert spot, "no free block in the calm rect"
    bx, by = spot
    for path, size in ((p_alb, 1024), (p_ao, 256), (p_nrm, 768), (p_glow, 512)):
        im = Image.open(path); arr = np.asarray(im).astype(float).copy(); s = size / 1024.0; assert arr.shape[0] == size
        val = arr[int(sw[1] * s), int(sw[0] * s)].copy(); ch = np.zeros(arr.shape[:2], bool)
        ya, yb, xa, xb = int(by * s), int((by + BLOCK) * s), int(bx * s), int((bx + BLOCK) * s)
        arr[ya:yb, xa:xb] = val; ch[ya:yb, xa:xb] = True
        if path.lower().endswith((".jpg", ".jpeg")): save_like(im, arr, ch, path)
        else: Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), im.mode).save(path)
        if size == 1024: skin = val
    # the head's plain-skin triangles under the jawline join the neck on that block
    head = [c for c, (l, m, n) in comp.items() if 1000 < n < 1400 and m[1] > 1.75 and l[1] > 1.45 and m[0] - l[0] < 0.2]
    assert len(head) == 1, head
    alb = np.asarray(Image.open(p_alb).convert("RGB")).astype(float)
    under = (JAW_Y - JAW_SLOPE * V[F][..., 2] - V[F][..., 1] > 0).all(1) & (lab == head[0]) & ~on
    smp = np.concatenate([uvp, uvp.mean(1, keepdims=True), (uvp + uvp[:, [1, 2, 0]]) / 2], axis=1)          # corners, centre, edge midpoints
    px = np.clip(smp.astype(int), 0, 1023); tex = alb[px[..., 1], px[..., 0]]
    plain = (np.abs(tex - skin).max((1, 2)) <= SKIN_TOL)
    jaw = under & plain; sel = on | jaw
    F2 = F.copy(); vs = np.unique(F[sel]); shared = vs[np.isin(vs, F[~sel])]
    remap = {int(v): len(V) + i for i, v in enumerate(shared)}
    for f in np.nonzero(sel)[0]: F2[f] = [remap.get(int(v), int(v)) for v in F[f]]
    cat = lambda A: np.vstack([A, A[shared]])
    V2, N2, UV2, J2, W2 = cat(h.V), cat(h.N), cat(UV.astype(h.UV.dtype)), cat(h.J), cat(h.W)
    UV2[np.unique(F2[sel])] = [(bx + BLOCK / 2) / 1024.0, (by + BLOCK / 2) / 1024.0]
    assert not wingv[F[sel]].any() and not np.isin(F2[~sel], F2[sel]).any()
    print(f"[neckcalm] neck swatch ({sw[0]:.0f},{sw[1]:.0f}) skin {np.round(skin).astype(int).tolist()} -> block ({bx},{by}) in the calm rect: {int(on.sum())} neck triangles and "
          f"{int(jaw.sum())} plain-skin triangles under the jaw ({int(under.sum()) - int(jaw.sum())} textured ones there stay); {len(shared)} seam vertices doubled, vertices {len(V)} -> {len(V2)}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_neckcalm"] = 1
    out = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2); G.save(glb, j, out)


if __name__ == "__main__":
    main()
