"""Rig an image-to-3D hero mesh (TRELLIS / Hunyuan3D output, cleaned by i3d_prep) to the UBC skeleton.

    bpyenv/bin/python i3d_rig.py -- --hero talvo --clean DIR/talvo_clean.blend --texsrc DIR --out OUTDIR

How (so the shared UBC battle clips play on it):
1. A1 = the UBC armature (T-pose) with its joints moved to the mesh's landmarks (i3d_landmarks.py): limb bones keep
   their T-pose directions and rolls, only lengths and positions change. RigExtras (Unity) re-expresses the
   clips' positions for bones that moved, as for the kit creature rigs; the marker bone "rest_fit" turns it on.
2. A1 is posed into the mesh's pose (limbs aimed at the landmarks); a copy A2 takes that pose as its rest, and
   the mesh is skinned to A2 with bone-heat weights (fingers, face and leaf bones don't deform; held weapons,
   shields and other rigid pieces are overridden to one bone).
3. A2 is posed back to A1's rest and applied: the mesh is now in the UBC T-pose, skinned to A1, and exported in
   the HD layout (SB_Hero_<id>_HD.glb + _albedo.jpg [+ _glow.png]).
"""
import bpy, bmesh, sys, os, math, json, argparse
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ubc_parts as P  # noqa: E402
import importlib  # noqa: E402
import armpits  # noqa: E402  (opt-in: "armpits" and "soften" in a hero's landmarks; regen-b, claude/regen-b-silas-trunk)
import i3d_legs  # noqa: E402  (opt-in digitigrade legs: "legs": "digitigrade" in a hero's landmarks)
# landmark tables: i3d_landmarks (the new heroes), i3d_landmarks_portrait (roster heroes remodelled from their
# portraits) and i3d_landmarks_titan (the Titan), whichever this branch carries
LANDMARKS = {}
# plus one file per rebuilt hero (i3d_landmarks_hero_<id>.py: the chain heroes, 2026-12-18), so parallel rebuilds never edit one table
import glob as _glob  # noqa: E402
for _m in ("i3d_landmarks", "i3d_landmarks_portrait", "i3d_landmarks_titan") + tuple(sorted(
        os.path.basename(f)[:-3] for f in _glob.glob(os.path.join(HERE, "i3d_landmarks_hero_*.py")))):
    try: LANDMARKS.update(importlib.import_module(_m).LANDMARKS)
    except ModuleNotFoundError: pass

NODEFORM = ("index", "middle", "ring", "pinky", "thumb", "_leaf", "root", "rest_fit")


def ray_mid(bvh, x, z, y_hint=None):
    """Centre of the first solid layer hit by a ray from the front (-Y) at (x, z)."""
    if y_hint is not None:
        return y_hint
    o = Vector((x, -5.0, z)); d = Vector((0, 1, 0))
    hit = bvh.ray_cast(o, d)
    if hit[0] is None:
        return 0.0
    y1 = hit[0].y
    hit2 = bvh.ray_cast(hit[0] + d * 1e-3, d)
    y2 = hit2[0].y if hit2[0] is not None else y1 + 0.1
    if y2 - y1 > 0.5:
        y2 = y1 + 0.12
    return (y1 + y2) / 2


