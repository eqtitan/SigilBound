"""Wynn's white falcon, modelled (regen worker A, 2026-12-05), for accessory_attach's head_top socket.

Why: TRELLIS built the falcon from thin feather plates. Across rounds 3-5 it was charcoal on its far side, perforated,
then (mirrored, re-closed, cored) still showed slits at the neck and wings on the hero page. At 10 cm on his shoulder a
clean closed low-poly bird reads better than a damaged detailed one, so it is built here: body, head, hooked beak, two
folded wings, tail, two feet and eyes, each a closed solid that overlaps its neighbours. White with dark flecks on the
wings, back and tail (a gyrfalcon, as in his portrait), yellow beak and feet, dark eyes and wing tips.

    blender -b --python falcon_wynn.py -- OUT.glb
Blender space: z up, the bird faces -Y, perched upright; about 1 unit tall, feet at the bottom.
"""
import bpy, bmesh, sys, math, os, tempfile
import numpy as np
from PIL import Image
from mathutils import Matrix, Vector

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

# texture: left half white feathers (top: plain, bottom: flecked), right half: yellow | dark | wing-tip grey
N = 256
img = np.zeros((N, N, 3), np.float32)
img[:, :N // 2] = (0.95, 0.96, 0.98)
# lower left quadrant: the wings, back and tail - mid grey with a few bold dark bars (round 6: fine flecks vanished at
# battle size and the bird read as a white tag; the portrait's falcon has grey-barred wings)
img[N // 2:, :N // 2] = (0.88, 0.89, 0.93)
# round 7 polish: pale grey bars, thin, on near-white (the bold navy bars read zebra from battle-left; the portrait's
# bird is lightly flecked white). The dark stays on the wing tips and tail end.
for k in range(6):
    y0 = N // 2 + 8 + k * 20; img[y0:y0 + 5, :N // 2] = (0.58, 0.60, 0.67)
img[:N // 2, N // 2:] = (0.92, 0.68, 0.16)                  # yellow
img[N // 2:, N // 2:3 * N // 4] = (0.07, 0.07, 0.08)        # dark (eyes, beak tip, claws)
img[N // 2:, 3 * N // 4:] = (0.30, 0.31, 0.35)              # wing tips and tail bars
tex = os.path.join(tempfile.gettempdir(), "wynn_falcon_tex.png")
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(tex)
REG = {"white": (0.02, 0.48, 0.02, 0.48), "fleck": (0.02, 0.48, 0.52, 0.98), "yellow": (0.55, 0.95, 0.05, 0.45),
       "dark": (0.53, 0.72, 0.55, 0.95), "tip": (0.78, 0.97, 0.55, 0.95)}   # u0, u1, v0, v1 (glTF v down)

bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")
def paint(faces, region, lo=None, hi=None):
    """planar UVs inside a region (x, z of the face corners), so flecks spread over a wing"""
    u0, u1, v0, v1 = REG[region]
    pts = [l.vert.co for f in faces for l in f.loops]
    xs = [p.x for p in pts]; zs = [p.z for p in pts]; ax, bx, az, bz = min(xs), max(xs), min(zs), max(zs)
    for f in faces:
        for l in f.loops:
            a = (l.vert.co.x - ax) / max(bx - ax, 1e-6); b = (l.vert.co.z - az) / max(bz - az, 1e-6)
            l[uvl].uv = (u0 + a * (u1 - u0), 1 - (v0 + (1 - b) * (v1 - v0)))

def blob(centre, radii, region, rot=None, seg=10, rings=7, tipregion=None, tipbelow=None):
    r = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    M = Matrix.Translation(Vector(centre)) @ (rot or Matrix()) @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    bmesh.ops.transform(bm, matrix=M, verts=r["verts"])
    faces = list({f for v in r["verts"] for f in v.link_faces})
    paint(faces, region)
    if tipregion:   # the lowest part of a wing or the tail is darker
        paint([f for f in faces if f.calc_center_median().z < tipbelow], tipregion)
    return faces

rx = lambda deg: Matrix.Rotation(math.radians(deg), 4, "X")
ry = lambda deg: Matrix.Rotation(math.radians(deg), 4, "Y")
# chest: broad and deep, plain white; belly narrower below it (a raptor's wedge, not a capsule)
blob((0, -0.015, 0.500), (0.170, 0.165, 0.200), "white", rot=rx(-10), seg=12, rings=8)
blob((0, 0.015, 0.310), (0.120, 0.130, 0.220), "white", rot=rx(-10), seg=10, rings=7)
# back: a barred shell proud of the rear
blob((0, 0.050, 0.440), (0.150, 0.130, 0.270), "fleck", rot=rx(-12), seg=12, rings=8)
# neck pinched in, head clearly narrower than the chest
blob((0, -0.045, 0.690), (0.075, 0.080, 0.070), "white", seg=8, rings=5)
blob((0, -0.065, 0.790), (0.088, 0.102, 0.082), "white", seg=10, rings=7)
# dark cap and a cheek mark round each eye (the falcon's frown and moustache)
blob((0, -0.045, 0.838), (0.076, 0.085, 0.040), "tip", seg=8, rings=5)
for s in (1, -1):
    blob((s * 0.076, -0.105, 0.785), (0.014, 0.030, 0.044), "tip", rot=rx(15), seg=6, rings=4)
    blob((s * 0.080, -0.122, 0.806), (0.012, 0.012, 0.012), "dark", seg=6, rings=4)
# heavy hooked beak: yellow cere, dark tip curving down from its front (no bar under it)
blob((0, -0.172, 0.782), (0.036, 0.058, 0.036), "yellow", rot=rx(25), seg=8, rings=5)
blob((0, -0.222, 0.750), (0.020, 0.026, 0.036), "dark", rot=rx(40), seg=6, rings=4)
# folded wings: their own shapes standing proud of the body, shoulders showing from the front, tips crossing the tail
for s in (1, -1):
    blob((s * 0.150, 0.050, 0.420), (0.055, 0.135, 0.320), "fleck", rot=ry(s * -7) @ rx(-16), seg=10, rings=7, tipregion="dark", tipbelow=0.17)
# tail: a flat barred wedge continuing the back's line below the wing tips
blob((0, 0.090, 0.165), (0.085, 0.040, 0.200), "fleck", rot=rx(-10), seg=8, rings=6, tipregion="dark", tipbelow=0.02)
# legs and feet: feathered thighs, yellow toes
for s in (1, -1):
    blob((s * 0.060, -0.020, 0.170), (0.050, 0.058, 0.090), "white", seg=8, rings=5)
    blob((s * 0.060, -0.045, 0.060), (0.036, 0.064, 0.026), "yellow", seg=8, rings=4)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces)
me = bpy.data.meshes.new("wynn_falcon"); bm.to_mesh(me); bm.free()
for p in me.polygons:
    p.use_smooth = True
ob = bpy.data.objects.new("wynn_falcon", me); bpy.context.scene.collection.objects.link(ob)
mat = bpy.data.materials.new("wynn_falcon"); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; ti = mat.node_tree.nodes.new("ShaderNodeTexImage")
ti.image = bpy.data.images.load(tex); mat.node_tree.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
print("[falcon] %d tris -> %s" % (len(me.polygons), out))
