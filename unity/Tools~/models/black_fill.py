# Black-only triangles (L328): a triangle whose whole UV footprint samples pure-black albedo draws as a black shard in the
# game whenever a pose turns it to the camera (Obrecht's rear shoulder, open upper arm, hollow elbow). They are usually
# faces the image-to-3D bake never saw (inside a stone's seam), mapped onto unpainted texels.
#
#   --dark N (either mode): samples under N count as black (default 10); above 10 only faces on a painted surface are filled
#   --regions "shoulder,upper arm" with --dark N (fix only): every face of those regions whose MEAN sample is under N, no
#   neighbour test (Obrecht's unpainted bands and folds join large dark areas); the portrait decides whether that dark is designed
#   python black_fill.py --check [hero ...]   table: hero, black-only triangles, share of surface, where (dominant bone)
#   (after --fix run `python compress-textures.py heroes_hd`: the APK-size test wants every albedo through it)
#   python black_fill.py --fix hero ...       fills each black-only triangle's UV footprint (plus 2 px for filtering) in the
#                                             albedo, AO and mask maps with the mean of its non-black neighbours
#                                             (triangles sharing a vertex position), spreading inward over a few passes
#
# "Black-only" = every one of 7 samples (corners, edge midpoints, centroid) has its brightest channel under 10 of 255, and
# "stray" = most of the triangle's neighbours are painted (brighter than 40), so designed black (boots, hair) is left out.
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from normal_fix import read, view, body, region, DIR  # noqa: E402

BLACK = 10
REGIONS = []


def load(h):
    b, j, off = read(os.path.join(DIR, f"SB_Hero_{h}_HD.glb"))
    prim, names = body(j); at = prim["attributes"]
    P, _ = view(b, j, off, at["POSITION"]); UV, _ = view(b, j, off, at["TEXCOORD_0"])
    F = view(b, j, off, prim["indices"])[0].astype(int).reshape(-1, 3)
    J, _ = view(b, j, off, at["JOINTS_0"]); W, _ = view(b, j, off, at["WEIGHTS_0"])
    return P, UV, F, J, W, names


def samples(uvt):
    return [uvt[:, 0], uvt[:, 1], uvt[:, 2], (uvt[:, 0] + uvt[:, 1]) / 2, (uvt[:, 1] + uvt[:, 2]) / 2, (uvt[:, 0] + uvt[:, 2]) / 2, uvt.mean(1)]


def sample(img, p):
    H, W = img.shape[:2]
    u = np.clip(((p[:, 0] % 1) * W).astype(int), 0, W - 1); v = np.clip(((p[:, 1] % 1) * H).astype(int), 0, H - 1)
    return img[v, u]


def black_tris(alb, UV, F):
    uvt = UV[F]
    mx = np.array([sample(alb, p).max(1) for p in samples(uvt)])
    return mx.max(0) < BLACK


def stray(alb, UV, F, P):
    """Black-only triangles that sit on a painted surface: most of their neighbours sample bright (mean brightest channel
    over 40). Black boots, hair or gloves are black among black neighbours and are left alone."""
    uvt = UV[F]
    br = np.array([sample(alb, p).max(1) for p in samples(uvt)]).mean(0)
    nb = neighbours(P, F)
    out = np.zeros(len(F), bool)
    for t, ns in enumerate(nb):
        if ns:
            out[t] = (br[ns] > 40).mean() > 0.5
    return out


def albedo_path(h):
    for ext in ("jpg", "png"):
        p = os.path.join(DIR, f"SB_Hero_{h}_HD_albedo.{ext}")
        if os.path.exists(p):
            return p
    return None


def check(heroes):
    rows = []
    for h in heroes:
        ap = albedo_path(h)
        if not ap:
            rows.append((h, -1, 0, "no albedo", 0)); continue
        P, UV, F, J, W, names = load(h)
        alb = np.asarray(Image.open(ap).convert("RGB")).astype(int)
        allb = black_tris(alb, UV, F); dark = allb & stray(alb, UV, F, P)
        area = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1)
        where = ""
        if dark.any():
            vids = F[dark][:, 0]; dom = J[vids, W[vids].argmax(1)].astype(int); cnt = {}
            for k in dom:
                r = region(names[k] if k < len(names) else "?"); cnt[r] = cnt.get(r, 0) + 1
            where = ", ".join(f"{k} {v}" for k, v in sorted(cnt.items(), key=lambda kv: -kv[1])[:5])
        rows.append((h, int(dark.sum()), float(area[dark].sum() / max(area.sum(), 1e-12) * 100), where, int(allb.sum())))
    return rows


def neighbours(P, F):
    key = {}
    q = np.round(P / 1e-4).astype(np.int64)
    vid = np.array([key.setdefault(tuple(x), len(key)) for x in q])
    byv = [[] for _ in range(len(key))]
    for t, tri in enumerate(F):
        for v in tri:
            byv[vid[v]].append(t)
    return [sorted({n for v in tri for n in byv[vid[v]]} - {t}) for t, tri in enumerate(F)]


