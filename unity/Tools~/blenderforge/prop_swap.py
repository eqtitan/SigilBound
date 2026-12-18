"""Swap a kit hero's held or carried item in the SHIPPED GLB, in place (placeholder audit 2026-12-13).

A full kit rebuild (ubc.py) would drop every later patch the shipped kit heroes carry (physics chains, cape work,
shield fits, face locks), so this removes only the wrong prop's pieces, builds the right one with the same kit
builders and materials a rebuild uses (kit_props / kit_acc, ubc.kit_mats), and appends it to the shipped mesh:
    - old pieces: loose pieces bound 100% to the slot's bone (hand_r, lowerarm_l), skipping glove plates that have a
      mirror twin on the other side; or, for "back", rigid pieces behind the spine (same weights on every vertex);
    - new pieces: built on an armature made from the GLB's bind-pose joints, bound rigidly like a rebuild binds them;
    - texture: the prop gets its own UV islands packed into the largest empty square of the hero's atlas (the old
      prop's space counts as empty) and is baked there (albedo with kit_paint's painted pass, tangent normal, glow,
      and R metal / G smoothness for _mat.png); models/prop_tex.mjs merges that square into the shipped maps.
    - mesh: written back in the shipped layout (interleaved, quantized normals/UVs, u8 joints), nothing else changed.
Then run `node bake-maps.mjs ID --force --normal keep` (AO from the new mesh), tear_check, and review renders.

    blender -b --factory-startup --python prop_swap.py -- HERO [--src HEROES_HD] [--out DIR] [--dry]

HERO is a key of SWAPS. --out defaults to --src (in place). --dry prints the pieces it would remove and the free square.
Coordinates: glTF (x, y, z) = Blender (x, z, -y); the hero faces +Z in glTF (-Y in Blender)."""
import bpy, bmesh, sys, os, json, math, re, subprocess
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import glb_io as G  # noqa: E402
import ubc as U  # noqa: E402
import kit_props as KP  # noqa: E402
import kit_acc as KA  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.normpath(os.path.join(HERE, "..", "models"))
DESIGNS = [os.path.join(ROOT, "docs", "sigilbound", "concepts", f) for f in ("concepts.json", "new_heroes.json", "new_heroes_6.json", "creatures.json")]

# hero: (bones whose old prop pieces go, slots to build from the design)
SWAPS = {
    "kaija": (["hand_r"], ["main"]),             # plain sword -> two-handed ice saw
    "dunstan": (["hand_r", "head_horns"], ["main"]),   # stock sword -> brass militia horn in his right hand; the hat's horns go
    "saoirse": (["hand_r"], []),                 # stock sword -> none (her shield and back banner stay)
    "mabon": (["hand_r"], ["back"]),             # cane -> large hourglass on his back
    "wren": (["hand_r"], ["main", "offhand"]),   # lantern in the right hand -> crook (right) and lantern (left)
    "hendrick": (["lowerarm_l"], ["shield"]),    # stock round shield -> carved horse figurehead
    "merrit": (["back"], ["back"]),              # back sack -> his master's kite shield on his back
}

# a long hand prop turned about the grip so it stands upright (hook/head up, a little forward) in this clip frame: the
# grip channel holds a sword level in a caster's idle, which ran Wren's crook through her waist (portrait: upright)
ALIGN = {"wren": ("main", "Idle_Loop", 0.25, (0.0, 1.0, 0.12))}

