"""Ilsabet's painted detail (regen worker A, 2026-12-11; her reviewer's notes): what the generator left as smooth shapes, drawn in code
where it lies on her body, no image call.

    blender -b --python detail_ilsabet.py -- HERO.glb IN.jpg OUT.jpg
  hair    near-black strands that run down from the crown, a broken highlight ring (it read as a grey hood)
  steel   deeper darks, highlights kept (it read as flat mid-grey)
  hands   finger and knuckle plates on both closed gauntlets; feet: sabaton plates and a sole; shins: the seam of the two greave halves
"""
import bpy, sys, numpy as np
from PIL import Image
glb, src, dst = sys.argv[sys.argv.index("--") + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons)); me = o.data
names = {g.index: g.name for g in o.vertex_groups}
V = np.array([(v.co.x, v.co.z, -v.co.y) for v in me.vertices]); NV = np.array([(v.normal.x, v.normal.z, -v.normal.y) for v in me.vertices])
share = lambda f: np.array([sum(g.weight for g in v.groups if f(names[g.group])) for v in me.vertices])
BW = np.stack([share(lambda n: n == "Head"), share(lambda n: n.startswith("hand")), share(lambda n: n.startswith(("foot", "ball"))), share(lambda n: n.startswith("calf"))], 1)
D = np.concatenate([V, NV, BW], 1); uv = me.uv_layers.active.data; me.calc_loop_triangles()
im = Image.open(src).convert("RGB"); W, H = im.size; a = np.asarray(im).astype(np.float32) / 255; Q = np.full((H, W, D.shape[1]), np.nan, np.float32)
for t in me.loop_triangles:
    q = np.array([(uv[l].uv[0] * W - .5, (1 - uv[l].uv[1]) * H - .5) for l in t.loops]); P = D[list(t.vertices)]
    if q[:, 0].mean() > .667 * W: continue                                          # flail, rims, gem and cloth have their own textures
    d = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
    x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(q.max(0)).astype(int) + 2, (W, H))
    if abs(d) < 1e-9 or x1 <= x0 or y1 <= y0: continue
    X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
    b = ((X - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (Y - q[0, 1])) / d; c = ((q[1, 0] - q[0, 0]) * (Y - q[0, 1]) - (X - q[0, 0]) * (q[1, 1] - q[0, 1])) / d
    m = (b > -.02) & (c > -.02) & (b + c < 1.02); Q[Y[m], X[m]] = P[0] + b[m][:, None] * (P[1] - P[0]) + c[m][:, None] * (P[2] - P[0])
for _ in range(4):
    for ax, st in ((0, 1), (0, -1), (1, 1), (1, -1)): r = np.roll(Q, st, ax); e = np.isnan(Q[..., 0]); Q[e] = r[e]
ok = ~np.isnan(Q[..., 0]); Q = np.nan_to_num(Q); x, y, z = Q[..., 0], Q[..., 1], Q[..., 2]; nz = Q[..., 5]; head, hand, foot, calf = (Q[..., 6 + k] for k in range(4))
S = lambda v, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((v - lo) / (hi - lo), 0, 1)); line = lambda v, at, w: np.exp(-((v - at) / w) ** 2)
lum = a.mean(-1); warm = (a[..., 0] - a[..., 2]) / np.maximum(a.max(-1), .02); rng = np.random.default_rng(7)
def noise1(u, n):   # smooth, wraps round the head
    g = rng.random(n); u = (u % 1) * n; i = u.astype(int) % n; f = u - np.floor(u); f = f * f * (3 - 2 * f); return g[i] * (1 - f) + g[(i + 1) % n] * f
# hair: everything of the head that is neither skin nor the painted face
px, py = 512 + x * 1024 / .3, 512 - (y - 1.69) * 1024 / .3; poly = [(376, 128), (500, 188), (610, 244), (700, 325), (735, 440), (684, 640), (575, 742), (498, 754), (415, 738), (322, 640), (266, 440), (282, 260)]
ins = np.zeros((H, W), bool)
for i in range(len(poly)):
    (xa, ya), (xb, yb) = poly[i], poly[(i + 1) % len(poly)]; ins ^= ((ya > py) != (yb > py)) & (px < (xb - xa) * (py - ya) / (yb - ya + 1e-9) + xa)
