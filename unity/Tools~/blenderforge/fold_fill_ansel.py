"""Ansel v2.1 robe fold (regen-a, 2026-12-18): the remeshed robe folds in on itself at the hips' flared side seams (right side
worst). The game culls back faces, so from behind the camera looks past the flap into the fold, whose faces are dark red paint
(84,15,20), turned away from the light and black in the baked AO: a black slit under the belt in every back frame (real build,
run 50414128313). Geometry stays (tunic length and tear unchanged): the texels of the fold faces (robe faces in the hip band
whose normal ray hits other mesh within REACH) are brought up to the median colour of the open robe round them (gain per
texel, detail kept), and the AO there is raised to at least AOMIN.
    py fold_fill_ansel.py HERO.glb ALBEDO_IN ALBEDO_OUT AO_IN AO_OUT [--reach 0.05] [--aomin 0.8] [--debug MASK.png]"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from PIL import Image, ImageDraw
ap = argparse.ArgumentParser()
for k in ("glb", "alb", "alb_out", "ao", "ao_out"): ap.add_argument(k)
ap.add_argument("--reach", type=float, default=0.05); ap.add_argument("--aomin", type=float, default=0.8); ap.add_argument("--debug"); ap.add_argument("--glb_out"); ap.add_argument("--bend", type=float, default=0.8)
a = ap.parse_args()
j, b = g.load(a.glb); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
P = g.acc(j, b, A["POSITION"]).astype(float); UV = g.acc(j, b, A["TEXCOORD_0"]).astype(float)
F = g.acc(j, b, p["indices"]).reshape(-1, 3).astype(np.int64)
names = [j["nodes"][k]["name"] for k in j["skins"][0]["joints"]]; JN = g.acc(j, b, A["JOINTS_0"]); WT = g.acc(j, b, A["WEIGHTS_0"])
robeb = [names.index(n) for n in ("pelvis", "thigh_l", "thigh_r", "spine_01") if n in names]
rw = np.zeros(len(P))
for k in robeb: rw += (WT * (JN == k)).sum(1)
alb = np.asarray(Image.open(a.alb).convert("RGB")).astype(float); H, W = alb.shape[:2]
C = P[F].mean(1); fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); fu = fn / (np.linalg.norm(fn, axis=1, keepdims=True) + 1e-15)
uvc = UV[F].mean(1); col = alb[np.clip((uvc[:, 1] * H).astype(int), 0, H - 1), np.clip((uvc[:, 0] * W).astype(int), 0, W - 1)]
red = (col[:, 0] > 1.8 * col[:, 1]) & (col[:, 0] > 30)
band = (C[:, 1] > 0.65) & (C[:, 1] < 1.05) & (np.abs(C[:, 0]) > 0.12) & (np.abs(C[:, 0]) < 0.45) & (rw[F].min(1) > 0.5) & red
pool = np.nonzero((C[:, 1] > 0.5) & (C[:, 1] < 1.2))[0]; T = P[F[pool]]; e1 = T[:, 1] - T[:, 0]; e2 = T[:, 2] - T[:, 0]
def first_hit(o, d):
    h = np.cross(d, e2); aa = (e1 * h).sum(1); ok = np.abs(aa) > 1e-12; f = 1 / np.where(ok, aa, 1); s = o - T[:, 0]
    u = f * (s * h).sum(1); q = np.cross(s, e1); v = f * (q @ d); t = f * (e2 * q).sum(1)
    t = np.where(ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-4), t, np.inf); return t.min()
cand = np.nonzero(band)[0]
fold = np.array([t for t in cand if first_hit(C[t] + fu[t] * 1e-4, fu[t]) < a.reach], np.int64)
openr = np.array([t for t in cand if t not in set(fold.tolist())], np.int64)
target = np.median(col[openr], 0); print("[fold] band", len(cand), "fold faces", len(fold), "open robe median", target.round())
mask = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mask)
for t in fold: d.polygon([tuple(x) for x in UV[F[t]] * [W, H]], fill=255)
from scipy.ndimage import binary_dilation
m = binary_dilation(np.asarray(mask) > 0, iterations=2)
# only texels that are robe-red (no trim gold, no other island)
lum = alb.mean(2); redt = (alb[..., 0] > 1.6 * alb[..., 1]) & (alb[..., 0] > 25); m &= redt
cur = alb[m]; tl = target.mean(); gain = np.clip(tl / np.maximum(cur.mean(1), 1), 1.0, 2.6)
alb2 = alb.copy(); alb2[m] = np.clip(cur * gain[:, None] * 0.6 + target * 0.4, 0, 255)
Image.fromarray(alb2.astype(np.uint8)).save(a.alb_out, quality=95)
ao = Image.open(a.ao).convert("L"); aw, ah = ao.size
mk = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).resize((aw, ah), Image.BILINEAR)) > 40
aoa = np.asarray(ao).astype(float); aoa[mk] = np.maximum(aoa[mk], a.aomin * 255)
Image.fromarray(aoa.astype(np.uint8)).save(a.ao_out, quality=95)
print("[fold] texels", int(m.sum()), "AO texels raised", int(mk.sum()))
if a.debug: Image.fromarray((m * 255).astype(np.uint8)).save(a.debug)

# normals: the fold's vertices turn toward the robe's outward (radial) direction, so the light reaches into the fold like the
# open robe round it (positions untouched: tear and gear unchanged)
if a.glb_out:
    binb = bytearray(b); N = g.acc(j, binb, A["NORMAL"]).astype(float)
    infold = np.zeros(len(P)); allc = np.zeros(len(P))
    np.add.at(infold, F[fold].ravel(), 1.0); np.add.at(allc, F[np.nonzero(band)[0]].ravel(), 1.0)
    share = np.where(allc > 0, infold / np.maximum(allc, 1), 0.0)
    rad = np.c_[P[:, 0], np.zeros(len(P)) + 0.0, P[:, 2] + 0.02]; rad /= np.linalg.norm(rad, axis=1, keepdims=True) + 1e-9
    w = (a.bend * share)[:, None]; N2 = N * (1 - w) + rad * w; N2 /= np.linalg.norm(N2, axis=1, keepdims=True) + 1e-12
    print("[fold] bent normals on", int((share > 0).sum()), "vertices")
    while len(binb) % 4: binb.append(0)
    data = np.ascontiguousarray(N2, np.float32).tobytes(); off = len(binb); binb += data
    j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": 34962})
    j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(N2), "type": "VEC3"})
    A["NORMAL"] = len(j["accessors"]) - 1; j["buffers"][0]["byteLength"] = len(binb); g.save(a.glb_out, j, binb)