def upright(h, obj, side, clip, u, up_g, arm):
    """Turn obj (built in the rest pose on hand_<side>) about its grip so its +Z axis points along up_g (glTF) in `clip` at u."""
    C = G.Clips(os.path.join(MODELS, "ubc_anims.glb"))
    Gp = h.globals_(C.local_pose(h, clip, u)); Gr = h.globals_(h.rest)
    k = h.names.index("hand_" + side)
    Rp, Rr = Gp[k][:3, :3], Gr[k][:3, :3]
    Rp = Rp / np.linalg.norm(Rp, axis=0); Rr = Rr / np.linalg.norm(Rr, axis=0)
    up = np.array(up_g, float); up /= np.linalg.norm(up)
    t_g = Rr @ Rp.T @ up                                   # the rest-pose direction that poses to `up`
    t_b = Vector(g2b(t_g[None])[0]).normalized()
    g = U.grip_frame(arm, side); a_b = g.to_3x3().col[2].normalized()
    q = a_b.rotation_difference(t_b)
    M = Matrix.Translation(g.translation) @ q.to_matrix().to_4x4() @ Matrix.Translation(-g.translation)
    obj.data.transform(M); obj.data.update()
    print(f"upright: turned the {side} hand prop {math.degrees(a_b.angle(t_b)):.0f} deg so it stands up in {clip}")

def b2g(v): return np.stack([v[:, 0], v[:, 2], -v[:, 1]], 1)
def g2b(v): return np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1)

def design(hid):
    for p in DESIGNS:
        if not os.path.exists(p): continue
        d = json.load(open(p, encoding="utf-8"))
        for c in (d if isinstance(d, list) else d.get("heroes", [])):
            if c.get("id") == hid: return U.normalise_parts(c)
    raise SystemExit("no design for " + hid)

# ---------------------------------------------------------------- old pieces
def old_pieces(h, bones):
    """Vertex mask of the old prop: loose pieces led 100% by one of `bones` (no mirror twin on the other side), or
    rigid pieces behind the back for "back"."""
    wid = G.weld(h.V); comp = G.components(h.F, wid); vc = np.zeros(len(h.V), int)
    for k in range(3): vc[h.F[:, k]] = comp
    dom = h.J[np.arange(len(h.V)), h.W.argmax(1)]; dw = h.W.max(1)
    groups = {c: np.where(vc == c)[0] for c in np.unique(vc)}
    def rigid_on(bi):
        out = []
        for c, idx in groups.items():
            if len(idx) > 20 and ((dom[idx] == bi) & (dw[idx] > 0.999)).mean() > 0.95: out.append(c)
        return out
    def mirror_of(bone):
        return bone[:-2] + ("_l" if bone.endswith("_r") else "_r") if bone[-2:] in ("_r", "_l") else None
    remove = np.zeros(len(h.V), bool); report = []
    for bone in bones:
        if bone == "head_horns":
            # horns the old rules put on the head from a hand-held horn's text: a mirrored pair of long pieces bound to
            # Head, off to the sides of the hat
            hi_ = h.jnames.index("Head")
            for c in rigid_on(hi_):
                idx = groups[c]; V = h.V[idx]
                if abs(V[:, 0].mean()) > 0.08 and (V.max(0) - V.min(0)).max() > 0.2:
                    remove[idx] = True; report.append(("head_horns", int(c), len(idx), tuple(np.round(V.max(0) - V.min(0), 2))))
            continue
        if bone == "back":
            G_ = h.globals_(h.rest); s3 = G_[h.names.index("spine_03")][:3, 3]
            spine = {h.jnames.index(n) for n in ("spine_01", "spine_02", "spine_03") if n in h.jnames}
            for c, idx in groups.items():
                if len(idx) <= 20 or dom[idx[0]] not in spine: continue
                Jk, Wk = h.J[idx], h.W[idx]
                if np.abs(Wk - Wk[0]).max() > 1e-3 or (Jk[:, :2] != Jk[0, :2]).any(): continue   # rigid: same weights everywhere
                cen = h.V[idx].mean(0)
                if cen[2] < s3[2] - 0.08:            # behind the spine (the hero faces +Z)
                    remove[idx] = True; report.append(("back", int(c), len(idx), tuple(np.round(h.V[idx].max(0) - h.V[idx].min(0), 2))))
            continue
        bi = h.jnames.index(bone); mb = mirror_of(bone)
        twins = []
        if mb in h.jnames:
            for c in rigid_on(h.jnames.index(mb)):
                idx = groups[c]; twins.append((len(idx), h.V[idx].mean(0) * np.array([-1, 1, 1])))
        for c in rigid_on(bi):
            idx = groups[c]; cen = h.V[idx].mean(0)
            if any(abs(n - len(idx)) <= 0.1 * len(idx) and np.linalg.norm(m - cen) < 0.03 for n, m in twins): continue   # glove plate
            remove[idx] = True; report.append((bone, int(c), len(idx), tuple(np.round(h.V[idx].max(0) - h.V[idx].min(0), 2))))
        # small loose bits of the same prop (rivets, studs: 20 vertices or fewer) inside the removed pieces' box
        if remove.any():
            lo_, hi_ = h.V[remove].min(0) - 0.01, h.V[remove].max(0) + 0.01
            for c, idx in groups.items():
                if len(idx) > 20 or remove[idx].any() or not ((dom[idx] == bi) & (dw[idx] > 0.999)).all(): continue
                cen = h.V[idx].mean(0)
                if (cen > lo_).all() and (cen < hi_).all(): remove[idx] = True; report.append((bone + ":bit", int(c), len(idx), None))
    return remove, report

