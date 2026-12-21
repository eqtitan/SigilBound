"""cape_lighten.py - thin a finished sheet cape (cape_sheet.py ... cape_patch.py) so the hero fits his triangle band and
prepare-models never has to trim his body to pay for the cape (L464).

    python cape_lighten.py SRC.glb DST.glb --nt 40 [--nu 57] --cape-tris 780 [--report]

The cape is the last 2 x nt x nu vertices (outer face, then inner). This keeps the outline (first and last row and column) plus
the inner rows and columns that change the surface least, chosen together for the budget. Every kept vertex keeps its exact
position, UV and weights, so colour, hang and chains are the approved ones; its normal is fitted to the full cape's folds. The body is untouched.
"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402

WEIGHT_M = 0.08   # a full change of bone counts like 8 cm of shape, so rows and columns also follow the chains
NORMAL_M = 0.03   # a full change of normal counts like 3 cm of shape, so they also follow the folds the light shows


def pick(X, k):
    """k of X's n lines (axis 0), first and last kept: least squared error when the rest are interpolated (dynamic programming)."""
    n = len(X); cost = np.full((n, n), np.inf)
    for a in range(n):
        for b in range(a + 1, n):
            t = ((np.arange(a + 1, b) - a) / (b - a))[:, None, None]
            cost[a, b] = ((X[a + 1:b] - (X[a] * (1 - t) + X[b] * t)) ** 2).sum() if b > a + 1 else 0.0
    best = cost[0].copy(); back = []
    for _ in range(k - 2):
        m = best[:, None] + cost; back.append(m.argmin(0)); best = m.min(0)
    out = [n - 1]
    for bk in reversed(back): out.append(int(bk[out[-1]]))
    return sorted(set(out + [0]))


def rebuild(X, rows, cols):
    def interp(Y, ks, n):
        i = np.clip(np.searchsorted(ks, np.arange(n), side="right") - 1, 0, len(ks) - 2); ks = np.array(ks)
        t = ((np.arange(n) - ks[i]) / (ks[i + 1] - ks[i])).reshape(-1, *[1] * (Y.ndim - 1)); return Y[i] * (1 - t) + Y[i + 1] * t
    Y = interp(X[np.ix_(rows, cols)], rows, X.shape[0]); return interp(Y.transpose(1, 0, 2), cols, X.shape[1]).transpose(1, 0, 2)


def encode_normals(ac, raw, N):
    w = {5122: np.int16, 5120: np.int8, 5126: np.float32}[ac["componentType"]]; x = raw.copy().view(w); old = x[:, :3].astype(float); mx = {5122: 32767, 5120: 127}.get(ac["componentType"], 1)
    ch = np.linalg.norm(old / mx - N, axis=1) > 1e-3   # only the cape's fitted normals are rewritten
    x[ch, :3] = np.round(N[ch] * mx) if mx > 1 else N[ch]; return x.view(np.uint8)


