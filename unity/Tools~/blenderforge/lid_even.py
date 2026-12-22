"""Eyelids (face_lids.py) that take the shade of the skin they close over. Their patches were written with one AO value (210) while the
skin round them is near 255, and their rims had their own light: every blink showed a darker box with a straight edge (run 50811990270).

    py lid_even.py HERO.glb HERO_ao.jpg [AZ] [--open]      in place; AZ: the way the face looks, as face_lids.WHO (dorian -30)
"""
import sys, numpy as np
from PIL import Image
import glb_io as G
glb, aof = sys.argv[1:3]; az = float(sys.argv[3]) if len(sys.argv) > 3 else 0.
h = G.Hero(glb); V, F, U, N = h.V.astype(float), h.F, h.UV.astype(float), h.N.astype(float).copy(); j, b = G.load(glb); b = bytearray(b)
p = j["meshes"][0]["primitives"][0]; names = j["meshes"][0]["extras"]["targetNames"]; ac = j["accessors"][p["targets"][names.index("Blink")]["POSITION"]]; s = ac["sparse"]
o = lambda e: j["bufferViews"][e["bufferView"]].get("byteOffset", 0) + e.get("byteOffset", 0)
ix = np.frombuffer(bytes(b), {5121: np.uint8, 5123: np.uint16, 5125: np.uint32}[s["indices"]["componentType"]], s["count"], o(s["indices"])).astype(int); d = np.frombuffer(bytes(b), np.float32, s["count"] * 3, o(s["values"])).reshape(-1, 3)
t = np.radians(-az); fwd = np.array([np.sin(t), 0, np.cos(t)]); right = np.array([np.cos(t), 0, -np.sin(t)]); out = d @ fwd > .010; lid, d = ix[out], d[out]      # lids come forward; lashes and eyeballs go back
if "--open" in sys.argv:                                                                   # Dorian's painted open eyes: the patches of face_lids.py just before the lids in the vertex list
    n = len(lid); eye = np.arange(lid.min() - n, lid.min()); assert np.isin(F[np.isin(F, eye).any(1)], eye).all(), "the open eyes are not where they should be"
    lid, d = np.r_[eye, lid], np.r_[np.zeros((n, 3)), d]
S = V.copy(); S[lid] += d; P = np.c_[S @ right, S[:, 1], S @ fwd]; isl = np.zeros(len(V), bool); isl[lid] = True; face = np.where(~isl[F].any(1))[0]
A = np.asarray(Image.open(aof).convert("L")).copy(); H, W = A.shape; old = A.astype(float); mv = {}
for v in lid:
    x, y, z = P[v]; q = P[F[face]]; m = (q[..., 0].min(1) <= x) & (q[..., 0].max(1) >= x) & (q[..., 1].min(1) <= y) & (q[..., 1].max(1) >= y); best = (-9., None, None)
    for f in face[m]:
        a, c, e = P[F[f]]; den = (c[1] - e[1]) * (a[0] - e[0]) + (e[0] - c[0]) * (a[1] - e[1])
        if den < 1e-12: continue
        l1 = ((c[1] - e[1]) * (x - e[0]) + (e[0] - c[0]) * (y - e[1])) / den; l2 = ((e[1] - a[1]) * (x - e[0]) + (a[0] - e[0]) * (y - e[1])) / den; l3 = 1 - l1 - l2
        if min(l1, l2, l3) < -1e-6: continue
        zz = l1 * a[2] + l2 * c[2] + l3 * e[2]
        if zz > best[0]: best = (zz, f, (l1, l2, l3))
    if best[1] is not None and abs(best[0] - z) < .012: mv[v] = best
comp = {}                                                                                  # one lid = one group of shared triangles
par = {v: v for v in lid}
def root(v):
    while par[v] != v: v = par[v]
    return v
for f in F[isl[F].all(1)]: par[root(f[0])] = root(f[1]); par[root(f[1])] = root(f[2])
for v in lid: comp.setdefault(root(v), []).append(v)
for g in comp.values():
    g = np.array(g); c = P[g].mean(0); half = np.abs(P[g] - c).max(0); shade = []
    for v in g:
        if v not in mv: continue
        zz, f, w = mv[v]; edge = max(abs(P[v][0] - c[0]) / half[0], abs(P[v][1] - c[1]) / half[1]) > .98
        n = (N[F[f]] * np.array(w)[:, None]).sum(0); n /= np.linalg.norm(n) + 1e-9
        if edge:
            uv = (U[F[f]] * np.array(w)[:, None]).sum(0); shade.append(old[int(uv[1] * H) % H, int(uv[0] * W) % W])
            if n @ fwd > .3: N[v] = n
    u0, u1 = U[g].min(0), U[g].max(0); val = np.median(shade) if shade else 255.
    A[max(0, int(u0[1] * H) - 1):int(u1[1] * H) + 2, max(0, int(u0[0] * W) - 1):int(u1[0] * W) + 2] = val; print("lid", len(g), "points, shade", old[int(U[g].mean(0)[1] * H), int(U[g].mean(0)[0] * W)], "->", val)
G.write_acc(b, j, p["attributes"]["NORMAL"], N); G.save(glb, j, b); Image.fromarray(A).save(aof, "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1")
