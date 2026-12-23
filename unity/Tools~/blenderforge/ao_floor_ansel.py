"""Ansel v2.1 AO floor (regen-a, 2026-12-18). bake-maps bakes AO on the bind T-pose. There Ansel's bell-sleeve drapes hang a
few cm beside the flared robe, so the drapes' inner faces and the robe's side panels came out near black (AO 3-25 of 255).
In play the arms move, those faces open up, and the hero shader multiplies the ambient light by the AO: from behind the right
drape read as a black slit under the belt in every back frame (real build, run 50414128313). This raises the AO of the arm
faces (upperarm/lowerarm/hand weighted) and of the robe's hip band to at least FLOOR, feathered 2 px, leaving every other
texel as baked. Geometry, albedo and UVs are untouched.
    py ao_floor_ansel.py HERO.glb AO_IN.jpg AO_OUT.jpg [--floor 0.55] [--y 0.6,1.1]"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from PIL import Image, ImageDraw, ImageFilter
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("ao"); ap.add_argument("out")
ap.add_argument("--floor", type=float, default=0.55); ap.add_argument("--y", default="0.6,1.1")
a = ap.parse_args(); y0, y1 = (float(v) for v in a.y.split(","))
j, b = g.load(a.glb); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
P = g.acc(j, b, A["POSITION"]); UV = g.acc(j, b, A["TEXCOORD_0"]); F = g.acc(j, b, p["indices"]).reshape(-1, 3)
names = [j["nodes"][k]["name"] for k in j["skins"][0]["joints"]]; JN = g.acc(j, b, A["JOINTS_0"]); WT = g.acc(j, b, A["WEIGHTS_0"])
def wsum(prefixes):
    ks = [i for i, n in enumerate(names) if n and n.startswith(prefixes)]; return (WT * np.isin(JN, ks)).sum(1)
arm = wsum(("upperarm", "lowerarm", "hand"))
robe = wsum(("pelvis", "thigh", "spine_01"))
C = P[F].mean(1)
sel = (arm[F].mean(1) > 0.5) | ((robe[F].mean(1) > 0.5) & (C[:, 1] > y0) & (C[:, 1] < y1))
ao = Image.open(a.ao).convert("L"); w, h = ao.size
S = 4; mask = Image.new("L", (w * S, h * S), 0); d = ImageDraw.Draw(mask)
for t in np.nonzero(sel)[0]: d.polygon([tuple(x) for x in UV[F[t]] * [w * S, h * S]], fill=255)
m = np.asarray(mask.resize((w, h), Image.BOX).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1))).astype(float) / 255
aoa = np.asarray(ao).astype(float); fl = a.floor * 255
new = aoa * (1 - m) + np.maximum(aoa, fl) * m
print("[ao-floor] faces", int(sel.sum()), "texels raised", int((new > aoa + 1).sum()), "of", w * h)
Image.fromarray(np.clip(new, 0, 255).astype(np.uint8)).save(a.out, "JPEG", quality=88, optimize=True, progressive=True, comment=b"sb-tex-v1")
