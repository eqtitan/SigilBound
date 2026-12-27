"""The gear pictures: 4 slots x 5 sets, modelled here and path-traced (own art, no download).
Resources/Skin/icons/gear_<slot>_<set>.png, 256 px, clear background; the page puts the rarity's light behind them.

    python3.13 -m venv v && v/bin/pip install bpy==5.3.1 pillow numpy
    v/bin/python gear_icons.py OUT_DIR [slot_set ...]      (about 6 s a picture on 4 cores)

Each set has its own weapon, colour, stone and ornament, so a piece is known by its shape as well as its colour:
Fury spikes and red, Vigor rounded bronze and green, Bulwark heavy blue steel, Haste wings and teal, Keen points and gold."""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix, noise
from PIL import Image

SIZE, SAMPLES = 256, 72
SETS = {   # plate colour, trim colour, stone, cloth/leather, roughness
    "fury":    ("#3b3436", "#a8472c", "#ff2a12", "#4a1512", 0.34),
    "vigor":   ("#8a6a3a", "#d0a050", "#2be86a", "#2f4a26", 0.36),
    "bulwark": ("#5f7186", "#c3ccd6", "#3f9bff", "#22324c", 0.30),
    "haste":   ("#b9c6c8", "#4fb8ae", "#34f0e0", "#1f4a4c", 0.24),
    "keen":    ("#dcd6c8", "#e0a93a", "#ffd24a", "#54304f", 0.24)}
M = {}

def rgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c) + (1,)

def metal(name, hexc, rough, metallic=1.0, wear=True, bump=0.12, scale=22):
    m = bpy.data.materials.new(name); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]; b.inputs["Metallic"].default_value = metallic
    tc = n.new("ShaderNodeTexCoord"); tex = n.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = scale; tex.inputs["Detail"].default_value = 9; tex.inputs["Roughness"].default_value = 0.68
    l.new(tc.outputs["Object"], tex.inputs["Vector"])
    mix = n.new("ShaderNodeMix"); mix.data_type = "RGBA"; base = rgb(hexc)
    mix.inputs["A"].default_value = tuple(x * 0.42 for x in base[:3]) + (1,); mix.inputs["B"].default_value = tuple(min(1, x * 1.18) for x in base[:3]) + (1,)
    ramp = n.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].position = 0.34; ramp.color_ramp.elements[1].position = 0.6
    l.new(tex.outputs["Fac"], ramp.inputs["Fac"]); l.new(ramp.outputs["Color"], mix.inputs["Factor"]); col = mix.outputs["Result"]
    if wear:   # bright worn edges, dark creases
        g = n.new("ShaderNodeNewGeometry"); r2 = n.new("ShaderNodeValToRGB"); r2.color_ramp.elements[0].position = 0.51; r2.color_ramp.elements[1].position = 0.6
        l.new(g.outputs["Pointiness"], r2.inputs["Fac"]); e = n.new("ShaderNodeMix"); e.data_type = "RGBA"; e.inputs["B"].default_value = tuple(min(1, x * 1.5 + 0.16) for x in base[:3]) + (1,)
        l.new(col, e.inputs["A"]); l.new(r2.outputs["Color"], e.inputs["Factor"]); col = e.outputs["Result"]
        ao = n.new("ShaderNodeAmbientOcclusion"); ao.inputs["Distance"].default_value = 0.09; d = n.new("ShaderNodeMix"); d.data_type = "RGBA"; d.blend_type = "MULTIPLY"; d.inputs["Factor"].default_value = 0.85
        l.new(col, d.inputs["A"]); l.new(ao.outputs["Color"], d.inputs["B"]); col = d.outputs["Result"]
    l.new(col, b.inputs["Base Color"])
    rr = n.new("ShaderNodeMapRange"); rr.inputs["To Min"].default_value = rough + 0.22; rr.inputs["To Max"].default_value = max(0.08, rough - 0.08); l.new(tex.outputs["Fac"], rr.inputs["Value"]); l.new(rr.outputs["Result"], b.inputs["Roughness"])
    bp = n.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.02; l.new(tex.outputs["Fac"], bp.inputs["Height"]); l.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m

def stone(name, hexc):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; c = rgb(hexc)
    b.inputs["Base Color"].default_value = c; b.inputs["Roughness"].default_value = 0.06; b.inputs["Emission Color"].default_value = c; b.inputs["Emission Strength"].default_value = 1.6
    b.inputs["Coat Weight"].default_value = 1; return m

