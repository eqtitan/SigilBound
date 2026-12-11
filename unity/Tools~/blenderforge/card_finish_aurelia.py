"""card_finish_aurelia.py IN.glb OUT.glb [--helm] : Aurelia's generated body, finished to her card (metres at 1.85 m, front = -y).
- The generator fused the war skirt into one plain sheet in front and one behind. Both are cut off under the belt and the cuts
  closed; accessory_attach.py --strips hangs the card's separate studded leather strips there.
- The armour's back, which the image never showed, came out dull brown: it takes the front's gold, its grooves kept.
- Her hair bun stuck out through the back of the helm as a grey patch: it is pressed flat inside it.
- Her eyes came out as two dark smudges: skin, brows and the card's brown eyes are painted at the generated sockets.
--shield: the shield's own file; the dark spikes at its sun's leaf tips are pressed down.
--helm: the helm's own file; the pink smudges of its paint and stray dark flakes on its outside turn to gold."""
import sys, os, bpy, bmesh, numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from paint_map import texel_map
src, dst = sys.argv[1:3]; GOLD = np.array([1.36, 1.13, .51])   # the front's gold, mean 1
S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src); o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons))
mw = o.matrix_world.copy(); P = np.array([list(mw @ v.co) for v in o.data.vertices]); lo = P.min(0); k = 1.85 / np.ptp(P[:, 2]); mid = (P.min(0) + P.max(0)) / 2
def q(v): p = mw @ v.co; return (p.x - mid[0]) * k, (p.y - mid[1]) * k, (p.z - lo[2]) * k
im, px, pos = texel_map(o, (P - [mid[0], mid[1], lo[2]]) * k); C = px[..., :3]; on = ~np.isnan(pos[..., 0]); X, Y, Z = np.nan_to_num(pos).transpose(2, 0, 1); L = C.mean(2); r, g, b = C.transpose(2, 0, 1)
def save():
    im.pixels[:] = px.ravel(); im.update(); im.pack(); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=dst, use_selection=True, export_format="GLB", export_image_format="AUTO")
if "--shield" in sys.argv:   # the sun's leaf tips stand up from the shield as thin dark spikes: pressed down to 1.2 cm over the face around them
    Q = np.array([q(v) for v in o.data.vertices]) / 1.85; f_ = Q[:, 1] < np.median(Q[:, 1]) + .02; R_ = np.hypot(Q[:, 0], Q[:, 2] - Q[f_][np.argmin(Q[f_][:, 1])][2]); inv = mw.inverted(); n_ = 0
    for v, a, rr in zip(o.data.vertices, Q, R_):
        if rr < .125: continue
        nb = Q[(np.hypot(Q[:, 0] - a[0], Q[:, 2] - a[2]) < .075) & f_, 1]
        if len(nb) < 5: continue
        lim = np.percentile(nb, 65) - .009
        if a[1] < lim: v.co = inv @ (mw @ v.co + Vector((0, (lim - a[1]) * .92 * 1.85 / k, 0))); n_ += 1
    print("[card] shield spike vertices pressed", n_, "of", len(Q), "boss at", round(float(Q[f_][np.argmin(Q[f_][:, 1])][2]), 2)); save(); sys.exit()
if "--helm" in sys.argv:
    w = (S(.60, .80, b / np.maximum(g, .02)) * S(1.2, 1.4, r / np.maximum(g, .02)) * (r > .2))[..., None]; print("[card] helm pink texels", int((w > .5).sum()))
    C[:] = C * (1 - w) + np.clip(np.maximum(L, .36)[..., None] * GOLD, 0, 1) * w
    from mathutils.bvhtree import BVHTree
    me = o.data; tree = BVHTree.FromPolygons([mw @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons]); uv = me.uv_layers.active.data; H, W = L.shape; n_ = 0; nm = mw.to_3x3()
    for t in me.loop_triangles:
        c = sum((mw @ me.vertices[i].co for i in t.vertices), Vector()) / 3; n = (nm @ t.normal).normalized(); out = Vector((c.x - mid[0], c.y - mid[1], 0))
        if n.dot(out.normalized()) < .35 or tree.ray_cast(c + n * 1e-3, n)[0] is not None: continue
        u = np.array([uv[l].uv[:] for l in t.loops]) * [W, H]; x0, y0 = np.maximum(u.min(0).astype(int) - 2, 0); x1, y1 = np.minimum(u.max(0).astype(int) + 3, [W, H]); m = u.mean(0).astype(int)
        if L[min(m[1], H - 1), min(m[0], W - 1)] > .16: continue
        x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5); d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
        if abs(d) < 1e-9: continue
        b_ = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c_ = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = 2 / np.sqrt(abs(d)) + .01
        C[y0:y1, x0:x1][(b_ > -e) & (c_ > -e) & (b_ + c_ < 1 + e)] = GOLD * .40; n_ += 1
    print("[card] dark flakes on the helm's outside", n_); save(); sys.exit()