# ---------------------------------------------------------------- scene from the GLB
def scene_from(h, keep):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    Gr = h.globals_(h.rest)
    P0 = {n: g2b(Gr[h.names.index(n)][None, :3, 3])[0] for n in h.jnames}
    arm_d = bpy.data.armatures.new("Arm"); arm = bpy.data.objects.new("Arm", arm_d); bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
    kids = {}
    for ji, k in enumerate(h.joints):
        p = h.parent.get(k)
        if p in h.joints: kids.setdefault(h.names[p], []).append(h.names[k])
    for n in h.jnames:
        eb = arm_d.edit_bones.new(n); hd = Vector(P0[n]); eb.head = hd
        ch = [P0[c] for c in kids.get(n, []) if np.linalg.norm(P0[c] - P0[n]) > 0.01]
        tl = Vector(np.mean(ch, 0)) if ch else hd + Vector((0, 0, 0.05))
        eb.tail = tl if (tl - hd).length > 0.005 else hd + Vector((0, 0, 0.05))
    bpy.ops.object.mode_set(mode="OBJECT")
    # the body (old prop removed) for head boxes and surface fitting
    Vs, _ = h.skin(); Vb = g2b(Vs)
    F = h.F[np.all(keep[h.F], 1)]
    me = bpy.data.meshes.new("Body"); me.from_pydata(Vb.tolist(), [], F.tolist()); me.update()
    body = bpy.data.objects.new("Body", me); bpy.context.scene.collection.objects.link(body)
    return arm, body

def build(c, arm, slots, h=None):
    mats = U.kit_mats(c); out = []
    al = ALIGN.get(c.get("id"))
    for s in slots:
        if s == "main":
            w = U.weapon(c, arm, mats); out += w
            if al and al[0] == "main" and w: upright(h, w[0], U.weapon_side(c), al[1], al[2], al[3], arm)
        elif s == "offhand":
            o = KP.build_offhand(c, mats)
            if o is not None:
                o.matrix_world = U.grip_frame(arm, "l") @ o.matrix_world; U.apply_xform(o); o.name = "Kit_Offhand"
                out.append(U.bind(o, arm, {"hand_l": 1.0}))
        elif s == "shield": out += U.shield(c, arm, mats)
        elif s == "back":
            X = KA.Ctx(c, arm, mats, U); B = KA.Body(X)
            for it, kind in KA.route(c):
                if kind.startswith("back:") and kind[5:] in ("hourglass", "shield"):
                    KA.back_item(X, B, it); break
            out += X.out
    if not out: return None
    # weights per object (rigid dicts) before joining
    for o in out:
        o["sb_w"] = json.dumps({vg.name: (vg.weight(0) if len(o.data.vertices) else 1.0) for vg in o.vertex_groups})
        for m in list(o.modifiers): o.modifiers.remove(m)
    for x in bpy.context.selected_objects: x.select_set(False)
    for o in out: o.select_set(True)
    bpy.context.view_layer.objects.active = out[0]
    if len(out) > 1: bpy.ops.object.join()
    prop = bpy.context.view_layer.objects.active; prop.name = "Prop"
    U.apply_xform(prop)
    bm = bmesh.new(); bm.from_mesh(prop.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0003)   # pieces lathed edge to edge (hourglass bands) share their seam
    # close every open end (lathed posts, swept straps): the tear check counts open boundary length, and a prop is a solid
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(prop.data); bm.free()
    return prop