# ---------- shapes ----------
def obj(bm, mat, smooth=True, bevel=0.0, sub=0, solid=0.0):
    me = bpy.data.meshes.new("g"); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("g", me); bpy.context.collection.objects.link(o); me.materials.append(mat)
    for p in me.polygons: p.use_smooth = smooth
    if solid: s = o.modifiers.new("s", "SOLIDIFY"); s.thickness = solid; s.offset = -1
    if bevel: b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 3; b.limit_method = "ANGLE"; b.angle_limit = math.radians(35)
    if sub: s = o.modifiers.new("u", "SUBSURF"); s.levels = s.render_levels = sub
    return o

def surf(fn, nu, nv, mat, wrap=True, **k):
    """A sheet through fn(u, v); wrap closes it in u."""
    bm = bmesh.new(); g = [[bm.verts.new(fn(i / nu, j / nv)) for i in range(nu + (0 if wrap else 1))] for j in range(nv + 1)]
    for j in range(nv):
        for i in range(nu):
            q = [g[j][i], g[j][(i + 1) % len(g[j])], g[j + 1][(i + 1) % len(g[j])], g[j + 1][i]]
            if len({tuple(round(c, 6) for c in v.co) for v in q}) >= 3: bm.faces.new(q)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); return obj(bm, mat, **k)

def lathe(prof, mat, sx=1, sy=1, seg=48, at=(0, 0, 0), rot=None, **k):
    def f(u, v):
        x = v * (len(prof) - 1); i = min(int(x), len(prof) - 2); t = x - i; r = prof[i][0] * (1 - t) + prof[i + 1][0] * t; z = prof[i][1] * (1 - t) + prof[i + 1][1] * t; a = u * math.tau
        p = Vector((math.cos(a) * r * sx, math.sin(a) * r * sy, z)); return (rot @ p if rot else p) + Vector(at)
    return surf(f, seg, (len(prof) - 1) * k.pop("fine", 1), mat, **k)

def ball(at, r, mat, sx=1, sy=1, sz=1, rot=None):
    return lathe([(r * math.sin(i * math.pi / 14), -r * sz * math.cos(i * math.pi / 14)) for i in range(15)], mat, sx, sy, 28, at, rot)

def gem(at, r, mat, rot=None, tall=1.0):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x, v.co.y * 0.6, v.co.z * tall)); v.co = (rot @ v.co if rot else v.co) + Vector(at)
    return obj(bm, mat, smooth=False)

def tube(pts, rad, mat, seg=12, closed=False):
    pts = [Vector(p) for p in pts]; n = len(pts); rad = rad if isinstance(rad, (list, tuple)) else [rad] * n; bm = bmesh.new(); rings = []
    prev = None
    for i, p in enumerate(pts):
        a, b = pts[(i - 1) % n if closed else max(0, i - 1)], pts[(i + 1) % n if closed else min(n - 1, i + 1)]; t = (b - a).normalized()
        s = (prev - t * prev.dot(t)).normalized() if prev else t.orthogonal().normalized(); prev = s; w = t.cross(s)
        rings.append([bm.verts.new(p + (s * math.cos(k * math.tau / seg) + w * math.sin(k * math.tau / seg)) * rad[i]) for k in range(seg)])
    for i in range(n if closed else n - 1):
        A, B = rings[i], rings[(i + 1) % n]
        for k in range(seg): bm.faces.new((A[k], A[(k + 1) % seg], B[(k + 1) % seg], B[k]))
    if not closed: bm.faces.new(rings[0]); bm.faces.new(rings[-1])
    return obj(bm, mat)

def plate(outline, thick, mat, at=(0, 0, 0), rot=None, bulge=0.0, bevel=0.006, edge=0.0):
    """A flat outline (x, z) given thickness along y; edge > 0 sharpens it to a ridge down the middle."""
    bm = bmesh.new(); c = Vector((sum(p[0] for p in outline) / len(outline), 0, sum(p[1] for p in outline) / len(outline))); n = len(outline)
    def put(v): return (rot @ v if rot else v) + Vector(at)
    if edge:
        rim = [bm.verts.new(put(Vector((x, 0, z)))) for x, z in outline]
        for s in (-1, 1):
            inn = [bm.verts.new(put(Vector((c.x + (x - c.x) * (1 - edge), s * thick / 2, c.z + (z - c.z) * (1 - edge))))) for x, z in outline]
            for i in range(n): bm.faces.new((rim[i], rim[(i + 1) % n], inn[(i + 1) % n], inn[i]))
            bm.faces.new(inn)
        return obj(bm, mat, smooth=False, bevel=0.0015)
    F, B = ([bm.verts.new(put(Vector((x, s * thick / 2, z)))) for x, z in outline] for s in (-1, 1))
    mid = bm.verts.new(put(Vector((c.x, -thick / 2 - bulge, c.z))))
    for i in range(n): bm.faces.new((F[i], F[(i + 1) % n], mid)); bm.faces.new((F[i], F[(i + 1) % n], B[(i + 1) % n], B[i]))
    bm.faces.new(B); return obj(bm, mat, smooth=False, bevel=bevel)