tas = (np.abs(X) > .098 + .13 * np.maximum(0, 1.15 - Z)) & (Z > .80) & (Z < 1.17)   # the tassets are gold however brown they came out
metal = on * np.maximum(S(1.55, 1.40, r / np.maximum(g, .01)), tas * S(1.02, 1.12, r / np.maximum(b, .01))) * S(1.08, 1.25, r / np.maximum(b, .01)) * S(.035, .07, L) * (Z < 1.70) * ~((np.abs(X) < .12) & (Z > 1.55))
gain = np.where(np.abs(X) < .155, np.where(Z > 1.2, 1.65, 2.2), np.where(Z > 1.2, np.where(np.abs(X) > .46, 1.9, 2.5), 2.25))
w = (metal * S(-.005, .065, Y - .03 * (np.abs(X) > .155) * (Z > 1.2)))[..., None]; print("[card] gold back texels", int((w > .5).sum()))
C[:] = C * (1 - w) + np.clip(np.minimum(L * gain, .62)[..., None] * (GOLD * .8 + .2 * C / np.maximum(L, .02)[..., None]), 0, 1) * w
# hairline scratches of the generated paint on the gold: a closing 9 texels wide takes lines thinner than that, the plate grooves stay
def mm(A, f, n=4):
    for ax in (0, 1): A = f.reduce([np.roll(A, d, ax) for d in range(-n, n + 1)])
    return A
L2 = C.mean(2); cl = mm(mm(L2, np.maximum), np.minimum); gm = on * S(1.12, 1.3, r / np.maximum(b, .01)) * (mm(L2, np.maximum) > .22) * (Z < 1.70) * ~((np.abs(X) < .12) & (Z > 1.50))
w = (gm * S(.72, .58, L2 / np.maximum(cl, .02)))[..., None]; print("[card] hairline texels", int((w > .5).sum()), "of", int(on.sum())); C[:] = C * (1 - w) + np.clip(cl[..., None] * (GOLD * .9 + .1), 0, 1) * w
def put(w, col): w = np.clip(w, 0, 1)[..., None]; C[:] = C * (1 - w) + np.array(col) * w
put(on * S(.105, .085, np.abs(X)) * S(1.00, 1.03, Z) * S(1.22, 1.20, Z) * S(.13, .08, L), [.25, .155, .11])   # leather, not black cloth, behind the strips' tops
face = on * (Y < -.03) * (np.abs(X) < .075); skin = np.median(C[(face > 0) & (np.abs(X) < .02) & (Z > 1.735) & (Z < 1.765)], 0); print("[card] skin", skin.round(2))
for sx in (-1, 1):
    ex, ez = X * sx - .037, Z - 1.712; lid = .0078 * np.clip(1 - (ex / .0165) ** 2, 0, 1) ** .6; low = .0052 * np.clip(1 - (ex / .0165) ** 2, 0, 1) ** .7; up = ez - .0012 - .08 * ex
    put(face * S(1.15, .75, np.hypot(ex / .030, (ez - .004) / .0225)), skin * .97); put(face * .38 * S(1.1, .4, np.hypot(ex / .022, (ez - .003) / .0125)), skin * np.array([.55, .45, .42]))
    eye = face * S(.0007, -.0007, np.maximum(up - lid, -low - up)) * (np.abs(ex) < .0165); put(eye, [.80, .76, .72]); d = np.hypot(ex + .0005, up - .0008); put(eye * S(.0068, .0056, d), [.30, .18, .09]); put(eye * S(.0034, .0024, d), [.03, .02, .02])
    put(eye * .45 * S(lid - .0032, lid - .0008, up), [.15, .10, .08]); put(eye * S(.0019, .0011, np.hypot(ex + .0005 - .0022, up - .0034)), [.95, .95, .95])
    put(face * S(.0015, .0007, np.abs(up - lid - .0004)) * (np.abs(ex) < .0172), [.10, .06, .05]); put(face * .4 * S(.0011, .0004, np.abs(up + low)) * (np.abs(ex) < .015), [.35, .20, .16])
    t = np.clip((ex + .019) / .042, 0, 1); bz = .0165 + .0075 * np.sin(t * 2.4) - .002; put(face * .85 * S(1.1, .7, np.abs(ez - bz) / (.0031 * (1 - .65 * t))) * (ex > -.019) * (ex < .023), [.30, .19, .10])
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
# the leggings have a sharp fold over each kneecap that stands up as a chip in a lunge: the cloth there is smoothed
kn = [v for v in bm.verts if .515 < q(v)[2] < .64 and q(v)[1] < .015 and abs(q(v)[0]) < .30]; rim_ = {v for v in kn if any(.515 >= q(e.other_vert(v))[2] for e in v.link_edges)}; kn = [v for v in kn if v not in rim_]
for _ in range(14): bmesh.ops.smooth_vert(bm, verts=kn, factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
print("[card] knee vertices smoothed", len(kn))
# the part of each sheet below the cut that hangs together with its lower edge
def sheet(front):
    zc = .90 if front else .985
    ok = lambda x, y, z: .52 < z < zc and abs(x) < .16 and ((-.16 < y < -.075) if front else (.085 < y < .19))
    inside = {v for v in bm.verts if ok(*q(v))}; seed = [v for v in inside if q(v)[2] < .66 and abs(q(v)[0]) < .04]; seen = set(seed); st = list(seed)
    while st:
        v = st.pop()
        for e in v.link_edges:
            w = e.other_vert(v)
            if w in inside and w not in seen: seen.add(w); st.append(w)
    return seen
for front in (True, False):
    d = sheet(front); print("[card] sheet", "front" if front else "back", len(d), "vertices cut"); bmesh.ops.delete(bm, geom=list(d), context="VERTS")
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); print("[card] left open", sum(x.is_boundary for x in bm.edges))
n_ = 0
for v in bm.verts:
    x, y, z = q(v)
    if z > 1.60 and y > .06: v.co = mw.inverted() @ (mw @ v.co + Vector((0, -(y - .06) * .85 * min(1, (z - 1.60) / .05) / k, 0))); n_ += 1
