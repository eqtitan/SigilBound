"""Morwenna's back-of-arm nub (L371): morw_vfill.py's pale patch over the V-dip of her right arm band was laid two-sided (6 faces
each way on the same spot, back to back, own vertex sets since 68a32929), and the two copies fight in the depth test. Drop
both copies (every face whose welded corners another face repeats); her tear line keeps holes=0 without them. Keeping only
the outward copy opened 5 cm of edge (holes=5), so both go.
    python morw_dropvfill.py SRC_HD.glb DST_HD.glb"""
import sys, os, numpy as np
from collections import defaultdict
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

src, dst = sys.argv[1:3]
h = G.Hero(src); j, b = G.load(src); V, F = h.V, h.F
wid = G.weld(V); key = defaultdict(list)
for fi, f in enumerate(F): key[tuple(sorted(wid[f]))].append(fi)
pairs = [g for g in key.values() if len(g) == 2]
drop = [x for g in pairs for x in g]
keep = np.ones(len(F), bool); keep[drop] = False
G.save(dst, j, G.set_geometry(j, b, V, h.N, h.UV, h.J, h.W, F[keep]))
print(f"[onesided] {len(pairs)} back-to-back pairs; dropped both copies ({sorted(drop)}); {keep.sum()} faces")
