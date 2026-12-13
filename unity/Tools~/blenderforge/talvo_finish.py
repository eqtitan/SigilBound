# talvo_finish.py - last geometry step of build_talvo.sh (L334): leave the model in the shipped soup form.
# prepare-models.mjs welds and smooths an image-to-3D hero (weld-hd.mjs) only when at least 90% of its triangles carry
# flat face normals; the new parts were written with smoothed normals, which dropped Talvo under that share, so the game
# copy was neither welded nor smoothed and got no LOD1 (tests: "hero LOD1", "every vertex has a normal"). Here every
# triangle (each on its own three corners) gets its face normal, and zero-area triangles (fan centres that
# fell on their ring) are dropped. weld-hd then smooths the whole hero the same way, creases kept at 60 degrees.
#   python talvo_finish.py IN.glb OUT.glb
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G


def main(src, dst):
    h = G.Hero(src); j, b = G.load(src); V, F = h.V, h.F
    n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); a = np.linalg.norm(n, axis=1)
    ok = a > 1e-10; F = F[ok]; n = n[ok] / a[ok, None]
    c = F.ravel()                                    # every triangle on its own three corners (the shipped soup form)
    N = np.repeat(n, 3, 0); F2 = np.arange(len(c)).reshape(-1, 3)
    nb = G.set_geometry(j, b, V[c], N, h.UV[c], h.J[c], h.W[c], F2); G.save(dst, j, nb)
    print(f"[talvo_finish] {int((~ok).sum())} zero-area triangles dropped; flat face normals on {len(F)} triangles")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
