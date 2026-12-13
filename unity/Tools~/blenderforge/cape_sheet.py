# Cut a cloth sheet to a cut-out image's outline (gear physics, Vorgrim's cape 2026-12-13, L304): an even mesh for spring
# chains whose outline - the torn hem included - is the approved image's, so the image maps on it 1:1.
# Interior points every STEP px, outline points every EDGE px, Delaunay (Blender's mathutils), triangles kept only inside.
#   blender -b --python cape_sheet.py -- IMAGE.png OUT.json [STEP 16] [EDGE 6] [OPEN 16]
# OPEN (px): the outline is opened with a disc of that radius first, so torn points thinner than 2*OPEN are cut off - seen
# edge-on in a roll or a fall, thin hem points read as long needles (review 2026-12-13); the broader tears stay.
import bpy, sys, json, numpy as np
from mathutils.geometry import delaunay_2d_cdt
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
src, out = a[0], a[1]; STEP = int(a[2]) if len(a) > 2 else 16; EDGE = int(a[3]) if len(a) > 3 else 6; OPEN = int(a[4]) if len(a) > 4 else 16
img = bpy.data.images.load(src); w, h = img.size
px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px)
m = px.reshape(h, w, 4)[::-1, :, 3] > 0.5            # rows top-down, like the image
def erode(b, r):
    o = b.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            o &= np.roll(np.roll(b, dy, 0), dx, 1)
    return o
def erode_disc(b, r, val=True):
    o = b.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r: o = (o & np.roll(np.roll(b, dy, 0), dx, 1)) if val else (o | np.roll(np.roll(b, dy, 0), dx, 1))
    return o
if OPEN > 0: m = erode_disc(erode_disc(m, OPEN), OPEN, False)   # opening: erode, then dilate
inner = erode(m, max(1, STEP // 3)); edge = m & ~erode(m, 1)
pts, seen = [], set()
for y in range(STEP // 2, h, STEP):
    for x in range(STEP // 2, w, STEP):
        if inner[y, x]: pts.append((x + 0.5, y + 0.5))
ys, xs = np.nonzero(edge)
for y, x in zip(ys, xs):
    k = (x // EDGE, y // EDGE)
    if k not in seen: seen.add(k); pts.append((x + 0.5, y + 0.5))
res = delaunay_2d_cdt([Vector(p) for p in pts], [], [], 0, 1e-4)
V = [(v.x, v.y) for v in res[0]]
inside = lambda x, y: 0 <= int(y) < h and 0 <= int(x) < w and m[int(y), int(x)]
tris = []
for f in res[2]:
    if len(f) != 3: continue
    P = [V[i] for i in f]
    if max(((P[i][0] - P[(i + 1) % 3][0]) ** 2 + (P[i][1] - P[(i + 1) % 3][1]) ** 2) ** 0.5 for i in range(3)) > 2.2 * STEP: continue
    probes = [((P[0][0] + P[1][0] + P[2][0]) / 3, (P[0][1] + P[1][1] + P[2][1]) / 3)] + [((P[i][0] + P[(i + 1) % 3][0]) / 2, (P[i][1] + P[(i + 1) % 3][1]) / 2) for i in range(3)]
    if all(inside(*q) for q in probes): tris.append(list(f))
used = sorted({i for t in tris for i in t}); remap = {o: n for n, o in enumerate(used)}
json.dump({"w": w, "h": h, "verts": [[round(V[i][0], 2), round(V[i][1], 2)] for i in used], "tris": [[remap[i] for i in t] for t in tris]}, open(out, "w"))
print(f"SHEET {len(used)} verts, {len(tris)} triangles from {w}x{h} (step {STEP}, edge {EDGE}, open {OPEN})")
