"""Gloam Barrowgate's separate parts (skeleton library 7.3, art pipeline 1b): turns i3d_rig's body into the shipped
one-mesh, one-atlas hero.

    bpyenv/bin/python gloam_parts.py -- RIG_HD.glb WISP.glb OUT_DIR

RIG_HD.glb is i3d_rig's output for "gloam" (UBC skeleton in T-pose, its _albedo.jpg beside it). WISP.glb is the raw
TRELLIS model of the companion. Writes OUT_DIR/SB_Hero_gloam_HD.glb (placeholder material) and OUT_DIR/bake.npz, the
triangles gloam_decals.py paints the atlas from (2048 x 1024: the body's albedo on the left half, the tabard's front
panel, Wisp, the R.I.P. heel and the key-ring swatches in the right half).

What it does:
- Tabard front panel: the faces of the purple centre panel (between the gold trims, belt to hem) that are the first
  surface seen from the front get their own planar UVs in the atlas (x and z of the front view, so the embroidery is
  laid flat and upright); gloam_decals.py re-bakes the model's own velvet there at 2.8x and embroiders monogram A and
  the two dedication lines on it from the vector art. The panel's free lower sheet gets cape-kind spring chains later
  (physics_rig.py, overrides.json "boxes").
- R.I.P. heel: the back of the left boot's sole, planar from below (toe up, +X to the right), so it reads when the sole
  faces the camera (Death01, the menu turntable from below).
- Key ring and bell: the fused keys were trimmed by i3d_rig (landmarks "trim"); a ring, three keys and a small bell are
  built here as their own small mesh hanging off the cross strap, bound to spine_03 (physics_rig.py hangs it on a
  chain-kind spring chain).
- Wisp: the companion's TRELLIS mesh, turned to face the front, 0.36 m tall, hovering by Gloam's left boot, bound to a
  new bone "wisp" under "root" (not the pelvis, so the clips never move it: Client/Companion.cs bobs it and lets it
  follow the hips) and its four wing lobes to "wisp_wing_l" / "wisp_wing_r" (RigProfiles: flutter + soft-wing chains).
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

AW, AH = 2048, 1024
# The approved front view (source/gloam_blank_front_a_1.png, 1024 px) -> mesh front plane: TRELLIS rebuilt the figure at
# the image's scale; i3d_prep stood it 1.85 m tall from its top (the hood, y 43) to its soles (y 980), centred on the
# silhouette (x 116..910). The hunch only moved the head, so the tabard keeps this mapping.
IMG_S, IMG_CX, IMG_FOOT = (980 - 43) / 1.85, (116 + 910) / 2, 980
PANEL_IMG = (414, 612, 480, 868)              # native px box of the centre panel incl. trims and a bake margin (aspect = PANEL_RECT)
PANEL_RECT = (1024, 0, 522, 1024)             # atlas px (x, y, w, h)
WISP_RECT = (1546, 0, 502, 502)
HEEL_RECT = (1560, 520, 256, 160)            # height follows the heel's aspect
SWATCH = {"silver": (1840, 520, 60, 60), "bronze": (1910, 520, 60, 60), "iron": (1980, 520, 60, 60)}


def img_xy(x, z): return IMG_CX + x * IMG_S, IMG_FOOT - z * IMG_S


def atlas_uv(px, py): return (px / AW, 1 - py / AH)


def import_glb(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def first_hit_faces(body, faces, d=Vector((0, 1, 0)), tol=0.012):
    """faces that are the first surface a ray along d meets (from outside), within tol."""
    bm = bmesh.new(); bm.from_mesh(body.data); bvh = BVHTree.FromBMesh(bm); bm.free()
    keep = []
    for p in faces:
        c = body.matrix_world @ p.center
        h = bvh.ray_cast(c - d * 3.0, d)
        if h[0] is not None and (h[0] - c).length < tol: keep.append(p)
    return keep


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    rig, wisp_path, out = a[0], a[1], a[2]
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    new = import_glb(rig)
    arm = next(o for o in new if o.type == "ARMATURE")
    body = next(o for o in new if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers))
    for o in new:
        if o.type == "MESH" and o != body: bpy.data.objects.remove(o, do_unlink=True)
    # loose crumbs i3d_rig's tearing left (a 28-face strip on the left upper arm rode the clavicle and floated off it
    # whenever the arm came down): drop islands under 60 faces
    bm = bmesh.new(); bm.from_mesh(body.data); bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table()
    key = {}; par = list(range(len(bm.verts)))          # vertices are split at UV seams: join them by position
    def root(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for v in bm.verts:
        k = tuple(round(c, 4) for c in v.co)
        if k in key: par[root(v.index)] = root(key[k])
        else: key[k] = v.index
    for f in bm.faces:
        r0 = root(f.verts[0].index)
        for v in f.verts[1:]: par[root(v.index)] = r0
    groups = {}
    for f in bm.faces: groups.setdefault(root(f.verts[0].index), []).append(f)
    kill = [f for g in groups.values() if len(g) < 60 for f in g]
    bmesh.ops.delete(bm, geom=kill, context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(body.data); bm.free(); print(f"[gloam] dropped {len(kill)} faces of loose crumbs")
    me = body.data; uvl = me.uv_layers.active
    old_uv = {l: tuple(uvl.data[l].uv) for p in me.polygons for l in p.loop_indices}
    # body albedo -> left half
    for l in uvl.data: l.uv = (l.uv[0] * 0.5, l.uv[1])
    mw = body.matrix_world
    bake = {"panel_new": [], "panel_old": [], "heel_new": [], "heel_old": []}

    # ---- tabard front panel ----
    x0, x1, y0, y1 = PANEL_IMG; rx, ry, rw, rh = PANEL_RECT
    cand = []
    for p in me.polygons:
        c = mw @ p.center; n = (mw.to_3x3() @ p.normal).normalized()
        px, py = img_xy(c.x, c.z)
        if x0 + 4 < px < x1 - 4 and y0 + 4 < py < y1 - 4 and n.y < -0.25: cand.append(p)
    panel = first_hit_faces(body, cand)
    for p in panel:
        tri_new, tri_old = [], []
        for l, vi in zip(p.loop_indices, p.vertices):
            v = mw @ me.vertices[vi].co; px, py = img_xy(v.x, v.z)
            ax = rx + (px - x0) / (x1 - x0) * rw; ay = ry + (py - y0) / (y1 - y0) * rh
            uvl.data[l].uv = atlas_uv(ax, ay); tri_new.append((ax, ay)); tri_old.append(old_uv[l])
        for k in range(1, len(tri_new) - 1):
            bake["panel_new"].append([tri_new[0], tri_new[k], tri_new[k + 1]]); bake["panel_old"].append([tri_old[0], tri_old[k], tri_old[k + 1]])
    print(f"[gloam] tabard panel: {len(panel)} of {len(cand)} front faces in the box")

    # ---- R.I.P. on the left heel (sole seen from below) ----
    soles = [p for p in me.polygons if (mw.to_3x3() @ p.normal).normalized().z < -0.75 and (mw @ p.center).x > 0.08]
    zmin = min((mw @ p.center).z for p in soles)
    soles = [p for p in soles if (mw @ p.center).z < zmin + 0.035]
    ys = [(mw @ p.center).y for p in soles]; xs = [(mw @ p.center).x for p in soles]
    ylo, yhi = min(ys), max(ys); heel_y0 = ylo                           # the whole sole (its triangles are large), text on the heel
    heel = soles
    hv = [(mw @ me.vertices[vi].co) for p in heel for vi in p.vertices]
    hx0, hx1 = min(v.x for v in hv), max(v.x for v in hv); yhi = max(v.y for v in hv); heel_y0 = min(v.y for v in hv)
    hx, hy, hw, hh = HEEL_RECT; hh = int(round(hw * (yhi - heel_y0) / (hx1 - hx0)))   # same scale both ways
    bake["heel_rect"] = [hx, hy, hw, hh]
    back = [v.x for v in hv if v.y > heel_y0 + 0.7 * (yhi - heel_y0)]       # the heel's own middle (the toe flares out)
    bake["heel_text"] = [((min(back) + max(back)) / 2 - hx0) / (hx1 - hx0), (max(back) - min(back)) / (hx1 - hx0)]
    for p in heel:
        tri_new, tri_old = [], []
        for l, vi in zip(p.loop_indices, p.vertices):
            v = mw @ me.vertices[vi].co
            ax = hx + (v.x - hx0) / (hx1 - hx0) * hw; ay = hy + (v.y - heel_y0) / (yhi - heel_y0) * hh
            ax = min(max(ax, hx + 1), hx + hw - 1); ay = min(max(ay, hy + 1), hy + hh - 1)
            uvl.data[l].uv = atlas_uv(ax, ay); tri_new.append((ax, ay)); tri_old.append(old_uv[l])
        for k in range(1, len(tri_new) - 1):
            bake["heel_new"].append([tri_new[0], tri_new[k], tri_new[k + 1]]); bake["heel_old"].append([tri_old[0], tri_old[k], tri_old[k + 1]])
    print(f"[gloam] heel: {len(heel)} sole faces, x {hx0:.3f}..{hx1:.3f}, y {heel_y0:.3f}..{yhi:.3f}")

    # ---- bones: wisp under root, its wing lobes under it ----
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
    WISP_AT = Vector((0.50, -0.42, 0.10))     # bottom centre, by the left boot, a hand in front of it
    WISP_H = 0.36
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones; inv = arm.matrix_world.inverted()
    def nb(name, parent, h, t):
        b = eb.new(name); b.head, b.tail = inv @ h, inv @ t; b.parent = eb[parent]; b.use_deform = True; return b
    wc = WISP_AT + Vector((0, 0, WISP_H * 0.45))
    nb("wisp", "root", wc, wc + Vector((0, 0, 0.12)))
    nb("wisp_wing_l", "wisp", WISP_AT + Vector((0.05, 0.07, WISP_H * 0.62)), WISP_AT + Vector((0.12, 0.13, WISP_H * 1.0)))
    nb("wisp_wing_r", "wisp", WISP_AT + Vector((-0.05, 0.07, WISP_H * 0.62)), WISP_AT + Vector((-0.12, 0.13, WISP_H * 1.0)))
    bpy.ops.object.mode_set(mode="OBJECT")

    parts = []
    # ---- Wisp ----
    wn = import_glb(wisp_path)
    ms = [o for o in wn if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    w = bpy.context.view_layer.objects.active; w.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for e in wn:
        if e != w and e.name in bpy.data.objects: bpy.data.objects.remove(e, do_unlink=True)
    img = None
    for mat in w.data.materials:
        if mat and mat.use_nodes:
            for n_ in mat.node_tree.nodes:
                if n_.type == "TEX_IMAGE" and n_.image and any(l.to_socket.name == "Base Color" for l in n_.outputs[0].links): img = n_.image
    if img is not None:
        img.filepath_raw = os.path.join(out, "wisp_tex.png"); img.file_format = "PNG"; img.save()
    bm = bmesh.new(); bm.from_mesh(w.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bm.verts.ensure_lookup_table(); seen = set(); isl = []
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; seen.add(v.index); cur = []
        while st:
            u = st.pop(); cur.append(u)
            for e in u.link_edges:
                o2 = e.other_vert(u)
                if o2.index not in seen: seen.add(o2.index); st.append(o2)
        isl.append(cur)
    isl.sort(key=len, reverse=True)
    bmesh.ops.delete(bm, geom=[v for c in isl[1:] if len(c) < 0.02 * len(isl[0]) for v in c], context="VERTS")
    bm.to_mesh(w.data); bm.free()
    tris = sum(len(p.vertices) - 2 for p in w.data.polygons)
    if tris > 2600:
        d_ = w.modifiers.new("dec", "DECIMATE"); d_.ratio = 2600 / tris; bpy.ops.object.modifier_apply(modifier=d_.name)
    # this TRELLIS model came out already facing -Y once imported (unlike the body, which faced +X): no turn
    P = [v.co for v in w.data.vertices]
    lo = Vector([min(p[i] for p in P) for i in range(3)]); hi = Vector([max(p[i] for p in P) for i in range(3)])
    k = WISP_H / (hi.z - lo.z); c = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for v in w.data.vertices: v.co = WISP_AT + (v.co - c) * k
    wx, wy, ww, wh = WISP_RECT
    wl = w.data.uv_layers.active
    for l in wl.data:
        u, v = min(max(l.uv[0], 0.002), 0.998), min(max(l.uv[1], 0.002), 0.998)
        l.uv = atlas_uv(wx + u * ww, wy + (1 - v) * wh)
    wl.name = uvl.name
    # wing lobes: the dark-blue lobes behind and above the body; the rest of Wisp rides "wisp"
    wg = {"wisp": [], "wisp_wing_l": [], "wisp_wing_r": []}
    for v in w.data.vertices:
        q = v.co - WISP_AT
        wing = q.y > 0.03 and q.z > WISP_H * 0.42 and abs(q.x) > 0.03
        f = min(max((q.y - 0.03) / 0.05, 0), 1) * min(max((q.z - WISP_H * 0.42) / 0.05, 0), 1) if wing else 0
        side = "wisp_wing_l" if q.x > 0 else "wisp_wing_r"
        if f > 0: wg[side].append((v.index, f))
        if f < 1: wg["wisp"].append((v.index, 1 - f))
    parts.append((w, wg))
    print(f"[gloam] wisp: {len(w.data.polygons)} faces, scale {k:.3f}, wing verts L {len(wg['wisp_wing_l'])} R {len(wg['wisp_wing_r'])}")

    # ---- key ring, three keys and a bell on the cross strap ----
    bm0 = bmesh.new(); bm0.from_mesh(me); bvh = BVHTree.FromBMesh(bm0); bm0.free()
    # the chest front where the fused keys were (they were trimmed, so sample just around the hole)
    ys_ = [h[0].y for h in (bvh.ray_cast(Vector((x_, -3.0, z_)), Vector((0, 1, 0))) for x_ in (0.03, 0.29) for z_ in (1.0, 1.15, 1.27)) if h[0] is not None and h[0].y < 0]
    ring_c = Vector((0.15, (min(ys_) if ys_ else -0.22) - 0.02, 1.27))
    kb = bmesh.new()
    def add_mesh(fn, swatch, **kw):
        t = bmesh.new(); fn(t, **kw)
        sx, sy, sw, sh = SWATCH[swatch]
        uv = t.loops.layers.uv.new("UVMap")
        for f in t.faces:
            for l in f.loops: l[uv].uv = atlas_uv(sx + sw * 0.5, sy + sh * 0.5)
        return t
    pieces = []
    # ring: a torus from 16 small cylinders around the circle (radius 3 cm) in the x-z plane
    ring = []
    for i in range(16):
        a0 = 2 * math.pi * i / 16; a1 = 2 * math.pi * (i + 1) / 16
        p0 = Vector((math.cos(a0) * 0.03, 0, math.sin(a0) * 0.03)); p1 = Vector((math.cos(a1) * 0.03, 0, math.sin(a1) * 0.03))
        ring.append((p0, p1))
    def tube(b, a_, b_, r):
        d = b_ - a_; L = d.length
        res = bmesh.ops.create_cone(b, cap_ends=True, segments=8, radius1=r, radius2=r, depth=L)
        R = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        bmesh.ops.transform(b, matrix=Matrix.Translation((a_ + b_) / 2) @ R, verts=res["verts"])
    def build_ring(b):
        for p0, p1 in ring: tube(b, p0, p1, 0.004)
    def build_key(b, ang, length):
        d = Vector((math.sin(ang), 0, -math.cos(ang)))
        top = Vector((math.sin(ang) * 0.03, 0, -math.cos(ang) * 0.03))
        tube(b, top, top + d * length, 0.0045)                                    # shaft
        res = bmesh.ops.create_cone(b, cap_ends=True, segments=10, radius1=0.013, radius2=0.013, depth=0.005)   # bow
        bmesh.ops.transform(b, matrix=Matrix.Translation(top + d * 0.012) @ Matrix.Rotation(math.pi / 2, 4, "X"), verts=res["verts"])
        res = bmesh.ops.create_cube(b, size=1.0)                                  # bit
        bmesh.ops.transform(b, matrix=Matrix.Translation(top + d * (length - 0.008) + Vector((math.cos(ang), 0, math.sin(ang))) * 0.009)
                            @ Matrix.Rotation(-ang, 4, "Y") @ Matrix.Diagonal((0.014, 0.004, 0.012, 1)), verts=res["verts"])
    def build_bell(b):
        prof = [(0.0, 0.0), (0.006, 0.0), (0.012, -0.008), (0.016, -0.026), (0.022, -0.036), (0.0, -0.036)]
        verts = []
        segs = 14
        for i in range(segs):
            a_ = 2 * math.pi * i / segs
            verts.append([b.verts.new((math.cos(a_) * r, math.sin(a_) * r, z)) for r, z in prof])
        for i in range(segs):
            A, B = verts[i], verts[(i + 1) % segs]
            for j in range(len(prof) - 1):
                try: b.faces.new((A[j], B[j], B[j + 1], A[j + 1]))
                except ValueError: pass
        bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-5)
        bmesh.ops.translate(b, vec=Vector((0, 0, -0.03)), verts=b.verts)
    for fn, sw in ((build_ring, "silver"), (lambda b: build_key(b, -0.35, 0.085), "silver"), (lambda b: build_key(b, 0.05, 0.10), "iron"),
                   (lambda b: build_key(b, 0.45, 0.075), "silver"), (build_bell, "bronze")):
        pieces.append(add_mesh(fn, sw))
    km = bpy.data.meshes.new("keyring"); kb = bmesh.new()
    for t_ in pieces:
        tmp = bpy.data.meshes.new("t"); t_.to_mesh(tmp); kb.from_mesh(tmp); bpy.data.meshes.remove(tmp)
    kb.to_mesh(km); kb.free()
    ko = bpy.data.objects.new("keyring", km); bpy.context.scene.collection.objects.link(ko)
    ko.data.transform(Matrix.Rotation(math.radians(12), 4, "Z"))
    for v in ko.data.vertices: v.co = v.co + ring_c
    ko.data.uv_layers.active.name = uvl.name
    parts.append((ko, {"spine_03": [(v.index, 1.0) for v in ko.data.vertices]}))
    print(f"[gloam] key ring: {len(km.polygons)} faces at {tuple(round(x, 3) for x in ring_c)}")

    for o, groups in parts:
        o.vertex_groups.clear()
        for n_, lst in groups.items():
            vg = o.vertex_groups.new(name=n_)
            for i, wt in lst: vg.add([i], wt, "REPLACE")
        o.data.materials.clear()
        for m_ in list(o.modifiers): o.modifiers.remove(m_)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True); body.select_set(True); bpy.context.view_layer.objects.active = body
        bpy.ops.object.join()

    bake["panel_rect"] = list(PANEL_RECT); bake["panel_img"] = list(PANEL_IMG); bake["wisp_rect"] = list(WISP_RECT)
    bake["swatch"] = [list(SWATCH[k_]) for k_ in ("silver", "bronze", "iron")]
    # TRELLIS leaves a few UVs a hair outside 0..1; clamp them so compress-hd can quantize the texture coordinates
    for l in body.data.uv_layers.active.data: l.uv = (min(max(l.uv[0], 0.0005), 0.9995), min(max(l.uv[1], 0.0005), 0.9995))
    np.savez_compressed(os.path.join(out, "bake.npz"), **{k_: np.array(v_, np.float32) for k_, v_ in bake.items()})
    mat = bpy.data.materials.new("M_Hero_HD"); body.data.materials.clear(); body.data.materials.append(mat)
    for o in bpy.context.scene.objects: o.select_set(False)
    arm.select_set(True); body.select_set(True)
    path = os.path.join(out, "SB_Hero_gloam_HD.glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_skins=True, export_animations=False,
                              export_apply=False, export_yup=True, export_materials="PLACEHOLDER")
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    print(f"[gloam] {tris} tris, {len(arm.data.bones)} bones, {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    main()
