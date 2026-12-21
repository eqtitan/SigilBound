"""Ysabeau body pass 14 (after ysabeau_sunpaint.py): hair beside and behind her left ear, as on the right.

From behind-left a pale ear tip and a strip of cheek showed between the one side lock and the back hair (real build
50807400699, stills 085, 126, 144, turntable 076, 081). Her right side never shows it: there a second side lock and a small
piece behind the ear close the gap. The left had neither. This copies those two pieces mirrored (x -> -x, normals mirrored,
winding turned, same texels; their bones Head, neck_01 and spine_03 sit on the midline, so the weights carry over unchanged).
Nothing existing moves, so no gap can open from the front.

usage: python ysabeau_earcover.py HERO.glb"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

MID = {"Head", "neck_01", "spine_03"}


def main():
    glb = sys.argv[1]; j, b = G.load(glb); h = G.Hero(glb); ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_sunpaint"), "run ysabeau_sunpaint.py first"
    assert not ex.get("ysabeau_earcover"), "this GLB already has this pass"
    V, N, UV, J, Wt, F = h.V, h.N, h.UV, h.J, h.W, h.F; jn = np.array(h.jnames)
    lab = G.components(F, G.weld(V.astype(float))); locks = {-1: [], 1: []}; behind = []
    for c in np.unique(lab):
        f = lab == c; v = np.unique(F[f]); p = V[v]; n = int(f.sum())
        if not set(jn[J[v][Wt[v] > 0]]) <= MID: continue
        side = -1 if p[:, 0].max() < 0 else 1 if p[:, 0].min() > -0.02 else 0
        if 400 <= n <= 500 and p[:, 1].max() > 1.75 and p[:, 1].min() < 1.40 and side: locks[side].append((n, c))
        if 150 <= n <= 400 and side == -1 and p[:, 1].min() > 1.45 and p[:, 1].max() < 1.72 and p[:, 2].max() < 0: behind.append(c)
    assert len(locks[-1]) == 2 and len(locks[1]) == 1 and len(behind) == 1, (locks, behind)
    extra = [c for n, c in locks[-1] if n != locks[1][0][0]]; assert len(extra) == 1, "which right lock has no twin on the left?"
    Vs, Ns, UVs, Js, Ws, Fs = [V], [N], [UV], [J], [Wt], [F]; base = len(V); note = []
    for c in (extra[0], behind[0]):
        f = F[lab == c]; v = np.unique(f); remap = -np.ones(len(V), int); remap[v] = base + np.arange(len(v)); base += len(v)
        mir = np.array([-1.0, 1.0, 1.0])
        Vs.append((V[v] * mir).astype(V.dtype)); Ns.append((N[v] * mir).astype(N.dtype)); UVs.append(UV[v]); Js.append(J[v]); Ws.append(Wt[v])
        Fs.append(remap[f][:, ::-1].astype(F.dtype)); note.append(f"piece {int(c)}: +{len(f)} triangles, +{len(v)} vertices")
    V2, N2, UV2, J2, W2, F2 = (np.concatenate(a) for a in (Vs, Ns, UVs, Js, Ws, Fs))
    out = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2)
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_earcover"] = 1; G.save(glb, j, out)
    print(f"[earcover] mirrored to her left: {'; '.join(note)} ({len(F)} -> {len(F2)} triangles, {len(V)} -> {len(V2)} vertices)")


if __name__ == "__main__":
    main()
