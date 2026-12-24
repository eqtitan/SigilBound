"""Stage 4: a hand-built hero as the game wants it: one body mesh, one texture sheet, the glass apart (free, 2026-12-23).

    python export_hero.py clemence WORK_DIR PARTS_DIR [--size 2048] [--cut SEEN.npz]

Writes WORK_DIR/SB_Hero_<id>_HD.glb with _albedo.png, _normal.png and _mat.png (red metal, green smoothness). Then compress-hd.mjs,
compress-textures.py, bake-maps.mjs --normal keep and face-rig.mjs, see build_clemence.sh.
A part is one of: a finished sheet (the armour's, the hair, the props: placed whole), a painted sheet cut into its islands (skin and
eyes: only what shows is kept, each island at its own density), or plain cloth and leather, whose folds are worked out here.
The skeleton is the library's 65 joints with her own proportions, so the marker bone rest_fit is needed: without it the shared
clips put the library's bone lengths back (RigExtras).
"""
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import clemence_blockout as bl, clemence_head as ch, armour_kit as ak; from PIL import Image; from scipy.ndimage import gaussian_filter; bt = bl.bt; g = bt.g
sm = ak.sm; SKIN, SUIT, STEEL, GOLD, LEATHER, HAIR, LINING, EYE, BROW, GLASS = range(10); GAP = 5
CLOTH = {SUIT: ((40, 33, 31), .0, .20), LEATHER: ((74, 49, 36), .0, .34)}
DENS = {SKIN: 1500., EYE: 5200., SUIT: 430., LEATHER: 640.}       # texels a metre at a 2048 sheet; the face gets more (face())

def islands(p, m, uv):
    """faces of one material, split where the texture coordinates are: list of face index arrays"""
    f = np.where(p["m"] == m)[0]
    if not len(f): return []
    c = g.components(p["F"][f], np.arange(len(p["V"]))); return [f[c == k] for k in np.unique(c)]
def areas(V, F): return np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=-1).sum() / 2
def areas2(U, F): a, b = U[F[:, 1]] - U[F[:, 0]], U[F[:, 2]] - U[F[:, 0]]; return np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 2
def maxrects(items, W, H):
    """best short side fit; items: key -> (w, h). None when they do not fit"""
    free = [(0, 0, W, H)]; at = {}
    for k in sorted(items, key=lambda k: -max(items[k]) * 1e4 - min(items[k])):
        w, h = items[k]; best = None
        for (x, y, a, b) in free:
            if w <= a and h <= b: q = (min(a - w, b - h), max(a - w, b - h)); best = min(best, (q, x, y)) if best else (q, x, y)
        if best is None: return None
        _, x, y = best; at[k] = (x, y); new = []
        for r in free:
            a, b, c, d = r
            if x >= a + c or x + w <= a or y >= b + d or y + h <= b: new.append(r); continue
            if x > a: new.append((a, b, x - a, d))
            if x + w < a + c: new.append((x + w, b, a + c - x - w, d))
            if y > b: new.append((a, b, c, y - b))
            if y + h < b + d: new.append((a, y + h, c, b + d - y - h))
        new = list(set(new)); free = [r for r in new if not any(r != q and r[0] >= q[0] and r[1] >= q[1] and r[0] + r[2] <= q[0] + q[2] and r[1] + r[3] <= q[1] + q[3] for q in new)]
    return at
def cloth(mat, A, m, px):
    """folds of the undersuit and the glove leather, from where each texel lies on her; px: metres a texel. Colour, metal, smoothness, normal"""
    h, w = m.shape; col, me, smo = CLOTH[mat]; x, y, z = np.moveaxis(A, -1, 0); arm = np.abs(x) > .20; rng = np.random.default_rng(4)
    s = np.where(arm, np.abs(x) + .10 * z, y + .06 * z); fold = np.abs(((s / .021) % 1) - .5) * 2 if mat == SUIT else np.abs(((s / .034) % 1) - .5) * 2
    H = (.0016 if mat == SUIT else .0006) * np.sqrt(np.clip(1 - fold ** 2, 0, 1)); n = gaussian_filter(rng.standard_normal((h, w)), 1.1); n /= n.std(); C = np.array(col)[None, None] * (.72 + .42 * np.sqrt(np.clip(1 - fold ** 4, 0, 1)) + .05 * n)[..., None]; N = np.zeros((h, w, 3)); H = ch.spread(H[..., None], m, 6)[..., 0]
    N[..., 0] = -np.gradient(H, axis=1) / px; N[..., 1] = np.gradient(H, axis=0) / px; N[..., 2] = 1; N /= np.linalg.norm(N, axis=-1, keepdims=True); return C, me, smo, N

