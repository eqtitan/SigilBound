"""The great tree of the Ember Orchard page: a Cycles render (CPU, no paid service), finished and saved as Skin/mode_orchard.jpg.

    python orchard_tree.py OUT_DIR [--size 1408x774] [--samples 48] [--no-render]

Needs bpy 5.3.1 (Python 3.13), numpy and pillow. The stages' places on the page (Core/MenuLayout.OrchardSeeds) are the same
points as SEEDS here: every one gets its own branch, so the seeds hang from the tree. Same numbers in, same tree out.
"""
import argparse, math, os, sys
import numpy as np

SEEDS = [(.11, .60), (.285, .56), (.50, .53), (.715, .56), (.89, .60), (.19, .375), (.36, .345), (.64, .345), (.81, .375), (.50, .235)]
VIEW_W = 12.0   # metres across the picture
rng = np.random.default_rng(14)


def grow(aspect):
    """Space colonisation: the crown is a cloud of points, branches grow toward the nearest ones."""
    vh = VIEW_W / aspect
    world = lambda x, y: np.array([(x - .5) * VIEW_W, 0.0, (.86 - y) * vh])
    n = 2600
    p = rng.normal(size=(n, 3)); p /= np.linalg.norm(p, axis=1)[:, None]; p *= rng.random(n)[:, None] ** (1 / 2.4)
    centre = world(.5, .42)
    cloud = centre + p * np.array([VIEW_W * .455, 1.7, vh * .285])
    cloud = cloud[cloud[:, 2] > vh * .23 + .10 * np.abs(cloud[:, 0])]
    goals = np.array([world(*s) for s in SEEDS])
    cloud = np.vstack([cloud, np.repeat(goals, 14, 0) + rng.normal(scale=.08, size=(140, 3))])
    pos, parent = [np.array([0., 0., -.1])], [-1]
    while pos[-1][2] < vh * .245:
        k = len(pos); pos.append(pos[-1] + np.array([math.sin(k * .5) * .035, math.cos(k * .4) * .02, .1])); parent.append(k - 1)
    alive = np.ones(len(cloud), bool); step = .12
    for _ in range(170):
        P = np.array(pos); C = cloud[alive]
        if len(C) == 0: break
        d = np.linalg.norm(C[:, None] - P[None], axis=2); near = d.argmin(1); dist = d.min(1)
        grown = 0
        for i in np.unique(near[dist < 5]):
            v = C[near == i] - P[i]; v = (v / np.linalg.norm(v, axis=1)[:, None]).mean(0) + rng.normal(scale=.14, size=3); v /= np.linalg.norm(v)
            q = P[i] + v * step
            if np.min(np.linalg.norm(P - q, axis=1)) < step * .45: continue
            pos.append(q); parent.append(int(i)); grown += 1
        P = np.array(pos); d = np.linalg.norm(cloud[:, None] - P[None], axis=2).min(1); alive &= d > .17
        if not grown: break
    pos, parent = np.array(pos), np.array(parent); area = np.zeros(len(pos)); kids = np.bincount(parent[1:], minlength=len(pos))
    for i in range(len(pos) - 1, 0, -1):
        if kids[i] == 0: area[i] = .011 ** 2.2
        area[parent[i]] += area[i]
    return pos, parent, kids, area ** (1 / 2.2), vh


