"""Cuts a stone or plated body into solid pieces at its joints (Obrecht the golem, 2026-12-11; used by i3d_rig.py: BATCH[...]["stones"]).

Stone does not stretch, so a golem's limbs are not skin: each limb piece is cut free at the seam it already shows, both sides of the
cut are closed with a dome round the joint (a ball in a socket: no gap opens when the limb turns), and the piece follows one bone.
The trunk and head stay one soft piece. stones = [(joint, (x, y, z) on the cut, normal toward the hand or foot, region test)] for the
LEFT side (+x, z up, facing -y); mirrored for the right. The rig's joint moves to the middle of the cut."""
import bmesh, math
from mathutils import Vector

BONES = {"shoulder": "upperarm", "elbow": "lowerarm", "wrist": "hand", "hip": "thigh", "knee": "calf", "ankle": "foot"}


def blunt_toes(ob, h=0.13, y0=-0.05, y1=-0.20, below=0.22):
    """Feet that run out to a thin edge read as spikes when the hero kneels: the front of each foot is raised to a thick round toe (metres)."""
    me = ob.data; mw = ob.matrix_world; mi = mw.inverted(); P = [mw @ v.co for v in me.vertices]
    for side in (1, -1):
        ix = [i for i, p in enumerate(P) if p.x * side > 0 and p.z < below and p.y < y0]; tip = min(P[i].y for i in ix); top = {}
        for i in ix: k = int((y0 - P[i].y) / 0.02); top[k] = max(top.get(k, 0.01), P[i].z)
        n = max(top) + 1; t = [top.get(k) or top[min(top, key=lambda q: abs(q - k))] for k in range(n)]
        want = lambda y: h if y > y1 else h * math.sqrt(max(0.0, 1 - ((y1 - y) / (y1 - tip + 0.012)) ** 2))
        s = [min(3.0, max(1.0, want(y0 - 0.02 * (k + 0.5)) / t[k])) for k in range(n)]; s = [(s[max(k - 1, 0)] + 2 * s[k] + s[min(k + 1, n - 1)]) / 4 for k in range(n)]
        for i in ix:
            f = (y0 - P[i].y) / 0.02 - 0.5; a = min(max(int(f), 0), n - 1); b = min(a + 1, n - 1); q = min(max(f - a, 0.0), 1.0); e = min(1.0, (y0 - P[i].y) / 0.05)
            me.vertices[i].co = mi @ Vector((P[i].x, P[i].y, P[i].z * (1 + (s[a] * (1 - q) + s[b] * q - 1) * e)))
    me.update()


