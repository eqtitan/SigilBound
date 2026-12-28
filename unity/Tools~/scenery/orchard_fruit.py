"""The fruit of the Ember Orchard page in its three states, side by side: closed husk, ripe and burning, split open to its seeds.

    python orchard_fruit.py OUT_DIR [--size 256] [--samples 96]     (saved as Skin/orchard_fruit.png)

Needs bpy 5.3.1 (Python 3.13), numpy. A Cycles render on the CPU, no paid service. Same numbers in, same fruit out.
"""
import argparse, math, os
import numpy as np
import bpy
from mathutils import Vector

ap = argparse.ArgumentParser(); ap.add_argument('out'); ap.add_argument('--size', type=int, default=256); ap.add_argument('--samples', type=int, default=96); a = ap.parse_args(); os.makedirs(a.out, exist_ok=True)
rng = np.random.default_rng(5); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene


def mat(name, **kw):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    for k, v in kw.items(): b.inputs[k.replace('_', ' ')].default_value = v
    return m, m.node_tree.nodes, m.node_tree.links, b


def skin(name, dark, light, crack, glow, rough, coat):
    """Leathery rind with light behind its cracks."""
    m, N, K, b = mat(name, Roughness=rough, Coat_Weight=coat, Coat_Roughness=.12); co = N.new('ShaderNodeTexCoord')
    n = N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 3.2; n.inputs['Detail'].default_value = 8; K.new(co.outputs['Object'], n.inputs['Vector'])
    r = N.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position = .32; r.color_ramp.elements[1].position = .7; r.color_ramp.elements[0].color = (*dark, 1); r.color_ramp.elements[1].color = (*light, 1); K.new(n.outputs[0], r.inputs[0]); K.new(r.outputs[0], b.inputs['Base Color'])
    bu = N.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .35; bu.inputs['Distance'].default_value = .06; K.new(n.outputs[0], bu.inputs['Height']); K.new(bu.outputs[0], b.inputs['Normal'])
    mx = N.new('ShaderNodeVectorMath'); mx.operation = 'MULTIPLY_ADD'; mx.inputs[1].default_value = (.7, .7, .7); K.new(n.outputs[1], mx.inputs[0]); K.new(co.outputs['Object'], mx.inputs[2])
    v = N.new('ShaderNodeTexVoronoi'); v.feature = 'DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value = 1.25; K.new(mx.outputs[0], v.inputs['Vector'])
    e = N.new('ShaderNodeValToRGB'); e.color_ramp.elements[0].color = (1, 1, 1, 1); e.color_ramp.elements[1].position = crack; e.color_ramp.elements[1].color = (0, 0, 0, 1); K.new(v.outputs['Distance'], e.inputs[0])
    mu = N.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; mu.inputs[1].default_value = glow; K.new(e.outputs[0], mu.inputs[0]); K.new(mu.outputs[0], b.inputs['Emission Strength']); b.inputs['Emission Color'].default_value = (1, .20, .025, 1)
    return m


