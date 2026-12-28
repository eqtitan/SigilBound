# The detail layer: the Titan, ivy, grass, leaves and the portal (Blender metres, z up)
import bpy, bmesh, math, random, numpy as np
from mathutils import Vector, Matrix, noise, Quaternion


def link(me, name, mat=None):
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if mat:
        me.materials.append(mat)
    return o


def quads(name, Q, mat, val=None):
    Q = np.asarray(Q, np.float32)
    n = len(Q)
    k = Q.shape[1]
    me = bpy.data.meshes.new(name)
    me.vertices.add(n * k)
    me.vertices.foreach_set("co", Q.ravel())
    me.loops.add(n * k)
    me.loops.foreach_set("vertex_index", np.arange(n * k, dtype=np.int32))
    me.polygons.add(n)
    me.polygons.foreach_set("loop_start", np.arange(0, n * k, k, dtype=np.int32))
    me.update()
    return link(me, name, mat)


def leafmat(N, name, a, b, trans=0.3, wet=0.45):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    g = N(m)
    p = g.n["Principled BSDF"]
    r = g.new("ShaderNodeNewGeometry").outputs["Random Per Island"]
    g.set(p.inputs["Base Color"], g.mix(r, a, b))
    g.set(p.inputs["Roughness"], wet)
    g.set(p.inputs["Transmission Weight"], 0.0)
    g.set(p.inputs["Subsurface Weight"], trans * 0.3)
    return m


def basalt(N, heat=1.0, bz=0.0, top=4.5):
    m = bpy.data.materials.new("basalt")
    m.use_nodes = True
    g = N(m)
    p = g.n["Principled BSDF"]
    P = g.new("ShaderNodeNewGeometry").outputs["Position"]
    n = g.noise(P, 2.0, 6)
    w = g.new(
        "ShaderNodeVectorMath",
        operation="ADD",
        i={0: P, 1: g.new("ShaderNodeVectorMath", operation="SCALE", i={0: g.new("ShaderNodeTexNoise", i={"Vector": P, "Scale": 1.7, "Detail": 4}).outputs[1], "Scale": 0.55}).outputs[0]},
    ).outputs[0]
    e = g.new("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", i={"Vector": w, "Scale": 0.95}).outputs[0]
    e2 = g.new("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", i={"Vector": w, "Scale": 3.1}).outputs[0]
    z = g.new("ShaderNodeSeparateXYZ", i={0: P}).outputs[2]
    hot = g.math("ADD", 0.13, g.math("MULTIPLY", 0.95, g.math("SUBTRACT", 1.0, g.ramp(z, bz + 0.3, bz + top * 0.62))))
    k = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, g.ramp(e, 0.0, g.math("ADD", 0.006, g.math("MULTIPLY", 0.05, g.ramp(n, 0.45, 0.75))))), hot, clamp=True)
    k2 = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, g.ramp(e2, 0.0, 0.03)), g.math("MULTIPLY", hot, g.ramp(n, 0.45, 0.65)), clamp=True)
    k = g.math("MAXIMUM", k, g.math("MULTIPLY", k2, 0.6))
    g.set(p.inputs["Base Color"], g.mix(g.noise(P, 7, 5), (0.035, 0.032, 0.04), (0.17, 0.155, 0.165)))
    g.set(p.inputs["Roughness"], 0.55)
    g.set(p.inputs["Emission Color"], g.mix(k, (1.0, 0.07, 0.005), (1.0, 0.36, 0.05)))
    g.set(p.inputs["Emission Strength"], g.math("MULTIPLY", g.math("POWER", k, 1.4), 13 * heat))
    h = g.math("ADD", g.math("MULTIPLY", g.ramp(e, 0, 0.12), 0.7), g.math("ADD", g.math("MULTIPLY", g.ramp(e2, 0, 0.14), 0.35), g.math("MULTIPLY", g.noise(P, 9, 6), 0.4)))
    g.set(p.inputs["Normal"], g.new("ShaderNodeBump", i={"Strength": 1.0, "Distance": 0.14, "Height": h}).outputs[0])
    return m


