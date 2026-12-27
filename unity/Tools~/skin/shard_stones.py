"""The three summon stones (Worn, Mystic, Radiant), modelled and rendered in code -> Resources/Skin/icons/shard_*.png.

  python shard_stones.py [worn mystic radiant] [--size 512] [--samples 96] [--out DIR]
      (Blender as a module: pip install bpy numpy pillow scipy; written with bpy 5.3 on Python 3.13; about half a minute a stone)

The look is Yooperlite (owner, 2026-12-27): syenite from Lake Superior, a plain speckled grey beach stone whose sodalite
grains and veins glow like embers under a UV lamp. No photo is used: the stone is a lump with worn chips and an eroded
skin, the rock and the glow are one procedural material (feldspar grains, dark hornblende that blocks the glow, sodalite in
patches and along healed cracks).

Two pictures a stone, 256 px, in the painted ring every other currency icon has (taken from the old shard.png):
  shard_NAME.png        the stone at rest, what every chip and reward row draws
  shard_NAME_glow.png   the same stone with its glow at full, clear where nothing changes: drawn over the first at 0..1 it is
                        the slow pulse on the Summon page and the flare of a summon (Icons.Currency)
The light and the glow are rendered apart and added here, so their strengths can be tuned with --mix without a new render.
"""
import argparse, math, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
ICONS = os.path.join(HERE, "..", "..", "Assets", "Resources", "Skin", "icons")
OUT_PX = 256

# rock: feldspar pale and dark, the dark mineral. glow: rim of a grain to its core. patch: share of sodalite grains; vein: half
# width of the glowing cracks; fade: how much of them has gone dark (higher is more). core: what the hottest light turns to. rest and full: strength of the glow at rest and at its brightest.
STONES = {
    "worn": dict(seed=11, roll=-10, face=20, rows=((62, 0.86, 3, 0), (24, 0.88, 5, 1), (-12, 0.90, 5, 0), (-50, 0.84, 4, 1)), wobble=0.16, bevel=0.011, heart=0.80, tint=(1.0, 0.62, 0.40), deep=(0.72, 0.20, 0.06), murk=1.5, rough=0.05,
                 mirror=0.14, fire=(1.0, 0.16, 0.02), blaze=0.20, rim=0.10,
                 skin=0.42, skin_way=(0.35, 0.55, -0.75), thick=0.085, pale=(0.42, 0.24, 0.135), mid=(0.19, 0.105, 0.058), dark=(0.028, 0.02, 0.017),
                 glow=((0.50, 0.03, 0.003), (1.0, 0.16, 0.02)), patch=-0.02, vein=0.012, fade=0.44, halo=(1.0, 0.2, 0.04), core=(1.0, 0.64, 0.34), rest=1.5, full=3.4),
    "mystic": dict(seed=23, roll=-16, face=8, rows=((90, 1.30, 1, 0), (48, 1.00, 6, 0), (0, 0.52, 6, 0), (-40, 0.80, 6, 1)), cluster=((1.0, (-0.12, 0, 0.06), -5, 0), (0.62, (0.46, -0.10, -0.24), 24, 0), ), base=(0.78, 0.66, 0.46, -0.80), wobble=0.05, bevel=0.010, heart=0.66, tint=(0.62, 0.82, 1.0), deep=(0.06, 0.28, 0.95), murk=1.7, rough=0.03,
                   mirror=0.22, fire=(0.02, 0.20, 1.0), blaze=0.32, rim=0.14,
                   skin=-0.12, skin_way=(0.45, 0.35, -0.85), thick=0.085, pale=(0.27, 0.33, 0.43), mid=(0.10, 0.13, 0.19), dark=(0.012, 0.016, 0.03),
                   glow=((0.008, 0.07, 0.95), (0.06, 0.50, 1.0)), patch=0.02, vein=0.034, fade=0.36, halo=(0.08, 0.35, 1.0), core=(0.82, 0.95, 1.0), rest=1.8, full=4.6),
    "radiant": dict(seed=41, roll=-14, face=11, rows=((90, 1.25, 1, 0), (40, 0.87, 8, 0), (19, 0.69, 8, 1), (0, 0.50, 8, 0), (-40, 0.80, 8, 1)), cluster=((1.0, (0, 0.05, 0.10), 0, 0), (0.70, (-0.42, -0.10, -0.16), -26, 0), (0.70, (0.44, -0.06, -0.14), 27, 0), (0.46, (0.12, -0.48, -0.36), 26, -82), (0.60, (0, 0.42, -0.18), 24, 90)), base=(0.86, 0.76, 0.46, -0.80), wobble=0.012, bevel=0.0075, heart=0.60, tint=(1.0, 0.86, 0.42), deep=(1.0, 0.56, 0.06), murk=1.7, rough=0.012,
                    mirror=0.20, fire=(1.0, 0.56, 0.035), blaze=0.60, rim=0.22,
                    skin=-0.50, skin_way=(0.35, 0.25, -0.9), thick=0.08, pale=(0.25, 0.19, 0.13), mid=(0.10, 0.07, 0.045), dark=(0.014, 0.01, 0.008),
                    glow=((1.0, 0.20, 0.004), (1.0, 0.66, 0.05)), patch=0.16, vein=0.045, fade=0.32, halo=(1.0, 0.50, 0.06), core=(1.0, 0.93, 0.62), rest=1.6, full=3.8),
}


