# morw_flatnormal.py - Morwenna's upper-arm skin and face get a flat normal map (fresh review of real build 50342553263).
# After the two pocket passes the geometry on the back of her right upper arm is level (0.14 cm), but the build still drew
# a grey-lilac oval with a dark outline and a white notch there whenever the arm hangs (frames 268/273/276/297/315 back).
# Rendered offline per map, albedo and AO are clean on that patch; the normal map is not: bake-maps' "derive" (a high-pass of
# the albedo inside the UV islands) left jagged ridges along the chart seams that cut across the arm skin, and those ridges
# are the oval's outline. Bare arm skin has no bump detail worth keeping, so every face carried mostly by an upper-arm bone
# whose albedo is skin gets the neutral tangent normal (128,128,255) in the normal map, its UV triangle grown by PAD texels
# so the seam padding goes too. The face gets the same: the derived map turned her painted eyes, lashes and brows into
# bumps (rendered offline it is noise across the whole face), and the close-ups read her eyes as smudges with no iris
# although the albedo has clear violet irises with a highlight. Face = faces carried mostly by the Head bone, in front of
# the head (z > 0), within FACE_X of the middle and between FACE_Y. Geometry, UVs, albedo and AO are untouched.
#   python morw_flatnormal.py HD.glb NORMAL_IN.jpg NORMAL_OUT.jpg ALBEDO.jpg
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from PIL import Image, ImageDraw

BONES = ("upperarm_l", "upperarm_r")
PAD = 2            # texels the UV triangles are grown by (at the normal map's size)
SKIN_MIN = 120
FACE_X, FACE_Y = 0.08, (1.60, 1.785)   # m, glTF: the face from chin to hairline (hairline 1.789, chin 1.633 at the middle)     # albedo brightness (0-255 mean of RGB) of skin; her gloves, sleeves and gown are far darker

def main(glb, nin, nout, alb):
    h = G.Hero(glb); F, UV = h.F, h.UV
    dom = h.J[np.arange(len(h.J)), h.W.argmax(1)]
    ids = [h.jnames.index(b) for b in BONES if b in h.jnames]
    on = np.isin(dom[F], ids).sum(1) >= 2                    # two or three corners carried mostly by an upper arm
    A = np.asarray(Image.open(alb).convert("RGB")).astype(float); AH, AW, _ = A.shape
    c = UV[F].mean(1); col = A[np.clip((c[:, 1] * AH).astype(int), 0, AH - 1), np.clip((c[:, 0] * AW).astype(int), 0, AW - 1)]
    arm = np.where(on & (col.mean(1) > SKIN_MIN))[0]
    hi = h.jnames.index("Head"); cen = h.V[F].mean(1)
    face = np.where(((dom[F] == hi).sum(1) >= 2) & (cen[:, 2] > 0) & (np.abs(cen[:, 0]) < FACE_X) & (cen[:, 1] > FACE_Y[0]) & (cen[:, 1] < FACE_Y[1]))[0]
    sel = np.concatenate([arm, face])
    im = Image.open(nin).convert("RGB"); W, H = im.size
    mask = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mask)
    for t in sel:
        pts = [(UV[k, 0] * W, UV[k, 1] * H) for k in F[t]]
        d.polygon(pts, fill=255, outline=255)
        if PAD: d.line(pts + [pts[0]], fill=255, width=2 * PAD + 1)
    flat = Image.new("RGB", (W, H), (128, 128, 255))
    out = Image.composite(flat, im, mask)
    out.save(nout, quality=88)
    print(f"[morw_flatnormal] {len(arm)} upper-arm skin and {len(face)} face faces flattened, {int(np.asarray(mask).astype(bool).sum())} texels of {W}x{H}")

if __name__ == "__main__":
    if len(sys.argv) != 5: print(__doc__ or "usage: morw_flatnormal.py HD.glb NORMAL_IN.jpg NORMAL_OUT.jpg ALBEDO.jpg"); sys.exit(1)
    main(*sys.argv[1:])
