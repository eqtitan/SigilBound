"""Obrecht in one stone, from his card: every body face re-textured, plus a stone collar round the chimney base (L371).

    python obrecht_stone.py SRC_HD.glb OUT_DIR

Five passes (obrecht_arm.py, obrecht_joint.py) each re-skinned part of his back in fresh stone and left the next boundary
with the old image-to-3D paint showing as jagged pale chips (real build 50241312390). Here no old paint is left on him:
- one new unwrap of the whole model (Blender smart project, packed in a square atlas);
- the stone is painted from each texel's rest-pose 3D position, not from its UV: plates are a Voronoi of seed points
  scattered over his surface (cell size and colours from his card, levels from his old forearm stone), so the plates and
  cracks run on across every UV seam and every island edge without a join;
- the glowing seams of the card (chest, arms, wherever the old glow map had them) are the cracks inside those zones;
  his eyes keep their old glow; his face keeps the light and shade of its old paint under the new stone colour;
- the chimney and the poker keep their own pictures, resampled into the new atlas;
- a rounded stone mound is added round the chimney's bottom course, its foot on his back all the way round and its rim
  just over the line where his back cuts the course (that cut showed as a wavy line at battle size; on the rear side the
  course hangs clear of his back, and the mound fills that gap).
Writes the GLB, _albedo.png, _glow.png and _mat.png; then run bake-maps.mjs obrecht --normal derive --force (normal + AO
for the new atlas) and ao_floor.py, as build_obrecht.sh says.
"""
import sys, os, tempfile, subprocess
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.ndimage import distance_transform_edt, map_coordinates, gaussian_filter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

ATLAS = int(os.environ.get("STONE_ATLAS", 2048))
CELL = float(os.environ.get("STONE_CELL", 0.17))      # plate size (m): the card shows about four plates across his chest
FINE = float(os.environ.get("STONE_FINE", 0.07))      # small fractures inside some plates
CRACKW = float(os.environ.get("STONE_CRACKW", 0.008)) # half width of a main crack (m)
WOBBLE = float(os.environ.get("STONE_WOBBLE", 0.025)) # crack wobble (m)
PLATE = np.array([86.0, 79.0, 74.0]); CRACK = np.array([36.0, 32.0, 30.0]); SPREAD = 10.0
GLOWC = np.array([225.0, 105.0, 35.0])   # glowing seams; the game adds the glow map x1.5 on top of the albedo, so a
EYEC = np.array([190.0, 70.0, 15.0])     # bright orange in both maps came out white-yellow (run 50362412242): deeper here
BLENDER = os.environ.get("BLENDER", r"C:/Program Files/Blender Foundation/Blender 4.2/blender.exe")
_UNWRAP = """
import bpy, sys, math
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=a[0])
o = bpy.context.selected_objects[0]; bpy.context.view_layer.objects.active = o
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.0, area_weight=0.0, scale_to_bounds=False)
bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", shape_method="CONCAVE", margin_method="FRACTION", margin=float(a[2]))
bpy.ops.object.mode_set(mode="OBJECT")
uv = o.data.uv_layers.active.data
with open(a[1], "w") as f:
    for p in o.data.polygons:
        f.write(" ".join("%.7f %.7f" % tuple(uv[li].uv) for li in p.loop_indices) + "\\n")
"""


def pieces(V, F):
    key = np.unique(np.round(V / 1e-4).astype(np.int64), axis=0, return_inverse=True)[1].ravel()
    nf = len(F); g = coo_matrix((np.ones(3 * nf), (np.repeat(np.arange(nf), 3), key[F].ravel() + nf)), shape=(nf + key.max() + 1,) * 2)
    return connected_components(g, directed=False)[1][:nf], key


