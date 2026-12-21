"""Ysabeau body pass 12, item 3 (after ysabeau_handskin.py): the teal neckband under her collar ends in a straight line.

Real build 50793245030: a ragged saw-tooth lower edge under the collar at the throat and the nape. The neckband is the old
jerkin's neck ring, re-coloured teal triangle by triangle in pass 11, so its lower edge follows the mesh's zig-zag triangle
edges: teeth 1.5-2 cm deep (y 1.477-1.498) that hang below the collar's foot. Here the band is cut level at CUT_Y: the
band's triangles that cross the line are split along it (their neighbours on the jerkin get the same new edge points, so
there is no T-junction), and everything below the line goes back to leather, drawn from the chest chart (planar in x and y
there; in front it continues the painted V, elsewhere x is held clear of the V so it is plain leather). No vertex moves; new
vertices lie on existing edges with the edge's weights interpolated.

usage: python ysabeau_collartrim.py HERO.glb"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_facetrim import unit

CUT_Y = 1.497                 # the top of the chest V's paint: the band ends where the V begins
CHEST_SC, CX, X_CLEAR = 420.0, 0.135, 0.080


def main():
    glb = sys.argv[1]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_handskin"), "run ysabeau_handskin.py first"
    assert not ex.get("ysabeau_collartrim"), "this GLB already has this pass"
    V = h.V.astype(float); N = unit(h.N.astype(float)); UV = h.UV.astype(float); F = h.F; J = h.J; Wt = h.W.astype(float); nv0 = len(V)
    jn = list(h.jnames); dom = np.array([jn[J[i][np.argmax(Wt[i])]] for i in range(nv0)])
    wingv = np.array([d.startswith("sb_3") or d.startswith("sb_7") for d in dom])
    Wd = H = 1024
    wid = G.weld(V); lab = G.components(F, wid); WF = wid[F]; comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    tunic = [c for c, (l, m, n) in comp.items() if n > 1200 and l[1] < 1.05 and m[1] > 1.5 and m[0] - l[0] < 0.5]; assert len(tunic) == 1
    tf = lab == tunic[0]
    uvp = UV[F] * [Wd, H]; point = (uvp.max(1) - uvp.min(1)).max(1) < 1e-6
    ring = tf & point; assert 100 < ring.sum() < 400, int(ring.sum())
    sw = np.unique(np.round(uvp[ring, 0]), axis=0); assert len(sw) == 1, sw

    # the chest chart's offsets, read back from the model: px = ox + (x + CX) * SC, py = oy - y * SC
    tv = np.unique(F[tf & ~point]); rx = UV[tv, 0] * Wd - (V[tv, 0] + CX) * CHEST_SC; ry = UV[tv, 1] * H + V[tv, 1] * CHEST_SC
    key = np.round(rx / 4) * 100000 + np.round(ry / 4); uk, ck = np.unique(key, return_counts=True); m = key == uk[np.argmax(ck)]   # moves are multiples of 4
    ox, oy = float(np.median(rx[m])), float(np.median(ry[m])); m = (np.abs(rx - ox) < 0.05) & (np.abs(ry - oy) < 0.05)
    assert m.sum() > 300, "chest chart not found"
    def chart_uv(p, front):
        x = p[0] if front else np.sign(p[0] if p[0] != 0 else 1.0) * np.clip(abs(p[0]), X_CLEAR, CX - 0.01)
        return np.array([(ox + (x + CX) * CHEST_SC) / Wd, (oy - p[1] * CHEST_SC) / H])

    newV, newN, newUV, newJ, newW = [], [], [], [], []
    def add(p, n, uv, jj, ww):
        newV.append(p); newN.append(n); newUV.append(uv); newJ.append(jj); newW.append(ww); return nv0 + len(newV) - 1
    def mix(a, bb, t):
        """position, normal, joints, weights of the point t along the edge a -> bb"""
        d = {}
        for v, s in ((a, 1 - t), (bb, t)):
            for k in range(4):
                if Wt[v, k] > 0: d[int(J[v, k])] = d.get(int(J[v, k]), 0.0) + s * Wt[v, k]
        top = sorted(d.items(), key=lambda kv: -kv[1])[:4]; jj = np.zeros(4, J.dtype); ww = np.zeros(4)
        for i, (k, w) in enumerate(top): jj[i] = k; ww[i] = w
        return V[a] * (1 - t) + V[bb] * t, unit((N[a] * (1 - t) + N[bb] * t)[None])[0], jj, ww / ww.sum()

    g = V[:, 1] - CUT_Y; EPS = 2e-4
    side = np.where(g > EPS, 1, np.where(g < -EPS, -1, 0))
    rf = np.nonzero(ring)[0]; fs_side = side[F]
    cut_edges = {}                                                   # welded edge -> t measured from the lower welded id
    for f in rf:
        for k in range(3):
            a, c = F[f, k], F[f, (k + 1) % 3]
            if side[a] * side[c] < 0:
                key = (min(wid[a], wid[c]), max(wid[a], wid[c])); cut_edges[key] = True
    fn = unit(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]))
    drop = np.zeros(len(F), bool); newF = []; n_low = n_split = n_fan = 0
    copies = {}
    def low_copy(v, front):                                          # a band vertex that goes back to leather: its own copy on the chart
        key = (int(v), bool(front))
        if key not in copies: copies[key] = add(V[v], N[v], chart_uv(V[v], front), J[v], Wt[v])
        return copies[key]
    for f in rf:
        s = fs_side[f]; front = bool(fn[f, 2] > 0.12 and V[F[f], 2].min() > 0.0)
        if (s >= 0).all(): continue
        drop[f] = True
        if (s <= 0).all():
            newF.append([low_copy(v, front) for v in F[f]]); n_low += 1; continue
        up, dn = [], []                                              # polygons above (band) and below (leather), in winding order
        for k in range(3):
            a, c = F[f, k], F[f, (k + 1) % 3]
            if side[a] >= 0: up.append(int(a))
            if side[a] <= 0: dn.append(low_copy(a, front))
            if side[a] * side[c] < 0:
                t = g[a] / (g[a] - g[c]); p, n, jj, ww = mix(a, c, t)
                up.append(add(p, n, UV[a] if side[a] > 0 else UV[c], jj, ww)); dn.append(add(p, n, chart_uv(p, front), jj, ww))
        for poly in (up, dn):
            for i in range(1, len(poly) - 1): newF.append([poly[0], poly[i], poly[i + 1]])
        n_split += 1
    # the band's neighbours on the jerkin take the same edge points
    for f in np.nonzero(tf & ~ring)[0]:
        ks = [k for k in range(3) if (min(WF[f, k], WF[f, (k + 1) % 3]), max(WF[f, k], WF[f, (k + 1) % 3])) in cut_edges]
        if not ks: continue
        drop[f] = True; poly = []
        for k in range(3):
            a, c = F[f, k], F[f, (k + 1) % 3]; poly.append(int(a))
            if k in ks:
                t = g[a] / (g[a] - g[c]); p, n, jj, ww = mix(a, c, t); poly.append(add(p, n, UV[a] * (1 - t) + UV[c] * t, jj, ww))
        start = next(i for i, v in enumerate(poly) if v >= nv0)          # fan from an inserted point: no triangle lies along the split edge
        poly = poly[start:] + poly[:start]
        for i in range(1, len(poly) - 1): newF.append([poly[0], poly[i], poly[i + 1]])
        n_fan += 1

    V2 = np.vstack([h.V, np.array(newV, h.V.dtype)]); N2 = np.vstack([h.N, np.array(newN, h.N.dtype)]); UV2 = np.vstack([h.UV, np.array(newUV, h.UV.dtype)])
    J2 = np.vstack([h.J, np.array(newJ, h.J.dtype)]); W2 = np.vstack([h.W, np.array(newW, h.W.dtype)])
    newF = np.array(newF, F.dtype); tiny = np.linalg.norm(np.cross(np.array(newV)[newF[:, 1] - nv0] - np.array(newV)[newF[:, 0] - nv0], np.array(newV)[newF[:, 2] - nv0] - np.array(newV)[newF[:, 0] - nv0]), axis=1) / 2 < 1e-10 if False else np.zeros(len(newF), bool)
    F2 = np.vstack([F[~drop], newF])
    # checks: same surface (area), no degenerate triangle, wings as they were
    area = lambda Vx, Fx: np.linalg.norm(np.cross(Vx[Fx[:, 1]] - Vx[Fx[:, 0]], Vx[Fx[:, 2]] - Vx[Fx[:, 0]]), axis=1) / 2
    a0, a1 = area(V, F).sum(), area(V2.astype(float), F2).sum(); assert abs(a0 - a1) < 1e-6, (a0, a1)
    ar2 = area(V2.astype(float), F2); keepf = ar2 > 1e-10; keepf[:len(F) - int(drop.sum())] = True; n_tiny = int((~keepf).sum()); F2 = F2[keepf]
    assert not wingv[F[drop]].any()
    kept = np.nonzero(ring & ~drop)[0]; lowest = min(V[F[kept]][..., 1].min(), CUT_Y)
    print(f"[collartrim] neckband {int(ring.sum())} triangles: {n_low} whole and {n_split} split ones go back to leather below y {CUT_Y}; {n_fan} jerkin neighbours re-fanned; "
          f"band's lowest point now {lowest:.4f}; {n_tiny} zero-area pieces dropped; triangles {len(F)} -> {len(F2)}, vertices {nv0} -> {len(V2)}; chart offsets ({ox}, {oy})")
    assert lowest > CUT_Y - 3e-4
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_collartrim"] = 1
    out = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2); G.save(glb, j, out)


if __name__ == "__main__":
    main()