def spike(at, to, r, mat):
    a, b = Vector(at), Vector(to); return tube([a, a.lerp(b, 0.5), a.lerp(b, 0.985)], [r, r * 0.55, r * 0.04], mat, 10)

def horn(at, pts, r, mat):
    p = [Vector(at) + Vector(q) for q in pts]; fine = []
    for i in range(25):   # a smooth curve through the points
        t = i / 24 * (len(p) - 1); k = min(int(t), len(p) - 2); u = t - k; a, b, c, d = p[max(0, k - 1)], p[k], p[k + 1], p[min(len(p) - 1, k + 2)]
        fine.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    return tube(fine, [r * (1 - (i / 24) ** 1.3 * 0.96) * (1.06 if i % 4 == 0 and i < 18 else 1) for i in range(25)], mat, 14)

def wing(at, mat, side=1, s=1.0, tilt=0.0, n=5, gemat=None):
    """Feathers fanned back from a root."""
    for i in range(n):
        a = math.radians(18 + i * 17 + tilt); L = s * (0.30 - 0.032 * i); w = s * 0.036
        o = [(0, -w * 0.5), (L * 0.35, -w), (L * 0.8, -w * 0.75), (L, 0.01 * s), (L * 0.7, w * 0.5), (0, w * 0.5)]
        ca, sa = math.cos(a), math.sin(a); pts = [(side * (x * ca - z * sa), x * sa + z * ca) for x, z in o]
        plate(pts, 0.014 * s, mat, (at[0], at[1] + 0.008 * i, at[2]), edge=0.35)
    if gemat: gem((at[0], at[1] - 0.02, at[2]), 0.032 * s, gemat)

def cut(o, cutters):
    bpy.context.view_layer.objects.active = o
    for c in cutters:
        b = o.modifiers.new("c", "BOOLEAN"); b.operation = "DIFFERENCE"; b.object = c; b.solver = "EXACT"; c.hide_render = True
    # cut after the shell got its thickness, bevel last
    return o

def box(x0, x1, y0, y1, z0, z1, rot=None, at=(0, 0, 0)):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector((x0 + (v.co.x + .5) * (x1 - x0), y0 + (v.co.y + .5) * (y1 - y0), z0 + (v.co.z + .5) * (z1 - z0))); v.co = (rot @ v.co if rot else v.co) + Vector(at)
    return obj(bm, M["plate"], smooth=False)

RX, RY, RZ = (lambda d: Matrix.Rotation(math.radians(d), 3, "X")), (lambda d: Matrix.Rotation(math.radians(d), 3, "Y")), (lambda d: Matrix.Rotation(math.radians(d), 3, "Z"))

# ---------- weapons: along z, face to the camera (-y) ----------
def grip(z0, z1, r=0.022):
    lathe([(r, z0), (r, z1)], M["cloth"], fine=20); n = int((z1 - z0) / 0.03)
    for i in range(n): lathe([(r * 1.0, -0.008), (r * 1.22, 0), (r * 1.0, 0.008)], M["trim"] if i in (0, n - 1) else M["cloth"], at=(0, 0, z0 + (i + 0.5) * (z1 - z0) / n))

