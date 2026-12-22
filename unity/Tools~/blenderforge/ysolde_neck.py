"""Ysolde's neck: a hair-brown prong lay across the skin below the jaw and a torn flap stuck out of the collar. Both are pulled back
along themselves into the cloth they grow from; no triangle is added or removed.

    py ysolde_neck.py SRC.glb DST.glb"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
src, dst = sys.argv[1:3]; h = G.Hero(src); j, b = G.load(src); b = bytearray(b); A = j["meshes"][0]["primitives"][0]["attributes"]; V = h.V.astype(float).copy()
# box of the piece, then its root: whatever lies past the root plane is folded back to it, deeper in with distance
for lo, hi, root, back in ((( -.0465, 1.626, .043), (-.0305, 1.6455, .0645), np.array([-.050, 1.644, .046]), .25), ((.0325, 1.594, .060), (.0400, 1.6125, .083), np.array([.046, 1.606, .066]), .30)):
    m = ((V >= lo) & (V <= hi)).all(1); V[m] = root + (V[m] - root) * back; print(int(m.sum()), "vertices tucked in")
G.write_acc(b, j, A["POSITION"], V); G.save(dst, j, b)
