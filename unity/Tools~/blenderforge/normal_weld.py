"""Close lighting seams on a hero's skin: vertices that share a position but carry different normals (owner 2026-12-05:
"why do models still have seams" - a hard vertical line down the centre of the neck and nape on kit heroes, and a step
where the neck meets the head). The kit body's left and right halves meet at the centre back with mirrored normals 35-45
degrees apart, so each half is lit on its own; the head and the neck are separate pieces with their own normals at the join.

Every group of coincident vertices on the skin (the head's skin island and the islands that carry neck_01 triangles),
behind --zmax and above --ymin, gets the normalised mean of its normals when they differ by less than --max degrees (a
wider split is a real hard edge and stays). Only the NORMAL accessor changes: positions, UVs, weights, indices and morph
targets stay, so tear lines, face rigs, hair layers and colliders remain valid. Re-run bake-maps for the hero's AO if its
normal map is derived (kit heroes keep their baked normal map).

    python normal_weld.py HERO.glb [OUT.glb] [--zmax 0.03] [--ymin 1.40] [--max 75]"""
import sys, os, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb"); ap.add_argument("out", nargs="?")
    ap.add_argument("--zmax", type=float, default=0.03); ap.add_argument("--ymin", type=float, default=1.40)
    ap.add_argument("--max", type=float, default=75)
    a = ap.parse_args()
    h = G.Hero(a.glb); V, F, N = h.V, h.F, h.N.astype(float).copy()
    wid = G.weld(V); comp = G.components(F, wid)
    dom = h.J[np.arange(len(V)), h.W.argmax(1)]; names = np.array(h.jnames)[dom]
    fb = names[F[:, 0]]
    skin = np.bincount(comp[np.all(names[F] == "Head", axis=1)]).argmax()
    ok_comp = set(np.unique(comp[fb == "neck_01"]).tolist()) | {int(skin)}
    vc = np.full(len(V), -1); vc[F.ravel()] = np.repeat(comp, 3)
    sel = np.isin(vc, list(ok_comp)) & (V[:, 2] < a.zmax) & (V[:, 1] > a.ymin) & np.isin(names, ["Head", "neck_01", "spine_03", "clavicle_l", "clavicle_r"])
    idx = np.nonzero(sel)[0]; order = idx[np.argsort(wid[idx], kind="stable")]
    cut = np.nonzero(np.diff(wid[order]))[0] + 1
    done = 0; worst = 0.0; left = 0
    for g in np.split(order, cut):
        if len(g) < 2: continue
        n = N[g]; ang = float(np.degrees(np.arccos(np.clip((n @ n.T).min(), -1, 1))))
        if ang < 0.5: continue
        if ang > a.max: left += 1; continue
        m = n.sum(0); l = np.linalg.norm(m)
        if l < 1e-6: left += 1; continue
        N[g] = m / l; done += 1; worst = max(worst, ang)
    j, b = G.load(a.glb); b = bytearray(b)
    prim = max((p for m in j["meshes"] for p in m["primitives"]), key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])
    G.write_acc(b, j, prim["attributes"]["NORMAL"], N.astype(np.float32))
    G.save(a.out or a.glb, j, b)
    print(f"{os.path.basename(a.glb)}: {done} coincident skin vertex groups given one normal (widest split closed {worst:.0f} deg); "
          f"{left} left as hard edges (> {a.max:.0f} deg)")


if __name__ == "__main__":
    main()
