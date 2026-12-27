"""Repaint parts of a hero's baked albedo atlas from rules (model-finish list 2026-12-04: Ulfgar's slate plate and
storm-blue cape, Morwenna's painted nape).

    bpyenv/Scripts/python albedo_recolor.py albedo_recolor.json HERO GLB ALBEDO_IN ALBEDO_OUT [--mask MASK.png]

The mesh, UVs and skin are untouched: only texels change, so tear lines, face locks and colliders stay valid.
Each rule picks triangles (by dominant bone name prefix and an optional model-space box on the triangle centre,
glTF axes: +y up, -z the back), rasterises them in UV space, then picks texels inside them by colour (luminance and
saturation range) and recolours them:
  "tint": out = target * clamp(L / ref, lo, hi), ref = the median luminance of the picked texels, so the painted
          shading and detail of the bake carry over in the new colour;
  "fill": out = target (flat), feathered by "feather" px at the edge of the picked area.
"blend" (0-1) mixes the result with the original. Rules apply in order; a texel is changed by the first rule that
picks it. Texels in UV padding next to a picked triangle are dilated by "pad" px so mip seams take the new colour.
After it: python hd_materials.py ../models/heroes_hd HERO (steel is picked by colour) and, in Tools~/models,
python compress-textures.py heroes_hd (the apk size test wants its "sb-tex-v1" mark on every albedo).
"""
import sys, os, json, argparse, colorsys
import numpy as np
from PIL import Image, ImageFilter

sys.path.insert(0, __file__.rsplit("\\", 1)[0].rsplit("/", 1)[0])
import glb_io as G  # noqa: E402


def hexrgb(h):
    h = h.lstrip("#"); return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float) / 255


def raster_tris(uv, F, sel, W, H, V=None):
    """Boolean (H, W) coverage of the selected triangles in UV space (texel centres, conservative by half a texel).
    With V: also the model-space position of each covered texel (barycentric), (H, W, 3), for per-texel 3D rules."""
    m = np.zeros((H, W), bool); P = np.full((H, W, 3), np.nan) if V is not None else None
    T = uv[F[sel]] * [W, H]  # (n,3,2) in pixels, v down (glTF UV origin is top-left)
    TV = V[F[sel]] if V is not None else None
    for ti, t in enumerate(T):
        x0, y0 = np.floor(t.min(0) - 0.5).astype(int); x1, y1 = np.ceil(t.max(0) + 0.5).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
        if x1 < x0 or y1 < y0: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        a, b, c = t
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12:
            m[y0:y1 + 1, x0:x1 + 1] |= False; continue
        l1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
        l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
        l3 = 1 - l1 - l2
        e = 0.7 / max(abs(d) ** 0.5, 1)  # half-texel slack in barycentric units
        ins = (l1 >= -e) & (l2 >= -e) & (l3 >= -e)
        m[y0:y1 + 1, x0:x1 + 1] |= ins
        if P is not None and ins.any():
            pv = l1[..., None] * TV[ti, 0] + l2[..., None] * TV[ti, 1] + l3[..., None] * TV[ti, 2]
            blk = P[y0:y1 + 1, x0:x1 + 1]; blk[ins] = pv[ins]
    return (m, P) if V is not None else m