# ------------------------------------------------------------------ the stone
def cut_planes(st, salt=0):
    """The cut: rows of facets round the upright axis, (elevation, distance, how many, turned by half a facet), as normals and distances."""
    rng = np.random.default_rng(st["seed"] + 5 + salt); N, H = [], []
    for el, h, n, half in st["rows"]:
        for k in range(n):
            w = st["wobble"]; az = (k + 0.5 * half) * 2 * math.pi / n + rng.normal() * w; e = math.radians(el) + rng.normal() * w
            N.append((math.cos(e) * math.cos(az), math.cos(e) * math.sin(az), math.sin(e))); H.append(h * (1 + rng.normal() * w * 0.35))
    return np.array(N), np.array(H)


def reach(d, N, H):
    """How far the cut gem reaches in each direction."""
    c = d @ N.T; return np.where(c > 1e-3, H / np.maximum(c, 1e-3), 99.0).min(axis=1)


def polyhedron(bpy, name, N, H, bevel, middle=(0, 0, 0)):
    """The solid inside a set of planes, its edges a little worn so they catch the light."""
    import bmesh
    from scipy.spatial import HalfspaceIntersection
    pts = HalfspaceIntersection(np.hstack([N, -H[:, None]]), np.array(middle, float)).intersections
    bm = bmesh.new(); [bm.verts.new(p) for p in np.unique(pts.round(5), axis=0)]
    out = bmesh.ops.convex_hull(bm, input=bm.verts); bmesh.ops.delete(bm, geom=[g for g in out["geom_interior"] if isinstance(g, bmesh.types.BMVert)], context="VERTS")
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.012)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2), verts=bm.verts, edges=bm.edges); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, profile=0.6, affect="EDGES", clamp_overlap=True, material=1)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob


def ball(bpy, name, sub):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=1.0); ob = bpy.context.object; ob.name = name
    co = np.empty(len(ob.data.vertices) * 3); ob.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    return ob, co / np.linalg.norm(co, axis=1, keepdims=True)


def build(bpy, st, sub=7):
    """Gems, each with a glowing heart of rock inside, and the rough rock they were cut from (Worn) or grew out of (the others).
    One crystal, two, or a crown of five: the kinds differ by outline, not only by colour, like the vector icons."""
    import bmesh
    from mathutils import Euler, Vector, noise
    rng = np.random.default_rng(st["seed"]); off = Vector(rng.uniform(-50, 50, 3)); C = bpy.context
    def nz(d, f, o=off): return np.array([noise.noise(Vector(v) * f + o) for v in d])
    turn = bpy.data.objects.new("turn", None); C.scene.collection.objects.link(turn)   # spins about the upright axis, then leans
    lean = bpy.data.objects.new("lean", None); C.scene.collection.objects.link(lean); turn.parent = lean
    gems, rock = [], []
    for k, (size, at, tip, way) in enumerate(st.get("cluster", ((1.0, (0, 0, 0), 0, 0),))):
        N, H = cut_planes(st, k); R = np.array((Euler((0, 0, math.radians(way))).to_matrix() @ Euler((0, math.radians(tip), 0)).to_matrix())); at = np.array(at, float)
        # A crystal stands on its foot: its planes are scaled, leaned out and moved together.
        n2 = N @ R.T; h2 = H * size + n2 @ at
        gem = polyhedron(bpy, f"gem{k}", n2, h2, st["bevel"], at)
        cut = gem.data.attributes.new("cut", "FLOAT", "FACE"); cut.data.foreach_set("value", (0.12 + 0.88 * rng.random(len(gem.data.polygons)) ** 2.0).astype(np.float32)); gems.append(gem)
        heart, d = ball(bpy, f"heart{k}", 6 if size > 0.7 else 5); r = np.minimum(reach(d, N, H), 1.25) * st["heart"] * (1 + 0.10 * nz(d, 2.0) + 0.05 * nz(d, 5.0))
        heart.data.vertices.foreach_set("co", ((d * r[:, None] * size) @ R.T + at).ravel()); heart.data.update(); rock.append(heart)
    skin, d = ball(bpy, "skin", sub)
    if "base" in st:
        # The rock under the crystals: a broken lump, chipped flat here and there.
        sx, sy, sz, z = st["base"]; r = 1 + 0.16 * nz(d, 1.4) + 0.10 * nz(d, 3.2)
        for i in range(9):
            ax = rng.normal(size=3); ax /= np.linalg.norm(ax); c = d @ ax; r = np.minimum(r, np.where(c > 0.05, rng.uniform(0.80, 0.98) / np.maximum(c, 0.05), 9))
        r = r + 0.030 * nz(d, 7) + 0.014 * nz(d, 17); skin.data.vertices.foreach_set("co", (d * r[:, None] * (sx, sy, sz) + (0, 0, z)).ravel()); skin.data.update()
    else:
        N, H = cut_planes(st); r = reach(d, N, H); way = np.array(st["skin_way"], float); way /= np.linalg.norm(way)
        m = d @ way + st["skin"] + 0.42 * nz(d, 1.7) + 0.16 * nz(d, 4.5) + 0.05 * nz(d, 12)
        lip = np.clip(m / 0.10, 0, 1); lip = lip * lip * (3 - 2 * lip)
        r = r * (0.975 + lip * st["thick"] * (0.75 + 0.5 * nz(d, 2.6)) + lip * (0.018 * nz(d, 7) + 0.010 * nz(d, 17)))
        skin.data.vertices.foreach_set("co", (d * r[:, None]).ravel())
        bm = bmesh.new(); bm.from_mesh(skin.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.where(m < -0.01)[0]], context="VERTS"); bm.to_mesh(skin.data); bm.free()
    rock.append(skin)
    for ob in rock:
        for p in ob.data.polygons: p.use_smooth = True
    for ob in gems + rock: ob.parent = turn
    lean.rotation_euler = (math.radians(14), math.radians(-st["roll"]), 0); turn.rotation_euler = (0, 0, math.radians(st["face"]))
    return gems, rock, turn