def weapon(s):
    if s == "keen":
        plate([(-.055, .0), (-.05, .55), (-.03, .68), (0, .78), (.03, .68), (.05, .55), (.055, .0)], .028, M["plate"], edge=.62)
        plate([(-.009, .02), (-.007, .5), (0, .56), (.007, .5), (.009, .02)], .034, M["trim"], bevel=.002); grip(-.25, -.02)
        for q in (-1, 1): horn((0, 0, -.005), [(0, 0, 0), (q * .09, 0, .0), (q * .17, 0, .035), (q * .2, 0, .09)], .026, M["trim"])
        ball((0, 0, -.29), .042, M["trim"]); gem((0, -.035, -.005), .034, M["gem"]); gem((0, -.036, -.29), .022, M["gem"])
    elif s == "fury":
        lathe([(.02, -.32), (.02, .5)], M["cloth"], fine=20); grip(-.32, -.02, .024)
        for q in (-1, 1):
            o = [(.02, .2), (.12, .16), (.2, .06), (.26, .02), (.285, .16), (.3, .3), (.285, .42), (.25, .55), (.19, .47), (.11, .4), (.02, .38)]
            plate([(q * x, z) for x, z in o], .034, M["plate"], edge=.3); plate([(q * x, z) for x, z in [(.02, .23), (.1, .22), (.15, .29), (.1, .36), (.02, .35)]], .044, M["trim"], bevel=.004)
        lathe([(.045, .18), (.052, .2), (.045, .24), (.045, .35), (.052, .38), (.045, .4)], M["trim"]); spike((0, 0, .4), (0, 0, .64), .032, M["plate"]); gem((0, -.05, .295), .045, M["gem"]); spike((0, 0, -.3), (0, 0, -.42), .03, M["trim"])
    elif s == "vigor":
        lathe([(.021, -.34), (.021, .32)], M["cloth"], fine=20); grip(-.34, -.06, .025); ball((0, 0, .42), .1, M["plate"], sz=1.15)
        for i in range(8):
            a = i * math.tau / 8 + .2; R = RZ(math.degrees(a)); plate([(.05, .28), (.13, .32), (.185, .42), (.13, .53), (.05, .57)], .03, M["trim"], rot=R, bevel=.007)
        lathe([(.05, .24), (.062, .26), (.05, .29)], M["trim"]); ball((0, 0, .58), .045, M["trim"]); gem((0, -.1, .42), .05, M["gem"]); ball((0, 0, -.38), .045, M["trim"])
        for q in (-1, 1): plate([(0, .06), (q * .05, .1), (q * .075, .17), (q * .04, .16), (0, .12)], .016, M["trim"], edge=.4)
    elif s == "bulwark":
        lathe([(.023, -.36), (.023, .3)], M["cloth"], fine=20); grip(-.36, -.08, .027); box(-.2, .2, -.1, .1, .26, .5).data.materials[0] = M["plate"]
        for o in bpy.context.collection.objects[-1:]: b = o.modifiers.new("b", "BEVEL"); b.width = .03; b.segments = 3
        for q in (-1, 1):
            box(q * .235 - .045, q * .235 + .045, -.125, .125, .235, .525); o = bpy.context.collection.objects[-1]; o.data.materials[0] = M["trim"]; b = o.modifiers.new("b", "BEVEL"); b.width = .022; b.segments = 3
        lathe([(.045, .16), (.06, .19), (.05, .25)], M["trim"]); plate([(-.07, .38), (0, .3), (.07, .38), (0, .46)], .23, M["trim"], bevel=.006); gem((0, -.12, .38), .045, M["gem"]); ball((0, 0, -.4), .048, M["trim"]); lathe([(.05, .5), (.06, .52), (.03, .57), (0, .58)], M["trim"])
    else:
        for q, off in ((1, 0), (-1, .05)):
            R = RY(q * 24); at = (q * .02, off, 0); o = [(-.036, .02), (-.05, .2), (-.035, .4), (.03, .62), (.035, .42), (.04, .2), (.036, .02)]
            plate([(q * x, z) for x, z in o], .024, M["plate"], at, R, edge=.55); lathe([(.02, -.2), (.024, -.1), (.02, -.01)], M["cloth"], at=at, rot=R, fine=8); ball(Vector(at) + R @ Vector((0, 0, -.22)), .03, M["trim"])
            for w in (-1, 1): tube([Vector(at) + R @ Vector(p) for p in [(0, 0, 0), (w * .05, 0, .01), (w * .1, 0, .045), (w * .12, 0, .1)]], [.02, .018, .013, .003], M["trim"])
            gem(Vector(at) + R @ Vector((0, -.026, .005)), .025, M["gem"])