# ---------------------------------------------------------------- atlas space
def occupancy(uv, F, res=1024, pad=3):
    """Atlas cover (glTF UV, row 0 = v 0) rasterised from the triangles and grown by pad pixels (bake margins, bilinear
    sampling at the smaller map sizes)."""
    occ = np.zeros((res, res), bool)
    T = uv[F] * res
    for t in T:
        x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, res - 1), min(y1, res - 1)
        if x1 < x0 or y1 < y0: continue
        if (x1 - x0) * (y1 - y0) <= 4: occ[y0:y1 + 1, x0:x1 + 1] = True; continue
        ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1] + 0.5
        a, b, cc = t
        d = (b[1] - cc[1]) * (a[0] - cc[0]) + (cc[0] - b[0]) * (a[1] - cc[1])
        if abs(d) < 1e-12: occ[y0:y1 + 1, x0:x1 + 1] = True; continue
        l1 = ((b[1] - cc[1]) * (xs - cc[0]) + (cc[0] - b[0]) * (ys - cc[1])) / d
        l2 = ((cc[1] - a[1]) * (xs - cc[0]) + (a[0] - cc[0]) * (ys - cc[1])) / d
        e = 1.5 / max(1.0, np.abs(t - t.mean(0)).max())
        occ[y0:y1 + 1, x0:x1 + 1] |= (l1 >= -e) & (l2 >= -e) & (1 - l1 - l2 >= -e)
    return grow(occ, pad), occ.mean()

def grow(occ, pad):
    o2 = occ.copy()
    for dy in range(-pad, pad + 1):
        for dx in range(-pad, pad + 1):
            if dx * dx + dy * dy <= pad * pad: o2 |= np.roll(np.roll(occ, dy, 0), dx, 1)
    o2[:pad, :] = o2[-pad:, :] = True; o2[:, :pad] = o2[:, -pad:] = True
    return o2

def place(occ, boxes, shrink=(1.0, 0.8, 0.64, 0.5)):
    """Greedy: each box (w, h px, largest first) at the first free spot, either way round; a box that doesn't fit may
    shrink (big flat faces lose density, small detailed parts keep it). Returns [(x, y, rotated, scale)] or None."""
    occ = occ.copy(); res = occ.shape[0]; out = [None] * len(boxes)
    S = np.zeros((res + 1, res + 1), np.int32); S[1:, 1:] = occ.cumsum(0).cumsum(1)
    for i in sorted(range(len(boxes)), key=lambda i: -boxes[i][0] * boxes[i][1]):
        done = False
        for f in shrink:
            for rot in (False, True):
                w, h = (boxes[i][1], boxes[i][0]) if rot else boxes[i]
                w, h = int(math.ceil(w * f)) + 1, int(math.ceil(h * f)) + 1
                if w >= res or h >= res: continue
                free = (S[h:, w:] - S[:-h, w:] - S[h:, :-w] + S[:-h, :-w]) == 0
                ys, xs = np.nonzero(free)
                if len(ys):
                    k = np.argmin(ys * res + xs); x, y = int(xs[k]), int(ys[k])
                    out[i] = (x, y, rot, f); occ[max(0, y - 3):y + h + 3, max(0, x - 3):x + w + 3] = True; done = True; break
            if done: break
        if not done: return None
        S[1:, 1:] = occ.cumsum(0).cumsum(1)
    return out

