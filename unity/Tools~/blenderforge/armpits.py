"""Gives a generated body armpits, and spreads its weights by surface distance (regen-b, Silas 2026-12-11; used by i3d_rig.py:
BATCH["<hero>"]["armpits"] = metres under the shoulder joint, ["soften"] = (everywhere, shoulders, hips) radii in metres).

Image-to-3D fuses a hanging sleeve to the ribs: Silas's was one surface down to 20 cm below the shoulder joint (armpit_check.py), so
there was no skin to open when the arm rose. cut() works on the body in the pose it was generated in: per side, a plane parallel
to the arm from where the arm parts from the ribs up to `under` below the joint; both sides of the cut are closed with new skin
that meets in a crease. soften() is one implicit diffusion step over the surface (cotangent weights, vertex area as mass): plain
neighbour averaging ignores edge length and made the weights STEEPER on short edges."""
import bmesh, math
from mathutils import Vector


def cut(ob, shoulder, elbow, under=0.03, gap=-0.006, res=0.03, right=None, label=False):
    """shoulder, elbow: (x, z) of the LEFT joints, world metres, z up, the body facing -Y; mirrored for the right
    unless right = (shoulder, elbow) gives that side its own (x positive). Returns {side: (point, normal toward the arm, parted z, new z)};
    label: the mesh gets a point attribute "pit_side", 1 on the arm's side of a cut and -1 on the ribs' side.
    gap: how far each new side is hollowed (+) or bulged toward the other (-), metres. Hollowed 1.2 cm, Silas showed slits of daylight
    high in both armpits with his arms hanging; bulged 0.6 cm the sides touch until the arm rises (2026-12-11)."""
    done = {}; mw = ob.matrix_world; mi = mw.inverted()
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.transform(mw); uvl = bm.loops.layers.uv.active; n0 = len(bm.faces)
    tag = bm.verts.layers.int.new("pit_side") if label else None
    def section(z, side):
        iv = []
        for f in bm.faces:
            zs = [l.vert.co.z for l in f.loops]
            if min(zs) >= z or max(zs) <= z: continue
            x = [side * (e.verts[0].co.x + (z - e.verts[0].co.z) / (e.verts[1].co.z - e.verts[0].co.z) * (e.verts[1].co.x - e.verts[0].co.x)) for e in f.edges if (e.verts[0].co.z - z) * (e.verts[1].co.z - z) < 0]
            if len(x) >= 2: iv.append((min(x), max(x)))
        iv.sort(); cur = None
        for u, v in iv:
            if cur is not None and u > cur + 0.002 and cur > 0.06: return cur, u
            cur = v if cur is None else max(cur, v)
        return None
    axis = lambda z: sx + (sz - z) / (sz - ez) * (ex - sx)
    for side in (1, -1):
        sh, el = (shoulder, elbow) if side > 0 or right is None else right
        sx, sz = sh[0], sh[-1]; ex, ez = el[0], el[-1]
        # the top of the longest unbroken gap between arm and ribs: the first gap from the top can be a pocket with fused cloth under it
        run, best, z = [], [], sz + 0.08
        while z > ez - 0.02:
            if section(z, side) is not None: run.append(z)
            else: run = []
            if len(run) > len(best): best = list(run)
            z -= 0.005
        zf = best[0] if best else sz + 0.08
        g = section(zf - 0.006, side) or section(zf, side)
        if g is None: print(f"[armpit] side {side}: the arm never parts from the body"); continue
        xf = (g[0] + g[1]) / 2; zt = sz - under
        if zf >= zt: print(f"[armpit] side {side}: already parts at {zf:.2f}"); continue
        r = axis(zf) - xf; xt = axis(zt) - r
        d = Vector((side * (xt - xf), 0, zt - zf)).normalized(); no = Vector((d.z * side, 0, -d.x * side)).normalized()   # across the cut, toward the arm
        if no.x * side < 0: no = -no
        p0 = Vector((side * xf, 0, zf))
        near = lambda f: side * f.calc_center_median().x > 0.04 and zf - 0.06 < f.calc_center_median().z < zt + 0.07 and abs((f.calc_center_median() - p0).dot(no)) < 0.12
        geo = lambda: (lambda fs: fs + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts}))([f for f in bm.faces if near(f)])
        bmesh.ops.bisect_plane(bm, geom=geo(), plane_co=Vector((0, 0, zt)), plane_no=Vector((0, 0, 1)), dist=1e-5)
        bmesh.ops.bisect_plane(bm, geom=geo(), plane_co=p0, plane_no=no, dist=1e-5)
        on = lambda v: abs((v.co - p0).dot(no)) < 2e-5 and v.co.z < zt + 2e-5 and side * v.co.x > 0.04
        cut = [e for e in bm.edges if on(e.verts[0]) and on(e.verts[1]) and min(v.co.z for v in e.verts) > zf - 0.05]
        adj = {}
        for e in cut:
            for v in e.verts: adj.setdefault(v, []).append(e)
        tops = [v for v in adj if abs(v.co.z - zt) < 2e-5]
        if len(tops) < 2: print(f"[armpit] side {side}: no clean cut ({len(tops)} top points)"); continue
        A, B = min(tops, key=lambda v: v.co.y), max(tops, key=lambda v: v.co.y)
        prev = {A: None}; q = [A]
        while q and B not in prev:
            v = q.pop(0)
            for e in adj[v]:
                w = e.other_vert(v)
                if w not in prev: prev[w] = (v, e); q.append(w)
        if B not in prev: print(f"[armpit] side {side}: front and back cuts do not meet under the arm"); continue
        path = []; v = B
        while prev[v]: path.append(prev[v][1]); v = prev[v][0]
        low = min(v.co.z for e in path for v in e.verts); Ac, Bc = A.co.copy(), B.co.copy()
        before = set(bm.verts); bmesh.ops.split_edges(bm, edges=path); bm.verts.ensure_lookup_table()
        bd = [e for e in bm.edges if len(e.link_faces) == 1]
        A = min(bm.verts, key=lambda v: (v.co - Ac).length); B = min(bm.verts, key=lambda v: (v.co - Bc).length)
        def chain(sgn):   # the boundary chain from A to B on one side of the cut
            out = []; v = A; used = set()
            while v is not B:
                c = [e for e in v.link_edges if len(e.link_faces) == 1 and e not in used and (e.link_faces[0].calc_center_median() - p0).dot(no) * sgn > 0]
                if not c: return None
                e = c[0]; used.add(e); out.append(e); v = e.other_vert(v)
            return out
        ch = {s: chain(s) for s in (1, -1)}
        if None in ch.values(): print(f"[armpit] side {side}: boundary broken"); continue
        k = max(2, round((Bc - Ac).length / res)); ridge = [A] + [bm.verts.new(Ac.lerp(Bc, i / k) + Vector((0, 0, 0.012 * math.sin(math.pi * i / k)))) for i in range(1, k)] + [B]
        shared = set(ridge)
        redge = [bm.edges.new((ridge[i], ridge[i + 1])) for i in range(k)]
        for s in (1, -1):
            e0 = ch[s]; old = {f for e in e0 for v in e.verts for f in v.link_faces}
            swatch = [(f.calc_center_median(), sum((l[uvl].uv for l in f.loops), Vector((0, 0))) / len(f.loops), f.material_index) for f in old]
            had = set(bm.faces)
            fill = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=e0 + redge)
            fs = [g_ for g_ in fill["geom"] if isinstance(g_, bmesh.types.BMFace)]
            rim = set(e0) | set(redge)
            for _ in range(2):
                es = [e for e in {e for f in fs for e in f.edges} if e not in rim and (e.calc_length() > res * 1.6 or (e.verts[0] in shared and e.verts[1] in shared))]
                if not es: break
                bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=False)
                fs = [f for f in bm.faces if f not in had]   # every face that was not there before the fill
                bmesh.ops.triangulate(bm, faces=[f for f in fs if len(f.verts) > 3]); fs = [f for f in bm.faces if f not in had]
            rv = {v for e in rim for v in e.verts}; inner = [v for v in {v for f in fs for v in f.verts} if v not in rv]
            for _ in range(8): bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
            for v in inner:
                dist = min((v.co - w.co).length for w in rv); v.co += no * s * gap * min(1, dist / 0.03)
            for f in fs:
                c = f.calc_center_median(); _, uv, f.material_index = min(swatch, key=lambda w: (w[0] - c).length); f.smooth = True
                for l in f.loops: l[uvl].uv = uv
            if label:
                for v in {v for f in fs for v in f.verts} | {v for e in e0 for v in e.verts}:
                    if v not in shared: v[tag] = s
            print(f"[armpit] side {side} {'arm' if s > 0 else 'ribs'}: {len(fs)} new faces")
        rimv = [v.co.copy() for e in ch[1] + ch[-1] if e.is_valid for v in e.verts]; keep = {A, B}
        for it in range(14):
            mv = []
            for v in bm.verts:
                if v in keep or abs((v.co - p0).dot(no)) > 0.09 or not zf - 0.07 < v.co.z < zt + 0.02: continue
                dd = min((v.co - c).length for c in rimv)
                if dd < 0.05: n_ = [e.other_vert(v).co for e in v.link_edges]; mv.append((v, v.co.lerp(sum(n_, Vector()) / len(n_), 0.5 * (1 - dd / 0.05))))
            for v, c in mv: v.co = c
        done[side] = (tuple(p0), tuple(no), zf, zt)
        print(f"[armpit] side {side}: parted at {zf:.2f}, now at {zt:.2f} m (cut x {xf:.3f} -> {xt:.3f}, lowest cut point {low:.2f})")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    print(f"[armpit] {n0} -> {len(bm.faces)} faces, open edges {sum(1 for e in bm.edges if len(e.link_faces) == 1)}, edges with 3+ faces {sum(1 for e in bm.edges if len(e.link_faces) > 2)}")
    bm.transform(mi); bm.to_mesh(ob.data); ob.data.update(); bm.free()
    return done


