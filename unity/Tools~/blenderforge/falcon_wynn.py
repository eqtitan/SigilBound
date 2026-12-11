"""Wynn's white falcon, modelled (regen worker A, 2026-12-05), for accessory_attach's head_top socket.

Why: TRELLIS built the falcon from thin feather plates. Across rounds 3-5 it was charcoal on its far side, perforated,
then (mirrored, re-closed, cored) still showed slits at the neck and wings on the hero page. At 10 cm on his shoulder a
clean closed low-poly bird reads better than a damaged detailed one, so it is built here: body, head, hooked beak, two
folded wings, tail, two feet and eyes, each a closed solid that overlaps its neighbours. A white gyrfalcon with small grey
flecks (as in his portrait), yellow beak and feet, dark eyes and wing tips. 2026-12-11: the even bars and dark cap read as a
striped bottle from behind (real build 47600897553); now flecks, a white head, long pointed wings crossing over the tail.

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
N = 512
img = np.zeros((N, N, 3), np.float32)
rng = np.random.default_rng(7)
# breast and head: cream white with soft overlapping feather edges and a few drop-shaped streaks (2026-12-11 review: "an untextured toy")
Y, X = np.mgrid[0:N // 2, 0:N // 2].astype(np.float32); row = Y / 15.0; sh = (np.floor(row) % 2) * 11
fe = np.sqrt((((X + sh) % 22) / 11 - 1) ** 2 + ((row % 1)) ** 2 * 0.9); img[:N // 2, :N // 2] = np.array((0.93, 0.91, 0.87)) * (1 - 0.20 * np.clip((fe - 0.75) / 0.45, 0, 1))[..., None]
for _ in range(60):
    cx, cy = rng.uniform(6, N / 2 - 6), rng.uniform(N * 0.16, N / 2 - 10); m = np.clip(1.4 - ((X - cx) / 2.6) ** 2 - ((Y - cy) / 7.0) ** 2, 0, 1)[..., None] * 0.6
    img[:N // 2, :N // 2] = img[:N // 2, :N // 2] * (1 - m) + np.array((0.40, 0.37, 0.36)) * m
# lower left quadrant: wings, back and tail - white, shaded a little greyer toward the tips, with rows of small offset flecks
yy = np.linspace(0, 1, N // 2)[:, None, None]
img[N // 2:, :N // 2] = np.array((0.93, 0.94, 0.96)) * (1 - yy) + np.array((0.74, 0.75, 0.79)) * yy
Y, X = np.mgrid[0:N // 2, 0:N // 2]
for r in range(9):
    for c in range(8):
        cx, cy = 8 + c * 32 * N / 512 + (r % 2) * 16 * N / 512, 10 + r * 28 * N / 512
        d = ((X - cx) / (5.5 * N / 512)) ** 2 + ((Y - cy) / (8.0 * N / 512)) ** 2
        m = np.clip(1.6 - d, 0, 1)[..., None] * 0.75
        img[N // 2:, :N // 2] = img[N // 2:, :N // 2] * (1 - m) + np.array((0.42, 0.42, 0.47)) * m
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
def taper(faces, top, low, k, pull=0.0):
    """narrow a blob below `top` down to the factor k at `low` (a pointed wing or tail); pull moves the tip sideways"""
    for v in {v for f in faces for v in f.verts}:
        t = max(0.0, min(1.0, (top - v.co.z) / (top - low))); t = t * t * (3 - 2 * t)
        v.co.x = cx_[0] + (v.co.x - cx_[0]) * (1 - (1 - k) * t) + pull * t
cx_ = [0.0]
# one body: full chest, belly drawn in toward the legs, leaning back as a perched bird does
f = blob((0, 0.010, 0.450), (0.165, 0.165, 0.300), "white", rot=rx(-14), seg=14, rings=10); taper(f, 0.45, 0.15, 0.62)
f = blob((0, 0.052, 0.450), (0.150, 0.140, 0.290), "fleck", rot=rx(-16), seg=14, rings=10); taper(f, 0.45, 0.15, 0.55)
# neck runs into the head without a pinch (the pinch made a bottle of him from behind)
blob((0, -0.030, 0.680), (0.105, 0.112, 0.120), "white", rot=rx(-14), seg=12, rings=8)
blob((0, -0.060, 0.800), (0.112, 0.128, 0.104), "white", seg=14, rings=9)
blob((0, -0.028, 0.822), (0.106, 0.116, 0.094), "fleck", seg=14, rings=9)   # flecked crown and nape: the head reads from behind
# the falcon's moustache mark under each eye, and the eyes
for s in (1, -1):
    blob((s * 0.092, -0.118, 0.755), (0.016, 0.026, 0.044), "tip", rot=rx(15), seg=6, rings=5)
    blob((s * 0.099, -0.118, 0.812), (0.015, 0.022, 0.022), "dark", seg=8, rings=5)
# heavy hooked beak: yellow cere, dark tip curving down from its front (no bar under it)
blob((0, -0.186, 0.786), (0.036, 0.058, 0.036), "yellow", rot=rx(25), seg=8, rings=5)
blob((0, -0.236, 0.752), (0.020, 0.026, 0.036), "dark", rot=rx(40), seg=6, rings=4)
# folded wings: broad at the wrist, drawn out to long points that cross over the tail
for s in (1, -1):
    f = blob((s * 0.140, 0.075, 0.390), (0.060, 0.140, 0.370), "fleck", rot=ry(s * 4) @ rx(-20), seg=12, rings=10, tipregion="tip", tipbelow=0.13)
    cx_[0] = s * 0.140; taper(f, 0.42, 0.02, 0.45, pull=-s * 0.075); cx_[0] = 0.0
# tail: a flat wedge below the wing tips, narrower than the body
f = blob((0, 0.150, 0.110), (0.100, 0.045, 0.300), "fleck", rot=rx(-22), seg=10, rings=9, tipregion="tip", tipbelow=-0.11)   # a fanned tail with a dark end band, clear below the wings
# legs and feet: feathered thighs, yellow toes
for s in (1, -1):
    blob((s * 0.062, -0.020, 0.170), (0.054, 0.064, 0.100), "white", seg=8, rings=6)
    for t in (-1, 0, 1):
        blob((s * 0.062 + t * 0.022, -0.060 + abs(t) * 0.012, 0.055), (0.013, 0.046, 0.020), "yellow", rot=Matrix.Rotation(t * 0.35, 4, "Z"), seg=6, rings=4)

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