def cracks(nt, turn, fronts, st):
    """The light that breaks the stone open: a web of lines running out from one point as the front grows (0 none, 1 all over)."""
    N, L = nt.nodes, nt.links
    def n(t, **kw):
        x = N.new(t)
        for k, v in kw.items(): setattr(x, k, v)
        return x
    def m(op, a, b):
        x = n("ShaderNodeMath", operation=op)
        for i, v in enumerate((a, b)): (setattr(x.inputs[i], "default_value", v) if isinstance(v, (int, float)) else L.new(v, x.inputs[i]))
        return x.outputs[0]
    def r(v, a, b):
        x = n("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); L.new(v, x.inputs["Value"]); x.inputs["From Min"].default_value = a; x.inputs["From Max"].default_value = b; return x.outputs[0]
    P = n("ShaderNodeTexCoord", object=turn).outputs["Object"]
    w = n("ShaderNodeTexNoise"); L.new(P, w.inputs["Vector"]); w.inputs["Scale"].default_value = 3.2; w.inputs["Detail"].default_value = 4
    sc = n("ShaderNodeVectorMath", operation="SCALE"); L.new(w.outputs[1], sc.inputs[0]); sc.inputs["Scale"].default_value = 0.34
    ad = n("ShaderNodeVectorMath", operation="ADD"); L.new(P, ad.inputs[0]); L.new(sc.outputs[0], ad.inputs[1])
    e1 = n("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE"); e2 = n("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE")
    for e, k in ((e1, 2.1), (e2, 5.0)): L.new(ad.outputs[0], e.inputs["Vector"]); e.inputs["Scale"].default_value = k
    dist = n("ShaderNodeVectorMath", operation="DISTANCE"); L.new(P, dist.inputs[0]); dist.inputs[1].default_value = st["hit"]
    front = n("ShaderNodeValue"); front.outputs[0].default_value = 0; fronts.append(front.outputs[0])
    lead = m("SUBTRACT", m("MULTIPLY", front.outputs[0], 2.6), m("ADD", dist.outputs["Value"], m("MULTIPLY", w.outputs[0], 0.5)))
    big = m("MULTIPLY", r(e1.outputs["Distance"], 0.05, 0.012), r(lead, 0.0, 0.25)); fine = m("MULTIPLY", r(e2.outputs["Distance"], 0.045, 0.008), r(lead, 0.35, 0.9))
    em = n("ShaderNodeEmission"); em.inputs["Color"].default_value = (*st["core"], 1); L.new(m("MULTIPLY", m("ADD", big, m("MULTIPLY", fine, 0.5)), 1.6), em.inputs["Strength"])
    end = N["Material Output"] if "Material Output" in N else next(x for x in N if x.type == "OUTPUT_MATERIAL"); was = end.inputs["Surface"].links[0].from_socket
    a = n("ShaderNodeAddShader"); L.new(was, a.inputs[0]); L.new(em.outputs[0], a.inputs[1]); L.new(a.outputs[0], end.inputs["Surface"])


def glass(bpy, st):
    """The gem and its worn edges. Clear and tinted by its depth, so the heart shows through every facet from another side; a
    share of plain mirror and a fire of its own in each facet (a random number a face) keep the cut readable at 45 px."""
    out = []
    for edge in (False, True):
        m = bpy.data.materials.new("edge" if edge else "gem"); m.use_nodes = True; nt = m.node_tree; N, L = nt.nodes, nt.links; b = N["Principled BSDF"]; end = N["Material Output"]
        b.inputs["Base Color"].default_value = (*st["tint"], 1); b.inputs["Roughness"].default_value = st["rough"]; b.inputs["IOR"].default_value = 1.62; b.inputs["Transmission Weight"].default_value = 1.0
        g = N.new("ShaderNodeBsdfGlossy"); g.inputs["Roughness"].default_value = st["rough"]; g.inputs["Color"].default_value = (*[0.35 + 0.65 * c for c in st["tint"]], 1)
        mix = N.new("ShaderNodeMixShader"); mix.inputs[0].default_value = 0.55 if edge else st["mirror"]; L.new(b.outputs[0], mix.inputs[1]); L.new(g.outputs[0], mix.inputs[2])
        em = N.new("ShaderNodeEmission"); em.inputs["Color"].default_value = (*(st["core"] if edge else st["fire"]), 1); gain = N.new("ShaderNodeMath"); gain.operation = "MULTIPLY"; gain.label = "gain"; gain.inputs[1].default_value = 0
        if edge: gain.inputs[0].default_value = st["rim"]
        else:
            at = N.new("ShaderNodeAttribute"); at.attribute_name = "cut"; pw = N.new("ShaderNodeMath"); pw.operation = "MULTIPLY"; L.new(at.outputs["Fac"], pw.inputs[0]); pw.inputs[1].default_value = st["blaze"]; 
            # The fire is hottest at the foot and drowns in the colour of the stone towards the tip.
            co = N.new("ShaderNodeTexCoord"); xyz = N.new("ShaderNodeSeparateXYZ"); L.new(co.outputs["Object"], xyz.inputs[0]); mr = N.new("ShaderNodeMapRange"); L.new(xyz.outputs[2], mr.inputs["Value"])
            for k_, v_ in (("From Min", -0.8), ("From Max", 0.95), ("To Min", 1.25), ("To Max", 0.12)): mr.inputs[k_].default_value = v_
            hot = N.new("ShaderNodeMath"); hot.operation = "MULTIPLY"; L.new(pw.outputs[0], hot.inputs[0]); L.new(mr.outputs[0], hot.inputs[1]); L.new(hot.outputs[0], gain.inputs[0])
        L.new(gain.outputs[0], em.inputs["Strength"]); add = N.new("ShaderNodeAddShader"); L.new(mix.outputs[0], add.inputs[0]); L.new(em.outputs[0], add.inputs[1]); L.new(add.outputs[0], end.inputs["Surface"])
        v = N.new("ShaderNodeVolumeAbsorption"); v.inputs["Color"].default_value = (*st["deep"], 1); v.inputs["Density"].default_value = st["murk"]; L.new(v.outputs[0], end.inputs["Volume"])
        out.append((m, gain.inputs[1]))
    return out


def material(bpy, st):
    """Returns the material and the emission node's strength socket."""
    m = bpy.data.materials.new("stone"); m.use_nodes = True; nt = m.node_tree; N = nt.nodes; L = nt.links
    for x in list(N): N.remove(x)
    def node(t, **kw):
        x = N.new(t)
        for k, v in kw.items(): setattr(x, k, v)
        return x
    def val(s, v):
        s.default_value = v
    def math_(op, a, b=None, clamp=False):
        x = node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): x.inputs[i].default_value = v
            else: L.new(v, x.inputs[i])
        return x.outputs[0]
    def mapr(v, a, b, c=0.0, e=1.0):
        x = node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); L.new(v, x.inputs["Value"])
        for k, u in (("From Min", a), ("From Max", b), ("To Min", c), ("To Max", e)): x.inputs[k].default_value = u
        return x.outputs["Result"]
    def mix(f, a, b):
        x = node("ShaderNodeMix", data_type="RGBA"); fs, sa, sb = x.inputs[0], x.inputs[6], x.inputs[7]
        for s, v in ((fs, f), (sa, a), (sb, b)):
            if isinstance(v, tuple): s.default_value = (*v, 1)
            elif isinstance(v, (int, float)): s.default_value = v
            else: L.new(v, s)
        return x.outputs[2]
    geo = node("ShaderNodeTexCoord"); mp = node("ShaderNodeMapping"); L.new(geo.outputs["Object"], mp.inputs[0])
    mp.inputs["Location"].default_value = (st["seed"] * 1.7, st["seed"] * -0.9, st["seed"] * 0.4); P = mp.outputs[0]
    def noise_(scale, detail=3.0, rough=0.55, dist=0.0):
        x = node("ShaderNodeTexNoise"); L.new(P, x.inputs["Vector"])
        x.inputs["Scale"].default_value = scale; x.inputs["Detail"].default_value = detail; x.inputs["Roughness"].default_value = rough; x.inputs["Distortion"].default_value = dist
        return x.outputs[0]
    def grains(scale, jitter=0.35):
        """Interlocking crystals: Voronoi cells with wobbly walls. Returns a random number per grain and the distance to its wall."""
        w = node("ShaderNodeTexNoise"); L.new(P, w.inputs["Vector"]); w.inputs["Scale"].default_value = scale * 1.6; w.inputs["Detail"].default_value = 2
        s = node("ShaderNodeVectorMath", operation="SCALE"); L.new(w.outputs[1], s.inputs[0]); s.inputs["Scale"].default_value = jitter / scale
        a = node("ShaderNodeVectorMath", operation="ADD"); L.new(P, a.inputs[0]); L.new(s.outputs[0], a.inputs[1])
        v = node("ShaderNodeTexVoronoi"); e = node("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE")
        for x in (v, e): L.new(a.outputs[0], x.inputs["Vector"]); x.inputs["Scale"].default_value = scale
        sep = node("ShaderNodeSeparateColor"); L.new(v.outputs["Color"], sep.inputs[0])
        return sep.outputs[0], sep.outputs[1], e.outputs["Distance"]
    a1, b1, e1 = grains(7.0); a2, b2, e2 = grains(17.0)

    # The rock: feldspar grains from mid to pale, a second finer size between them, and dark mineral grains.
    rock = mix(mapr(a1, 0.1, 0.95), st["mid"], st["pale"])
    rock = mix(math_("MULTIPLY", mapr(b2, 0.55, 0.6), 0.45), rock, tuple(min(1, c * 1.45) for c in st["pale"]))
    weather = noise_(1.9, 4); rock = mix(mapr(weather, 0.45, 0.75, 0, 0.45), rock, tuple(c * 0.55 for c in st["mid"]))
    drift = noise_(2.6, 2)
    black = math_("MAXIMUM", mapr(math_("ADD", a2, math_("MULTIPLY", drift, 0.5)), 1.06, 1.09), mapr(math_("ADD", b1, math_("MULTIPLY", drift, 0.4)), 1.06, 1.08))
    rock = mix(math_("MULTIPLY", black, 0.93), rock, st["dark"])

    # Healed cracks: thin level lines of a bent noise, broken up where another noise fades them.
    def crack(scale, seed_shift, width):
        s = node("ShaderNodeVectorMath", operation="ADD"); L.new(P, s.inputs[0]); s.inputs[1].default_value = (seed_shift, seed_shift * 2.1, -seed_shift)
        x = node("ShaderNodeTexNoise"); L.new(s.outputs[0], x.inputs["Vector"]); x.inputs["Scale"].default_value = scale; x.inputs["Detail"].default_value = 3.5; x.inputs["Roughness"].default_value = 0.5
        dist = math_("ABSOLUTE", math_("SUBTRACT", x.outputs[0], 0.5)); return dist
    c1 = crack(1.25, 3.0, st["vein"]); c2 = crack(1.9, 9.0, st["vein"])
    v = st["vein"]; fade = mapr(noise_(1.7, 2), st["fade"], st["fade"] + 0.14)
    near = math_("MINIMUM", c1, math_("MULTIPLY", c2, 1.7))
    vein = math_("MULTIPLY", mapr(near, v, v * 0.25), fade)
    around = math_("MULTIPLY", mapr(near, v * 5.0, v), fade)   # sodalite is richest beside the cracks

    # Sodalite: whole grains, thicker in drifts and beside the cracks; it stops at grain walls and at the dark mineral.
    rich = math_("ADD", mapr(noise_(1.6, 2), 0.38, 0.66, -0.30, 0.30), math_("MULTIPLY", around, 0.34))
    pick = math_("LESS_THAN", a1, math_("ADD", st["patch"], rich)); pick2 = math_("LESS_THAN", b2, math_("ADD", st["patch"] * 0.62, rich))
    wall1 = mapr(e1, 0.015, 0.16); wall2 = mapr(e2, 0.02, 0.2)
    soda = math_("MAXIMUM", math_("MULTIPLY", pick, wall1), math_("MULTIPLY", math_("MULTIPLY", pick2, wall2), 0.7))
    clear = math_("SUBTRACT", 1.0, math_("MULTIPLY", black, 0.97))
    cloud = mapr(noise_(9.0, 4), 0.3, 0.7, 0.45, 1.0)
    heat = math_("MAXIMUM", math_("MULTIPLY", math_("MULTIPLY", soda, clear), cloud), math_("MULTIPLY", vein, mapr(noise_(14.0, 3), 0.3, 0.6, 0.6, 1.0)))
    glow = mix(mapr(heat, 0.3, 1.0), *st["glow"]); power = math_("POWER", heat, 1.8)

    # The skin: pits, grain relief and the cracks sunk a little.
    h = math_("ADD", math_("MULTIPLY", noise_(30, 6, 0.65), 0.5), math_("MULTIPLY", mapr(e1, 0, 0.12), 0.10))
    h = math_("ADD", h, math_("MULTIPLY", mapr(noise_(17, 2), 0.62, 0.72), -0.5)); h = math_("ADD", h, math_("MULTIPLY", mapr(near, v * 1.6 + 0.004, 0.0), -0.9))
    bump = node("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.55; bump.inputs["Distance"].default_value = 0.035; L.new(h, bump.inputs["Height"])
    bs = node("ShaderNodeBsdfPrincipled"); L.new(rock, bs.inputs["Base Color"]); L.new(bump.outputs[0], bs.inputs["Normal"])
    L.new(mapr(black, 0, 1, 0.62, 0.32), bs.inputs["Roughness"]); bs.inputs["Specular IOR Level"].default_value = 0.45
    em = node("ShaderNodeEmission"); L.new(glow, em.inputs["Color"]); add = node("ShaderNodeAddShader")
    gain = node("ShaderNodeMath", operation="MULTIPLY"); L.new(power, gain.inputs[0]); gain.inputs[1].default_value = 0.0; L.new(gain.outputs[0], em.inputs["Strength"])
    out = node("ShaderNodeOutputMaterial"); L.new(bs.outputs[0], add.inputs[0]); L.new(em.outputs[0], add.inputs[1]); L.new(add.outputs[0], out.inputs["Surface"])
    return m, gain.inputs[1]


class Studio:
    """One stone, its lights and its camera, shot in two layers: the light on it, and its own glow at strength 1."""
    def __init__(self, name, size, samples, tmp):
        import bpy
        from mathutils import Vector
        self.bpy, self.name, self.size, self.tmp = bpy, name, size, tmp
        bpy.ops.wm.read_factory_settings(use_empty=True); sc = self.sc = bpy.context.scene; st = dict(STONES[name])
        f = math.radians(st["face"]); st["hit"] = (0.06 * math.cos(f) - 0.45 * math.sin(f), -0.06 * math.sin(f) - 0.45 * math.cos(f), 0.12); self.st = st   # the first crack faces the camera
        self.gems, self.rock, self.turn = build(bpy, st); mat, gain = material(bpy, st); self.gains = [gain]; self.fronts = []; self.cuts = []
        cracks(mat.node_tree, self.turn, self.fronts, st)
        for m, g in glass(bpy, st):
            self.gains.append(g); cracks(m.node_tree, self.turn, self.fronts, st); self.cuts.append(m)
            for ob in self.gems: ob.data.materials.append(m)
        for ob in self.rock: ob.data.materials.append(mat)
        cam = self.cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
        cam.data.type = "ORTHO"; cam.data.ortho_scale = 2.9; cam.location = (0, -6, 0); cam.rotation_euler = (math.pi / 2, 0, 0)
        lights = self.lights = []
        for loc, e, sz, col in (((-3.2, -3.6, 4.2), 420, 1.3, (1.0, 0.94, 0.86)), ((3.6, -2.0, 0.4), 50, 3.0, (0.72, 0.78, 1.0)), ((2.6, 3.0, 2.6), 300, 1.6, (0.62, 0.5, 1.0)), ((-3.4, 2.4, -1.6), 70, 1.6, (0.55, 0.42, 1.0)), ((0.5, -5.0, 3.4), 60, 0.35, (1, 1, 1)), ((2.4, -4.4, 2.6), 40, 0.3, (1, 0.97, 0.9)), ((-1.0, -4.6, -3.0), 40, 0.5, (0.8, 0.85, 1))):
            l = bpy.data.lights.new("l", "AREA"); l.energy = e; l.size = sz; l.color = col; o = bpy.data.objects.new("l", l); sc.collection.objects.link(o)
            o.location = loc; o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler(); lights.append(o)
        sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; bg = sc.world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.5, 0.48, 0.62, 1)
        # What the facets mirror: a room of soft bright and dark patches, seen by reflections only.
        wn = sc.world.node_tree; tc = wn.nodes.new("ShaderNodeTexCoord"); vo = wn.nodes.new("ShaderNodeTexVoronoi"); vo.inputs["Scale"].default_value = 2.3; ramp = wn.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].position = 0.58; ramp.color_ramp.elements[1].position = 0.95
        ramp.color_ramp.elements[1].color = (*[0.4 + 0.6 * c for c in st["tint"]], 1); se = wn.nodes.new("ShaderNodeSeparateColor"); bright = wn.nodes.new("ShaderNodeBackground"); lp = wn.nodes.new("ShaderNodeLightPath"); ms = wn.nodes.new("ShaderNodeMixShader")
        for a_, b_ in ((tc.outputs["Generated"], vo.inputs["Vector"]), (vo.outputs["Color"], se.inputs[0]), (se.outputs[0], ramp.inputs[0]), (ramp.outputs[0], bright.inputs[0]), (lp.outputs["Is Glossy Ray"], ms.inputs[0]), (bg.outputs[0], ms.inputs[1]), (bright.outputs[0], ms.inputs[2]), (ms.outputs[0], wn.nodes["World Output"].inputs["Surface"])): wn.links.new(a_, b_)
        bright.inputs[1].default_value = 0.9
        sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 12; sc.cycles.transmission_bounces = 10; sc.cycles.glossy_bounces = 6; sc.cycles.sample_clamp_indirect = 6; sc.cycles.caustics_reflective = sc.cycles.caustics_refractive = False
        sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = size
        sc.render.image_settings.file_format = "OPEN_EXR"; sc.render.image_settings.color_mode = "RGBA"; sc.render.image_settings.color_depth = "32"
        sc.render.use_persistent_data = True; self.bg, self.bright = bg, bright

    def shot(self, crack=0.0):
        """The two layers, linear: lit RGBA and glow RGB. crack: how far the light has broken out (0..1)."""
        def go():
            p = os.path.join(self.tmp, self.name + ".exr"); self.sc.render.filepath = p; self.bpy.ops.render.render(write_still=True)
            im = self.bpy.data.images.load(p, check_existing=False); a = np.array(im.pixels[:], np.float32).reshape(self.size, self.size, 4)[::-1]; self.bpy.data.images.remove(im); return a
        def light(on):
            for l in self.lights: l.hide_render = not on
            self.bg.inputs[1].default_value = 0.16 * on; self.bright.inputs[1].default_value = 0.9 * on
            for g in self.gains: g.default_value = 1.0 - on
        for f in self.fronts: f.default_value = 0
        light(1); lit = go()
        for f in self.fronts: f.default_value = crack
        light(0); return lit, go()[..., :3]

    def frame(self):
        """Aims the camera so the stone stays inside the picture through a whole turn, with room for its halo."""
        self.bpy.context.view_layer.update(); up = side = 0.0
        for k in range(12):
            self.turn.rotation_euler[2] = k * math.pi / 6; self.bpy.context.view_layer.update()
            for ob in self.gems + self.rock:
                co = np.empty(len(ob.data.vertices) * 3); ob.data.vertices.foreach_get("co", co); w = np.c_[co.reshape(-1, 3), np.ones(len(co) // 3)] @ np.array(ob.matrix_world).T
                up = max(up, np.abs(w[:, 2]).max()); side = max(side, np.abs(w[:, 0]).max())
        self.cam.data.ortho_scale = 2 * 1.12 * max(up, side)

    def shards(self, n):
        """Broken pieces of the gem, one at a time in front of the camera."""
        rng = np.random.default_rng(self.st["seed"] + 77)
        for ob in self.gems + self.rock: ob.hide_render = True
        self.cam.data.ortho_scale = 2.3
        for k in range(n):
            N = rng.normal(size=(11, 3)); N /= np.linalg.norm(N, axis=1, keepdims=True); long = np.array((0.42, 0.42, 0.95) if k % 3 else (0.62, 0.5, 0.62))
            H = rng.uniform(0.62, 0.95, 11) * np.linalg.norm(N * long, axis=1); box = np.vstack([np.eye(3), -np.eye(3)])
            ob = polyhedron(self.bpy, f"shard{k}", np.vstack([N, box]), np.r_[H, np.r_[long, long] * 0.92], 0.010)
            c = ob.data.attributes.new("cut", "FLOAT", "FACE"); c.data.foreach_set("value", (0.15 + 0.85 * rng.random(len(ob.data.polygons))).astype(np.float32))
            for m in self.cuts: ob.data.materials.append(m)
            ob.rotation_euler = (0, math.radians(rng.uniform(-35, 35)), 0); yield self.shot(); ob.hide_render = True


def render(name, size, samples, tmp):
    lit, glow = Studio(name, size, samples, tmp).shot(); np.savez(os.path.join(tmp, name + ".npz"), lit=lit, glow=glow)


# The opening's sheet (Core/SummonShow has the same numbers): 24 steps of a turn, the front view cracking open in 6 steps, 6 shards.
SPIN, CRACK, PIECES, COLS, CELL = 24, 6, 6, 6, 340


def render_sheet(name, samples, tmp):
    s = Studio(name, CELL, samples, tmp); s.frame(); out = []; face = math.radians(s.st["face"])
    for k in range(SPIN): s.turn.rotation_euler[2] = face + k * 2 * math.pi / SPIN; out.append(s.shot())
    s.turn.rotation_euler[2] = face
    for k in range(CRACK): out.append(s.shot(0.25 + 0.42 * k / (CRACK - 1)))
    out += list(s.shards(PIECES)); np.savez(os.path.join(tmp, name + "_sheet.npz"), lit=np.stack([a for a, _ in out]), glow=np.stack([b for _, b in out]))


# ------------------------------------------------------------------ the pictures
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= 0.0031308, 12.92 * x, 1.055 * x ** (1 / 2.4) - 0.055)
def linear(x): return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)
def shoulder(x, core):
    """Bright light rolls off and turns towards the pale core colour instead of clipping to a flat one."""
    top = x.max(axis=2, keepdims=True); k = np.where(top > 0.6, 0.6 + 0.4 * (1 - np.exp(-(top - 0.6) / 0.9)), top); y = x * k / np.maximum(top, 1e-6)
    over = np.clip((top - 1.2) / 12.0, 0, 0.28); return y + (k * np.array(core) - y) * over