def trunk_by_height(body, heights, clav=(1.12, 1.32), arm=(0.5, 0.9), only=None):
    """Gives the back and flanks to the spine (Odo 2026-12-11): the automatic weights had his whole lower back and both flanks on the collar
    and upper arm bones, right above skin on the hips, so his swing pulled the waist apart (1,030 cm2 in the real build). heights: ((bone, z), ...)
    from the bottom, each bone's full height, shares between two go over linearly. The collarbone keeps its share from clav[1] up and none
    below clav[0]; skin with under arm[0] of its weight on the arm gives that up too, over arm[1] it is the arm and is left alone."""
    mw = body.matrix_world; vg = {g.index: g.name for g in body.vertex_groups}; trunk = {n for n, _ in heights} | {"clavicle_l", "clavicle_r"}; n_ = 0
    ramp = lambda v, a, b: max(0.0, min(1.0, (v - a) / (b - a)))
    for v in body.data.vertices:
        z = (mw @ v.co).z; w = {vg[g.group]: g.weight for g in v.groups if g.weight > 0}; tot = sum(w.values()) or 1.0; w = {k: x / tot for k, x in w.items()}
        if z < heights[0][1] or z > clav[1] or any(w.get(k, 0) > 0.02 for k in ("Head", "neck_01")): continue
        a = {k: x for k, x in w.items() if k.startswith(("upperarm", "lowerarm", "hand"))}; sa = sum(a.values()); keep = max(ramp(sa, *arm), ramp(z, *clav))
        if sa > arm[1] or (only and not only(mw @ v.co)): continue
        new = {k: x * (keep if k in a else ramp(z, *clav) if k.startswith("clavicle") else 0.0 if k in trunk else 1.0) for k, x in w.items()}; free = 1 - sum(new.values())
        i = max(k for k, (_, h) in enumerate(heights) if h <= z); lo = heights[i]; hi = heights[min(i + 1, len(heights) - 1)]; t = ramp(z, lo[1], hi[1]) if hi is not lo else 0.0
        new[lo[0]] = new.get(lo[0], 0) + free * (1 - t); new[hi[0]] = new.get(hi[0], 0) + free * t; n_ += 1
        for k in set(w) | set(new): body.vertex_groups[k].add([v.index], new.get(k, 0.0), "REPLACE")
    print(f"[i3d] trunk by height: {n_} vertices")