def render(out, w, h, samples):
    import bpy
    from mathutils import Vector
    pos, parent, kids, rad, vh = grow(w / h); print('nodes', len(pos), 'trunk', rad[0])
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    def mat(name):
        m = bpy.data.materials.new(name); m.use_nodes = True; return m, m.node_tree.nodes, m.node_tree.links
    # bark: near black, ridged, its cracks glowing low on the trunk
    bark, N, K = mat('bark'); b = N['Principled BSDF']; b.inputs['Roughness'].default_value = .85
    co = N.new('ShaderNodeTexCoord'); mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (7, 7, 1.3); K.new(co.outputs['Object'], mp.inputs[0])
    no = N.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = 2.2; no.inputs['Detail'].default_value = 9; K.new(mp.outputs[0], no.inputs['Vector'])
    cr = N.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].color = (.012, .007, .007, 1); cr.color_ramp.elements[1].color = (.10, .055, .045, 1); K.new(no.outputs[0], cr.inputs[0]); K.new(cr.outputs[0], b.inputs['Base Color'])
    bu = N.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .9; bu.inputs['Distance'].default_value = .08; K.new(no.outputs[0], bu.inputs['Height']); K.new(bu.outputs[0], b.inputs['Normal'])
    vo = N.new('ShaderNodeTexVoronoi'); vo.feature = 'DISTANCE_TO_EDGE'; vo.inputs['Scale'].default_value = .85; ws = N.new('ShaderNodeTexNoise'); ws.inputs['Scale'].default_value = 1.6; K.new(mp.outputs[0], ws.inputs['Vector']); mx = N.new('ShaderNodeVectorMath'); mx.operation = 'MULTIPLY_ADD'; mx.inputs[1].default_value = (1.6, 1.6, 1.6); K.new(ws.outputs[1], mx.inputs[0]); K.new(mp.outputs[0], mx.inputs[2]); K.new(mx.outputs[0], vo.inputs['Vector'])
    er = N.new('ShaderNodeValToRGB'); er.color_ramp.elements[0].color = (1, 1, 1, 1); er.color_ramp.elements[1].position = .05; er.color_ramp.elements[1].color = (0, 0, 0, 1); K.new(vo.outputs['Distance'], er.inputs[0])
    sx = N.new('ShaderNodeSeparateXYZ'); K.new(co.outputs['Object'], sx.inputs[0]); mr = N.new('ShaderNodeMapRange'); mr.inputs[1].default_value = 0; mr.inputs[2].default_value = 2.6; mr.inputs[3].default_value = 2.2; mr.inputs[4].default_value = 0; K.new(sx.outputs[2], mr.inputs[0])
    mu = N.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; K.new(er.outputs[0], mu.inputs[0]); K.new(mr.outputs[0], mu.inputs[1]); K.new(mu.outputs[0], b.inputs['Emission Strength']); b.inputs['Emission Color'].default_value = (1, .16, .03, 1)
    # branches: one poly curve for every chain between forks
    cu = bpy.data.curves.new('tree', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 1; cu.bevel_resolution = 4; ch = {}
    for i in range(1, len(pos)): ch.setdefault(parent[i], []).append(i)
    stack = [[0]]
    while stack:
        c = stack.pop()
        while True:
            nx = ch.get(c[-1], [])
            if not nx: break
            nx = sorted(nx, key=lambda k: -rad[k]); stack += [[c[-1], k] for k in nx[1:]]; c.append(nx[0])
        if len(c) < 2: continue
        sp = cu.splines.new('POLY'); sp.points.add(len(c) - 1)
        for k, i in enumerate(c):
            r = rad[i] if k or len(c) == 1 or i == 0 else rad[c[1]]
            flare = 1 + 1.5 * math.exp(-max(0, pos[i][2]) * 3.2); sp.points[k].co = (*pos[i], 1); sp.points[k].radius = r * 1.15 * flare
    ob = bpy.data.objects.new('tree', cu); sc.collection.objects.link(ob); cu.materials.append(bark)
    # roots
    ro = bpy.data.curves.new('roots', 'CURVE'); ro.dimensions = '3D'; ro.bevel_depth = 1; ro.bevel_resolution = 4; ro.materials.append(bark)
    for k in range(11):
        a = k / 11 * 2 * math.pi + rng.normal(scale=.15); L = rng.uniform(1.3, 2.9); sp = ro.splines.new('POLY'); sp.points.add(13)
        for j in range(14):
            t = j / 13; aa = a + math.sin(t * 5 + k) * .22; sp.points[j].co = (math.cos(aa) * L * t, math.sin(aa) * L * t * .8, .30 * (1 - t) ** 2.4 - .06 * t + .05 * math.sin(t * 9 + k), 1); sp.points[j].radius = rad[0] * .62 * (1 - t) ** .8 + .012
    sc.collection.objects.link(bpy.data.objects.new('roots', ro))
    # leaves of ember: small kites round the thin twigs, clear of the places where the seeds hang
    tips = np.where(rad < .035)[0]; per = 8; base = np.repeat(pos[tips], per, 0) + rng.normal(scale=.13, size=(len(tips) * per, 3))
    aspect = w / h; seeds = np.array([[(x - .5) * VIEW_W, (.86 - y) * vh] for x, y in SEEDS]); away = np.min(np.linalg.norm(base[:, None, [0, 2]] - seeds[None], axis=2), axis=1); base = base[(away > .40) | (base[:, 1] > .35)]
    m = len(base); u = rng.normal(size=(m, 3)); u /= np.linalg.norm(u, axis=1)[:, None]; v = np.cross(u, rng.normal(size=(m, 3))); v /= np.linalg.norm(v, axis=1)[:, None]; s = rng.uniform(.035, .085, m)[:, None]
    vt = np.stack([base - u * s, base + v * s * .45, base + u * s, base - v * s * .45], 1).reshape(-1, 3); me = bpy.data.meshes.new('leaves'); me.from_pydata(vt.tolist(), [], np.arange(m * 4).reshape(-1, 4).tolist())
    heat = np.clip(rng.beta(1.3, 3.0, m) + .34 * np.exp(-np.linalg.norm((base - [0, 0, vh * .42]) / [2.6, 2, 1.3], axis=1) ** 2) - .08, 0, 1); at = me.attributes.new('heat', 'FLOAT', 'POINT'); at.data.foreach_set('value', np.repeat(heat, 4).astype('f'))
    lf, N, K = mat('leaf'); b = N['Principled BSDF']; b.inputs['Roughness'].default_value = .6; a = N.new('ShaderNodeAttribute'); a.attribute_name = 'heat'
    c = N.new('ShaderNodeValToRGB'); e = c.color_ramp.elements; e[0].color = (.05, .003, .008, 1); e[1].color = (1, .52, .12, 1); x = e.new(.42); x.color = (.55, .02, .02, 1); x = e.new(.72); x.color = (1, .16, .025, 1)
    K.new(a.outputs['Fac'], c.inputs[0]); K.new(c.outputs[0], b.inputs['Base Color']); K.new(c.outputs[0], b.inputs['Emission Color']); q = N.new('ShaderNodeMath'); q.operation = 'POWER'; q.inputs[1].default_value = 2.6; K.new(a.outputs['Fac'], q.inputs[0]); z = N.new('ShaderNodeMath'); z.operation = 'MULTIPLY'; z.inputs[1].default_value = 2.6; K.new(q.outputs[0], z.inputs[0]); K.new(z.outputs[0], b.inputs['Emission Strength'])
    me.materials.append(lf); sc.collection.objects.link(bpy.data.objects.new('leaves', me)); print('leaves', m)
    # ground: burnt earth with fallen leaves
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=220, y_subdivisions=160, size=1, location=(0, 2, -.02)); g = bpy.context.object; g.scale = (40, 40, 1); gd, N, K = mat('ground'); b = N['Principled BSDF']; b.inputs['Roughness'].default_value = .55
    co = N.new('ShaderNodeTexCoord'); no = N.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = 45; no.inputs['Detail'].default_value = 10; K.new(co.outputs['Object'], no.inputs['Vector']); cr = N.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].color = (.008, .005, .006, 1); cr.color_ramp.elements[1].color = (.075, .035, .03, 1); K.new(no.outputs[0], cr.inputs[0]); K.new(cr.outputs[0], b.inputs['Base Color'])
    bu = N.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = 1; bu.inputs['Distance'].default_value = .12; K.new(no.outputs[0], bu.inputs['Height']); K.new(bu.outputs[0], b.inputs['Normal']); g.data.materials.append(gd)
    k = 2600; f = np.stack([rng.normal(scale=3.6, size=k), rng.normal(scale=2.0, size=k) + .3, np.full(k, .03)], 1); a = rng.uniform(0, 6.28, k); u = np.stack([np.cos(a), np.sin(a), rng.normal(scale=.3, size=k)], 1); v = np.stack([-np.sin(a), np.cos(a), rng.normal(scale=.3, size=k)], 1); s = rng.uniform(.03, .075, k)[:, None]
    vt = np.stack([f - u * s, f + v * s * .45, f + u * s, f - v * s * .45], 1).reshape(-1, 3); fm = bpy.data.meshes.new('fallen'); fm.from_pydata(vt.tolist(), [], np.arange(k * 4).reshape(-1, 4).tolist()); at = fm.attributes.new('heat', 'FLOAT', 'POINT'); at.data.foreach_set('value', np.repeat(rng.beta(1.2, 3.2, k), 4).astype('f')); fm.materials.append(lf); sc.collection.objects.link(bpy.data.objects.new('fallen', fm))
    # the orchard behind: rows of dead trees in red haze, each row a darker cut-out in front of a brighter one
    for row, (y, col) in enumerate([(5, (.0045, .0015, .003)), (9, (.011, .003, .005)), (14, (.026, .006, .008))]):
        sm, N, K = mat(f'row{row}'); em = N.new('ShaderNodeEmission'); em.inputs[0].default_value = (*col, 1); K.new(em.outputs[0], N['Material Output'].inputs[0])
        rc = bpy.data.curves.new(f'row{row}', 'CURVE'); rc.dimensions = '3D'; rc.bevel_depth = 1; rc.materials.append(sm)
        def limb(p, d, r, L, deep):
            n = 7; sp = rc.splines.new('POLY'); sp.points.add(n)
            for j in range(n + 1):
                sp.points[j].co = (p[0], y, p[1], 1); sp.points[j].radius = r * (1 - .6 * j / n)
                if deep and j > 1 and rng.random() < .62: limb(p.copy(), d + rng.choice([-1, 1]) * rng.uniform(.4, 1.0), r * .5 * (1 - .5 * j / n), L * .62, deep - 1)
                p = p + np.array([math.sin(d), math.cos(d)]) * L / n; d += rng.normal(scale=.16)
        for x in np.linspace(-15, 15, 11 + row * 4): limb(np.array([x + rng.normal(scale=.5), -.3]), rng.normal(scale=.08), rng.uniform(.10, .19) * (1 + row * .25), rng.uniform(2.6, 4.2) * (1 + row * .3), 3)
        sc.collection.objects.link(bpy.data.objects.new(f'row{row}', rc))
        # mist lying on the ground in front of the row: thick at the foot, gone at two metres
        bpy.ops.mesh.primitive_plane_add(size=1, location=(0, y - 1.2, 1.1), rotation=(math.pi / 2, 0, 0)); fog = bpy.context.object; fog.scale = (60, 2.8, 1); fm2, N, K = mat(f'mist{row}'); em = N.new('ShaderNodeEmission'); em.inputs[0].default_value = ((.040, .009, .010, 1), (.055, .012, .012, 1), (.075, .016, .014, 1))[row]; tr = N.new('ShaderNodeBsdfTransparent'); mi = N.new('ShaderNodeMixShader')
        co = N.new('ShaderNodeTexCoord'); se = N.new('ShaderNodeSeparateXYZ'); K.new(co.outputs['Generated'], se.inputs[0]); ra = N.new('ShaderNodeValToRGB'); ra.color_ramp.interpolation = 'EASE'; ra.color_ramp.elements[0].position = .25; ra.color_ramp.elements[0].color = (.97, .97, .97, 1); ra.color_ramp.elements[1].color = (0, 0, 0, 1); K.new(se.outputs[1], ra.inputs[0]); K.new(ra.outputs[0], mi.inputs[0]); K.new(tr.outputs[0], mi.inputs[1]); K.new(em.outputs[0], mi.inputs[2]); K.new(mi.outputs[0], N['Material Output'].inputs[0]); fog.data.materials.append(fm2)
    # sky: a red dawn low behind the trunks
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 22, 6), rotation=(math.pi / 2, 0, 0)); sk = bpy.context.object; sk.scale = (70, 40, 1); sm, N, K = mat('sky'); em = N.new('ShaderNodeEmission'); K.new(em.outputs[0], N['Material Output'].inputs[0]); co = N.new('ShaderNodeTexCoord'); mp = N.new('ShaderNodeMapping'); mp.inputs['Location'].default_value = (0, 4.2, 0); mp.inputs['Scale'].default_value = (.075 * 70, .16 * 40, 1); K.new(co.outputs['Object'], mp.inputs[0])
    gr = N.new('ShaderNodeTexGradient'); gr.gradient_type = 'SPHERICAL'; mp.inputs['Location'].default_value = (0, .55, 0); K.new(mp.outputs[0], gr.inputs[0]); cr = N.new('ShaderNodeValToRGB'); e = cr.color_ramp.elements; e[0].color = (.010, .004, .010, 1); e[1].color = (.34, .055, .025, 1); x = e.new(.5); x.color = (.050, .008, .014, 1); e[0].color = (.004, .002, .006, 1); K.new(gr.outputs[0], cr.inputs[0]); K.new(cr.outputs[0], em.inputs[0]); sk.data.materials.append(sm)
    def lamp(kind, loc, col, power, size=1, aim=None):
        l = bpy.data.lights.new('l', kind); l.color = col; l.energy = power
        if kind == 'AREA': l.size = size
        else: l.shadow_soft_size = size
        o = bpy.data.objects.new('l', l); o.location = loc; sc.collection.objects.link(o)
        if aim: o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    lamp('AREA', (-5, -7, 7), (.55, .62, 1), 170, 4, (0, 0, 2)); lamp('AREA', (6, 5, 4), (1, .30, .12), 420, 4, (0, 0, 2.5)); lamp('AREA', (-6, 5, 3), (1, .22, .12), 330, 4, (0, 0, 2.5)); lamp('POINT', (.2, -.4, 3.4), (1, .35, .1), 60, .5); lamp('POINT', (0, -1.6, .5), (1, .3, .08), 30, .5)
    ca = bpy.data.cameras.new('c'); ca.type = 'ORTHO'; ca.ortho_scale = VIEW_W; co = bpy.data.objects.new('c', ca); tilt = math.radians(3.5); mid = (.86 - .5) * vh; co.location = (0, -20 * math.cos(tilt), mid + 20 * math.sin(tilt)); co.rotation_euler = (math.pi / 2 - tilt, 0, 0); sc.collection.objects.link(co); sc.camera = co
    r = sc.render; r.engine = 'CYCLES'; r.resolution_x, r.resolution_y = w, h; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4; sc.cycles.device = 'CPU'; sc.view_settings.view_transform = 'AgX'; r.image_settings.file_format = 'PNG'; r.image_settings.color_depth = '16'; r.filepath = os.path.join(out, 'orchard_raw.png'); bpy.ops.render.render(write_still=True)


