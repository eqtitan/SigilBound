"""Dorian's anchor on its chain as ONE hand item for accessory_attach.py `hand_r:swing --along` (regen-a, 2026-12-18).

    blender -b --python parts_dorian.py -- dorian_anchor.glb OUT.glb [--links 4] [--pitch 0.05] [--anchor 0.45] [--tris 1800]
        [--rmaj 0.016] [--rmin 0.0055] [--coil TURNS] [--coil-band 0.26,0.50] [--coil-r 0.009] [--coil-sides 6] [--coil-shank R]
    shipped (2026-12-18, real-build review: concept B's anchor runs hip to below the knee, rope on the shank):
        --tris 1550 --links 2 --pitch 0.06 --rmaj 0.019 --rmin 0.0065 --anchor 0.58 --coil 4 --coil-band 0.26,0.46 --coil-shank 0.016
        --coil-sides 5   (faces are quads: the hero has 14,9xx triangles with it, inside the Rare band)

The picked concept (option B) has him hold a short iron chain in his right fist with the anchor hanging from it. TRELLIS
fuses chain links (L050), so only the anchor is generated (dorian_anchor.glb: ring at +Y, lying flat); this builds the rest
along the item's long axis (+Z up, metres, so accessory_attach scales it by 1 with --size = the printed length):
  z  0 .. +0.05            a rope wrap (the grip, inside the fist: rigid on hand_r, as everything above TOP = 0)
  z  0 .. -links*pitch     `links` interlocking oval iron links, link j centred at -(j + 0.5) * pitch (spring bone j)
  z  below                 the anchor, ring up, its ring through the last link (spring bone `links`, the last one)
  --coil TURNS             a rope coil wound round the shank over --coil-band (fractions of the anchor height from its top),
                           fitted to the shank's own radius at each height, textured with the brightest rope texels: the
                           generated rope is thin and dark and did not read at battle distance
Run accessory_attach with  --swing ITEM=0,-(links+1)*pitch,links+1  so each link gets its own Chain-kind bone and the
anchor the last; --grip ITEM=<printed grip> puts z 0 in the palm; --along hangs it below the fist when the arm hangs.
Links and the grip take their UVs from the anchor's own iron and rope texels (one texture)."""
import bpy, bmesh, sys, math, argparse
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("out")
ap.add_argument("--links", type=int, default=4); ap.add_argument("--pitch", type=float, default=0.05)
ap.add_argument("--anchor", type=float, default=0.45); ap.add_argument("--tris", type=int, default=1800)
ap.add_argument("--rmaj", type=float, default=0.016); ap.add_argument("--rmin", type=float, default=0.0055)
ap.add_argument("--coil", type=int, default=0); ap.add_argument("--coil-band", default="0.26,0.50"); ap.add_argument("--coil-r", type=float, default=0.009)
ap.add_argument("--coil-sides", type=int, default=6); ap.add_argument("--coil-shank", type=float, default=0.0)   # shank radius under the coil; 0 = measure it
a = ap.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a.src)
o = [x for x in bpy.data.objects if x.type == "MESH"][0]
bpy.context.view_layer.objects.active = o; o.select_set(True); o.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
o.data.transform(Matrix.Rotation(math.radians(90), 4, "X"))   # ring +Y -> +Z (hangs ring up)
if len(o.data.polygons) > a.tris:
    # decimating stretched faces across the generator's UV island gaps (white lines along the seams): decimate a copy,
    # unwrap it afresh and bake the full-detail anchor's colour onto it (Cycles selected-to-active, as rebake_dorian.py)
    src = o.copy(); src.data = o.data.copy(); bpy.context.collection.objects.link(src)
    m = o.modifiers.new("d", "DECIMATE"); m.ratio = a.tris / len(o.data.polygons); bpy.ops.object.modifier_apply(modifier="d")
    for x in bpy.data.objects: x.select_set(x == o)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.004); bpy.ops.object.mode_set(mode="OBJECT")
    simg = [n for n in src.data.materials[0].node_tree.nodes if n.type == "TEX_IMAGE"][0].image
    mat = bpy.data.materials.new("anchor"); mat.use_nodes = True; nt = mat.node_tree
    bimg = bpy.data.images.new("anchor_baked", 1024, 1024, alpha=False)
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = bimg; nt.links.new(tn.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"])
    nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.6; nt.nodes.active = tn
    o.data.materials.clear(); o.data.materials.append(mat)
    for sm in src.data.materials:
        hn = sm.node_tree; ti = [n for n in hn.nodes if n.type == "TEX_IMAGE"][0]; mo = [n for n in hn.nodes if n.type == "OUTPUT_MATERIAL"][0]
        e = hn.nodes.new("ShaderNodeEmission"); hn.links.new(ti.outputs[0], e.inputs[0]); hn.links.new(e.outputs[0], mo.inputs[0])
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 1; sc.cycles.device = "CPU"
    bk = sc.render.bake; bk.use_selected_to_active = True; bk.cage_extrusion = 0.01; bk.max_ray_distance = 0.03; bk.margin = 8
    src.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.bake(type="EMIT"); bimg.pack()
    bpy.data.objects.remove(src, do_unlink=True)
me = o.data
P = np.array([v.co[:] for v in me.vertices]); lo, hi = P.min(0), P.max(0)
k = a.anchor / (hi[2] - lo[2])
top = P[P[:, 2] > hi[2] - 0.08 * (hi[2] - lo[2])]; cx, cy = top[:, 0].mean(), top[:, 1].mean()   # the ring's centre line
ring_top = -a.links * a.pitch + 0.25 * a.pitch    # the ring passes through the last link's lower bend
me.transform(Matrix.Translation((0, 0, ring_top)) @ Matrix.Scale(k, 4) @ Matrix.Translation((-cx, -cy, -hi[2])))
me.update()

# texel pools: iron (dark, low saturation) and rope (brown) faces of the anchor's own texture
mat = me.materials[0]; img = [n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE"][0].image
W, H = img.size; px = np.array(img.pixels[:], np.float32).reshape(H, W, 4)
uvl = me.uv_layers.active.data; iron, rope = [], []
for p in me.polygons:
    uv = np.mean([uvl[li].uv[:] for li in p.loop_indices], 0)
    c = px[min(H - 1, max(0, int(uv[1] * H))), min(W - 1, max(0, int(uv[0] * W))), :3]
    mx, mn = c.max(), c.min()
    # one texel per new face (the face centre's): whole source faces carried their edge highlights onto the links as white streaks
    if 0.08 < mx < 0.30 and mx - mn < 0.05: iron.append([Vector(uv)])
    elif c[0] > c[2] + 0.08 and c[0] > 0.18: rope.append([Vector(uv)])
print(f"[parts] anchor {len(me.polygons)} faces, scale {k:.3f}, ring top {ring_top:.3f}; iron faces {len(iron)}, rope faces {len(rope)}")


def tube(bm, uvb, verts_faces, pool):
    vs, fs = verts_faces; bv = [bm.verts.new(v) for v in vs]
    for q, f in enumerate(fs):
        face = bm.faces.new([bv[i] for i in f]); src = pool[q % len(pool)]
        for t, l in enumerate(face.loops): l[uvb].uv = src[t % len(src)]


def oval_link(c, rot, rmaj, rmin, stretch=1.7, seg=10, sid=5):
    vs, fs = [], []
    for i in range(seg):
        t = 2 * math.pi * i / seg
        for j in range(sid):
            b = 2 * math.pi * j / sid; r = rmaj + rmin * math.cos(b)
            vs.append(c + rot @ Vector((r * math.cos(t), rmin * math.sin(b), r * math.sin(t) * stretch)))
    for i in range(seg):
        for j in range(sid):
            fs.append((i * sid + j, ((i + 1) % seg) * sid + j, ((i + 1) % seg) * sid + (j + 1) % sid, i * sid + (j + 1) % sid))
    return vs, fs


bm = bmesh.new(); bm.from_mesh(me); uvb = bm.loops.layers.uv.active
for j in range(a.links):   # every second link turned a quarter round the chain, so they interlock
    rot = Matrix.Rotation(math.pi / 2 * (j % 2), 3, "Z")
    tube(bm, uvb, oval_link(Vector((0, 0, -(j + 0.5) * a.pitch)), rot, a.rmaj, a.rmin), iron)
if a.coil:
    # shank radius per height: the 90th percentile distance from the anchor's axis of the vertices in a 1 cm slice,
    # within 6 cm of the axis (the stock and the arms stick out further)
    V = np.array([v.co[:] for v in bm.verts if v.co.z < ring_top - 1e-4]); z_top = ring_top
    f0, f1 = (float(x) for x in a.coil_band.split(",")); za, zb = z_top - f0 * a.anchor, z_top - f1 * a.anchor
    def shank_r(z):
        if a.coil_shank > 0: return a.coil_shank
        sl = V[(np.abs(V[:, 2] - z) < 0.005) & (np.hypot(V[:, 0], V[:, 1]) < 0.06)]
        return float(np.percentile(np.hypot(sl[:, 0], sl[:, 1]), 90)) if len(sl) > 3 else 0.015
    bright = sorted(rope, key=lambda t: -sum(px[min(H - 1, int(t[0][1] * H)), min(W - 1, int(t[0][0] * W)), :3]))[:max(1, len(rope) // 3)]
    spt, sides, cr = 10, a.coil_sides, a.coil_r; n = a.coil * spt + 1
    vs, fs = [], []
    for i in range(n):
        t = i / (n - 1); z = za + (zb - za) * t; th = 2 * math.pi * a.coil * t
        rc = shank_r(z) + 0.8 * cr; c = Vector((rc * math.cos(th), rc * math.sin(th), z))
        tan = Vector((-rc * math.sin(th) * 2 * math.pi * a.coil, rc * math.cos(th) * 2 * math.pi * a.coil, zb - za)).normalized()
        nr = Vector((math.cos(th), math.sin(th), 0)); bn = tan.cross(nr).normalized()
        for j in range(sides):
            b = 2 * math.pi * j / sides; vs.append(c + cr * (math.cos(b) * nr + math.sin(b) * bn))
    for i in range(n - 1):
        for j in range(sides):
            fs.append((i * sides + j, i * sides + (j + 1) % sides, (i + 1) * sides + (j + 1) % sides, (i + 1) * sides + j))
    tube(bm, uvb, (vs, fs), bright)
    print(f"[parts] rope coil: {a.coil} turns over z {za:.3f}..{zb:.3f}, shank r {shank_r(za):.3f}..{shank_r(zb):.3f}, {len(fs)} faces")
# the rope grip: a short wrapped cylinder in the palm, above z 0
seg, rings, R = 10, 4, 0.019
vs = [Vector((R * math.cos(2 * math.pi * i / seg), R * math.sin(2 * math.pi * i / seg), 0.004 + 0.046 * r / (rings - 1))) for r in range(rings) for i in range(seg)]
fs = [(r * seg + i, r * seg + (i + 1) % seg, (r + 1) * seg + (i + 1) % seg, (r + 1) * seg + i) for r in range(rings - 1) for i in range(seg)]
fs += [tuple(range(seg))[::-1], tuple((rings - 1) * seg + i for i in range(seg))]
tube(bm, uvb, (vs, fs), rope or iron)
bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
P = np.array([v.co[:] for v in me.vertices]); L = P[:, 2].max() - P[:, 2].min()
grip = (0.0 - P[:, 2].min()) / L
print(f"[parts] item length {L:.4f} m, grip {grip:.4f}, faces {len(me.polygons)}; "
      f"accessory_attach: --size ITEM={L:.4f} --grip ITEM={grip:.4f} --swing ITEM=0,{-(a.links + 1) * a.pitch:.3f},{a.links + 1} --along ITEM")
bpy.ops.export_scene.gltf(filepath=a.out, export_format="GLB", use_selection=True, export_image_format="JPEG", export_jpeg_quality=92)