def fix(h):
    P, UV, F, *_ = load(h)
    maps = {}
    for kind in ("albedo", "ao", "mat"):
        for ext in ("jpg", "png"):
            p = os.path.join(DIR, f"SB_Hero_{h}_HD_{kind}.{ext}")
            if os.path.exists(p):
                maps[kind] = p; break
    alb = np.asarray(Image.open(maps["albedo"]).convert("RGB")).astype(int)
    dark = black_tris(alb, UV, F)   # every black-only triangle: Obrecht's shards cluster, so their neighbours are black too
    if REGIONS:      # --regions: every face there whose mean sample is under --dark (Obrecht's unpainted arm bands and shoulder folds)
        _, _, _, J, W, names = load(h)
        reg = np.array([region(names[int(J[v, W[v].argmax()])]) for v in F[:, 0]])
        mean = np.array([sample(alb, p).max(1) for p in samples(UV[F])]).mean(0)
        dark = (mean < BLACK) & np.isin(reg, REGIONS)
    elif BLACK > 10:   # --dark: near-black unpainted faces only where they sit on a painted surface (designed dark stays)
        dark &= stray(alb, UV, F, P)
    todo = set(np.where(dark)[0]); n0 = len(todo)
    nb = neighbours(P, F)
    uvt = UV[F]
    imgs = {k: Image.open(p) for k, p in maps.items()}
    arrs = {k: np.asarray(im.convert("RGB" if im.mode != "L" else "L")).astype(float) for k, im in imgs.items()}
    # each triangle's mean colour per map (7 samples), recomputed for filled triangles as they are painted
    mean = {k: np.array([sample(a, p) for p in samples(uvt)]).mean(0) for k, a in arrs.items()}
    known = ~dark
    for _ in range(12):
        if not todo:
            break
        done = []
        for t in todo:
            ok = [n for n in nb[t] if known[n]]
            if ok:
                for k in arrs:
                    mean[k][t] = mean[k][ok].mean(0)
                done.append(t)
        for t in done:
            known[t] = True; todo.discard(t)
    filled = [t for t in np.where(dark)[0] if known[t]]
    for k, a in arrs.items():
        H, W = a.shape[:2]
        paint = np.zeros_like(a)
        cover = np.zeros((H, W), bool)
        for t in filled:
            poly = [((u % 1) * W, (v % 1) * H) for u, v in uvt[t]]
            x0 = max(0, int(min(p[0] for p in poly)) - 3); y0 = max(0, int(min(p[1] for p in poly)) - 3)
            x1 = min(W, int(max(p[0] for p in poly)) + 4); y1 = min(H, int(max(p[1] for p in poly)) + 4)
            if x1 <= x0 or y1 <= y0:
                continue
            m1 = Image.new("L", (x1 - x0, y1 - y0), 0)
            ImageDraw.Draw(m1).polygon([(x - x0, y - y0) for x, y in poly], fill=255)
            m1 = np.asarray(m1.filter(ImageFilter.MaxFilter(5))) > 0   # 2 px for bilinear filtering and mips
            sel = m1 & ~cover[y0:y1, x0:x1]
            paint[y0:y1, x0:x1][sel] = mean[k][t]; cover[y0:y1, x0:x1] |= sel
        # only black texels change: neighbouring painted texels keep their colour
        lum = a if a.ndim == 2 else a.max(2)
        sel = cover & (lum < BLACK * 2)
        if not sel.any():
            print(f"[black_fill] {h} {k}: 0 texels filled (file left as it is)"); continue
        out = a.copy(); out[sel] = paint[sel]
        im = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))
        p = maps[k]
        im.save(p, quality=95) if p.endswith(".jpg") else im.save(p)
        print(f"[black_fill] {h} {k}: {int(sel.sum())} texels filled")
    alb2 = np.asarray(Image.open(maps["albedo"]).convert("RGB")).astype(int)
    print(f"[black_fill] {h}: black-only triangles {n0} -> {int(black_tris(alb2, UV, F).sum())} ({n0 - len(filled)} had no painted neighbour)")


if __name__ == "__main__":
    a = sys.argv[1:]
    if "--dark" in a:   # --dark N: count samples under N (default 10) as black, e.g. 50 for unpainted grey-black seams (Obrecht's shoulder)
        i = a.index("--dark"); BLACK = int(a[i + 1]); del a[i:i + 2]
    if "--regions" in a:   # --regions "shoulder,upper arm": with --dark, fill every face in those regions whose mean sample is darker
        i = a.index("--regions"); REGIONS = a[i + 1].split(","); del a[i:i + 2]
    if not a or a[0] not in ("--check", "--fix"):
        print("usage: black_fill.py --check [hero ...] | --fix hero ..."); sys.exit(2)
    heroes = a[1:] or sorted(f[8:-7] for f in os.listdir(DIR) if f.startswith("SB_Hero_") and f.endswith("_HD.glb"))
    if a[0] == "--fix":
        for h in heroes:
            fix(h)
    else:
        rows = sorted(check(heroes), key=lambda r: -r[1])
        for h, n, pct, w, nall in rows:
            print(f"{h:12s} {n:5d} stray {nall:5d} all-black {pct:6.2f}% surface  {w}")
        print(f"SUMMARY {sum(1 for r in rows if r[1] > 50)}/{len(rows)} heroes with more than 50 stray black triangles (eyes, pupils and nails count too: confirm at the tour camera)")
