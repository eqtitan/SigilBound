# talvo_tail.py - close the root of Talvo's tail (L334).
# The generator left the tail tube open on its top and left side from the root (sb_30_0) to half way down its second
# segment, plus a patch underneath: the old coat skirt lay over it and hid the gap. With the coat skirt rebuilt as its own
# layer with a back vent for the tail, the opening showed (dark see-through patch at the battle camera from his right).
# A closed tube is lofted along the tail bones through the tail's own sections (outermost tail surface per direction,
# gaps filled round the ring), 3 mm inside the old surface so the old scales still show wherever they exist and the new
# tube only shows in the gaps. It starts inside the body and ends inside the closed part of the tail (both ends capped).
# Weights: copied from the nearest tail vertex. UVs: one nearest tail face per new face (its scales texture).
#   python talvo_tail.py IN.glb OUT.glb
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from talvo_coat import fillnan, smooth_periodic

NA, NS, INSET = 24, 16, 0.003


def main(src, dst):
    h = G.Hero(src); j, b = G.load(src); V, F, UV, Jn, W, N = h.V, h.F, h.UV, h.J, h.W, h.N
    JP = {n: np.linalg.inv(h.IBM[i])[:3, 3] for i, n in enumerate(h.jnames)}
    jn = np.array(h.jnames); domv = jn[Jn[np.arange(len(V)), W.argmax(1)]]
    tailv = np.char.startswith(domv.astype(str), 'sb_30'); TF = np.where(tailv[F].all(1))[0]
    tp = [JP[f'sb_30_{i}'] for i in range(6)]
    a0 = tp[0] + (tp[0] - tp[1]) * 0.22; a1 = tp[1] + (tp[2] - tp[1]) * 0.6     # from inside the body to the closed part
    path = np.r_[[a0 + (tp[0] - a0) * t for t in np.linspace(0, 1, 4)[:-1]],
                 [tp[0] + (tp[1] - tp[0]) * t for t in np.linspace(0, 1, 7)[:-1]],
                 [tp[1] + (a1 - tp[1]) * t for t in np.linspace(0, 1, NS - 9)]]
    tang = np.gradient(path, axis=0); tang /= np.linalg.norm(tang, axis=1, keepdims=True)
    for _ in range(3): tang[1:-1] = (tang[:-2] + 2 * tang[1:-1] + tang[2:]); tang /= np.linalg.norm(tang, axis=1, keepdims=True)
    th = np.linspace(0, 2 * np.pi, NA, endpoint=False)
    TV, TFF = V, F[TF]
    frames, R = [], np.full((len(path), NA), np.nan)
    u_prev = None
    for i, (o, d) in enumerate(zip(path, tang)):
        u = np.cross(d, [1.0, 0, 0]) if u_prev is None else u_prev - d * (u_prev @ d)
        u /= np.linalg.norm(u); v = np.cross(d, u); u_prev = u; frames.append((u, v))
        q = (TV[TFF] - o) @ d; m = ~((q > 0).all(1) | (q < 0).all(1)); P = []
        for f in np.where(m)[0]:
            for k in range(3):
                k2 = (k + 1) % 3
                if (q[f, k] > 0) != (q[f, k2] > 0):
                    w = q[f, k] / (q[f, k] - q[f, k2]); P.append(TV[TFF[f, k]] + (TV[TFF[f, k2]] - TV[TFF[f, k]]) * w)
        if not P: continue
        P = np.array(P) - o; x, y = P @ u, P @ v; r = np.hypot(x, y); a = np.arctan2(y, x); ok = r < 0.17
        for k_, t in enumerate(th):
            mm = ok & (np.abs((a - t + np.pi) % (2 * np.pi) - np.pi) < np.radians(10))
            if mm.any(): R[i, k_] = r[mm].max()
    good = (~np.isnan(R)).sum(1) >= 6
    for i in range(len(path)):
        if good[i]: R[i] = smooth_periodic(fillnan(R[i]), 2)
    gi = np.where(good)[0]
    for i in range(len(path)):
        if not good[i]: R[i] = R[gi[np.argmin(np.abs(gi - i))]]
    for _ in range(2): R[1:-1] = 0.25 * R[:-2] + 0.5 * R[1:-1] + 0.25 * R[2:]
    R = np.maximum(R - INSET, 0.03)
    R[0] *= 0.6; R[1] *= 0.85; R[-1] *= 0.92
    rings = np.array([[o + R[i, k] * (np.cos(t) * frames[i][0] + np.sin(t) * frames[i][1]) for k, t in enumerate(th)] for i, o in enumerate(path)])
    tris = []
    for i in range(len(path) - 1):
        for k in range(NA):
            k2 = (k + 1) % NA; tris += [[rings[i, k], rings[i, k2], rings[i + 1, k2]], [rings[i, k], rings[i + 1, k2], rings[i + 1, k]]]
    for i in (0, len(path) - 1):
        for k in range(NA): tris.append([path[i], rings[i, k], rings[i, (k + 1) % NA]])
    T3 = np.array(tris)
    # outward winding: away from the nearest path point
    cen = T3.mean(1); near = path[np.argmin(np.linalg.norm(cen[:, None] - path[None], axis=2), 1)]
    capc = np.r_[np.zeros(len(T3) - 2 * NA, bool), np.ones(2 * NA, bool)]
    ow = cen - near; ow[capc[:len(T3)] & (np.arange(len(T3)) < len(T3) - NA)] = -tang[0]; ow[np.arange(len(T3)) >= len(T3) - NA] = tang[-1]
    nn = np.cross(T3[:, 1] - T3[:, 0], T3[:, 2] - T3[:, 0]); flip = (nn * ow).sum(1) < 0; T3[flip] = T3[flip][:, [0, 2, 1]]
    # UVs: nearest tail face per new face, barycentric (clamped) on it
    Tc = V[TFF].mean(1); newUV = []
    for t3 in T3:
        fi = TFF[np.argmin(np.linalg.norm(Tc - t3.mean(0), axis=1))]
        A_, B_, C_ = V[fi]; e0, e1 = B_ - A_, C_ - A_; M = np.array([e0, e1]).T
        for p in t3:
            l = np.clip(np.linalg.lstsq(M, p - A_, rcond=None)[0], -0.3, 1.3); newUV.append(UV[fi[0]] + l[0] * (UV[fi[1]] - UV[fi[0]]) + l[1] * (UV[fi[2]] - UV[fi[0]]))
    nv = T3.reshape(-1, 3); ti = np.where(tailv)[0]
    # weights: one set per ring (the mean of the nearest tail vertices round it), smoothed along the tail, so neighbouring
    # points never follow different bones (a per-point copy tore the root in Hit_Kneel: some points took a thigh)
    nJ = len(h.jnames); Wr = np.zeros((len(path), nJ))
    for i in range(len(path)):
        sv = ti[np.argmin(np.linalg.norm(V[ti][None] - rings[i][:, None], axis=2), 1)]
        for q in range(4): np.add.at(Wr[i], Jn[sv, q], W[sv, q])
    Wr /= Wr.sum(1, keepdims=True)
    for _ in range(2): Wr[1:-1] = 0.25 * Wr[:-2] + 0.5 * Wr[1:-1] + 0.25 * Wr[2:]
    st = np.argmin(np.linalg.norm(nv[:, None] - path[None], axis=2), 1)
    top = np.argsort(-Wr, 1)[:, :4]; tw = np.take_along_axis(Wr, top, 1); tw /= tw.sum(1, keepdims=True)
    NJ, NW = top[st], tw[st]
    fn = np.cross(T3[:, 1] - T3[:, 0], T3[:, 2] - T3[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    key = np.round(nv / 1e-4).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    acc = np.zeros((inv.max() + 1, 3)); np.add.at(acc, inv, np.repeat(fn, 3, 0)); vn = acc[inv]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    V2 = np.r_[V, nv]; N2 = np.r_[N, vn]; UV2 = np.r_[UV, np.array(newUV)]; J2 = np.r_[Jn, NJ.astype(Jn.dtype)]; W2 = np.r_[W, NW]
    F2 = np.r_[F, np.arange(len(nv)).reshape(-1, 3) + len(V)]
    nb = G.set_geometry(j, b, V2, N2, np.clip(UV2, 0, 1), J2, W2, F2); G.save(dst, j, nb)
    np.save(dst + '.newfaces.npy', np.arange(len(F), len(F2)))
    print(f'[talvo_tail] tail root closed: {len(path)} rings from inside the body to half way down sb_30_1, +{len(T3)} faces; '
          f'{int((~good).sum())} rings borrowed a neighbour profile; {len(V2)} vertices')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
