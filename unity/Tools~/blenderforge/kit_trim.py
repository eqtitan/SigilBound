"""Gold (or any metal) trim as separate parts along the edges of a kit hero's plate pieces (Lucan, 2026-12-05).

The design opts in with
    "trim": {"colour": "#d8a838", "slots": ["body", "arms", "legs", "feet", "acc"], "r": 0.0045, "min_len": 0.08}
For every outfit mesh of a listed slot (ubc_parts tags them "sb_slot"), the open edges of each plate shell
(after welding UV-seam duplicates) are chained into loops; each loop longer than min_len becomes a rolled metal
rim (a thin tube centred on the edge, pushed out along the plate's normal so it sits proud of it). Each rim
vertex takes the skin weights of the nearest plate vertex, so the rim deforms exactly with its plate.
Runs in the rest pose, before the join (ubc.py kit()).
"""
import bpy, bmesh, math, os
from mathutils import Vector
from mathutils.kdtree import KDTree
import kit_geo as G
import ubc_parts as P


def _loops(bm, keep=None):
    """Chosen edges (default: boundary edges) chained into ordered vertex paths (closed loops or open runs)."""
    be = [e for e in bm.edges if (keep(e) if keep else e.is_boundary)]
    adj = {}
    for e in be:
        a, b = e.verts
        adj.setdefault(a, []).append(b); adj.setdefault(b, []).append(a)
    seen = set(); paths = []
    def walk(path):
        # extend from path[-1], at junctions taking the straightest continuation (trim runs on through a T)
        while True:
            cur = path[-1]; prev = path[-2] if len(path) > 1 else None
            nxt = [v for v in adj[cur] if v not in seen]
            if not nxt: return path
            if prev is not None and len(nxt) > 1:
                d0 = (cur.co - prev.co).normalized()
                nxt.sort(key=lambda v: -(v.co - cur.co).normalized().dot(d0))
            path.append(nxt[0]); seen.add(nxt[0])
    # open runs first (start at an end), then closed loops
    starts = [v for v in adj if len(adj[v]) == 1] + [v for v in adj if len(adj[v]) != 1]
    for start in starts:
        if start in seen: continue
        seen.add(start); path = walk([start])
        if len(adj[start]) != 1:   # started mid-run: walk the other way too
            back = walk([start])
            path = back[::-1][:-1] + path if len(back) > 1 else path
        closed = len(path) > 2 and path[0] in adj[path[-1]]
        paths.append((path, closed))
    return paths


def _resample(pts, closed, step):
    if closed: pts = pts + [pts[0]]
    d = [0.0]
    for a, b in zip(pts, pts[1:]): d.append(d[-1] + (b - a).length)
    L = d[-1]
    if L < 1e-6: return [], 0.0
    n = max(3, int(round(L / step)))
    out = []; j = 0
    for i in range(n + (0 if closed else 1)):
        s = L * i / n
        while j < len(d) - 2 and d[j + 1] < s: j += 1
        t = (s - d[j]) / max(1e-9, d[j + 1] - d[j])
        out.append(pts[j].lerp(pts[j + 1], t))
    return out, L


def _resample_n(pts, nrm, closed, step):
    """Resample points and their normals together by arc length."""
    if closed: pts = pts + [pts[0]]; nrm = nrm + [nrm[0]]
    d = [0.0]
    for a, b in zip(pts, pts[1:]): d.append(d[-1] + (b - a).length)
    L = d[-1]
    if L < 1e-6: return [], [], 0.0
    n = max(3, int(round(L / step)))
    P_, N_ = [], []; j = 0
    for i in range(n + (0 if closed else 1)):
        s = L * i / n
        while j < len(d) - 2 and d[j + 1] < s: j += 1
        t = (s - d[j]) / max(1e-9, d[j + 1] - d[j])
        P_.append(pts[j].lerp(pts[j + 1], t)); N_.append(nrm[j].lerp(nrm[j + 1], t).normalized())
    return P_, N_, L