def cut(ob, stones, joints, round_=0.8, rings=2):
    mw = ob.matrix_world; mi = mw.inverted(); bm = bmesh.new(); bm.from_mesh(ob.data); bm.transform(mw); uvl = bm.loops.layers.uv.active; dome = bm.faces.layers.int.new("sj_dome")
    for joint, pt, nrm, test in stones:
        for side in (1, -1):
            p0 = Vector((side * pt[0], pt[1], pt[2])); no = Vector((side * nrm[0], nrm[1], nrm[2])).normalized(); inside = lambda c: test(Vector((side * c.x, c.y, c.z)))
            fs = [f for f in bm.faces if inside(f.calc_center_median()) and abs((f.calc_center_median() - p0).dot(no)) < 0.12]
            bmesh.ops.bisect_plane(bm, geom=fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}), plane_co=p0, plane_no=no, dist=1e-5)
            on = lambda v: abs((v.co - p0).dot(no)) < 2e-5 and inside(v.co)
            before = {e for e in bm.edges if e.is_boundary}; es = [e for e in bm.edges if on(e.verts[0]) and on(e.verts[1]) and len(e.link_faces) == 2]
            bmesh.ops.split_edges(bm, edges=es); left = {e for e in bm.edges if e.is_boundary and e not in before}; mids = []; n = 0
            while left:
                loop = [left.pop()]; st = list(loop)
                while st:
                    for v in st.pop().verts:
                        for e in v.link_edges:
                            if e in left: left.discard(e); loop.append(e); st.append(e)
                ring = [loop[0].verts[0]]; e = loop[0]; v = e.other_vert(ring[0])
                while v is not ring[0]:
                    ring.append(v); e = next((x for x in v.link_edges if x.is_boundary and x is not e and x in loop), None)
                    if e is None: raise SystemExit(f"[stones] {joint} {side}: the cut is not a closed ring; move the plane or the region")
                    v = e.other_vert(v)
                if len(ring) != len(loop): raise SystemExit(f"[stones] {joint} {side}: the cut crosses itself")
                c = sum((v.co for v in ring), Vector()) / len(ring); r = sum((v.co - c).length for v in ring) / len(ring)
                f0 = loop[0].link_faces[0]; out = -1 if (f0.calc_center_median() - p0).dot(no) > 0 else 1   # the dome points away from its own piece
                if r < 0.02: round_h = 0.0
                else: round_h = r * round_
                # the dome's paint is its own dark swatch (paint(), below): the ring's points lie on many islands of the picture, and
                # faces between them would show everything that lies between the islands
                nr = len(ring); uc = Vector((0.5, 0.5)); disc = lambda q, rr: uc + Vector((math.cos(2 * math.pi * q / nr), math.sin(2 * math.pi * q / nr))) * (0.45 * rr)
                mat = f0.material_index; prev, pu, ids = ring, [disc(q, 1) for q in range(nr)], list(range(nr))
                for k in range(1, rings + 1):   # the first ring has a quarter of the cut's points: the dome is hidden most of the time
                    t = math.pi / 2 * k / (rings + 1); N = len(prev); m = max(10, N // 4) if k == 1 else N; pick = [int(q * N / m) for q in range(m)] if k == 1 else range(N)
                    ids = [ids[q] for q in pick]; src = [ring[q] for q in ids]; cu = [disc(q, math.cos(t)) for q in ids]
                    cur = [bm.verts.new(c + (v.co - c) * math.cos(t) + no * out * round_h * math.sin(t)) for v in src]; made = []
                    at = [max(q for q in range(m) if pick[q] <= i) for i in range(N)]
                    for i in range(N):
                        i2 = (i + 1) % N; a, b = at[i], at[i2]; made.append(((prev[i], prev[i2], cur[a]), (pu[i], pu[i2], cu[a])))
                        if b != a: made.append(((prev[i2], cur[b], cur[a]), (pu[i2], cu[b], cu[a])))
                    for vs, us in made:
                        f = bm.faces.new(vs); f.smooth = True; f.material_index = mat; f[dome] = 1
                        for l, uv in zip(f.loops, us): l[uvl].uv = uv
                    prev, pu = cur, cu
                tip = bm.verts.new(c + no * out * round_h)
                for i in range(len(prev)):
                    f = bm.faces.new((prev[i], prev[(i + 1) % len(prev)], tip)); f.smooth = True; f.material_index = mat; f[dome] = 1
                    for l, uv in zip(f.loops, (pu[i], pu[(i + 1) % len(prev)], uc)): l[uvl].uv = uv
                mids.append((r, c)); n += 1
            if n < 2: raise SystemExit(f"[stones] {joint} {side}: {n} ring, expected 2 (one for each side of the cut): part of the joint lies outside the region")
            r, c = max(mids, key=lambda m: m[0]); joints[joint + ("_l" if side > 0 else "_r")] = tuple(c); print(f"[stones] {joint} {'l' if side > 0 else 'r'}: ring radius {r * 100:.1f} cm, joint {c.x:.3f} {c.y:.3f} {c.z:.3f}")
    # chips: a spike or fold the plane also crossed
    left = set(bm.verts); chips = []
    while left:
        st = [left.pop()]; comp = list(st)
        while st:
            for e in st.pop().link_edges:
                for v in e.verts:
                    if v in left: left.discard(v); comp.append(v); st.append(v)
        if len(comp) < 60: chips += comp
    bmesh.ops.delete(bm, geom=chips, context="VERTS"); print(f"[stones] {len(chips)} points of chips dropped")
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    print(f"[stones] {len(bm.faces)} faces, open edges {sum(1 for e in bm.edges if e.is_boundary)}"); bm.transform(mi); bm.to_mesh(ob.data); ob.data.update(); bm.free()


def bind(ob, stones, joints):
    """Each piece on its own bone; the trunk (the biggest piece) loses what the limb bones held of it."""
    me = ob.data; mw = ob.matrix_world; par = list(range(len(me.vertices)))
    def find(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for e in me.edges: par[find(e.vertices[0])] = find(e.vertices[1])
    comp = {}
    for i in range(len(par)): comp.setdefault(find(i), []).append(i)
    names = [BONES[s[0]] for s in stones]; seg = {}
    J = {k: (Vector((v[0], 0, v[1])) if len(v) == 2 else Vector(v)) for k, v in joints.items()}
    for s in "lr":
        for a, b, n in (("shoulder", "elbow", "upperarm"), ("elbow", "wrist", "lowerarm"), ("wrist", "handend", "hand"), ("hip", "knee", "thigh"), ("knee", "ankle", "calf"), ("ankle", "toe", "foot")):
            if n in names: seg[f"{n}_{s}"] = (J[f"{a}_{s}"] + J[f"{b}_{s}"]) / 2
    vg = ob.vertex_groups; big = max(comp, key=lambda k: len(comp[k])); limb = tuple(names); got = []
    mid = {k: sum((mw @ me.vertices[i].co for i in vs), Vector()) / len(vs) for k, vs in comp.items() if k != big}; owner = {}
    for d, k, n in sorted(((mid[k] - seg[n]).length, k, n) for k in mid for n in seg):   # nearest pairs first, each piece and bone once
        if k not in owner and n not in owner.values(): owner[k] = n
    for k, vs in comp.items():
        if k == big:
            for i in vs:
                w = {vg[g.group].name: g.weight for g in me.vertices[i].groups}; keep = {n: x for n, x in w.items() if not n.startswith(limb)}; t = sum(keep.values())
                for n in w: vg[n].remove([i])
                if t < 1e-4: keep, t = {"spine_03" if (mw @ me.vertices[i].co).z > J["spine_03"].z else "pelvis": 1.0}, 1.0
                for n, x in keep.items(): vg[n].add([i], x / t, "REPLACE")
            continue
        b = owner[k]; got.append(b)
        for g in vg: g.remove(vs)
        (vg.get(b) or vg.new(name=b)).add(vs, 1.0, "REPLACE")
        if b.startswith("calf") and "foot" not in names:   # no cut at the ankle: a foot is thinner than the shin, whose ball came out through the sole
            z0 = J["ankle_" + b[-1]].z; f = vg.get("foot" + b[-2:]) or vg.new(name="foot" + b[-2:]); c = vg[b]
            for i in vs:
                t = min(max((z0 + 0.16 - (mw @ me.vertices[i].co).z) / 0.18, 0.0), 1.0); t = t * t * (3 - 2 * t)
                if t > 0: f.add([i], t, "REPLACE"); c.add([i], 1 - t, "REPLACE")
    print(f"[stones] {len(comp)} pieces, each on one bone: {' '.join(sorted(got))}"); assert sorted(got) == sorted(seg), "a piece is missing or double"


def paint(ob, im, tone=100):
    """The domes' paint: a round stone, dark at the rim where it meets the cut, in an unused square of the picture. Returns its box (x, y, size)."""
    from PIL import Image, ImageDraw
    import random
    me = ob.data; uv = me.uv_layers.active.data; tag = me.attributes["sj_dome"].data; W, H = im.size; cov = Image.new("L", (W // 8, H // 8), 0); dr = ImageDraw.Draw(cov)
    for p in me.polygons:
        if not tag[p.index].value: dr.polygon([(uv[l].uv[0] * W / 8, (1 - uv[l].uv[1]) * H / 8) for l in p.loop_indices], fill=255, outline=255)
    cp = cov.load()
    for cells in (12, 10, 8, 6, 5, 4, 3):
        n = cells + 1; at = next(((x, y) for y in range(1, cov.height - n) for x in range(1, cov.width - n) if not any(cp[x + i, y + j] for i in range(-1, n) for j in range(-1, n))), None)
        if at: break
    else: raise SystemExit("[stones] no free square in the picture for the joints' paint")
    x, y, s = at[0] * 8, at[1] * 8, cells * 8; px = im.load(); rnd = random.Random(4); pts = [(rnd.random(), rnd.random(), rnd.uniform(0.9, 1.1)) for _ in range(7)]
    for j in range(s):
        for i in range(s):
            u, v = (i + .5) / s, (j + .5) / s; d = sorted((math.hypot(u - a, v - b), k) for a, b, k in pts); r = math.hypot(u - .5, v - .5) / 0.45
            k = d[0][1] * (0.6 if (d[1][0] - d[0][0]) * s < 1.6 else 1) * rnd.uniform(0.9, 1.1) * (1 - 0.45 * min(max((r - 0.88) / 0.12, 0), 1)); px[x + i, y + j] = tuple(int(tone * k * c) for c in (1.04, 1, 0.96))
    for p in me.polygons:
        if tag[p.index].value:
            for l in p.loop_indices: u, v = uv[l].uv; uv[l].uv = ((x + u * s) / W, 1 - (y + v * s) / H)
    me.attributes.remove(me.attributes["sj_dome"]); print(f"[stones] joint paint at {x},{y} size {s}"); return x, y, s