def unwrap(P, lab):
    """P (n,3,3) triangles, lab: piece per face (corners are welded only inside a piece). Per-corner uv (n,3,2) in 0-1."""
    pts = P.reshape(-1, 3); k = np.c_[np.round(pts / 1e-5).astype(np.int64), np.repeat(lab, 3)]
    key, inv = np.unique(k, axis=0, return_inverse=True); inv = inv.ravel(); uniq = np.zeros((len(key), 3)); uniq[inv] = pts
    tri = inv.reshape(-1, 3); srt = np.sort(tri, 1)
    ok = (srt[:, 0] != srt[:, 1]) & (srt[:, 1] != srt[:, 2])
    first = np.unique(srt[ok], axis=0, return_index=True)[1]; keep = np.zeros(len(tri), bool); keep[np.where(ok)[0][first]] = True
    d = tempfile.mkdtemp(); obj, out, scr = (os.path.join(d, n) for n in ("m.obj", "uv.txt", "u.py"))
    with open(obj, "w") as f:
        for p in uniq: f.write("v %.6f %.6f %.6f\n" % tuple(p))
        for t in tri[keep] + 1: f.write("f %d %d %d\n" % tuple(t))
    open(scr, "w").write(_UNWRAP)
    subprocess.run([BLENDER, "-b", "--python", scr, "--", obj, out, str(3.0 / ATLAS)], check=True, capture_output=True)
    uvk = np.loadtxt(out).reshape(-1, 3, 2); assert len(uvk) == keep.sum(), (len(uvk), keep.sum())
    vuv = np.zeros((len(uniq), 2)); vuv[tri[keep].ravel()] = uvk.reshape(-1, 2)
    uv = vuv[tri]; uv[keep] = uvk
    uv[..., 1] = 1.0 - uv[..., 1]                                            # Blender v up -> glTF v down
    return uv


def raster(T, n):
    """T (f,3,2) pixel coords. Returns face id (-1 empty) and barycentrics per pixel of an n x n image."""
    fid = -np.ones((n, n), np.int32); bc = np.zeros((n, n, 3), np.float32)
    for i, t in enumerate(T):
        x0, y0 = np.floor(t.min(0) - 0.5).astype(int); x1, y1 = np.ceil(t.max(0) + 0.5).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, n - 1), min(y1, n - 1)
        if x1 < x0 or y1 < y0: continue
        yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]; px = xx + 0.5; py = yy + 0.5
        (ax, ay), (bx, by), (cx, cy) = t
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-12: continue
        l0 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den; l1 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den; l2 = 1 - l0 - l1
        e = 0.75 / np.sqrt(abs(den))                                         # about half a pixel past the edges, so no gaps
        m = (l0 >= -e) & (l1 >= -e) & (l2 >= -e)
        fid[yy[m], xx[m]] = i; bc[yy[m], xx[m]] = np.stack([l0[m], l1[m], l2[m]], -1)
    return fid, bc


def vnoise(P, scale, seed):
    """Smooth 3D value noise in about -1..1 at the given scale (m)."""
    rng = np.random.default_rng(seed); n = 64; lat = rng.uniform(-1, 1, (n, n, n))
    q = P / scale; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                out = out + w * lat[(i[:, 0] + dx) % n, (i[:, 1] + dy) % n, (i[:, 2] + dz) % n]
    return out


def surface_seeds(V, F, faces, cell, seed):
    """Seed points spread over the surface of the given faces, about one per cell^2 (dart throwing)."""
    rng = np.random.default_rng(seed); A = V[F[faces]]; a = 0.5 * np.linalg.norm(np.cross(A[:, 1] - A[:, 0], A[:, 2] - A[:, 0]), axis=1)
    n = int(a.sum() / (cell * cell) * 6); fi = rng.choice(len(faces), n, p=a / a.sum()); r = rng.uniform(size=(n, 2))
    r[r.sum(1) > 1] = 1 - r[r.sum(1) > 1]; C = A[fi, 0] + r[:, :1] * (A[fi, 1] - A[fi, 0]) + r[:, 1:] * (A[fi, 2] - A[fi, 0])
    r2 = cell * 0.8; grid = {}; pts = []
    for p in C:
        g = tuple(np.floor(p / r2).astype(int)); ok = True
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    for q in grid.get((g[0] + dx, g[1] + dy, g[2] + dz), ()):
                        if ((q - p) ** 2).sum() < r2 * r2: ok = False; break
                    if not ok: break
                if not ok: break
            if not ok: break
        if ok: pts.append(p); grid.setdefault(g, []).append(p)
    return np.array(pts)