def ring(size):
    """The painted gold ring and violet well of the other currency icons, without the crystal and without the green edge."""
    im = Image.open(os.path.join(ICONS, "shard.png")).convert("RGBA"); a = np.asarray(im).astype(float) / 255; n = a.shape[0]
    yy, xx = np.mgrid[0:n, 0:n]; al = a[..., 3]; cy, cx = (yy * al).sum() / al.sum(), (xx * al).sum() / al.sum(); rad = math.sqrt(al.sum() / math.pi)
    r = np.hypot(yy - cy, xx - cx) / rad
    big = np.stack([np.asarray(Image.fromarray((a[..., i] * 255).astype(np.uint8)).resize((size, size), Image.LANCZOS)).astype(float) / 255 for i in range(3)], 2)
    Y, X = (np.mgrid[0:size, 0:size] + 0.5) * n / size - 0.5; R = np.hypot(Y - cy, X - cx) / rad
    big[..., 1] = np.minimum(big[..., 1], big[..., 0] * np.where(R > 0.945, 0.82, 0.97))   # the green screen's rim
    well = np.array([np.median(a[(r > t - 0.03) & (r < t + 0.03)][:, :3], axis=0) for t in (0.74, 0.79)]).mean(axis=0)
    dark = well[None, None] * (0.55 + 0.75 * np.clip(R / 0.8, 0, 1) ** 2)[..., None]
    k = np.clip((R - 0.76) / 0.05, 0, 1)[..., None]
    rgb = dark * (1 - k) + big * k; alpha = np.clip((0.985 - R) * rad * size / n + 0.5, 0, 1)
    return rgb, alpha, (cx + 0.5) * size / n, (cy + 0.5) * size / n, rad * size / n


