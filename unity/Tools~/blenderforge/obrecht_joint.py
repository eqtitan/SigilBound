"""Obrecht's left shoulder joint, re-skinned in fresh stone like his upper arm (L338, after obrecht_arm.py / L336).

    python obrecht_joint.py SRC_HD.glb OUT_DIR

obrecht_arm.py gave the raised left upper arm its own stone in a new atlas column, but left out the shoulder cap and the
joint between arm and shoulder blade: there the old image-to-3D atlas paints smeared, flat, padded chips that read as flat
grey blocks in the gallery's back view (real build 49199841973, back Interact 2-3; L338 names the faces). Here those faces
stop using the old atlas too:
  1. select the old-atlas faces (u < OLD_U) of upperarm_l and clavicle_l with x > 0.12 on the back of the shoulder, plus
     spine_03/spine_02 faces within NEAR metres of them on the left back;
  2. give them their own vertices and a planar unwrap along the region's mean normal, in a second new atlas column
     (albedo 1792 -> 2048; normal, glow, mat, ao widened alike; old u scaled);
  3. paint it with the same procedural stone as the arm (stone() from obrecht_arm.py, colours, mean and spread measured
     from his forearm), not periodic;
  4. level the seams against the neighbouring paint (the arm column and the old back) over LEVEL metres.
Positions, weights and every other face are unchanged.
"""
import sys, os
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from obrecht_arm import stone, CELL, CRACKW, UPX

PADW = 512                   # new column: the joint plus his whole upper back (L408)
OLD_U = 1536 / 1792          # left of this = the old image-to-3D atlas (the arm column sits right of it)
XMIN = 0.12                  # the joint region starts this far out on his left (m)
ZBACK = -0.06                # back of the shoulder (rest z, the hero faces +Z)
REACH = 0.32                 # within this of the upper-arm joint (m)
NEAR = 0.12                  # spine faces this close to the arm/clavicle set join it (m)
LEVEL = 0.025                # seam levelling fall-off (m)
OFFCAP = float(os.environ.get("JOINT_OFFCAP", 12))   # seam levelling may move the colour this far at most (0-255)
BACKNZ = float(os.environ.get("JOINT_BACKNZ", 0.25))    # upper-body faces whose normal z is below this (back and sides; the crisp front stays) (rest, hero faces +Z)
BACKY = float(os.environ.get("JOINT_BACKY", 1.05))      # and above this height (m): above the belt
BACKBONES = os.environ.get("JOINT_BACKBONES", "spine_01,spine_02,spine_03,clavicle_l,clavicle_r,upperarm_l,upperarm_r").split(",")


BLENDER = os.environ.get("BLENDER", r"C:/Program Files/Blender Foundation/Blender 4.2/blender.exe")
_LSCM = """
import bpy, sys
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=a[0])
o = bpy.context.selected_objects[0]; bpy.context.view_layer.objects.active = o
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.unwrap(method="CONFORMAL", margin=0.0)
bpy.ops.object.mode_set(mode="OBJECT")
uv = o.data.uv_layers.active.data
with open(a[1], "w") as f:
    for p in o.data.polygons:
        f.write(" ".join("%.7f %.7f" % tuple(uv[li].uv) for li in p.loop_indices) + "\\n")
"""


def lscm(P0):
    """P0: (n, 3, 3) triangles, corners shared by position. Returns per-corner (u, v), (n*3,) each, in Blender's 0-1 units."""
    import tempfile, subprocess
    pts = P0.reshape(-1, 3); key, inv = np.unique(np.round(pts / 1e-5).astype(np.int64), axis=0, return_inverse=True)
    inv = inv.ravel(); uniq = np.zeros((len(key), 3)); uniq[inv] = pts
    d = tempfile.mkdtemp(); obj, out, scr = (os.path.join(d, n) for n in ("r.obj", "uv.txt", "lscm.py"))
    tri = inv.reshape(-1, 3); srt = np.sort(tri, 1)
    ok = (srt[:, 0] != srt[:, 1]) & (srt[:, 1] != srt[:, 2])             # Blender drops faces with a repeated corner
    first = np.unique(srt[ok], axis=0, return_index=True)[1]; keep = np.zeros(len(tri), bool); keep[np.where(ok)[0][first]] = True   # and duplicates
    with open(obj, "w") as f:
        for p in uniq: f.write("v %.6f %.6f %.6f\n" % tuple(p))
        for t in tri[keep] + 1: f.write("f %d %d %d\n" % tuple(t))
    open(scr, "w").write(_LSCM)
    subprocess.run([BLENDER, "-b", "--python", scr, "--", obj, out], check=True, capture_output=True)
    uvk = np.loadtxt(out).reshape(-1, 3, 2)
    assert len(uvk) == keep.sum(), (len(uvk), keep.sum())
    vuv = np.zeros((len(uniq), 2)); vuv[tri[keep].ravel()] = uvk.reshape(-1, 2)   # per welded corner (one island: one uv each)
    uv = vuv[tri]; uv[keep] = uvk
    return uv[:, :, 0].ravel(), -uv[:, :, 1].ravel()