def edge_dist(P, S):
    """Distance from each point to the Voronoi border of seeds S, and the nearest seed."""
    d, k = cKDTree(S).query(P, 2); s0, s1 = S[k[:, 0]], S[k[:, 1]]; nrm = s1 - s0; L = np.linalg.norm(nrm, axis=1) + 1e-9
    e = ((P - (s0 + s1) / 2) * nrm).sum(1) / L
    return np.abs(e), k[:, 0]


def ray_hit(o, dvec, T):
    """First hit distance of rays o + t d (t > 0) against triangles T (m,3,3); inf where none."""
    e1 = T[:, 1] - T[:, 0]; e2 = T[:, 2] - T[:, 0]; out = np.full(len(o), np.inf)
    for i in range(len(o)):
        p = np.cross(dvec[i], e2); det = (e1 * p).sum(1); ok = np.abs(det) > 1e-12; inv = np.where(ok, 1 / np.where(ok, det, 1), 0)
        s = o[i] - T[:, 0]; u = (s * p).sum(1) * inv; q = np.cross(s, e1); v = (dvec[i] * q).sum(1) * inv; t = (e2 * q).sum(1) * inv
        m = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-6)
        if m.any(): out[i] = t[m].min()
    return out


def box_tris(c):
    """Closed quad strip helper: c (k,4,3) = rings of 4 points; returns triangles joining ring i to i+1."""
    T = []
    for r in range(len(c) - 1):
        for s in range(4):
            a, b, cc, d = c[r][s], c[r][(s + 1) % 4], c[r + 1][(s + 1) % 4], c[r + 1][s]
            T += [(a, b, cc), (a, cc, d)]
    return T


