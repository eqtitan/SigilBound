# MOCKUP renders for the owner (#118 floor sheet: "Needs more: more detail, more props, procedural plants and wildlife").
# Not used by the game. For each floored biome: the arena now (scene_preview's generated layout and the floor as shipped),
# the proposal (the floor with FloorPaint's ground detail, frame props, plants scattered with a falloff round the lane, small
# creatures), and a close-up of the proposal near the heroes. Floors come from `dotnet run --project unity/Tests~ --
# floortex DIR` (the game's own FloorPaint), layouts from `-- scenes OUT.json`, new meshes from arena_life.py.
#   blender -b --factory-startup --python-expr "import runpy,sys; sys.argv=['x','LAYOUT','TEXDIR','OUT','black fens']; runpy.run_path('mockup.py', run_name='__main__')"
import bpy, math, os, sys, json, random, struct
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import scene_preview as SP
import review as R
import make_props as mp
import arena_life as AL

CHAPTER = {"stormcrown crag": 6, "burning ruins": 9, "saltreach harbor": 10, "black fens": 11, "ember groves": 13, "storm coast": 14}
W, H = 960, 540
CLOSE = dict(eye=[7.2, 2.3, -2.9], target=[3.2, 0.3, 0.9], fov=52)   # from outside the lane's right edge, looking in
_baked = {}


def baked(name, make):
    """A kit mesh built and baked by make_props' own bake, in scene_preview's mesh format."""
    if name in _baked: return _baked[name]
    bm = make()
    verts, subs = mp.bake(bm, sum(map(ord, name)) % 997, grassy=name in AL.PLANTS or name.startswith(("tuft", "reeds")))
    bm.free()
    pos = np.array([[v[0].x, v[0].y, v[0].z] for v in verts])
    uv = np.array([[v[2], (v[3] + 0.5) / 16.0] for v in verts])
    sl = [np.array(s, dtype=np.int64) for s in subs if len(s)]
    m = dict(pos=pos, nrm=None, uv=uv, subs=sl, tex=None); _baked[name] = m
    return m


def floor_overlay(biome, texdir, detail, lane_k):
    path = os.path.join(texdir, biome.replace(" ", "-") + ("-detail" if detail else "-now") + ".bin")
    b = open(path, "rb").read(); n, = struct.unpack_from("<i", b, 0); half, = struct.unpack_from("<f", b, 4)
    a = np.frombuffer(b, dtype=np.float32, offset=8).reshape(n, n, 4).copy()
    a[..., :3] = np.clip(a[..., :3] * lane_k, 0, 1)
    img = R.to_image("floor_" + biome, a)
    me = bpy.data.meshes.new("floor"); h = half
    me.from_pydata([(-h, -h, 0.012), (h, -h, 0.012), (h, h, 0.012), (-h, h, 0.012)], [], [(0, 1, 2, 3)])
    ul = me.uv_layers.new(name="UV")
    for i, uv in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))): ul.data[i].uv = uv
    m = SP.tex_mat("floorm", img)
    nt = m.node_tree; tex = next(nd for nd in nt.nodes if nd.type == "TEX_IMAGE"); bsdf = nt.nodes["Principled BSDF"]
    nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"]); m.blend_method = "BLEND"
    me.materials.append(m)
    ob = bpy.data.objects.new("floor", me); bpy.context.scene.collection.objects.link(ob)


def ell(x, z): return math.sqrt((x / 5.4) ** 2 + ((z - 0.6) / 5.0) ** 2)
def smooth(a, b, x): t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


