"""Fit a kit hero's forearm shield to the outer-forearm rule (owner, 2026-12-04/05): flat on the arm, face out, centred on
the forearm and no longer than the forearm allows, so it never covers the fist and reads as held in the hand.
Selects the pieces bound 100% to lowerarm_l that sit wholly above the forearm surface in the bind T-pose (the shield board,
rim, boss and bands), scales them about their own centre by SCALE (keeping the back face on the arm) and slides them so their
centre sits at FRAC of the way from the elbow to the wrist. In place, nothing else changes.
    python shield_fit.py SRC DST SCALE FRAC         (dunstan: 0.7 0.5)"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc, save, weld, components

def fit(src, dst, scale, frac):
    h = glbio.Hero(src); j, b = glbio.load(src); binb = bytearray(b)
    G = h.globals_(h.rest); pos = lambda nm: G[h.names.index(nm)][:3, 3]
    V = h.V.copy(); W = h.W; Jt = h.J
    la = h.jnames.index("lowerarm_l"); wl = (W * (Jt == la)).sum(1)
    lh, hl = pos("lowerarm_l"), pos("hand_l"); fl = np.linalg.norm(hl - lh); along = (hl - lh) / fl
    out = np.array([0.0, 1.0, 0.0]); out -= along * out.dot(along); out /= np.linalg.norm(out)   # palms down: the back of the forearm faces up
    wid = weld(V); comp = components(h.F, wid); vc = np.zeros(len(V), int)
    for k in range(3): vc[h.F[:, k]] = comp
    # the forearm's own outer surface: lowerarm-led vertices within 9 cm of the forearm axis that are not shield
    rel = V - lh; ax = rel @ along; radial = rel - np.outer(ax, along)
    hgt = radial @ out
    sel = np.zeros(len(V), bool)
    for c in np.unique(vc[wl > 0.999]):
        m = vc == c
        if (wl[m] > 0.999).mean() < 0.95: continue
        if hgt[m].min() > 0.05 and -1.0 * fl < ax[m].min() and ax[m].max() < 2.0 * fl and np.abs(radial[m]).max() < 0.5: sel |= m
    if not sel.any(): raise SystemExit("no shield pieces found")
    base = hgt[sel].min()   # the shield's back face height above the axis: kept
    c = V[sel].mean(0); cax = (c - lh) @ along
    P = V[sel] - c
    P = P * scale
    # keep the back face on the arm: after scaling, lift so the lowest point is at the old back height
    newc = c + along * (frac * fl - cax)
    Vn = P + newc
    Vn += out * (base - ((Vn - lh) @ out).min())
    V[sel] = Vn
    at = j["meshes"][0]["primitives"][0]["attributes"]
    write_acc(binb, j, at["POSITION"], V); save(dst, j, binb)
    ext = ((V[sel] - lh) @ along)
    return int(sel.sum()), round(float(ext.min() / fl), 2), round(float(ext.max() / fl), 2)

if __name__ == "__main__": print(fit(sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4])))