def ribbon(pts, nrm, w, th, mat, closed, segs=6, name="Kit_Trim"):
    """A flat band along pts lying on the surface (normals nrm): w half-width across the edge, th half-thickness
    along the normal - an inlaid/rolled metal edge rather than a round rope."""
    bm = bmesh.new(); rings = []; L = len(pts)
    for i, (p, n) in enumerate(zip(pts, nrm)):
        a, b = pts[(i - 1) % L if closed else max(0, i - 1)], pts[(i + 1) % L if closed else min(L - 1, i + 1)]
        t = (b - a); t = t.normalized() if t.length > 1e-9 else Vector((0, 0, 1))
        n = (n - t * n.dot(t)); n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
        bi = t.cross(n)
        if segs == 3:   # edge, raised middle, edge (6 triangles a step, closed underneath)
            rings.append([bm.verts.new(p - bi * w - n * th), bm.verts.new(p + n * th), bm.verts.new(p + bi * w - n * th)])
        else:
            rings.append([bm.verts.new(p + n * th * math.sin(k / segs * 2 * math.pi) + bi * w * math.cos(k / segs * 2 * math.pi)) for k in range(segs)])
    for i in range(L if closed else L - 1):
        A, B = rings[i], rings[(i + 1) % L]
        for k in range(segs):   # segs 3 = a closed triangular prism: edge, raised middle, edge, and a flat underside (closed pieces: MODEL_STANDARD)
            q = (A[k], A[(k + 1) % segs], B[(k + 1) % segs], B[k])
            bm.faces.new(q if segs != 3 else q[::-1])
    if not closed:
        for R in (rings[0], rings[-1][::-1]): bm.faces.new(R[::-1] if segs != 3 else R)
    bm.normal_update()
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat)
    return o


def _smooth(pts, closed, it=2):
    for _ in range(it):
        q = []
        for i, p in enumerate(pts):
            if not closed and i in (0, len(pts) - 1): q.append(p); continue
            a = pts[(i - 1) % len(pts)]; b = pts[(i + 1) % len(pts)]
            q.append(p * 0.5 + (a + b) * 0.25)
        pts = q
    return pts


