"""Attach separately generated accessories (skeleton library 7.3, owner decision 2026-11-28) to a rigged HD hero.

    bpyenv/bin/python accessory_attach.py -- HERO_HD.glb OUT_DIR HERO_ID ITEM.glb:SOCKET[:chain] [ITEM.glb:SOCKET[:chain]]
        [--size ITEM=METRES] [--grip ITEM=FRACTION] [--chains K] [--bones J] [--links N] [--yaw ITEM=DEGREES]
        [--hem 0..1] [--flare FRACTION] [--pitch ITEM=DEGREES] [--lift ITEM=M] [--fwd ITEM=M]

HERO_HD.glb is i3d_rig's output (UBC skeleton in T-pose, placeholder material, SB_Hero_<id>_HD_albedo.jpg [+ _glow.png]
beside it). Each ITEM.glb is a raw TRELLIS model of one accessory (artgen/prompts/accessory.txt). Writes
OUT_DIR/SB_Hero_<HERO_ID>_HD.glb + _albedo.jpg [+ _glow.png]: one mesh, one atlas (the body's albedo on the left two
thirds, up to two accessory textures stacked in the right third), so the game loads it like any other HD hero.

Sockets are RigPhysics.StandardSockets (Core/Rig/RigPhysics.cs; offsets there are glTFast model space, here converted
to Blender's: x_b = -x, y_b = -z, z_b = y):
  hand_r / hand_l   rigid on the hand. The item's long axis (as generated: upright, business end up) points forward
                    out of the fist; the grip point is --grip (fraction of the length from the bottom, default 0.2)
                    and sits in the palm. --size is the item's length (default 0.8 m).
  shield            (owner rule 2026-12-04) rigid on lowerarm_l, strapped to the OUTER forearm: its back on the back of the
                    forearm, face pointing out, its top toward the elbow. --size = largest dimension (default 0.6 m).
  shield_arm        legacy: rigid on lowerarm_l, face along the forearm (a disc on the arm). Not for shields any more.
  head_top          rigid on Head, resting on the top of the head mesh. --size = width (default 0.45 m).
  shoulder_l / _r   a layered pauldron rigid on upperarm_l / _r, generated seen from the outside of the shoulder (dome toward
                    the viewer, plates fanning down from a cap): cap on the joint, plates down the arm. --size = cap-to-plates (0.26 m).
  mantle            a ring-shaped shoulder mantle, rigid on spine_03: its opening round the neck, --size = width
                    (default 1.35 x the shoulder span), --lift ITEM=m its top above the neck joint, --fwd ITEM=m back.
  back / hip_l / hip_r  rigid on spine_03 / pelvis, touching the body surface there. --size = length (default 0.7 m).
                    back (wave R1): the item's front face is seated 1.5 cm into the back surface behind the spine; --pitch
                    and --yaw turn an item TRELLIS laid its own way first, --lift / --fwd nudge it (m, up / back).
  back:chain        cloth (capes): generated seen from behind, laid flat. Scaled from the shoulders to the knees and
                    the shoulder width, hung just off the back (pushed out of the body where they meet), and weighted
                    to K spring chains of J bones (nodes sb_<k>_<j>, k from 20 = the cape kind, the last node the tip, parented to spine_03),
                    the top band blended into spine_03. Client/SpringBones.cs finds and simulates them; the per-hero
                    numbers are Core/Kit/SpringRigs.cs.
  hip_l:hang / hip_r:hang / back:hang  a pendant on a short spring chain (Hell's Puzzle, docs/sigilbound/art/HELLS_PUZZLE.md).
                    ITEM.glb is an accessory with its OWN armature (bones keep their names and weights, e.g. hp_root >
                    hp_body > hp_plate_00..11 > hp_lid, hp_glow) whose root bone is the hanging point. N links (--links,
                    default 3) of a Chain-kind spring chain (sb_<k>_0..N, k from 64, Core/Rig/RigChains.cs) hang from
                    the socket, pushed just outside the body surface; the item's root bone is parented to the chain tip,
                    turned by --yaw (default: its front toward the outside of that hip, 45 deg forward). Iron oval links
                    are added, each bound 100% to its chain bone. The item keeps its native size (no --size). Its clips
                    stay in its own GLB (the game plays them on the same bone names).
  hand_r:lash / hand_l:lash  a chain weapon (Ysolde's flails): the handle is a rigid hand item, and --lash-links iron links of
                    --lash-pitch metres hang from its far end on a Chain-kind spring chain (sb_<k>, k from 64) under the hand.
  --along ITEM      a hand item hangs along the hand bone from its top (grip near 1: a lantern) instead of pointing forward.
Every rigid item is bound 100% to its bone, so it can never follow the legs (the fused-shell failure this replaces).
"""
import bpy, bmesh, sys, os, math, argparse
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

SOCKETS = {  # name: (bone, glTFast offset)
    "hand_r": ("hand_r", (0, 0, 0)), "hand_l": ("hand_l", (0, 0, 0)), "back": ("spine_03", (0, 0.05, -0.16)),
    "hip_l": ("pelvis", (-0.17, 0, 0)), "hip_r": ("pelvis", (0.17, 0, 0)), "shield_arm": ("lowerarm_l", (0, 0.12, 0)), "shield": ("lowerarm_l", (0, 0, 0)),
    "head_top": ("Head", (0, 0.2, 0)), "mantle": ("spine_03", (0, 0, 0)),
    "fist_r": ("hand_r", (0, 0, 0)), "fist_l": ("hand_l", (0, 0, 0)),
    "shoulder_l": ("upperarm_l", (0, 0, 0)), "shoulder_r": ("upperarm_r", (0, 0, 0)),
}
HAND_TOP = {}   # socket -> (x, y) offset in metres of the last hand item's tip from its grip axis
DEFAULT_SIZE = {"hand_r": 0.8, "hand_l": 0.8, "shield_arm": 0.6, "shield": 0.6, "head_top": 0.45, "mantle": 1.0, "back": 0.7, "hip_l": 0.7, "hip_r": 0.7, "fist_r": 0.16, "fist_l": 0.16, "shoulder_l": 0.26, "shoulder_r": 0.26}
MAX_TRIS = {"chain": 10 ** 9, "rigid": 3500}   # cloth is resampled as a grid sheet (cloth_shell), so sample the full mesh


def b_off(o): return Vector((-o[0], -o[2], o[1]))


def args():
    argv = sys.argv[sys.argv.index("--") + 1:]
    ap = argparse.ArgumentParser()
    ap.add_argument("hero_glb"); ap.add_argument("out"); ap.add_argument("hero_id"); ap.add_argument("items", nargs="*")   # none: a hero with only a built part (skirt, tail)
    ap.add_argument("--size", action="append", default=[]); ap.add_argument("--grip", action="append", default=[])
    ap.add_argument("--hem", type=float, default=0.0, help="cape hem: 0 = knee, 1 = ankle")
    ap.add_argument("--planar", action="append", default=[], help="ITEM=IMAGE: map a chain cape's sheet straight onto its painted image (no TRELLIS atlas, holes filled)")
    ap.add_argument("--planar-flip", action="append", default=[], help="ITEM: mirror the --planar image left-right")
    ap.add_argument("--flare", type=float, default=0.0, help="cape hem width added, as a fraction of the shoulder width")
    ap.add_argument("--chains", type=int, default=6); ap.add_argument("--bones", type=int, default=6)   # 2026-12-07: 4 bones (about 30 cm each) bent at 3 points, so Ulfgar's and Stormbearer's capes swung as one rigid plank in the real builds (gear review); 6 x 6 gives about 15 cm segments
    ap.add_argument("--chain-clear", type=float, default=0.07, help="chain cape: metres from the back surface to each joint below the band (outside the body colliders at rest)")
    ap.add_argument("--cape-band", type=float, default=0.08, help="chain cape: metres at its top held by spine_03 and the clavicles, not the chain roots (a shoulder band that stays on the shoulders), faded out over the next 6 cm")
    ap.add_argument("--links", type=int, default=3); ap.add_argument("--yaw", action="append", default=[])
    ap.add_argument("--pitch", action="append", default=[], help="ITEM=DEGREES rigid item: turned about X (after import, before --yaw)")
    ap.add_argument("--shield-out", action="append", default=[], help="ITEM=X,Y,Z shield socket: the bind-pose direction its face points (Blender coords), e.g. from models/_shield_out.mjs")
    ap.add_argument("--shield-roll", type=float, default=0.0, help="shield socket: turn the outer side about the forearm (degrees)")
    ap.add_argument("--bone", action="append", default=[], help="ITEM=BONE rigid item: bind to this bone instead of the socket's")
    ap.add_argument("--lash-at", type=float, default=-1.0, help=":lash chain: start this fraction of the item's length back from its far end (under the shaft) instead of at the far end")
    ap.add_argument("--lash-links", type=int, default=10, help=":lash chain: number of links (one spring bone each)")
    ap.add_argument("--lash-pitch", type=float, default=0.055, help=":lash chain: length of one link in metres")
    ap.add_argument("--tris", action="append", default=[], help="ITEM=N triangle cap for a rigid item (default 3500)")
    ap.add_argument("--tail", default="", help="procedural tail on a Tail-kind chain sb_30_*: R,G,B skin colour, e.g. 170,40,45")
    ap.add_argument("--skirt-enclose", type=float, default=0.0, help="m: rings at or below this height grow until the ellipse holds every body point at their height (from regen-a, Kaelith; Juno 2026-12-05: her calf and boot showed through the skirt back while she stood)")
    ap.add_argument("--cloth-grid", action="append", default=[], help="ITEM=NXxNZ: the rebuilt cape sheet's grid (default 44x76, about 11.6k triangles with its inside; Stormbearer 2026-12-05: a plain cape at 22x38 kept him in his triangle band)")
    ap.add_argument("--skirt", default="", help="procedural robe skirt textured with this swatch image (add_skirt)")
    ap.add_argument("--skirt-top", type=float, default=1.0); ap.add_argument("--skirt-hem", type=float, default=0.45)
    ap.add_argument("--skirt-tint", default="", help="R,G,B: scale the swatch so its cloth matches this colour (the body's cloth)")
    ap.add_argument("--skirt-edge", default="", help="R,G,B: a 2.5 cm trim of this colour down both edges of the front slit")
    ap.add_argument("--skirt-trim", default="", help="R,G,B: with --skirt-tint, paint the swatch's bottom trim pattern this colour (gold)")
    ap.add_argument("--skirt-gap", type=float, default=50.0); ap.add_argument("--skirt-back", type=float, default=0.0, help="m: cap on the body depth behind the spine that the skirt wraps (Azura: long hair down her back was measured as body, and the waist ring stood 12 cm off her lower back like a bustle; 0 = no cap)"); ap.add_argument("--skirt-tuck", type=float, default=0.0, help="m: the top ring sits this far INSIDE the body (Azura: the top rim read as a shelf at the waist; 0 = 2.5 cm clear)"); ap.add_argument("--skirt-k", type=int, default=8); ap.add_argument("--skirt-j", type=int, default=3)
    ap.add_argument("--yoke-seat", action="store_true", help="chain cape: its top band is drawn in onto the back and shoulders (1.2 cm off), fading out 30 cm down")
    ap.add_argument("--pauldrons", default="", help="procedural layered shoulder pauldrons grown from the body's shoulder surface, textured with this swatch image (add_pauldrons)")
    ap.add_argument("--pauldron-rim", default="92,100,128", help="R,G,B of the plates' rim walls")
    ap.add_argument("--skirt-side", type=float, default=0.0, help="m: cap on the body half width the skirt wraps (a pouch or sash knot on one hip)")
    ap.add_argument("--skirt-vent", type=float, default=0.0, help="degrees: a split at the centre back; the skirt becomes two panels (coat tails)")
    ap.add_argument("--skirt-clear", type=float, default=0.05, help="m: clearance added from waist to hem (0.05 = a robe; coat tails hang closer)")
    ap.add_argument("--skirt-round", type=float, default=0.0, help="m: the hem rises by this much at each open edge (rounded panel corners)")
    ap.add_argument("--skirt-points", default="", help="N,M: the hem ends in N points round the skirt, each M metres deep (Morwenna's feather skirt)")
    ap.add_argument("--hook", default="", help="hand bone (hand_r / hand_l): replace a generated hook hand's strap with a steel socket and an open swept hook built in code (add_hook)")
    ap.add_argument("--hook-cut", type=float, default=0.025, help="m along the arm from the wrist: hand faces past this are the generated hook and are cut off")
    ap.add_argument("--hook-size", type=float, default=0.058, help="m: radius of the hook's curve")
    ap.add_argument("--skirt-flare", type=float, default=1.25, help="the hem ring is at least this times the top ring (1 = no kick: coat tails)")
    ap.add_argument("--tail-under", action="store_true", help="the tail hangs close behind the legs to below a cape's hem before it curls back")
    ap.add_argument("--tail-len", type=float, default=0.95); ap.add_argument("--tail-bones", type=int, default=6)
    ap.add_argument("--lift", action="append", default=[], help="ITEM=M mantle: its top above the neck joint (default 0.03)")
    ap.add_argument("--skirt-thigh", type=float, default=0.0, help="0..1: share of its own side's thigh in the skirt's weights (0 = hips and springs only)")
    ap.add_argument("--slim", action="append", default=[], help="ITEM=F hand items: the haft F times as thick where the fist holds it")
    ap.add_argument("--drape", type=float, default=0.0, help="m: a cape's cloth leans back by this toward its hem, to clear a built skirt")
    ap.add_argument("--side", action="append", default=[], help="ITEM=M a rigid item moved along +X (the hero's left) by M (Solenne's shield rides behind her right shoulder: negative)")
    ap.add_argument("--fwd", action="append", default=[], help="ITEM=M mantle: moved along -Y (Blender front) by -M; positive = back")
    ap.add_argument("--aim", action="append", default=[], help="ITEM=OUT,DOWN degrees: a hand item points forward by default; turn its tip OUT to the hero's side of that hand and DOWN toward the floor (Odo's club, 2026-12-05: pointed straight ahead it lay across his belly once the idle turned his fists inward)")
    ap.add_argument("--along", action="append", default=[], help="ITEM hand_r/hand_l: hang the item along the hand bone (its top in the palm, the rest below the fist when the arm hangs: a lantern) instead of pointing it forward out of the fist")
    ap.add_argument("--tint", action="append", default=[], help="ITEM=R,G,B rigid item: keep its texture's shading, take this colour (median) - the body armour's own colour, measured from the body texels")
    ap.add_argument("--rev", action="append", default=[], help="ITEM shoulder_l/_r: the pauldron's cap is the other end of its long axis (the geometric guess was wrong)")
    a = ap.parse_args(argv)
    kv = lambda lst: {k: float(v) for k, v in (x.split("=") for x in lst)}
    a.slim = kv(a.slim); a.size, a.grip, a.yaw, a.tris, a.lift, a.fwd, a.side, a.pitch = kv(a.size), kv(a.grip), kv(a.yaw), kv(a.tris), kv(a.lift), kv(a.fwd), kv(a.side), kv(a.pitch)
    a.aim = {s.split("=")[0]: tuple(float(x) for x in s.split("=")[1].split(",")) for s in a.aim}
    a.tint = {k_: tuple(float(x) for x in v_.split(",")) for k_, v_ in (t.split("=", 1) for t in a.tint)}
    a.along = set(a.along); a.bone = dict(x.split("=") for x in a.bone); a.shield_out = dict(x.split("=") for x in a.shield_out)
    a.planar = dict(x.split("=", 1) for x in a.planar); a.planar_flip = set(a.planar_flip)
    return a