def finish(out):
    """Haze, bloom, floating embers, and edges that sink into the page's dark."""
    import cv2
    im = cv2.imread(os.path.join(out, 'orchard_raw.png'), cv2.IMREAD_UNCHANGED)[:, :, :3].astype('f4') / 65535; h, w = im.shape[:2]
    y, x = np.mgrid[0:h, 0:w].astype('f4'); x /= w; y /= h
    haze = np.exp(-((y - .815) / .035) ** 2) * (.5 + .5 * np.cos((x - .5) * 3)); im = im * (1 - .45 * haze[..., None]) + haze[..., None] * np.array([.030, .032, .13], 'f4')
    spark = np.zeros_like(im); r2 = np.random.default_rng(3)
    for _ in range(170):
        cx, cy = r2.random() * w, (r2.random() ** .8) * h * .92; rad = r2.uniform(.7, 2.2) * w / 1280; cv2.circle(spark, (int(cx * 8), int(cy * 8)), int(rad * 8), tuple(float(c) for c in np.array([.12, .45, 1.]) * r2.uniform(.3, 1)), -1, cv2.LINE_AA, 3)
    im = im + spark; hot = np.clip(im - .42, 0, None); glow = sum(cv2.GaussianBlur(hot, (0, 0), s * w / 1280) * k for s, k in ((4, .35), (14, .35), (46, .45))); im = im + glow
    edge = lambda d, a: np.clip(d / a, 0, 1) ** 1 * (np.pi / 2); fade = np.sin(edge(x, .16)) * np.sin(edge(1 - x, .16)) * np.sin(edge(y, .13)) * np.sin(edge(1 - y, .22))
    dark = np.array([.043, .020, .032], 'f4')   # Client/OrchardPage.OrchardDark
    im = dark + (np.clip(im, 0, 1) - dark) * fade[..., None]; cv2.imwrite(os.path.join(out, 'mode_orchard.jpg'), (np.clip(im, 0, 1) * 255 + .5).astype('u1'), [cv2.IMWRITE_JPEG_QUALITY, 88])


if __name__ == '__main__':
    a = argparse.ArgumentParser(); a.add_argument('out'); a.add_argument('--size', default="1408x774"); a.add_argument('--samples', type=int, default=48); a.add_argument('--no-render', action='store_true'); a = a.parse_args()
    os.makedirs(a.out, exist_ok=True); w, h = map(int, a.size.split('x'))
    if not a.no_render: render(a.out, w, h, a.samples)
    finish(a.out)