# ---------- helm ----------
def helm(s):
    flat = s == "bulwark"; prof = [(.128, -.2), (.122, -.12), (.128, -.02), (.132, .06), (.126, .12), (.106, .17), (.07, .205), (.03, .222), (0, .226)]
    if flat: prof = [(.14, -.23), (.133, -.1), (.136, .04), (.136, .12), (.125, .17), (.09, .19), (0, .2)]
    def f(u, v):
        x = v * (len(prof) - 1); i = min(int(x), len(prof) - 2); t = x - i; t2 = t * t * (3 - 2 * t) if False else t
        r = prof[i][0] * (1 - t2) + prof[i + 1][0] * t2; z = prof[i][1] * (1 - t2) + prof[i + 1][1] * t2; a = u * math.tau; c, q = math.cos(a), math.sin(a)
        front = max(0, -q) ** 3; y = q * r * 1.22 - front * .022 * (1 if z < .1 else max(0, 1 - (z - .1) * 9)); return Vector((c * r, y, z - front * (.05 if z < -.1 else 0)))
    sh = surf(f, 72, 40, M["plate"], solid=.012)
    if s in ("fury", "keen"):
        eye = [box(.012, .1, -.3, 0, -.012, .022, RY(q * 0), (0, 0, 0)) for q in (1,)]; cs = []
        for q in (-1, 1): cs.append(plate([(q * .014, -.01), (q * .1, .03), (q * .105, .052), (q * .02, .028)], .4, M["plate"], (0, -.12, 0), bevel=0))
        cs.append(plate([(-.012, -.0), (.012, 0), (.03, -.3), (-.03, -.3)], .4, M["plate"], (0, -.12, 0), bevel=0)); eye[0].hide_render = True
    elif flat: cs = [box(-.105, .105, -.3, 0, .0, .024)] + [box(q * x - .006, q * x + .006, -.3, 0, -.13, -.05) for q in (-1, 1) for x in (.03, .055, .08)]
    else: cs = [plate([(-.085, .045), (0, .03), (.085, .045), (.08, -.03), (.045, -.09), (.04, -.32), (-.04, -.32), (-.045, -.09), (-.08, -.03)], .4, M["plate"], (0, -.12, 0), bevel=0)]
    cut(sh, cs); ball((0, .0, -.03), .105, M["dark"], sy=1.1, sz=1.45)
    def ring(z, r, rad, m, dip=0): return tube([(math.cos(a) * r, math.sin(a) * r * 1.22 - max(0, -math.sin(a)) ** 3 * .022, z - max(0, -math.sin(a)) ** 3 * dip) for a in [i * math.tau / 60 for i in range(60)]], rad, m, 10, True)
    ring(-.2 if not flat else -.23, .13 if not flat else .143, .012, M["trim"], .05); ring(.065, .134 if not flat else .139, .009, M["trim"])
    if flat: plate([(-.018, .19), (.018, .19), (.016, .0), (.016, -.24), (-.016, -.24), (-.016, 0)], .02, M["trim"], (0, -.198, 0), bevel=.004)
    crest = [(0, -.155 - .0, .09), (0, -.13, .15), (0, -.07, .205), (0, 0, .228), (0, .08, .205), (0, .14, .13), (0, .165, .04)]
    if s == "fury":
        for q in (-1, 1): horn((q * .115, -.02, .1), [(0, 0, 0), (q * .1, -.01, .02), (q * .17, -.03, .11), (q * .15, -.06, .24)], .042, M["trim"])
        for i, (y, z, h) in enumerate([(-.12, .165, .07), (-.05, .215, .09), (.03, .226, .09)]): spike((0, y, z - .02), (0, y - .02, z + h), .022, M["plate"])
        gem((0, -.182, .085), .03, M["gem"], tall=1.4)
    elif s == "vigor":
        tube(crest, [.012, .018, .022, .024, .022, .018, .01], M["trim"])
        for q in (-1, 1):
            for i in range(5): a = math.radians(-78 + i * 27); c = (q * math.cos(a) * .138, math.sin(a) * .166, .085 + i * .004); R = RZ(math.degrees(math.atan2(math.sin(a), q * math.cos(a))) + 90); plate([(-.036, 0), (0, -.018), (.042, .008), (0, .034)], .012, M["trim"], c, R @ RY(-q * 28), edge=.4)
        gem((0, -.185, .09), .036, M["gem"])
        for q in (-1, 1): plate([(q * .078, .03), (q * .115, .03), (q * .11, -.12), (q * .06, -.2), (q * .05, -.1)], .02, M["trim"], (0, -.12, 0), bevel=.005)
    elif flat:
        for q in (-1, 1): ball((q * .142, 0, -.0), .034, M["trim"], sx=.5)
        gem((0, -.21, .105), .032, M["gem"]); lathe([(.05, .19), (.045, .215), (.02, .225), (.014, .27), (0, .275)], M["trim"])
        for i in range(9): a = math.radians(-160 + i * 17.5); ball((math.cos(a) * .143, math.sin(a) * .17 - max(0, -math.sin(a)) ** 3 * .022, .1), .008, M["trim"])
    elif s == "haste":
        tube(crest, [.006, .012, .016, .016, .016, .012, .006], M["trim"])
        for q in (-1, 1): wing((q * .13, -.05, .04), M["trim"], q, .95, 14, 5, M["gem"])
        gem((0, -.18, .08), .026, M["gem"], tall=1.5); plate([(-.012, .04), (.012, .04), (.006, -.07), (-.006, -.07)], .02, M["trim"], (0, -.18, 0), bevel=.003)
    else:
        for i in range(9): a = math.radians(-170 + i * 20); c = Vector((math.cos(a) * .137, math.sin(a) * .167, .075)); h = .15 if i == 4 else .1 if i % 2 == 0 else .065; R = RZ(math.degrees(a) + 90); plate([(-.02, 0), (.02, 0), (.012, h * .5), (0, h), (-.012, h * .5)], .014, M["trim"], c, R, edge=.4)
        gem((0, -.196, .105), .032, M["gem"], tall=1.5)