def compose_sheet(name, tmp, out):
    """shard_NAME_open.png: the 36 cells, glow at rest. shard_NAME_flare.png, half the size: what is added when it blazes, with its halo."""
    st = STONES[name]; z = np.load(os.path.join(tmp, name + "_sheet.npz"))
    A = np.zeros((2048, 2048, 4), np.uint8); B = np.zeros((1024, 1024, 4), np.uint8); half = CELL // 2
    for i, (lit, glow) in enumerate(zip(z["lit"].astype(float), z["glow"].astype(float))):
        a = np.clip(lit[..., 3:], 0, 1); y, x = i // COLS * CELL, i % COLS * CELL
        def pic(k): return srgb(shoulder(lit[..., :3] + k * glow, st["core"]))
        rest = pic(st["rest"]); rest = np.where(a > 1e-3, rest, 0)   # below: colour runs under the soft edge
        ed = ndimage.distance_transform_edt(a[..., 0] < 0.9, return_indices=True)[1]; col = rest[ed[0], ed[1]]
        A[y:y + CELL, x:x + CELL] = (np.dstack([np.where(a > 0.9, rest, col), a]) * 255 + 0.5).astype(np.uint8)
        lum = glow.max(axis=2) * st["full"]; bloom = ndimage.gaussian_filter(lum, 7) * 0.30 + ndimage.gaussian_filter(lum, 22) * 0.45
        edge = np.minimum.reduce([*(np.minimum(v, CELL - 1 - v) for v in np.mgrid[0:CELL, 0:CELL])]) / 14.0; bloom = bloom * np.clip(edge, 0, 1)
        full = pic(st["full"]); inside = np.clip(np.abs(full - rest).max(axis=2) / 0.10, 0, 1) * a[..., 0]; al = np.maximum(inside, 1 - np.exp(-bloom * 1.1))
        halo = srgb(np.array(st["halo"]) * 0.8 + 0.2 * np.array(st["core"])); rgb = np.where(a > 0.5, full, halo); pm = np.dstack([rgb * al[..., None], al])
        pm = pm[:half * 2, :half * 2].reshape(half, 2, half, 2, 4).mean(axis=(1, 3)); pm[..., :3] = np.where(pm[..., 3:] > 1e-3, pm[..., :3] / np.maximum(pm[..., 3:], 1e-3), halo)
        B[y // 2:y // 2 + half, x // 2:x // 2 + half] = (np.clip(pm, 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(A, "RGBA").save(os.path.join(out, f"shard_{name}_open.png"), optimize=True); Image.fromarray(B, "RGBA").save(os.path.join(out, f"shard_{name}_flare.png"), optimize=True)


def compose(name, tmp, out):
    st = STONES[name]; z = np.load(os.path.join(tmp, name + ".npz")); lit, glow = z["lit"].astype(float), z["glow"].astype(float); size = lit.shape[0]
    back, alpha, cx, cy, rad = ring(size); back = linear(back)
    a = lit[..., 3]; ys, xs = np.where(a > 0.5); want = 1.50 * rad                      # the stone's longer side against the well
    f = want / max(ys.max() - ys.min(), xs.max() - xs.min()); mx, my = (xs.max() + xs.min()) / 2, (ys.max() + ys.min()) / 2
    def place(c): return ndimage.affine_transform(c, (1 / f, 1 / f), (my - cy / f, mx - cx / f), order=1)
    A = np.clip(place(a), 0, 1); LIT = np.stack([place(lit[..., i]) for i in range(3)], 2); G = np.stack([place(glow[..., i]) for i in range(3)], 2)
    s = size / 512
    shade = ndimage.gaussian_filter(np.roll(A, (int(12 * s), int(8 * s)), (0, 1)), 14 * s)[..., None]
    lum = G.max(axis=2)
    bloom = (ndimage.gaussian_filter(lum, 9 * s) * 0.30 + ndimage.gaussian_filter(lum, 34 * s) * 0.45)[..., None] * np.array(st["halo"])
    inside = np.clip((0.985 - np.hypot(*(np.mgrid[0:size, 0:size] - np.array([cy, cx])[:, None, None])) / rad) * 20, 0, 1)[..., None]
    def picture(k):
        base = back * (1 - 0.72 * shade) * (1 - A[..., None]) + LIT
        return srgb(shoulder(base + k * G + k * bloom * inside * 0.55, st["core"]))
    rest, full = picture(st["rest"]), picture(st["full"])
    def save(rgb, al, file):
        pm = np.dstack([rgb * al[..., None], al]); im = [Image.fromarray(pm[..., i].astype(np.float32), "F").resize((OUT_PX, OUT_PX), Image.LANCZOS) for i in range(4)]
        q = np.clip(np.stack([np.asarray(i) for i in im], 2), 0, 1); q[..., :3] = np.where(q[..., 3:] > 1e-3, q[..., :3] / np.maximum(q[..., 3:], 1e-3), 0)
        Image.fromarray((np.clip(q, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(out, file), optimize=True)
    save(rest, alpha, f"shard_{name}.png")
    change = np.clip(np.abs(full - rest).max(axis=2) / 0.10, 0, 1); save(full, alpha * change, f"shard_{name}_glow.png")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("names", nargs="*"); ap.add_argument("--size", type=int, default=512); ap.add_argument("--samples", type=int, default=40)
    ap.add_argument("--out", default=ICONS); ap.add_argument("--tmp", default="/tmp/shard_stones"); ap.add_argument("--mix", action="store_true", help="only put the saved renders together again")
    ap.add_argument("--sheet", action="store_true", help="the opening's sheets instead of the icons (about 10 minutes a stone)"); ap.add_argument("--sheet-out", default=os.path.join(ICONS, "..", "summon"))
    a = ap.parse_args(); os.makedirs(a.sheet_out, exist_ok=True); os.makedirs(a.tmp, exist_ok=True); os.makedirs(a.out, exist_ok=True)
    for n in a.names or list(STONES):
        if a.sheet:
            if not a.mix: render_sheet(n, a.samples, a.tmp)
            compose_sheet(n, a.tmp, a.sheet_out); print("SHEET", n); continue
        if not a.mix: render(n, a.size, a.samples, a.tmp)
        compose(n, a.tmp, a.out); print("SHARD", n)