def export(hero, s, sheets, OUT, size, z=1.):
    """sheets: name -> (albedo, normal or None, mat or None, side on the sheet) for parts that bring a finished one"""
    k = size / 2048.; k_ = k * z; items, use = {}, []; head = s.jn.index("Head")
    for i, p in enumerate(s.P):
        for m in np.unique(p["m"]):
            f = np.where(p["m"] == m)[0]
            if m == GLASS: use.append((i, f, "glass", None)); continue
            t = "armour" if p.get("tex") == "armour" else "hair" if m == HAIR else "prop" if "prop" in p else None
            if t: use.append((i, f, t, None)); continue
            if m == BROW: use.append((i, f, "lash", None)); continue
            for q, isl in enumerate(islands(p, m, p["uv"])):
                F = p["F"][isl]; uv = p["uv"]; lo, hi = uv[F].min((0, 1)), uv[F].max((0, 1)); a3, a2 = areas(p["V"], F), max(areas2(uv, F), 1e-12); d = DENS[m] * k_; c = p["V"][F].mean((0, 1))
                fy, fd = getattr(s, "face_dens", (1.53, 2.0))
                if m == SKIN and c[1] > fy and c[2] > .02: d *= fd                                                            # her face
                sc = d * math.sqrt(a3 / a2); wh = np.maximum(np.ceil((hi - lo) * sc).astype(int), 2) + 2 * GAP; key = (i, int(m), q); items[key] = tuple(int(x) for x in wh); use.append((i, isl, "island", (key, lo, sc, int(m))))
    for n, sh in sheets.items(): items[n] = (int(sh[3][0] * k) + 2 * GAP, int(sh[3][1] * k) + 2 * GAP)
    items["lash"] = (16, 16); at = maxrects(items, size, size); area = sum(a * b for a, b in items.values()) / size ** 2
    if not at: assert z > .3, "the finished sheets alone are too large"; return export(hero, s, sheets, OUT, size, z * .95)      # her own pieces a little smaller until all fits
    AL = np.zeros((size, size, 3)); AL[:] = (60, 48, 40); NO = np.zeros((size, size, 3)); NO[..., 2] = 1; MA = np.zeros((size, size, 2)); MA[..., 1] = .35
    def put(key, a, n, me, sg):
        x, y = at[key]; w, h = items[key]; AL[y:y + h, x:x + w] = a; MA[y:y + h, x:x + w, 0] = me; MA[y:y + h, x:x + w, 1] = sg
        if n is not None: NO[y:y + h, x:x + w] = n
    x, y = at["lash"]; AL[y:y + 16, x:x + 16] = (30, 17, 12)
    for n, (a, nn, mm, wh) in [(n, q[:4]) for n, q in sheets.items()]:
        w, h = items[n][0] - 2 * GAP, items[n][1] - 2 * GAP; rs = lambda im: np.asarray(Image.fromarray(np.clip(im, 0, 255).astype("u1")).resize((w, h), Image.LANCZOS), float); pad = lambda q: np.pad(q, ((GAP, GAP), (GAP, GAP), (0, 0)), mode="edge"); q = pad(rs(a)); nr = None
        if nn is not None: nr = pad(rs(nn)) / 127.5 - 1; nr /= np.linalg.norm(nr, axis=-1, keepdims=True)
        mt = pad(rs(np.dstack([mm, mm[..., :1]]))) / 255 if mm is not None else None; put(n, q, nr, mt[..., 0] if mt is not None else 0, mt[..., 1] if mt is not None else .30)
    if any(len(q) > 4 for q in sheets.values()):                 # what shines (a lantern's panes): its own map beside the others
        GW = np.zeros((size, size, 3)); n, gl = next((n, q[4]) for n, q in sheets.items() if len(q) > 4); x, y = at[n]; w, h = [q - 2 * GAP for q in items[n]]; GW[y + GAP:y + GAP + h, x + GAP:x + GAP + w] = np.asarray(Image.fromarray(gl.astype("u1")).resize((w, h), Image.LANCZOS), float); Image.fromarray(np.clip(GW, 0, 255).round().astype("u1")).save(os.path.join(OUT, f"SB_Hero_{hero}_HD_glow.png"))
    skin, eyes = [np.asarray(Image.open(os.path.join(OUT, f)).convert("RGB"), float) for f in ("skin.png", "eyes.png")]; V, N, U, J, W, F = [], [], [], [], [], []; GL = None; o = 0; DK = []; CM = []
    from scipy.ndimage import map_coordinates
    for i, isl, kind, info in use:
        p = s.P[i]; ff = p["F"][isl]; vid, inv = np.unique(ff, return_inverse=True); ff = inv.reshape(-1, 3); v = p["V"][vid]; nn = (p["prop"]["N"] if "prop" in p else p["Nx"])[vid]; uv = (p["prop"]["uv"] if "prop" in p else p["uv"])[vid] if ("prop" in p or "uv" in p) else np.zeros((len(vid), 2))
        if kind == "glass": GL = (v, nn, uv, p["J"][vid], p["W"][vid], ff); continue
        if kind in sheets: x, y = at[kind]; w, h = items[kind]; uv = (np.array([x + GAP, y + GAP]) + np.clip(uv, 0, 1) * [w - 2 * GAP, h - 2 * GAP]) / size
        elif kind == "lash": x, y = at["lash"]; uv = np.tile([(x + 8) / size, (y + 8) / size], (len(v), 1))
        else:
            key, lo, sc, m = info; x, y = at[key]; w, h = items[key]; loc = (uv - lo) * sc + GAP
            if m in CLOTH:
                A, msk = ch.raster(loc / max(w, h), ff, v, max(w, h)); A, msk = A[:h, :w], msk[:h, :w]; A = ch.spread(A, msk, GAP + 2); c, me, sg, nm = cloth(m, A, msk, math.sqrt(areas(v, ff) / max(areas2(loc, ff), 1e-9))); put(key, c, nm, me, sg)
            else:
                src = skin if m == SKIN else eyes; S = src.shape[0]; yy, xx = np.mgrid[0:h, 0:w]; cu = (xx + .5 - GAP) / sc + lo[0]; cv = (yy + .5 - GAP) / sc + lo[1]; b = max(S / sc * .5 - .5, 0); q = np.stack([map_coordinates(gaussian_filter(src[..., c], b) if b > .2 else src[..., c], [cv * S - .5, cu * S - .5], order=1, mode="nearest") for c in range(3)], -1); blank = q.max(-1) < 14; q[blank] = np.median(q[~blank], 0) if (~blank).any() else 0; nm = None
                if m == SKIN and getattr(s, "skin_h", None) is not None:     # muscles: the hero's own height over the skin, as slopes on this island
                    H = map_coordinates(s.skin_h, [cv * len(s.skin_h) - .5, cu * len(s.skin_h) - .5], order=1, mode="nearest"); px = math.sqrt(areas(v, ff) / max(areas2(loc, ff), 1e-9)); H = gaussian_filter(H, .8); nm = np.dstack([-np.gradient(H, axis=1) / px, np.gradient(H, axis=0) / px, np.ones_like(H)]); nm /= np.linalg.norm(nm, axis=-1, keepdims=True)
                put(key, q, nm, 0, .36 if m == SKIN else .82)
            uv = (loc + [x, y]) / size
        V.append(v); N.append(nn); U.append(uv); J.append(p["J"][vid]); W.append(p["W"][vid]); F.append(ff + o); o += len(v); CM.append(np.full(len(v), p.get("calm", False))); DK.append(np.full(len(v), p.get("dark", False) or (kind == "island" and info[3] in CLOTH)))
    V, N, U, J, W, F = [np.concatenate(q) for q in (V, N, U, J, W, F)]
    zero = np.where(~(np.linalg.norm(N, axis=1) > .5))[0]           # a pole of a plate (the top of a helm) has no normal: a zero one turns to NaN on the GPU, and bloom spreads it over the whole hero
    if len(zero):
        fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn *= np.sign((fn * N[F].sum(1)).sum(1))[:, None]
        for i in zero: q = fn[(np.linalg.norm(V[F] - V[i], axis=2) < 1e-5).any(1)].sum(0); N[i] = q / np.linalg.norm(q)
    N /= np.linalg.norm(N, axis=1, keepdims=True); assert np.isfinite(N).all() and np.isfinite(V).all(), "a normal or a point is not a number"
    e = areas  # one body, one primitive
    keep = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=-1) > 1e-10; F = F[keep]
    save = lambda a, n: Image.fromarray(np.clip(a, 0, 255).round().astype("u1")).save(os.path.join(OUT, f"SB_Hero_{hero}_HD_{n}.png"), compress_level=3); save(AL, "albedo"); save((NO * .5 + .5) * 255, "normal"); save(np.dstack([MA * 255, np.zeros((size, size))]), "mat")
    write(os.path.join(OUT, f"SB_Hero_{hero}_HD.glb"), hero, s.b, (V, N, U, J, W, F), GL, np.concatenate(DK), np.concatenate(CM)); print(f"[export] {len(F)} triangles + glass {len(GL[5]) if GL else 0}, {len(V)} vertices, {len(at)} pieces on a {size} sheet, {area:.0%} used, body at {z:.0%} of the wished density"); return V, F