def collar(V, N, F, J, W, lab, chim, torso, fdom):
    """Stone mound round the chimney's lowest course. Returns triangles (t,3,3), corner normals (t,3,3), J/W per corner.

    Run 50362412242: a collar with a flat bottom (a fixed 5 cm under the course) hung in the air where the course stands
    clear of his back and read as a plate with a ruler-straight lower edge and a saw-tooth top; the rubble read as spikes
    in front views. So: no rubble, and a rounded mound from a rim just above the cut down to his back, its foot on the
    nearest point of his back for every column round the course, with smooth normals.
    """
    cen = {l: V[np.unique(F[lab == l])].mean(0) for l in chim}
    low = min(chim, key=lambda l: cen[l][1]); high = max(chim, key=lambda l: cen[l][1] if (lab == l).sum() == 28 else -9)
    ax = cen[high] - cen[low]; ax /= np.linalg.norm(ax)
    vs = np.unique(F[lab == low]); Q = V[vs] - cen[low]; Q = Q - np.outer(Q @ ax, ax)
    # the course is square, so SVD axes are arbitrary (a square has two equal singular values) and can sit at 45 deg to
    # its sides - the collar then turned into a bigger diamond whose corners stuck out as slabs (run 50338004735).
    # Take the axes of the smallest-area enclosing rectangle instead, so the collar follows the bricks' own sides.
    a0 = np.cross(ax, [1.0, 0, 0] if abs(ax[0]) < 0.9 else [0, 0, 1.0]); a0 /= np.linalg.norm(a0); b0 = np.cross(ax, a0)
    best = None
    for th in np.radians(np.arange(0, 90, 0.25)):
        c1 = np.cos(th) * a0 + np.sin(th) * b0; c2 = np.cross(ax, c1)
        ex, ey = np.abs(Q @ c1).max(), np.abs(Q @ c2).max()
        if best is None or ex * ey < best[0]: best = (ex * ey, c1, c2, ex, ey)
    _, e1, e2, hx, hy = best
    print(f"[stone] course footprint {hx * 200:.1f} x {hy * 200:.1f} cm")
    bot = (V[vs] - cen[low]) @ ax; base = cen[low] + ax * bot.min()
    limbs = ['Head', 'neck_01', 'upperarm_l', 'upperarm_r', 'lowerarm_l', 'lowerarm_r', 'hand_l', 'hand_r']
    tm = (lab == torso) & ~np.isin(fdom, limbs); TT = V[F[tm]]; TN = N[F[tm]].mean(1)
    # his back as dense surface samples (about one per 5 mm), with the mesh normals
    rng = np.random.default_rng(11); ar = 0.5 * np.linalg.norm(np.cross(TT[:, 1] - TT[:, 0], TT[:, 2] - TT[:, 0]), axis=1)
    ns = int(ar.sum() / 0.005 ** 2); fi = rng.choice(len(TT), ns, p=ar / ar.sum()); r_ = rng.uniform(size=(ns, 2))
    r_[r_.sum(1) > 1] = 1 - r_[r_.sum(1) > 1]
    SP = TT[fi, 0] + r_[:, :1] * (TT[fi, 1] - TT[fi, 0]) + r_[:, 1:] * (TT[fi, 2] - TT[fi, 0])
    SN = TN[fi] / (np.linalg.norm(TN[fi], axis=1, keepdims=True) + 1e-12); stree = cKDTree(SP)
    # ring round the course: points on its sides plus quarter arcs at the corners, each with an outward direction,
    # so ring(d) is the course outline grown by d with round corners (the same index on every ring)
    NS, NC = 20, 5; cs = [(-1, -1), (1, -1), (1, 1), (-1, 1)]; sn = [(0, -1), (1, 0), (0, 1), (-1, 0)]; B = []; D = []
    for s in range(4):
        a, b = np.array(cs[s], float), np.array(cs[(s + 1) % 4], float)
        for i in range(NS): B.append(a + (b - a) * i / NS); D.append(np.array(sn[s], float))
        a1 = np.arctan2(sn[s][1], sn[s][0]); a2 = a1 + np.pi / 2
        for i in range(1, NC): t = a1 + (a2 - a1) * i / NC; B.append(b); D.append(np.array([np.cos(t), np.sin(t)]))
    B = np.array(B) * [hx, hy]; D = np.array(D); n = len(B)
    def at(d, h):                                                        # 3D points of ring d at heights h (along the chimney)
        q = B + D * d; return base[None] + q[:, :1] * e1 + q[:, 1:] * e2 + np.asarray(h)[:, None] * ax
    TOP0 = 0.45
    def contact(d):                                                      # where a column at d first meets his body from above
        t = ray_hit(at(d, np.full(n, TOP0)), np.repeat(-ax[None], n, 0), TT); return TOP0 - t
    def smooth(c, sig):
        k = np.exp(-0.5 * (np.arange(-int(3 * sig), int(3 * sig) + 1) / sig) ** 2); k /= k.sum(); m = len(k) // 2
        return np.convolve(np.r_[c[-m:], c, c[:m]], k, "valid")
    BAND = float(os.environ.get('STONE_BAND', 0.035)); SINK = 0.05
    d0, d1, d3 = 0.004, 0.014, 0.030
    c0 = contact(d0)
    # the chimney leans back off his shoulders: on its front side his body comes far up the bricks, on its rear and outer
    # sides the bottom course hangs 10-16 cm clear of his back (a ray down those columns meets his hips). The rim sits a
    # band above the cut (or above the course bottom where there is no cut), and the mound runs from it down to his back.
    hang = ~(c0 > -0.05); c0 = np.where(hang, 0.0, c0)
    print(f"[stone] course bottom hangs clear of his back on {hang.mean() * 100:.0f}% of the ring; cut up to {c0.max() * 100:.0f} cm")
    up = np.maximum.reduce([np.roll(c0, k) for k in range(-3, 4)])
    top = smooth(up, 3.0) + BAND
    rim = at(d1, top + 0.004)
    def onback(Pq, sink):
        k = stree.query(Pq)[1]; return SP[k] - SN[k] * sink
    f0 = onback(at(d3, top - 0.03), 0.0)
    f0 = np.stack([smooth(f0[:, c], 2.5) for c in range(3)], -1)                 # no crossing feet
    foot = onback(f0, 0.012)                                                      # just under his surface
    L = np.linalg.norm(rim - foot, axis=1)
    # where his back is far (the course hangs clear), a long web down to it showed edge-on as a stray strip below the
    # bricks: there the mound stops on the bricks as a small rounded bead round the course bottom instead
    wb = np.clip((L - 0.065) / 0.025, 0, 1); wb = np.clip(smooth(np.maximum.reduce([np.roll(wb, k) for k in range(-2, 3)]), 2.0), 0, 1)
    bead = at(d0 + 0.002, np.full(n, -0.004))
    foot = foot * (1 - wb[:, None]) + bead * wb[:, None]
    L = np.linalg.norm(rim - foot, axis=1)
    out3 = D[:, :1] * e1 + D[:, 1:] * e2
    def mid(t, bulge):
        return rim + (foot - rim) * t + (out3 * 0.8 + ax[None] * 0.3) * (L * bulge)[:, None]
    # the closing row sinks 5 cm only where his back cuts the course; elsewhere it sits on the course bottom edge (5 cm
    # under it, it hung in the air below the bricks as a strip)
    rows = [at(d0, np.where(c0 > 0.02, c0 - SINK, np.minimum(c0, 0.0))), at(d0, top), rim, mid(0.33, 0.16), mid(0.67, 0.12), foot]
    print(f"[stone] mound from rim to foot {L.min() * 100:.1f}-{L.max() * 100:.1f} cm; a bead on the bricks on {(wb > 0.5).mean() * 100:.0f}% of the ring")
    if os.environ.get("STONE_DBG"): print("[stone] L", np.round(L * 100).astype(int).tolist()); print("[stone] top", np.round(top * 100).astype(int).tolist())
    R = len(rows); PV = np.concatenate(rows); vid = []
    for r in range(R):
        r1 = (r + 1) % R                                                              # the last pair closes the bottom inside him
        for i in range(n):
            j = (i + 1) % n; vid += [(r * n + i, r * n + j, r1 * n + j), (r * n + i, r1 * n + j, r1 * n + i)]
    vid = np.array(vid)
    fn = np.cross(PV[vid[:, 1]] - PV[vid[:, 0]], PV[vid[:, 2]] - PV[vid[:, 0]])
    if (fn[2 * n:4 * n] @ ax).sum() < 0: vid = vid[:, [0, 2, 1]]; fn = -fn       # the rim (row 1 -> 2) faces up
    vn = np.zeros((R * n, 3))
    for c in range(3): np.add.at(vn, vid[:, c], fn)                               # smooth normals
    vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    T = PV[vid]; CN = vn[vid]
    # skin: the whole mound rides with the chimney (spine_03). Skinning its foot to his back stretched it between the two
    # in Sword_Attack and Spell_Simple_Shoot (tear check 21 -> 707 cm2)
    src_v = np.full(R * n, vs[0])
    CJ = J[src_v][vid]; CW = W[src_v][vid]
    print(f"[stone] collar {len(T)} faces, no rubble")
    return T, CN, CJ, CW, len(T)