print("[card] bun vertices pressed in", n_)
# her hands came out flat and open: both are cut at the cuff and a closed gauntlet fist takes their place (gauntlet_fist.py)
caps = []
for sx in (-1, 1):
    pw = mw.inverted() @ Vector((sx * .694 / k + mid[0], 0, 0)); nw = (mw.inverted().to_3x3() @ Vector((sx, 0, 0))).normalized()
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=pw, plane_no=nw, clear_outer=True)
    caps += bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)["faces"]
print("[card] hands cut, left open", sum(x.is_boundary for x in bm.edges)); uvl = bm.loops.layers.uv.active
# a free square of the texture for the fists (the cut apron's own area): both hands share it
H, W = L.shape; N = 256; used = np.zeros((N, N), bool)
for f in bm.faces:
    u = np.array([l[uvl].uv[:] for l in f.loops]) * N; x0, y0 = np.clip(np.floor(u.min(0) - 1.2).astype(int), 0, N - 1); x1, y1 = np.clip(np.ceil(u.max(0) + 1.2).astype(int), 0, N); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5); ins = np.ones(x.shape, bool); m = len(u); ar = sum(u[i, 0] * u[(i + 1) % m, 1] - u[(i + 1) % m, 0] * u[i, 1] for i in range(m))
    for i in range(m):
        e = u[(i + 1) % m] - u[i]; ins &= np.sign(ar) * (e[0] * (y - u[i, 1]) - e[1] * (x - u[i, 0])) / max(np.hypot(*e), 1e-6) > -1.2
    used[y0:y1, x0:x1] |= ins
D_ = np.zeros((N + 1, N + 1), int)
for i in range(N):
    for j in range(N): D_[i + 1, j + 1] = 0 if used[i, j] else 1 + min(D_[i, j], D_[i, j + 1], D_[i + 1, j])
i, j = np.unravel_index(D_.argmax(), D_.shape); n = D_[i, j]; u0, v0, us = (j - n) / N, (i - n) / N, n / N; print("[card] free texture square", round(us * W), "texels")
import gauntlet_fist
FP, FF, FUV, paint = gauntlet_fist.build((.700, .017, 1.432), 1100); hp = int(us * W) - 8; pic = paint(hp, np.array([1.36, 1.13, .51])); y_, x_ = int(round(v0 * H)), int(round(u0 * W)); C[y_:y_ + hp, x_:x_ + hp] = pic
C[y_ + hp:y_ + hp + 8, x_:x_ + hp] = [.10, .07, .04]   # the dark inside of the cuffs
C[y_ + hp + 1:y_ + hp + 8, x_ + hp // 2:x_ + hp] = [.055, .055, .075]   # sleeve cloth
# the sleeve has a window at each elbow: a ball of the same cloth fills the joint from inside
for sx in (1, -1):
    ball = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=14, radius=1.0)["verts"]
    for v in ball: v.co = mw.inverted() @ Vector((sx * (.452 + .064 * v.co.z) / k + mid[0], (.042 + .055 * v.co.x) / k + mid[1], (1.442 + .054 * v.co.y) / k + lo[2]))
    for f in {f for v in ball for f in v.link_faces}:
        f.smooth = True
        for i, l in enumerate(f.loops): l[uvl].uv = (u0 + (hp * .75 + i % 3) / W, v0 + (hp + 4 + i // 2) / H)
for f in caps:
    if f.is_valid:
        for i, l in enumerate(f.loops): l[uvl].uv = (u0 + (40 + i % 3) / W, v0 + (hp + 3 + i % 2) / H)
for sx in (1, -1):
    vs = [bm.verts.new(mw.inverted() @ Vector((sx * p[0] / k + mid[0], p[1] / k + mid[1], p[2] / k + lo[2]))) for p in FP]
    for f, uv_ in zip(FF, FUV):
        f_, u_ = (f, uv_) if sx > 0 else (f[::-1], uv_[::-1]); nf = bm.faces.new([vs[q_] for q_ in f_]); nf.smooth = True
        for l, t in zip(nf.loops, u_): l[uvl].uv = (u0 + t[0] * hp / W, v0 + t[1] * hp / H)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(o.data); bm.free(); o.data.update(); save()