def write(path, hero, b, body, glass, dark, calm):
    joints = list(b.joints); nodes = []; idx = {k: n for n, k in enumerate(joints)}
    for k in joints:
        t, q, sc = b.rest[k]; n = dict(name=b.names[k], translation=[float(x) for x in t], rotation=[float(x) for x in q]); c = [idx[x] for x in b.j["nodes"][k].get("children", []) if x in idx]; nodes.append({**n, **({"children": c} if c else {})})
    root = next(n for n, k in enumerate(joints) if b.names[k] == "root"); nodes.append(dict(name="rest_fit", translation=[0., 0., 0.])); fit = len(nodes) - 1; nodes[root].setdefault("children", []).append(fit); IBM = np.concatenate([b.IBM, np.linalg.inv(b.B[root])[None]]); bin_ = bytearray(); views, accs = [], []
    def acc(A, typ, ct, target=None):
        while len(bin_) % 4: bin_.append(0)
        A = np.ascontiguousarray(A.astype({5126: "<f4", 5125: "<u4", 5121: "u1"}[ct])); views.append({"buffer": 0, "byteOffset": len(bin_), "byteLength": A.nbytes, **({"target": target} if target else {})}); bin_.extend(A.tobytes()); a = dict(bufferView=len(views) - 1, componentType=ct, count=len(A), type=typ)
        if typ == "VEC3" and ct == 5126: a["min"], a["max"] = A.min(0).tolist(), A.max(0).tolist()
        accs.append(a); return len(accs) - 1
    def prim(q, mat):
        V, N, U, J, W, F = q; W = W / W.sum(1, keepdims=True); return dict(attributes=dict(POSITION=acc(V, "VEC3", 5126, 34962), NORMAL=acc(N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9), "VEC3", 5126, 34962), TEXCOORD_0=acc(U, "VEC2", 5126, 34962), JOINTS_0=acc(np.where(W > 0, J, 0), "VEC4", 5121, 34962), WEIGHTS_0=acc(W, "VEC4", 5126, 34962)), indices=acc(F.reshape(-1, 1), "SCALAR", 5125, 34963), mode=4, material=mat)
    meshes = [dict(name=f"SB_Hero_{hero}", primitives=[prim(body, 0)])]; col = np.full((len(dark), 4), 255); col[dark, 1] = 0; col[calm, 2] = 0; meshes[0]["primitives"][0]["attributes"]["COLOR_0"] = len(accs); acc(col, "VEC4", 5121, 34962); accs[-1]["normalized"] = True   # green 0: dark paint that keeps its darkness in battle light
    mats = [dict(name=f"SB_Hero_{hero}", pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=.6))]; nodes.append(dict(name=f"SB_Hero_{hero}", mesh=0, skin=0)); kids = [root, len(nodes) - 1]
    if glass is not None: mats.append(dict(name="SB_Glass", alphaMode="BLEND", pbrMetallicRoughness=dict(baseColorFactor=[.8, .92, .95, .2], metallicFactor=0, roughnessFactor=.05))); meshes.append(dict(name=f"SB_Hero_{hero}_glass", primitives=[prim(glass, 1)])); nodes.append(dict(name=f"SB_Hero_{hero}_glass", mesh=1, skin=0)); kids.append(len(nodes) - 1)
    nodes.append(dict(name="Armature", children=kids)); sk = dict(joints=list(range(len(joints))) + [fit], skeleton=root, inverseBindMatrices=acc(IBM.transpose(0, 2, 1).reshape(-1, 16), "MAT4", 5126))
    j = dict(asset=dict(version="2.0", generator="hand/export_hero.py"), scene=0, scenes=[dict(name="Scene", nodes=[len(nodes) - 1])], nodes=nodes, meshes=meshes, materials=mats, skins=[sk], accessors=accs, bufferViews=views, buffers=[dict(byteLength=len(bin_))]); g.save(path, j, bin_)