def main(src, out_dir):
    h = G.Hero(src); j, b = G.load(src); V, N, UV, J, W, F = h.V, h.N, h.UV, h.J, h.W, h.F; jn = h.jnames
    stem = src[:-4]; alb = np.asarray(Image.open(stem + "_albedo.jpg").convert("RGB")).astype(float); H, W0 = alb.shape[:2]; WN = W0 + PADW
    assert W0 == 1792, f"expects the arm-column atlas (1792 wide), got {W0}"
    ua = np.linalg.inv(h.IBM[jn.index("upperarm_l")])[:3, 3]
    dom = np.array([jn[J[i][np.argmax(W[i])]] for i in range(len(V))]); fdom = dom[F]
    cen = V[F].mean(1); fu = UV[F][:, :, 0].mean(1)
    old = (UV[F][:, :, 0] < OLD_U).all(1)
    near_arm = np.linalg.norm(cen - ua, axis=1) < REACH
    A = old & near_arm & (np.isin(fdom, ["upperarm_l", "clavicle_l"]).sum(1) >= 2) & (cen[:, 0] > XMIN) & (cen[:, 2] < ZBACK)
    from scipy.spatial import cKDTree
    dA = cKDTree(cen[A]).query(cen)[0]
    B = old & (np.isin(fdom, ["spine_03", "spine_02"]).sum(1) >= 2) & (cen[:, 0] > 0.0) & (cen[:, 2] < ZBACK) & (dA < NEAR)
    # the whole upper back too (L408: real build 50226316072 showed the old atlas's jagged pale chips and a ragged dark line
    # down the spine groove all over the shoulder blades, and a ragged pale edge under the chimney): every old-atlas face
    # of spine_02/spine_03/the clavicles facing backwards, on the body piece only (the chimney is its own piece)
    vk = np.unique(np.round(V / 1e-4).astype(np.int64), axis=0, return_inverse=True)[1].ravel()[F]
    nf = len(F); rr = np.repeat(np.arange(nf), 3); g = coo_matrix((np.ones(3 * nf), (rr, vk.ravel() + nf)), shape=(nf + vk.max() + 1,) * 2)
    lab = connected_components(g, directed=False)[1][:nf]; body = lab == np.bincount(lab).argmax()
    fnz = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fnz = fnz[:, 2] / np.maximum(np.linalg.norm(fnz, axis=1), 1e-12)
    C = old & body & (np.isin(fdom, BACKBONES).sum(1) >= 2) & (fnz < BACKNZ) & (cen[:, 1] > BACKY)
    sel = A | B | C
    print(f"[joint] {A.sum()} arm/clavicle + {B.sum()} joint back + {(C & ~A & ~B).sum()} upper-back faces re-skinned")

    # conformal (LSCM) unwrap of the region in Blender: a planar projection stretched the faces that wrap over the shoulder
    # (median 1.6x, p95 10x), which smears the stone back into blocks. Scaled so the region keeps UPX px per metre overall.
    P0 = V[F[sel]]; fn = np.cross(P0[:, 1] - P0[:, 0], P0[:, 2] - P0[:, 0]); a3 = 0.5 * np.linalg.norm(fn, axis=1)
    # one LSCM per connected island (a wider region falls apart into several), each at UPX px/m, turned so its long axis
    # runs down the column, then shelf-packed into the PADW x H column
    sk = np.unique(np.round(P0.reshape(-1, 3) / 1e-3).astype(np.int64), axis=0, return_inverse=True)[1].ravel().reshape(-1, 3)
    ns = len(sk); gg = coo_matrix((np.ones(3 * ns), (np.repeat(np.arange(ns), 3), sk.ravel() + ns)), shape=(ns + sk.max() + 1,) * 2)
    il = connected_components(gg, directed=False)[1][:ns]
    pu = np.zeros(3 * ns); pv = np.zeros(3 * ns); a2 = np.zeros(ns); boxes = []
    for i in np.unique(il):
        m = np.where(il == i)[0]
        if len(m) < 3:                                   # slivers: a flat projection is enough
            q = P0[m].reshape(-1, 3); q = q - q.mean(0); ax = np.linalg.svd(q, full_matrices=False)[2][:2]; uu = q @ ax.T
            u_, v_ = uu[:, 0], uu[:, 1]
        else:
            u_, v_ = lscm(P0[m])
        T = np.c_[u_, v_].reshape(-1, 3, 2); e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]; ar2 = 0.5 * np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0])
        if ar2.sum() < 1e-9 or (ar2 < 1e-12).mean() > 0.3:   # degenerate unwrap: project each face flat instead
            q = P0[m].reshape(-1, 3); q = q - q.mean(0); ax = np.linalg.svd(q, full_matrices=False)[2][:2]; uu = q @ ax.T
            u_, v_ = uu[:, 0], uu[:, 1]; T = np.c_[u_, v_].reshape(-1, 3, 2); e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]
            ar2 = 0.5 * np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) + 1e-12
        k = np.sqrt(a3[m].sum() / max(ar2.sum(), 1e-12)) * UPX; q = np.c_[u_, v_] * k; ar2 = ar2 * k * k
        q = q - q.mean(0); ev = np.linalg.eigh(q.T @ q)[1][:, ::-1]; q = q @ ev; q = q[:, ::-1]; q -= q.min(0)
        if q[:, 0].max() > q[:, 1].max(): q = q[:, ::-1]
        ci = (3 * m[:, None] + np.arange(3)).ravel(); pu[ci], pv[ci] = q[:, 0], q[:, 1]; a2[m] = ar2
        boxes.append((q[:, 1].max(), q[:, 0].max(), ci)); print(f"[joint]   island {len(m)} faces {q[:, 0].max():.0f}x{q[:, 1].max():.0f} px, area {a3[m].sum():.3f} m2") if len(m) > 20 or max(q.max(0)) > 200 or len(boxes) < 3 else None
    print(f"[joint] {len(boxes)} islands, faces per island max {np.bincount(il).max()}")
    boxes.sort(key=lambda t: -t[0]); x = y = sh = 0.0; GAP = 6
    for hgt, wid, ci in boxes:                           # shelves across the column, tallest first
        if x + wid > PADW - 8: x, y, sh = 0.0, y + sh + GAP, 0.0
        pu[ci] += x; pv[ci] += y; x += wid + GAP; sh = max(sh, hgt)
    cw, ch = int(np.ceil(pu.max())) + 8, int(np.ceil(pv.max())) + 8
    assert cw <= PADW and ch <= H, (cw, ch)
    st = a3 * UPX * UPX / np.maximum(a2, 1e-9)
    print(f"[joint] LSCM unwrap {len(boxes)} islands in {cw}x{ch} px, area stretch median {np.median(st):.2f} p95 {np.percentile(st, 95):.2f} max {st.max():.1f}")
    oy = (H - ch) // 2                          # centred vertically in the column
    row, col = 4 + oy + pv, 4 + pu

    g6 = np.linspace(0.05, 0.9, 6); bc = np.array([[p, q, 1 - p - q] for p in g6 for q in g6 if p + q < 0.95])
    fore = ((fdom == "lowerarm_l").sum(1) >= 2) & old
    fs = np.einsum("kj,fjc->fkc", bc, UV[F[fore]]).reshape(-1, 2)
    ftx = alb[np.clip((fs[:, 1] * H).astype(int), 0, H - 1), np.clip((fs[:, 0] * W0).astype(int), 0, W0 - 1)]
    flum = ftx.mean(1); plate = np.median(ftx[(flum > np.percentile(flum, 30)) & (flum < np.percentile(flum, 80))], 0)
    crack = np.median(ftx[flum < np.percentile(flum, 4)], 0); sd = ftx[(flum > np.percentile(flum, 15))].mean(1).std()
    patch = stone(H, PADW, 10 * H, CELL * UPX, plate, crack, sd, CRACKW * UPX, seed=11)   # period far beyond the column: not periodic
    pm = patch.reshape(-1, 3); patch = (patch - pm.mean(0)) / (pm.std(0) + 1e-6) * ftx.std(0) + ftx.mean(0)
    # lift the noise's broad dark spots (they read as soot blotches on a lit back, L408); thin cracks barely move the blur
    from scipy.ndimage import gaussian_filter as _gf
    lum = patch.mean(2); low = _gf(lum, 10); floor = np.median(low) - 1.0 * low.std()
    patch = np.clip(patch + np.clip(floor - low, 0, None)[..., None], 0, 255)
    print(f"[joint] dark spots lifted: {(low < floor).mean() * 100:.1f}% of the column")
    print(f"[joint] stone from his forearm: plate {np.round(plate)}, crack {np.round(crack)}, spread {sd:.1f}")

    # seam levelling (as obrecht_arm.py): each border corner takes the neighbouring old faces' paint, spread smoothly inward
    from scipy.ndimage import gaussian_filter
    fuv = np.einsum("kj,fjc->fkc", bc, UV[F]); ftone = alb[np.clip((fuv[..., 1] * H).astype(int), 0, H - 1), np.clip((fuv[..., 0] * W0).astype(int), 0, W0 - 1)].mean(1)
    key = np.unique(np.round(V / 1e-4).astype(np.int64), axis=0, return_inverse=True)[1].ravel()
    selk = key[F[sel]].ravel(); acc = {}
    for fi in np.where(~sel)[0]:
        for kk in key[F[fi]]: acc.setdefault(kk, []).append(ftone[fi])
    bnd = np.array([kk in acc for kk in selk])
    px_ = np.c_[row, col][bnd]
    blur = np.stack([gaussian_filter(patch[..., c], 6) for c in range(3)], -1)
    newc = blur[np.clip(px_[:, 0].astype(int), 0, H - 1), np.clip(px_[:, 1].astype(int), 0, PADW - 1)]
    off = np.array([np.mean(acc[kk], 0) for kk in selk[bnd]]) - newc
    off = np.clip(off, -OFFCAP, OFFCAP)          # a dark neighbour (belt, crease paint) must not bleed a dark halo into the stone
    sg = LEVEL * UPX; tree = cKDTree(px_); yy, xx = np.mgrid[0:H, 0:PADW]; q = np.c_[yy.ravel(), xx.ravel()]
    num = np.zeros((len(q), 3)); den = np.zeros(len(q))
    for i, nb in enumerate(tree.query_ball_point(q, 3 * sg)):
        if not nb: continue
        w = np.exp(-((px_[nb] - q[i]) ** 2).sum(1) / (2 * sg * sg)); num[i] = w @ off[nb]; den[i] = w.sum()
    patch = np.clip(patch + (num / np.maximum(den, 1.0)[:, None]).reshape(H, PADW, 3), 0, 255)
    print(f"[joint] seam levelling: {bnd.sum()} border corners, mean |offset| {np.abs(off).mean():.1f}")

    os.makedirs(out_dir, exist_ok=True); ob = os.path.join(out_dir, os.path.basename(stem))
    def widen(name, fill, put=None, keep=False):
        p = stem + "_" + name
        if not os.path.exists(p): return
        im = Image.open(p); mode = im.mode; w0, h0 = im.size; worig = w0
        w1 = w0
        while (w1 * WN) % W0 or (w1 * WN // W0) % 4: w1 += 1
        if w1 != w0: im = im.resize((w1, h0), Image.LANCZOS); w0 = w1
        wn = w0 * WN // W0
        out = Image.new(mode, (wn, h0), fill if mode != "L" else fill[0]); out.paste(im, (0, 0))
        if put is not None:
            k = w0 / W0; pi = Image.fromarray(put.astype(np.uint8)).convert(mode)
            out.paste(pi.resize((max(1, round(PADW * k)), max(1, round(H * k))), Image.LANCZOS), (w0, 0))
        if keep: out = out.resize((worig, h0), Image.LANCZOS)
        return out
    widen("albedo.jpg", (110, 108, 106), patch).save(ob + "_albedo.png")
    widen("normal.jpg", (128, 128, 255)).save(ob + "_normal.png")
    widen("ao.jpg", (255, 255, 255), keep=True).save(ob + "_ao.jpg", quality=95)
    for nm, fill in (("glow.png", (0, 0, 0)), ("mat.png", (0, 0, 0))):
        im = widen(nm, fill)
        if im is not None: im.save(ob + "_" + nm)

    fu_ = W0 / WN; UV2 = UV.copy(); UV2[:, 0] *= fu_
    sf = np.where(sel)[0]; nv = len(V); idx = F[sf].ravel()
    NV = np.c_[(W0 + col) / WN, row / H]
    assert NV[:, 0].min() >= W0 / WN and NV[:, 0].max() <= 1 and NV[:, 1].min() >= 0 and NV[:, 1].max() <= 1, "new UVs must stay in the new column (L336)"
    V2 = np.r_[V, V[idx]]; N2 = np.r_[N, N[idx]]; UV2 = np.r_[UV2, NV]; J2 = np.r_[J, J[idx]]; W2 = np.r_[W, W[idx]]
    F2 = F.copy(); F2[sf] = (nv + np.arange(len(idx))).reshape(-1, 3)
    used = np.zeros(len(V2), bool); used[F2.ravel()] = True; remap = np.cumsum(used) - 1
    V2, N2, UV2, J2, W2 = V2[used], N2[used], UV2[used], J2[used], W2[used]; F2 = remap[F2]
    nb = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2); G.save(ob + ".glb", j, nb)
    print(f"[joint] {os.path.basename(ob)}.glb: {len(V2)} vertices, {len(F2)} faces, atlas {WN}x{H}")


if __name__ == "__main__":
    main(*sys.argv[1:3])
