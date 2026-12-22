"""Adds empty rows under a hero's texture (Ambrose: 57% full, yet no free spot of 140 x 160 for a face piece of its own). Every
map grows by the same share and the UVs shrink to match, so nothing on the model changes; face_chart.py then uses the new rows.

Every map ends on a multiple of 4 (KTX2 blocks); pick NEW_HEIGHT so that all of them do without rounding if you can.

    py atlas_grow.py HERO.glb OUT.glb NEW_HEIGHT --map IN OUT [--map ...]     (first map = albedo, NEW_HEIGHT in its pixels)"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("height", type=int); ap.add_argument("--map", nargs=2, action="append"); a = ap.parse_args()
assert a.height % 4 == 0; H = Image.open(a.map[0][0]).height; k = a.height / H; assert k > 1
for i, (src, dst) in enumerate(a.map):
    im = Image.open(src); m = np.asarray(im); n = round(m.shape[0] * k / 4) * 4; pad = np.repeat(m[-1:], n - m.shape[0], 0)          # the last row runs on: no dark edge
    O = Image.fromarray(np.concatenate([m, pad])); print(src[-24:], im.size, "->", O.size)
    if dst.endswith(".png"): O.save(dst, optimize=True)
    else: O.save(dst, "JPEG", quality=88 if i else 95, optimize=True, comment=b"sb-tex-v1")                                   # face_chart.py writes the final q82
h = G.Hero(a.src); U = h.UV.astype(np.float32).copy(); U[:, 1] /= k; j, b = G.load(a.src); b = bytearray(b)
G.write_acc(b, j, j["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_0"], U); G.save(a.dst, j, b)
