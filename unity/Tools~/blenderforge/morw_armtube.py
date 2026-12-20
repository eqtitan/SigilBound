"""morw_armtube.py - Morwenna's upper arms get a new skin part (arm rebuild, after her polish pass).
The top half of each upper arm's skin is crumpled: about a third of its faces point in toward the bone and the radius runs
8-50 mm round an arm whose clean part above the glove is about 36 mm. Where it meets that clean part it draws a ledge (the
armband line, the stepped outline and the crease in the real builds). Smoothing, radius evening and projection all failed
(black flipped patches, L423): the faces are tangled, so moving points can't fix them.
This removes that strip of skin (the faces of the upper-arm skin between bone positions T0 and T1, a ring-shaped strip
with one edge loop at the shoulder and one in the clean tube) and builds a new tube between the two loops:
  - rings round an axis fitted to the arm skin, radius and height per angle blended smoothly (smoothstep) from the top
    loop's to the bottom loop's (each loop's profile smoothed to a few harmonics, so the spikes' edge doesn't ripple
    through the tube); the outermost rings are zipped to the loops' own vertices (the bottom loop stays put, the jagged
    top loop may move up to LOOPCAP), and the new vertices are relaxed;
  - new vertices are appended (her sparse face morph targets index the old vertices, so none is removed; the removed
    faces' vertices stay unused); UVs in the plain skin patch; skin weights blended along the tube from the top loop's to
    the bottom loop's (so the zips move with both edges); winding taken from the kept neighbours; normals from the new
    surface.
    python morw_armtube.py DIR [T0 T1]   (DIR holds SB_Hero_morwenna_HD.glb and its albedo; in place)"""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G

SKINLUM = 150     # albedo brightness of skin
SEG = 40          # tube segments round the arm
RING = 0.008      # ring spacing along the arm (m)
HARM = 3          # harmonics kept in each loop's profile
SMOOTH = 40       # Taubin passes over the new vertices
LOOPCAP = 0.008   # largest move of a top-loop vertex (m)
WSMOOTH = 6       # passes smoothing the new skin weights round each ring


def loop_order(bd):
    adj = {}
    for x, y in bd: adj.setdefault(int(x), []).append(int(y)); adj.setdefault(int(y), []).append(int(x))
    seen, loops = set(), []
    for st in adj:
        if st in seen: continue
        lp = [st]; seen.add(st); prev, cur = None, st
        while True:
            nx = [v for v in adj[cur] if v != prev and v not in seen]
            if not nx: break
            prev, cur = cur, nx[0]; lp.append(cur); seen.add(cur)
        loops.append(lp)
    return loops


def profile(th, val):
    """least-squares low-harmonic fit of val(theta), returned as a function"""
    cols = [np.ones_like(th)] + [f(k * th) for k in range(1, HARM + 1) for f in (np.cos, np.sin)]
    c, *_ = np.linalg.lstsq(np.stack(cols, 1), val, rcond=None)
    return lambda x: np.stack([np.ones_like(x)] + [f(k * x) for k in range(1, HARM + 1) for f in (np.cos, np.sin)], 1) @ c


def zipper(loop_ids, loop_th, ring_ids, ring_th):
    """triangles between a closed loop and a closed ring, both ordered by increasing (unwrapped) angle"""
    def unwrap(t0, th):
        return np.unwrap(th - t0) + t0
    a_th = unwrap(loop_th[0], loop_th); start = int(np.argmin(np.abs(np.angle(np.exp(1j * (ring_th - loop_th[0]))))))
    ring_ids = list(np.roll(ring_ids, -start)); b_th = unwrap(loop_th[0], np.roll(ring_th, -start))
    if b_th[0] > a_th[0] + np.pi: b_th -= 2 * np.pi
    A = list(loop_ids) + [loop_ids[0]]; At = list(a_th) + [a_th[0] + 2 * np.pi]
    B = list(ring_ids) + [ring_ids[0]]; Bt = list(b_th) + [b_th[0] + 2 * np.pi]
    i = k = 0; tris = []
    while i < len(A) - 1 or k < len(B) - 1:
        if k >= len(B) - 1 or (i < len(A) - 1 and At[i + 1] <= Bt[k + 1]):
            tris.append((A[i], A[i + 1], B[k])); i += 1
        else:
            tris.append((A[i], B[k + 1], B[k])); k += 1
    return tris


