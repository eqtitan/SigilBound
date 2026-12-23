"""cape_uvfix.py - cape faces whose three UVs are one point draw one texel, flat, instead of the cloth they sit in.

Augustin's cape has 273 outward faces like that (besides the 2290 inward ones on the crimson corner, 9b0a494d6). Where the
point is a ray of the sun emblem or an old pale edge, the face reads as a pale square: a chip beside the sun and pale blocks
at the top corner by the shoulder (real build 51337300844 turntable, and offline shadow_view).
Each point of such a face takes the UV that a proper cape face uses at the same position (the faces are only cut apart there,
not moved); a point with none takes the mean UV of its already placed neighbours, repeated until all are placed. The faces then
draw the cloth around them, as their neighbours do. Positions, normals and weights stay; only UV points used by these faces
alone move, and the inward corner faces are left as they are.
A face whose corners lie in two UV islands (a seam) would then stretch over the atlas: it stays one point, at its corner whose
cloth colour is the middle of its three.
Usage: python cape_uvfix.py heroes_hd/SB_Hero_augustin_HD      (in place, the .glb; reads the _albedo.jpg)
"""
import sys
import numpy as np
from PIL import Image
import glb_io as G

STRETCH = 3   # a re-placed face whose UV area per square metre is over this many times the cape's median spans a seam


def main(stem):
    path = stem + ".glb"; H = G.Hero(path); j, b = G.load(path); b = bytearray(b); w, h = 1536, 1024   # area test in texels
    cb = [i for i, x in enumerate(H.jnames) if x.startswith("sb_2") and len(x.split("_")[1]) == 2]
    if not cb: raise SystemExit("no sb_2x cape chain")
    cape = (np.isin(H.J, cb) * H.W).sum(1)[H.F].mean(1) > .5
    k = G.weld(H.V, 1e-5); comp = G.components(H.F, k); whole = np.isin(comp, np.unique(comp[cape]))
    px = H.UV[H.F] * [w, h]; d1, d2 = px[:, 1] - px[:, 0], px[:, 2] - px[:, 0]
    uva = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2
    cen = px.mean(1); corner = (cen[:, 0] > 1490) & (cen[:, 1] > 980)
    bad = (uva < .05) & whole & ~corner; good = ~bad & ~((uva < .05) & corner)
    acc = j["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_0"]
    uv = np.asarray(G.acc(j, bytes(b), acc), float).copy(); assert np.allclose(uv, H.UV), "glb_io UV view differs from the accessor"
    pts = np.unique(H.F[bad]); inbad = np.zeros(len(H.V), bool); inbad[pts] = True
    if inbad[np.unique(H.F[good])].any(): raise SystemExit("a one-point face shares a UV point with a proper face")
    known = {}
    for t in np.where(good & whole)[0]:
        for q in H.F[t]: known.setdefault(k[q], set()).add(tuple(uv[q]))
    done = np.zeros(len(H.V), bool); same = 0
    for q in pts:
        c = known.get(k[q])
        if c and len(c) == 1: uv[q] = next(iter(c)); done[q] = True; same += 1
    nbr = {q: set() for q in pts}
    for t in np.where(bad)[0]:
        for a in H.F[t]:
            nbr[a].update(x for x in H.F[t] if x != a)
    for _ in range(50):
        todo = [q for q in pts if not done[q] and any(done[x] for x in nbr[q])]
        if not todo: break
        for q in todo: uv[q] = np.mean([uv[x] for x in nbr[q] if done[x]], 0)
        done[todo] = True
    # a face across a UV seam (its corners in two islands) would now stretch over the atlas: it stays one point, at the corner
    # whose own cloth colour is the middle of its three, so it draws the cloth where it is
    A = np.asarray(Image.open(stem + "_albedo.jpg").convert("RGB")).astype(int); th, tw = A.shape[:2]
    e1, e2 = H.V[H.F[:, 1]] - H.V[H.F[:, 0]], H.V[H.F[:, 2]] - H.V[H.F[:, 0]]; ar = np.linalg.norm(np.cross(e1, e2), axis=1) / 2
    med = np.median((uva / np.maximum(ar, 1e-12))[good & whole]); seam = 0
    for t in np.where(bad)[0]:
        q = H.F[t]; p2 = uv[q] * [w, h]; a2 = abs((p2[1, 0] - p2[0, 0]) * (p2[2, 1] - p2[0, 1]) - (p2[1, 1] - p2[0, 1]) * (p2[2, 0] - p2[0, 0])) / 2
        if done[q].all() and a2 <= STRETCH * med * ar[t]: continue
        c = A[np.clip((uv[q, 1] * th).astype(int), 0, th - 1), np.clip((uv[q, 0] * tw).astype(int), 0, tw - 1)]
        pick = q[np.argmin(np.abs(c - np.median(c, 0)).sum(1))]; uv[q] = uv[pick]; seam += 1
    G.write_acc(b, j, acc, uv); G.save(path, j, b)
    print(f"{path}: {int(bad.sum())} one-point cape faces ({len(pts)} points): {same} points took the UV of the proper face at the same place,"
          f" {int(done[pts].sum()) - same} the mean of their neighbours, {int((~done[pts]).sum())} left; {seam} faces across a seam or unplaced kept as one point at their middle-coloured corner")


if __name__ == "__main__": main(sys.argv[1])