def pt(bvh, spec):
    if len(spec) == 3:
        return Vector(spec)
    x, z = spec
    return Vector((x, ray_mid(bvh, x, z), z))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--hero", required=True); ap.add_argument("--clean", required=True)
    ap.add_argument("--out", required=True); ap.add_argument("--blend", default="")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    L = LANDMARKS[a.hero]
    if os.environ.get("SB_SHOULDER"):   # testing only: try a shoulder "x,z" (collarbone level with it) without editing the landmarks
        sx, sz = (float(v) for v in os.environ["SB_SHOULDER"].split(","))
        L = {**L, "joints": {**L["joints"], "shoulder_l": (sx, sz), "shoulder_r": (-sx, sz)}, "clav_z": sz + 0.02}
    if os.environ.get("SB_SOFTEN"): L = {**L, "soften": tuple(float(v) for v in os.environ["SB_SOFTEN"].split(","))}   # testing only
    if os.environ.get("SB_ARMPITS"): L = {**L, "armpits": float(os.environ["SB_ARMPITS"])}   # testing only
    bpy.ops.wm.open_mainfile(filepath=a.clean)
    body = bpy.data.objects["Body"]
    # optional mesh trims (generator guesses to drop)
    if L.get("trim") or L.get("trim_faces"):
        bm = bmesh.new(); bm.from_mesh(body.data)
        kill = [f for f in bm.faces if any(t(f.calc_center_median()) for t in L.get("trim", []))
                or any(t(f.calc_center_median(), f.normal) for t in L.get("trim_faces", []))]
        bmesh.ops.delete(bm, geom=kill, context="FACES")
        loose = [v for v in bm.verts if not v.link_faces]
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
        # L["trim_cap"] = region: close the open edge the trim left inside the region (Kaelith: her open hand is cut away
        # for a modelled fist; the sleeve end stays closed, so the solid and tear checks see no hole)
        if L.get("trim_cap"):
            edges = [e for e in bm.edges if e.is_boundary and any(L["trim_cap"](v.co) for v in e.verts)]
            if edges:
                new = bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]
                bmesh.ops.triangulate(bm, faces=new); print("[i3d] trim cap: %d edges closed" % len(edges))
            # a second loop holes_fill leaves (one sharing a vertex with the first, or not flat): triangle fill
            for _ in range(3):
                rest = [e for e in bm.edges if e.is_boundary and any(L["trim_cap"](v.co) for v in e.verts)]
                if not rest: break
                r = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=rest)
                if len(rest) <= 3:   # a last sliver: close it with one face if triangle_fill could not
                    vs = list({v for e in rest for v in e.verts})
                    if len(vs) == 3:
                        try: bm.faces.new(vs)
                        except ValueError: pass
                print("[i3d] trim cap: %d more edges, %d faces" % (len(rest), len([g for g in r["geom"] if isinstance(g, bmesh.types.BMFace)])))
            rest = [e for e in bm.edges if e.is_boundary and any(L["trim_cap"](v.co) for v in e.verts)]
            if rest:   # a sliver no fill closes: merge its vertices into one point
                vs = list({v for e in rest for v in e.verts}); c = sum((v.co for v in vs), vs[0].co * 0) / len(vs)
                bmesh.ops.pointmerge(bm, verts=vs, merge_co=c)
                bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_area() < 1e-12], context="FACES")
                print("[i3d] trim cap: %d sliver vertices merged" % len(vs))
        bm.to_mesh(body.data); bm.free()
    # weld thin clefts (L["weld"] = [(dist, region)]): Wenna v3's fists were fused to the forearms with a slit that opened
    # into strips when the wrist bent (Sword_Attack, seen from behind); vertices in the region closer than dist merge
    for dist, reg in L.get("weld", []):
        bm = bmesh.new(); bm.from_mesh(body.data)
        vs = [v for v in bm.verts if reg(v.co)]; n0 = len(bm.verts)
        bmesh.ops.remove_doubles(bm, verts=vs, dist=dist)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_area() < 1e-10], context="FACES")
        print(f"[i3d] {a.hero}: welded {n0 - len(bm.verts)} vertices within {dist * 100:.1f} cm")
        bm.to_mesh(body.data); bm.free()
    # triangle cap (HD budget; the generator's meshes are dense where the texture has detail)
    cap = L.get("max_tris", 18000)
    n = sum(len(p.vertices) - 2 for p in body.data.polygons)
    if n > cap:
        for o in bpy.context.selected_objects: o.select_set(False)
        body.select_set(True); bpy.context.view_layer.objects.active = body
        d = body.modifiers.new("Dec", "DECIMATE"); d.ratio = cap / n
        bpy.ops.object.modifier_apply(modifier="Dec")
    # "dense": region whose triangles are split in four, so a coarse generated hand can bend round a shaft (fist_wrap.mjs)
    if L.get("dense"):
        bm = bmesh.new(); bm.from_mesh(body.data); n0 = len(bm.faces)
        ed = {e for f in bm.faces if L["dense"](f.calc_center_median()) for e in f.edges}
        bmesh.ops.subdivide_edges(bm, edges=list(ed), cuts=1, use_grid_fill=True, smooth=0.6)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        print("[i3d] dense: %d -> %d triangles" % (n0, len(bm.faces))); bm.to_mesh(body.data); bm.free()
    # "armpits": metres under the shoulder joint - the sleeve fused to the ribs is cut free up to there and both sides closed
    if L.get("armpits"): armpits.cut(body, L["joints"]["shoulder_l"], L["joints"]["elbow_l"], under=L["armpits"])
    # texture fixes for generator guesses (recolour masks are UV triangles of faces picked in the mesh's pose)
    recol = []
    if L.get("recolor"):
        uvl = body.data.uv_layers.active.data
        bm = bmesh.new(); bm.from_mesh(body.data); bm.faces.ensure_lookup_table()
        for rc in L["recolor"]:
            sel = [f for f in bm.faces if rc["faces"](f.calc_center_median(), f.normal)]
            ids = {f.index for f in sel}
            edge = [f.index for f in sel if any(e.is_boundary or any(g.index not in ids for g in e.link_faces) for e in f.edges)]
            tri = lambda fi: [tuple(uvl[l].uv) for l in body.data.polygons[fi].loop_indices]
            recol.append((rc, [tri(f.index) for f in sel], [tri(fi) for fi in edge]))
        bm.free()
    halo_uv = None
    if L.get("halo"):
        hc = L["halo"]
        bpy.ops.mesh.primitive_torus_add(major_radius=hc["radius"], minor_radius=hc["minor"], major_segments=48, minor_segments=8, generate_uvs=False,
                                         location=hc["center"], rotation=(math.radians(90), 0, 0))
        ring = bpy.context.object
        # every halo vertex samples one reserved gold texel block (found free in the UV layout at export)
        ring.data.uv_layers.new(name=body.data.uv_layers.active.name)
        for o in bpy.context.selected_objects: o.select_set(False)
        ring.select_set(True); body.select_set(True); bpy.context.view_layer.objects.active = body
        bpy.ops.object.join()
        halo_uv = True
    dg = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(body, dg)

    # --- UBC armature ---
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=P.FILES["Regular_Male_FullBody"])
    new = [o for o in bpy.data.objects if o not in before]
    A1 = next(o for o in new if o.type == "ARMATURE")
    for o in new:
        if o.type == "MESH": bpy.data.objects.remove(o, do_unlink=True)
    A1.name = "Armature"; A1.data.name = "Armature"
    bpy.context.view_layer.update()

    J = {k: pt(bvh, v) for k, v in L["joints"].items()}
    DIGI = i3d_legs.enabled(L)
    # T-pose targets in A1 (rest): arms out along +-X from the shoulder, legs straight down from the hip.
    def seg(a_, b_): return (J[b_] - J[a_]).length
    rest = {}
    for s, sg in (("l", 1), ("r", -1)):
        sh = J["shoulder_" + s]
        e = sh + Vector((sg * seg("shoulder_" + s, "elbow_" + s), 0, 0))
        w = e + Vector((sg * seg("elbow_" + s, "wrist_" + s), 0, 0))
        h = w + Vector((sg * max(0.06, seg("wrist_" + s, "handend_" + s)), 0, 0))
        rest.update({"upperarm_" + s: sh, "lowerarm_" + s: e, "hand_" + s: w, "handend_" + s: h})
        hp = J["hip_" + s]
        k = hp + Vector((0, 0, -seg("hip_" + s, "knee_" + s)))
        an = k + Vector((0, 0.02, -seg("knee_" + s, "ankle_" + s)))
        toe = an + Vector((0, -max(0.12, seg("ankle_" + s, "toe_" + s)), -an.z + 0.02))
        rest.update({"thigh_" + s: hp, "calf_" + s: k, "foot_" + s: an, "ball_" + s: an + (toe - an) * 0.6, "toe_" + s: toe})

    bpy.context.view_layer.objects.active = A1
    for o in bpy.context.selected_objects: o.select_set(False)
    A1.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = A1.data.edit_bones
    orig = {b.name: (b.head.copy(), b.tail.copy(), b.roll) for b in eb}
    C = i3d_legs.canon(J, L, orig) if DIGI else None

    def place(name, head, tail):
        b = eb[name]; roll = b.roll
        b.head = head; b.tail = tail; b.roll = roll

    # spine chain straight from the landmarks (rest = the mesh's own posture)
    chain = ["pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "Head"]
    pts = [J["pelvis"], J["spine_01"], J["spine_02"], J["spine_03"], J["neck"], J["head"], J["head_top"]]
    for i, n in enumerate(chain):
        place(n, pts[i], pts[i + 1])
    for s, sg in (("l", 1), ("r", -1)):
        ch = J["spine_03"].lerp(J["neck"], 0.8) + Vector((sg * 0.03, 0, 0))
        # L["clav_z"]: the collarbone's inner end at this height. The library's collarbone slopes 14 degrees down seen from the front;
        # from the default height a low shoulder makes it point steeply down, and the game, which re-expresses every clip
        # from the rest angles, then turns the whole arm and the prop in its hand (Wynn's bow, 2026-12-11)
        if L.get("clav_z") is not None: ch.z = L["clav_z"]
        place("clavicle_" + s, ch, rest["upperarm_" + s])
        place("upperarm_" + s, rest["upperarm_" + s], rest["lowerarm_" + s])
        place("lowerarm_" + s, rest["lowerarm_" + s], rest["hand_" + s])
        place("hand_" + s, rest["hand_" + s], rest["handend_" + s])
        # fingers: keep their offsets from the hand, scaled by the hand length ratio
        oh = orig["hand_" + s][0]; olen = (orig["hand_" + s][1] - oh).length
        k = max(0.6, min(2.5, (rest["handend_" + s] - rest["hand_" + s]).length / max(1e-4, olen) * 0.5 + 0.5))
        for b in eb:
            if b.name.endswith("_" + s) and any(b.name.startswith(f) for f in ("index", "middle", "ring", "pinky", "thumb")):
                h0, t0, r0 = orig[b.name]
                b.head = rest["hand_" + s] + (h0 - oh) * k; b.tail = rest["hand_" + s] + (t0 - oh) * k; b.roll = r0
        place("thigh_" + s, rest["thigh_" + s], rest["calf_" + s])
        place("calf_" + s, rest["calf_" + s], rest["foot_" + s])
        place("foot_" + s, rest["foot_" + s], rest["ball_" + s])
        place("ball_" + s, rest["ball_" + s], rest["toe_" + s])
        lf = eb["ball_leaf_" + s]; lf.head = rest["toe_" + s]; lf.tail = rest["toe_" + s] + (rest["toe_" + s] - rest["ball_" + s]) * 0.8
    if DIGI: i3d_legs.rest(eb, C)   # thigh -> calf -> meta -> foot -> ball on the mesh's own leg shape
    # tail chain (RigExtras sways bones named tail_01..)
    prev = eb["pelvis"]
    for i, p in enumerate(L.get("tail", [])[:-1]):
        b = eb.new(f"tail_{i + 1:02d}"); b.head = Vector(p); b.tail = Vector(L["tail"][i + 1]); b.parent = prev
        b.use_connect = False; prev = b
    # extra rigid bones (moth wings: wing_l / wing_r, which RigExtras flutters about their own axis, so the
    # bone runs up the wing's hinge); they take only the vertices a rigid test gives them
    for name, parent, h, tl in L.get("extra_bones", []):
        b = eb.new(name); b.head = Vector(h); b.tail = Vector(tl); b.parent = eb[parent]; b.use_connect = False
    m = eb.new("rest_fit"); m.head = Vector((0, 0, 0)); m.tail = Vector((0, 0.05, 0)); m.parent = eb["root"]
    bpy.ops.object.mode_set(mode="OBJECT")
    for b in A1.data.bones:
        b.use_deform = not any(k in b.name for k in NODEFORM)

    # --- pose A1 into the mesh's pose: aim each limb bone at its landmark ---
    bpy.ops.object.mode_set(mode="POSE")
    aims = []
    for s in ("l", "r"):
        aims += [("upperarm_" + s, "elbow_" + s), ("lowerarm_" + s, "wrist_" + s), ("hand_" + s, "handend_" + s)]
        aims += i3d_legs.aims(s) if DIGI else [("thigh_" + s, "knee_" + s), ("calf_" + s, "ankle_" + s), ("foot_" + s, "toe_" + s)]
    for bone, tgt in aims:
        pb = A1.pose.bones[bone]
        bpy.context.view_layer.update()
        head = A1.matrix_world @ pb.head; tail = A1.matrix_world @ pb.tail
        v = tail - head; t = J[tgt] - head
        if bone.startswith("foot_"):
            t = Vector((t.x, t.y, 0)) if t.length > 0 else v  # feet stay flat
            v = Vector((v.x, v.y, 0))
        if v.length < 1e-5 or t.length < 1e-5: continue
        q = v.rotation_difference(t)
        pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ pb.matrix
    bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")

    # --- A2: the posed armature as rest; skin the mesh to it ---
    A2 = A1.copy(); A2.data = A1.data.copy(); A2.name = "A2"; bpy.context.scene.collection.objects.link(A2)
    for o in bpy.context.selected_objects: o.select_set(False)
    bpy.context.view_layer.objects.active = A2; A2.select_set(True)
    bpy.ops.object.mode_set(mode="POSE"); bpy.ops.pose.select_all(action="SELECT"); bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for o in bpy.context.selected_objects: o.select_set(False)
    body.select_set(True); A2.select_set(True); bpy.context.view_layer.objects.active = A2
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    defb = [b.name for b in A2.data.bones if b.use_deform]
    # weights: fill anything heat missed (nearest bone segment), then the rigid overrides
    vg = {n: (body.vertex_groups.get(n) or body.vertex_groups.new(name=n)) for n in defb}
    segs = {n: (A2.matrix_world @ A2.data.bones[n].head_local, A2.matrix_world @ A2.data.bones[n].tail_local) for n in defb}
    extra = {e[0] for e in L.get("extra_bones", [])}
    def nearest(p):
        best, bd = None, 1e9
        for n, (h, t) in segs.items():
            if n in extra: continue
            ab = t - h; u = max(0.0, min(1.0, (p - h).dot(ab) / max(ab.length_squared, 1e-9)))
            d = (p - (h + ab * u)).length
            if d < bd: best, bd = n, d
        return best
    mw = body.matrix_world
    over = list(L.get("rigid", []))
    if L.get("rigid_comps"):
        # whole loose pieces whose centre passes the test go rigid (a hoop whose box would also take the gown front)
        bmc = bmesh.new(); bmc.from_mesh(body.data); bmc.verts.ensure_lookup_table(); seen_c = set()
        for v0 in bmc.verts:
            if v0.index in seen_c: continue
            comp, st = [], [v0]; seen_c.add(v0.index)
            while st:
                v_ = st.pop(); comp.append(v_)
                for e_ in v_.link_edges:
                    w_ = e_.other_vert(v_)
                    if w_.index not in seen_c: seen_c.add(w_.index); st.append(w_)
            c_ = mw @ (sum((v_.co for v_ in comp), Vector()) / len(comp))
            for bn_, test_ in L["rigid_comps"]:
                if test_(c_):
                    keys = {tuple(round(x, 4) for x in (mw @ v_.co)) for v_ in comp}
                    over.append((bn_, (lambda K: lambda p: tuple(round(x, 4) for x in p) in K)(keys)))
                    print(f"[i3d] {a.hero}: rigid piece of {len(comp)} vertices on {bn_}")
                    break
        bmc.free()
    for name, *_ in L.get("extra_bones", []):
        if name in body.vertex_groups:
            g = body.vertex_groups[name]; g.remove([v.index for v in body.data.vertices])
    filled = forced = 0; attached = set()
    for v in body.data.vertices:
        p = mw @ v.co
        tgt = next((bn for bn, test in over if test(p)), None)
        if tgt is None and sum(g.weight for g in v.groups) < 1e-3:
            tgt = nearest(p); filled += 1
        elif tgt is not None:
            forced += 1
            if not any(tgt.startswith(k) for k in ("thigh", "calf", "meta", "foot", "ball", "clavicle", "upperarm", "lowerarm", "hand")):
                attached.add(v.index)   # back gear, capes, halos: a rigid part on the trunk
        if tgt == "nearest_tail" and L.get("tail_tent"):
            # opt-in (Nettle 2026-12-03): a fused tail that becomes a spring chain needs weights that blend along it, or
            # it creases at every joint when it bends: the vertex's place along the tail's bone line, tent weights to the
            # bone of that segment and its neighbour across each joint (the first 30 % blends into the pelvis)
            tails = sorted(n for n in defb if n.startswith("tail_"))
            best = None
            for k_, n_ in enumerate(tails):
                h_, t_ = segs[n_]; ab = t_ - h_; u = max(0.0, min(1.0, (p - h_).dot(ab) / max(ab.length_squared, 1e-9)))
                d_ = (p - (h_ + ab * u)).length
                if best is None or d_ < best[0]: best = (d_, k_, u)
            _, k_, u = best; ws_ = {}
            if u < 0.5:
                prev_ = tails[k_ - 1] if k_ > 0 else None
                if prev_: ws_[prev_] = 0.5 - u; ws_[tails[k_]] = 0.5 + u
                elif u < 0.3: ws_["pelvis"] = (0.3 - u) / 0.3 * 0.5; ws_[tails[k_]] = 1 - ws_["pelvis"]
                else: ws_[tails[k_]] = 1.0
            else:
                next_ = tails[k_ + 1] if k_ + 1 < len(tails) else None
                if next_: ws_[tails[k_]] = 1.5 - u; ws_[next_] = u - 0.5
                else: ws_[tails[k_]] = 1.0
            for gi in [g.group for g in v.groups]: body.vertex_groups[gi].remove([v.index])
            for n_, w_ in ws_.items(): vg[n_].add([v.index], w_, "REPLACE")
            continue
        if tgt == "nearest_tail":
            tails = [n for n in defb if n.startswith("tail_")]
            tgt = min(tails, key=lambda n: min(((p - segs[n][0]).length, (p - segs[n][1]).length))) if tails else nearest(p)
        if tgt is not None:
            for gi in [g.group for g in v.groups]: body.vertex_groups[gi].remove([v.index])
            vg[tgt].add([v.index], 1.0, "REPLACE")
    # arm reach: arm-bone weight only within this distance of the arm in the mesh's pose, so bone heat can't drag
    # torso skin out with an arm folded against it into a curtain when the arm goes to the T-pose
    reach = L.get("arm_reach"); cut = 0
    if reach:
        def segd(p, a_, b_):
            ab = b_ - a_; u = max(0.0, min(1.0, (p - a_).dot(ab) / max(ab.length_squared, 1e-9))); return (p - (a_ + ab * u)).length
        for s in ("l", "r"):
            chain_ = [J["shoulder_" + s], J["elbow_" + s], J["wrist_" + s], J["handend_" + s]]
            names = {"upperarm_" + s, "lowerarm_" + s, "hand_" + s}
            gids = {body.vertex_groups[n_].index for n_ in names if n_ in body.vertex_groups}
            for v in body.data.vertices:
                if not any(g.group in gids and g.weight > 0 for g in v.groups): continue
                p = mw @ v.co
                if any(t_(p) for _, t_ in over): continue
                if min(segd(p, a_, b_) for a_, b_ in zip(chain_, chain_[1:])) <= reach: continue
                for gi in gids: body.vertex_groups[gi].remove([v.index])
                if sum(g.weight for g in v.groups) < 1e-3:
                    tgt = min((n_ for n_ in segs if n_ not in extra and not any(n_.startswith(k) for k in ("upperarm", "lowerarm", "hand"))),
                              key=lambda n_: segd(p, *segs[n_]))
                    vg[tgt].add([v.index], 1.0, "REPLACE")
                cut += 1
        print(f"[i3d] {a.hero}: arm weight cut from {cut} torso vertices")
    # soft blends: long robes and coats share part of their weight with a calmer bone (pelvis), so they don't
    # split with the legs: (bone, share, test)
    soft = 0
    for bn, share0, test in L.get("blend", []):
        for v in body.data.vertices:
            if not test(mw @ v.co) or any(t_(mw @ v.co) for _, t_ in over): continue
            share = share0(mw @ v.co) if callable(share0) else share0   # a share may vary per vertex (a graded braid)
            ws = [(body.vertex_groups[g.group].name, g.weight) for g in v.groups]
            tot = sum(w for _, w in ws) or 1.0
            for n_, w in ws: body.vertex_groups[n_].add([v.index], w / tot * (1 - share), "REPLACE")
            if bn not in [n_ for n_, _ in ws]: vg[bn].add([v.index], share, "REPLACE")
            else: body.vertex_groups[bn].add([v.index], dict(ws)[bn] / tot * (1 - share) + share, "REPLACE")
            soft += 1
    # strips (opt-in, Azura 2026-12-05): (bone names, test) - vertices passing the test lose their weight on those bones and
    # the rest is renormalised. Her A-pose forearms hang beside the hips, and ~10 sleeve vertices per arm took 6-14% pelvis
    # from the automatic weights: turned into the T-pose they lagged behind as a 24 cm thorn under each elbow.
    stripped = 0
    for bones_, test in L.get("strip", []):
        for v in body.data.vertices:
            if not test(mw @ v.co): continue
            ws = [(body.vertex_groups[g.group].name, g.weight) for g in v.groups]
            keep = [(n_, w) for n_, w in ws if n_ not in bones_]; tot = sum(w for _, w in keep)
            if len(keep) == len(ws) or tot <= 1e-6: continue
            for n_, w in ws:
                if n_ in bones_: body.vertex_groups[n_].remove([v.index])
                else: body.vertex_groups[n_].add([v.index], w / tot, "REPLACE")
            stripped += 1
    if stripped: print(f"[i3d] {a.hero}: stripped stray weights from {stripped} vertices")
    print(f"[i3d] {a.hero}: heat-filled {filled}, rigid {forced}, blended {soft}")

    # "soften": (everywhere, shoulders, hips) radii in metres - the weights spread by surface distance (armpits.py)
    if L.get("soften"): armpits.soften(body, L["soften"], J)
    if L.get("settle_fur"): armpits.settle_fur(body, *L["settle_fur"])   # (sigma, (z0, z1, x1))
    # "layers": (region, radius) - a shell and its lining move as one (Seraphine's hood)
    if L.get("layers"): armpits.layers(body, *L["layers"])
    # "rigid_after": [(bone, test)] - hard parts bound again after soften and layers, which spread the neighbours' weights into
    # them: a sculpted pauldron or a helm that must not bend (opt-in; Vorgrim v3, 2026-12-21)
    if L.get("rigid_after"):
        n_ra = 0
        for v in body.data.vertices:
            tgt = next((bn for bn, test in L["rigid_after"] if test(mw @ v.co)), None)
            if tgt is None: continue
            for gi in [g.group for g in v.groups]: body.vertex_groups[gi].remove([v.index])
            vg[tgt].add([v.index], 1.0, "REPLACE"); n_ra += 1
        print(f"[i3d] {a.hero}: rigid again after soften: {n_ra}")
    # SB_BAKE_SRC="IN.glb;OUT.glb": a high-detail bake source in the same generated pose and frame as --clean (fal_trellis2.py
    # output through the i3d_prep placement) rides the same skin into the T-pose, so normal and AO maps can be baked from it
    # onto the shipped mesh (MODEL_STANDARD 9 "Maps"; Aveline v3, 2026-12-13). Its weights come from the body's nearest face.
    hiobj = None
    if os.environ.get("SB_BAKE_SRC"):
        hin, hout = os.environ["SB_BAKE_SRC"].split(";")
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=hin)
        hiobj = next(o for o in bpy.data.objects if o not in before and o.type == "MESH"); hiobj.parent = None
        for g in body.vertex_groups: hiobj.vertex_groups.new(name=g.name)
        dt = hiobj.modifiers.new("dt", "DATA_TRANSFER"); dt.object = body; dt.use_vert_data = True
        dt.data_types_verts = {"VGROUP_WEIGHTS"}; dt.vert_mapping = "POLYINTERP_NEAREST"
        dt.layers_vgroup_select_src = "ALL"; dt.layers_vgroup_select_dst = "NAME"
        for o in bpy.context.selected_objects: o.select_set(False)
        bpy.context.view_layer.objects.active = hiobj; hiobj.select_set(True)
        bpy.ops.object.modifier_apply(modifier="dt")
        am = hiobj.modifiers.new("arm", "ARMATURE"); am.object = A2
    # --- pose A2 back to A1's rest and apply: the mesh moves into the T-pose ---
    for o in bpy.context.selected_objects: o.select_set(False)
    bpy.context.view_layer.objects.active = A2; A2.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")
    def depth(b): return 0 if b.parent is None else 1 + depth(b.parent)
    for pb in sorted(A2.pose.bones, key=lambda p: depth(p.bone)):
        pb.matrix = A1.data.bones[pb.name].matrix_local.copy()
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    for o in bpy.context.selected_objects: o.select_set(False)
    bpy.context.view_layer.objects.active = body; body.select_set(True)
    md = next(m for m in body.modifiers if m.type == "ARMATURE")
    len0 = [(body.data.vertices[e.vertices[0]].co - body.data.vertices[e.vertices[1]].co).length for e in body.data.edges]
    co0 = [v.co.copy() for v in body.data.vertices] if os.environ.get("SB_TEARDUMP") else None
    bpy.ops.object.modifier_apply(modifier=md.name)
    if hiobj is not None:
        for o in bpy.context.selected_objects: o.select_set(False)
        bpy.context.view_layer.objects.active = hiobj; hiobj.select_set(True)
        bpy.ops.object.modifier_apply(modifier="arm")
        for g in list(hiobj.vertex_groups): hiobj.vertex_groups.remove(g)
        bpy.ops.export_scene.gltf(filepath=hout, export_format="GLB", use_selection=True, export_materials="NONE", export_texcoords=False, export_skins=False)
        print(f"[i3d] bake source in the T-pose: {len(hiobj.data.polygons)} faces -> {hout}")
        bpy.data.objects.remove(hiobj, do_unlink=True)
        for o in bpy.context.selected_objects: o.select_set(False)
        bpy.context.view_layer.objects.active = body; body.select_set(True)
    # tear generator fusions: faces bridging two separately moving parts (a hammer head welded to a boot, a
    # sleeve to the robe) stretch into sheets once the mesh leaves its own pose; drop faces whose edges grew a lot
    bm = bmesh.new(); bm.from_mesh(body.data); bm.edges.ensure_lookup_table()
    torn_e = {e.index for e in bm.edges if e.calc_length() > max(0.08, len0[e.index] * L.get("tear", 2.5))}
    kill = [f for f in bm.faces if any(e.index in torn_e for e in f.edges)]
    if co0 is not None:   # debug: where the torn faces sat before the pose change (SB_TEARDUMP=FILE)
        with open(os.environ["SB_TEARDUMP"], "w") as fh:
            for f in kill:
                c = sum((co0[v.index] for v in f.verts), Vector()) / len(f.verts)
                fh.write(f"{c.x:.3f} {c.y:.3f} {c.z:.3f}" + chr(10))
    if L.get("split_limbs"):
        # faces joining two different limbs (left leg to right leg, a hand's weapon to a calf), or a limb to a rigid
        # trunk part (a banner tip fused to a knee), become sheets in any stance: drop them (limb to trunk is kept)
        dl = bm.verts.layers.deform.active; gname = {g.index: g.name for g in body.vertex_groups}
        def limb(v):
            w = v[dl] if dl else {}
            if not w: return None
            n_ = gname[max(w.items(), key=lambda kv: kv[1])[0]]
            for pre, tag in (("thigh_", "leg"), ("calf_", "leg"), ("meta_", "leg"), ("foot_", "leg"), ("ball_", "leg"), ("clavicle_", "arm"),
                             ("upperarm_", "arm"), ("lowerarm_", "arm"), ("hand_", "arm")):
                if n_.startswith(pre): return tag + n_[-2:]
            return None
        lim = {v.index: ("attached" if v.index in attached else limb(v)) for v in bm.verts}
        kill += [f for f in bm.faces if f not in kill and len({lim[v.index] for v in f.verts} - {None}) > 1]
        kill = list(set(kill))
    oid = bm.verts.layers.int.new("oid")
    for v in bm.verts: v[oid] = v.index
    open0 = {frozenset((e.verts[0][oid], e.verts[1][oid])) for e in bm.edges if e.is_boundary}
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    if L.get("min_island"):
        # small pieces the tear cut loose (coat lining between a sleeve and the coat side, re-rig 2026-11-30) hang in the
        # air once the arm leaves; drop them unless they ride on a hand or forearm (a fist, a guard) or are rigid
        dl_ = bm.verts.layers.deform.active; gn_ = {g.index: g.name for g in body.vertex_groups}
        def domb(v):
            w = v[dl_] if dl_ else {}
            return gn_[max(w.items(), key=lambda kv: kv[1])[0]] if w else ""
        seen_, drop_ = set(), []
        for f0 in bm.faces:
            if f0 in seen_: continue
            grp, st = [], [f0]; seen_.add(f0)
            while st:
                f = st.pop(); grp.append(f)
                for e in f.edges:
                    for g2 in e.link_faces:
                        if g2 not in seen_: seen_.add(g2); st.append(g2)
            if len(grp) >= L["min_island"]: continue
            vs = {v for f in grp for v in f.verts}
            # (min_island_hands: Wenna's fists left 13-16 vertex chips that the T-pose threw 1 m past the hands)
            if not L.get("min_island_hands") and any(domb(v).startswith(("hand_", "lowerarm_")) for v in vs): continue
            if any(t_(mw @ v.co) for v in vs for _, t_ in over): continue
            drop_ += grp
        bmesh.ops.delete(bm, geom=drop_, context="FACES")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        print(f"[i3d] {a.hero}: dropped {len(drop_)} faces of loose pieces under {L['min_island']} faces")
    filled_n = 0
    if L.get("fill_holes"):
        # close the holes the tear opened (the generator never modelled what an arm hid): each loop of new
        # boundary edges gets a cap whose corners take the UVs of the faces beside them
        uv = bm.loops.layers.uv.active
        newb = [e for e in bm.edges if e.is_boundary and frozenset((e.verts[0][oid], e.verts[1][oid])) not in open0]
        if L.get("fill_open"):
            # the generator's own open holes too (Wenna v3: the back of the forearms was open and read as torn strips
            # from behind in Sword_Attack); the same small-loop limit (fill_max) keeps big openings open
            newb = [e for e in bm.edges if e.is_boundary]
        # one loop at a time, small ones only (a long loop is an arm torn off a robe: a cap would be a sheet)
        left, keep = set(newb), []
        while left:
            st = [left.pop()]; comp = []
            while st:
                e = st.pop(); comp.append(e)
                for v in e.verts:
                    for e2 in v.link_edges:
                        if e2 in left: left.discard(e2); st.append(e2)
            if sum(e.calc_length() for e in comp) < L.get("fill_max", 0.6): keep += comp
        res = bmesh.ops.holes_fill(bm, edges=keep, sides=0)
        for f in res["faces"]:
            for lp in f.loops:
                src = next((l2 for l2 in lp.vert.link_loops if l2.face is not f and l2.face not in res["faces"]), None)
                if src is not None: lp[uv].uv = src[uv].uv.copy()
        if L.get("cap_sample") and res["faces"]:   # caps over dark interiors: one texel from a chosen surface
            cs = Vector(L["cap_sample"]); caps = set(res["faces"])
            fs = min((f for f in bm.faces if f not in caps), key=lambda f: (f.calc_center_median() - cs).length)
            uv0 = fs.loops[0][uv].uv.copy()
            for f in caps:
                for lp in f.loops: lp[uv].uv = uv0
        tri = bmesh.ops.triangulate(bm, faces=res["faces"]); filled_n = len(res["faces"])
        if L.get("fan_fill"):
            # loops holes_fill can't close (a boundary vertex shared by two loops, an open chain): a fan from their centre,
            # the centre taking the mean weights and the UV of a neighbouring face (armpit holes, pilot review 2026-11-29)
            dl = bm.verts.layers.deform.verify(); gname_ = {g.index: g.name for g in body.vertex_groups}
            left = {e for e in keep if e.is_valid and e.is_boundary}; fans = 0; fan_faces = []
            while left:
                st = [left.pop()]; comp = []
                while st:
                    e = st.pop(); comp.append(e)
                    for v in e.verts:
                        for e2 in v.link_edges:
                            if e2 in left: left.discard(e2); st.append(e2)
                # forearm and hand edges stay open: fanned to a centre on the shoulder they stretch into a sheet across
                # the chest when the arm swings (Sword_Attack); the hole there is small and under the elbow
                def fore(v):
                    w = v[dl]
                    return bool(w) and gname_[max(w.items(), key=lambda kv: kv[1])[0]].startswith(("lowerarm_", "hand_"))
                # (fan_fore: a hole wholly on the forearm and hand is fanned too - its centre stays on the arm; Wenna's open
                # wrist backs read as torn strips from behind in Sword_Attack)
                if not (L.get("fan_fore") and all(fore(e.verts[0]) and fore(e.verts[1]) for e in comp)):
                    comp = [e for e in comp if not (fore(e.verts[0]) or fore(e.verts[1]))]
                if not comp: continue
                vs = {v for e in comp for v in e.verts}
                c = sum((v.co for v in vs), Vector()) / len(vs)
                cv = bm.verts.new(c); acc = {}
                for v in vs:
                    for g, w in v[dl].items(): acc[g] = acc.get(g, 0) + w / len(vs)
                top = sorted(acc.items(), key=lambda kv: -kv[1])[:4]; t = sum(w for _, w in top) or 1
                for g, w in top: cv[dl][g] = w / t
                for e in comp:
                    lp = e.link_loops[0]   # the face beside the hole: wind the fan opposite to it
                    try: f = bm.faces.new((lp.link_loop_next.vert, lp.vert, cv))
                    except ValueError: continue
                    for l2 in f.loops:
                        src = lp if l2.vert is lp.vert else lp.link_loop_next if l2.vert is lp.link_loop_next.vert else lp
                        l2[uv].uv = src[uv].uv.copy()
                    fans += 1; fan_faces.append(f)
            filled_n += fans
            # one flat texel per cap (the mean UV of a face beside it): UVs copied per corner smeared the whole texture
            # strip between the corners across a large cap
            timg = next((i for i in bpy.data.images if i.size[0] > 0 and i.name != "Render Result"), None)
            for m_ in body.data.materials:   # the body's own texture (see the export below)
                if m_ and m_.use_nodes:
                    for n_ in m_.node_tree.nodes:
                        if n_.type == "TEX_IMAGE" and n_.image and n_.image.size[0] > 0: timg = n_.image
            tpx = list(timg.pixels) if timg else None; tw, th = (timg.size[0], timg.size[1]) if timg else (1, 1)
            def texel_lum(q):
                if tpx is None: return 0
                x = min(tw - 1, max(0, int(q.x % 1 * tw))); y = min(th - 1, max(0, int(q.y % 1 * th))); k = (y * tw + x) * 4
                return 0.3 * tpx[k] + 0.59 * tpx[k + 1] + 0.11 * tpx[k + 2]
            caps = set(f for f in list(res["faces"]) + list(tri["faces"]) if f.is_valid) | set(fan_faces); seen = set()
            for f0 in list(caps):
                if f0 in seen: continue
                grp, st = [], [f0]; seen.add(f0)
                while st:
                    f = st.pop(); grp.append(f)
                    for e in f.edges:
                        for g in e.link_faces:
                            if g in caps and g not in seen: seen.add(g); st.append(g)
                side = [g for f in grp for e in f.edges for g in e.link_faces if g not in caps]
                if not side: continue
                # a side face a little darker than the middle: reads as the armour's shade in the gap, never a gold
                # trim line, and a cap stretched by a wide swing reads as shadow rather than a band
                cands = [sum((l[uv].uv for l in g.loops), Vector((0, 0))) / len(g.loops) for g in side]
                uv0 = sorted(cands, key=texel_lum)[len(cands) * 3 // 10]
                for f in grp:
                    for l in f.loops: l[uv].uv = uv0
        if L.get("cap_split_arms"):
            # a cap joining arm vertices to trunk vertices is a sheet that stretches pale when the arm swings (Wenna's
            # flank and elbow flaps in Sword_Attack and Hit_Kneel, real build 47477243567): drop it, the gap stays under the arm
            dl3 = bm.verts.layers.deform.active; gn3 = {g.index: g.name for g in body.vertex_groups}
            def armv(v):
                w = v[dl3] if dl3 else {}
                if not w: return None
                return gn3[max(w.items(), key=lambda kv: kv[1])[0]].startswith(("upperarm_", "lowerarm_", "hand_"))
            allcaps = [f for f in set(res["faces"]) | set(tri["faces"]) | set(fan_faces if L.get("fan_fill") else []) if f.is_valid]
            split = [f for f in allcaps if len({armv(v) for v in f.verts} - {None}) > 1]
            bmesh.ops.delete(bm, geom=split, context="FACES")
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
            print(f"[i3d] {a.hero}: dropped {len(split)} caps joining an arm to the trunk")
    bm.verts.layers.int.remove(oid)
    bm.to_mesh(body.data); bm.free()
    print(f"[i3d] {a.hero}: tore {len(kill)} stretched faces, capped {filled_n} holes")
    body.parent = None
    bpy.data.objects.remove(A2, do_unlink=True)
    # A1 back to its rest; bind
    for pb in A1.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    body.parent = A1
    md = body.modifiers.new("Armature", "ARMATURE"); md.object = A1
    body.name = f"SB_Hero_{a.hero}"
    bpy.context.view_layer.update()

    # --- export (HD layout) ---
    os.makedirs(a.out, exist_ok=True)
    img = next((i for i in bpy.data.images if i.size[0] > 0 and i.name != "Render Result"), None)
    # the body's own texture first: images sort by name, and a P0-solidified body's "<id>_body_albedo" sorts after the
    # eye texture this script loads, which then became the whole albedo (Wenna, 2026-12-05)
    for m_ in body.data.materials:
        if m_ and m_.use_nodes:
            for n_ in m_.node_tree.nodes:
                if n_.type == "TEX_IMAGE" and n_.image and n_.image.size[0] > 0: img = n_.image
    from PIL import Image
    alb_png = os.path.join(a.out, f"_tmp_{a.hero}.png")
    if img.packed_file is not None and len(img.packed_file.data) > 0:
        # the packed bytes as they are (PIL reads PNG or JPEG): img.save() wrote Blender's missing-texture pink for the
        # JPEG that the P0 solidify step embeds (2026-12-05)
        with open(alb_png, "wb") as fh: fh.write(img.packed_file.data)
    else:
        img.filepath_raw = alb_png; img.file_format = "PNG"; img.save()
    im = Image.open(alb_png).convert("RGB")
    if im.width > 1024: im = im.resize((1024, 1024 * im.height // im.width), Image.LANCZOS)  # HD textures are 1024
    from PIL import ImageDraw, ImageChops, ImageFilter
    W_, H_ = im.size
    def mask_of(tris):
        mk = Image.new("L", (W_, H_), 0); dr = ImageDraw.Draw(mk)
        for t in tris:
            if len(t) >= 3: dr.polygon([(u * W_, (1 - v) * H_) for u, v in t], fill=255)
        return mk
    for rc, tris, etris in recol:
        mk = mask_of(tris); em = mask_of(etris) if rc.get("edge_color") else None
        px = im.load(); mp = mk.load(); ep = em.load() if em else None
        dark = rc.get("dark", 0.32); col = rc["color"]; ecol = rc.get("edge_color")
        for y in range(H_):
            for x in range(W_):
                if not mp[x, y]: continue
                r, g, b_ = px[x, y]; v = max(r, g, b_) / 255.0
                if v > dark: continue
                shade = 0.55 + 0.45 * (v / dark)
                c = ecol if (ep and ep[x, y]) else col
                px[x, y] = tuple(int(min(255, ch * shade)) for ch in c)
    glow_extra = None
    if halo_uv:
        cov = Image.new("L", (W_ // 8, H_ // 8), 0); dr = ImageDraw.Draw(cov)
        for poly in body.data.polygons:
            pts_ = [tuple(body.data.uv_layers.active.data[l].uv) for l in poly.loop_indices]
            if all(abs(u) < 1e-6 and abs(v) < 1e-6 for u, v in pts_): continue
            dr.polygon([(u * W_ / 8, (1 - v) * H_ / 8) for u, v in pts_], fill=255)
        cp = cov.load(); free = next(((x, y) for y in range(1, cov.height - 2) for x in range(1, cov.width - 2)
                                      if not any(cp[x + i, y + j] for i in range(-1, 3) for j in range(-1, 3))), (0, 0))
        bx, by = free[0] * 8, free[1] * 8
        ImageDraw.Draw(im).rectangle([bx, by, bx + 15, by + 15], fill=tuple(L["halo"]["color"]))
        uc, vc = (bx + 8) / W_, 1 - (by + 8) / H_
        for poly in body.data.polygons:
            if all(all(abs(x) < 1e-6 for x in body.data.uv_layers.active.data[l].uv) for l in poly.loop_indices):
                for l in poly.loop_indices: body.data.uv_layers.active.data[l].uv = (uc, vc)
        glow_extra = (bx, by)
    im.save(os.path.join(a.out, f"SB_Hero_{a.hero}_HD_albedo.jpg"), quality=88, optimize=True)
    # glow: bright saturated element-coloured pixels (lava, flames, runes), half size
    g = im.resize((im.width // 2, im.height // 2)).convert("HSV")
    hue_lo, hue_hi = L.get("glow_hue", (0, 40)); smin, vmin = L.get("glow_sv", (120, 200))
    gp = Image.new("RGB", g.size); src = g.load(); dst = gp.load()
    n = 0
    for y in range(g.height):
        for x in range(g.width):
            h, s, v = src[x, y]
            hd = h * 360 // 255
            if s > smin and v > vmin and hue_lo <= hd <= hue_hi:
                dst[x, y] = (255, 255, 255); n += 1
    if glow_extra:
        ImageDraw.Draw(gp).rectangle([glow_extra[0] // 2, glow_extra[1] // 2, glow_extra[0] // 2 + 7, glow_extra[1] // 2 + 7], fill=(255, 255, 255)); n += 64
    if n > 50:
        if L.get("glow_dilate"): gp = gp.filter(ImageFilter.MaxFilter(L["glow_dilate"]))
        gp.save(os.path.join(a.out, f"SB_Hero_{a.hero}_HD_glow.png"))
        if L.get("glow_neutral"):
            # the game tints the glow mask per element (Titan: Flame orange ... Shadow violet), added over the
            # albedo: the albedo under the mask goes dark neutral so the seam colour is the element's alone
            mk = gp.convert("L").resize(im.size, Image.BILINEAR).filter(ImageFilter.GaussianBlur(1.5)); mp = mk.load(); px = im.load()
            for y in range(im.height):
                for x in range(im.width):
                    k_ = mp[x, y] / 255.0
                    if k_ <= 0.02: continue
                    r, g_, b_ = px[x, y]; gr = int(0.18 * (r * 0.3 + g_ * 0.59 + b_ * 0.11)) + 22
                    px[x, y] = tuple(int(c * (1 - k_) + gr * k_) for c in (r, g_, b_))
            im.save(os.path.join(a.out, f"SB_Hero_{a.hero}_HD_albedo.jpg"), quality=88, optimize=True)
    os.remove(alb_png)
    # placeholder material (the game applies the textures)
    mat = bpy.data.materials.new("M_Hero_HD"); body.data.materials.clear(); body.data.materials.append(mat)
    for o in bpy.context.selected_objects: o.select_set(False)
    A1.select_set(True); body.select_set(True)
    path = os.path.join(a.out, f"SB_Hero_{a.hero}_HD.glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_skins=True, export_animations=False,
                              export_apply=False, export_yup=True, export_materials="PLACEHOLDER")
    if a.blend:
        img2 = bpy.data.images.load(os.path.join(a.out, f"SB_Hero_{a.hero}_HD_albedo.jpg"))
        mat.use_nodes = True; nt = mat.node_tree; t = nt.nodes.new("ShaderNodeTexImage"); t.image = img2
        nt.links.new(t.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"])
        bpy.ops.wm.save_as_mainfile(filepath=a.blend)
    if DIGI:   # the shared clips baked onto the digitigrade legs, written into the GLB (Client/DigitigradeLegs.cs)
        nb = i3d_legs.bake(A1, C, orig, path, os.path.join(HERE, "..", "models", "ubc_anims.glb"))
        print(f"[i3d] {a.hero}: digitigrade legs, {nb} clips baked")
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    print(f"[i3d] {a.hero}: {tris} tris, {len(A1.data.bones)} bones, glow px {n}, {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    main()