def main(d, T0=0.18, T1=0.55):
    path = os.path.join(d, "SB_Hero_morwenna_HD.glb"); h = G.Hero(path); j, b = G.load(path)
    V, N, UV, F, J, W = h.V.copy(), h.N.copy(), h.UV.copy(), h.F.copy(), h.J.copy(), h.W.copy()
    A = np.asarray(Image.open(os.path.join(d, "SB_Hero_morwenna_HD_albedo.jpg")).convert("RGB")).astype(float); hh, ww = A.shape[:2]
    cen = UV[F].mean(1); lum = A[np.clip((cen[:, 1] * hh).astype(int), 0, hh - 1), np.clip((cen[:, 0] * ww).astype(int), 0, ww - 1)].mean(1)
    dom = h.J[np.arange(len(h.J)), h.W.argmax(1)]
    _, pid = np.unique(np.round(V, 5), axis=0, return_inverse=True); pid = pid.ravel(); PF = pid[F]; n = pid.max() + 1
    P = np.zeros((n, 3)); P[pid] = V
    rep = np.zeros(n, int); rep[pid] = np.arange(len(V))   # one vertex per position (the loops' vertices are used as they are)
    bind = lambda nm: np.linalg.inv(h.IBM[h.jnames.index(nm)])[:3, 3]
    ua_ = [h.jnames.index("upperarm_l"), h.jnames.index("upperarm_r")]
    armall = np.isin(dom[F], ua_).sum(1) >= 2
    pc = np.median(cen[armall & (lum > SKINLUM)], 0)   # the plain skin patch's centre
    toploops = []
    keep = np.ones(len(F), bool); newV, newN, newUV, newJ, newW, newF = [], [], [], [], [], []
    for s in "lr":
        ua, la = bind("upperarm_" + s), bind("lowerarm_" + s); L = np.linalg.norm(la - ua)
        k = [h.jnames.index("upperarm_" + s), h.jnames.index("lowerarm_" + s)]
        skin = (np.isin(dom[F], k).sum(1) >= 2) & (lum > SKINLUM)
        cs = V[F[skin]].mean(1); a = cs.mean(0); _, _, vt = np.linalg.svd(cs - a); u = vt[0] * np.sign(vt[0] @ (la - ua)); a = a - u * ((a - ua) @ u)
        ref = np.cross(u, [0, 0, 1.0]); ref /= np.linalg.norm(ref); ref2 = np.cross(u, ref)
        cyl = lambda X: (((X - a) @ u) / L, np.arctan2((X - a) @ ref2, (X - a) @ ref),
                         np.linalg.norm((X - a) - np.outer((X - a) @ u, u), axis=1))
        t_f = ((P[PF].mean(1) - a) @ u) / L
        R = skin & (t_f >= T0) & (t_f <= T1)
        # keep only the strip's main piece (one ring-shaped surface); small cut-off pieces stay as they are
        fidx = np.where(R)[0]; par = {int(f): int(f) for f in fidx}
        def find(x):
            while par[x] != x: par[x] = par[par[x]]; x = par[x]
            return x
        e2f = {}
        for f in fidx:
            for e in ((PF[f, 0], PF[f, 1]), (PF[f, 1], PF[f, 2]), (PF[f, 2], PF[f, 0])):
                key = (min(e), max(e))
                if key in e2f: par[find(int(f))] = find(e2f[key])
                else: e2f[key] = int(f)
        roots = np.array([find(int(f)) for f in fidx]); big = np.bincount(np.unique(roots, return_inverse=True)[1]).argmax()
        main_piece = fidx[np.unique(roots, return_inverse=True)[1] == big]
        E = np.sort(np.vstack([PF[main_piece][:, [0, 1]], PF[main_piece][:, [1, 2]], PF[main_piece][:, [2, 0]]]), 1)
        ue, c = np.unique(E, axis=0, return_counts=True); loops = loop_order(ue[c == 1])
        if len(loops) != 2: sys.exit(f"[morw_armtube] {s}: the strip has {len(loops)} edge loops, expected 2 (try other T0/T1)")
        loops.sort(key=lambda lp: cyl(P[lp])[0].mean())
        top, bot = loops; toploops += list(top)
        keep[main_piece] = False
        # per loop: angle order, profile fits
        info = []
        for lp in (top, bot):
            tt, th, rr = cyl(P[lp])
            if np.unwrap(th)[-1] < np.unwrap(th)[0]: lp = lp[::-1]; tt, th, rr = cyl(P[lp])
            info.append((lp, tt, th, profile(th, tt), profile(th, rr)))
        (ltop, _, thtop, ftt, frt), (lbot, _, thbot, fbt, frb) = info
        span = (fbt(np.array([0.0])) - ftt(np.array([0.0])))[0] * L
        M = max(3, int(round(span / RING)))
        ang = np.linspace(-np.pi, np.pi, SEG, endpoint=False)
        tt0, tt1, rr0, rr1 = ftt(ang), fbt(ang), frt(ang), frb(ang)
        # weights: each ring blends the top loop's and the bottom loop's (the loop vertex nearest in angle), so the new skin
        # moves continuously with both edges it is zipped to (copying one nearby old vertex's weights tore the zips, L423)
        nj = int(J.max()) + 1
        def loopw(lp, th):
            # dense per-angle weights from the loop vertex nearest in angle, then smoothed round the ring (WSMOOTH passes)
            # so no column of the tube jumps to a different bone mix than its neighbours
            q = np.angle(np.exp(1j * (th[None, :] - ang[:, None]))); v = np.array([rep[p] for p in lp])[np.abs(q).argmin(1)]
            D = np.zeros((SEG, nj)); np.add.at(D, (np.repeat(np.arange(SEG), J.shape[1]), J[v].ravel()), W[v].ravel())
            for _ in range(WSMOOTH): D = 0.5 * D + 0.25 * (np.roll(D, 1, 0) + np.roll(D, -1, 0))
            return D
        Dt, Db = loopw(ltop, thtop), loopw(lbot, thbot)
        def blend(x):
            D = Dt * (1 - x) + Db * x; jj = np.argsort(-D, 1)[:, :4]; ww = np.take_along_axis(D, jj, 1)
            ww = ww / np.maximum(ww.sum(1, keepdims=True), 1e-9)
            return jj.astype(J.dtype), ww
        base = len(V) + sum(len(x) for x in newV); rings = []
        for i in range(1, M):
            x = i / M; sm = x * x * (3 - 2 * x)
            tt = tt0 + (tt1 - tt0) * x; rr = rr0 + (rr1 - rr0) * sm
            X = a + np.outer(tt * L, u) + (np.outer(np.cos(ang), ref) + np.outer(np.sin(ang), ref2)) * rr[:, None]
            ids = base + len(rings) * SEG + np.arange(SEG); rings.append(ids)
            newV.append(X)
            bj, bw = blend(sm); newJ.append(bj); newW.append(bw)
            newUV.append(np.stack([pc[0] + 0.012 * np.cos(ang), pc[1] + 0.012 * np.sin(ang) * (0.3 + 0.7 * x)], 1))
        tris = []
        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for q in range(SEG):
                a0, a1, b0, b1 = r0[q], r0[(q + 1) % SEG], r1[q], r1[(q + 1) % SEG]
                tris += [(a0, a1, b0), (a1, b1, b0)]
        tris += zipper([rep[p] for p in ltop], thtop, list(rings[0]), ang)
        tris += [tuple(reversed(t)) for t in zipper([rep[p] for p in lbot], thbot, list(rings[-1]), ang)]
        newF.append(np.array(tris))
        print(f"[morw_armtube] {s}: removed {len(main_piece)} crumpled faces; new tube {M - 1} rings x {SEG}, {len(tris)} faces; "
              f"loops {len(ltop)} top / {len(lbot)} bottom vertices")
    V2 = np.vstack([V] + newV); UV2 = np.vstack([UV] + newUV); J2 = np.vstack([J] + newJ); W2 = np.vstack([W] + newW)
    F2 = np.vstack([F[keep]] + newF)
    # winding: new faces point away from their arm's axis like the kept skin; flip any that don't (per arm, by majority)
    nF = F2[len(F[keep]):]
    fn = np.cross(V2[nF[:, 1]] - V2[nF[:, 0]], V2[nF[:, 2]] - V2[nF[:, 0]])
    out = np.zeros(len(nF))
    for s in "lr":
        ua, la = bind("upperarm_" + s), bind("lowerarm_" + s); u = (la - ua) / np.linalg.norm(la - ua)
        c = V2[nF].mean(1) - ua; rad = c - np.outer(c @ u, u)
        side = np.linalg.norm(V2[nF].mean(1) - ua, axis=1) < np.linalg.norm(V2[nF].mean(1) - bind("upperarm_" + ("r" if s == "l" else "l")), axis=1)
        out[side] = (fn[side] * rad[side]).sum(1)
    flip = out < 0; nF[flip] = nF[flip][:, ::-1]
    # then make the winding consistent with the kept surface: a new face sharing an edge with a kept face (or an already
    # settled new face) must run that edge the other way; spread from the kept faces through the new strip
    pid2 = np.concatenate([pid, -1 - np.arange(len(V2) - len(V))])   # new vertices are their own positions
    def ekey(x, y): return (pid2[x], pid2[y])
    owner = {}
    for f in F[keep]:
        for x, y in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])): owner[ekey(x, y)] = True
    settled = np.zeros(len(nF), bool); fixed = 0
    for _ in range(200):
        changed = False
        for i, f in enumerate(nF):
            if settled[i]: continue
            fw = [ekey(x, y) for x, y in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0]))]
            if any(e in owner for e in fw):            # runs a settled edge the same way: flip
                nF[i] = f[::-1]; fixed += 1; settled[i] = True
            elif any((e[1], e[0]) in owner for e in fw):
                settled[i] = True
            else: continue
            f = nF[i]
            for x, y in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])): owner[ekey(x, y)] = True
            changed = True
        if not changed: break
    print(f"[morw_armtube] winding: {fixed} new faces turned to match their neighbours; {int((~settled).sum())} unsettled")
    F2[len(F[keep]):] = nF
    # relax the new vertices over the new faces (the bottom loops stay put): the zips to the spikes' jagged edge make slivers
    nv0 = len(V); E = np.vstack([nF[:, [0, 1]], nF[:, [1, 2]], nF[:, [2, 0]]]); E = np.unique(np.sort(E, 1), axis=0)
    deg = np.zeros(len(V2)); np.add.at(deg, E.ravel(), 1); mov = np.arange(len(V2)) >= nv0
    # the top loops' vertices (the spikes' jagged edge) may move a little too, all copies of a position alike
    tl = rep[np.array(toploops)]; mov[tl] = True; V0 = V2.copy()
    for _ in range(SMOOTH):
        s_ = np.zeros_like(V2); np.add.at(s_, E[:, 0], V2[E[:, 1]]); np.add.at(s_, E[:, 1], V2[E[:, 0]])
        lap = s_ / np.maximum(deg, 1)[:, None] - V2; V2[mov] += 0.5 * lap[mov]
        s_ = np.zeros_like(V2); np.add.at(s_, E[:, 0], V2[E[:, 1]]); np.add.at(s_, E[:, 1], V2[E[:, 0]])
        lap = s_ / np.maximum(deg, 1)[:, None] - V2; V2[mov] -= 0.53 * lap[mov]
        dd = V2[tl] - V0[tl]; ln = np.linalg.norm(dd, axis=1); o = ln > LOOPCAP; V2[tl[o]] = V0[tl[o]] + dd[o] / ln[o, None] * LOOPCAP
    cp = np.isin(pid, np.array(toploops)); V2[:len(V)][cp] = V2[rep[pid[cp]]]
    # normals: new vertices from the new surface (area-weighted); old vertices keep theirs
    fn = np.cross(V2[F2[:, 1]] - V2[F2[:, 0]], V2[F2[:, 2]] - V2[F2[:, 0]])
    Nn = np.zeros_like(V2); np.add.at(Nn, F2.ravel(), np.repeat(fn, 3, 0)); Nn /= np.linalg.norm(Nn, axis=1, keepdims=True) + 1e-12
    N2 = np.vstack([N, Nn[len(V):]])
    G.save(path, j, G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2))
    print(f"[morw_armtube] {len(V2) - len(V)} vertices added, {int((~keep).sum())} faces removed, {len(F2) - int(keep.sum())} added; "
          f"{int(flip.sum())} new faces flipped to face out")


if __name__ == "__main__":
    a = sys.argv[1:]
    if len(a) not in (1, 3): print("usage: morw_armtube.py DIR [T0 T1]"); sys.exit(1)
    main(a[0], *(float(x) for x in a[1:]))