def _hull(P):
    """Convex hull (counter-clockwise) of 2D points, monotone chain."""
    P = sorted(map(tuple, P)); 
    def cr(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, up = [], []
    for p in P:
        while len(lo) >= 2 and cr(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(P):
        while len(up) >= 2 and cr(up[-2], up[-1], p) <= 0: up.pop()
        up.append(p)
    return np.array(lo[:-1] + up[:-1])


def dilate(m, px):
    if px <= 0: return m
    im = Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(2 * px + 1))
    return np.asarray(im) > 127


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("rules"); ap.add_argument("hero"); ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--mask", help="write the changed-texel mask here (review)")
    a = ap.parse_args()
    rules = json.load(open(a.rules))[a.hero]["rules"]
    h = G.Hero(a.glb)
    img = Image.open(a.src).convert("RGB"); A = np.asarray(img).astype(float) / 255; H, W = A.shape[:2]
    L = A @ [0.299, 0.587, 0.114]
    mx, mn = A.max(2), A.min(2); S = np.where(mx > 1e-6, (mx - mn) / np.maximum(mx, 1e-6), 0)
    dom = h.J[np.arange(len(h.V)), h.W.argmax(1)]
    fbone = np.array([h.jnames[dom[f[0]]] for f in h.F])
    C = h.V[h.F].mean(1)
    out = A.copy(); done = np.zeros((H, W), bool)
    for r in rules:
        sel = np.ones(len(h.F), bool)
        if r.get("hairline"):  # the scalp above the hero's hairline in models/hair_cap.json (the hair cap's own texels)
            hc = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "hair_cap.json")))[r["hairline"]]
            Lz = np.array([p[0] for p in hc["line"]]); Ly = np.array([p[1] for p in hc["line"]])
            sel &= (C[:, 2] <= hc.get("sideZ", hc["maxZ"]) + 0.03) & (C[:, 1] >= Ly.min() - 0.05)   # near the scalp band; texels decide below
            # the scalp only: the largest welded island of Head triangles (the skin). The crown, the hair shell, brows and eyes
            # are their own islands and keep their colours (the hair cap shares the scalp's texels)
            wid_ = G.weld(h.V); comp_ = G.components(h.F, wid_); hf = fbone == "Head"
            cnt_ = np.bincount(comp_[hf], minlength=comp_.max() + 1)
            if hc.get("faceZ") is not None:   # the largest Head island reaching the face front (see hair_cap.mjs faceZ)
                ok_ = np.zeros(len(cnt_), bool); ok_[np.unique(comp_[np.isin(h.F, np.nonzero(h.V[:, 2] > hc["faceZ"])[0]).any(1)])] = True
                cnt_ = np.where(ok_, cnt_, 0)
            sel &= comp_ == cnt_.argmax()
        if r.get("chainIsland"):  # the whole welded island carrying spring-chain (sb_*) weights: a cape whose top is on the spine
            wid = G.weld(h.V); comp = G.components(h.F, wid); sbf = np.array([b.startswith("sb_") for b in fbone])
            sel &= comp == np.bincount(comp[sbf]).argmax()
        if r.get("bones"): sel &= np.array([any(b.startswith(p) for p in r["bones"]) for b in fbone])
        if r.get("notBones"): sel &= ~np.array([any(b.startswith(p) for p in r["notBones"]) for b in fbone])
        if r.get("notProps"):  # weapons and shields (prop_rigid.props, as hd_materials picks them): keep their own metal
            from prop_rigid import props
            pv = np.zeros(len(h.V), bool)
            for _, s in props(h, h.V, h.F): pv |= s
            sel &= ~pv[h.F].any(1)
        if r.get("box"):
            x0, x1, y0, y1, z0, z1 = r["box"]
            sel &= (C[:, 0] >= x0) & (C[:, 0] <= x1) & (C[:, 1] >= y0) & (C[:, 1] <= y1) & (C[:, 2] >= z0) & (C[:, 2] <= z1)
        if r.get("hairline"):
            # per texel: its own 3D point above the line, under the shell top, in front limit, outside the ear ellipsoid
            cov0, TP = raster_tris(h.UV, h.F, sel, W, H, h.V)
            ok = cov0.copy(); q = TP[cov0]
            ex, ey, ez, rx, ry, rz = hc["ear"]
            inEar = ((np.abs(q[:, 0]) - ex) / rx) ** 2 + ((q[:, 1] - ey) / ry) ** 2 + ((q[:, 2] - ez) / rz) ** 2 < 1
            if hc.get("earX"):
                # the ear itself: vertices in the coarse ellipsoid that stand out past the skull (|x| > earX); a texel is ear
                # within earMargin of one, so the hair hugs the ear's rim on both sides
                Vv = h.V; keep = np.ones(len(Vv), bool)
                mi_ = next(i for i, n in enumerate(h.j["nodes"]) if "mesh" in n and "skin" in n)
                ncap = h.j["meshes"][h.j["nodes"][mi_]["mesh"]]["primitives"][0].get("extras", {}).get("hairCap", 0)
                if ncap: keep[np.unique(h.F[-ncap:])] = False   # the hair cap's own vertices stand out past the skull too
                ev = Vv[keep & (((np.abs(Vv[:, 0]) - ex) / rx) ** 2 + ((Vv[:, 1] - ey) / ry) ** 2 + ((Vv[:, 2] - ez) / rz) ** 2 < 1) & (np.abs(Vv[:, 0]) > hc["earX"])]
                # the ear's outline seen from the side: the convex hull of those vertices in (z, y), one per side, grown by
                # earMargin; a texel on that side of the head (|x| > earX - 0.02) inside it is ear
                inEar = np.zeros(len(q), bool)
                for sgn in (1, -1):
                    e2 = ev[np.sign(ev[:, 0]) == sgn][:, [2, 1]]
                    if len(e2) < 3: continue
                    hull = _hull(e2); m = hc.get("earMargin", 0.003)
                    side = (np.sign(q[:, 0]) == sgn) & (np.abs(q[:, 0]) > hc["earX"] - 0.02)
                    pts = q[:, [2, 1]]; worst = np.full(len(q), -9.0)
                    for k in range(len(hull)):
                        p0, p1 = hull[k], hull[(k + 1) % len(hull)]; ed = p1 - p0; nrm = np.array([ed[1], -ed[0]]) / max(np.hypot(*ed), 1e-9)
                        worst = np.maximum(worst, (pts - p0) @ nrm)
                    inEar |= side & (worst < m)
            dl = q[:, 1] - np.interp(q[:, 2], Lz, Ly)   # metres above the line
            zlim = np.where(np.abs(q[:, 0]) > hc.get("sideX", 9), hc.get("sideZ", hc["maxZ"]), hc["maxZ"])   # temples at the sides, never the forehead
            ok[cov0] = (dl >= -0.004) & (q[:, 1] <= hc["top"]) & (q[:, 2] <= zlim + 0.006) & ~inEar
            # feather across the line (texels here are ~3 mm: a hard cut shows as steps): 0 at 4 mm below, 1 at 3 mm above
            t = np.clip((dl + 0.004) / 0.007, 0, 1) * np.clip((zlim + 0.006 - q[:, 2]) / 0.012, 0, 1)   # feather the line and the temple cut
            soft = np.ones((H, W)); soft[cov0] = t * t * (3 - 2 * t)
            # paint the empty padding round each painted chart too (mip/bilinear sampling pulls it in at chart edges), never
            # another chart's texels
            allcov = raster_tris(h.UV, h.F, np.ones(len(h.F), bool), W, H)
            earpx = np.zeros((H, W), bool); earpx[cov0] = inEar   # the spread never enters the ear's own (tiny) charts
            cov = (dilate(ok, r.get("pad", 1)) & cov0 & ~earpx) | (dilate(ok, 3) & ~allcov)
        else:
            cov = dilate(raster_tris(h.UV, h.F, sel, W, H), r.get("pad", 2))
        pick = cov & ~done
        pick &= (L >= r.get("lumMin", 0)) & (L <= r.get("lumMax", 1)) & (S >= r.get("satMin", 0)) & (S <= r.get("satMax", 1))
        pick &= (mx - mn) <= r.get("chromaMax", 1)
        if r.get("hue"):
            hh = np.vectorize(lambda r_, g_, b_: colorsys.rgb_to_hsv(r_, g_, b_)[0])(A[..., 0][pick], A[..., 1][pick], A[..., 2][pick])
            lo, hi = r["hue"]; ok = (hh >= lo) & (hh <= hi) if lo <= hi else (hh >= lo) | (hh <= hi)
            p2 = np.zeros_like(pick); p2[pick] = ok; pick = p2
        n = int(pick.sum())
        tgt = hexrgb(r["target"])
        if r.get("mode", "tint") == "tint":
            ref = float(np.median(L[pick])) if n else 1
            lo, hi = r.get("range", [0.55, 1.35])
            c = r.get("soft", 0.0)  # damps the shading: k = (L + c) / (ref + c)
            Ls = L if not r.get("smooth") else np.asarray(Image.fromarray((L * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r["smooth"]))).astype(float) / 255
            k = np.clip((Ls + c) / max(ref + c, 1e-3), lo, hi)[..., None]
            new = np.clip(tgt * k, 0, 1)
            wgt = pick.astype(float)
            if r.get("hairline"): wgt = wgt * soft
            if r.get("hairline") and r.get("strands"):
                # close-cropped hair, not painted skin (owner, batch E: "real hair texture ... darker at the roots"): per-texel
                # strand noise from the texel's own 3D point (continuous across chart seams), cells long along the slick-back
                # flow (front to back, down the sides) and narrow across it; the low end darkens more (root shadow). Across
                # fadeBand above the line the hair thins into the skin by a stipple, like a real fade (texels are ~3 mm).
                cell = r.get("strandCell", 0.0025)
                g = np.floor(np.stack([q[:, 0] / cell, q[:, 1] / (cell * 3), q[:, 2] / (cell * 3)], 1)).astype(np.int64)
                hsh = ((g[:, 0] * 73856093) ^ (g[:, 1] * 19349663) ^ (g[:, 2] * 83492791)) & 0xFFFFFF
                nz = (hsh % 1000) / 999.0
                amp = r["strands"]; dk = r.get("rootDark", 0.0)
                fac = np.ones((H, W)); fac[cov0] = 1 + amp * (nz - 0.5) * 2 - dk * (1 - nz) ** 2
                new = np.clip(new * fac[..., None], 0, 1)
                band = r.get("fadeBand", 0)
                if band:
                    h2 = (((g[:, 0] * 2654435761) ^ (g[:, 2] * 40503) ^ (g[:, 1] * 97)) & 0xFFFF) / 65535.0
                    pf = np.clip(dl / band, 0, 1); keep = np.ones((H, W)); keep[cov0] = np.where(h2 < pf, 1.0, pf * 0.35)
                    wgt = wgt * keep
        else:
            new = np.broadcast_to(tgt, A.shape)
            f = r.get("feather", 0)
            wgt = np.asarray(Image.fromarray((pick * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(f))).astype(float) / 255 if f else pick.astype(float)
            wgt = np.where(cov, wgt, 0)
        wgt = wgt * r.get("blend", 1.0)
        out = out * (1 - wgt[..., None]) + new * wgt[..., None]
        done |= pick
        print(f"{r.get('name', '?'):18s} tris {int(sel.sum()):6d}  texels {n:7d}" + (f"  ref L {ref:.3f}" if r.get("mode", "tint") == "tint" and n else ""))
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(a.dst, quality=90)
    if a.mask: Image.fromarray((done * 255).astype(np.uint8)).save(a.mask)


if __name__ == "__main__":
    main()