def soften(body, radii, joints):
    """radii = (everywhere, shoulders, hips); joints = {"shoulder_l": Vector, ...}. The wide radii fade out 15 cm from their joint."""
    import numpy as np
    mw = body.matrix_world; me = body.data; nv = len(me.vertices); P = np.array([tuple(mw @ v.co) for v in me.vertices])
    me.calc_loop_triangles(); T = np.array([t.vertices[:] for t in me.loop_triangles]); I, J, W, M = [], [], [], np.zeros(nv)
    area = np.linalg.norm(np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]), axis=1) / 2
    rad = np.full(nv, float(radii[0]))
    for jn, r in (("shoulder", radii[1]), ("hip", radii[2])):
        for s in "lr":
            d = np.linalg.norm(P - np.array(tuple(joints[f"{jn}_{s}"])), axis=1); rad = np.maximum(rad, radii[0] + (r - radii[0]) * np.exp(-(d / 0.15) ** 2))
    for k in range(3):
        o, a, b = T[:, k], T[:, (k + 1) % 3], T[:, (k + 2) % 3]; u, w = P[a] - P[o], P[b] - P[o]
        cot = np.clip((u * w).sum(1) / np.maximum(np.linalg.norm(np.cross(u, w), axis=1), 1e-9), 0.02, 20) / 2
        g = cot * (rad[a] ** 2 + rad[b] ** 2) / 4; I += [a, b]; J += [b, a]; W += [g, g]; np.add.at(M, o, area / 3)
    W, I, J = np.concatenate(W), np.concatenate(I), np.concatenate(J)
    w0 = np.zeros((nv, len(body.vertex_groups)))
    for v in me.vertices:
        for g in v.groups: w0[v.index, g.group] = g.weight
    w0 /= np.maximum(w0.sum(1, keepdims=True), 1e-9); M = np.maximum(M, 1e-9)
    B = M[:, None] * w0
    try:
        from scipy.sparse import coo_matrix, diags
        from scipy.sparse.linalg import splu
        A = coo_matrix((W, (I, J)), (nv, nv)).tocsr(); L = diags(np.asarray(A.sum(1)).ravel()) - A
        w1 = splu((diags(M) + L).tocsc()).solve(B)
    except ImportError:   # the same system by conjugate gradients, numpy only (the laptop's bpyenv has no scipy; regen-a)
        o = np.argsort(I, kind="stable"); I, J, W = I[o], J[o], W[o]; dg = M + np.bincount(I, W, nv); st0 = np.flatnonzero(np.r_[True, I[1:] != I[:-1]]); rows = I[st0]
        def mul(x):
            y = dg[:, None] * x; y[rows] -= np.add.reduceat(W[:, None] * x[J], st0, axis=0); return y
        w1 = w0.copy(); r = B - mul(w1); z = r / dg[:, None]; p = z.copy(); rz = (r * z).sum(0); b2 = np.maximum((B * B).sum(0), 1e-30)
        for it in range(3000):
            if ((r * r).sum(0) / b2).max() < 1e-14: break
            q = mul(p); al = rz / np.maximum((p * q).sum(0), 1e-300); w1 += al * p; r -= al * q; z = r / dg[:, None]; n = (r * z).sum(0); p = z + (n / np.maximum(rz, 1e-300)) * p; rz = n
        print(f"[soften] numpy solver: {it} rounds, worst residual {math.sqrt(((B - mul(w1)) ** 2).sum(0).max() / b2.max()):.1e}")
    w1 = np.clip(w1, 0, None)
    for i in range(nv):
        # four bones a point: take the fifth weight off the kept ones first, so a bone fades out instead of being cut off. Where six
        # overlap (the breastbone) a hard cut gave neighbours different bones and the skin folded into shards (L205)
        o = np.argsort(-w1[i]); w1[i] = np.clip(w1[i] - w1[i][o[4]], 0, None) if len(o) > 4 else w1[i]; top = o[:4]; st = w1[i][top].sum()
        for gi in [g.group for g in me.vertices[i].groups]: body.vertex_groups[gi].remove([i])   # indices first: a removal moves the list, and a kept element then reads a wild group number (IndexError, Vorgrim v3)
        for k in top:
            if w1[i][k] / st > 0.004: body.vertex_groups[int(k)].add([i], float(w1[i][k] / st), "REPLACE")
    print(f"[soften] weights spread over {radii[0] * 100:.0f} cm, {radii[1] * 100:.0f} at the shoulders, {radii[2] * 100:.0f} at the hips")

