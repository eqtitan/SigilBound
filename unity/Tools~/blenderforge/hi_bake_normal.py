"""Bake a tangent-space normal map from a high-detail source mesh onto a shipped HD hero (Cycles, selected to active).

Used for Aveline v3 (regen-a's TRELLIS-2 hi mesh carried into the game T-pose, aveline_bake_source_tpose.glb): real
surface detail instead of maps derived from painted albedo (those failed review, L294).
Blender misreads the shipped interleaved GLBs, so step 1 writes the game mesh as OBJ with glb_io (plain python):
    py hi_bake_normal.py export HERO.glb LOW.obj
step 2 bakes OBJECT-space normals in Blender (at the albedo's size; black = no hit):
    blender -b --python hi_bake_normal.py -- bake LOW.obj HI.glb OBJ.png W H [EXTRUSION_M] [MAX_RAY_M]
and step 3 turns them into the tangent-space map in the frame the hero shader builds from the UVs (L093: +X = +U,
+Y = +V as Unity/Blender count V, i.e. against glTF v), half size, JPEG q88 "sb-tex-v1":
    py hi_bake_normal.py tangent HERO.glb OBJ.png OUT.jpg [--max-u 0.667] [--min-dot 0.3] [--calm-skin 0.85 ALBEDO.jpg]
--calm-skin fades the map toward flat on face/neck skin (head/neck-weighted, skin-coloured texels): the hi mesh's hair
edge and eye patch cut a hard crease across Aveline's cheek, while hair, bodice and limbs keep their relief.
Blender's own tangent bake was not used: inside-out pieces of the game mesh turned whole islands olive (wrong frame).
Here a hit surface facing away from the game normal is flipped, one still more than ~73 deg off stays flat, texels
the source does not reach (gown, wings, hoop: built in code) stay flat (128,128,255), and the right part of the atlas
(u > max-u: the parts) is left flat.
"""
import sys


def export(glb, obj):
    import glb_io as G
    h = G.Hero(glb)
    with open(obj, "w") as f:
        for v in h.V: f.write("v %.6f %.6f %.6f\n" % tuple(v))
        for uv in h.UV: f.write("vt %.6f %.6f\n" % (uv[0], 1.0 - uv[1]))
        for n in h.N: f.write("vn %.5f %.5f %.5f\n" % tuple(n))
        for t in h.F + 1: f.write("f %d/%d/%d %d/%d/%d %d/%d/%d\n" % (t[0], t[0], t[0], t[1], t[1], t[1], t[2], t[2], t[2]))
    print(f"{len(h.V)} vertices, {len(h.F)} triangles -> {obj}")


def bake(low, hi, out, w, h, extrusion=0.02, max_ray=0.04):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.obj_import(filepath=low)
    lo = bpy.context.selected_objects[0]; lo.name = "LOW"
    bpy.ops.import_scene.gltf(filepath=hi)
    his = [o for o in bpy.context.scene.objects if o.type == "MESH" and o is not lo]
    for o in [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]:
        for m in his:
            for md in list(m.modifiers):
                if md.type == "ARMATURE": m.modifiers.remove(md)
        o.hide_render = True
    def box(o):
        import mathutils
        pts = [o.matrix_world @ mathutils.Vector(c) for c in o.bound_box]
        return [round(min(p[i] for p in pts), 3) for i in range(3)], [round(max(p[i] for p in pts), 3) for i in range(3)]
    print("low box", box(lo)); [print("hi box", m.name, box(m), len(m.data.polygons)) for m in his]
    img = bpy.data.images.new("bake", width=w, height=h, alpha=False, float_buffer=False)
    img.generated_color = (0.0, 0.0, 0.0, 1.0)  # black = no hit
    mat = bpy.data.materials.new("bake"); mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage"); node.image = img; node.select = True
    mat.node_tree.nodes.active = node
    lo.data.materials.clear(); lo.data.materials.append(mat)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 4; sc.cycles.device = "CPU"
    bk = sc.render.bake; bk.use_selected_to_active = True; bk.cage_extrusion = extrusion; bk.max_ray_distance = max_ray
    bk.normal_space = "OBJECT"; bk.margin = 0
    bpy.ops.object.select_all(action="DESELECT")
    for m in his: m.select_set(True)
    lo.select_set(True); bpy.context.view_layer.objects.active = lo
    bpy.ops.object.bake(type="NORMAL")
    img.filepath_raw = out; img.file_format = "PNG"; img.save()
    print("baked", out, w, h)


HAIR = 0.0  # share of the calming also applied to head texels that are not skin coloured (hair over the face)


def skin_mask(h, albedo, W, H, bones=("Head", "neck_01"), max_u=0.667):
    """Face/neck skin texels: triangles whose corners are mostly weighted to the head/neck, where the albedo is skin
    coloured (not hair). The hi mesh's hair edges and eye patch cut hard creases across the face there."""
    import numpy as np
    from PIL import Image, ImageDraw, ImageFilter
    names = list(h.jnames)
    ids = [names.index(b) for b in bones if b in names]
    dom = h.J[np.arange(len(h.J)), np.argmax(h.W, 1)]
    hv = np.isin(dom, ids)
    m = Image.new("L", (W * 2, H * 2), 0); d = ImageDraw.Draw(m)
    for t in h.F:
        if hv[t].sum() < 2: continue
        uv = h.UV[t] % 1.0
        if uv[:, 0].mean() > max_u: continue
        d.polygon([(float(u * W * 2), float(v * H * 2)) for u, v in uv], fill=255)
    m = m.filter(ImageFilter.MaxFilter(3)).resize((W, H), Image.BILINEAR)
    hsv = np.asarray(Image.open(albedo).convert("RGB").resize((W, H), Image.BILINEAR).convert("HSV")).astype(np.float64) / 255
    skin = ((hsv[..., 0] < 0.085) | (hsv[..., 0] > 0.96)) & (hsv[..., 1] > 0.12) & (hsv[..., 1] < 0.75) & (hsv[..., 2] > 0.25)
    k = (np.asarray(m) / 255.0) * np.where(skin, 1.0, HAIR)
    k = np.asarray(Image.fromarray((k * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))) / 255.0
    return k


