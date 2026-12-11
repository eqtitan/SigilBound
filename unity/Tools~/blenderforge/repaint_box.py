"""Repaint the pale texels of a rigged hero's faces inside a box (rest pose, GLB metres: +x the hero's left, +y up, +z front) in
a given colour, keeping their light and dark (Nettle, 2026-12-10: his belt satchel came back from the generator with a white fur
tip and read as a second tail; white specks on his gloves). Runs on the final GLB and albedo, so it needs no Blender stage.

    python repaint_box.py HEROES_HD_DIR HERO --box X0,X1,Y0,Y1,Z0,Z1 [--box ...] --to R,G,B [--lum 110] [--sat 0.35] [--glb FILE] [--body] [--dark L] [--dry]
      a face counts when its centre is in a box; a texel changes when its luminance > --lum and saturation < --sat;
      --dark L picks texels darker than L instead (a dark shard's patch on a light cloth);
      --tint T picks texels brighter than --lum whose colour balance is more than T from --to (pink skin on a leather glove);
      --body paints only the largest piece (without it, Nettle's dagger guards in the glove box turned leather brown)
"""
import sys, os, argparse, subprocess
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
ap = argparse.ArgumentParser(); ap.add_argument("dir"); ap.add_argument("hero"); ap.add_argument("--box", action="append", required=True)
ap.add_argument("--to", required=True); ap.add_argument("--lum", type=float, default=110); ap.add_argument("--sat", type=float, default=0.35)
ap.add_argument("--glb"); ap.add_argument("--dry", action="store_true"); ap.add_argument("--body", action="store_true"); ap.add_argument("--dark", type=float); ap.add_argument("--tint", type=float); a = ap.parse_args([x if not x.startswith("-0") and not x[1:2].isdigit() else " " + x for x in sys.argv[1:]])
base = f"{a.dir}/SB_Hero_{a.hero}_HD"; h = G.Hero(a.glb or base + ".glb"); V, F, uv = h.V, h.F, h.UV % 1.0
A = np.asarray(Image.open(base + "_albedo.jpg").convert("RGB")).astype(float).copy(); H, W = A.shape[:2]; C = V[F].mean(1)
inb = np.zeros(len(F), bool)
for b in a.box:
    v = [float(x) for x in b.split(",")]; inb |= np.all([(C[:, k] >= v[2 * k]) & (C[:, k] <= v[2 * k + 1]) for k in range(3)], axis=0)
if a.body:   # only the largest welded piece: never a held weapon's metal inside the same box
    comp = G.components(F, G.weld(V)); u, n = np.unique(comp, return_counts=True); inb &= comp == u[n.argmax()]
hit = np.zeros((H, W), bool)
for t in np.nonzero(inb)[0]:
    q = uv[F[t]] * [W, H]; x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(q.max(0)).astype(int) + 1, [W - 1, H - 1])
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5); p, r, s = q; d = (r[0] - p[0]) * (s[1] - p[1]) - (r[1] - p[1]) * (s[0] - p[0])
    if abs(d) < 1e-9: continue
    w1 = ((xs - p[0]) * (s[1] - p[1]) - (ys - p[1]) * (s[0] - p[0])) / d; w2 = ((r[0] - p[0]) * (ys - p[1]) - (r[1] - p[1]) * (xs - p[0])) / d
    pad = 1.5 / max(np.sqrt(abs(d)), 1.0); i = (w1 >= -pad) & (w2 >= -pad) & (w1 + w2 <= 1 + 2 * pad); hit[(ys[i] - 0.5).astype(int), (xs[i] - 0.5).astype(int)] = True
L = A @ np.array([0.2126, 0.7152, 0.0722]); mx = A.max(2); sat = (mx - A.min(2)) / np.maximum(mx, 1); tg = np.array([float(x) for x in a.to.split(",")])
hit &= (L < a.dark) if a.dark else (np.abs(A / np.maximum(A.sum(2, keepdims=True), 1) - tg / tg.sum()).sum(2) > a.tint) & (L > a.lum) if a.tint else (L > a.lum) & (sat < a.sat)
if hit.any() and not a.dry:
    m = np.median(L[hit]); A[hit] = np.clip(np.array([float(x) for x in a.to.split(",")])[None] * (np.clip(L[hit] / m, 0.6, 1.4) ** 0.6)[:, None], 0, 255)
    Image.fromarray((A + 0.5).astype(np.uint8)).save(base + "_albedo.jpg", quality=95)
    subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "compress-textures.py"), a.dir], check=True)
print(f"{a.hero}: {int(inb.sum())} faces in the box(es), {int(hit.sum())} pale texels {'found' if a.dry else 'repainted and recompressed'}")
