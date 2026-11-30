"""Stand a held prop upright in a hero's idle: the vertices rigid on BONE (weight 1.0) turn about BONE's joint so the
prop's long axis, pointing to its head end, is world-up on average over CLIP, then slide SLIDE metres along it (a grip
lower on the shaft). Written in place (POSITION and NORMAL only), so later patches still apply.

    python3 prop_upright.py SRC.glb DST.glb BONE CLIP [SLIDE] [--head short|long]

The head end is the short side of the grip by default (a staff held below its head, Corran 2026-11-30). The world-up
direction is read in bind space from the clip as the game plays it (RigExtras' rest_fit rule, glb_io.Clips), the way
i3d_refit's "turn" was measured in the editor for Maelis.
"""
import sys, os, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g

ANIMS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "ubc_anims.glb")


def rot_between(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = float(a @ b)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c)


def main():
    a = sys.argv[1:]
    head = a[a.index("--head") + 1] if "--head" in a else "short"
    a = [x for i, x in enumerate(a) if x != "--head" and (i == 0 or a[i - 1] != "--head")]
    src, dst, bone, clip = a[:4]; slide = float(a[4]) if len(a) > 4 else 0.0
    H = g.Hero(src); C = g.Clips(ANIMS); ji = H.jnames.index(bone)
    ups = []
    for u in np.linspace(0.05, 0.95, 10):
        G = H.globals_(C.local_pose(H, clip, u)); M = G[H.joints[ji]] @ H.IBM[ji]
        ups.append(np.linalg.inv(M[:3, :3]) @ np.array([0, 1.0, 0]))
    up = np.mean(ups, 0); up /= np.linalg.norm(up)
    rig = (H.W.max(1) > 0.999) & (H.J[np.arange(len(H.V)), H.W.argmax(1)] == ji)
    P = H.V[rig]; piv = np.linalg.inv(H.IBM[ji])[:3, 3]
    c = P.mean(0); ax = np.linalg.eigh(np.cov((P - c).T))[1][:, -1]
    proj = (P - piv) @ ax
    short_pos = proj.max() < -proj.min()          # +axis is the short side
    if (head == "short") != short_pos: ax = -ax
    R = rot_between(ax, up)
    V = H.V.copy(); V[rig] = (V[rig] - piv) @ R.T + piv + up * slide
    N = H.N.copy(); N[rig] = N[rig] @ R.T
    print(f"[upright] {bone}: {rig.sum()} vertices turned {np.degrees(np.arccos(np.clip(ax @ up, -1, 1))):.1f} degrees, slid {slide} m (up in bind {np.round(up, 3)})")
    j, b = g.load(src); b = bytearray(b)
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    g.write_acc(b, j, at["POSITION"], V); g.write_acc(b, j, at["NORMAL"], N)
    g.save(dst, j, b)
    for ext in ("_albedo.jpg", "_glow.png", "_mat.png", "_normal.jpg"):
        s2 = src[:-4] + ext; d2 = dst[:-4] + ext
        if os.path.exists(s2) and os.path.abspath(s2) != os.path.abspath(d2): shutil.copy(s2, d2)


if __name__ == "__main__":
    main()