def layers(body, region, radius=0.025):
    """Cloth with a shell and a lining (a hood): points close in space get one weight, whatever sheet they are on, so the
    lining cannot push out through the shell. `soften` measures along the skin, where the two sheets are far apart (regen-a)."""
    import numpy as np
    from mathutils import Vector, kdtree
    mw = body.matrix_world; me = body.data; P = [mw @ v.co for v in me.vertices]; idx = [i for i, p in enumerate(P) if region(p)]
    W = np.zeros((len(P), len(body.vertex_groups))); kd = kdtree.KDTree(len(idx))
    for n, i in enumerate(idx):
        kd.insert(P[i], n)
        for g in me.vertices[i].groups: W[i, g.group] = g.weight
    kd.balance(); out = {}
    for i in idx:
        near = kd.find_range(P[i], radius * 2); k = np.exp(-np.array([d for _, _, d in near]) ** 2 / radius ** 2)
        out[i] = (k[:, None] * W[[idx[n] for _, n, _ in near]]).sum(0) / k.sum()
    for i, w in out.items():
        top = np.argsort(-w)[:4]; st = w[top].sum()
        for gi in [g.group for g in me.vertices[i].groups]: body.vertex_groups[gi].remove([i])
        for k in top:
            if w[k] / st > 0.004: body.vertex_groups[int(k)].add([i], float(w[k] / st), "REPLACE")
    print("[layers] %d points share weights with their neighbours within %.1f cm" % (len(idx), radius * 100))