if __name__ == "__main__":
    hero, OUT, parts = sys.argv[1:4]; opt = lambda n, d: sys.argv[sys.argv.index(n) + 1] if n in sys.argv else d; size = int(opt("--size", 2048)); mod = __import__(hero + "_armour"); os.makedirs(OUT, exist_ok=True); C = g.Clips(os.path.join(bt.BF, "../models/ubc_anims.glb")); s, _ = mod.build(parts, 2048, C, OUT); sv = lambda a, n: Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(OUT, n)); rd = lambda f: np.asarray(Image.open(os.path.join(OUT, f)).convert("RGB"), float)
    if hasattr(mod, "paint_skin"):                               # a hero whose props and hair are plates too: one finished sheet, and skin and eyes
        sv(mod.paint_skin(s), "skin.png"); sv(mod.paint_eyes(s), "eyes.png")
        for p in s.P: p["Nx"] = p["N"]; nm = p["name"]; p["dark"] = nm.startswith(mod.DARK); p["calm"] = nm.startswith(mod.CALM)
        export(hero, s, dict(armour=(rd("armour_albedo.png"), rd("armour_normal.png"), rd("armour_mat.png")[..., :2], mod.SHEET, rd("armour_albedo.png") * (rd("armour_glow.png") > 90) * getattr(mod, "GLOW", 1.))), OUT, size); sys.exit()
    bb = ch.make_head(bt.Body("Female"), log=lambda *a: None); sv = lambda a, n: Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(OUT, n)); sv(ch.paint_skin(bb), "skin.png"); sv(ch.paint_eyes(bb), "eyes.png"); hair = ch.hair_map()
    for p in s.P: p["Nx"] = p["N"] if "N" in p else ch.normals(p["V"], p["F"])                                       # normals of the whole shape, before anything is cut away
    bd = next(p for p in s.P if p["name"] == "body"); full = (bd["F"], bd["m"])
    if opt("--cut", None): ak.apply_cut(s.P, opt("--cut", None))
    if opt("--cut", None): ak.close_small(s.P, full, always=getattr(mod, "always", None))
    if getattr(mod, "PLATES", None): ak.under_plates(s.P, bl.rays, mod.PLATES, always=getattr(mod, "always", None))
    rd = lambda f: np.asarray(Image.open(f).convert("RGB"), float); pm = rd(os.path.join(parts, hero + "_metal.png")); mm = np.zeros(pm.shape); T = len(pm)
    for n, (me, sg) in dict(blade=(.85, .72), gold=(.9, .60), grip=(0, .3), bronze=(.8, .55), rim=(.9, .60), dark=(0, .25)).items(): x0, y0, x1, y1 = [int(round(q * T)) for q in mod.PROP_RECT[n]]; mm[T - y1:T - y0, x0:x1, :2] = np.array([me, sg]) * 255    # the props' sheet is written bottom row first
    hair = hair * np.array(getattr(mod, "TINT", {}).get("hair", (1, 1, 1)))
    for p in s.P: p["dark"] = p["name"] in getattr(mod, "DARK", ()); p["calm"] = p["name"] in getattr(mod, "CALM", ())
    export(hero, s, dict(armour=(rd(os.path.join(OUT, "armour_albedo.png")), rd(os.path.join(OUT, "armour_normal.png")), rd(os.path.join(OUT, "armour_mat.png"))[..., :2], (1400, 1400)), hair=(hair, None, None, (512, 640)), prop=(pm, None, mm[..., :2], (512, 512))), OUT, size)
