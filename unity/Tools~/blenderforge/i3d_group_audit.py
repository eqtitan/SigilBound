"""Group audit of the image-to-3D heroes (PLAN step 159, BASE_BODY_PLAN section 9, lessons L164, L165).

For every heroes_hd/*_HD.glb carrying the rest_fit marker (the image-to-3D route), or the ids given, prints:
  stretch   share of triangles whose longest edge grows past 2x its bind length, mean of 12 time points per clip, for
            7 battle clips (mean and worst clip, in %). Extra bones (tails, wings, digitigrade hocks) are not driven
            offline, so heroes with runtime leg solvers (Corran, Tansy, Nyssa) can read high.
  gap       front-surface gap of the spine and neck joints: depth from each joint to the front of the body slab around
            it (97th percentile of z of the vertices within 3 cm in height and 6 cm sideways). Under 4 cm the joint sits
            on the chest surface; negative means in front of the body (Benedict's fault, L164). Do NOT use the slab
            centre: capes, shells and backpacks pull it backwards (L165).
  pieces    loose islands (welded at 0.1 mm) and the share of triangles outside the biggest one.
  sharp     mean of each vertex's largest weight, and the share of vertices on one bone (> 0.98): high = blocky rig.
Usage: python3 i3d_group_audit.py [id,id,...] [--json OUT]     (SB_HD=DIR reads another folder, e.g. a refit's output)
"""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g

HERE = os.path.dirname(os.path.abspath(__file__))
HD = os.environ.get("SB_HD") or os.path.join(HERE, "..", "models", "heroes_hd")
ANIMS = os.path.join(HERE, "..", "models", "ubc_anims.glb")
CLIPS = ["Sword_Idle", "Jog_Fwd_Loop", "Sword_Attack", "Spell_Simple_Shoot", "Hit_Chest", "Death01", "Ult_Whirlwind"]


def edges(V, F):
    return np.stack([np.linalg.norm(V[F[:, a]] - V[F[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1)


def islands(V, F):
    _, inv = np.unique(np.round(V / 1e-4).astype(np.int64), axis=0, return_inverse=True)
    inv = inv.ravel(); par = np.arange(inv.max() + 1)

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]; a = par[a]
        return a
    for f in inv[F]:
        a = find(f[0]); par[find(f[1])] = a; par[find(f[2])] = a
    lab = np.array([find(x) for x in inv[F[:, 0]]])
    return np.sort(np.unique(lab, return_counts=True)[1])[::-1]


def audit(hid, clips):
    H = g.Hero(os.path.join(HD, f"SB_Hero_{hid}_HD.glb")); V0, F = H.V, H.F
    E0 = edges(V0, F); ok = E0.max(1) > 1e-4; st = {}
    for c in CLIPS:
        r2 = [((edges(H.skin(clips.local_pose(H, c, u))[0], F)[ok] / E0[ok]).max(1) > 2).mean() for u in np.linspace(0.02, 0.98, 12)]
        st[c] = round(100 * float(np.mean(r2)), 2)
    gap = {}
    for n in ("spine_01", "spine_02", "spine_03", "neck_01"):
        p = np.linalg.inv(H.IBM[H.jnames.index(n)])[:3, 3]
        sl = V0[(np.abs(V0[:, 1] - p[1]) < 0.03) & (np.abs(V0[:, 0] - p[0]) < 0.06)]
        if len(sl) >= 10: gap[n] = round(float(np.percentile(sl[:, 2], 97) - p[2]), 3)
    cs = islands(V0, F); top = H.W.max(1)
    return dict(stretch=st, mean=round(float(np.mean(list(st.values()))), 2), worst=max(st.values()), gap=gap,
                min_gap=min(gap.values()) if gap else None, islands=int(len(cs)),
                loose=round(100 * float(cs[1:].sum() / cs.sum()), 1), sharp=round(float(top.mean()), 3),
                rigid=round(100 * float((top > 0.98).mean()), 1))


def is_i3d(path):
    j, _ = g.load(path)
    return any(n.get("name") == "rest_fit" for n in j["nodes"])


if __name__ == "__main__":
    args = [a for a in sys.argv[1:]]
    out = None
    if "--json" in args:
        k = args.index("--json"); out = args[k + 1]; del args[k:k + 2]
    ids = args[0].split(",") if args else sorted(
        f[8:-7] for f in os.listdir(HD) if f.endswith("_HD.glb") and is_i3d(os.path.join(HD, f)))
    clips = g.Clips(ANIMS); res = {}
    print(f"{'hero':10s} {'stretch%':>8s} {'worst':>6s} {'gap cm':>7s} {'islands':>7s} {'loose%':>6s} {'sharp':>6s} {'1-bone%':>7s}")
    for h in ids:
        r = res[h] = audit(h, clips)
        gp = "-" if r["min_gap"] is None else f"{100 * r['min_gap']:.1f}"
        print(f"{h:10s} {r['mean']:8.2f} {r['worst']:6.2f} {gp:>7s} {r['islands']:7d} {r['loose']:6.1f} {r['sharp']:6.3f} {r['rigid']:7.1f}", flush=True)
    if out: json.dump(res, open(out, "w"), indent=1)