face = ins & (z > .02) & (nz > -.1); hair = ok & (head > .5) & ~face & (y > 1.565) & (lum < .42) & (warm < .52)
hair = hair & ~((y < 1.625) & (z > -.035) & (abs(x) < .080))                          # throat and the hair edge on it: speckled by the skin test
ph = np.arctan2(x - .012, z + .015) / (2 * np.pi) + .010 * np.sin(y * 34) + .004 * np.sin(y * 90 + 2)
st = .50 * noise1(ph, 46) + .32 * noise1(ph + .3, 110) + .18 * noise1(ph + .7, 240); st = (st - .5) * 2
ring = np.exp(-((y - 1.775 - .012 * st) / .022) ** 2) * S(st, -.3, .7); tip = S(1.655 - y, 0, .06)
hc = np.array([.128, .092, .080]) * (1 + .95 * st)[..., None] * (1 - .30 * tip)[..., None] + np.array([.20, .145, .115]) * (ring * 1.05)[..., None]
k = np.where(hair, .88, 0)[..., None]; old = np.clip(lum / max(float(np.median(lum[hair])), .05), .7, 1.4)[..., None]; a = a * (1 - k) + hc * old * k
# steel
steel = np.where(ok & ~hair & ~face & (head < .5), np.clip(1 - warm / .34, 0, 1), 0); f = .60 + .62 * S(lum, .16, .40)
a = a * (1 - steel[..., None]) + a * f[..., None] * np.array([.97, .98, 1.02]) * steel[..., None]
# the face picture's light-grey background bled onto hair tips and collar; a pale smudge was left above the gem
pale = np.where(ok & ~face, S(lum, .24, .34) * S(.30 - warm, 0, .08) * S(y, 1.535, 1.55) * S(.125 - abs(x), 0, .01) * S(1.68 - y, 0, .02), 0)
smudge = np.where(ok, S(.030 - abs(x), 0, .010) * S(y, 1.52, 1.53) * S(1.575 - y, 0, .012) * S(z, .04, .06) * S(lum, .18, .26), 0)
k = np.maximum(pale, smudge)[..., None]; a = a * (1 - k) + np.array([.155, .150, .145]) * k
# lines: a dark groove with a lit edge beside it
def groove(mask, v, ats, w, dark=.62, lit=.16):
    global a
    g = sum(line(v, t, w) for t in ats); e = sum(line(v, t + 1.9 * w, w * .8) for t in ats); a = a * (1 - dark * np.clip(g, 0, 1) * mask)[..., None] + (lit * np.clip(e, 0, 1) * mask)[..., None] * np.array([.95, 1, 1.05])
ax = abs(x); hm = S(hand, .5, .9)
groove(hm * S(ax, .640, .652), z, (-.047, -.022, .003), .0026, .62, .07)                        # four fingers, stacked along the handle
groove(hm * S(y, 1.440, 1.455), ax, (.640,), .0028, .6, .07); groove(hm * S(ax, .66, .67) * S(1.475 - y, 0, .01), y, (1.430, 1.458), .0024, .42, .04)   # knuckle line, finger joints
fm = S(foot, .5, .9); bow = z - .9 * np.maximum(0, .05 - y) * 0 + .35 * y
groove(fm * S(y, -.020, -.012), bow, (.085, .118, .150, .182, .212), .0034, .60, .13)
a = a * (1 - .55 * fm * S(-.018 - y, -.004, .002))[..., None]
groove(S(calf, .6, .95) * S(y, .10, .12) * S(.40 - y, 0, .02), z + .10 * (y - .25), (.030,), .0034, .55, .12)
Image.fromarray((a.clip(0, 1) * 255).astype(np.uint8)).save(dst, quality=95); print(f"[detail] hair {int(hair.sum())} texels, steel {int((steel > .5).sum())}, face kept {int(face.sum())}")