def life(st, biome, near, glow):
    rng = random.Random(CHAPTER[biome] * 31 + 7)
    spec = AL.LIFE[biome]
    taken = [(it["x"], it["z"], it["r"]) for it in st["items"] if it["layer"] not in ("Scatter", "Tuft")]
    def free(x, z, r):
        return all((x - a) ** 2 + (z - b) ** 2 > (r + c + 0.4) ** 2 for a, b, c in taken)
    def mesh_of(name):
        if name in AL.PROPS: return baked(name, AL.PROPS[name])
        if name in AL.PLANTS: return baked(name, AL.PLANTS[name])
        return SP.MESHES.get(name)
    hs = np.array(st["heights"]).reshape(46, 46)
    def hgt(x, z):   # the generated relief (scene_preview's ground grid: 2 m cells from -45)
        gx, gz = min(44.999, max(0, (x + 45) / 2)), min(44.999, max(0, (z + 45) / 2)); ix, iz = int(gx), int(gz); fx, fz = gx - ix, gz - iz
        return (hs[iz, ix] * (1 - fx) + hs[iz, ix + 1] * fx) * (1 - fz) + (hs[iz + 1, ix] * (1 - fx) + hs[iz + 1, ix + 1] * fx) * fz
    def at(th_deg, e): th = math.radians(th_deg); return math.cos(th) * 5.4 * e, 0.6 + math.sin(th) * 5.0 * e
    # frame props in small vignettes at the back and the sides (angles round the lane ellipse, 90 = straight behind the
    # enemies); the camera side (about 220-320) stays open so nothing stands between the camera and the heroes
    pool = [n for n, c in spec["props"] for _ in range(c)]
    rng.shuffle(pool)
    anchors = [(150, 1.5), (100, 1.45), (35, 1.5), (195, 1.4), (-15, 1.42), (70, 1.75), (125, 1.8)]
    k = 0
    for ai, (th, e0) in enumerate(anchors):
        ax, az = at(th + rng.uniform(-6, 6), e0)
        for j in range(3 if ai < 5 else 2):
            if not pool: break
            name = pool.pop(); m = mesh_of(name)
            if m is None: continue
            for _ in range(30):
                x, z = ax + rng.uniform(-1.3, 1.3), az + rng.uniform(-0.9, 0.9)
                if ell(x, z) > 1.22 and free(x, z, 0.55): break
            taken.append((x, z, 0.55)); k += 1
            SP.mesh_object(f"lp{k}", m, [near, glow], (x, z, hgt(x, z)), rng.uniform(0.95, 1.25), rng.uniform(0, 360))
    # plants: a dense fringe of clumps hugging the floor's edge (it frames the lane and hides where the floor ends), then
    # thinning outward; none on the lane; smaller on the camera side
    names = [n for n, w in spec["plants"] for _ in range(w)]
    placed = 0
    def plant(x, z, s):
        nonlocal placed
        name = rng.choice(names); m = mesh_of(name)
        if m is None or not free(x, z, 0.05) or ell(x, z) < 1.0: return
        if z < -3.5: s *= 0.75
        s *= {"fungi": 0.55, "flowers": 0.9}.get(name, 1.0)
        SP.mesh_object(f"pl{placed}", m, [near, glow], (x, z, hgt(x, z)), s, rng.uniform(0, 360)); placed += 1
    for c in range(46):                       # fringe clusters
        th = rng.uniform(0, 360); cx, cz = at(th, rng.uniform(1.04, 1.4))
        for j in range(rng.randint(3, 6)): plant(cx + rng.gauss(0, 0.35), cz + rng.gauss(0, 0.3), rng.uniform(1.1, 1.7))
    for c in range(110):                      # the wider field, thinning out
        th = rng.uniform(0, 360); e = 1.35 + rng.random() ** 1.6 * 2.2; x, z = at(th, e)
        plant(x, z, rng.uniform(1.0, 1.6))
    # creatures: birds over the sides and back (never over the heroes or their bars), insects and motes over the fringe,
    # ground creatures at the floor's edge
    for name, count, col, emit, where in spec["critters"]:
        mat = SP.col_mat("c_" + name, col, emit=col if emit else None, k=emit * 1.6)
        bm = AL.CRITTERS[name](1); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        for v in me.vertices: v.co = (v.co.x, v.co.z, v.co.y)    # y-up kit space to Blender's z-up
        me.materials.append(mat)
        for i in range(count):
            for _ in range(60):
                if where == "sky":
                    x = rng.choice((-1, 1)) * rng.uniform(5.5, 12); z, y = rng.uniform(5, 14), rng.uniform(3.0, 5.0)
                elif where == "air":
                    x, z = at(rng.uniform(0, 360), rng.uniform(1.15, 2.4)); y = hgt(x, z) + rng.uniform(0.3, 1.6)
                else:
                    x, z = at(rng.uniform(-50, 230), rng.uniform(1.08, 1.45)); y = hgt(x, z)
                if where == "sky" or free(x, z, 0.05): break
            ob = bpy.data.objects.new(f"{name}{i}", me); bpy.context.scene.collection.objects.link(ob)
            sc = {"gull": 3.0, "butterfly": 2.6, "mote": 1.6}.get(name, 2.6)
            ob.location = (x, z, y); ob.scale = (sc,) * 3; ob.rotation_euler = (0, 0, rng.uniform(0, math.tau))
    return placed


def materials():
    near = bpy.data.materials.get("near"); glow = bpy.data.materials.get("glow")
    return near, glow


def run(layout, texdir, out, biome):
    ch = CHAPTER[biome]
    st = next(s for s in layout if s["chapter"] == ch and s["stage"] == 1 and not s["hard"])
    cams = {k["name"]: k for k in st["cams"]}
    land = next(k for n, k in cams.items() if n.startswith("angle@1.78"))
    tag = biome.replace(" ", "-")
    for variant in ("now", "new"):
        SP.build(st, "l")
        for ob in list(bpy.context.scene.objects):
            if ob.type == "CURVE": bpy.data.objects.remove(ob)   # the old rune circle: battles no longer draw it
        bpy.context.scene.view_settings.exposure = 0.6           # both columns alike, so dark biomes can be judged
        floor_overlay(biome, texdir, variant == "new", st["light"]["lane"])
        if variant == "new":
            near, glow = materials(); n = life(st, biome, near, glow); print(biome, "plants", n, flush=True)
        SP.camera(land, W, H); SP.render(os.path.join(out, f"{tag}-{variant}.png"))
        if variant == "new":
            bpy.data.objects.remove(bpy.context.scene.camera)
            # the right side, or the left if a layout piece stands where the camera would be
            side = 1 if all((it["x"] - CLOSE["eye"][0]) ** 2 + (it["z"] - CLOSE["eye"][2]) ** 2 > (it["r"] + 1.8) ** 2 for it in st["items"] if it["layer"] not in ("Scatter", "Tuft")) else -1
            hs = np.array(st["heights"]).reshape(46, 46); gy = max(hs[int((CLOSE["eye"][2] + 45) / 2), int((side * CLOSE["eye"][0] + 45) / 2)], 0)
            cam = dict(CLOSE, eye=[side * CLOSE["eye"][0], CLOSE["eye"][1] + gy, CLOSE["eye"][2]], target=[side * CLOSE["target"][0], CLOSE["target"][1], CLOSE["target"][2]])   # above the relief there
            SP.camera(cam, W, H); SP.render(os.path.join(out, f"{tag}-close.png"))
    print("done", biome, flush=True)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    layout = json.load(open(args[0])); texdir, out = args[1], args[2]; os.makedirs(out, exist_ok=True)
    SP.load_meshes()
    for b in args[3:]: run(layout, texdir, out, b)