def titan(N, cx, cy, s, yaw=0.0):
    """Kharvok climbing out: head and horns, one arm raised to the sky, one hand gripping the rim. Faces the camera (-y)."""
    mb = bpy.data.metaballs.new("tm")
    mb.resolution = 0.09
    mb.threshold = 0.35
    o = bpy.data.objects.new("tm", mb)
    bpy.context.scene.collection.objects.link(o)

    def cap(a, b, r0, r1, n=None):
        a, b = Vector(a), Vector(b)
        n = n or max(2, int((b - a).length / (min(r0, r1) * 0.42)))
        for i in range(n + 1):
            t = i / n
            e = mb.elements.new()
            e.co = a.lerp(b, t)
            e.radius = (r0 + (r1 - r0) * t) * 1.42

    cap((-1.0, 0.35, 0.1), (1.0, 0.35, 0.1), 1.0, 1.0)
    cap((0, 0.3, 0), (0, 0.1, 1.3), 1.05, 0.75)
    cap((-1.25, 0.2, 0.95), (1.25, 0.2, 0.95), 0.72, 0.72)  # chest, shoulders
    cap((0, -0.1, 1.7), (0, -0.32, 2.3), 0.6, 0.66)
    cap((0, -0.6, 1.78), (0, -0.8, 1.7), 0.42, 0.34)
    cap((-0.4, -0.78, 2.42), (0.4, -0.78, 2.42), 0.2, 0.2)  # head, jaw, brow
    A = [(1.45, 0.1, 1.15), (2.05, -0.25, 2.35), (1.85, -0.75, 3.75)]
    cap(A[0], A[1], 0.56, 0.44)
    cap(A[1], A[2], 0.46, 0.33)  # raised arm
    pc = Vector((1.82, -0.85, 4.15))
    cap(A[2], pc, 0.36, 0.46)
    for i, (dx, l) in enumerate(((-0.62, 0.62), (-0.3, 0.95), (0.06, 1.05), (0.42, 0.92))):
        b = pc + Vector((dx * 0.62, -0.05, 0.3))
        m = b + Vector((dx * 0.55, -0.12, 0.55 * l))
        t = m + Vector((dx * 0.1, -0.5, 0.38 * l))
        cap(b, m, 0.19, 0.165)
        cap(m, t, 0.165, 0.09)
    b = pc + Vector((-0.42, -0.1, -0.12))
    m = b + Vector((-0.5, -0.28, 0.18))
    cap(b, m, 0.2, 0.17)
    cap(m, m + Vector((-0.12, -0.4, 0.3)), 0.16, 0.09)
    B = [(-1.45, 0.05, 1.05), (-2.35, -0.75, 1.45), (-2.25, -1.95, 0.78)]
    cap(B[0], B[1], 0.56, 0.44)
    cap(B[1], B[2], 0.45, 0.34)  # the arm on the rim
    pc = Vector((-2.22, -2.2, 0.62))
    cap(B[2], pc, 0.36, 0.42)
    for dx in (-0.46, -0.16, 0.14, 0.44):
        b = pc + Vector((dx * 0.8, -0.25, 0.06))
        m = b + Vector((dx * 0.4, -0.5, 0.04))
        cap(b, m, 0.18, 0.16)
        cap(m, m + Vector((dx * 0.05, -0.28, -0.42)), 0.155, 0.085)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    for v in bm.verts:  # broken plates
        q = v.co * 1.7
        c = noise.voronoi(q)[0]
        v.co += v.normal * (noise.noise(v.co * 1.3) * 0.12 + min(0.1, (c[1] - c[0]) * 0.3) - 0.03 + noise.noise(v.co * 6) * 0.03)
    for s_ in (-1, 1):  # horns sweep back and up
        pr = None
        n = 14
        for i in range(n + 1):
            t = i / n
            c = Vector((s_ * (0.42 + 0.75 * math.sin(t * 1.9)), -0.3 + 0.25 * t, 2.55 + 1.35 * t * t + 0.12 * t))
            r = 0.2 * (1 - t) ** 0.8 + 0.008
            ring = [bm.verts.new(c + Vector((math.cos(a) * r * (1 + 0.12 * (i % 2)), math.sin(a) * r, math.sin(a) * r * 0.2))) for a in [k / 10 * math.tau for k in range(10)]]
            if pr:
                for k in range(10):
                    bm.faces.new((pr[k], pr[(k + 1) % 10], ring[(k + 1) % 10], ring[k])).smooth = True
            pr = ring
    M = Matrix.Translation((cx, cy, -0.15)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(-13), 4, "X") @ Matrix.Scale(s, 4)
    bm.transform(M)
    me2 = bpy.data.meshes.new("titan")
    bm.to_mesh(me2)
    me2.shade_smooth()
    link(me2, "titan", basalt(N, 1.0, 0.0, 4.6 * s))
    em = bpy.data.materials.new("eye")
    em.use_nodes = True
    p = em.node_tree.nodes["Principled BSDF"]
    p.inputs["Emission Color"].default_value = (1, 0.13, 0.01, 1)
    p.inputs["Emission Strength"].default_value = 22
    for s_ in (-1, 1):
        b = bmesh.new()
        bmesh.ops.create_uvsphere(b, u_segments=12, v_segments=8, radius=0.13)
        b.transform(M @ Matrix.Translation((s_ * 0.25, -1.02, 2.2)) @ Matrix.Diagonal((1.6, 0.7, 0.7, 1)))
        me = bpy.data.meshes.new("e")
        b.to_mesh(me)
        link(me, "eye", em)