def import_glb(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def item_mesh(path, max_tris):
    new = import_glb(path)
    ms = [o for o in new if o.type == "MESH"]
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for e in new:
        if e != o and e.name in bpy.data.objects: bpy.data.objects.remove(e, do_unlink=True)
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    # drop small floating islands (TRELLIS crumbs)
    bm.verts.ensure_lookup_table(); seen = set(); isl = []
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; seen.add(v.index); cur = []
        while st:
            u = st.pop(); cur.append(u)
            for e in u.link_edges:
                w = e.other_vert(u)
                if w.index not in seen: seen.add(w.index); st.append(w)
        isl.append(cur)
    isl.sort(key=len, reverse=True)
    kill = [v for c in isl[1:] if len(c) < 0.02 * len(isl[0]) for v in c]
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    bm.to_mesh(o.data); bm.free()
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if tris > max_tris:
        m = o.modifiers.new("dec", "DECIMATE"); m.ratio = max_tris / tris
        bpy.ops.object.modifier_apply(modifier=m.name)
    img = None
    for mat in o.data.materials:
        if mat and mat.use_nodes:
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image and any(l.to_socket.name == "Base Color" for l in n.outputs[0].links):
                    img = n.image
    return o, img


def hang_item(path):
    """An accessory GLB with its own armature: returns the skinned mesh (unparented, groups kept), its base colour and
    emissive images, and its bones as (name, head, tail, z axis, parent, deform) in Blender world space."""
    new = import_glb(path)
    iarm = next(o for o in new if o.type == "ARMATURE")
    # skinned meshes only: the glTF importer also adds an "Icosphere" bone-display shape for every armature
    ms = [o for o in new if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)]
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    for m in list(o.modifiers): o.modifiers.remove(m)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    aw = iarm.matrix_world
    bones = [(b.name, aw @ b.head_local, aw @ b.tail_local, (aw.to_3x3() @ b.matrix_local.to_3x3().col[2]).normalized(),
              b.parent.name if b.parent else None, b.use_deform) for b in iarm.data.bones]
    img = gimg = None
    for mat in o.data.materials:
        if mat and mat.use_nodes:
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    socks = [l.to_socket.name for l in n.outputs[0].links]
                    if "Base Color" in socks: img = n.image
                    if any(x.startswith("Emissi") for x in socks): gimg = n.image
    for e in new:
        if e != o and e.name in bpy.data.objects: bpy.data.objects.remove(e, do_unlink=True)
    return o, img, gimg, bones


def oval_links(n, pitch, top, rmaj, rmin, stretch=1.7, seg=12, sid=6, axis=Vector((0, 0, -1))):
    """n interlocking oval links hanging from `top` along `axis` (link j spans j*pitch .. (j+1)*pitch, every second
    one turned 90 deg). Returns [(verts, faces)] per link, in world space."""
    out = []
    for j in range(n):
        al = Vector((0, 0, -1)).rotation_difference(axis).to_matrix()
        c = top + axis * ((j + 0.5) * pitch); rot = al @ Matrix.Rotation(math.pi / 2 * (j % 2), 3, "Z")
        vs, fs = [], []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            for k in range(sid):
                b = 2 * math.pi * k / sid
                r = rmaj + rmin * math.cos(b)
                vs.append(c + rot @ Vector((r * math.cos(t), rmin * math.sin(b), r * math.sin(t) * stretch)))
        for i in range(seg):
            for k in range(sid):
                fs.append((i * sid + k, ((i + 1) % seg) * sid + k, ((i + 1) % seg) * sid + (k + 1) % sid, i * sid + (k + 1) % sid))
        out.append((vs, fs))
    return out


def cloth_shell(o, thick=0.0, nx=44, nz=76, cliff=0.06, relax=3, planar=False):
    """Image-to-3D models a cape as worn by an invented mannequin (pilot 2026-11-28: a whole torso and legs inside, and
    bits of it survive any face-culling rule). So the cape is rebuilt as a sheet: its outer side is the one that looks
    like a smooth surface from outside (lowest spread of first-hit depth); an nx x nz grid of rays from that side
    samples the first outward-facing hit (depth + texture UV), and a fresh grid mesh is built from the hits. Only what
    shows from behind survives; folds stay as soft relief (`relax` passes on depth; quads across a depth step over
    `cliff` are dropped). The inside is that sheet again, flipped and `thick`/5 in (default 0: the same positions, so the
    two sides can never poke through each other; the hero shader culls back faces, so exactly one side draws), flagged
    `inner` so the texture step paints it plain. Ends with the outer side at +Y."""
    from mathutils.geometry import barycentric_transform
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.faces.ensure_lookup_table()
    uvl = bm.loops.layers.uv.active
    bvh = BVHTree.FromBMesh(bm)
    P = [v.co for v in bm.verts]; lo = Vector([min(p[i] for p in P) for i in range(3)]); hi = Vector([max(p[i] for p in P) for i in range(3)])
    def spread(sign):
        ys = []
        for i in range(24):
            for j in range(24):
                x = lo.x + (hi.x - lo.x) * (0.2 + 0.6 * i / 23); z = lo.z + (hi.z - lo.z) * (0.2 + 0.6 * j / 23)
                h = bvh.ray_cast(Vector((x, (hi.y + 1) if sign > 0 else (lo.y - 1), z)), Vector((0, -sign, 0)))
                if h[0] is not None: ys.append(h[0].y)
        if len(ys) < 10: return 9.0
        m = sum(ys) / len(ys); return (sum((y - m) ** 2 for y in ys) / len(ys)) ** 0.5
    side = 1 if spread(1) <= spread(-1) else -1
    grid = {}
    for i in range(nx + 1):
        for j in range(nz + 1):
            x = lo.x + (hi.x - lo.x) * i / nx; z = lo.z + (hi.z - lo.z) * j / nz
            org = Vector((x, (hi.y + 1) if side > 0 else (lo.y - 1), z)); dr = Vector((0, -side, 0))
            for _ in range(4):   # skip hits on inward-facing surfaces (inner layer seen through a gap)
                h = bvh.ray_cast(org, dr)
                if h[0] is None: break
                if h[1].y * side > 0.05:
                    f = bm.faces[h[2]]; tri = [l.vert.co for l in f.loops]; uvs = [l[uvl].uv.to_3d() for l in f.loops]
                    uv = barycentric_transform(h[0], *tri, *uvs)
                    grid[(i, j)] = (h[0].copy(), (uv.x, uv.y)); break
                org = h[0] + dr * 1e-3
    bm.free()
    if planar: cliff = max(cliff, 0.25)   # a fold's depth step does not cut the sheet: holes there show as see-through spots
    if planar:
        # holes in the generated cloth (gaps the rays fell through: the "see-through corners") are filled from the
        # neighbours, so the sheet is whole inside its outline; UVs are the grid's own (i/nx, j/nz), mapped onto the
        # painted cape image later (--planar), so no texture seams cross the sheet
        nfill = 0
        # a gap with sheet on both sides along a row or a column (searching up to 8 cells) is inside the outline
        def between(i, j):
            for di, dj in ((1, 0), (0, 1)):
                a_ = next((grid[(i - di * s_, j - dj * s_)] for s_ in range(1, 9) if (i - di * s_, j - dj * s_) in grid), None)
                b_ = next((grid[(i + di * s_, j + dj * s_)] for s_ in range(1, 9) if (i + di * s_, j + dj * s_) in grid), None)
                if a_ and b_: return [a_, b_]
            return None
        for _ in range(20):
            add = {}
            for i in range(nx + 1):
                for j in range(nz + 1):
                    if (i, j) in grid: continue
                    ns = [grid[k] for k in ((i - 1, j), (i + 1, j), (i, j - 1), (i, j + 1)) if k in grid]
                    if len(ns) < 3: ns = between(i, j) or ns
                    if len(ns) >= 2 and (len(ns) >= 3 or between(i, j)):
                        x = lo.x + (hi.x - lo.x) * i / nx; z = lo.z + (hi.z - lo.z) * j / nz
                        add[(i, j)] = (Vector((x, sum(n[0].y for n in ns) / len(ns), z)), (0.0, 0.0))
            if not add: break
            grid.update(add); nfill += len(add)
        # rows: everything between a row's outermost cloth cells is cloth (closes holes and notches near the side
        # edges, where the generated hem was ragged)
        for j in range(nz + 1):
            row = [i for i in range(nx + 1) if (i, j) in grid]
            if len(row) < 2: continue
            for i in range(row[0] + 1, row[-1]):
                if (i, j) in grid: continue
                l_ = max(k for k in row if k < i); r_ = min(k for k in row if k > i); t_ = (i - l_) / (r_ - l_)
                y = grid[(l_, j)][0].y * (1 - t_) + grid[(r_, j)][0].y * t_
                grid[(i, j)] = (Vector((lo.x + (hi.x - lo.x) * i / nx, y, lo.z + (hi.z - lo.z) * j / nz)), (0.0, 0.0)); nfill += 1
        for (i, j), (co, uv) in list(grid.items()): grid[(i, j)] = (co, (i / nx, j / nz))
        print(f"[acc] cloth: planar UVs, {nfill} grid points filled inside the outline (gaps and row notches)")
    # soften the relief (depth only, UVs stay): steep walls between grid rows show their inside from the battle camera's
    # angle as dark specks and jagged spikes along the edges (pilot review 2026-11-29)
    for _ in range(relax):
        ny = {}
        for (i, j), (co, uv) in grid.items():
            ns = [grid[k][0].y for k in ((i - 1, j), (i + 1, j), (i, j - 1), (i, j + 1)) if k in grid and abs(grid[k][0].y - co.y) < cliff]
            if ns: ny[(i, j)] = 0.5 * co.y + 0.5 * sum(ns) / len(ns)
        for k, y in ny.items(): grid[k][0].y = y
    nb = bmesh.new(); ul = nb.loops.layers.uv.new("UVMap"); vid = {}
    for k, (co, uv) in grid.items(): vid[k] = nb.verts.new(co)
    nquads = nseam = 0
    for i in range(nx):
        for j in range(nz):
            ks = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            if not all(k in vid for k in ks): continue
            if max(grid[k][0].y for k in ks) - min(grid[k][0].y for k in ks) > cliff: continue   # a cliff: two layers
            vs = [vid[k] for k in ks] if side < 0 else [vid[k] for k in reversed(ks)]
            f = nb.faces.new(vs); nquads += 1
            uvs = [grid[k][1] for k in ks]
            if not planar and max(abs(p[0] - q[0]) + abs(p[1] - q[1]) for p in uvs for q in uvs) > 0.03:
                # the corners hit different texture islands: interpolating between them paints the atlas gap (dark
                # padding, other islands) across the quad, the dark zigzags at the cape's edges. One corner's texel
                # (the one nearest the others) for the whole quad instead
                best = min(uvs, key=lambda p: sum(abs(p[0] - q[0]) + abs(p[1] - q[1]) for q in uvs))
                for l in f.loops: l[ul].uv = best
                nseam += 1
                continue
            for l in f.loops:
                k = next(k for k in ks if vid[k] == l.vert); l[ul].uv = grid[k][1]
    nb.verts.ensure_lookup_table()
    bmesh.ops.delete(nb, geom=[v for v in nb.verts if not v.link_faces], context="VERTS")
    # the grid's outline is a staircase: relax the boundary loop in x/z (UVs follow), a few passes
    for _ in range(4):
        bnd = [v for v in nb.verts if v.is_boundary]
        new = {}
        for v in bnd:
            nbr = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
            if len(nbr) == 2:
                m = (nbr[0].co + nbr[1].co) / 2; new[v] = Vector((v.co.x + (m.x - v.co.x) * 0.6, v.co.y, v.co.z + (m.z - v.co.z) * 0.6))
        for v, c in new.items(): v.co = c
    nb.normal_update()
    # inside: flipped copy
    n_out = len(nb.faces)
    dup = bmesh.ops.duplicate(nb, geom=list(nb.faces) + list(nb.verts) + list(nb.edges))
    bmesh.ops.reverse_faces(nb, faces=[g for g in dup["geom"] if isinstance(g, bmesh.types.BMFace)])
    bmesh.ops.translate(nb, verts=[g for g in dup["geom"] if isinstance(g, bmesh.types.BMVert)], vec=Vector((0, -side * thick * 0.2, 0)))
    mats = list(o.data.materials)
    me = bpy.data.meshes.new(o.data.name + "_sheet"); nb.to_mesh(me); nb.free()
    for m in mats: me.materials.append(m)
    o.data = me
    o.data.attributes.new("inner", "BOOLEAN", "FACE")
    for i, val in enumerate(o.data.attributes["inner"].data): val.value = i >= n_out
    if side < 0:
        o.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
    print(f"[acc] cloth: outer side {'+Y' if side > 0 else '-Y'} as generated, rebuilt as a {nx}x{nz} sheet: {n_out} quads outside + inside, {nseam} across texture seams")
    return side


def add_lash(a, o, arm, bname, key, groups, head):
    """A chain hanging from the far end of a rigid hand item (o, already placed in world space and bound to bname):
    a.lash_links oval iron links of a.lash_pitch, one per bone of a Chain-kind spring chain sb_<k>_0..N (k from 64,
    Core/Rig/RigChains.cs: collides with the hips, thighs and ground), the chain's root parented to the hand bone.
    Each link is bound 100% to its bone; its UVs come from the item's own faces nearest the tip (the same iron)."""
    N, PITCH = a.lash_links, a.lash_pitch
    RMAJ, RMIN = PITCH * 0.29, PITCH * 0.09
    palm = head(bname)
    P = [v.co.copy() for v in o.data.vertices]
    tip = max(P, key=lambda p: (p - palm).length)
    if a.lash_at >= 0:
        # --lash-at F (Pike's boat-hook, 2026-12-05: the portrait's chain hangs from the collar under the point, not from the
        # point): the chain starts F of the way from the item's far end back toward its other end, under the shaft
        butt = max(P, key=lambda p: (p - tip).length); ax_ = (butt - tip).normalized(); L_ = (butt - tip).length
        sl = [p for p in P if abs((p - tip).dot(ax_) - a.lash_at * L_) < 0.02] or [tip]
        tip = min(sl, key=lambda p: p.z).copy()
    axis = Vector((0, 0, -1))
    ruv = o.data.uv_layers.active
    near = set(sorted(range(len(P)), key=lambda i: (P[i] - tip).length)[:40])
    pool = [ruv.data[li].uv.copy() for p in o.data.polygons for li in p.loop_indices if o.data.loops[li].vertex_index in near] or [Vector((0.9, 0.9))]
    base = max([64] + [int(b.name.split("_")[1]) + 1 for b in arm.data.bones if b.name.startswith("sb_") and b.name.count("_") == 2 and int(b.name.split("_")[1]) >= 64])
    bm = bmesh.new(); bm.from_mesh(o.data); uvb = bm.loops.layers.uv.active
    n0 = len(bm.verts)
    for j, (vs, fs) in enumerate(oval_links(N, PITCH, tip, RMAJ, RMIN, seg=8, sid=4, axis=axis)):
        bv = [bm.verts.new(v) for v in vs]
        groups[f"sb_{base}_{j}"] = [(n0 + i, 1.0) for i in range(len(bv))]
        n0 += len(bv)
        for q, f in enumerate(fs):
            face = bm.faces.new([bv[i] for i in f])
            for t_, l in enumerate(face.loops): l[uvb].uv = pool[(q * 4 + t_) % len(pool)]
    bm.normal_update(); bm.to_mesh(o.data); bm.free()
    mw = arm.matrix_world
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones; inv = mw.inverted(); names = []
    for j in range(N + 1):
        nm = f"sb_{base}_{j}"; b = eb.new(nm)
        h = tip + axis * (j * PITCH); t = h + axis * (PITCH if j < N else PITCH * 0.5)
        b.head, b.tail = inv @ h, inv @ t
        b.parent = eb[bname] if j == 0 else eb[names[-1]]
        b.use_connect = j > 0; b.use_deform = j < N
        names.append(nm)
    bpy.ops.object.mode_set(mode="OBJECT")
    print(f"[acc] {key}: lash of {N} links ({N * PITCH:.2f} m) on chain sb_{base}_0..{N} from the item's tip {tuple(round(x, 3) for x in tip)}, root on {bname}")