def tangent(glb, objpng, out, max_u=0.667, min_dot=0.3, pad=4, calm=None, albedo=None):
    import numpy as np
    from PIL import Image
    import glb_io as G
    h = G.Hero(glb); V, F, UV, N = h.V, h.F, h.UV, h.N
    O = np.asarray(Image.open(objpng).convert("RGB")).astype(np.float64)
    H, W = O.shape[:2]
    hit = O.sum(2) > 0
    ob = O / 127.5 - 1
    hg = ob  # object space of the imported OBJ = the OBJ's own (glTF) axes: the import turn sits on the object transform
    acc = np.zeros((H, W, 3)); ok = np.zeros((H, W), bool); cov = np.zeros((H, W), bool)
    for t in F:
        uv = UV[t] % 1.0
        if uv[:, 0].mean() > max_u: continue
        px = uv * (W, H)
        x0, y0 = np.floor(px.min(0)).astype(int); x1, y1 = np.ceil(px.max(0)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
        if x1 < x0 or y1 < y0: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        a, b, c = px
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12: continue
        w0 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / den
        w1 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den
        w2 = 1 - w0 - w1
        inside = (w0 >= -1e-4) & (w1 >= -1e-4) & (w2 >= -1e-4)
        if not inside.any(): continue
        P = V[t]; e1, e2 = P[1] - P[0], P[2] - P[0]
        du1, dv1 = uv[1] - uv[0]; du2, dv2 = uv[2] - uv[0]
        d = du1 * dv2 - du2 * dv1
        if abs(d) < 1e-12: continue
        T = (e1 * dv2 - e2 * dv1) / d
        B = -(e2 * du1 - e1 * du2) / d          # dP/dV with V = 1 - glTF v
        iy, ix = (ys[inside] - 0.5).astype(int), (xs[inside] - 0.5).astype(int)
        n = w0[inside, None] * N[t[0]] + w1[inside, None] * N[t[1]] + w2[inside, None] * N[t[2]]
        n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        Tn = T - n * (n @ T)[:, None]; Tn /= np.linalg.norm(Tn, axis=1, keepdims=True) + 1e-12
        Bn = np.cross(n, Tn); Bn *= np.sign((Bn @ B))[:, None]
        cov[iy, ix] = True
        hv = hg[iy, ix]; good = hit[iy, ix]
        dn = np.einsum("ij,ij->i", hv, n)
        hv = np.where((dn < 0)[:, None], -hv, hv); dn = np.abs(dn)
        good &= dn >= min_dot
        ts = np.stack([np.einsum("ij,ij->i", hv, Tn), np.einsum("ij,ij->i", hv, Bn), dn], -1)
        ts[~good] = (0, 0, 1)
        acc[iy, ix] = ts; ok[iy, ix] |= good
    acc[~cov] = (0, 0, 1)
    # half size: average, renormalise
    h2 = acc.reshape(H // 2, 2, W // 2, 2, 3).mean((1, 3)); c2 = cov.reshape(H // 2, 2, W // 2, 2).any((1, 3))
    h2 /= np.linalg.norm(h2, axis=2, keepdims=True) + 1e-12
    # pad covered texels outward so mips and bilinear taps at island edges see the island's own normals
    m = c2.copy()
    for _ in range(pad):
        s_ = np.zeros_like(h2); n_ = np.zeros(m.shape)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                s_ += np.roll(np.roll(h2 * m[..., None], dy, 0), dx, 1); n_ += np.roll(np.roll(m, dy, 0), dx, 1)
        grow = (~m) & (n_ > 0)
        h2[grow] = s_[grow] / n_[grow][:, None]; m |= grow
    h2 /= np.linalg.norm(h2, axis=2, keepdims=True) + 1e-12
    if calm:
        k = skin_mask(h, albedo, W // 2, H // 2, max_u=max_u)[..., None] * calm
        h2 = h2 * (1 - k) + np.array([0, 0, 1.0]) * k
        h2 /= np.linalg.norm(h2, axis=2, keepdims=True) + 1e-12
        print(f"face skin calmed x{calm} on {(k[..., 0] > 0.5).mean():.1%} of the map")
    img = Image.fromarray(np.clip((h2 + 1) * 127.5, 0, 255).round().astype(np.uint8))
    img.save(out, "JPEG", quality=88, comment=b"sb-tex-v1")
    tilt = np.degrees(np.arccos(np.clip(h2[c2][:, 2], -1, 1)))
    print(f"{ok.sum()} texels from the source ({ok.sum() / max(cov.sum(), 1):.0%} of covered), mean tilt {tilt.mean():.1f} deg -> {out}")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if a[0] == "export": export(a[1], a[2])
    elif a[0] == "tangent":
        kw = {"max_u": 0.667, "min_dot": 0.3}
        for i, k in enumerate(a):
            if k == "--max-u": kw["max_u"] = float(a[i + 1])
            if k == "--min-dot": kw["min_dot"] = float(a[i + 1])
            if k == "--calm-skin": kw["calm"] = float(a[i + 1]); kw["albedo"] = a[i + 2]
            if k == "--calm-hair": globals()["HAIR"] = float(a[i + 1])
        tangent(a[1], a[2], a[3], **kw)
    else: bake(a[1], a[2], a[3], int(a[4]), int(a[5]), *(float(x) for x in a[6:8]))