def scatter(rng, free, n, box):
    x0, x1, y0, y1 = box
    P = np.stack([rng.uniform(x0, x1, n), rng.uniform(y0, y1, n)], 1)
    return P[rng.uniform(0, 1, n) < free(P[:, 0], P[:, 1])]


def grass(N, free, season):
    rng = np.random.default_rng(5)
    P = scatter(rng, free, 420000 if not season else 90000, (-27, 27, -17, 17))
    n = len(P)
    a = rng.uniform(0, math.tau, n)
    h = rng.uniform(0.07, 0.24, n)
    w = rng.uniform(0.012, 0.024, n)
    l = rng.normal(0, 0.07, (n, 2))
    d = np.stack([np.cos(a) * w, np.sin(a) * w], 1)
    z = np.zeros(n) - 0.04
    Q = np.stack([np.c_[P - d, z], np.c_[P + d, z], np.c_[P + l, h]], 1)
    quads("grass", Q, leafmat(N, "grass", (0.018, 0.032, 0.012), (0.075, 0.085, 0.025)))


def leaves(N, season, height):
    rng = np.random.default_rng(6)
    n = 16000
    P = np.stack([rng.uniform(-27, 27, n), rng.uniform(-16, 16, n)], 1)
    keep = np.array([noise.noise(Vector((x * 0.35, y * 0.35, 3))) > 0.02 for x, y in P])
    P = P[keep]
    n = len(P)
    a = rng.uniform(0, math.tau, n)
    s = rng.uniform(0.04, 0.085, n)
    t = rng.normal(0, 0.35, (n, 2))
    u = np.stack([np.cos(a), np.sin(a), t[:, 0]], 1) * s[:, None]
    v = np.stack([-np.sin(a), np.cos(a), t[:, 1]], 1) * s[:, None] * 0.6
    c = np.c_[P, [0.09 + height(x, y) for x, y in P]]
    quads("leaves", np.stack([c - u, c - v, c + u, c + v], 1), leafmat(N, "leaf", (0.14, 0.045, 0.012), (0.33, 0.13, 0.02)))