def plate_trim(c, arm, U):
    spec = c.get("trim")
    if not spec: return []
    slots = set(spec.get("slots", ("body", "arms", "legs", "feet", "acc")))
    r = spec.get("r", 0.0045); min_len = spec.get("min_len", 0.08); step = spec.get("step", 0.02); out_off = spec.get("out", 0.0015)
    skip = spec.get("skip_below", None)   # world z: no rims below this (e.g. boot soles)
    mat = P.flat("K_Trim", P.hexc(spec.get("colour", "#d8a838")), metal=spec.get("metal", 0.0), rough=0.35)
    made = []
    srcs = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.get("sb_slot") in slots and not o.name.startswith("Kit_")]
    for o in srcs:
        mw = o.matrix_world; nm = mw.to_3x3().inverted().transposed()
        bm = bmesh.new(); bm.from_mesh(o.data)
        bm.verts.ensure_lookup_table()
        orig = [mw @ v.co for v in bm.verts]
        kd = KDTree(len(orig))
        for i, p in enumerate(orig): kd.insert(p, i)
        kd.balance()
        groups = {g.index: g.name for g in o.vertex_groups}
        W = [{groups[g.group]: g.weight for g in v.groups if g.group in groups and g.weight > 0.001} for v in o.data.vertices]
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)   # UV seams are not edges of the plate
        bm.normal_update()
        # the kit plates are closed thick shells: the visible plate edge is the OUTER convex crease (outer face
        # meets the thickness strip); the strip's inner crease faces the body and is skipped
        dom = [max(w, key=w.get) if w else None for w in W]
        axis = {}
        def body_dir(v):
            _, i, _ = kd.find(mw @ v.co); b = dom[i] if i < len(dom) else None
            if b is None: return None
            if b not in axis:
                try: axis[b] = U.rest_bone(arm, b)
                except KeyError: axis[b] = None
            if axis[b] is None: return None
            h, t = axis[b]; p = mw @ v.co; d = t - h; s_ = max(0.0, min(1.0, (p - h).dot(d) / max(1e-9, d.length_squared)))
            r = p - (h + d * s_); return r.normalized() if r.length > 1e-6 else None
        ang = math.radians(spec.get("crease", 55))
        def outer_crease(e):
            if len(e.link_faces) != 2: return False
            f1, f2 = e.link_faces
            if e.calc_face_angle(0) < ang: return False
            if (f2.calc_center_median() - f1.calc_center_median()).dot(f1.normal) > 0: return False   # concave groove
            m = (e.verts[0].co + e.verts[1].co) / 2
            class _V: co = m
            rd = body_dir(_V)
            if rd is None: return False
            d1, d2 = (nm @ f1.normal).normalized().dot(rd), (nm @ f2.normal).normalized().dot(rd)
            return min(d1, d2) > -0.35 and max(d1, d2) > 0.45
        tubes = []
        for path, closed in _loops(bm, outer_crease if spec.get("mode", "crease") == "crease" else None):
            pts = [mw @ v.co for v in path]
            if skip is not None and max(p.z for p in pts) < skip: continue
            if spec.get("skip_midline") and max(abs(p.x) for p in pts) < spec["skip_midline"]: continue   # a centre ridge read as a cross
            if spec.get("min_extent") and max(max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3)) < spec["min_extent"]: continue   # knobs, tabs, straps: their rim poked out beside the medallion caps (review 4)
            if spec.get("mode", "crease") == "crease":
                # the band lies FLAT on the plate's outer face, just inside the edge (an inlaid border, as in the portrait),
                # not across the crease (a ribbon across a 90 degree edge stood off the plate like a fin)
                ed = []
                for a_, b_ in zip(path, path[1:] + ([path[0]] if closed else [])):
                    e = next((e for e in a_.link_edges if e.other_vert(a_) is b_), None)
                    if e is None or len(e.link_faces) != 2: ed.append(None); continue
                    m_ = (a_.co + b_.co) / 2
                    class _V: co = m_
                    rd = body_dir(_V) or Vector((0, 0, 0))
                    f = max(e.link_faces, key=lambda f: (nm @ f.normal).normalized().dot(rd))
                    t_ = (b_.co - a_.co).normalized(); din = f.calc_center_median() - m_; din -= t_ * din.dot(t_)
                    ed.append(((nm @ f.normal).normalized(), (mw.to_3x3() @ din).normalized()))
                nrm = []; dins = []
                for i in range(len(path)):
                    cand = [x for x in (ed[i - 1] if (i > 0 or closed) else None, ed[i] if i < len(ed) else None) if x]
                    n = sum((x[0] for x in cand), Vector()); d = sum((x[1] for x in cand), Vector())
                    nrm.append(n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))); dins.append(d.normalized() if d.length > 1e-9 else Vector())
                wb = spec.get("w", 0.007)
                pts = [p + d * wb * 0.9 + n * (out_off + spec.get("th", 0.0025) * 0.5) for p, n, d in zip(pts, nrm, dins)]
            else:
                nrm = []
                for v in path:
                    n = Vector()
                    for f in v.link_faces: n += f.normal * f.calc_area()
                    nrm.append((nm @ n).normalized() if n.length > 1e-9 else Vector((0, 0, 0)))
                pts = [p + n * out_off for p, n in zip(pts, nrm)]
            pts, nrm, L = _resample_n(pts, nrm, closed, step)
            if L < min_len or len(pts) < 3: continue
            pts = _smooth(pts, closed, it=spec.get("smooth", 2)); nrm = [n.normalized() for n in _smooth(nrm, closed)]
            if spec.get("shape", "band") == "band":
                tubes.append(ribbon(pts, nrm, spec.get("w", 0.007), spec.get("th", 0.0025), mat, closed, segs=spec.get("segs", 6)))
            else:
                if closed: pts = pts + [pts[0]]
                tubes.append(G.sweep(pts, r, mat, segs=spec.get("segs", 5), cap=not closed))
        bm.free()
        if not tubes: continue
        t = _outward(G.join(tubes, "Kit_Trim"))   # the closed bands face outward (inside-out bands vanished under back-face culling)

        def weights(p, kd=kd, W=W):
            _, i, _ = kd.find(p)
            w = W[i] if i < len(W) else {}
            return w or {"spine_03": 1.0}
        U.bind(t, arm, weights); t["sb_piece"] = "trim:" + o.get("sb_slot", "?"); _keep(t)
        made.append(t)
    print(f"[trim] {c['id']}: {len(made)} rim sets on {len(srcs)} plate meshes")
    return made


def _outward(o):
    """Face every polygon outward. A lathe profile listed top-down (the medallion caps) comes out inside-out: fine in a
    double-sided preview, hollow cups in the game, which culls back faces (real build 47507301028)."""
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free(); o.data.update()
    return o


def _keep(o):
    """Mark every vertex of a thin gold piece so ubc.decimate_to leaves it whole (bands 2-3 texels wide broke into dashes)."""
    g = o.vertex_groups.new(name="sb_keep"); g.add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
    print(f"[keep] {o.get('sb_piece', o.name)}: {sum(len(p.vertices) - 2 for p in o.data.polygons)} tris")


