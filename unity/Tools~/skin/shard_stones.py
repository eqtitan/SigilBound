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
    "worn": dict(seed=11, scale=(0.84, 0.70, 0.78), roll=-10, chips=10, chip=0.80, pale=(0.42, 0.24, 0.135), mid=(0.19, 0.105, 0.058), dark=(0.028, 0.02, 0.017),
                 glow=((0.50, 0.03, 0.003), (1.0, 0.16, 0.02)), patch=-0.16, vein=0.008, fade=0.50, halo=(1.0, 0.2, 0.04), core=(1.0, 0.72, 0.5), rest=0.55, full=2.4),
    "mystic": dict(seed=23, scale=(0.70, 0.68, 1.00), roll=-20, chips=6, chip=0.86, pale=(0.27, 0.33, 0.43), mid=(0.10, 0.13, 0.19), dark=(0.012, 0.016, 0.03),
                   glow=((0.008, 0.07, 0.95), (0.06, 0.50, 1.0)), patch=0.10, vein=0.026, fade=0.36, halo=(0.08, 0.35, 1.0), core=(0.82, 0.95, 1.0), rest=1.7, full=4.4),
    "radiant": dict(seed=41, scale=(0.80, 0.74, 1.00), roll=-24, chips=7, chip=0.84, pale=(0.25, 0.19, 0.13), mid=(0.10, 0.07, 0.045), dark=(0.014, 0.01, 0.008),
                    glow=((1.0, 0.20, 0.004), (1.0, 0.66, 0.05)), patch=0.27, vein=0.040, fade=0.34, halo=(1.0, 0.50, 0.06), core=(1.0, 0.93, 0.62), rest=1.7, full=3.6),
}


# ------------------------------------------------------------------ the stone
def build(bpy, st):
    """A lump: an ellipsoid pushed about by broad noise, then flattened by worn chips, dense enough for the skin to be real."""
    from mathutils import Vector, noise
    rng = np.random.default_rng(st["seed"])
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=8, radius=1.0)
    ob = bpy.context.object; me = ob.data
    n = len(me.vertices); co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    d = co / np.linalg.norm(co, axis=1, keepdims=True); off = Vector(rng.uniform(-50, 50, 3))
    broad = np.array([noise.noise(Vector(v) * 1.1 + off) + 0.45 * noise.noise(Vector(v) * 2.4 - off) for v in d])
    r = 1 + 0.15 * broad
    # Chips: planes cut the lump; a smooth minimum rounds their edges, as a lake does.
    for i in range(st["chips"]):
        ax = rng.normal(size=3); ax[1] = -abs(ax[1]) if i % 3 else ax[1]; ax /= np.linalg.norm(ax)
        h = st["chip"] * rng.uniform(0.92, 1.1); c = d @ ax
        cut = np.where(c > 0.05, h / np.maximum(c, 0.05), 9.0); k = 0.035
        w = np.clip(0.5 + 0.5 * (cut - r) / k, 0, 1); r = cut * (1 - w) + r * w - k * w * (1 - w)
    fine = np.array([noise.noise(Vector(v) * 6.5 + off) + 0.6 * noise.noise(Vector(v) * 15 + off) for v in d])
    r += 0.013 * fine
    me.vertices.foreach_set("co", (d * r[:, None] * np.array(st["scale"])).ravel()); me.update()
    for p in me.polygons: p.use_smooth = True
    ob.rotation_euler = (math.radians(8), math.radians(-st["roll"]), math.radians(12))
    return ob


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


def render(name, size, samples, tmp):
    """Linear light and glow layers of one stone, saved as NAME.npz: lit RGBA, glow RGB."""
    import bpy
    st = STONES[name]; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    ob = build(bpy, st); mat, gain = material(bpy, st); ob.data.materials.append(mat)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 2.5; cam.location = (0, -6, 0); cam.rotation_euler = (math.pi / 2, 0, 0)
    lights = []
    from mathutils import Vector
    for loc, e, sz, col in (((-3.2, -3.6, 4.2), 420, 1.3, (1.0, 0.94, 0.86)), ((3.6, -2.0, 0.4), 50, 3.0, (0.72, 0.78, 1.0)), ((2.6, 3.0, 2.6), 300, 1.6, (0.62, 0.5, 1.0)), ((-3.4, 2.4, -1.6), 70, 1.6, (0.55, 0.42, 1.0))):
        l = bpy.data.lights.new("l", "AREA"); l.energy = e; l.size = sz; l.color = col; o = bpy.data.objects.new("l", l); sc.collection.objects.link(o)
        o.location = loc; o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler(); lights.append(o)
    sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; bg = sc.world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.5, 0.48, 0.62, 1)
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4
    sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = size
    sc.render.image_settings.file_format = "OPEN_EXR"; sc.render.image_settings.color_mode = "RGBA"; sc.render.image_settings.color_depth = "32"
    def shot(tag):
        p = os.path.join(tmp, f"{name}_{tag}.exr"); sc.render.filepath = p; bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p); a = np.array(im.pixels[:], np.float32).reshape(size, size, 4)[::-1]; return a
    bg.inputs[1].default_value = 0.16; gain.default_value = 0; lit = shot("lit")
    for l in lights: l.hide_render = True
    bg.inputs[1].default_value = 0; gain.default_value = 1.0; glow = shot("glow")
    np.savez(os.path.join(tmp, name + ".npz"), lit=lit, glow=glow[..., :3])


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
    a = ap.parse_args(); os.makedirs(a.tmp, exist_ok=True); os.makedirs(a.out, exist_ok=True)
    for n in a.names or list(STONES):
        if not a.mix: render(n, a.size, a.samples, a.tmp)
        compose(n, a.tmp, a.out); print("SHARD", n)