# ---------- chest ----------
def chest(s):
    prof = [(-.26, .168, .1), (-.2, .15, .1), (-.12, .145, .1), (-.02, .172, .118), (.08, .2, .132), (.16, .208, .128), (.22, .19, .11), (.265, .135, .09), (.285, .1, .08)]
    def ringat(v):
        x = v * (len(prof) - 1); i = min(int(x), len(prof) - 2); t = x - i; return [prof[i][k] * (1 - t) + prof[i + 1][k] * t for k in range(3)]
    def f(u, v, g=0):
        z, w, d = ringat(v); a = u * math.tau; c, q = math.cos(a), math.sin(a); e = .82; x = math.copysign(abs(c) ** e, c) * (w + g); y = math.copysign(abs(q) ** e, q) * (d + g)
        if q < 0: pec = sum(math.exp(-(((x - p * .078) / .062) ** 2 + ((z - .1) / .075) ** 2)) for p in (-1, 1)); y -= .03 * pec; y += .012 * math.exp(-(x / .012) ** 2) * (1 if z < .16 else 0)
        return Vector((x, y, z))
    sh = surf(f, 96, 48, M["plate"], solid=.014); arms = [lathe([(.078, -.2), (.078, .2)], M["plate"], at=(q * .235, 0, .155), rot=RY(90)) for q in (-1, 1)]
    for a in arms:
        bm = bmesh.new(); bm.from_mesh(a.data); bmesh.ops.holes_fill(bm, edges=bm.edges); bm.to_mesh(a.data); bm.free()
    cut(sh, arms); lathe([(.12, -.25), (.12, .2), (.07, .27)], M["dark"], sy=.62, fine=2)
    def ring(v, rad, m, g=.004): return tube([f(i / 72, v, g) for i in range(72)], rad, m, 10, True)
    ring(1, .014, M["trim"]); ring(.13, .012, M["trim"])
    for i in range(-2, 3):   # the skirt of plates under the belt
        c = Vector((i * .068, -.108 + abs(i) * .012, -.245)); plate([(-.038, .02), (.038, .02), (.036, -.07), (0, -.115 if s in ("fury", "keen", "haste") else -.09), (-.036, -.07)], .016, M["trim"] if i % 2 == 0 else M["plate"], c, RZ(i * 13), bulge=.008, bevel=.004)
    for q in (-1, 1):   # shoulders: three plates that overlap
        for k in range(3):
            r = .098 - k * .012; R = RY(q * (22 + k * 24)); at = Vector((q * (.215 + k * .022), -.01, .2 - k * .04)); big = 1.16 if s == "bulwark" else 1
            lathe([(r * big * math.sin(t), r * big * .72 * math.cos(t)) for t in [math.radians(6 + j * 9) for j in range(10)]], M["plate"] if k != 1 else M["trim"], sy=1.12, at=at, rot=R, solid=.012)
        if s == "fury":
            for a in (-35, 0, 35): d = RY(q * 35) @ RX(a) @ Vector((0, 0, 1)); b = Vector((q * .22, -.01, .2)); spike(b + d * .06, b + d * .19, .02, M["trim"])
        if s == "haste": wing((q * .24, -.07, .19), M["trim"], q, .72, 8, 4)
        if s == "keen": plate([(-.05, 0), (.05, 0), (.03, .09), (0, .15), (-.03, .09)], .014, M["trim"], (q * .2, -.03, .245), RY(q * 28), edge=.4)
        if s == "vigor": ball((q * .235, -.115, .19), .03, M["trim"], sy=.6)
    y = -.158
    if s == "bulwark":
        plate([(-.075, .17), (0, .19), (.075, .17), (.07, .06), (0, -.03), (-.07, .06)], .024, M["trim"], (0, y + .012, 0), bulge=.012); gem((0, y - .03, .09), .036, M["gem"])
    else:
        o = {"fury": [(-.02, .15), (-.1, .2), (-.04, .1), (0, -.05), (.04, .1), (.1, .2), (.02, .15)], "vigor": [(0, .19), (-.055, .13), (-.04, .06), (0, .0), (.04, .06), (.055, .13)], "haste": [(0, .13), (-.12, .2), (-.03, .07), (0, -.08), (.03, .07), (.12, .2)], "keen": [(0, .2), (-.022, .11), (-.09, .09), (-.022, .07), (0, -.08), (.022, .07), (.09, .09), (.022, .11)]}[s]
        plate(o, .022, M["trim"], (0, y + .012, 0), edge=.35); gem((0, y - .014, .09), .032, M["gem"], tall=1.25)
    plate([(-.035, .0), (0, .03), (.035, 0), (0, -.03)], .02, M["trim"], (0, -.112, -.215), bevel=.004)