def unwrap_into(prop, occ, density):
    """UV-unwrap the prop and place its islands into the free texels at `density` px per metre (shrinking until all fit).
    Returns the density used."""
    from bpy_extras import mesh_utils
    for x in bpy.context.selected_objects: x.select_set(False)
    prop.select_set(True); bpy.context.view_layer.objects.active = prop
    prop.data.uv_layers.new(name="Atlas"); prop.data.uv_layers.active = prop.data.uv_layers["Atlas"]
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(80), island_margin=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")
    me = prop.data; lay = me.uv_layers["Atlas"].data
    a = np.empty(len(lay) * 2); lay.foreach_get("uv", a); a = a.reshape(-1, 2)
    # smart_project's UV scale -> metres: from total 3D area vs UV area
    uvA = 0.0
    for p in me.polygons:
        l = list(p.loop_indices); q = a[l]
        uvA += 0.5 * abs((q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1]))
    m_per_uv = math.sqrt(sum(p.area for p in me.polygons) / max(uvA, 1e-12))
    islands = mesh_utils.mesh_linked_uv_islands(me)
    loops = [np.array([li for pi in isl for li in me.polygons[pi].loop_indices]) for isl in islands]
    lo = [a[l].min(0) for l in loops]; hi = [a[l].max(0) for l in loops]
    res = occ.shape[0]
    d = density
    while d > 40:
        px = d * m_per_uv                      # pixels (of res) per smart_project UV unit
        boxes = [((hi[i][0] - lo[i][0]) * px, (hi[i][1] - lo[i][1]) * px) for i in range(len(loops))]
        pl = place(occ, boxes)
        if pl is not None: break
        d *= 0.9
    else: raise SystemExit("prop islands don't fit in the free atlas space")
    out = a.copy()
    for i, l in enumerate(loops):
        x, y, rot, f = pl[i]
        q = (a[l] - lo[i]) * px * f
        if rot: q = np.stack([q[:, 1], (hi[i][0] - lo[i][0]) * px * f - q[:, 0]], 1)
        ug = (x + 0.5 + q[:, 0]) / res; vg = (y + 0.5 + q[:, 1]) / res      # glTF (row 0 = v 0)
        out[l, 0] = ug; out[l, 1] = 1 - vg                                   # Blender v is up
    lay.foreach_set("uv", out.ravel())
    shr = sum(1 for p_ in pl if p_[3] < 1)
    return d, f"{len(loops)} ({shr} shrunk)"