def main(src, out_dir):
    h = G.Hero(src); j, b = G.load(src); V, N, UV, J, W, F = h.V, h.N, h.UV, h.J, h.W, h.F; jn = h.jnames
    stem = src[:-4]; alb = np.asarray(Image.open(stem + "_albedo.jpg").convert("RGB")).astype(np.float32)
    glo = np.asarray(Image.open(stem + "_glow.png").convert("RGB")).astype(np.float32)
    mat = np.asarray(Image.open(stem + "_mat.png").convert("RGB")).astype(np.float32)
    lab, _ = pieces(V, F); cnt = np.bincount(lab); torso = cnt.argmax()
    dom = np.array([jn[J[i][np.argmax(W[i])]] for i in range(len(V))]); fdom = dom[F[:, 0]]
    rigid = np.array([W[np.unique(F[lab == l])].max(1).min() > 0.99 for l in range(len(cnt))])
    def bone_of(l): return np.bincount([jn.index(x) for x in fdom[lab == l]]).argmax()
    big = {}
    for l in range(len(cnt)):
        bb = jn[bone_of(l)]
        if bb not in big or cnt[l] > cnt[big[bb]]: big[bb] = l
    chim = [l for l in range(len(cnt)) if l != torso and jn[bone_of(l)] == "spine_03" and rigid[l]]
    poker = [l for l in range(len(cnt)) if jn[bone_of(l)] == "hand_r" and l != big["hand_r"]]
    keep = np.isin(lab, chim + poker)                                     # faces that keep their own picture
    print(f"[stone] {len(cnt)} pieces: torso {cnt[torso]} faces, chimney {len(chim)} pieces, poker {len(poker)} pieces")

    # chimney collar, appended as new faces (own vertices, smooth normals)
    CT, CN, CJ, CW, ncol = collar(V, N, F, J, W, lab, chim, torso, fdom)
    nv0 = len(V)
    V = np.r_[V, CT.reshape(-1, 3)]; N = np.r_[N, CN.reshape(-1, 3)]; UV = np.r_[UV, np.zeros((len(CT) * 3, 2))]
    J = np.r_[J, CJ.reshape(-1, J.shape[1])]; W = np.r_[W, CW.reshape(-1, W.shape[1])]
    F = np.r_[F, nv0 + np.arange(len(CT) * 3).reshape(-1, 3)]; nf0 = len(lab)
    fdom = np.r_[fdom, np.full(len(CT), 'collar')]; lab = np.r_[lab, np.full(len(CT), lab.max() + 1)]; keep = np.r_[keep, np.zeros(len(CT), bool)]
    iscol = np.zeros(len(F), bool); iscol[nf0:nf0 + ncol] = True

    # one unwrap of everything
    NUV = unwrap(V[F], lab); T = NUV * ATLAS
    fid, bc = raster(T, ATLAS); filled = fid >= 0
    print(f"[stone] atlas {ATLAS}^2: {filled.mean() * 100:.0f}% covered")
    idx = distance_transform_edt(~filled, return_distances=False, return_indices=True)
    near = distance_transform_edt(~filled) <= 8
    fidp = np.where(near, fid[idx[0], idx[1]], -1); bcp = bc[idx[0], idx[1]]
    m = fidp >= 0; f_ = fidp[m]; w_ = bcp[m]
    P = np.einsum("nk,nkc->nc", w_, V[F[f_]]); ouv = np.einsum("nk,nkc->nc", w_, UV[F[f_]])
    def old(img):
        hh, ww = img.shape[:2]; r = np.clip(ouv[:, 1] * hh - 0.5, 0, hh - 1); c = np.clip(ouv[:, 0] * ww - 0.5, 0, ww - 1)
        return np.stack([map_coordinates(img[..., k], [r, c], order=1) for k in range(img.shape[2])], -1)
    oalb, oglo, omat = old(alb), old(glo), old(mat)

    # the stone, from rest-pose position
    stone_f = ~keep[f_]
    Pw = P + WOBBLE * np.stack([vnoise(P, 0.09, s) for s in (1, 2, 3)], -1)
    seeds = surface_seeds(V, F, np.where(~keep)[0], CELL, 3); e, cid = edge_dist(Pw, seeds)
    fseeds = surface_seeds(V, F, np.where(~keep)[0], FINE, 4); fe, fcid = edge_dist(Pw + 0.5 * (Pw - P), fseeds)
    rng = np.random.default_rng(9); tone = np.clip(rng.normal(size=len(seeds)), -1.4, 1.4)   # capped: a 2-sigma plate read as a pale patch (run 50338004735)
    fracture = rng.uniform(size=len(seeds)) < 0.35
    wmain = CRACKW * (1 + 0.4 * vnoise(P, 0.05, 6))
    c_main = np.clip(1 - e / wmain, 0, 1) ** 0.7
    c_fine = np.clip(1 - fe / (CRACKW * 0.45), 0, 1) ** 0.8 * fracture[cid] * np.clip((e - 0.02) / 0.02, 0, 1) * 0.65
    bevel = np.clip(e / (CELL * 0.22), 0, 1); grain = 0.6 * vnoise(P, 0.012, 7) + 0.4 * vnoise(P, 0.04, 8)
    lum = SPREAD * (0.55 * tone[cid] + 0.6 * grain) - SPREAD * 1.3 * (1 - bevel) ** 2
    col = PLATE[None] + lum[:, None]
    # his face: the light and shade of the old paint, in the new stone colour, no cracks across it
    head = np.array([("head" in str(x).lower()) for x in fdom]); fz = (N[F[:, 0]][:, 2] + N[F[:, 1]][:, 2] + N[F[:, 2]][:, 2]) / 3
    face_f = head & (fz > -0.2) & ~keep
    hv = np.unique(F[face_f]); wf_v = np.zeros(len(V)); wf_v[hv] = 1.0
    tree = cKDTree(V); wf_s = np.array([wf_v[nb].mean() for nb in tree.query_ball_point(V, 0.05)])
    wf = np.einsum("nk,nk->n", w_, wf_s[F[f_]]) ** 1.5
    ol = oalb.mean(1); hl = ol / (np.median(ol[face_f[f_]]) + 1e-6) if face_f.any() else 1.0
    col = col * (1 - wf[:, None]) + (PLATE[None] * np.clip(hl * 0.9, 0.35, 1.25)[:, None] + lum[:, None] * 0.4) * wf[:, None]
    crack = np.maximum(c_main, c_fine) * (1 - wf)
    col = col * (1 - crack[:, None]) + CRACK[None] * crack[:, None]
    if iscol.any():                                                     # the collar: the same stone, a shade darker and cooler
        cm = iscol[f_]; col[cm] = col[cm] * np.array([0.94, 0.94, 0.96])
    # glowing seams: main cracks in the zones the old glow map lit (chest, arms), kept away from the face
    g_face = oglo.mean(1)
    gf = np.zeros(len(F)); np.add.at(gf, f_, g_face); gcount = np.bincount(f_, minlength=len(F)); gf = gf / np.maximum(gcount, 1)
    hot = np.where((gf > 25) & ~keep & ~face_f)[0]
    if len(hot):
        dz = cKDTree(V[F[hot]].mean(1)).query(P)[0]; zone = np.clip(1 - dz / 0.07, 0, 1) * (1 - wf)
    else:
        zone = np.zeros(len(P))
    glowk = np.clip(1 - e / (wmain * 2.0), 0, 1) ** 0.6 * zone
    col = col * (1 - glowk[:, None]) + GLOWC[None] * glowk[:, None]
    gcol = GLOWC[None] * glowk[:, None]
    eyes = head[f_] & ~keep[f_]
    eg = oglo[eyes].max(1, keepdims=True) * (EYEC[None] / 255.0)         # his card's orange-red, at the old eye brightness
    gcol[eyes] = np.maximum(gcol[eyes], eg); col[eyes] = np.where(oglo[eyes].mean(1, keepdims=True) > 30, oalb[eyes] * 0.3 + np.array([150.0, 55.0, 20.0])[None] * 0.7, col[eyes])
    # chimney and poker: their own pictures
    k_ = ~stone_f; col[k_] = oalb[k_]; gcol[k_] = oglo[k_]
    mcol = omat.copy(); mcol[stone_f] = (0, 90, 0)
    print(f"[stone] {len(seeds)} plates, {fracture.sum()} with fractures; glowing seams on {(glowk > 0.3).mean() * 100:.2f}% of texels; face blend on {(wf > 0.5).mean() * 100:.1f}%")

    def put(vals, fill):
        im = np.zeros((ATLAS, ATLAS, vals.shape[1]), np.float32); im[:] = fill; im[m] = vals; return np.clip(im, 0, 255).astype(np.uint8)
    os.makedirs(out_dir, exist_ok=True); ob = os.path.join(out_dir, os.path.basename(stem))
    A = put(col, PLATE); Image.fromarray(A).save(ob + "_albedo.png")
    Image.fromarray(put(gcol, 0)).resize((ATLAS // 2, ATLAS // 2), Image.LANCZOS).save(ob + "_glow.png")
    Image.fromarray(put(mcol, (0, 90, 0))).resize((512, 512), Image.LANCZOS).save(ob + "_mat.png")

    # new vertices: one per (old vertex, new uv) pair
    corner_v = F.ravel(); corner_uv = NUV.reshape(-1, 2)
    kk = np.c_[corner_v, np.round(corner_uv * ATLAS * 64).astype(np.int64)]
    uk, inv = np.unique(kk, axis=0, return_inverse=True); inv = inv.ravel()
    ov = uk[:, 0]; nuv = np.zeros((len(uk), 2)); nuv[inv] = corner_uv
    V2, N2, J2, W2 = V[ov], N[ov], J[ov], W[ov]; F2 = inv.reshape(-1, 3)
    nb = G.set_geometry(j, b, V2, N2, nuv, J2, W2, F2); G.save(ob + ".glb", j, nb)
    print(f"[stone] {os.path.basename(ob)}.glb: {len(V2)} vertices, {len(F2)} faces, atlas {ATLAS}x{ATLAS}")


if __name__ == "__main__":
    main(*sys.argv[1:3])
