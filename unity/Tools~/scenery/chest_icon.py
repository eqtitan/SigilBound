# The open treasure chest that means "collect here" (docs/sigilbound/art/TOWN.md): python chest_icon.py out.png [samples]
import sys, math, random
import bpy
from mathutils import Vector

OUT, SPP = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 96
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
rng = random.Random(4)


def mat(name, col, rough=0.5, metal=0.0, glow=0.0, grain=False):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if glow:
        b.inputs["Emission Color"].default_value = (*col, 1)
        b.inputs["Emission Strength"].default_value = glow
    if grain:
        co, mp, no, mx = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeMapping"), n.new("ShaderNodeTexNoise"), n.new("ShaderNodeMix")
        mp.inputs["Scale"].default_value = (1.5, 9, 9)
        mx.data_type = "RGBA"
        mx.inputs[6].default_value = (*[c * 0.45 for c in col], 1)
        mx.inputs[7].default_value = (*[min(1, c * 1.7) for c in col], 1)
        l.new(co.outputs["Object"], mp.inputs[0]); l.new(mp.outputs[0], no.inputs["Vector"]); l.new(no.outputs[0], mx.inputs[0]); l.new(mx.outputs[2], b.inputs["Base Color"])
    return m


WOOD = mat("wood", (0.20, 0.055, 0.022), 0.45, grain=True)
GOLD = mat("gold", (1.0, 0.62, 0.16), 0.24, 1.0)
COIN = mat("coin", (1.0, 0.70, 0.20), 0.30, 1.0, 0.35)
GLOW = mat("glow", (1.0, 0.60, 0.16), glow=7.0)
GEMS = [mat("violet", (0.35, 0.05, 1.0), 0.08, glow=1.2), mat("blue", (0.05, 0.35, 1.0), 0.08, glow=1.0)]


def done(o, m, bevel=0.02):
    o.data.materials.append(m)
    if bevel:
        q = o.modifiers.new("b", "BEVEL"); q.width = bevel; q.segments = 3
    return o


def box(at, size, m, parent=None, bevel=0.02):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.parent = parent
    return done(o, m, bevel)


W, D, H = 1.7, 1.05, 0.72
for s in (-1, 1):
    box((0, s * D / 2, H / 2), (W, 0.09, H), WOOD)
    box((s * W / 2, 0, H / 2), (0.09, D, H), WOOD)
box((0, 0, 0.05), (W, D, 0.1), WOOD)
for s in (-1, 1):  # bands, corners and rims
    box((0, s * D / 2, H), (W + 0.14, 0.14, 0.10), GOLD); box((s * W / 2, 0, H), (0.14, D + 0.14, 0.10), GOLD)
    box((0, s * D / 2, 0.06), (W + 0.14, 0.14, 0.12), GOLD); box((s * W / 2, 0, 0.06), (0.14, D + 0.14, 0.12), GOLD)
    for x in (-W / 2, -W * 0.2, W * 0.2, W / 2): box((x, s * D / 2, H / 2), (0.13, 0.15, H), GOLD)
box((0, -D / 2 - 0.06, H * 0.72), (0.32, 0.10, 0.36), GOLD, bevel=0.04)
hinge = bpy.data.objects.new("hinge", None)
sc.collection.objects.link(hinge)
hinge.location = (0, D / 2, H + 0.05)
hinge.rotation_euler = (math.radians(-68), 0, 0)
n = 12  # the lid: a half barrel of planks, with gold hoops
for k in range(n):
    a = (k + 0.5) / n * math.pi
    r = D / 2
    o = box((0, -D / 2 - math.cos(a) * r, math.sin(a) * r * 0.85), (W, math.pi * r / n * 1.12, 0.09), WOOD, hinge, 0.012)
    o.rotation_euler = (math.pi / 2 - a, 0, 0)
    for x in (-W / 2, -W * 0.2, W * 0.2, W / 2):
        q = box((x, -D / 2 - math.cos(a) * r * 1.04, math.sin(a) * r * 0.9), (0.13, math.pi * r / n * 1.16, 0.13), GOLD, hinge, 0.012)
        q.rotation_euler = o.rotation_euler
box((0, 0, H - 0.16), (W - 0.12, D - 0.12, 0.05), GLOW, bevel=0)
for k in range(150):  # a heap of coins
    a, q = rng.uniform(0, math.tau), math.sqrt(rng.random())
    x, y = math.cos(a) * q * (W / 2 - 0.13), math.sin(a) * q * (D / 2 - 0.13)
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.125, depth=0.035, location=(x, y, H - 0.08 + 0.34 * (1 - q * q) + rng.uniform(-0.02, 0.04)), rotation=(rng.gauss(0, 0.5), rng.gauss(0, 0.5), 0))
    done(bpy.context.object, COIN, 0.008)
for x, y, z, s, g in ((-0.42, -0.22, 0.98, 0.17, 0), (0.45, -0.16, 0.98, 0.15, 1)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=s, location=(x, y, z), rotation=(0.4, 0.3, x))
    done(bpy.context.object, GEMS[g], 0)


def lamp(kind, at, energy, col, size=1.0):
    l = bpy.data.lights.new("l", kind); l.energy = energy; l.color = col
    if kind == "AREA": l.size = size
    o = bpy.data.objects.new("l", l); o.location = at
    o.rotation_euler = (Vector((0, 0, 0.6)) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(o)


lamp("AREA", (-2.6, -3.2, 3.6), 330, (1.0, 0.86, 0.66), 2.2)
lamp("AREA", (3.4, 1.6, 2.6), 320, (0.45, 0.60, 1.0), 1.5)   # the moon behind it, as in the town
lamp("AREA", (0.5, -4, 0.6), 60, (1.0, 0.7, 0.45), 2.5)
lamp("POINT", (0, 0.1, 1.5), 45, (1.0, 0.62, 0.2))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.30, 0.34, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = 2.3
co = bpy.data.objects.new("c", cam); co.location = (-3.0, -7.2, 5.6)
co.rotation_euler = (Vector((0, 0.12, 0.78)) - co.location).to_track_quat("-Z", "Y").to_euler()
sc.collection.objects.link(co); sc.camera = co
sc.render.engine = "CYCLES"; sc.cycles.samples = SPP; sc.cycles.use_denoising = True
sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 256
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