# ---------------------------------------------------------------- bake
def bake_maps(prop, sizes, out_dir, hid):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 4; sc.cycles.device = "CPU"
    for x in bpy.context.selected_objects: x.select_set(False)
    prop.select_set(True); bpy.context.view_layer.objects.active = prop
    def target(img):
        for m in prop.data.materials:
            if m is None or not m.use_nodes: continue
            nt = m.node_tree
            for n in [n for n in nt.nodes if n.name == "BakeTarget"]: nt.nodes.remove(n)
            t = nt.nodes.new("ShaderNodeTexImage"); t.name = "BakeTarget"; t.image = img
            uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = "Atlas"; nt.links.new(uvn.outputs[0], t.inputs[0]); nt.nodes.active = t
    imgs = {}
    for k, s in sizes.items():
        imgs[k] = bpy.data.images.new(f"T_{k}", s, s, alpha=False)
        if k in ("normal", "mat"): imgs[k].colorspace_settings.name = "Non-Color"
    bk = sc.render.bake; bk.margin = 4; bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True
    # the diffuse bake scales colour by (1 - metallic): brass came out olive. Bake the painted colour itself (the game
    # adds the metal highlight from _mat.png, hd_materials.py's approach), then restore the metallic values.
    metal0 = {}
    for m in prop.data.materials:
        b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m and m.use_nodes else None
        if b and m.name not in metal0: metal0[m.name] = b.inputs["Metallic"].default_value; b.inputs["Metallic"].default_value = 0.0
    target(imgs["albedo"]); bpy.ops.object.bake(type="DIFFUSE")
    for m in prop.data.materials:
        b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m and m.use_nodes else None
        if b and m.name in metal0: b.inputs["Metallic"].default_value = metal0[m.name]
    import kit_paint; kit_paint.painted_pass(prop, imgs["albedo"], sizes["albedo"])
    target(imgs["normal"]); bk.normal_space = "TANGENT"; bpy.ops.object.bake(type="NORMAL", uv_layer="Atlas")
    target(imgs["glow"]); bpy.ops.object.bake(type="EMIT")
    # R metal / G smoothness (hd_materials.py's values: metal texels 200/230, everything else 0/90)
    saved = list(prop.data.materials); tmp = {}
    for i, m in enumerate(saved):
        metal = 0.0
        if m and m.use_nodes:
            b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if b: metal = b.inputs["Metallic"].default_value
        key = metal >= 0.5
        if key not in tmp:
            mm = bpy.data.materials.new("M_Mat"); mm.use_nodes = True; nt = mm.node_tree; nt.nodes.clear()
            out = nt.nodes.new("ShaderNodeOutputMaterial"); em = nt.nodes.new("ShaderNodeEmission")
            em.inputs["Color"].default_value = (200 / 255, 230 / 255, 0, 1) if key else (0, 90 / 255, 0, 1)
            nt.links.new(em.outputs[0], out.inputs[0]); tmp[key] = mm
        prop.data.materials[i] = tmp[key]
    target(imgs["mat"]); bpy.ops.object.bake(type="EMIT")
    for i, m in enumerate(saved): prop.data.materials[i] = m
    paths = {}
    for k, img in imgs.items():
        p = os.path.join(out_dir, f"_prop_{hid}_{k}.png"); img.filepath_raw = p; img.file_format = "PNG"; img.save(); paths[k] = p
    return paths

# ---------------------------------------------------------------- mesh out
def prop_vertices(prop, h):
    """Per-corner vertices of the prop (glTF space), welded on (position, normal, uv); rigid weights from sb_w."""
    me = prop.data; me.update()
    n = len(me.loops)
    vi = np.empty(n, int); me.loops.foreach_get("vertex_index", vi)
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    cn = np.array([c.vector[:] for c in me.corner_normals]) if hasattr(me, "corner_normals") else np.array([l.normal[:] for l in me.loops])
    uv = np.empty(n * 2); me.uv_layers["Atlas"].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    # vertex -> rigid weights (each joined piece kept its own groups)
    names = [g.name for g in prop.vertex_groups]
    Wv = np.zeros((len(me.vertices), len(names)))
    for v in me.vertices:
        for g in v.groups: Wv[v.index, g.group] = g.weight
    P = b2g(co[vi]); N = b2g(cn); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    UVg = np.stack([uv[:, 0], 1 - uv[:, 1]], 1)
    key = np.c_[np.round(P / 1e-5), np.round(N * 1e3), np.round(UVg * 1e5)].astype(np.int64)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.ravel()
    J = np.zeros((len(first), 4), int); W = np.zeros((len(first), 4))
    for k, fi in enumerate(first):
        w = Wv[vi[fi]]; order = np.argsort(-w)[:4]
        for s, gi in enumerate(order):
            if w[gi] <= 0: continue
            J[k, s] = h.jnames.index(names[gi]); W[k, s] = w[gi]
        if W[k].sum() == 0: raise SystemExit(f"prop vertex without a bone (groups {names})")
        W[k] /= W[k].sum()
    tris = []
    for p in me.polygons:
        ls = list(p.loop_indices); tris.append([inv[ls[0]], inv[ls[1]], inv[ls[2]]])
    return P[first], N[first], UVg[first], J, W, np.array(tris, int)