def write(src, dst, keep, F, N):
    """The kept vertices byte for byte (one bufferView per attribute, as cape_sheet writes them), the new indices, the rest unchanged."""
    j, binb = G.load(src); mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    pr = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; bvs = j["bufferViews"]; parts = {}
    if pr.get("targets"): sys.exit("cape_lighten: morph targets are not handled")
    for k, ai in list(pr["attributes"].items()) + [("", pr["indices"])]:
        ac = j["accessors"][ai]; b = ac["bufferView"]; bv = bvs[b]
        if sum(x.get("bufferView") == b for x in j["accessors"]) != 1 or ac.get("byteOffset", 0) or "byteStride" in bv: sys.exit(f"cape_lighten: {k or 'indices'} shares its bufferView")
        if not k: parts[b] = F.astype(np.uint16 if ac["componentType"] == 5123 else np.uint32).tobytes(); ac["count"] = int(F.size); continue
        o = bv.get("byteOffset", 0); raw = np.frombuffer(bytes(binb[o:o + bv["byteLength"]]), np.uint8).reshape(ac["count"], -1)[keep]
        if k == "NORMAL": raw = encode_normals(ac, raw, N)
        parts[b] = raw.tobytes(); ac["count"] = len(keep)
        if k == "POSITION": x = raw.copy().view(np.float32); ac["min"] = [float(v) for v in x.min(0)]; ac["max"] = [float(v) for v in x.max(0)]
    out = bytearray()
    for i, bv in enumerate(bvs):
        o = bv.get("byteOffset", 0); blob = parts.get(i, bytes(binb[o:o + bv["byteLength"]])); out += bytes(-len(out) % 4); bv["byteOffset"] = len(out); bv["byteLength"] = len(blob); out += blob
    j["buffers"][0]["byteLength"] = len(out); G.save(dst, j, out)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--nt", type=int, required=True)
    ap.add_argument("--nu", type=int, default=57); ap.add_argument("--cape-tris", type=int, required=True); ap.add_argument("--report", action="store_true")
    a = ap.parse_args(); h = G.Hero(a.src); nt, nu = a.nt, a.nu; n = nt * nu; n0 = len(h.V) - 2 * n
    cape = (h.F >= n0).all(1)
    if n0 < 0 or cape.sum() != 4 * (nt - 1) * (nu - 1) or ((h.F >= n0).any(1) != cape).any(): sys.exit("cape_lighten: the cape is not an untouched 2 x nt x nu grid at the end of the mesh")
    P = h.V[n0:n0 + n].reshape(nt, nu, 3); D = np.zeros((n, len(h.jnames)))
    for k in range(4): np.add.at(D, (np.arange(n), h.J[n0:n0 + n, k]), h.W[n0:n0 + n, k])
    D = D[:, D.any(0)].reshape(nt, nu, -1); Nf = h.N[n0:n0 + n].reshape(nt, nu, 3)
    X = np.concatenate([P, D * WEIGHT_M, Nf * NORMAL_M], -1); quads = a.cape_tris // 4; best = None
    for kr in range(5, 16):
        kc = min(quads // (kr - 1) + 1, nu)
        if kc < 8: continue
        cols = pick(X.transpose(1, 0, 2), kc); rows = pick(X[:, cols], kr); E = rebuild(X, rows, cols) - X; e = float((E ** 2).sum())
        if best is None or e < best[0]: best = (e, rows, cols, np.linalg.norm(E[..., :3], axis=-1))
    _, rows, cols, err = best; g = (np.array(rows)[:, None] * nu + np.array(cols)[None]) + n0
    outer = h.F[cape][(h.F[cape] < n0 + n).all(1)][0]; A, B, C = (h.V[i] for i in outer); up = np.dot(np.cross(B - A, C - A), h.N[outer].sum(0)) > 0
    q = np.stack([g[:-1, :-1], g[:-1, 1:], g[1:, 1:], g[1:, :-1]], -1).reshape(-1, 4); f = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
    s = (np.cross(h.V[f[:, 1]] - h.V[f[:, 0]], h.V[f[:, 2]] - h.V[f[:, 0]]) * h.N[f].sum(1)).sum(1)
    if (s.mean() > 0) != up: f = f[:, [0, 2, 1]]
    F = np.concatenate([h.F[~cape], f, f[:, [0, 2, 1]] + n]); keep = np.unique(F); m = np.full(len(h.V), -1); m[keep] = np.arange(len(keep))
    # normals: fitted so the thinned cloth, interpolated, shades like the full one (a plain sample of the fine folds shades in blocks)
    def basis(ks, k_n):
        return np.stack([np.interp(np.arange(k_n), ks, e) for e in np.eye(len(ks))], 1)
    Br, Bc = np.linalg.pinv(basis(rows, nt)), np.linalg.pinv(basis(cols, nu)); fit = np.einsum("ra,abk,cb->rck", Br, Nf, Bc)
    fit /= np.linalg.norm(fit, axis=-1, keepdims=True); newN = h.N.copy(); newN[g] = fit; newN[g + n] = -fit
    write(a.src, a.dst, keep, m[F], newN[keep])
    print(f"cape_lighten: {len(rows)} rows x {len(cols)} columns (was {nt} x {nu}); cape {cape.sum()} -> {2 * len(f)} triangles, hero {len(h.F)} -> {len(F)}; "
          f"surface off by {err.mean() * 1000:.1f} mm on average, {np.percentile(err, 99) * 1000:.0f} mm at the 99th percentile")
    if a.report: print("rows", rows, "cols", cols)


if __name__ == "__main__":
    main()
