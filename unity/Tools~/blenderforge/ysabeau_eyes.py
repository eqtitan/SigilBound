"""Ysabeau's eyes and brows (pass 4g, runs last; geometry only, same 6 args as the other steps):

    python ysabeau_eyes.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

Real build 50519441013 (frames 009, 08): heavy-lidded, half-shut eyes and jagged spikes along the brows.
Causes, found on the mesh:
- The face's eye opening runs from y 1.650 to 1.660 and the upper lash band sits at 1.658-1.661, across the middle of a
  3.4 cm eyeball (1.639-1.673): only its lower half shows, under 8 mm of lid. The upper lid rim, the skin above it to the
  brow and the lash band are raised (up to LIFT at the middle of the eye, fading to nothing at the corners and at the brow)
  and kept in front of the eyeball.
- The brow ribbons cross the forehead surface: about half their vertices lie behind the skin, so the visible brow edge is
  a sawtooth of dark triangles. Every brow vertex is put CLEAR in front of the skin (ray cast along -z).
- Under each brow the face mesh has an open hole (a 12-edge loop, 5 x 2.7 cm) that the brow ribbon was meant to cover; where
  the ribbon dips behind the skin the hole shows the inside of the back hair: the dark spikes over the brows. The hole is
  closed with skin (ear-clipped in the front view, its own copies of the loop vertices with one forehead texel as UV).
- The eyeball's top pokes through the lid under the brow (pale specks): eyeball vertices that sit under skin are pushed
  behind it.
Only the face, eyeball, lash and brow vertices near the eyes move; the vertex count, UVs, skinning and faces are unchanged."""
import sys, os, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from collections import Counter, defaultdict
from ysabeau_hair import set_geometry, vertex_rows

LIFT = 0.0042        # m, upper lid rim and lash band at the eye's middle
CLEAR = 0.0012       # m, brow in front of the skin
SINK = 0.0010        # m, eyeball behind the skin


