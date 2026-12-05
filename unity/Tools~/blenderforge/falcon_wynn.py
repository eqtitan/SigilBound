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
rng = np.random.default_rng(3)
for _ in range(70):   # flecks: short dark dashes, in the lower left quadrant
    cx, cy = rng.integers(4, N // 2 - 6), rng.integers(N // 2 + 4, N - 6); w, h = rng.integers(2, 4), rng.integers(3, 7)
    img[cy:cy + h, cx:cx + w] = (0.22, 0.22, 0.25)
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
# body: an upright teardrop leaning forward, breast plain white
blob((0, 0.0, 0.43), (0.135, 0.150, 0.290), "white", rot=rx(-12), seg=12, rings=8)
# back: a flecked shell just proud of the body's rear half
blob((0, 0.040, 0.45), (0.125, 0.135, 0.265), "fleck", rot=rx(-12), seg=12, rings=8)
# neck and head, set into the shoulders (no ball-on-a-stick)
blob((0, -0.045, 0.665), (0.095, 0.100, 0.090), "white", seg=10, rings=6)
blob((0, -0.070, 0.745), (0.088, 0.100, 0.082), "white", seg=10, rings=7)
# brow ridge: the falcon's frown, flecked crown
blob((0, -0.060, 0.790), (0.078, 0.085, 0.040), "fleck", seg=8, rings=5)
# beak: yellow cere, dark hooked tip pointing down
blob((0, -0.165, 0.735), (0.026, 0.040, 0.026), "yellow", rot=rx(30), seg=8, rings=5)
blob((0, -0.196, 0.705), (0.015, 0.020, 0.030), "dark", rot=rx(20), seg=6, rings=4)
# eyes
for s in (1, -1):
    blob((s * 0.066, -0.125, 0.762), (0.012, 0.012, 0.012), "dark", seg=6, rings=4)
# folded wings: long flat blades hugging the sides, shoulders at the neck, tips crossing behind the tail
for s in (1, -1):
    blob((s * 0.105, 0.050, 0.385), (0.050, 0.115, 0.330), "fleck", rot=ry(s * -6) @ rx(-16), seg=10, rings=7, tipregion="tip", tipbelow=0.20)
# tail: a flat wedge continuing the back's line below the wing tips
blob((0, 0.085, 0.175), (0.075, 0.038, 0.200), "fleck", rot=rx(-10), seg=8, rings=6, tipregion="tip", tipbelow=0.03)
# legs and feet: feathered thighs, yellow toes
for s in (1, -1):
    blob((s * 0.055, -0.020, 0.170), (0.048, 0.055, 0.090), "white", seg=8, rings=5)
    blob((s * 0.055, -0.040, 0.060), (0.032, 0.058, 0.024), "yellow", seg=8, rings=4)
    blob((s * 0.055, -0.092, 0.045), (0.011, 0.020, 0.014), "dark", seg=6, rings=4)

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
