"""Ysabeau body pass 13 (after ysabeau_neckcalm.py): her face chart's UV rect holds her face and nothing else.

HeroModels.SoftShadeOf lifts a share of the sun's shadow inside one UV rect (shader _SoftShadeRect, L493). Her face island
fills RECT, but small boot islands sat in the empty corners of that box. Each such island moves, whole, to free atlas space
outside both this rect and her calm rect, by a multiple of 4 albedo texels, and its texels are copied in all four maps, so
every triangle samples what it sampled before. No vertex, normal or weight changes.

usage: python ysabeau_faceclear.py HERO.glb albedo ao normal glow"""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like

RECT = (0.0, 0.755, 0.165, 0.97)      # glTF UV: the row for HeroModels.SoftShadeOf
PAD = 3


def main():
    glb, p_alb, p_ao, p_nrm, p_glow = sys.argv[1:6]
    j, b = G.load(glb); h = G.Hero(glb); ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_neckcalm"), "run ysabeau_neckcalm.py first"
    assert not ex.get("ysabeau_faceclear"), "this GLB already has this pass"
    calm = ex["ysabeau_calm_rect"]; V = h.V.astype(float); F = h.F; UV = h.UV.astype(float).copy(); n = len(V)
    jn = list(h.jnames); dom = np.array([jn[h.J[i][np.argmax(h.W[i])]] for i in range(n)]); wing = np.array([d.startswith(("sb_3", "sb_7")) for d in dom])
    hi = [i for i, m in enumerate(jn) if m in ("Head", "neck_01")]; hw = np.where(np.isin(h.J, hi), h.W, 0).sum(1)
    isl = G.components(F, G.weld(np.c_[UV, np.zeros(n)], tol=1e-6))                     # UV islands
    px = UV * 1024; r = np.array(RECT) * 1024
    inside = lambda p: (p[:, 0] >= r[0]) & (p[:, 0] <= r[2]) & (p[:, 1] >= r[1]) & (p[:, 1] <= r[3])
    move = [c for c in np.unique(isl) if inside(px[np.unique(F[isl == c])]).any() and hw[np.unique(F[isl == c])].mean() < 0.5]
    used = np.zeros((1024, 1024), bool); tp = px[F]; lo = np.floor(tp.min(1)).astype(int) - 4; hi_ = np.ceil(tp.max(1)).astype(int) + 4
    for a, c in zip(lo, hi_): used[max(a[1], 0):c[1] + 1, max(a[0], 0):c[0] + 1] = True
    used[int(r[1]) - 4:int(r[3]) + 5, max(int(r[0]) - 4, 0):int(r[2]) + 5] = True          # not back into this rect
    used[int(calm[1] * 1024) - 4:int(calm[3] * 1024) + 5, max(int(calm[0] * 1024) - 4, 0):int(calm[2] * 1024) + 5] = True   # nor into the calm rect
    maps = [(p, Image.open(p)) for p in (p_alb, p_ao, p_nrm, p_glow)]; arrs = [np.asarray(im).astype(float).copy() for _, im in maps]
    src = [a.copy() for a in arrs]; chs = [np.zeros(a.shape[:2], bool) for a in arrs]; moved = []
    for c in move:
        vs = np.unique(F[isl == c]); assert not wing[vs].any()
        a0 = (np.floor(px[vs].min(0)).astype(int) - PAD) // 4 * 4; a1 = -((-(np.ceil(px[vs].max(0)).astype(int) + PAD + 1)) // 4) * 4; w, hgt = a1 - a0
        spot = None
        for y in range(4, 1024 - hgt - 4, 4):
            for x in range(4, 1024 - w - 4, 4):
                if not used[y:y + hgt, x:x + w].any(): spot = (x, y); break
            if spot: break
        assert spot, "no free atlas space"
        d = np.array(spot) - a0; used[spot[1] - 4:spot[1] + hgt + 4, spot[0] - 4:spot[0] + w + 4] = True
        for k, a in enumerate(arrs):
            s = a.shape[0] / 1024.0; q = lambda v: int(round(v * s)); assert abs(d[0] * s - round(d[0] * s)) < 1e-9 and abs(d[1] * s - round(d[1] * s)) < 1e-9
            a[q(spot[1]):q(spot[1] + hgt), q(spot[0]):q(spot[0] + w)] = src[k][q(a0[1]):q(a1[1]), q(a0[0]):q(a1[0])]; chs[k][q(spot[1]):q(spot[1] + hgt), q(spot[0]):q(spot[0] + w)] = True
        UV[vs] += d / 1024.0; moved.append((int(c), len(vs), a0.tolist(), list(spot)))
    for (p, im), a, ch in zip(maps, arrs, chs):
        if p.lower().endswith((".jpg", ".jpeg")): save_like(im, a, ch, p)
        else: Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), im.mode).save(p)
    px = UV * 1024; i = inside(px); cross = (lambda q: (q > 0) & (q < 3))(i[F].sum(1)).sum()
    print(f"[faceclear] {len(moved)} islands moved out of the face rect: " + "; ".join(f"{m[1]} vertices {m[2]} -> {m[3]}" for m in moved))
    print(f"[faceclear] rect {RECT}: {int(i.sum())} vertices, {int((i & (hw < 0.05)).sum())} not on the head or neck bone, {int(cross)} triangles cross its edge")
    assert cross == 0 and (i & (hw < 0.05)).sum() == 0
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_faceclear"] = 1; e["ysabeau_soft_rect"] = list(RECT)
    out = G.set_geometry(j, b, h.V, h.N, UV.astype(h.UV.dtype), h.J, h.W, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