def verts_w(o): return [o.matrix_world @ v.co for v in o.data.vertices]


def bbox(pts):
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])


def add_tail(a, arm, body, atlas, rect, AW, H, uv_name, head, BP):
    """A procedural tail (tapered tube with a flat spade tip) on one Tail-kind spring chain sb_30_0..N under the pelvis.
    Image-to-3D tails come fused to a leg or as an unreadable S-curve (CTD playbook: 'Tail glued to a leg'); a built
    tail on its own chain swings free and never carries leg weights (Ashmira, 2026-12-02)."""
    from PIL import Image, ImageDraw
    rgb = tuple(int(x) for x in a.tail.split(",")); N = a.tail_bones; L = a.tail_len
    pz = head("pelvis").z
    band = [p for p in BP if abs(p.x) < 0.06 and pz - 0.12 < p.z < pz + 0.02 and p.y > 0]
    anc = Vector((0.0, (max(p.y for p in band) if band else 0.12) - 0.01, pz - 0.06))
    ctrl = [Vector(c) for c in ((0, 0, 0), (0, 0.10, -0.06), (0.02, 0.20, -0.22), (0.06, 0.27, -0.42),
                                (0.13, 0.30, -0.60), (0.22, 0.29, -0.72))]
    if a.tail_under:
        # under a cape (Ashmira, real-build review 2026-12-05: the tail's sweep 30 cm back ran through the cape, which showed
        # a red slit with the tail poking out): it drops close behind the legs to below the hem, then curls back and out
        # and behind her left leg, not the gap between the thighs (from the front it showed as a red stripe to the floor)
        ctrl = [Vector(c) for c in ((0, 0, 0), (0.04, 0.045, -0.09), (0.08, 0.06, -0.28), (0.09, 0.08, -0.50),
                                    (0.13, 0.15, -0.66), (0.21, 0.24, -0.76))]
    # resample the control polyline by arc length to L
    seg = [(ctrl[i + 1] - ctrl[i]).length for i in range(len(ctrl) - 1)]; tot = sum(seg); k = L / tot
    def at(s):   # s in 0..1 of the length
        d = s * tot
        for i, ln in enumerate(seg):
            if d <= ln or i == len(seg) - 1:
                return anc + (ctrl[i] + (ctrl[i + 1] - ctrl[i]) * min(1.0, d / ln)) * k
            d -= ln
    RINGS, SIDES = N * 6, 8
    pts = [at(i / RINGS) for i in range(RINGS + 1)]
    # texture cell: skin colour, lighter along the top of the tube, a little darker toward the tip
    sx0, sy0, sw = rect; img = Image.new("RGB", (sw, sw)); dr = ImageDraw.Draw(img)
    for y in range(sw):
        f = 1.0 - 0.18 * y / sw
        for x in range(sw):
            sh = 0.78 + 0.32 * math.cos((x / sw) * 2 * math.pi)
            img.putpixel((x, y), tuple(min(255, int(c * f * sh)) for c in rgb))
    atlas.paste(img, (sx0, sy0))
    def uv(u, v): return ((sx0 + (0.02 + 0.96 * u) * sw) / AW, 1 - (sy0 + (0.02 + 0.96 * v) * sw) / H)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new(uv_name); ring_v = []; tpar = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, RINGS)] - pts[max(i - 1, 0)]).normalized()
        n1 = t.cross(Vector((1, 0, 0))).normalized(); n2 = t.cross(n1).normalized()
        r = 0.028 + (0.015 - 0.028) * (i / RINGS) ** 0.8   # 1.5 cm at the tip (at 0.9 cm it thinned to nothing on the hero page and the spade read as a detached diamond)
        ring_v.append([bm.verts.new(p + (n1 * math.cos(2 * math.pi * s / SIDES) + n2 * math.sin(2 * math.pi * s / SIDES)) * r) for s in range(SIDES)])
        tpar.append(i / RINGS)
    for i in range(RINGS):
        for s in range(SIDES):
            q = [ring_v[i][s], ring_v[i][(s + 1) % SIDES], ring_v[i + 1][(s + 1) % SIDES], ring_v[i + 1][s]]
            f = bm.faces.new(q)
            for li, (uu, vv) in zip(f.loops, ((s / SIDES, i / RINGS), ((s + 1) / SIDES, i / RINGS), ((s + 1) / SIDES, (i + 1) / RINGS), (s / SIDES, (i + 1) / RINGS))):
                li[uvl].uv = uv(uu, vv)
    # cap at the root, both sides and in the tail's own colour: seen from the front between the thighs the root sits
    # outside the body, and a one-sided cap without UVs showed as a grey "plug" (the background through the culled face)
    f = bm.faces.new(ring_v[0][::-1])
    for li in f.loops: li[uvl].uv = uv(0.5, 0.02)
    cap2 = [bm.verts.new(v.co.copy()) for v in ring_v[0]]; f = bm.faces.new(cap2)
    for li in f.loops: li[uvl].uv = uv(0.5, 0.02)
    ring_v.append(cap2); tpar.append(0.0)
    # tip: the last ring closed with a short cone (the open end showed as a see-through speck behind the spade)
    tdir = (pts[-1] - pts[-2]).normalized(); apex = bm.verts.new(pts[-1] + tdir * 0.012)
    for s in range(SIDES):
        f = bm.faces.new([ring_v[RINGS][s], ring_v[RINGS][(s + 1) % SIDES], apex])
        for li in f.loops: li[uvl].uv = uv(0.5, 0.98)
    ring_v.append([apex]); tpar.append(1.0)
    # spade: a flat diamond along the tip direction, plane facing sideways, both faces (the shader culls back faces)
    tip, td = pts[-1], (pts[-1] - pts[-3]).normalized(); side = td.cross(Vector((0, 0, 1))).normalized()
    if side.length < 0.5: side = Vector((1, 0, 0))
    wv = td.cross(side).normalized()
    sp = [tip - td * 0.01, tip + td * 0.035 + wv * 0.042, tip + td * 0.10, tip + td * 0.035 - wv * 0.042]
    plates = []
    for off in (side * 0.006, -side * 0.006):
        vs = [bm.verts.new(p + off) for p in sp]; f = bm.faces.new(vs if off.dot(side) > 0 else vs[::-1])
        for li in f.loops: li[uvl].uv = uv(0.0, 0.97)
        ring_v.append(vs); tpar += [1.0] * 4; plates.append(vs)
    # rim between the two plates: the open edge showed as a see-through line at an angle
    pa_, pb_ = plates
    for e_ in range(4):   # not k: at() below still reads k, the curve's scale (as k, the chain bones came out 3x too long)
        q = [pa_[e_], pb_[e_], pb_[(e_ + 1) % 4], pa_[(e_ + 1) % 4]]
        c = sum((v.co for v in q), Vector()) / 4; nq = (q[1].co - q[0].co).cross(q[3].co - q[0].co)
        if nq.dot(c - (tip + td * 0.035)) < 0: q = q[::-1]
        f = bm.faces.new(q)
        for li in f.loops: li[uvl].uv = uv(0.0, 0.97)
    bm.normal_update()
    me = bpy.data.meshes.new("tail"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("tail", me); bpy.context.scene.collection.objects.link(o)
    # chain bones along the curve
    mw = arm.matrix_world; inv = mw.inverted()
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); eb = arm.data.edit_bones; names = []
    for j in range(N + 1):
        nm = f"sb_30_{j}"; b = eb.new(nm); h = at(j / N); t_ = at((j + 1) / N) if j < N else h + td * 0.1
        b.head, b.tail = inv @ h, inv @ t_; b.parent = eb["pelvis"] if j == 0 else eb[names[-1]]
        b.use_connect = j > 0; b.use_deform = j < N; names.append(nm)
    bpy.ops.object.mode_set(mode="OBJECT")
    # weights: tent along the chain, the first 5 cm blended into the pelvis
    groups = {}
    flat = [v for ring in ring_v for v in ring]
    for vi, v in enumerate(o.data.vertices):
        nr = (RINGS + 1) * SIDES   # tube rings, then the second root cap (SIDES verts, root weights), then the spade
        s = tpar[vi // SIDES] if vi < nr else (0.0 if vi < nr + SIDES else 1.0)
        g = min(max(s * N - 0.5, 0), N - 1); j0 = min(int(g), N - 2); f = g - j0
        w = {names[j0]: 1 - f, names[j0 + 1]: f}
        pel = max(0.0, 1 - s * L / 0.05)
        if pel > 0: w = {n: x * (1 - pel) for n, x in w.items()}; w["pelvis"] = pel
        for n, x in w.items():
            if x > 0: groups.setdefault(n, []).append((v.index, x))
    for n, lst in groups.items():
        vg = o.vertex_groups.new(name=n)
        for i, x in lst: vg.add([i], x, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); body.select_set(True)
    bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
    print(f"[acc] tail: procedural, {L:.2f} m on chain sb_30_0..{N} under the pelvis, anchor {tuple(round(x, 3) for x in anc)}, colour {rgb}")


def add_pauldrons(a, arm, body, atlas, rect, AW, H, uv_name, head):
    """Layered shoulder pauldrons grown from the body's own shoulder surface (Maelis, regen-b 2026-12-05). A generated
    pauldron part failed four reviews: rigid on the arm it slid off the shoulder, split to the clavicle it hooped clear of a
    lowered arm, and seated by measurement it still left a sliver of background under its rim. Here each plate is a copy of
    the body's faces over the shoulder (so it carries the body's own skin weights and can neither gap nor slide), cut to
    straight edges across the arm, pushed out along the surface normals (the top plate furthest, each lower plate tucked
    under the one above) and closed down to the surface with a pale rim wall. Textured with the --pauldrons swatch."""
    import bmesh
    from PIL import Image
    sx0, sy0, sw = rect
    sim = Image.open(a.pauldrons).convert("RGB")
    cell = Image.new("RGB", (sw, sw)); top = int(sw * 0.8)
    tile = sim.resize((max(1, sw // 2), top))
    for k in range(2): cell.paste(tile, (k * (sw // 2), 0))
    rim = tuple(int(x) for x in a.pauldron_rim.split(","))
    cell.paste(Image.new("RGB", (sw, sw - top), rim), (0, top))
    atlas.paste(cell, (sx0, sy0))
    def uv(u, v): return ((sx0 + (0.02 + 0.96 * u) * sw) / AW, 1 - (sy0 + (0.02 + 0.96 * v) * sw) / H)
    M = body.matrix_world; Mi = M.inverted(); R3 = Mi.to_3x3()
    bm = bmesh.new(); bm.from_mesh(body.data); uvl = bm.loops.layers.uv[uv_name]
    pl = bm.faces.layers.int.new("sb_plate"); bm.faces.ensure_lookup_table()
    orig = list(bm.faces)
    dl = bm.verts.layers.deform.verify(); gname = {g.index: g.name for g in body.vertex_groups}
    def dom(v):
        w = v[dl]
        return gname.get(max(w.keys(), key=lambda k: w[k]), "") if len(w) else ""
    BAD = ("lowerarm", "hand", "Head", "neck", "sb_", "thumb", "index", "middle", "ring", "pinky")
    made = 0
    for si, sfx in enumerate(("_l", "_r")):
        if "upperarm" + sfx not in arm.data.bones: continue
        ua, la = head("upperarm" + sfx), head("lowerarm" + sfx); A = (la - ua).normalized()
        O = Vector((0, 0, 1)); O = (O - A * O.dot(A)).normalized(); S = A.cross(O); sgn = 1.0 if ua.x > 0 else -1.0
        # plates sized to the upper arm (Maelis's is 13 cm joint to joint: fixed 18 cm plates ran onto his forearm fins)
        ob = min(0.18, 0.62 * (la - ua).length)
        PLATES = ((-0.115, 0.28 * ob, 0.034), (0.0, 0.66 * ob, 0.024), (0.42 * ob, ob, 0.014))   # (from, to along the arm from the joint, lift) in metres
        D0, D1 = PLATES[0][0], PLATES[-1][1]
        for j, (d0, d1, lift) in enumerate(PLATES):
            pid = si * 10 + j + 1; sel = []
            for f in orig:
                c = M @ f.calc_center_median(); d = (c - ua).dot(A)
                if d < d0 - 0.04 or d > d1 + 0.04: continue
                r = (c - ua) - A * d
                if r.length > 0.17 or r.dot(O) < -0.05 or c.x * sgn < abs(ua.x) - 0.14 or c.z > ua.z + 0.11: continue
                if (M.to_3x3() @ f.normal).dot(O) < -0.35: continue
                if any(dom(v).startswith(BAD) for v in f.verts): continue
                sel.append(f)
            if not sel: continue
            dup = bmesh.ops.duplicate(bm, geom=sel)["geom"]
            for g in dup:
                if isinstance(g, bmesh.types.BMFace): g[pl] = pid
            # the body is split along its UV seams: weld the copy, or every seam is a plate edge with its own rim wall
            bmesh.ops.remove_doubles(bm, verts=[g for g in dup if isinstance(g, bmesh.types.BMVert)], dist=1e-5)
            def geom_of():
                fs = [f for f in bm.faces if f[pl] == pid]
                return fs + list(dict.fromkeys(e for f in fs for e in f.edges)) + list(dict.fromkeys(v for f in fs for v in f.verts))   # ordered: a set's order changed the vertex order from run to run
            for co, no, inner in ((ua + A * d0, A, True), (ua + A * d1, A, False), (ua + O * (-0.025 + 0.012 * j), O, True)):
                bmesh.ops.bisect_plane(bm, geom=geom_of(), plane_co=Mi @ co, plane_no=(R3 @ no).normalized(), clear_inner=inner, clear_outer=not inner)
            fs = [f for f in bm.faces if f[pl] == pid]
            if not fs: continue
            # one piece per plate: scraps (a fin's root, a fold of the collar) go
            seen = set(); isl = []
            for f0 in fs:
                if f0 in seen: continue
                st = [f0]; seen.add(f0); cur = []
                while st:
                    f = st.pop(); cur.append(f)
                    for e in f.edges:
                        for q in e.link_faces:
                            if q[pl] == pid and q not in seen: seen.add(q); st.append(q)
                isl.append(cur)
            isl.sort(key=lambda fl: -sum(f.calc_area() for f in fl))
            area0 = sum(f.calc_area() for f in isl[0])
            keep = [fl for fl in isl if sum(f.calc_area() for f in fl) >= 0.15 * area0]
            drop = [f for fl in isl if fl not in keep for f in fl]
            if drop: bmesh.ops.delete(bm, geom=drop, context="FACES")
            fs = [f for fl in keep for f in fl]
            bm.normal_update()
            vs = list(dict.fromkeys(v for f in fs for v in f.verts)); nrm = {}
            for v in vs:
                n = Vector()
                for f in v.link_faces:
                    if f[pl] == pid: n += f.normal * f.calc_area()
                nrm[v] = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
            base = {v: v.co.copy() for v in vs}
            for v in vs: v.co = base[v] + nrm[v] * lift
            for f in fs:
                f.smooth = True
                for l in f.loops:
                    w_ = M @ base[l.vert]; d = (w_ - ua).dot(A); r = (w_ - ua) - A * d
                    l[uvl].uv = uv(min(max(0.5 + r.dot(S) / 0.30, 0.0), 1.0), min(max((d - D0) / (D1 - D0), 0.0), 1.0) * 0.78)
            # a closed slab: an underside 4 mm inside the body surface (reversed copies of the plate's faces) and a rim
            # wall round the open edges, facing away from the plate
            low = {v: bm.verts.new(base[v] - nrm[v] * 0.004, v) for v in vs}
            edges = [e for e in dict.fromkeys(e for f in fs for e in f.edges) if len([q for q in e.link_faces if q[pl] == pid]) == 1]
            for f in fs:
                try: uf = bm.faces.new([low[v] for v in reversed(f.verts)])
                except ValueError: continue
                uf[pl] = -1; uf.smooth = True; uf.material_index = f.material_index
                for l in uf.loops: l[uvl].uv = uv(0.5, 0.9)
            for e in edges:
                v1, v2 = e.verts; top = next(q for q in e.link_faces if q[pl] == pid)
                q = [v1, v2, low[v2], low[v1]]
                fc = top.calc_center_median(); mid = (v1.co + v2.co) / 2
                if (v2.co - v1.co).cross(low[v1].co - v1.co).dot(mid - fc) < 0: q = q[::-1]
                try: wf = bm.faces.new(q)
                except ValueError: continue
                wf[pl] = -1; wf.smooth = False; wf.material_index = top.material_index
                for l in wf.loops: l[uvl].uv = uv(0.5, 0.9)
                # and its other side on its own vertices: at a concave corner of the outline the "away from the plate" test
                # picks the wrong side for some walls, and a culled wall shows the background (see-through specks)
                q2 = [bm.verts.new(v.co, v) for v in reversed(q)]
                wf2 = bm.faces.new(q2); wf2[pl] = -1; wf2.smooth = False; wf2.material_index = top.material_index
                for l in wf2.loops: l[uvl].uv = uv(0.5, 0.9)
            made += len(fs)
    bm.faces.layers.int.remove(pl)
    bm.normal_update(); bm.to_mesh(body.data); bm.free(); body.data.update()
    print(f"[acc] pauldrons: procedural, 3 layered plates a shoulder from the body's own surface, {made} plate faces, rim {rim}")


def add_hook(a, arm, body, atlas, rect, AW, H, uv_name, head):
    """A steel hook hand built in code (Pike, regen-b 2026-12-05). Image-to-3D closed his hook into a ring (a flat bent strap
    welded back onto the fist: review "a handcuff or door-knocker"), and a second generation would gamble on the gap again.
    --hook hand_r: the generated strap is cut off the fist (hand-bone faces further than --hook-cut along the arm from the
    wrist, or off its axis), the hole is capped, and a closed steel socket over the fist's end carries a swept hook: a short
    stem, then a 250-degree curve in the arm's forward plane, tapering to a point, its opening toward the wrist. Rigid on
    the hand bone."""
    import bmesh
    from PIL import Image
    bname = a.hook; sfx = bname[4:]
    sx0, sy0, sw = rect
    import numpy as _np
    rng = _np.random.default_rng(7); yy, xx = _np.mgrid[0:sw, 0:sw]
    steel = _np.array([150.0, 158.0, 172.0]); band = 0.80 + 0.28 * _np.cos((xx / sw) * 2 * _np.pi)   # light along one side of the tube
    cell = steel[None, None, :] * (band + rng.normal(0, 0.03, (sw, sw)))[..., None]
    atlas.paste(Image.fromarray(_np.clip(cell, 0, 255).astype(_np.uint8)), (sx0, sy0))
    def uv(u, v): return ((sx0 + (0.03 + 0.94 * u) * sw) / AW, 1 - (sy0 + (0.03 + 0.94 * v) * sw) / H)
    M = body.matrix_world; Mi = M.inverted()
    hd, la = head(bname), head("lowerarm" + sfx); A = (hd - la).normalized()
    Fd = Vector((0, -1, 0)); Fd = (Fd - A * Fd.dot(A)).normalized(); Sd = A.cross(Fd)
    bm = bmesh.new(); bm.from_mesh(body.data); uvl = bm.loops.layers.uv[uv_name]
    dl = bm.verts.layers.deform.verify(); gi = body.vertex_groups[bname].index
    def on_hand(v):
        w = v[dl]; return len(w) and max(w.keys(), key=lambda k: w[k]) == gi
    def far(v):
        p = M @ v.co - hd; d = p.dot(A); return d > a.hook_cut   # the whole generated fist and strap: the cup takes their place
    hw = lambda v: v[dl].get(gi, 0.0) > 0.3
    kill = [f for f in bm.faces if all(hw(v) for v in f.verts) and any(far(v) for v in f.verts)]
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    # close the cut: every boundary loop near the hand gets a fan to its centre (holes_fill left 26 cm open on ragged
    # loops); the fans sit inside the steel cup, each corner taking a UV its vertex already has
    bnd = [e for e in bm.edges if e.is_boundary and all((M @ v.co - hd).length < 0.11 and (M @ v.co - hd).dot(A) > -0.03 for v in e.verts)]
    # one centre inside the cup, one triangle per open edge: independent of how the ragged loops run or branch
    filled = []
    if bnd:
        cvert = bm.verts.new(Mi @ (hd + A * 0.03), bnd[0].verts[0])
        for e in bnd:
            try: filled.append(bm.faces.new([e.verts[0], e.verts[1], cvert]))
            except ValueError: pass
    for f in filled:
        for l in f.loops:
            src = next((q for q in l.vert.link_loops if q.face not in filled), None) or next((q for q in f.loops if any(x.face not in filled for x in q.vert.link_loops)), None)
            if src:
                s2 = next((x for x in src.vert.link_loops if x.face not in filled), src); l[uvl].uv = s2[uvl].uv
    bnd2 = [e for e in bm.edges if e.is_boundary and all((M @ v.co - hd).length < 0.11 and (M @ v.co - hd).dot(A) > -0.03 for v in e.verts)]
    if bnd2:   # what a branching loop left open
        extra = bmesh.ops.holes_fill(bm, edges=bnd2, sides=0)["faces"]; filled += extra
        for f in extra:
            for l in f.loops:
                s2 = next((x for x in l.vert.link_loops if x.face not in filled), None)
                if s2: l[uvl].uv = s2[uvl].uv
    fist = [M @ v.co for v in bm.verts if on_hand(v)]
    fend = max([(p - hd).dot(A) for p in fist] or [0.03])
    wr = min(0.046, max([((p - hd) - A * (p - hd).dot(A)).length for p in fist if -0.03 < (p - hd).dot(A) < 0.03] or [0.046]))   # capped: a flared cuff read as a 9 cm wrist
    proto = next(v for v in bm.verts if on_hand(v))   # new vertices copy its weights, then take the hand bone alone
    new = []
    def vert(p):
        v = bm.verts.new(Mi @ p, proto); new.append(v); return v
    def ring(c, t, r, n=10):
        n1 = t.cross(Sd); n1 = (n1 if n1.length > 1e-6 else t.cross(Fd)).normalized(); n2 = t.cross(n1).normalized()
        return [vert(c + (n1 * math.cos(2 * math.pi * k / n) + n2 * math.sin(2 * math.pi * k / n)) * r) for k in range(n)]
    def skin(rings, v0, v1):
        n = len(rings[0])
        for i in range(len(rings) - 1):
            for k in range(n):
                f = bm.faces.new([rings[i][k], rings[i][(k + 1) % n], rings[i + 1][(k + 1) % n], rings[i + 1][k]])
                for l, (uu, vv) in zip(f.loops, ((k / n, 0), ((k + 1) / n, 0), ((k + 1) / n, 1), (k / n, 1))):
                    l[uvl].uv = uv(uu, v0 + (v1 - v0) * (i + (1 if vv else 0)) / (len(rings) - 1))
    def fan(rg, tip, flip):
        n = len(rg)
        for k in range(n):
            q = [rg[k], rg[(k + 1) % n], tip]
            f = bm.faces.new(q[::-1] if flip else q)
            for l in f.loops: l[uvl].uv = uv(0.5, 0.5)
    # socket: a closed cup over the fist's end
    # a steel cup from the wrist over where the fist was: its rim just outside the cuff's own radius there
    s0, s1 = hd + A * (fend - 0.03), hd + A * (fend + 0.085)
    rs = [ring(s0, A, wr + 0.008), ring(hd + A * (fend + 0.035), A, wr + 0.004), ring(s1, A, 0.024)]
    skin(rs, 0.0, 0.2); fan(rs[0], vert(s0), True); fan(rs[-1], vert(s1 + A * 0.004), False)
    # hook: stem, then the curve; radius tapers to a point over the last third
    R_, r0 = a.hook_size, a.hook_size * 0.24
    path = [(s1 - A * 0.01, A), (s1 + A * 0.035, A)]
    c = path[-1][0] + Fd * R_; N_ = 16; sweep = math.radians(250)
    for i in range(1, N_ + 1):
        ph = sweep * i / N_
        path.append((c + (-Fd * math.cos(ph) + A * math.sin(ph)) * R_, (Fd * math.sin(ph) + A * math.cos(ph)).normalized()))
    hr = []
    for i, (pp, tt) in enumerate(path):
        t_ = i / (len(path) - 1); rad = r0 * (1.0 if t_ < 0.62 else max(0.12, 1 - (t_ - 0.62) / 0.38 * 0.88))
        hr.append(ring(pp, tt, rad, 8))
    skin(hr, 0.2, 1.0); fan(hr[0], vert(path[0][0]), True); fan(hr[-1], vert(path[-1][0] + path[-1][1] * r0 * 0.9), False)
    for v in new:
        v[dl].clear(); v[dl][gi] = 1.0
    bm.normal_update(); bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if all(v in set(new) for v in f.verts)])
    bm.to_mesh(body.data); bm.free(); body.data.update()
    print(f"[acc] hook: procedural on {bname}, cut {len(kill)} strap faces, capped {len(filled)}, fist end {fend:.3f} m, curve radius {R_:.3f} m")


def add_skirt(a, arm, body, atlas, rect, AW, H, uv_name, head, BP, arc=None, K_=None):
    """A procedural robe skirt (the gown-wave method, Lune first, R1 2026-12-05): a cloth ring from --skirt-top to
    --skirt-hem round the hips, open at the front by --skirt-gap degrees, textured with the --skirt swatch (cloth with its
    trim along the bottom, tiled three times round), two layers (outside and lining: the shader culls back faces), on
    --skirt-k Skirt-kind spring chains sb_<k>_0..J round the hips (collide with hips, thighs, calves and the ground). A robe
    fused into an image-to-3D body tore into strips on chains in a real build (L018); this one is its own piece."""
    from PIL import Image
    z0, z1, K, J = a.skirt_top, a.skirt_hem, K_ or a.skirt_k, a.skirt_j
    gap = math.radians(a.skirt_gap)
    R, S = 12, 40
    off = math.pi if gap < 1e-4 else 0.0   # a full ring starts and ends at the BACK: its seam is out of sight
    # arc (a0, a1): one panel of a vented coat (--skirt-vent: two panels with a split at the centre back, called once each)
    a0, a1 = arc if arc else (off + gap / 2, off + gap / 2 + (2 * math.pi - gap)); open_edges = bool(arc) or gap > 1e-4
    th = [a0 + (a1 - a0) * i / S for i in range(S + 1)]   # 0 = straight ahead (-Y)
    # body cross-section per ring height (arms are out to the sides in the T-pose bind, above the skirt)
    def section(z):
        pts = [p for p in BP if abs(p.z - z) < 0.025 and abs(p.x) < 0.45]
        if not pts: return 0.18, 0.12, 0.12
        return max(abs(p.x) for p in pts), max(0.0, -min(p.y for p in pts)), max(0.0, max(p.y for p in pts))
    rings = []; floor_ = []; rx_prev = ryf_prev = ryb_prev = 0.0
    for i in range(R + 1):
        t = i / R; z = z0 + (z1 - z0) * t
        rx, ryf, ryb = section(z); m = 0.025 + a.skirt_clear * t   # clearance grows toward the hem (legs swing under it)
        enc = a.skirt_enclose and z <= a.skirt_enclose
        if a.skirt_back and not enc: ryb = min(ryb, a.skirt_back)
        if enc:   # --skirt-enclose (regen-a): the ellipse grows until it holds every body point at this height (legs inside)
            pts = [p for p in BP if abs(p.z - z) < 0.025 and abs(p.x) < 0.45]
            kk = max([math.hypot(p.x / max(rx, 1e-3), p.y / max(ryf if p.y < 0 else ryb, 1e-3)) for p in pts] or [1.0])
            if kk > 1: rx, ryf, ryb = rx * kk, ryf * kk, ryb * kk
        if a.skirt_side: rx = min(rx, a.skirt_side)   # cap on the half width (Pike: a sash knot on one hip was measured as body and the tails stood 8 cm off his hips)
        if a.skirt_tuck and i <= 2: m = (-a.skirt_tuck, 0.004, 0.016)[i]   # tucked top: hidden under the bodice, no shelf
        rx0, ryf0, ryb0 = rx, ryf, ryb
        rx, ryf, ryb = max(rx + m, rx_prev), max(ryf + m, ryf_prev), max(ryb + m, ryb_prev)
        if i == R: rx, ryf, ryb = max(rx, rings[0][1] * a.skirt_flare), max(ryf, rings[0][2] * a.skirt_flare), max(ryb, rings[0][3] * a.skirt_flare)   # a robe's hem kicks out; a coat's tails hang straight (--skirt-flare 1)
        rx_prev, ryf_prev, ryb_prev = rx, ryf, ryb
        rings.append((z, rx, ryf, ryb)); floor_.append((rx0 + m, ryf0 + m, ryb0 + m))
    if a.skirt_enclose:
        # ease the hip (no step where enclosing starts), then smooth the profile below the tuck, never inside the body clearance
        for i in range(R - 1, 0, -1):
            if rings[i][0] > a.skirt_enclose and rings[i + 1][0] <= a.skirt_enclose:
                for ii in range(i, 0, -1):
                    z_, *r0 = rings[ii]; ra, rb = rings[ii - 1][1:], rings[ii + 1][1:]
                    rings[ii] = (z_, *[max(r0[c], (ra[c] + rb[c]) / 2) for c in range(3)])
                break
        for _ in range(4):
            new = list(rings)
            for i in range(3, R):
                new[i] = (rings[i][0], *[max(floor_[i][c], (rings[i - 1][1 + c] + rings[i][1 + c] + rings[i + 1][1 + c]) / 3) for c in range(3)])
            rings = new
    def pt(i, th_, inset=0.0):
        z, rx, ryf, ryb = rings[i]; c = math.cos(th_); s_ = math.sin(th_)
        ry = ryf if c > 0 else ryb
        if a.skirt_round:   # rounded lower corners at a panel's edges: the hem rises toward each open edge
            u_ = (th_ - a0) / (a1 - a0); e_ = min(u_, 1 - u_) / 0.16; t_ = i / R
            if e_ < 1: z += a.skirt_round * (1 - e_) ** 2 * t_ ** 3
        if a.skirt_points:
            n_, m_ = (float(x) for x in a.skirt_points.split(",")); u_ = (th_ - a0) / (a1 - a0) * n_ % 1.0; z += m_ * abs(2 * u_ - 1) * max(i / R - 0.6, 0.0) / 0.4
        return Vector(((rx - inset) * s_, -(ry - inset) * c, z))
    # texture cell: the swatch three times across, full height
    sx0, sy0, sw = rect
    sim = Image.open(a.skirt).convert("RGB")
    if a.skirt_tint:
        # match the cloth (the swatch's upper 80%, above the trim) to the body's cloth colour, channel by channel
        import numpy as np
        arr = np.asarray(sim).astype(np.float32); tgt = np.array([float(x) for x in a.skirt_tint.split(",")])
        top = int(arr.shape[0] * 0.8); med = np.median(arr[:top].reshape(-1, 3), 0)
        if a.skirt_trim:
            # portrait match (Lune, 2026-12-05): the whole swatch takes the body's cloth colour, and the trim pattern in the
            # bottom band (the texels lighter than that band's own cloth) is painted the trim colour, with a solid line above
            # and below it. Tinting only the top 80% left a pale blue band and a trim that read silver in battle light.
            gold = np.array([float(x) for x in a.skirt_trim.split(",")]); H_ = arr.shape[0]; b0 = int(H_ * 0.86)
            lum = arr.mean(2); band = lum[b0:]; mask = band > np.percentile(band, 62)
            arr[:] = np.clip(arr * (tgt / np.maximum(med, 1.0)), 0, 255)
            arr[b0:][mask] = gold
            ln = max(2, H_ // 90); arr[b0:b0 + ln] = gold; arr[H_ - ln:] = gold
        else:
            arr[:top] = np.clip(arr[:top] * (tgt / np.maximum(med, 1.0)), 0, 255)   # the trim band below keeps its gold
        sim = Image.fromarray(arr.astype(np.uint8))
    tile = sim.resize((max(1, sw // 3), sw)); cell = Image.new("RGB", (sw, sw))
    for k in range(3): cell.paste(tile, (k * (sw // 3), 0))
    if a.skirt_edge and open_edges:
        import numpy as np
        ca = np.asarray(cell).copy(); wd = int(sw * (0.01 + 0.98 * 0.025 / max(0.3, (a1 - a0) * rings[R // 2][1]))) + 1; g_ = np.array([float(x) for x in a.skirt_edge.split(",")])
        sh_ = (0.72 + 0.28 * np.sin(np.linspace(0, np.pi, wd)))[None, :, None]   # a little rounder than flat paint
        ca[:, :wd] = g_ * sh_; ca[:, -wd:] = g_ * sh_; cell = Image.fromarray(ca.astype(np.uint8))
    atlas.paste(cell, (sx0, sy0))
    def uv(u, v): return ((sx0 + (0.01 + 0.98 * u) * sw) / AW, 1 - (sy0 + (0.01 + 0.98 * v) * sw) / H)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new(uv_name); vpar = []; grids = []
    for layer, inset in ((0, 0.0), (1, 0.006)):
        grid = [[bm.verts.new(pt(i, th[j], inset)) for j in range(S + 1)] for i in range(R + 1)]
        grids.append(grid)
        for i in range(R + 1):
            for j in range(S + 1): vpar.append((j / S, i / R))
        for i in range(R):
            for j in range(S):
                q = [grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]]
                uvs = [(j / S, i / R), ((j + 1) / S, i / R), ((j + 1) / S, (i + 1) / R), (j / S, (i + 1) / R)]
                if layer == 1: q = q[::-1]; uvs = uvs[::-1]
                f = bm.faces.new(q)
                for li, (uu, vv) in zip(f.loops, uvs): li[uvl].uv = uv(uu, vv)
    # closed cloth (solids gate, 2026-12-05): the outside and the lining are joined along the waist, the hem and both front
    # edges, so the skirt is one watertight shell with no open boundary to see through
    g0, g1 = grids
    def strip(a0, a1, b0, b1, uva, uvb):
        f = bm.faces.new([a0, a1, b1, b0])
        for li, uu in zip(f.loops, (uva, uvb, uvb, uva)): li[uvl].uv = uv(*uu)
    for j in range(S):
        strip(g0[0][j], g0[0][j + 1], g1[0][j], g1[0][j + 1], (j / S, 0), ((j + 1) / S, 0))
        strip(g0[R][j + 1], g0[R][j], g1[R][j + 1], g1[R][j], ((j + 1) / S, 1), (j / S, 1))
    for i in range(R if open_edges else 0):   # a full ring (--skirt-gap 0) has no front edges: its seam is welded below
        strip(g0[i + 1][0], g0[i][0], g1[i + 1][0], g1[i][0], (0, (i + 1) / R), (0, i / R))
        strip(g0[i][S], g0[i + 1][S], g1[i][S], g1[i + 1][S], (1, i / R), (1, (i + 1) / R))
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # outward normals on the outside layer (the ring winds so they point in): flip the outside if needed
    out_faces = [f for f in bm.faces][: R * S]
    fc = out_faces[len(out_faces) // 2]; cdir = Vector((fc.calc_center_median().x, fc.calc_center_median().y, 0))
    if fc.normal.dot(cdir) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("skirt"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("skirt", me); bpy.context.scene.collection.objects.link(o)
    # chains: K evenly over the open arc, J bones down the generatrix, under the pelvis
    tk = [a0 + (a1 - a0) * (k + 0.5) / K for k in range(K)]
    base = max([0] + [int(b.name.split("_")[1]) + 1 for b in arm.data.bones if b.name.startswith("sb_") and b.name.count("_") == 2 and int(b.name.split("_")[1]) < 20])
    if base + K > 20: sys.exit(f"skirt chains sb_{base}..{base + K - 1} leave the skirt kind's range 0..19")
    mw = arm.matrix_world; inv = mw.inverted()
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); eb = arm.data.edit_bones; chains = []
    for k, t_ in enumerate(tk):
        names = []
        for j in range(J + 1):
            nm = f"sb_{base + k}_{j}"; b = eb.new(nm)
            ia = round(R * j / J); ib = round(R * min(j + 1, J) / J)
            h = pt(ia, t_, 0.003); tl = pt(ib, t_, 0.003) if j < J else h + (h - pt(round(R * (J - 1) / J), t_, 0.003)) * 0.3
            b.head, b.tail = inv @ h, inv @ tl; b.parent = eb["pelvis"] if j == 0 else eb[names[-1]]
            b.use_connect = j > 0; b.use_deform = j < J; names.append(nm)
        chains.append(names)
    bpy.ops.object.mode_set(mode="OBJECT")
    groups = {}
    for vi, v in enumerate(o.data.vertices):
        u, t = vpar[vi]; ang = a0 + (a1 - a0) * u
        f = (ang - tk[0]) / ((tk[-1] - tk[0]) / max(K - 1, 1)) if K > 1 else 0.0; f = min(max(f, 0), K - 1)
        k0 = min(int(f), K - 2) if K > 1 else 0; wk = [(k0, 1 - (f - k0)), (k0 + 1, f - k0)] if K > 1 else [(0, 1.0)]
        g = min(max(t * J - 0.5, 0), J - 1); j0 = min(int(g), J - 2) if J > 1 else 0
        wj = [(j0, 1 - (g - j0)), (j0 + 1, g - j0)] if J > 1 else [(0, 1.0)]
        pel = max(0.0, 1 - (t * (z0 - z1)) / 0.06)   # the top 6 cm stays on the pelvis: the waistband
        w = {}
        for kk, a_ in wk:
            for jj, b_ in wj:
                if a_ * b_ > 0: w[chains[kk][jj]] = w.get(chains[kk][jj], 0) + a_ * b_ * (1 - pel)
        if pel > 0: w["pelvis"] = pel
        if a.skirt_thigh > 0:
            # --skirt-thigh: each side's cloth follows its own thigh (share ramps in over 22 cm below the waist), so a raised
            # or striding leg stays behind its panel instead of coming through it (Juno run 48714488947; Solenne 2026-12-11).
            # Soft across the centre, so a skirt without a slit does not tear there
            q_ = min(max((t * (z0 - z1) - 0.05) / 0.22, 0.0), 1.0); sh = a.skirt_thigh * q_ * q_ * (3 - 2 * q_)
            l_ = min(max(0.5 + math.sin(ang) / 0.30, 0.0), 1.0) if not arc else (1.0 if math.sin((a0 + a1) / 2) > 0 else 0.0)
            w = {n: x * (1 - sh) for n, x in w.items()}
            for n, x in (("thigh_l", sh * l_), ("thigh_r", sh * (1 - l_))):
                if x > 0: w[n] = w.get(n, 0) + x
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]; s_ = sum(x for _, x in top)
        for n, x in top: groups.setdefault(n, []).append((v.index, x / s_))
    for n, lst in groups.items():
        vg = o.vertex_groups.new(name=n)
        for i, x in lst: vg.add([i], x, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); body.select_set(True)
    bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
    print(f"[acc] skirt: procedural, z {z0:.2f}..{z1:.2f}, front gap {a.skirt_gap:.0f} deg, {K} x {J} skirt chains sb_{base}..{base + K - 1}, hem radius x {rings[-1][1]:.2f}")


def main():
    a = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    new = import_glb(a.hero_glb)
    arm = next(o for o in new if o.type == "ARMATURE")
    body = next(o for o in new if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers))
    stem = a.hero_glb[:-len(".glb")]
    from PIL import Image
    alb = Image.open(stem + "_albedo.jpg").convert("RGB"); W, H = alb.size
    glow = Image.open(stem + "_glow.png").convert("RGB") if os.path.exists(stem + "_glow.png") else None
    AW = W + W // 2
    atlas = Image.new("RGB", (AW, H), (128, 128, 128)); atlas.paste(alb, (0, 0))
    gatlas = None
    if glow:
        gatlas = Image.new("RGB", (AW // 2, H // 2)); gatlas.paste(glow, (0, 0))
    uv_name = body.data.uv_layers.active.name
    for l in body.data.uv_layers.active.data: l.uv = (l.uv[0] * W / AW, l.uv[1])
    if len(a.items) > 4: sys.exit("at most four accessories per atlas")
    four = len(a.items) > 2 or a.tail or a.skirt or a.pauldrons or a.hook
    def slot_rect(slot):
        """(x, y, size) of an item's texture square in the right third: two items stack (top, bottom); with three or
        four (or a procedural tail) slot 0 keeps the top square and slots 1-3 share the bottom one as 2x2 cells."""
        if not four: return W, slot * (H // 2), W // 2
        if slot == 0: return W, 0, W // 2
        c = W // 4; i = slot - 1
        return W + (i % 2) * c, H // 2 + (i // 2) * c, c

    mw = arm.matrix_world
    def bone(n): return arm.data.bones[n]
    def head(n): return mw @ bone(n).head_local
    def tail(n): return mw @ bone(n).tail_local
    BP = verts_w(body)

    for slot, spec in enumerate(a.items):
        # a Windows path carries its own colon (C:/...): split the socket and mode off after the .glb
        _pre, _, _post = spec.partition(".glb:"); path = _pre + ".glb"
        parts = [path] + _post.split(":"); sock = parts[1]; chain = len(parts) > 2 and parts[2] == "chain"
        hang = len(parts) > 2 and parts[2] == "hang"
        # :lash - a chain weapon (Ysolde's flails, wave 1 2026-12-04): the handle is a rigid hand item as usual, and a
        # procedural iron chain hangs from its tip on a Chain-kind spring chain (image-to-3D fuses chain links, L050)
        lash = len(parts) > 2 and parts[2] == "lash"
        # :form1 / :form2 - a hand item of a two-form hero: bound to its own swap bone (acc_form1/2 under the hand),
        # which the game scales to 0 to hide the item of the inactive form (docs/sigilbound/design/ASHMIRA_FORMS.md)
        form = parts[2] if len(parts) > 2 and parts[2] in ("form1", "form2") else None
        key = os.path.splitext(os.path.basename(path))[0]
        gimg = None; tmp_img = None
        if hang: o, img, gimg, ibones = hang_item(path)
        else:
            o, img = item_mesh(path, MAX_TRIS["chain"] if chain else int(a.tris.get(key, MAX_TRIS["rigid"])))
            if chain:
                cg = dict(s.split("=") for s in a.cloth_grid).get(key)
                gx, gz = (int(v) for v in cg.lower().split("x")) if cg else (44, 76)
                cloth_shell(o, planar=key in a.planar, nx=gx, nz=gz)   # strip the invented wearer first: the inner side is flagged for the texture step
        # texture into the slot (right third; slot_rect), UVs remapped
        sx0, sy0, sw = slot_rect(slot)
        if img is not None:
            tmp = os.path.join(a.out, f"_tex_{slot}.png"); os.makedirs(a.out, exist_ok=True)
            img.filepath_raw = tmp; img.file_format = "PNG"; img.save()
            timg_ = Image.open(tmp).convert("RGB")
            if key in a.tint:
                # --tint (Maelis's pauldrons came back glossy teal against his blue-black armour): luma relative to the
                # texture's median luma times the target colour, so plates, rims and shading stay and the hue is the body's
                import numpy as _np
                ar_ = _np.asarray(timg_).astype(_np.float32); lu_ = ar_ @ _np.array([0.2126, 0.7152, 0.0722], _np.float32)
                med_ = float(_np.median(lu_[lu_ > 8])) if (lu_ > 8).any() else 1.0
                ar_ = _np.clip(_np.clip(lu_ / max(med_, 1.0), 0.5, 2.2)[..., None] * _np.array(a.tint[key], _np.float32), 0, 255)   # floor 0.6: no near-black lining (a pauldron's underside read as a black cavity); cap 1.9: no hot highlight
                timg_ = Image.fromarray(ar_.astype(_np.uint8)); timg_.save(tmp)
                print(f"[acc] {key}: texture tinted to {a.tint[key]} (median luma {med_:.0f})")
            atlas.paste(timg_.resize((sw, sw), Image.LANCZOS), (sx0, sy0)); tmp_img = tmp
            if key in a.planar:
                # the painted cape image itself (cropped to its alpha outline, mirrored with --planar-flip) fills the slot;
                # the sheet's grid UVs map onto it, so the cape shows the painting, not a 512 px TRELLIS atlas
                pim = Image.open(a.planar[key]).convert("RGBA"); bb = pim.getchannel("A").point(lambda q: 255 if q > 128 else 0).getbbox()
                pim = pim.crop(bb)
                # transparent pixels (outside the painted outline) take the nearest cape colour, so a sheet edge that
                # reaches past the painting shows cloth, not the cut-out's background
                import numpy as _np
                arr = _np.asarray(pim).copy(); hole = arr[..., 3] < 128
                if hole.any():
                    try:
                        from scipy import ndimage as _nd
                        idx = _nd.distance_transform_edt(hole, return_distances=False, return_indices=True)
                        arr[..., :3] = arr[..., :3][idx[0], idx[1]]
                    except ImportError:
                        # a Blender Python without scipy (regen-a's bpyenv): grow the painted colour outward ring by ring
                        known = ~hole; rgb = arr[..., :3].astype(_np.float32)
                        while not known.all():
                            acc = _np.zeros_like(rgb); cnt = _np.zeros(known.shape, _np.float32)
                            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                                k = _np.roll(_np.roll(known, dy, 0), dx, 1); acc += _np.roll(_np.roll(rgb, dy, 0), dx, 1) * k[..., None]; cnt += k
                            new = ~known & (cnt > 0)
                            if not new.any(): break
                            rgb[new] = acc[new] / cnt[new][:, None]; known |= new
                        arr[..., :3] = rgb.astype(_np.uint8)
                pim = Image.fromarray(arr[..., :3])
                if key in a.planar_flip: pim = pim.transpose(Image.FLIP_LEFT_RIGHT)
                atlas.paste(pim.resize((sw, sw), Image.LANCZOS), (sx0, sy0))
                pim.resize((sw, sw), Image.LANCZOS).save(tmp)
        if gimg is not None:
            tmp = os.path.join(a.out, f"_glow_{slot}.png")
            gimg.filepath_raw = tmp; gimg.file_format = "PNG"; gimg.save()
            if gatlas is None: gatlas = Image.new("RGB", (AW // 2, H // 2))
            gatlas.paste(Image.open(tmp).convert("RGB").resize((sw // 2, sw // 2), Image.LANCZOS), (sx0 // 2, sy0 // 2)); os.remove(tmp)
        uvl = o.data.uv_layers.active
        inner = o.data.attributes.get("inner")
        if inner is not None and img is not None:
            # the cape's colour: median texel under the outer faces; the inside gets a 48 px swatch of it, a shade darker
            timg = Image.open(tmp_img).convert("RGB"); tw_, th_ = timg.size; px_ = timg.load(); cols = []
            for poly, fl in zip(o.data.polygons, inner.data):
                if fl.value: continue
                u_, v_ = uvl.data[poly.loop_indices[0]].uv
                cols.append(px_[min(tw_ - 1, max(0, int(u_ * tw_))), min(th_ - 1, max(0, int((1 - v_) * th_)))])
            med = tuple(sorted(c[i] for c in cols)[len(cols) // 2] for i in range(3)) if cols else (100, 30, 30)
            dark = tuple(int(c * 0.9) for c in med)
            if key in a.planar:
                # a planar sheet uses its WHOLE cell: a patch in the corner shows as a plain square on the cape's hem
                # (Solenne 2026-12-11). Its inside takes the cloth texel nearest that shade instead, away from the trims.
                best = min(((sum((px_[x_, y_][i] - dark[i]) ** 2 for i in range(3)), x_, y_) for x_ in range(tw_ // 5, tw_ * 4 // 5, 4) for y_ in range(th_ // 5, th_ * 4 // 5, 4)))
                su, sv = (sx0 + (best[1] + 0.5) * sw / tw_) / AW, 1 - (sy0 + (best[2] + 0.5) * sw / th_) / H
            else:
                atlas.paste(Image.new("RGB", (48, 48), dark), (sx0 + sw - 48, sy0 + sw - 48))   # wide: survives downscale and JPEG
                su, sv = (sx0 + sw - 24) / AW, 1 - (sy0 + sw - 24) / H
            n_in = 0
            for poly, fl in zip(o.data.polygons, inner.data):
                if fl.value:
                    n_in += 1
                    for li in poly.loop_indices: uvl.data[li].uv = (su, sv)
            print(f"[acc] {key}: inner side painted plain {dark} on {n_in} faces")
        swatch = set()
        if inner is not None and img is not None:
            for poly, fl in zip(o.data.polygons, inner.data):
                if fl.value: swatch.update(poly.loop_indices)
        if tmp_img and os.path.exists(tmp_img): os.remove(tmp_img)
        for li, l in enumerate(uvl.data):
            if li in swatch: continue
            u, v = l.uv
            u = min(max(u, 0.002), 0.998); v = min(max(v, 0.002), 0.998)
            l.uv = ((sx0 + u * sw) / AW, 1 - (sy0 + (1 - v) * sw) / H)
        uvl.name = uv_name
        bname, off = SOCKETS[sock]
        if key in a.bone: bname = a.bone[key]   # --bone (wave R1): Wenna's shell rides spine_02, where her back's weight is
        P = verts_w(o); lo, hi = bbox(P)
        size = a.size.get(key, DEFAULT_SIZE[sock])
        groups = {}
        if hang:
            # anchor: the socket at the hip, pushed just outside the body surface on that side
            sx = -1 if sock == "hip_r" else 1 if sock == "hip_l" else 0
            anc = head(bname) + b_off(off)
            if sx:
                # the hip's own surface: near the socket height, front-back and within 30 cm of the middle (not a
                # T-posed hand, wing or prop at that height)
                band = [p for p in BP if abs(p.z - anc.z) < 0.05 and abs(p.y - anc.y) < 0.08 and 0 < p.x * sx < 0.3]
                anc.x = sx * (max(p.x * sx for p in band) + 0.015) if band else anc.x
            else:
                band = [p for p in BP if abs(p.z - anc.z) < 0.05 and abs(p.x) < 0.1]
                anc.y = max(p.y for p in band) + 0.015 if band else anc.y
            N = a.links; PITCH, RMAJ, RMIN = 0.024, 0.0075, 0.0024
            ib = {b[0]: b for b in ibones}; root = next(b for b in ibones if b[4] is None)
            yaw = math.radians(a.yaw.get(key, -45 if sx < 0 else 45 if sx > 0 else 180))
            R = Matrix.Rotation(yaw, 4, "Z")
            # the hanging item must clear the body at rest (a coat or thigh): swing the chain out sideways (or back
            # for the back socket) in 3 degree steps until no item vertex is inside the body or within 1 cm of it
            IV = [v.co.copy() for v in list(o.data.vertices)[::3]]
            # only the hip and leg surface (vertices led by pelvis/spine_01/thigh/calf): not a hand, weapon or cape at rest
            HIPS = {"pelvis", "spine_01", "thigh_l", "thigh_r", "calf_l", "calf_r"}
            gname = {g.index: g.name for g in body.vertex_groups}
            keep = set()
            for v in body.data.vertices:
                if v.groups:
                    g = max(v.groups, key=lambda x: x.weight)
                    if gname.get(g.group) in HIPS: keep.add(v.index)
            hb = bmesh.new(); hb.from_mesh(body.data)
            bmesh.ops.delete(hb, geom=[f for f in hb.faces if not all(v.index in keep for v in f.verts)], context="FACES")
            bvh = BVHTree.FromBMesh(hb); hb.free()
            binv = body.matrix_world.inverted()
            # inside = nearer to the leg/hip bone axis than the surface point nearest to it (normals of fused
            # image-to-3D meshes and coats over legs make normal or parity tests unreliable)
            segs = [(head(x), head(y)) for x, y in (("pelvis", "thigh_r"), ("pelvis", "thigh_l"), ("thigh_r", "calf_r"), ("thigh_l", "calf_l"),
                                                     ("calf_r", "foot_r"), ("calf_l", "foot_l")) if x in arm.data.bones and y in arm.data.bones]
            def axis_d(q):
                best = 9.0
                for s0, s1 in segs:
                    d = s1 - s0; t = max(0.0, min(1.0, (q - s0).dot(d) / max(d.length_squared, 1e-9)))
                    best = min(best, (q - (s0 + d * t)).length)
                return best
            def touching(M):
                n = 0
                for p in IV:
                    w = M @ p; q = binv @ w; hit = bvh.find_nearest(q, 0.25)
                    if hit[0] is None: continue
                    if hit[3] < 0.01 or axis_d(w) < axis_d(body.matrix_world @ hit[0]): n += 1
                return n
            out_dir = Vector((sx, 0, 0)) if sx else Vector((0, 1, 0))
            for step in range(0, 21):
                th = math.radians(3 * step); dvec = (Vector((0, 0, -1)) * math.cos(th) + out_dir * math.sin(th)).normalized()
                tip = anc + dvec * (N * PITCH)
                M = Matrix.Translation(tip) @ R @ Matrix.Translation(-root[1])
                hits = touching(M)
                if os.environ.get("ACC_DEBUG"):
                    W_ = [M @ p for p in IV]; ds = sorted(bvh.find_nearest(binv @ w, 1.0)[3] or 9 for w in W_[:200])
                    print("[acc] swing", 3 * step, "touching", hits, "of", len(IV), "z", round(min(w.z for w in W_), 3), round(max(w.z for w in W_), 3), "x", round(min(w.x for w in W_), 3), round(max(w.x for w in W_), 3), "near", [round(d, 3) for d in ds[::40]], "axis", [round(axis_d(w), 3) for w in W_[:200:40]])
                if hits == 0: break
            swing = 3 * step
            if hits: print(f"[acc] {key}: WARNING still {hits} sampled vertices touch the body at the widest swing")
            o.data.transform(M)
            # links: UVs borrowed from the item's own faces nearest its root (its bail ring: same iron)
            ruv = o.data.uv_layers.active
            near = sorted(range(len(o.data.vertices)), key=lambda i: (o.data.vertices[i].co - tip).length)[:40]
            nset = set(near); pool = [ruv.data[l.index].uv.copy() for p in o.data.polygons for l in [o.data.loops[k] for k in p.loop_indices] if l.vertex_index in nset] or [Vector((0.9, 0.9))]
            base = max([64] + [int(b.name.split("_")[1]) + 1 for b in arm.data.bones if b.name.startswith("sb_") and b.name.count("_") == 2 and int(b.name.split("_")[1]) >= 64])
            bm = bmesh.new(); bm.from_mesh(o.data); uvb = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify()
            gi = {g.name: g.index for g in o.vertex_groups}
            for j, (vs, fs) in enumerate(oval_links(N, PITCH, anc, RMAJ, RMIN, axis=dvec)):
                nm = f"sb_{base}_{j}"; vg = o.vertex_groups.new(name=nm)
                bv = [bm.verts.new(v) for v in vs]
                for v in bv: v[dl][vg.index] = 1.0
                for q, f in enumerate(fs):
                    face = bm.faces.new([bv[i] for i in f])
                    for t_, l in enumerate(face.loops): l[uvb].uv = pool[(q * 4 + t_) % len(pool)]
            bm.normal_update(); bm.to_mesh(o.data); bm.free()
            # bones: the chain (Chain kind: sash/pouch/chain settings, collides with hips, thighs, ground), then the item's own rig on its tip
            bpy.context.view_layer.objects.active = arm
            bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
            bpy.ops.object.mode_set(mode="EDIT")
            eb = arm.data.edit_bones; inv = mw.inverted()
            names = []
            for j in range(N + 1):
                nm = f"sb_{base}_{j}"; b = eb.new(nm)
                h = anc + dvec * (j * PITCH); t = h + dvec * (PITCH if j < N else PITCH * 0.5)
                b.head, b.tail = inv @ h, inv @ t
                b.parent = eb[bname] if j == 0 else eb[names[-1]]
                b.use_connect = j > 0; b.use_deform = j < N
                names.append(nm)
            for (nm, h, t, z, par, dfm) in ibones:
                b = eb.new(nm); b.head, b.tail = inv @ (M @ h), inv @ (M @ t)
                b.align_roll(inv.to_3x3() @ (R.to_3x3() @ z))
                b.use_deform = dfm
            for (nm, h, t, z, par, dfm) in ibones:
                eb[nm].parent = eb[par] if par else eb[names[-1]]
            bpy.ops.object.mode_set(mode="OBJECT")
            print(f"[acc] {key}: hangs from {bname} ({sock}) on {N} links sb_{base}_0..{N}, {len(ibones)} own bones, yaw {math.degrees(yaw):.0f}, chain swung out {swing} deg to clear the body, anchor {tuple(round(x, 3) for x in anc)}")
        elif chain:
            # cape: already rebuilt as a sheet by cloth_shell above, outer side at +Y (behind the hero)
            P = verts_w(o); lo, hi = bbox(P)
            top_z = max(head("upperarm_l").z, head("upperarm_r").z) + 0.05
            knee_z = (head("calf_l").z + head("calf_r").z) / 2; ankle_z = (head("foot_l").z + head("foot_r").z) / 2
            bot_z = knee_z + (ankle_z - knee_z) * a.hem
            span = (head("upperarm_l") - head("upperarm_r")).length * 1.25
            topband = [p for p in P if p.z > hi.z - 0.12 * (hi.z - lo.z)]
            tw = max(p.x for p in topband) - min(p.x for p in topband)
            kz = (top_z - bot_z) / (hi.z - lo.z); kx = span / tw; ky = min(kx, kz) * 0.6   # flatten the generated drape: it hangs from the back
            cx = (lo.x + hi.x) / 2
            for v in o.data.vertices:
                fl = 1 + a.flare * (1 - (v.co.z - lo.z) / (hi.z - lo.z))   # A-line: wider toward the hem
                v.co = Vector(((v.co.x - cx) * kx * fl, (v.co.y - lo.y) * ky, bot_z + (v.co.z - lo.z) * kz))
            P = [v.co.copy() for v in o.data.vertices]
            # the body's back surface (tail included): the cape drapes over it. Required outward offset per (x, z) cell,
            # carried down the cape below an obstacle (cloth hanging off it) and blurred, so it bulges instead of spiking
            torso = [p for p in BP if head("spine_02").z < p.z < top_z and abs(p.x) < span / 2]
            back_y = max(p.y for p in torso)
            cell = 0.04; surf = {}
            for p in BP:
                if p.y < -0.05: continue
                k = (int(math.floor(p.x / cell)), int(math.floor(p.z / cell)))
                surf[k] = max(surf.get(k, -9), p.y)
            ymin_top = min(p.y for p in P if p.z > top_z - 0.15)
            dy = back_y + 0.02 - ymin_top
            for v in o.data.vertices: v.co.y += dy
            P = [v.co.copy() for v in o.data.vertices]
            ix = lambda x: int(math.floor(x / cell)); kxs = range(ix(min(p.x for p in P)) - 2, ix(max(p.x for p in P)) + 3)
            kzs = range(ix(min(p.z for p in P)) - 2, ix(max(p.z for p in P)) + 3)
            cape_y = {}
            for p in P:
                k = (ix(p.x), ix(p.z)); cape_y[k] = min(cape_y.get(k, 9), p.y)
            need = {}
            for kx_ in kxs:
                for kz_ in kzs:
                    s_ = max([surf.get((kx_ + i, kz_ + j), -9) for i in (-1, 0, 1) for j in (-1, 0, 1)])
                    c_ = cape_y.get((kx_, kz_))
                    need[(kx_, kz_)] = max(0.0, s_ + 0.04 - c_) if c_ is not None and s_ > -9 else 0.0
            for kx_ in kxs:   # carry down
                run = 0.0
                for kz_ in reversed(kzs):
                    run = max(need[(kx_, kz_)], run * 0.96); need[(kx_, kz_)] = run
            for _ in range(2):   # blur
                need = {k: sum(need.get((k[0] + i, k[1] + j), 0.0) * w for (i, j), w in
                               (((0, 0), 0.4), ((1, 0), 0.15), ((-1, 0), 0.15), ((0, 1), 0.15), ((0, -1), 0.15))) for k in need}
            def field(x, z):
                fx, fz = x / cell - 0.5, z / cell - 0.5; x0, z0_ = int(math.floor(fx)), int(math.floor(fz)); u, w = fx - x0, fz - z0_
                g = lambda i, j: need.get((x0 + i, z0_ + j), 0.0)
                return g(0, 0) * (1 - u) * (1 - w) + g(1, 0) * u * (1 - w) + g(0, 1) * (1 - u) * w + g(1, 1) * u * w
            pushed = 0
            for v in o.data.vertices:
                d_ = field(v.co.x, v.co.z)
                if d_ > 0.002: v.co.y += d_; pushed += 1
            if a.yoke_seat:
                # --yoke-seat (Ashmira, real-build review 2026-12-05: "air between the cape's yoke and her shoulders"; the cape
                # touched nothing but the tail, tear_check float): the top band is drawn in onto the back and shoulders, its
                # inside 1.2 cm off the surface, fading out over the next 20 cm down so the cloth still hangs free below
                P2 = [v.co.copy() for v in o.data.vertices]; cy2 = {}
                for p in P2:
                    k = (ix(p.x), ix(p.z)); cy2[k] = min(cy2.get(k, 9), p.y)
                pull = {}
                for k, c_ in cy2.items():
                    s_ = max([surf.get((k[0] + i, k[1] + j), -9) for i in (-1, 0, 1) for j in (-1, 0, 1)])
                    pull[k] = min(0.0, s_ + 0.012 - c_) if s_ > -9 else None
                for k in list(pull):   # cells past the body's outline take their nearest neighbour's pull in the row
                    if pull[k] is None:
                        near = [(abs(i), pull.get((k[0] + i, k[1]))) for i in range(-4, 5) if pull.get((k[0] + i, k[1])) is not None]
                        pull[k] = min(near)[1] if near else 0.0
                for _ in range(6):
                    pull = {k: sum(pull.get((k[0] + i, k[1] + j), pull[k]) * w for (i, j), w in
                                   (((0, 0), 0.4), ((1, 0), 0.15), ((-1, 0), 0.15), ((0, 1), 0.15), ((0, -1), 0.15))) for k in pull}
                def pfield(x, z):   # bilinear between cell centres: read per cell, the band came out as a 4 cm accordion
                    fx, fz = x / cell - 0.5, z / cell - 0.5; x0, z0_ = int(math.floor(fx)), int(math.floor(fz)); u, w = fx - x0, fz - z0_
                    g = lambda i, j: pull.get((x0 + i, z0_ + j), 0.0)
                    return g(0, 0) * (1 - u) * (1 - w) + g(1, 0) * u * (1 - w) + g(0, 1) * (1 - u) * w + g(1, 1) * u * w
                zt = max(p.z for p in P2); seated = 0
                for v in o.data.vertices:
                    t_ = min(max(1.0 - (zt - v.co.z - 0.08) / 0.26, 0.0), 1.0); w_ = t_ * t_ * (3 - 2 * t_)   # smooth fade to the free cloth
                    d_ = pfield(v.co.x, v.co.z) * w_
                    if d_ < -0.0005: v.co.y += d_; seated += 1
                print(f"[acc] {key}: yoke seated on the back, {seated} verts drawn in")
            if a.drape:
                # the cape is seated against the BODY, but the built skirt is added after it and stands off the legs: its back
                # hem came through the cape (Solenne 2026-12-11). Below the yoke the cloth leans back by --drape, growing to the hem
                zh = min(v.co.z for v in o.data.vertices)
                for v in o.data.vertices:
                    t_ = min(max((top_z - 0.30 - v.co.z) / max(top_z - 0.30 - zh, 1e-3) * 1.6, 0.0), 1.0); v.co.y += a.drape * t_ * t_ * (3 - 2 * t_)
            # spring chains: K columns across the width, J bones from the top band to the hem
            K, J = a.chains, a.bones
            P = [v.co.copy() for v in o.data.vertices]; lo, hi = bbox(P)
            xs = [lo.x + (hi.x - lo.x) * (0.1 + 0.8 * k / (K - 1)) for k in range(K)]
            z0, z1 = top_z - 0.06, lo.z
            # chain numbers say the kind (Core/Rig/RigChains.cs): capes are 20..29, so the game gives them the cape kind's
            # settings (ground + FloorBand, L043) and collider groups; 0..19 would make them skirts
            base = max([20] + [int(b.name.split("_")[1]) + 1 for b in arm.data.bones if b.name.startswith("sb_") and b.name.count("_") == 2 and 20 <= int(b.name.split("_")[1]) < 30])
            if base + K > 30: sys.exit(f"cape chains sb_{base}..{base + K - 1} leave the cape kind's range 20..29")
            bpy.context.view_layer.objects.active = arm
            bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
            bpy.ops.object.mode_set(mode="EDIT")
            eb = arm.data.edit_bones; inv = mw.inverted()
            chains = []
            for k, x in enumerate(xs):
                pts = []
                for j in range(J + 1):
                    z = z0 + (z1 - z0) * j / J
                    near = [p.y for p in P if abs(p.x - x) < 0.06 and abs(p.z - z) < 0.06]
                    y = (sorted(near)[len(near) // 2] if near else (pts[-1].y if pts else back_y + 0.03))
                    if j > 0:
                        # joints below the band sit --chain-clear behind the body surface: the game's body colliders are fatter
                        # than the mesh, and 15 cm joints on a yoke-seated cape started inside the chest one (Stormbearer
                        # 2026-12-07, PhysicsTests: sb_22_1 5.3 cm in) - pushed apart at the first frame, the cape jumps
                        bys = [p.y for p in BP if abs(p.x - x) < 0.06 and abs(p.z - z) < 0.06]
                        if bys: y = max(y, max(bys) + a.chain_clear)
                    pts.append(Vector((x, y, z)))
                names = []
                for j in range(J + 1):
                    nm = f"sb_{base + k}_{j}"; b = eb.new(nm)
                    h = pts[j]; t = pts[j + 1] if j < J else pts[j] + (pts[j] - pts[j - 1]) * 0.3
                    b.head, b.tail = inv @ h, inv @ t
                    b.parent = eb["spine_03"] if j == 0 else eb[names[-1]]
                    b.use_connect = j > 0; b.use_deform = j < J
                    names.append(nm)
                chains.append(names)
            bpy.ops.object.mode_set(mode="OBJECT")
            for v, p in zip(o.data.vertices, P):
                t = (z0 - p.z) / (z0 - z1) * J
                # across: the two neighbouring chains
                f = (p.x - xs[0]) / (xs[-1] - xs[0]) * (K - 1); f = min(max(f, 0), K - 1)
                k0 = min(int(f), K - 2); wk = [(k0, 1 - (f - k0)), (k0 + 1, f - k0)]
                # along: tent around the bone midpoints
                g = min(max(t - 0.5, 0), J - 1); j0 = min(int(g), J - 2) if J > 1 else 0
                wj = [(j0, 1 - (g - j0)), (j0 + 1, g - j0)] if J > 1 else [(0, 1.0)]
                # the shoulder band: the top --cape-band metres on spine_03 and, toward the sides, the clavicles
                spine = min(max(1 - ((top_z - p.z) - a.cape_band) / 0.06, 0), 1)
                w = {}
                if spine > 0:
                    cl_n = "clavicle_l" if p.x > 0 else "clavicle_r"
                    cl = (min(max((abs(p.x) - 0.05) / 0.12, 0), 1) * 0.6) if cl_n in arm.data.bones else 0.0
                    w["spine_03"] = spine * (1 - cl)
                    if cl > 0: w[cl_n] = spine * cl
                for kk, a_ in wk:
                    for jj, b_ in wj:
                        if a_ * b_ > 0: w[chains[kk][jj]] = w.get(chains[kk][jj], 0) + a_ * b_ * (1 - spine)
                top = sorted(w.items(), key=lambda kv: -kv[1])[:4]; s = sum(x for _, x in top)
                for n, x in top: groups.setdefault(n, []).append((v.index, x / s))
            print(f"[acc] {key}: cape on {K}x{J} chains sb_{base}..{base + K - 1}, scale {kx:.2f}/{kz:.2f}, pushed {pushed} verts off the body")
        else:
            if sock in ("hand_r", "hand_l"):
                # TRELLIS sometimes lays a tall thin item along X or Y (Ashmira's seed-blade came out along Y, so it
                # was scaled 3x by its thickness): stand the long axis up first, the widest slice (guard, head of
                # a mace) in the lower half so the business end points up out of the fist
                ext = hi - lo; ax = max(range(3), key=lambda i: ext[i])
                if ax != 2 and ext[ax] > 1.5 * ext[2]:
                    Rz = Matrix.Rotation(math.radians(90), 4, "X" if ax == 1 else "Y")
                    o.data.transform(Rz @ Matrix.Translation(-(lo + hi) / 2)); o.matrix_world = Matrix()
                    P = verts_w(o); lo, hi = bbox(P)
                    sl = lambda z0, z1: [p for p in P if z0 <= p.z <= z1]
                    def width(ps): return (max(p.x for p in ps) - min(p.x for p in ps)) if ps else 0
                    Lz = hi.z - lo.z; best = max(range(10), key=lambda i: width(sl(lo.z + Lz * i / 10, lo.z + Lz * (i + 1) / 10)))
                    if best >= 5:
                        o.data.transform(Matrix.Rotation(math.radians(180), 4, "X")); P = verts_w(o); lo, hi = bbox(P)
                    print(f"[acc] {key}: long axis {'xyz'[ax]} stood up (widest slice now in the lower half)")
                L = hi.z - lo.z; k = size / L
                grip_f = a.grip.get(key, 0.2)
                gc = [p for p in P if abs((p.z - lo.z) / L - grip_f) < 0.03]
                if not gc:
                    # a grip outside the item (Lune's owl, 2026-12-05: --grip -2.9 seats it on top of her staff, 2.9 owl
                    # heights past the palm along the staff): centred on its lowest slice; --yaw turns it about its own axis
                    gc = [p for p in P if (p.z - lo.z) / L < 0.15]
                    seat_on_prev = True
                gx = sum(p.x for p in gc) / len(gc); gy = sum(p.y for p in gc) / len(gc); gz = lo.z + grip_f * L
                if locals().get("seat_on_prev") and sock in HAND_TOP:
                    # follow the tip of the item already in this hand (a staff's top leans off its axis)
                    gx -= HAND_TOP[sock][0] / k; gy -= HAND_TOP[sock][1] / k
                    seat_on_prev = False
                else:
                    tp = [p for p in P if (p.z - lo.z) / L > 0.94]
                    if tp: HAND_TOP[sock] = ((sum(p.x for p in tp) / len(tp) - gx) * k, (sum(p.y for p in tp) / len(tp) - gy) * k)
                if key in a.slim:
                    # --slim ITEM=F: the haft round the grip F times as thick, easing back to full over the next 10 % of the length,
                    # with a few rings added so it bends in smoothly and the fist has vertices to touch (Solenne's 5.5 cm haft
                    # stuck out of her 8 cm fist on one side or the other)
                    bm_ = bmesh.new(); bm_.from_mesh(o.data); iw = o.matrix_world.inverted()
                    for _ in range(3):
                        le = [e for e in bm_.edges if abs(((o.matrix_world @ ((e.verts[0].co + e.verts[1].co) / 2)).z - gz) / L) < 0.2 and abs((o.matrix_world @ e.verts[0].co).z - (o.matrix_world @ e.verts[1].co).z) > 0.05 * L]
                        if not le: break
                        bmesh.ops.subdivide_edges(bm_, edges=le, cuts=1, use_grid_fill=True)
                        bmesh.ops.triangulate(bm_, faces=[q for q in bm_.faces if len(q.verts) > 3])
                    for v in bm_.verts:
                        w_ = o.matrix_world @ v.co; t_ = min(max((abs(w_.z - gz) / L - 0.05) / 0.08, 0.0), 1.0); t_ = t_ * t_ * (3 - 2 * t_)
                        fz = a.slim[key] * (1 - t_) + t_; v.co = iw @ Vector((gx + (w_.x - gx) * fz, gy + (w_.y - gy) * fz, w_.z))
                    bm_.to_mesh(o.data); bm_.free()
                hb = SOCKETS[sock][0]   # the socket's own hand bone places the item even when --bone binds it elsewhere (Wenna's club rides the forearm)
                d = (head(hb) - head("lowerarm" + hb[4:])).normalized()
                # --lift / --side on a hand item: up into the hand / further out toward the knuckles (a body made with a closed fist
                # has its fist's centre above the palm of the open library hand: Solenne's haft ran under her fist)
                palm = head(hb) + d * (0.06 + a.side.get(key, 0.0)) + Vector((0, 0, -0.015 + a.lift.get(key, 0.0)))
                R = Matrix.Rotation(math.radians(90), 4, "X")   # up (+Z) -> forward (-Y)
                if key in a.along:
                    # --along (Wren's lantern, wave 1): up (+Z) -> back toward the wrist (-d), so the item hangs below the fist
                    # from its top (grip near 1) when the arm hangs; pointed forward it stuck out level in Idle_Loop
                    R = Vector((0, 0, 1)).rotation_difference(-d).to_matrix().to_4x4()
                Y = Matrix.Rotation(math.radians(a.yaw.get(key, 0.0)), 4, "Z")   # about the item's own long axis
                sfx = hb[4:]   # "_r" / "_l"
                fist = None
                if ("index_01" + sfx) in arm.data.bones and ("pinky_01" + sfx) in arm.data.bones:
                    # the fist line: pinky knuckle -> index knuckle. Every clip aims a held weapon along it, so a tip pointed
                    # straight forward sat 16-18 degrees off it and crossed the face in the hero's own moves (Stormbearer's
                    # spear, Zephyrine's blades, action-sets 2026-12-05). Hand items now follow it unless --aim or --along.
                    fist = (head("index_01" + sfx) - head("pinky_01" + sfx)).normalized()
                    if fist.y > 0: fist = -fist
                if key in a.aim:   # --aim OUT,DOWN: the forward tip turned toward the outside of that hand, then down (world axes)
                    out_d, down_d = a.aim[key]; side = 1.0 if head(hb).x > 0 else -1.0
                    R = Matrix.Rotation(math.radians(out_d) * side, 4, "Z") @ Matrix.Rotation(math.radians(down_d), 4, "X") @ R
                elif fist is not None and key not in a.along:
                    R = Vector((0, -1, 0)).rotation_difference(fist).to_matrix().to_4x4() @ R
                if fist is not None and key not in a.along:
                    ax = (R.to_3x3() @ Vector((0, 0, 1))).normalized(); off = math.degrees(ax.angle(fist))
                    print(f"[acc] {key}: axis {off:.1f} deg off the {hb} fist line" + (" - WARN over 5 deg: its clips will aim it elsewhere" if off > 5 else ""))
                M = Matrix.Translation(palm) @ R @ Matrix.Scale(k, 4) @ Y @ Matrix.Translation(Vector((-gx, -gy, -gz)))
            elif sock in ("fist_r", "fist_l"):
                # a closed fist generated as its own part (wave R1, Wenna): the body's open hand is cut away at rig time
                # (trim_faces) and the fist takes its place, rigid on the hand bone. The image shows the wrist stump at the
                # bottom (-Z) and the thumb toward the viewer (-Y): wrist -> knuckles runs out along the arm (the hand bone's
                # direction), the thumb stays forward; --size is the fist's largest extent, its centre sits 5 cm past the wrist
                if key in a.yaw or key in a.pitch:   # a fist TRELLIS laid another way: --pitch about X, then --yaw about Z
                    o.data.transform(Matrix.Rotation(math.radians(a.yaw.get(key, 0.0)), 4, "Z") @ Matrix.Rotation(math.radians(a.pitch.get(key, 0.0)), 4, "X"))
                    o.matrix_world = Matrix(); P = verts_w(o); lo, hi = bbox(P)
                k = size / max(hi - lo); c = (lo + hi) / 2
                d = (head(bname) - head("lowerarm" + bname[4:])).normalized()
                R = Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
                M = Matrix.Translation(head(bname) + d * a.lift.get(key, 0.05)) @ R @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
                print(f"[acc] {key}: fist on {bname}, extent {max(hi - lo) * k:.3f} m")
            elif sock in ("shoulder_l", "shoulder_r"):
                # a layered pauldron (Maelis, regen-b 2026-12-05: his portrait's scale pauldrons) rigid on the upper arm,
                # so it rides the arm. TRELLIS lays the part its own way (Maelis's came back dome up, long axis along Y),
                # so the frame comes from the geometry: the dome F is the thinnest axis, pointing away from the flat open
                # side (the side with more vertices at its extreme); the long axis D runs from the cap (the end whose dome
                # stands higher) to the plates. The cap goes to the shoulder joint, the plates run down the arm (toward
                # the elbow), the dome faces up-and-out of the arm; its inside sits on the arm's surface.
                # --size = length cap -> plates (default 0.26 m); --lift ITEM=m pushes it further out of the surface.
                n = len(P); cen = sum(P, Vector()) / n; ext3 = hi - lo
                ia = sorted(range(3), key=lambda i: ext3[i]); fi, di = ia[0], ia[2]
                e = [Vector([1.0 if j == i else 0.0 for j in range(3)]) for i in range(3)]
                tol = 0.06 * ext3[fi]
                n_lo = sum(1 for p in P if p[fi] < lo[fi] + tol); n_hi = sum(1 for p in P if p[fi] > hi[fi] - tol)
                F = e[fi] if n_lo >= n_hi else -e[fi]
                q = 0.25 * ext3[di]
                h_lo = max((p - cen).dot(F) for p in P if p[di] < lo[di] + q); h_hi = max((p - cen).dot(F) for p in P if p[di] > hi[di] - q)
                D = e[di] if h_lo >= h_hi else -e[di]   # from the higher (cap) end toward the plates
                if key in a.rev: D = -D   # the guess was wrong for this part: the cap is the other end
                S = D.cross(F)
                ext = [(p - cen).dot(D) for p in P]; L = max(ext) - min(ext); k = size / L
                ua, la = head(bname), head("lowerarm" + bname[8:])
                A = (la - ua).normalized()
                O = Vector((0, 0, 1)); O = (O - A * O.dot(A)).normalized()
                Rm = (Matrix((A, O, A.cross(O))).transposed() @ Matrix((D, F, S))).to_4x4()   # D -> A, F -> O, S -> A x O
                # the cap end of the item, measured along D from its centre
                cap_off = -min(ext)
                anchor = ua + A * (cap_off * k - size * 0.4)   # straddles the joint: the cap over the shoulder top, the plates over the deltoid
                # the arm's own top surface under the plates: body vertices within 10 cm of the arm axis, from the joint outward
                # (measured inboard too, the trapezius held the shell 4-6 cm off the arm and it drifted loose in motion; tear_check)
                # the arm = body vertices skinned mostly to this upper arm (a distance test also caught the chest and lat of
                # an A-pose body and read the arm as 21 cm wide)
                gi_ = body.vertex_groups[bname].index
                ARM = [BP[v.index] for v in body.data.vertices if any(g.group == gi_ and g.weight > 0.5 for g in v.groups)] or BP
                seg = [p for p in ARM if (p - ua).cross(A).length < 0.10 and 0.0 < (p - ua).dot(A) < size * 0.5]
                surf = max([(p - ua - A * (p - ua).dot(A)).dot(O) for p in seg] or [0.06])
                inner = min((p - cen).dot(F) for p in P) * k   # the shell's open side, below its centre (negative)
                thick = (max((p - cen).dot(F) for p in P) * k) - inner
                # flattened to 0.8 of its dome height and seated 3 cm into the arm: at full height and 1.2 cm the shell stood
                # off a hanging arm like an empty hood and the camera looked into its underside (review round 4)
                # and narrowed across the arm to the arm's own width + 3 cm: wider, its rim hooped clear of a lowered arm and
                # the background showed under it from behind (review round 5)
                FLAT = 0.55; inner *= FLAT; thick *= FLAT   # 0.8 still left the arch between cap and plate rim hollow from behind
                wid = (max((p - cen).dot(S) for p in P) - min((p - cen).dot(S) for p in P)) * k
                # the arm's width below the deltoid (near the joint the chest and lat are within reach and read as 21 cm)
                segw = [p for p in ARM if (p - ua).cross(A).length < 0.10 and size * 0.36 < (p - ua).dot(A) < size * 0.6]
                armw = 2 * max([abs((p - ua).dot(A.cross(O))) for p in segw] or [0.07]) + 0.03
                NARROW = min(1.0, max(0.6, armw / wid))
                pos = anchor + O * (surf - inner - 0.035 + a.lift.get(key, 0.0))
                M = Matrix.Translation(pos) @ Rm @ Matrix.Scale(k, 4) @ Matrix.Scale(FLAT, 4, F) @ Matrix.Scale(NARROW, 4, S) @ Matrix.Translation(-cen)
                # tilted about the shoulder top so the lower plates come down onto the arm where it thins below the deltoid:
                # level, they hung 8 cm clear of the arm like a wing and the background showed between (round 5/6)
                out_len = size * 0.6
                seg2 = [p for p in ARM if (p - ua).cross(A).length < 0.10 and out_len * 0.6 < (p - ua).dot(A) < out_len]
                surf2 = max([(p - ua - A * (p - ua).dot(A)).dot(O) for p in seg2] or [surf])
                tilt = min(max(math.atan2(surf - surf2 + 0.02, out_len * 0.8), 0.0), math.radians(32))
                piv = ua + O * surf; axis_ = A.cross(O)
                Rt = Matrix.Rotation(tilt, 4, axis_)
                if (Rt @ A).dot(O) > 0: Rt = Matrix.Rotation(-tilt, 4, axis_)
                M = Matrix.Translation(piv) @ Rt @ Matrix.Translation(-piv) @ M
                print(f"[acc] {key}: pauldron width {wid:.3f} m -> x{NARROW:.2f} (arm {armw:.3f} m), tilted {math.degrees(tilt):.0f} deg onto the arm (surface {surf:.3f} -> {surf2:.3f} m)")
                print(f"[acc] {key}: pauldron on {bname}, length {size:.2f} m, arm surface {surf:.3f} m, thickness {thick:.3f} m")
            elif sock == "shield":
                # a shield strapped to the OUTER forearm (owner rule 2026-12-04: the back of the arm, away from the body,
                # face out; never the inner forearm or floating in the hand). In the bind T-pose the palms face down, so the
                # back of the forearm faces up (+Z); --shield-roll turns that side about the forearm if a rig differs.
                # The shield's height runs along the forearm (its top toward the elbow), its face points out of the arm,
                # and its back touches the forearm surface.
                # the face is the item's thinnest axis: TRELLIS laid Brega's wheel with its face along X (owner: "wrong
                # angle", sheet 2026-12-05); turn that axis to -Y (the face direction the rest of this branch assumes)
                ext = hi - lo; thin = min(range(3), key=lambda i: ext[i])
                if thin != 1:
                    o.data.transform(Matrix.Rotation(math.radians(-90), 4, "Z") if thin == 0 else Matrix.Rotation(math.radians(90), 4, "X"))
                    o.matrix_world = Matrix(); P = verts_w(o); lo, hi = bbox(P)
                    print(f"[acc] {key}: face axis {'xyz'[thin]} turned to -Y")
                L = max(hi.x - lo.x, hi.z - lo.z); k = size / L; c = (lo + hi) / 2
                ax = (head("hand_l") - head("lowerarm_l")).normalized()
                # "out": --shield-out (the bind direction that faces straight out from the body, level, in Idle_Loop:
                # models/_shield_out.mjs), else the back of the forearm in the T-pose (+Z); --shield-roll turns it
                out = Vector(tuple(float(x) for x in a.shield_out[key].split(","))) if key in a.shield_out else Vector((0, 0, 1))
                out = (out - ax * out.dot(ax)).normalized()
                out = Matrix.Rotation(math.radians(a.shield_roll), 3, ax) @ out
                # centred on the middle of the forearm (owner, 2026-12-05: between wrist and elbow), its hub on the forearm axis
                fa = head("lowerarm_l") + (head("hand_l") - head("lowerarm_l")) * a.grip.get(key, 0.5)   # --grip ITEM=F along the forearm (elbow 0 -> wrist 1)
                # the forearm's own surface along "out": the body vertices nearest the forearm segment, furthest out
                seg = [p for p in BP if (p - fa).cross(ax).length < 0.09 and abs((p - fa).dot(ax)) < 0.08]
                surf = max([(p - fa).dot(out) for p in seg] or [0.045])
                up = -ax   # the shield's top toward the elbow: a heater's point hangs down when the arm hangs (point-up looked wrong)
                Rm = Matrix((((-out).cross(up)), -out, up)).transposed().to_4x4()   # columns: X <- (-F) x U, Y <- -F, Z <- U
                M = Matrix.Translation(fa + out * (surf + (hi.y - lo.y) * k / 2 - 0.01 + a.lift.get(key, 0.0))) @ Rm @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
                print(f"[acc] {key}: shield on the outer forearm, out {tuple(round(x, 2) for x in out)}, forearm surface {surf:.3f} m")
            elif sock == "shield_arm":   # legacy: face along the forearm (Holt's cauldron, Brega); shields use "shield"
                L = max(hi.x - lo.x, hi.z - lo.z); k = size / L; c = (lo + hi) / 2
                fa = (head("lowerarm_l") + head("hand_l")) / 2
                R = Matrix.Rotation(math.radians(90), 4, "Z")   # face (-Y) -> outward (+X)
                M = Matrix.Translation(fa + Vector((0.06 + (hi.y - lo.y) * k / 2, 0, 0))) @ R @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
            elif sock == "mantle":
                # a ring-shaped shoulder mantle (Holt's fur collar, 2026-12-04): the ring's opening (the centre of its
                # top band) goes round the neck, its width = --size (default 1.35 x the shoulder span), its top
                # --lift above the neck joint (default 0.03 m); rigid on spine_03 so it can't stretch with the arms
                tb = [p for p in P if p.z > hi.z - 0.12 * (hi.z - lo.z)]
                c = Vector((sum(p.x for p in tb) / len(tb), sum(p.y for p in tb) / len(tb), hi.z))
                span = (head("upperarm_l") - head("upperarm_r")).length
                k = a.size.get(key, span * 1.35) / (hi.x - lo.x)
                nk = head("neck_01") if "neck_01" in arm.data.bones else head("Head")
                M = Matrix.Translation(Vector((nk.x, nk.y + a.fwd.get(key, 0.0), nk.z + a.lift.get(key, 0.03)))) @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
                print(f"[acc] {key}: mantle bbox {tuple(round(x, 3) for x in lo)}..{tuple(round(x, 3) for x in hi)} opening {tuple(round(x, 3) for x in c)} neck {tuple(round(x, 3) for x in nk)} span {span:.3f} k {k:.3f}")
            elif sock == "head_top":
                k = size / (hi.x - lo.x); c = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
                hp = head(bname) + b_off(off) * 0.0
                top = max(p.z for p in BP if (Vector((p.x, p.y)) - Vector((hp.x, hp.y))).length < 0.12)
                # --lift: higher (a crown that floats), --fwd: back, --pitch: its front edge down (Morwenna's ring of thorns)
                M = Matrix.Translation(Vector((hp.x, hp.y + a.fwd.get(key, 0.0), top - 0.03 + a.lift.get(key, 0.0)))) @ Matrix.Rotation(math.radians(a.pitch.get(key, 0.0)), 4, "X") @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
            else:
                if key in a.yaw or key in a.pitch:
                    # --pitch / --yaw on a rigid item (wave R1): TRELLIS lays an item seen from behind its own way (L048):
                    # Wenna's shell came back lying dome-up (--pitch -90 stands it with the dome out of the back), the
                    # rocket pack with its straps toward +X (--yaw -90), the glider wings with their outside toward -Y (--yaw 180)
                    o.data.transform(Matrix.Rotation(math.radians(a.yaw.get(key, 0.0)), 4, "Z") @ Matrix.Rotation(math.radians(a.pitch.get(key, 0.0)), 4, "X"))
                    o.matrix_world = Matrix(); P = verts_w(o); lo, hi = bbox(P)
                L = max(hi - lo); k = size / L; c = (lo + hi) / 2
                pos = head(bname) + b_off(off) + Vector((a.side.get(key, 0.0), a.fwd.get(key, 0.0), a.lift.get(key, 0.0)))
                if sock == "back":
                    # seat it on the back (wave R1: Wenna's shell, Fennick's rocket pack, Astrid's wings): its front face sinks
                    # 1.5 cm into the body surface behind the spine where it overlaps, so no gap shows and nothing floats
                    zlo, zhi = pos.z - (c.z - lo.z) * k, pos.z + (hi.z - c.z) * k
                    xw = min(0.18, (hi.x - lo.x) * k / 2)
                    # the median over 4 cm slices of the deepest back point: a hump, the hair or the back of a big head in
                    # a few slices (Fennick's hair put his pack 10 cm off his back) does not hold the item off the back
                    sl = {}
                    for p in BP:
                        if abs(p.x - pos.x) < xw and zlo < p.z < zhi:
                            kz = int((p.z - zlo) / 0.04); sl[kz] = max(sl.get(kz, -9.0), p.y)
                    if sl:
                        ys = sorted(sl.values()); yb = ys[len(ys) // 2]
                        pos.y = yb - 0.015 + (c.y - lo.y) * k + a.fwd.get(key, 0.0)
                        print(f"[acc] {key}: seated on the back surface y {yb:.3f} (median of {len(ys)} slices, deepest {ys[-1]:.3f}; z {zlo:.2f}..{zhi:.2f})")
                M = Matrix.Translation(pos) @ Matrix.Scale(k, 4) @ Matrix.Translation(-c)
            o.matrix_world = M @ o.matrix_world
            bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            if form:
                swap = "acc_" + form
                bpy.context.view_layer.objects.active = arm
                bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True)
                bpy.ops.object.mode_set(mode="EDIT")
                eb = arm.data.edit_bones; inv = mw.inverted()
                if swap not in eb:
                    sb_ = eb.new(swap); hb_ = eb[bname]
                    sb_.head, sb_.tail, sb_.roll = hb_.head.copy(), hb_.tail.copy(), hb_.roll
                    sb_.parent = hb_; sb_.use_deform = True
                bpy.ops.object.mode_set(mode="OBJECT")
                groups[swap] = [(v.index, 1.0) for v in o.data.vertices]
                print(f"[acc] {key}: rigid on swap bone {swap} under {bname} ({sock}), {len(o.data.vertices)} verts, scale {k:.3f}")
            elif sock in ("shoulder_l", "shoulder_r") and ("clavicle" + bname[8:]) in arm.data.bones:
                # the cap rides the clavicle, the lower plates the upper arm (review: bound 100% to the upper arm, the pad
                # slid down to mid-arm when the arm hung and read as an armband under a bare shoulder)
                cb = "clavicle" + bname[8:]; cap_pt = ua + A * (-size * 0.4); gu, gc_ = [], []
                for v in o.data.vertices:
                    # only what lies inboard of the shoulder joint rides the clavicle; from 2 cm outboard everything is the
                    # arm's (round 5: the outboard half on the clavicle stayed level while the arm hung: a hollow hoop)
                    d_ = (v.co - ua).dot(A)
                    wc = 0.6 * min(max((0.02 - d_) / 0.08, 0.0), 1.0)
                    if wc > 0: gc_.append((v.index, wc))
                    gu.append((v.index, 1.0 - wc))
                groups.setdefault(bname, []).extend(gu); groups.setdefault(cb, []).extend(gc_)
                print(f"[acc] {key}: pauldron weights split {cb} (cap) / {bname} (plates), {len(o.data.vertices)} verts, scale {k:.3f}")
            else:
                groups[bname] = [(v.index, 1.0) for v in o.data.vertices]
                print(f"[acc] {key}: rigid on {bname} ({sock}), {len(o.data.vertices)} verts, scale {k:.3f}")
            if lash:
                add_lash(a, o, arm, bname, key, groups, head)
        if not hang: o.vertex_groups.clear()
        for n, lst in groups.items():
            vg = o.vertex_groups.new(name=n)
            for i, w in lst: vg.add([i], w, "REPLACE")
        o.data.materials.clear()
        for m in list(o.modifiers): o.modifiers.remove(m)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True); body.select_set(True); bpy.context.view_layer.objects.active = body
        bpy.ops.object.join()

    if a.tail:
        add_tail(a, arm, body, atlas, slot_rect(len(a.items)), AW, H, uv_name, head, BP)
    if a.skirt:
        if a.skirt_vent > 0:
            # coat tails (Pike, 2026-12-05): two panels split at the centre back, each on half the chains; a full ring read as a barrel
            g_, v_ = math.radians(a.skirt_gap) / 2, math.radians(a.skirt_vent) / 2
            for arc_ in ((g_, math.pi - v_), (math.pi + v_, 2 * math.pi - g_)):
                add_skirt(a, arm, body, atlas, slot_rect(len(a.items) + (1 if a.tail else 0)), AW, H, uv_name, head, BP, arc=arc_, K_=max(2, a.skirt_k // 2))
        else:
            add_skirt(a, arm, body, atlas, slot_rect(len(a.items) + (1 if a.tail else 0)), AW, H, uv_name, head, BP)
    if a.hook:
        add_hook(a, arm, body, atlas, slot_rect(len(a.items) + (1 if a.tail else 0) + (1 if a.skirt else 0) + (1 if a.pauldrons else 0)), AW, H, uv_name, head)
    if a.pauldrons:
        add_pauldrons(a, arm, body, atlas, slot_rect(len(a.items) + (1 if a.tail else 0) + (1 if a.skirt else 0)), AW, H, uv_name, head)

    os.makedirs(a.out, exist_ok=True)
    out = os.path.join(a.out, f"SB_Hero_{a.hero_id}_HD")
    atlas.save(out + "_albedo.jpg", quality=88, optimize=True)
    if gatlas: gatlas.save(out + "_glow.png")
    mat = bpy.data.materials.new("M_Hero_HD"); body.data.materials.clear(); body.data.materials.append(mat)
    for o in bpy.context.scene.objects: o.select_set(False)
    arm.select_set(True); body.select_set(True)
    bpy.ops.export_scene.gltf(filepath=out + ".glb", export_format="GLB", use_selection=True, export_skins=True, export_animations=False,
                              export_apply=False, export_yup=True, export_materials="PLACEHOLDER")
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    print(f"[acc] {a.hero_id}: {tris} tris, {len(arm.data.bones)} bones, atlas {AW}x{H}, {os.path.getsize(out + '.glb') // 1024} KB")


if __name__ == "__main__":
    main()