def _islands(bm):
    seen = set(); out = []
    for v in bm.verts:
        if v in seen: continue
        st = [v]; seen.add(v); isl = []
        while st:
            x = st.pop(); isl.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen: seen.add(y); st.append(y)
        out.append(isl)
    return out


def emblems(c, arm, U):
    """Gold relief pieces the design asks for (design "emblems"): "bosses" caps each small round knob of the listed
    slots' plate (Lucan's shoulder spheres) with a gold medallion and a raised ring; "chest_star" lays a four-point
    gold star on the breastplate, conformed to it by rays. Every piece takes the skin weights of the plate under it."""
    spec = c.get("emblems")
    if not spec: return []
    gold = P.flat("K_Emblem", P.hexc(spec.get("colour", "#eab432")), metal=0.0, rough=0.35)
    made = []
    plates = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.get("sb_slot") in set(spec.get("slots", ("body", "acc"))) and not o.name.startswith("Kit_")]
    kds = []
    for o in plates:
        mw = o.matrix_world
        groups = {g.index: g.name for g in o.vertex_groups}
        W = [{groups[g.group]: g.weight for g in v.groups if g.group in groups and g.weight > 0.001} for v in o.data.vertices]
        P_ = [mw @ v.co for v in o.data.vertices]
        kd = KDTree(len(P_))
        for i, p in enumerate(P_): kd.insert(p, i)
        kd.balance(); kds.append((kd, W, P_))
    def weights(p):
        best = None
        for kd, W, _ in kds:
            q, i, d = kd.find(p)
            if best is None or d < best[0]: best = (d, W[i])
        return (best[1] if best and best[1] else None) or {"spine_03": 1.0}
    if spec.get("bosses"):
        n = 0; knobs = []
        for o, (kd, W, P_) in zip(plates, kds):
            kill = []
            bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
            for isl in _islands(bm):
                pts = [o.matrix_world @ v.co for v in isl]
                lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
                d = hi - lo; s = sorted(d)
                if os.environ.get("SB_EMBLEM_DEBUG"): print("[emblem] island", o.get("sb_slot"), len(isl), [round(x, 3) for x in d], [round(x, 3) for x in (lo + hi) / 2])
                if not (0.04 < s[2] < 0.1 and s[1] > 0.8 * s[2] and s[0] < 0.6 * s[2]): continue   # a round boss disc
                k = min(range(3), key=lambda i: d[i]); cen = (lo + hi) / 2; R = s[2] / 2; knobs.append(((lo + hi) / 2, R))
                if k != 1: continue   # side knobs under the armpit would meet the arm: front and back medallions only
                out = Vector((0, 0, 0)); out[k] = 1.0 if cen[k] > (0.02 if k == 1 else 0.0) else -1.0
                if out.y < 0: kill.append(pts)   # the front knob (and the peg on it) goes: the medallion replaces it (review 4)
                cen = cen + out * (d[k] / 2 - R * 0.72 + 0.009)   # the cap/ring below sit R*0.72 out from here; 9 mm clears the strap tab crossing the knob
                M = G.frame(out)
                Rm = R * spec.get("boss_scale", 1.0)   # bigger than the knob: covers the peg beside it (review 4) and nearer the portrait
                cap = G.lathe([(0.0, Rm * 0.4), (Rm * 0.5, Rm * 0.35), (Rm * 0.84, Rm * 0.19), (Rm * 0.98, Rm * 0.02), (Rm * 0.98, -R * 0.25), (0.0, -R * 0.25)], gold, center=cen + out * R * 0.78, segs=14, M=M)
                ring = G.lathe([(Rm * 0.98, -R * 0.08), (Rm * 1.12, 0.0), (Rm * 1.12, R * 0.1), (Rm * 0.98, R * 0.12)], gold, center=cen + out * R * 0.72, segs=14, M=M)
                b = G.join([_outward(cap), _outward(ring)], "Kit_Emblem"); U.bind(b, arm, weights(cen)); _keep(b); b["sb_piece"] = "emblem:boss"; made.append(b); n += 1
                # ONE weight set (the plate under its centre): per-vertex weights from arm and chest plates folded the disc in poses
                # (review 5); no petals: decimation crumpled them (review 2)
            bm.free()
            if kill:
                kp = [p for ps in kill for p in ps]; kk = KDTree(len(kp))
                for i, p in enumerate(kp): kk.insert(p, i)
                kk.balance()
                b2 = bmesh.new(); b2.from_mesh(o.data)
                dead = [v for v in b2.verts if kk.find(o.matrix_world @ v.co)[2] < 0.0006]
                bmesh.ops.delete(b2, geom=dead, context="VERTS"); b2.to_mesh(o.data); b2.free(); o.data.update()
                print(f"[emblem] {o.name}: {len(dead)} knob vertices replaced by medallions")
        # trim on the knob's strap and rim peeked out beside the medallion as a beak and a dangling tab (review 4): clear it
        cut = 0
        for t in [o for o in bpy.context.scene.objects if o.type == "MESH" and o.name.startswith("Kit_Trim")]:
            bm = bmesh.new(); bm.from_mesh(t.data)
            dead = [v for v in bm.verts if any((t.matrix_world @ v.co - kc).length < kr * 1.9 for kc, kr in knobs if kc.y < 0.02)]
            cut += len(dead); bmesh.ops.delete(bm, geom=dead, context="VERTS"); bm.to_mesh(t.data); bm.free()
        print(f"[emblem] {c['id']}: {n} gold bosses, {cut} trim vertices cleared round the front ones")
    if spec.get("chest_star"):
        st = spec["chest_star"]
        bvh = U.body_bvh()
        sh, _ = U.rest_bone(arm, "spine_03"); nk, _ = U.rest_bone(arm, "neck_01")
        zc = sh.z + (nk.z - sh.z) * st.get("at", 0.35)
        up, dn, side, th = st.get("up", 0.07), st.get("down", 0.12), st.get("side", 0.06), st.get("th", 0.004)
        # outline in (x, z) around the centre: four long pointed rays with concave flanks, plus four short diagonal rays
        o2 = []
        rays = [(0, up), (side, 0), (0, -dn), (-side, 0)]
        for k, (rx_, rz_) in enumerate(rays):
            nx_, nz_ = rays[(k + 1) % 4]
            o2.append((rx_, rz_))
            mx, mz = (rx_ + nx_) * 0.5, (rz_ + nz_) * 0.5
            L = math.hypot(mx, mz); f = st.get("waist", 0.014) / max(1e-6, L)
            o2.append((mx * f + (mx / max(1e-6, L)) * 0.0, mz * f))
        def proj(x, z, off):
            hit = bvh.ray_cast(Vector((x, -1.0, zc + z)), Vector((0, 1, 0)))
            if hit[0] is None: return Vector((x, -0.1, zc + z))
            return hit[0] + hit[1] * off if hit[1].y < 0 else hit[0] + Vector((0, -off, 0))
        # dense outline so the star bends with the plate
        dense = []
        for (x0, z0), (x1, z1) in zip(o2, o2[1:] + o2[:1]):
            for i in range(4): t = i / 4; dense.append((x0 + (x1 - x0) * t, z0 + (z1 - z0) * t))
        bm = bmesh.new()
        ctr_f = bm.verts.new(proj(0, 0, th * 2)); ctr_b = bm.verts.new(proj(0, 0, 0.0005))
        F_ = [bm.verts.new(proj(x, z, th)) for x, z in dense]; B_ = [bm.verts.new(proj(x, z, 0.0005)) for x, z in dense]
        N = len(dense)
        for i in range(N):
            j = (i + 1) % N
            bm.faces.new((ctr_f, F_[i], F_[j])); bm.faces.new((ctr_b, B_[j], B_[i])); bm.faces.new((F_[i], B_[i], B_[j], F_[j]))
        bm.normal_update()
        me = bpy.data.meshes.new("Kit_Emblem"); bm.to_mesh(me); bm.free()
        so = bpy.data.objects.new("Kit_Emblem", me); bpy.context.scene.collection.objects.link(so); me.materials.append(gold)
        disc = G.lathe([(0.0, 0.0), (0.016, 0.0), (0.016, 0.004), (0.011, 0.007), (0.0, 0.008)], gold, center=proj(0, 0, th), segs=16, M=G.frame(Vector((0, -1, 0))))
        s = G.join([_outward(so), _outward(disc)], "Kit_Emblem"); U.bind(s, arm, weights(proj(0, 0, th))); _keep(s); s["sb_piece"] = "emblem:chest star"; made.append(s)   # rigid: one weight set
        print(f"[emblem] {c['id']}: chest star at z {zc:.3f}")
    return made