# ---------- boots ----------
def boots(s):
    for q, off, turn in ((-1, .1, -26), (1, 0, -34)):
        base = Vector((q * .1, off, 0)); R = RZ(turn); start = len(bpy.context.collection.objects)
        lathe([(.098, .3), (.09, .22), (.082, .1), (.066, -.02), (.06, -.1), (.068, -.16), (.07, -.2)], M["cloth"], sy=1.08, fine=4, solid=.01)
        foot = [(.075, .058, .1), (.04, .064, .115), (-.02, .063, .11), (-.08, .066, .088), (-.14, .064, .066), (-.19, .05, .05), (-.225 - (.03 if s in ("fury", "keen", "haste") else 0), .012, .024)]   # y, half width, height
        def ft(u, v):
            x = v * (len(foot) - 1); i = min(int(x), len(foot) - 2); t = x - i; y, w, h = [foot[i][k] * (1 - t) + foot[i + 1][k] * t for k in range(3)]; a = u * math.tau
            return Vector((math.cos(a) * w, y, -.235 + max(0, math.sin(a)) * h + min(0, math.sin(a)) * .012))
        surf(ft, 32, 24, M["plate"])
        for v in (.36, .52, .68): tube([ft(i / 40 * .5, v) + Vector((0, 0, .003)) for i in range(21)], .008, M["trim"])
        tube([ft(i / 48, .0) for i in range(48)], .006, M["trim"], closed=True)
        surf(lambda u, v: Vector((ft(u, v).x * 1.07, ft(u, v).y * 1.03, -.252 if u > .5 or ft(u, v).z < -.23 else -.236)), 32, 24, M["dark"])
        def shin(u, v): a = math.radians(-168 + u * 156); z = -.12 + v * .4; r = .078 + .03 * v + .012 * math.sin(v * math.pi); ridge = .02 * math.exp(-((u - .5) / .09) ** 2); return Vector((math.cos(a) * (r + ridge * 0), math.sin(a) * (r + ridge) * 1.12, z + .045 * math.exp(-((u - .5) / .2) ** 2) * v ** 6))
        surf(shin, 40, 24, M["plate"], wrap=False, solid=.012)
        for e in (0, 1): tube([shin(i / 30, e) for i in range(31)], .009, M["trim"])
        for e in (0, 1): tube([shin(e, i / 20) for i in range(21)], .008, M["trim"])
        lathe([(.105, .29), (.115, .305), (.105, .32)], M["trim"], sy=1.08); lathe([(.072, -.13), (.08, -.115), (.072, -.1)], M["trim"], sy=1.1); gem((0, -.142, .2), .03, M["gem"], tall=1.4)
        if s == "fury":
            for z in (.02, .1): spike((0, -.1, z), (0, -.17, z + .06), .018, M["trim"])
            for w in (-1, 1): spike((w * .09, -.05, .27), (w * .16, -.07, .36), .02, M["trim"])
        if s == "haste": wing((.085, .0, .06), M["trim"], 1, .8, 22, 4); wing((-.085, .0, .06), M["trim"], -1, .8, 22, 4)
        if s == "vigor": plate([(0, .13), (-.03, .07), (0, -.05), (.03, .07)], .014, M["trim"], (0, -.122, 0), edge=.4); ball((0, -.1, .3), .04, M["trim"], sy=.7)
        if s == "bulwark": plate([(-.06, .36), (.06, .36), (.075, .29), (0, .22), (-.075, .29)], .028, M["trim"], (0, -.118, 0), bulge=.015)
        if s == "keen": plate([(0, .44), (-.03, .33), (0, .25), (.03, .33)], .018, M["trim"], (0, -.125, 0), edge=.4); plate([(0, .12), (-.014, .05), (0, -.08), (.014, .05)], .014, M["trim"], (0, -.122, 0), edge=.4)
        for o in list(bpy.context.collection.objects)[start:]: o.matrix_world = Matrix.Translation(base) @ R.to_4x4() @ o.matrix_world

