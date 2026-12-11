"""Paint leftover slivers of body skin under a kit hero's clothes in the colour of the garment over them (Morwenna, review
2026-12-10: pale cards at the hip and on the boots, 5-20 faces each, showed through the gown slit and the boot leather in the
run, the strike and lying; they were in every build). Kit heroes keep bits of the body under boots and gowns; removing them
opens hollows on gown heroes (L173), so only the albedo changes.

A sliver is a whole welded piece whose median colour is pale and nearly grey or skin-toned (value > --val, saturation < --sat)
with at most --max-faces faces, below --ymax. Its dominant bone picks the colour: feet and calves take --boot, everything else
--gown (by default measured: the median of the largest dark piece on those bones). Only texels inside the piece's own triangles
(plus 1.5 texels, for filtering) change. Pieces above --ymax (face, chest, hands) are never touched.

    python skin_sliver_paint.py HEROES_HD_DIR HERO [--ymax 1.12] [--max-faces 20] [--boot R,G,B] [--gown R,G,B] [--dry]
"""
import sys, os, argparse, subprocess
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("dir"); ap.add_argument("hero")
ap.add_argument("--ymax", type=float, default=1.12); ap.add_argument("--max-faces", type=int, default=20)
ap.add_argument("--val", type=float, default=55); ap.add_argument("--sat", type=float, default=0.25)
ap.add_argument("--boot"); ap.add_argument("--gown"); ap.add_argument("--dry", action="store_true")
a = ap.parse_args()
base = f"{a.dir}/SB_Hero_{a.hero}_HD"; h = G.Hero(base + ".glb"); V, F, uv = h.V, h.F, h.UV % 1.0
A = np.asarray(Image.open(base + "_albedo.jpg").convert("RGB")).astype(float).copy(); H, W = A.shape[:2]
dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]; comp = G.components(F, G.weld(V))
cu = uv[F].mean(1); fc = A[np.clip((cu[:, 1] * H).astype(int), 0, H - 1), np.clip((cu[:, 0] * W).astype(int), 0, W - 1)]
C = V[F].mean(1); LEG = ("calf", "foot", "ball"); GOWN = ("thigh", "pelvis", "spine")
pieces = {}
for c in np.unique(comp):
    f = np.nonzero(comp == c)[0]; b, n = np.unique(dom[F[f, 0]], return_counts=True); pieces[c] = (f, np.median(fc[f], 0), str(b[n.argmax()]))
pale = lambda m: m.max() > a.val and (m.max() - m.min()) / max(m.max(), 1) < a.sat
def measured(bones):
    best = max((p for p in pieces.values() if p[2].startswith(bones) and not pale(p[1]) and p[1].max() < 120), key=lambda p: len(p[0]))
    return best[1]
col = lambda s, bones: np.array([float(x) for x in s.split(",")]) if s else measured(bones)
boot, gown = col(a.boot, LEG), col(a.gown, GOWN); print(f"boot {boot.astype(int)}, gown {gown.astype(int)}")
LW = np.array([0.2126, 0.7152, 0.0722]); done = texels = 0
for c, (f, m, bone) in pieces.items():
    if len(f) > a.max_faces or not pale(m) or C[f, 1].max() > a.ymax or not bone.startswith(LEG + GOWN): continue
    tgt = boot if bone.startswith(LEG) else gown; done += 1
    for t in f:
        q = uv[F[t]] * [W, H]; x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(q.max(0)).astype(int) + 1, [W - 1, H - 1])
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5); p, r, s = q
        d = (r[0] - p[0]) * (s[1] - p[1]) - (r[1] - p[1]) * (s[0] - p[0])
        if abs(d) < 1e-9: continue
        w1 = ((xs - p[0]) * (s[1] - p[1]) - (ys - p[1]) * (s[0] - p[0])) / d; w2 = ((r[0] - p[0]) * (ys - p[1]) - (r[1] - p[1]) * (xs - p[0])) / d
        pad = 1.5 / max(np.sqrt(abs(d)), 1.0); i = (w1 >= -pad) & (w2 >= -pad) & (w1 + w2 <= 1 + 2 * pad)
        yy, xx = (ys[i] - 0.5).astype(int), (xs[i] - 0.5).astype(int); L = A[yy, xx] @ LW
        A[yy, xx] = tgt[None, :] * (0.85 + 0.3 * np.clip(L / 120, 0, 1))[:, None]; texels += len(yy)
if not a.dry and done:
    Image.fromarray((A + 0.5).astype(np.uint8)).save(base + "_albedo.jpg", quality=95)
    subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "compress-textures.py"), a.dir], check=True)   # the APK check needs it (L179)
print(f"{a.hero}: {done} skin slivers, {texels} texels {'found (dry run)' if a.dry else 'painted and recompressed'}")