def fruit(x, m, split=False):
    """Body of revolution with a pomegranate's crown on top; split: a pointed opening cut into the front."""
    U, V = 256, 144; vs, fs = [], []; prof = [(math.sin(math.pi * t) ** .92 * (1 + .05 * math.sin(math.pi * t * 2)), -math.cos(math.pi * t) * .94) for t in np.linspace(0.0001, .9999, V)]
    def open_(ang, z):   # ang 0 = toward the viewer
        w = .56 * max(0, 1 - ((z - .02) / .74) ** 2) ** .8 * (1 + .10 * math.sin(z * 17)); return abs(ang) < w
    for j, (r, z) in enumerate(prof):
        for i in range(U):
            t = i / U * 2 * math.pi - math.pi / 2; k = 1 + .025 * math.cos(t * 6); vs.append((math.cos(t) * r * k, math.sin(t) * r * k, z))
    for j in range(V - 1):
        for i in range(U):
            ang = ((i + .5) / U * 2 * math.pi + math.pi) % (2 * math.pi) - math.pi
            if split and open_(ang, (prof[j][1] + prof[j + 1][1]) / 2): continue
            fs.append((j * U + i, j * U + (i + 1) % U, (j + 1) * U + (i + 1) % U, (j + 1) * U + i))
    me = bpy.data.meshes.new('rind'); me.from_pydata(vs, [], fs); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.materials.append(m); o = bpy.data.objects.new('rind', me); o.location.x = x; o.rotation_euler = (math.radians(12), math.radians(-7), 0); sc.collection.objects.link(o)
    if split: s = o.modifiers.new('s', 'SOLIDIFY'); s.thickness = .10; s.offset = -1
    crown = bpy.data.meshes.new('crown'); cv, cf = [], []
    for k in range(6):
        t = k / 6 * 2 * math.pi; p = lambda r, h, d: (math.cos(t + d) * r, math.sin(t + d) * r, h); q = len(cv); cv += [p(.17, .84, -.5), p(.17, .84, .5), p(.26, 1.02, .3), p(.34, 1.22, 0), p(.26, 1.02, -.3)]; cf.append((q, q + 1, q + 2, q + 3, q + 4))
    crown.from_pydata(cv, [], cf); crown.materials.append(m); c = bpy.data.objects.new('crown', crown); c.parent = o; sc.collection.objects.link(c); s = c.modifiers.new('s', 'SOLIDIFY'); s.thickness = .05
    return o


fruit(-2.6, skin('husk', (.010, .006, .007), (.055, .024, .024), .018, .8, .62, .15))
ripe = fruit(0, skin('ripe', (.30, .010, .012), (.75, .06, .02), .042, 2.6, .32, 1))
won = fruit(2.6, skin('won', (.16, .010, .014), (.42, .035, .022), .0, 0, .34, .9), True)
seed, N, K, b = mat('seed', Base_Color=(.75, .02, .02, 1), Roughness=.08, Coat_Weight=1, Emission_Color=(1, .05, .02, 1), Emission_Strength=.28); hot, *_ = mat('hot', Base_Color=(1, .3, .05, 1), Emission_Color=(1, .30, .04, 1), Emission_Strength=1.5, Roughness=.2)
pts = []
while len(pts) < 150:
    p = rng.normal(size=3); p /= np.linalg.norm(p); p *= .80
    if p[1] < .1 and all(np.linalg.norm(p - q) > .145 for q in pts): pts.append(p)
    elif rng.random() < .0004: break
for k, p in enumerate(pts):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=.105, location=p); s = bpy.context.object; s.scale = (.85, 1.1, 1.1); s.parent = won; bpy.ops.object.shade_smooth(); s.data.materials.append(hot if rng.random() < .22 else seed)
bpy.ops.mesh.primitive_uv_sphere_add(radius=.72, location=(0, 0, 0)); core = bpy.context.object; core.parent = won; core.data.materials.append(mat('core', Base_Color=(.25, .02, .01, 1), Emission_Color=(1, .12, .02, 1), Emission_Strength=.5)[0])


def lamp(loc, col, power, size):
    l = bpy.data.lights.new('l', 'AREA'); l.color = col; l.energy = power; l.size = size; o = bpy.data.objects.new('l', l); o.location = loc; o.rotation_euler = (-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(o)


lamp((-3, -5, 6), (1, .86, .72), 420, 3.5); lamp((5, 3, 3), (1, .32, .12), 700, 4); lamp((-6, 3, 0), (.9, .25, .3), 420, 4); lamp((0, -6, -4), (1, .4, .2), 90, 4)
cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = 7.8; c = bpy.data.objects.new('c', cam); c.location = (0, -12, .10); c.rotation_euler = (math.pi / 2, 0, 0); sc.collection.objects.link(c); sc.camera = c
r = sc.render; r.engine = 'CYCLES'; r.film_transparent = True; r.resolution_x, r.resolution_y = a.size * 3, a.size; sc.cycles.samples = a.samples; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 5; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'
r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; r.filepath = os.path.join(a.out, 'orchard_fruit.png'); bpy.ops.render.render(write_still=True)
