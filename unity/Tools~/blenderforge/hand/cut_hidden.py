"""Which triangles can ever be seen? Looks at the posed model from 26 sides in every move and keeps what shows up (free).

    python clemence_armour.py OUT PARTS --moves; python cut_hidden.py OUT      writes OUT/seen.npz (part name -> which faces to keep)

A triangle is dropped only if none of its sample points comes to the front in any pose from any side. As in the game, a surface
seen from its back blocks nothing, and glass blocks nothing.
"""
import sys, os, numpy as np
from scipy.ndimage import grey_closing
from concurrent.futures import ProcessPoolExecutor
PX, TOL, NEED = .0035, .0030, 3
def views():
    q = np.array([[x, y, z] for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if (x, y, z) != (0, 0, 0)], float); return q / np.linalg.norm(q, axis=1, keepdims=True)
def one(a):
    path, key, n, keep = a; Z = np.load(path); names = [str(x) for x in Z["names"]]; A = []; blk = []
    for i in range(n): V = Z[f"{key}|{i}"].astype(float); A.append(V[Z[f"F{i}"]]); blk.append(np.full(len(A[-1]), "lens" not in names[i]))
    T = np.concatenate(A); blk = np.concatenate(blk); nr = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); ar = np.linalg.norm(nr, axis=1) / 2; nr /= np.maximum(ar[:, None] * 2, 1e-15); rng = np.random.default_rng(3)
    c = np.clip(np.ceil(ar / PX ** 2 * 3).astype(int), 6, 4000); f = np.repeat(np.arange(len(T)), c); u, v = rng.random(len(f)), rng.random(len(f)); s = u + v > 1; u[s], v[s] = 1 - u[s], 1 - v[s]; P = T[f, 0] + u[:, None] * (T[f, 1] - T[f, 0]) + v[:, None] * (T[f, 2] - T[f, 0]); best = np.zeros(len(T)); gone = np.zeros(len(T), int); holes = 0
    for d in views():                                             # d points from her to the eye
        h = np.cross(d, [0, 1, 0] if abs(d[1]) < .9 else [1, 0, 0]); h /= np.linalg.norm(h); w = np.cross(d, h); ok = (nr @ d)[f] > .03; p = P[ok]; g = f[ok]; x, y = ((p @ h) / PX).astype(int), ((p @ w) / PX).astype(int); x -= x.min(); y -= y.min(); k = x * (y.max() + 1) + y; z = p @ d
        B = np.full((x.max() + 1) * (y.max() + 1), -9.); b = blk[g]; np.maximum.at(B, k[b], z[b]); B = grey_closing(B.reshape(x.max() + 1, -1), (3, 3)).ravel()
        if keep is not None:                                      # second pass: where does the cut model show something lying deeper than the whole one did?
            K = keep[g]; B2 = np.full(len(B), -9.); m = b & K; np.maximum.at(B2, k[m], z[m]); B2 = grey_closing(B2.reshape(x.max() + 1, -1), (3, 3)).ravel(); h2 = ~K & (z > B[k] - TOL) & (z > B2[k] + .008); gone += np.bincount(g[h2], minlength=len(T)); holes += len(np.unique(k[h2])); continue
        see = z > B[k] - TOL - .5 * PX; q = np.bincount(g[see], minlength=len(T)); best = np.maximum(best, np.where(q >= NEED, q / c, 0))
    return best if keep is None else (gone, holes)
if __name__ == "__main__":
    OUT = sys.argv[1]; path = os.path.join(OUT, "moves.npz"); Z = np.load(path); names = [str(x) for x in Z["names"]]; n = len(names); keys = sorted({k.rsplit("|", 1)[0] for k in Z.files if "|" in k})
    with ProcessPoolExecutor(8) as ex: best = np.max(list(ex.map(one, [(path, k, n, None) for k in keys])), 0)
    out = {}; order = []; o = 0; tot = [0, 0]; rep = {}
    for i, m in enumerate(names):
        F = Z[f"F{i}"]; keep = best[o:o + len(F)] > .06; o += len(F)
        if m.startswith(("sword", "shield")): keep[:] = True
        V = Z[f"{keys[0]}|{i}"]; q = np.unique(np.round(V, 4), axis=0, return_inverse=True)[1].ravel()[F]; e = np.sort(np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 0]]]), 1); ei = np.unique(e, axis=0, return_inverse=True)[1].ravel().reshape(3, -1)
        for _ in range(2): c = np.zeros(ei.max() + 1, int); np.add.at(c, ei[:, keep].ravel(), 1); keep |= (c[ei] - 0 > 0).sum(0) >= 2      # fill pinholes: a dropped face with two kept neighbours stays
        out[m if m not in out else m + "#" + str(i)] = keep; order.append(list(out)[-1]); rep[m] = rep.get(m, np.zeros(2, int)) + [keep.sum(), len(F)]
    for turn in range(3):                                         # put back what leaves a hole
        al = np.concatenate([out[q] for q in order])
        with ProcessPoolExecutor(8) as ex: R = list(ex.map(one, [(path, k, n, al) for k in keys]))
        gone = np.sum([r[0] for r in R], 0); w = int(np.argmax([r[1] for r in R])); print(f"[cut] holes, pixels of {PX * 1000:.1f} mm over all views: {sum(r[1] for r in R)}, worst {keys[w]} {R[w][1]}"); back = gone >= 4; o = 0
        if not back.any(): break
        for q in order: m_ = len(out[q]); out[q] = out[q] | back[o:o + m_]; o += m_
    rep = {q: (int(out[q].sum()), len(out[q])) for q in order}
    print("[cut]", ", ".join(f"{k} {a}/{b}" for k, (a, b) in rep.items() if a < b)); print("[cut] keeps", sum(a for a, b in rep.values()), "of", sum(b for a, b in rep.values()), "over", len(keys), "poses"); np.savez(os.path.join(OUT, "seen.npz"), **out)