def write_glb(src, dst, h, keep, add):
    j, b = G.load(src)
    prim = j["meshes"][0]["primitives"][0]; at = prim["attributes"]
    assert len(j["bufferViews"]) == 3 and len(j["accessors"]) == 7 and not prim.get("targets"), "unexpected GLB layout"
    uv = G.acc(j, b, at["TEXCOORD_0"]); N = G.acc(j, b, at["NORMAL"])
    W = G.acc(j, b, at["WEIGHTS_0"]); J = G.acc(j, b, at["JOINTS_0"]).astype(int)
    newid = -np.ones(len(h.V), int); newid[keep] = np.arange(keep.sum())
    F = h.F[np.all(keep[h.F], 1)]; F = newid[F]
    # bind-space positions of the new vertices: invert the dominant bone's rest skin matrix (identity when rest = bind)
    Gr = h.globals_(h.rest)
    M = np.stack([Gr[k] @ h.IBM[ji] for ji, k in enumerate(h.joints)])
    Pn, Nn, UVn, Jn, Wn, Fn = add
    Pb = np.array([(np.linalg.inv(M[Jn[i, 0]]) @ np.r_[Pn[i], 1])[:3] for i in range(len(Pn))]).reshape(-1, 3)
    dev = max([np.abs(M[k] - np.eye(4)).max() for k in set(Jn[:, 0])] or [0.0])
    V = np.r_[h.V[keep], Pb]; NN = np.r_[N[keep], Nn]; UV = np.r_[uv[keep], UVn]
    JJ = np.r_[J[keep], Jn]; WW = np.r_[W[keep], Wn]; FF = np.r_[F, Fn + keep.sum()]
    n = len(V); stride = 44
    vb = bytearray(n * stride)
    arr = np.zeros(n, dtype=np.dtype([("p", "<f4", 3), ("j", "u1", 4), ("w", "<f4", 4), ("n", "<i2", 3), ("pad", "<i2"), ("t", "<u2", 2)]))
    arr["p"] = V; arr["j"] = JJ; arr["w"] = WW
    arr["n"] = np.clip(np.round(NN * 32767), -32767, 32767); arr["t"] = np.clip(np.round(UV * 65535), 0, 65535)
    assert arr.dtype.itemsize == stride
    vb = arr.tobytes()
    idx = FF.astype("<u2" if n < 65536 else "<u4").ravel().tobytes()
    ibm_bv = j["bufferViews"][2]; ibm = b[ibm_bv.get("byteOffset", 0): ibm_bv.get("byteOffset", 0) + ibm_bv["byteLength"]]
    pad = lambda x: x + b"\0" * ((4 - len(x) % 4) % 4)
    vb, idx = pad(vb), pad(idx)
    j["bufferViews"][0].update(byteOffset=0, byteLength=n * stride)
    j["bufferViews"][1].update(byteOffset=len(vb), byteLength=len(FF.ravel()) * (2 if n < 65536 else 4))
    j["bufferViews"][2].update(byteOffset=len(vb) + len(idx))
    for k in ("POSITION", "JOINTS_0", "WEIGHTS_0", "NORMAL", "TEXCOORD_0"): j["accessors"][at[k]]["count"] = n
    j["accessors"][at["POSITION"]]["min"] = [float(x) for x in V.min(0)]; j["accessors"][at["POSITION"]]["max"] = [float(x) for x in V.max(0)]
    ia = j["accessors"][prim["indices"]]; ia["count"] = len(FF.ravel()); ia["componentType"] = 5123 if n < 65536 else 5125
    binb = vb + idx + ibm
    j["buffers"][0]["byteLength"] = len(binb)
    G.save(dst, j, bytearray(binb))
    return n, len(FF), dev

