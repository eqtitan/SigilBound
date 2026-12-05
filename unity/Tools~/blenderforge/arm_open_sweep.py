"""Arm sweep (lesson L214): how much open edge the ARMS of a shipped image-to-3D hero have. An arm the rig left as an
open sheet or ribbons (i3d_rig's arm-reach cut and its torn stretched faces, L213) has long open edges; a closed arm
has none. Holt before his fix: 567 cm; after: 0. Also counts small trunk-weighted islands beside the chest (shards).
Numbers find candidates; judge each by a rest-pose render with back faces culled (L008).

    python arm_open_sweep.py BLENDERFORGE_DIR HERO_GLB ...      (worst first)
"""
import sys, os, numpy as np
sys.path.insert(0, sys.argv[1]); import glb_io as G
TRUNK = ("spine_01", "spine_02", "spine_03", "clavicle_l", "clavicle_r", "pelvis", "neck_01")


def measure(p):
    h = G.Hero(p); V, F = h.V.astype(float), h.F
    dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
    wid = G.weld(V); E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); We = np.sort(wid[E], 1)
    key = We[:, 0].astype(np.int64) * 10 ** 7 + We[:, 1]; _, inv, cnt = np.unique(key, return_inverse=True, return_counts=True)
    bnd = cnt[inv] == 1; L = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1)
    arm = np.char.startswith(dom.astype(str), "upperarm") | np.char.startswith(dom.astype(str), "lowerarm")
    armE = arm[E[:, 0]] & arm[E[:, 1]]
    open_arm = float(L[bnd & armE].sum() * 100)
    arm_len = float(L[armE].sum() * 100) / 3 or 1
    comp = G.components(F, wid); shard_tris = 0; ys = V[:, 1]; H = ys.max() - ys.min()
    for c in np.unique(comp):
        f = np.nonzero(comp == c)[0]
        if len(f) > 150: continue
        vv = np.unique(F[f]); P = V[vv]; d = dom[vv]
        if np.isin(d, TRUNK).mean() < 0.6: continue
        cy = P[:, 1].mean() - ys.min()
        if 0.45 * H < cy < 0.80 * H and np.abs(P[:, 0]).mean() > 0.10: shard_tris += len(f)
    return open_arm, open_arm / arm_len, shard_tris, len(F)


rows = []
for p in sys.argv[2:]:
    try: o, rel, sh, nt = measure(p)
    except Exception as e: print(os.path.basename(p), "ERR", e); continue
    rows.append((o, rel, sh, nt, os.path.basename(p).replace("SB_Hero_", "").replace("_HD.glb", "")))
for o, rel, sh, nt, n in sorted(rows, reverse=True):
    print(f"{n:16s} open arm edge {o:7.0f} cm  (x{rel:5.2f} of arm edge length/3)  flank shards {sh:4d} tris  of {nt}")
