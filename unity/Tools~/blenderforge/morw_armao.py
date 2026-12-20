"""Morwenna's arm skin: floor the baked AO (L337).

    python morw_armao.py HERO_DIR

bake-maps.mjs bakes AO in the bind pose, where the feathered shoulder pieces and the gown's arm patch sit right over her
upper arms: about 100 pale arm faces got near-black AO (1-5th percentile 2-46 of 255). When she raises an arm (Idle_Loop,
Spell idle) those faces face the camera and read as a dark oval on the arm band, in every build and with shadows off.
Here the AO texels under her pale (skin) faces on the arm, forearm and hand bones are raised to at least FLOOR; every
other texel is unchanged. Re-run after bake-maps.mjs --force on her.
"""
import sys, os
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

FLOOR = 140      # about the arm skin's 25th percentile AO
PALE = 140       # albedo luminance of her skin (gloves, feathers and gown are far darker)

def main(d):
    base = os.path.join(d, "SB_Hero_morwenna_HD")
    h = G.Hero(base + ".glb"); UV, J, W, F, jn = h.UV, h.J, h.W, h.F, h.jnames
    dom = J[np.arange(len(J)), W.argmax(1)]; fb = np.array([jn[dom[f[0]]] for f in F])
    alb = np.asarray(Image.open(base + "_albedo.jpg").convert("L"), float); Ha, Wa = alb.shape
    c = UV[F].mean(1)
    lum = alb[np.clip((c[:, 1] * Ha).astype(int), 0, Ha - 1), np.clip((c[:, 0] * Wa).astype(int), 0, Wa - 1)]
    bones = [f"{b}_{s}" for b in ("upperarm", "lowerarm", "hand") for s in "lr"]
    sel = np.isin(fb, bones) & (lum > PALE)
    ao_img = Image.open(base + "_ao.jpg"); ao = np.asarray(ao_img.convert("L"), float); H, Wd = ao.shape
    mask = np.zeros((H, Wd), bool)
    # rasterize each face at AO size (centre of texel inside the triangle, plus its 1-texel ring for bilinear reads)
    yy, xx = np.mgrid[0:H, 0:Wd]; P = np.c_[(xx.ravel() + 0.5) / Wd, (yy.ravel() + 0.5) / H]
    for t in UV[F[sel]]:
        lo = np.floor(t.min(0) * [Wd, H]).astype(int) - 1; hi = np.ceil(t.max(0) * [Wd, H]).astype(int) + 1
        x0, y0 = np.maximum(lo, 0); x1, y1 = np.minimum(hi, [Wd - 1, H - 1])
        if x1 < x0 or y1 < y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        q = np.c_[(gx.ravel() + 0.5) / Wd, (gy.ravel() + 0.5) / H]
        a, b, cc = t; v0, v1 = b - a, cc - a; den = v0[0] * v1[1] - v0[1] * v1[0]
        if abs(den) < 1e-12: continue
        r = q - a; u = (r[:, 0] * v1[1] - r[:, 1] * v1[0]) / den; v = (v0[0] * r[:, 1] - v0[1] * r[:, 0]) / den
        tol = 1.0 / Wd / max(np.linalg.norm(v0), np.linalg.norm(v1), 1e-6)
        ins = (u >= -tol) & (v >= -tol) & (u + v <= 1 + tol)
        mask[gy.ravel()[ins], gx.ravel()[ins]] = True
    low = mask & (ao < FLOOR)
    out = ao.copy(); out[low] = FLOOR
    print(f"[armao] {sel.sum()} pale arm faces, {mask.sum()} texels, {low.sum()} raised to {FLOOR}")
    Image.fromarray(out.round().astype(np.uint8)).convert(ao_img.mode if ao_img.mode in ("L", "RGB") else "L").save(base + "_ao.jpg", quality=92, comment=b"sb-tex-v1")  # bake-maps marker (ApkSizeTests)

if __name__ == "__main__":
    main(sys.argv[1])