VIEW = {"weapon": (0, 6, 0), "helm": (-28, 10, 0), "chest": (-16, 7, 0), "boots": (0, 16, 0)}   # turn, look down

def render(slot, s, out):
    bpy.ops.wm.read_factory_settings(use_empty=True); M.clear(); sc = bpy.context.scene; p, t, g, c, r = SETS[s]
    M.update(plate=metal("plate", p, r), trim=metal("trim", t, r - .04, bump=.06), gem=stone("gem", g), cloth=metal("cloth", c, .62, 0, bump=.3, scale=60), dark=metal("dark", "#07070a", .9, 0, wear=False))
    globals()[slot](s); obs = [o for o in sc.collection.objects if o.type == "MESH"]; turn, down, _ = VIEW[slot]
    rot = (RX(down) @ RZ(turn)); rot = RY(38) @ rot if slot == "weapon" and s != "haste" else rot
    for o in obs: o.matrix_world = rot.to_4x4() @ o.matrix_world
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); pts = [o.matrix_world @ v.co for o in obs if not o.hide_render for v in o.evaluated_get(dg).data.vertices]
    lo, hi = [Vector([fn(q[k] for q in pts) for k in range(3)]) for fn in (min, max)]; mid = (lo + hi) / 2; span = max(hi.x - lo.x, hi.z - lo.z)
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = span * 1.08; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); co.location = (mid.x, mid.y - 4, mid.z); co.rotation_euler = (math.pi / 2, 0, 0); sc.camera = co
    def area(loc, power, size, col):
        l = bpy.data.lights.new("l", "AREA"); l.energy = power; l.size = size; l.color = col; o = bpy.data.objects.new("l", l); sc.collection.objects.link(o); o.location = mid + Vector(loc) * span; o.rotation_euler = (mid - o.location).to_track_quat("-Z", "Y").to_euler()
    k = span * span; area((-1.3, -1.7, 1.6), 95 * k, .9 * span, (1, .9, .76)); area((1.7, -.6, .5), 45 * k, .8 * span, (.62, .72, 1)); area((.7, 1.4, 1.5), 130 * k, .7 * span, (1, .78, .5)); area((-1.6, 1.1, -.3), 60 * k, .7 * span, (.6, .55, 1)); area((0, -2.2, -.6), 14 * k, 2 * span, (1, .9, .8))
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; n, l = w.node_tree.nodes, w.node_tree.links; gr = n.new("ShaderNodeTexGradient"); tc = n.new("ShaderNodeTexCoord"); mp = n.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, math.pi / 2, 0); mp.inputs["Location"].default_value = (.5, 0, 0); mp.inputs["Scale"].default_value = (.5, .5, .5); rp = n.new("ShaderNodeValToRGB"); e = rp.color_ramp.elements; e[0].color = (.012, .01, .02, 1); e[1].color = (.3, .3, .36, 1); m2 = e.new(.52); m2.color = (.05, .04, .06, 1); m3 = e.new(.6); m3.color = (.55, .5, .45, 1); m4 = e.new(.68); m4.color = (.08, .08, .11, 1)
    l.new(tc.outputs["Generated"], mp.inputs["Vector"]); l.new(mp.outputs["Vector"], gr.inputs["Vector"]); l.new(gr.outputs["Color"], rp.inputs["Fac"]); bg = n.get("Background") or n.new("ShaderNodeBackground"); l.new(rp.outputs["Color"], bg.inputs["Color"]); ow = n.get("World Output") or n.new("ShaderNodeOutputWorld"); l.new(bg.outputs[0], ow.inputs[0])
    sc.render.engine = "CYCLES"; sc.cycles.samples = SAMPLES; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 5; sc.render.film_transparent = True; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"; sc.view_settings.exposure = .55
    sc.render.resolution_x = sc.render.resolution_y = SIZE * 2; sc.render.image_settings.color_mode = "RGBA"; sc.render.filepath = os.path.join(out, "_big.png"); bpy.ops.render.render(write_still=True)
    Image.open(sc.render.filepath).convert("RGBa").resize((SIZE, SIZE), Image.LANCZOS).convert("RGBA").save(os.path.join(out, f"gear_{slot}_{s}.png")); os.remove(sc.render.filepath)

if __name__ == "__main__":
    out = os.path.abspath(sys.argv[1]); os.makedirs(out, exist_ok=True); want = sys.argv[2:] or [f"{a}_{b}" for a in VIEW for b in SETS]
    for w in want: render(*w.split("_"), out); print("done", w, flush=True)