def ivy(N, objs, wallrows, season):
    random.seed(8)
    rng = np.random.default_rng(8)
    out = []
    for k, o in enumerate(objs):
        me = o.data
        nf = len(me.polygons)
        mi = np.zeros(nf, np.int32)
        me.polygons.foreach_get("material_index", mi)
        ar = np.zeros(nf, np.float32)
        me.polygons.foreach_get("area", ar)
        no = np.zeros(nf * 3, np.float32)
        me.polygons.foreach_get("normal", no)
        no = no.reshape(-1, 3)
        ok = np.isin(mi, wallrows) & (abs(no[:, 2]) < 0.5) & (ar > 0.05)
        I = np.nonzero(ok)[0]
        for i in I:
            p = me.polygons[i]
            vs = [me.vertices[j].co for j in p.vertices]
            m = int(ar[i] * 340)
            nn = Vector(no[i])
            if nn.y > 0.5:
                continue
            for _ in range(m):
                q = random.randrange(1, len(vs) - 1)
                r1, r2 = math.sqrt(random.random()), random.random()
                c = vs[0] * (1 - r1) + vs[q] * (r1 * (1 - r2)) + vs[q + 1] * (r1 * r2)
                f = noise.noise(Vector((c.x * 0.55, c.y * 0.55, c.z * 0.3 + k * 3.1))) + 0.35 * noise.noise(c * 2.3) - 0.05 * c.z
                if f < 0.1:
                    continue
                out.append((c + nn * random.uniform(0.02, 0.09 + 0.12 * min(0.5, f)), nn))
    n = len(out)
    C = np.array([c for c, _ in out], np.float32)
    NN = np.array([q for _, q in out], np.float32)
    s = rng.uniform(0.045, 0.085, n)[:, None]
    r = rng.normal(0, 1, (n, 3))
    d = NN + r * 0.45
    d /= np.linalg.norm(d, axis=1)[:, None]
    t = np.cross(d, rng.normal(0, 1, (n, 3)))
    t /= np.linalg.norm(t, axis=1)[:, None]
    b = np.cross(d, t)
    quads(
        "ivy",
        np.stack([C - t * s, C - b * s * 0.8, C + t * s, C + b * s * 0.8], 1),
        leafmat(N, "ivy", (0.012, 0.028, 0.010), (0.06, 0.085, 0.022)) if not season else leafmat(N, "ivy", (0.05, 0.02, 0.012), (0.12, 0.045, 0.02)),
    )
    return n


def swirl(N, center, r, tiltx, yaw):
    """the portal's heart: a spiral of light"""
    m = bpy.data.materials.new("swirl")
    m.use_nodes = True
    g = N(m)
    p = g.n["Principled BSDF"]
    O = g.new("ShaderNodeTexCoord").outputs["Object"]
    x = g.new("ShaderNodeSeparateXYZ", i={0: O}).outputs
    R = g.math("SQRT", g.math("ADD", g.math("MULTIPLY", x[0], x[0]), g.math("MULTIPLY", x[1], x[1])))
    A = g.math("ARCTAN2", x[1], x[0])
    n = g.noise(O, 2.6, 7, 0.65)
    sp = g.math("SINE", g.math("ADD", g.math("ADD", g.math("MULTIPLY", A, 3.0), g.math("MULTIPLY", g.math("LOGARITHM", g.math("ADD", R, 0.06), 2.718), 5.5)), g.math("MULTIPLY", n, 5.0)))
    s = g.math("POWER", g.ramp(sp, -0.5, 1.0), 2.2)
    core = g.math("SUBTRACT", 1.0, g.ramp(R, 0.0, 0.5))
    e = g.math("ADD", g.math("MULTIPLY", s, g.math("ADD", 0.25, n)), g.math("MULTIPLY", core, 1.6))
    g.set(p.inputs["Base Color"], (0.01, 0.0, 0.03, 1))
    g.set(p.inputs["Emission Color"], g.mix(g.math("MULTIPLY", e, 0.6, clamp=True), (0.10, 0.02, 0.75), (0.72, 0.38, 1.0)))
    g.set(p.inputs["Emission Strength"], g.math("ADD", 0.25, g.math("MULTIPLY", e, 5.0)))
    b = bmesh.new()
    bmesh.ops.create_circle(b, cap_ends=True, segments=64, radius=1)
    me = bpy.data.meshes.new("swirl")
    b.to_mesh(me)
    o = link(me, "swirl", m)
    o.matrix_world = Matrix.Translation(center) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(math.radians(90 + tiltx), 4, "X") @ Matrix.Scale(r, 4)
