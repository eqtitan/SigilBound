"""Make a body-mesh tail smaller toward its root, with no hole where it meets the body:
  py tail_shrink.py SRC RIGGED DST K [NEAR FAR] [BLENDERFORGE_DIR] [ZF]
Augustin (2026-12-23): his long tail curled out past his cape's hem and side in Roar of Dawn and his hits. Built as
  py tail_shrink.py base.glb rigged.glb short.glb 0.25 0.03 0.10 . 0.3 ; py cape_seat.py short.glb seated.glb 0.02 1.36 1.18 0.03 ;
  py spring_rig.py seated.glb SB_Hero_augustin_HD.glb augustin
  base.glb = SB_Hero_augustin_HD.glb at e752eda48~1 (before the spring chains), rigged.glb = spring_rig.py of base.glb.
Tail = RIGGED's sb_30 vertices plus the pelvis vertices behind the back (z < -0.15, below 0.96 m). r = the centre of the
ring where the tail meets the body. A tail vertex at distance d from r moves to r + (v - r) * f, f = 1 up to NEAR (m) and K
from FAR on (smoothstep between), so the join ring stays put and the tail keeps its shape, curl and tuft, at K of its
size. ZF also squeezes its depth behind the join (z) so it lies close to his seat; normals follow that squeeze."""
import sys, numpy as np
src, rig, dst, K = sys.argv[1], sys.argv[2], sys.argv[3], float(sys.argv[4])
NEAR = float(sys.argv[5]) if len(sys.argv) > 5 else 0.03; FAR = float(sys.argv[6]) if len(sys.argv) > 6 else 0.10
sys.path.insert(0, sys.argv[7] if len(sys.argv) > 7 else ".")
ZF = float(sys.argv[8]) if len(sys.argv) > 8 else 1.0   # extra scale of the depth behind the join (z), at full strength from FAR on
import glb_io as G
Hr = G.Hero(rig); V = Hr.V; F = Hr.F
dom = np.array([Hr.jnames[Hr.J[v][np.argmax(Hr.W[v])]] for v in range(len(V))]).astype(str)
T = np.char.startswith(dom, "sb_30") | ((dom == "pelvis") & (V[:, 2] < -0.15) & (V[:, 1] < 0.96))
q = np.round(V / 2e-4).astype(np.int64); _, wid = np.unique(q, axis=0, return_inverse=True); wid = wid.ravel()
n = wid.max() + 1; Tw = np.zeros(n, bool); Tw[wid[T]] = True
E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); a, b = wid[E[:, 0]], wid[E[:, 1]]
# only the tail itself: what joins the chain vertices through tail edges (armour pieces of the seat that sit in the same
# box are separate pieces; moving them left them floating, tear_check float)
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
ins = Tw[a] & Tw[b]; A = coo_matrix((np.ones(ins.sum()), (a[ins], b[ins])), shape=(n, n))
_, lab = connected_components(A, directed=False); keep = np.unique(lab[wid[np.char.startswith(dom, "sb_30")]])
Tw &= np.isin(lab, keep); T &= Tw[wid]
ring = np.unique(np.concatenate([a[Tw[a] & ~Tw[b]], b[Tw[b] & ~Tw[a]]]))
Pw = np.zeros((n, 3)); Pw[wid] = V; r = Pw[ring].mean(0)
d = np.linalg.norm(V - r, axis=1); t = np.clip((d - NEAR) / (FAR - NEAR), 0, 1); f = 1 + (K - 1) * t * t * (3 - 2 * t)
off = (V - r) * f[:, None]; off[:, 2] *= 1 + (ZF - 1) * t * t * (3 - 2 * t)
P = V.copy(); P[T] = r + off[T]
print(f"tail verts {T.sum()}, join ring {len(ring)} at y {r[1]:.2f} z {r[2]:.2f}; lowest tail point y {V[T,1].min():.2f} -> {P[T,1].min():.2f}, "
      f"furthest right x {V[T,0].min():.2f} -> {P[T,0].min():.2f}, furthest back z {V[T,2].min():.2f} -> {P[T,2].min():.2f}")
Hs = G.Hero(src); assert len(Hs.V) == len(V) and np.allclose(Hs.V, V, atol=1e-6)
j, binb = G.load(src); binb = bytearray(binb)
prim = j["meshes"][0]["primitives"][0]
G.write_acc(binb, j, prim["attributes"]["POSITION"], P.astype(np.float32))
if ZF != 1.0 and "NORMAL" in prim["attributes"]:   # a squeeze in depth turns normals by the inverse scale
    Nn = G.acc(j, bytes(binb), prim["attributes"]["NORMAL"]).astype(float).copy()
    zs = 1 + (ZF - 1) * t * t * (3 - 2 * t); Nn[T, 2] /= zs[T]
    G.write_acc(binb, j, prim["attributes"]["NORMAL"], (Nn / np.linalg.norm(Nn, axis=1, keepdims=True)).astype(np.float32))
G.save(dst, j, binb); print("->", dst)
