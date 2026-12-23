"""wing_grow.py - make a helm's feather wings bigger and stand them up, as on the card (Ulfgar: small feathers lay flat along the helm).

The wings are the small head-bound feather clumps behind the face (z < 0) at |x| >= --x above y --y. Each side grows by --scale about its
root (the clumps' front lower corner, where they meet the helm) and tilts up by --tilt degrees about the x axis there, so the back tips
rise, then swings out by --splay degrees about the vertical, so the wings fan out from the helm as on the card. No triangles are added; positions only (normals turned with them).
Usage: python wing_grow.py SRC.glb DST.glb --scale 1.4 --tilt 15 --splay 40 [--x 0.085] [--y 1.74]
"""
import argparse
import numpy as np
import glb_io as G


def main():
    p = argparse.ArgumentParser(); p.add_argument("src"); p.add_argument("dst"); p.add_argument("--scale", type=float, required=True)
    p.add_argument("--tilt", type=float, required=True); p.add_argument("--splay", type=float, default=0); p.add_argument("--x", type=float, default=.085); p.add_argument("--y", type=float, default=1.74)
    o = p.parse_args(); H = G.Hero(o.src); F = H.F; V = H.V.copy(); N = H.N.copy(); hd = H.jnames.index("Head")
    c = G.components(F, G.weld(H.V, 1e-5)); side = {-1: [], 1: []}
    for k in np.unique(c):
        f = c == k; v = np.unique(F[f]); q = H.V[v]
        if f.sum() <= 40 and (H.J[v] == hd)[H.W[v] > .5].all() and np.abs(q[:, 0]).min() >= o.x and q[:, 1].min() > o.y and q[:, 2].max() < 0:
            side[int(np.sign(q[:, 0].mean()))] += v.tolist()
    t = np.radians(o.tilt); R = np.array([[1, 0, 0], [0, np.cos(t), -np.sin(t)], [0, np.sin(t), np.cos(t)]])   # +tilt: points behind (z<0) rise
    Ms = {}
    for s, v in side.items():
        v = np.unique(v); q = H.V[v]; root = np.array([q[np.abs(q[:, 0]).argmin(), 0], q[:, 1].min(), q[:, 2].max()])
        a = np.radians(o.splay) * s; Y = np.array([[np.cos(a), 0, -np.sin(a)], [0, 1, 0], [np.sin(a), 0, np.cos(a)]])   # +splay: tips behind swing outward
        M = Y @ R; V[v] = root + ((q - root) * o.scale) @ M.T; N[v] = N[v] @ M.T; Ms[s] = (v, M)
        print(f"side {s:+d}: {len(v)} vertices, root {root.round(3)}, top y {q[:, 1].max():.3f} -> {V[v, 1].max():.3f}, back z {q[:, 2].min():.3f} -> {V[v, 2].min():.3f}")
    j, b = G.load(o.src); b = bytearray(b)
    at = j["meshes"][j["nodes"][next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(b, j, at["POSITION"], V)
    if H.N is not None: G.write_acc(b, j, at["NORMAL"], N)
    if "TANGENT" in at:
        T = G.acc(j, b, at["TANGENT"]).copy(); moved = np.concatenate([np.unique(x) for x in side.values() if len(x)]); [T.__setitem__((v, slice(0, 3)), T[v, :3] @ M.T) for v, M in Ms.values()]; G.write_acc(b, j, at["TANGENT"], T)
    G.save(o.dst, j, b)


if __name__ == "__main__": main()