def ss(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def ray_z(T, xy):
    """Front-most z of triangles T (n,3,3) under each point xy (m,2) along -z; -inf where none."""
    out = np.full(len(xy), -np.inf)
    a, b, c = T[:, 0], T[:, 1], T[:, 2]
    d = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1]); ok = np.abs(d) > 1e-14
    a, b, c, d = a[ok], b[ok], c[ok], d[ok]
    for i, (x, y) in enumerate(xy):
        l1 = ((b[:, 1] - c[:, 1]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (y - c[:, 1])) / d
        l2 = ((c[:, 1] - a[:, 1]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (y - c[:, 1])) / d
        l3 = 1 - l1 - l2; m = (l1 >= -1e-9) & (l2 >= -1e-9) & (l3 >= -1e-9)
        if m.any(): out[i] = (l1 * a[:, 2] + l2 * b[:, 2] + l3 * c[:, 2])[m].max()
    return out


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    j, b = G.load(src); h = G.Hero(src); V = h.V.astype(float).copy(); F = h.F
    wid = G.weld(V); lab = G.components(F, wid)
    comps = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comps[c] = (v, V[v].min(0), V[v].max(0), int((lab == c).sum()))
    def pick(test):
        return [c for c, (v, lo, hi, n) in comps.items() if test(lo, hi, n)]
    face = pick(lambda lo, hi, n: n > 800 and lo[1] < 1.50 and hi[1] > 1.75 and hi[2] > 0.10 and lo[0] < -0.08 and hi[0] > 0.08)
    assert len(face) == 1, face; face = face[0]
    near = lambda lo, hi: abs(abs(lo[0] + hi[0]) / 2 - 0.037) < 0.012
    eyeb = pick(lambda lo, hi, n: n < 150 and near(lo, hi) and 1.636 < lo[1] < 1.642 and 1.670 < hi[1] < 1.676 and hi[2] > 0.065)
    lash = pick(lambda lo, hi, n: n < 150 and near(lo, hi) and 1.646 < lo[1] < 1.652 and 1.660 < hi[1] < 1.666)
    brow = pick(lambda lo, hi, n: n < 150 and near(lo, hi) and 1.666 < lo[1] < 1.672 and 1.684 < hi[1] < 1.690)
    assert len(eyeb) == 2 and len(lash) == 2 and len(brow) == 2, (eyeb, lash, brow)
    vset = lambda cs: np.unique(np.concatenate([comps[c][0] for c in cs]))
    fv, ev, lv, bv = comps[face][0], vset(eyeb), vset(lash), vset(brow)
    ax = lambda P: np.abs(P[:, 0])
    wx = lambda P: ss(0.014, 0.026, ax(P)) * (1 - ss(0.048, 0.062, ax(P)))
    # 1. upper lid: face vertices round the top of the opening, and the lash band
    P = V[fv]; m = (ax(P) > 0.010) & (ax(P) < 0.066) & (P[:, 1] > 1.652) & (P[:, 1] < 1.676) & (P[:, 2] > 0.045)
    wy = ss(1.6525, 1.6575, P[:, 1]) * (1 - ss(1.6615, 1.675, P[:, 1]))
    dy = np.where(m, LIFT * wx(P) * wy, 0.0)
    lid_v = fv[dy > 1e-5]; V[lid_v, 1] += dy[dy > 1e-5]
    V[lv, 1] += LIFT * wx(V[lv])
    # keep the raised lid and lash in front of the eyeball
    TE = V[F[np.isin(lab, eyeb)]]
    for vs, gap in ((lid_v, 0.0008), (lv, 0.0012)):
        ze = ray_z(TE, V[vs, :2]); push = np.isfinite(ze) & (V[vs, 2] < ze + gap) & (V[vs, 2] > ze - 0.003)   # not the band's own back, deep behind
        V[vs[push], 2] = ze[push] + gap
    # 2a. close the face's hole under each brow
    def loops(fc):
        Fw = wid[F[fc]]; e = Counter(); d = set()
        for a_, b_, c_ in Fw:
            for x_, y_ in ((a_, b_), (b_, c_), (c_, a_)): e[(min(x_, y_), max(x_, y_))] += 1; d.add((x_, y_))
        nxt = defaultdict(list)
        for (a_, b_), k in e.items():
            if k == 1: (nxt[b_].append(a_) if (a_, b_) in d else nxt[a_].append(b_))
        seen, out = set(), []
        for s0 in list(nxt):
            if s0 in seen: continue
            lp = [s0]; seen.add(s0); c_ = s0
            while True:
                n_ = [x_ for x_ in nxt[c_] if x_ not in seen]
                if not n_: break
                c_ = n_[0]; seen.add(c_); lp.append(c_)
            out.append(lp)
        return out
    rep = {}
    for i_, w_ in enumerate(wid): rep.setdefault(w_, i_)
    holes = []
    for lp in loops(np.nonzero(lab == face)[0]):
        Pl = V[[rep[w_] for w_ in lp]]; c_ = Pl.mean(0)
        if len(lp) >= 8 and 0.030 < abs(c_[0]) < 0.055 and 1.672 < c_[1] < 1.686 and c_[2] > 0.06: holes.append(lp)
    assert len(holes) == 2, [len(x) for x in holes]
    def earclip(xy):
        idx = list(range(len(xy))); area = 0.5 * sum(xy[i - 1, 0] * xy[i, 1] - xy[i, 0] * xy[i - 1, 1] for i in range(len(xy)))
        sg = 1 if area > 0 else -1; tris = []
        cr = lambda o, a_, b_: (a_[0] - o[0]) * (b_[1] - o[1]) - (a_[1] - o[1]) * (b_[0] - o[0])
        guard = 0
        while len(idx) > 3 and guard < 1000:
            guard += 1
            for k in range(len(idx)):
                i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
                if sg * cr(xy[i0], xy[i1], xy[i2]) <= 0: continue
                if any(sg * cr(xy[i0], xy[i1], xy[q]) > 0 and sg * cr(xy[i1], xy[i2], xy[q]) > 0 and sg * cr(xy[i2], xy[i0], xy[q]) > 0 for q in idx if q not in (i0, i1, i2)): continue
                tris.append((i0, i1, i2)); idx.pop(k); break
            else: break
        if len(idx) == 3: tris.append(tuple(idx))
        return tris
    fP = V[fv]; skin_row = fv[np.argmin(np.linalg.norm(fP - np.array([0.0, 1.700, fP[:, 2].max()]), axis=1) + 10 * (fP[:, 2] < 0.07))]
    new_rows, new_F = [], []
    nV0 = len(V)
    for lp in holes:
        rows = [rep[w_] for w_ in lp]; base = nV0 + len(new_rows); new_rows += rows
        for t in earclip(V[rows, :2]):
            a_, b_, c_ = (base + t[0], base + t[1], base + t[2])
            P3 = V[[rows[t[0]], rows[t[1]], rows[t[2]]]]
            if np.cross(P3[1] - P3[0], P3[2] - P3[0])[2] < 0: b_, c_ = c_, b_
            new_F.append((a_, b_, c_))
    new_rows = np.array(new_rows); new_F = np.array(new_F)
    V = np.r_[V, V[new_rows]]; F = np.r_[F, new_F]; lab = np.r_[lab, np.full(len(new_F), face)]
    # 2. brows in front of the skin
    TF = V[F[lab == face]]
    zf = ray_z(TF, V[bv, :2]); mb = np.isfinite(zf) & (V[bv, 2] < zf + CLEAR) & (zf < V[bv, 2] + 0.012)
    V[bv[mb], 2] = zf[mb] + CLEAR
    # 3. eyeball behind the skin where skin covers it (above the raised lid rim)
    TF = V[F[lab == face]]
    zf = ray_z(TF, V[ev, :2]); me = np.isfinite(zf) & (V[ev, 1] > 1.6635) & (V[ev, 2] > zf - SINK) & (zf > V[ev, 2] - 0.006)   # skin just over the eyeball, not the back of the head through the opening
    V[ev[me], 2] = zf[me] - SINK
    # welded duplicates move together (every change above was made per vertex row: copy each weld group's first row)
    moved = np.unique(np.r_[lid_v, lv, bv[mb], ev[me]])
    for w in np.unique(wid[moved]):
        rows = np.nonzero(wid == w)[0]; src_row = rows[np.isin(rows, moved)][0]; V[rows] = V[src_row]
    V[nV0:] = V[new_rows]
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    ai = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]["POSITION"]
    binb = bytearray(b); G.write_acc(binb, j, ai, V[:nV0].astype(np.float32)); raw = vertex_rows(j, binb)
    UV2 = np.r_[h.UV, np.repeat(h.UV[skin_row][None], len(new_rows), 0)]
    b2 = set_geometry(j, binb, V, np.r_[h.N, h.N[new_rows]], UV2, np.r_[h.J, h.J[new_rows]], np.r_[h.W, h.W[new_rows]], F, (), raw)
    G.save(dst, j, b2)
    for s_, d_ in ((src_alb, dst_alb), (src_ao, dst_ao)): shutil.copyfile(s_, d_)
    for ext in ("_normal.jpg", "_glow.png"):
        if os.path.exists(src[:-4] + ext): shutil.copyfile(src[:-4] + ext, dst[:-4] + ext)
    d = np.linalg.norm(V[:nV0] - h.V, axis=1)
    print(f"[eyes] lid {len(lid_v)} verts up to {dy.max()*1000:.1f} mm; lash {len(lv)}; brow {int(mb.sum())}/{len(bv)} brought out; "
          f"eyeball {int(me.sum())}/{len(ev)} sunk; moved {int((d > 1e-7).sum())} rows, max {d.max()*1000:.1f} mm; brow holes {[len(x) for x in holes]} closed with {len(new_F)} faces")


if __name__ == "__main__":
    main()
