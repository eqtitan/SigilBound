"""Level the colour across UV chart edges of a hero's skin (owner 2026-12-05: "why do models still have seams" - a
vertical line down the centre of the nape and neck on Nocturne, Kasimir, Faelan: the two charts that meet there were
painted a shade apart). Kit atlases give almost every triangle its own chart, so a "seam" is any welded vertex whose
copies sample different colours.

For every welded vertex of the chosen faces, the target colour is the mean of what its copies sample (taken a little
inside each triangle, clear of the chart padding); each triangle then gets the correction (target - own sample) of its
three corners, interpolated over its texels and its 1-texel padding. Smooth inside a triangle, equal on both sides of
every edge, so the step goes and the painted detail stays. Only texels change (no mesh, UV or weight change).

    python seam_level.py HERO.glb ALBEDO_IN ALBEDO_OUT [--zmax 0.03] [--ymin 1.40] [--clip 60] [--mask OUT.png]
      faces: the head's skin island and the pieces carrying neck_01 triangles (Head/neck/upper-spine bones), centre behind --zmax (model metres; the hero
             faces +z) and above --ymin; the hair-cap layer (extras hairCap) shares the scalp's texels and is skipped
      --clip  largest correction per channel (0-255); a welded vertex whose copies differ by more than 2x this is left
              alone (a real painted boundary, not a seam)
Prints the mean and worst step across the edges before and after."""
import sys, os, json, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--zmax", type=float, default=0.03); ap.add_argument("--ymin", type=float, default=1.40)
    ap.add_argument("--clip", type=float, default=60); ap.add_argument("--mask")
    a = ap.parse_args()
    h = G.Hero(a.glb); V, F = h.V, h.F
    j, _ = G.load(a.glb)
    prim = max((p for m in j["meshes"] for p in m["primitives"]), key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])
    ncap = (prim.get("extras") or {}).get("hairCap", 0)
    A = np.asarray(Image.open(a.src).convert("RGB")).astype(float); H, W = A.shape[:2]
    wid = G.weld(V); comp = G.components(F, wid)
    dom = h.J[np.arange(len(V)), h.W.argmax(1)]; hb = h.jnames.index("Head")
    fh = np.all(dom[F] == hb, axis=1); skin = np.bincount(comp[fh]).argmax()
    C = V[F].mean(1)
    # the head's skin and the body pieces that carry the neck: the join between them is a seam too
    names = np.array(h.jnames)[dom]; okc = np.unique(np.concatenate([[skin], comp[names[F[:, 0]] == "neck_01"]]))
    skinbone = np.isin(names[F], ["Head", "neck_01", "spine_03", "clavicle_l", "clavicle_r"]).all(1)
    sel = np.isin(comp, okc) & skinbone & (C[:, 2] < a.zmax) & (C[:, 1] > a.ymin)
    if ncap: sel[len(F) - ncap:] = False
    fs = np.nonzero(sel)[0]
    uv = (h.UV % 1.0) * [W, H]

    def sample(img, f):
        """Colour at each corner of triangle f, taken 30% of the way to the centroid (inside the chart)."""
        p = uv[F[f]]; c = p.mean(0); q = p + (c - p) * 0.3
        x = np.clip(q[:, 0].astype(int), 0, W - 1); y = np.clip(q[:, 1].astype(int), 0, H - 1)
        return img[y, x]

    def steps(img):
        acc = {}
        for f in fs:
            s = sample(img, f)
            for k in range(3): acc.setdefault(wid[F[f, k]], []).append(s[k])
        d = [np.abs(np.array(v) - np.mean(v, 0)).max() for v in acc.values() if len(v) > 1]
        return acc, (float(np.mean(d)) if d else 0.0, float(np.max(d)) if d else 0.0)

    acc, before = steps(A)
    target = {}
    for w, v in acc.items():
        v = np.array(v)
        if len(v) > 1 and np.abs(v - v.mean(0)).max() <= 2 * a.clip: target[w] = v.mean(0)
    add = np.zeros_like(A); wsum = np.zeros((H, W))
    for f in fs:
        s = sample(A, f)
        corr = np.array([np.clip(target[wid[F[f, k]]] - s[k], -a.clip, a.clip) if wid[F[f, k]] in target else np.zeros(3) for k in range(3)])
        if not corr.any(): continue
        p = uv[F[f]]
        x0, y0 = np.floor(p.min(0)).astype(int) - 1; x1, y1 = np.ceil(p.max(0)).astype(int) + 1
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
        if x1 < x0 or y1 < y0: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        pa, pb, pc = p
        d = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])
        if abs(d) < 1e-9: continue
        w1 = ((xs - pa[0]) * (pc[1] - pa[1]) - (ys - pa[1]) * (pc[0] - pa[0])) / d
        w2 = ((pb[0] - pa[0]) * (ys - pa[1]) - (pb[1] - pa[1]) * (xs - pa[0])) / d
        w0 = 1 - w1 - w2
        # inside, plus about one texel of padding (bilinear sampling reads it at the chart edge)
        m = 1.0 / max(np.sqrt(abs(d)), 1.0)
        inside = (w0 >= -m) & (w1 >= -m) & (w2 >= -m)
        core = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        b0, b1, b2 = np.clip(w0, 0, 1), np.clip(w1, 0, 1), np.clip(w2, 0, 1); bs = np.maximum(b0 + b1 + b2, 1e-6)
        val = (b0[..., None] * corr[0] + b1[..., None] * corr[1] + b2[..., None] * corr[2]) / bs[..., None]
        wt = np.where(core, 1.0, np.where(inside, 0.05, 0.0))   # a texel inside some triangle is owned by it; padding only where free
        add[y0:y1 + 1, x0:x1 + 1] += val * wt[..., None]; wsum[y0:y1 + 1, x0:x1 + 1] += wt
    out = A + add / np.maximum(wsum, 1e-6)[..., None] * (wsum > 0)[..., None]
    out = np.clip(out, 0, 255)
    _, after = steps(out)
    Image.fromarray((out + 0.5).astype(np.uint8)).save(a.dst, quality=90)
    if a.mask: Image.fromarray(((wsum > 0) * 255).astype(np.uint8)).save(a.mask)
    print(f"{os.path.basename(a.glb)}: {len(fs)} skin triangles behind z {a.zmax}, {len(target)} welded vertices levelled, "
          f"{int((wsum > 0).sum())} texels; edge step mean {before[0]:.1f} -> {after[0]:.1f}, worst {before[1]:.0f} -> {after[1]:.0f} (0-255)")


if __name__ == "__main__":
    main()