def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    hid = argv[0]; opt = lambda k, d=None: argv[argv.index(k) + 1] if k in argv else d
    src_dir = opt("--src", os.path.join(MODELS, "heroes_hd")); out_dir = opt("--out", src_dir); dry = "--dry" in argv
    os.makedirs(out_dir, exist_ok=True)
    bones, slots = SWAPS[hid]
    src = os.path.join(src_dir, f"SB_Hero_{hid}_HD.glb")
    h = G.Hero(src); j, b = G.load(src)
    uv = G.acc(j, b, j["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_0"])
    remove, report = old_pieces(h, bones)
    for r in report: print("remove", r)
    keep = ~remove
    print(f"{hid}: removing {remove.sum()} of {len(h.V)} vertices in {len(report)} pieces")
    Fk = h.F[np.all(keep[h.F], 1)]
    occ, used = occupancy(uv % 1.0, Fk)
    # the old prop's texel density (px of 1024 per metre), the floor for the new one
    Fr = h.F[np.any(remove[h.F], 1)]
    if len(Fr):
        t = uv[Fr]; A2 = 0.5 * np.abs((t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1]) - (t[:, 2, 0] - t[:, 0, 0]) * (t[:, 1, 1] - t[:, 0, 1])).sum()
        P_ = h.V[Fr]; A3 = 0.5 * np.linalg.norm(np.cross(P_[:, 1] - P_[:, 0], P_[:, 2] - P_[:, 0]), axis=1).sum()
        old_d = 1024 * math.sqrt(A2 / max(A3, 1e-9))
    else: old_d = 0
    print(f"atlas: {used * 100:.0f}% covered, {100 - occ.mean() * 100:.0f}% free after padding; old prop {old_d:.0f} px/m")
    if dry: return
    c = design(hid)
    arm, body = scene_from(h, keep)
    prop = build(c, arm, slots, h) if slots else None
    if prop is not None:
        d, nisl = unwrap_into(prop, occ, max(400.0, old_d * 1.5))
        me = prop.data
        print(f"prop: {len(me.vertices)} verts, {len(me.polygons)} tris, {nisl} UV islands at {d:.0f} px/m (old prop {old_d:.0f})")
        sizes = {}
        for k, f in (("albedo", "albedo.jpg"), ("normal", "normal.jpg"), ("glow", "glow.png"), ("mat", "mat.png")):
            pth = os.path.join(src_dir, f"SB_Hero_{hid}_HD_{f}")
            sizes[k] = _img_size(pth) if os.path.exists(pth) else 512
        paths = bake_maps(prop, sizes, out_dir, hid)
        add = prop_vertices(prop, h)
        # the texels the prop owns (its islands grown by 2 px of 1024; placement kept 3 px clear of the body's)
        mask, _ = occupancy(add[2], add[5], pad=2)
        mask[:2, :] = mask[-2:, :] = False; mask[:, :2] = mask[:, -2:] = False
        mask = mask & ~occupancy(uv % 1.0, Fk, pad=1)[0]
        mpath = os.path.join(out_dir, f"_prop_{hid}_mask.bin"); open(mpath, "wb").write(mask.astype(np.uint8).tobytes())
        rect = mpath
    else:
        add = (np.zeros((0, 3)), np.zeros((0, 3)), np.zeros((0, 2)), np.zeros((0, 4), int), np.zeros((0, 4)), np.zeros((0, 3), int))
        rect = None
    n, nf, dev = write_glb(src, os.path.join(out_dir, f"SB_Hero_{hid}_HD.glb"), h, keep, add)
    print(f"wrote {hid}: {n} verts, {nf} tris (+{len(add[0])} prop verts, {len(add[5])} prop tris), rest-vs-bind deviation {dev:.2e}")
    if rect is not None:
        cmd = ["node", os.path.join(MODELS, "prop_tex.mjs"), hid, src_dir, out_dir, rect]
        print(" ".join(cmd)); subprocess.run(cmd, check=True)

def _img_size(p):
    import struct
    bts = open(p, "rb").read()
    if bts[:4] == b"\x89PNG": return struct.unpack(">I", bts[16:20])[0]
    i = 2
    while i < len(bts):
        m = bts[i + 1]; L = struct.unpack(">H", bts[i + 2:i + 4])[0]
        if m in (0xC0, 0xC1, 0xC2): return struct.unpack(">H", bts[i + 7:i + 9])[0]
        i += 2 + L
    raise SystemExit("bad image " + p)

if __name__ == "__main__":
    main()