def settle_fur(body, sigma, box, arm=0.0):
    """Layered fur (Holt, 2026-12-11): overlapping tufts are separate sheets of skin, so spreading weights along the surface leaves each
    tuft with its own. This averages the weights through space instead (gaussian, `sigma` metres) so a tuft moves with the skin under it.
    box = (z0, z1, x1): only between these heights and nearer the middle than x1, eased over 6 cm. Use it only where the arms were
    generated clear of the ribs: it cannot tell an arm from a flank that touches it."""
    import numpy as np
    from mathutils.kdtree import KDTree
    mw = body.matrix_world; vs = body.data.vertices; n = len(vs); P = [mw @ v.co for v in vs]; W = np.zeros((n, len(body.vertex_groups)))
    for v in vs:
        for g in v.groups: W[v.index, g.group] = g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9); kd = KDTree(n)
    for i, p in enumerate(P): kd.insert(p, i)
    kd.balance(); z0, z1, x1 = box; done = 0; ease = lambda t: max(0.0, min(1.0, t / 0.06))
    for i, p in enumerate(P):
        m = min(ease(p.z - z0), ease(z1 - p.z), ease(x1 - abs(p.x)))
        if m <= 0: continue
        near = kd.find_range(p, sigma * 2.2); k = np.array([np.exp(-0.5 * (d / sigma) ** 2) for _, _, d in near])
        new = (W[[j for _, j, _ in near]] * k[:, None]).sum(0) / k.sum(); new = W[i] * (1 - m) + new * m
        new[new < 0.004] = 0; new /= new.sum()
        for g in [g.group for g in vs[i].groups]: body.vertex_groups[g].remove([i])
        for g in np.nonzero(new)[0]: body.vertex_groups[int(g)].add([i], float(new[g]), "REPLACE")
        done += 1
    print(f"[i3d] fur settled: {done} vertices within {sigma * 100:.0f} cm")
