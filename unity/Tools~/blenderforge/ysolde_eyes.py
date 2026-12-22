"""ysolde_eyes.py - paint Ysolde's open eyes into her albedo by 3D position (no image model; regen-a chain heroes, 2026-12-18).

    python ysolde_eyes.py HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg [--eyes xR,xL,z] [--r rx,ry] [--iris R,G,B]

TRELLIS-2 sculpted her eyes as narrow slits under heavy lids with grey eyeballs and no irises (the card has open eyes with
warm brown irises). eye_patch_hi.py smoothed the slits before p0, which leaves the patched area with stray texels. This
paints each eye on the bind-pose mesh: every texel of a front-facing face near an eye gets the colour of an eye model at
its 3D point (x, z on the face, Blender frame of the game mesh = glTF (x, -z, y)): an almond opening (sclera shaded into
the corners), an iris and pupil under the upper lid, a dark upper lash line with a flick at the outer corner, a softer lower
line, a catch light, and a feathered skin edge. Eye centres default to the ones read off cross-sections of the bake source."""
import sys, os, argparse, math, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def eye_rgba(dx, dz, rx, ry, side, iris):
    """Colour and alpha of the eye model at offsets (dx toward her left, dz up) from the eye centre; side +1 = her left eye."""
    out = side * dx                      # toward the outer corner (+)
    # almond: the upper lid arches higher toward the inner corner, the lower lid is flatter
    u = dx / rx
    if abs(u) >= 1.3: return None
    top = ry * (1 - u * u) ** 0.5 * (1.0 + 0.12 * (-side * u)) if abs(u) < 1 else 0.0
    bot = -ry * 0.8 * (1 - u * u) ** 0.5 if abs(u) < 1 else 0.0
    skin_fade = 1.0
    lash = 0.0019
    col = None; a = 0.0
    inside = abs(u) < 1 and bot < dz < top
    if inside:
        # sclera, darker toward the corners and under the upper lid
        sh = 0.78 + 0.22 * (1 - abs(u) ** 2) - 0.25 * max(0.0, (dz - (top - 0.0025)) / 0.0025)
        col = np.array([222, 210, 198]) * sh
        ri = ry * 0.98; d = math.hypot(dx, dz + ry * 0.05)
        if d < ri:
            t = d / ri
            irc = np.array(iris, float)
            col = irc * (1.25 - 0.35 * t) if t < 0.85 else irc * 0.55          # lighter centre, dark limbal ring
            if d < ri * 0.42: col = np.array([18, 12, 10])                     # pupil
            hl = math.hypot(dx - side * 0.0017 + 0.0006, dz - ri * 0.35)
            if hl < 0.0009: col = np.array([245, 240, 235])                    # catch light
            # the upper lid's shadow over the top of the iris
            if dz > top - 0.0022: col = col * 0.7
        a = 1.0
    # upper lash line (thicker toward the outer corner, a flick past it)
    up_line = top if abs(u) < 1 else 0.0
    thick = lash * (0.7 + 0.6 * max(0.0, out / rx))
    if abs(u) < 1.0 and up_line - 0.0004 < dz < up_line + thick:
        col = np.array([38, 22, 20]); a = 1.0
    if out > 0 and 0.85 * rx < out < 1.22 * rx:
        fx = (out - 0.85 * rx) / (0.37 * rx)
        fz = ry * 0.25 + fx * ry * 0.45
        if abs(dz - fz) < lash * (1 - fx) * 0.9 + 0.0003: col = np.array([38, 22, 20]); a = 1.0
    # lower line: soft
    if abs(u) < 0.95 and bot - 0.0011 < dz <= bot + 0.0003 and col is None:
        col = np.array([95, 60, 52]); a = 0.6
    # lid shadow just above the lash line (eye shadow on the card: warm dark)
    if col is None and abs(u) < 1.05 and up_line + thick <= dz < up_line + thick + 0.0045:
        col = np.array([120, 70, 62]); a = 0.35 * (1 - (dz - up_line - thick) / 0.0045)
    # brow: an arc above the eye, thick at the inner end, thinning to the outer tail
    w = out / rx                                           # -1 inner .. +1 outer
    if -1.0 < w < 1.15:
        bz = ry + 0.0085 + 0.0030 * (1 - (w - 0.15) ** 2) - 0.0015 * max(0.0, w - 0.6)
        bt = 0.0030 * (1.0 - 0.55 * max(0.0, w + 0.2))
        if abs(dz - bz) < bt / 2 + 0.0004 and col is None: col = np.array([68, 40, 30]); a = 0.85
    if col is None: return None
    return np.clip(col, 0, 255), a


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("alb"); ap.add_argument("out")
    ap.add_argument("--eyes", default="-0.0336,0.0336,1.708"); ap.add_argument("--r", default="0.0155,0.0068")
    ap.add_argument("--iris", default="122,78,44")
    a = ap.parse_args()
    xr, xl, ez = (float(v) for v in a.eyes.split(",")); rx, ry = (float(v) for v in a.r.split(","))
    iris = [float(v) for v in a.iris.split(",")]
    h = G.Hero(a.glb); V = np.c_[h.V[:, 0], -h.V[:, 2], h.V[:, 1]]; UV = h.UV
    img = np.asarray(Image.open(a.alb).convert("RGB")).astype(float); H, W = img.shape[:2]
    done = np.zeros((H, W), bool); n = 0
    # the skin round the eyes: the median texel of the front faces on the cheeks just below them (the patch's own texels
    # are strays, so everything round the opening that the eye model leaves empty is skin, feathered out to 1.6 radii)
    cheek = []
    for f in h.F:
        P = V[f]; cz = P[:, 2].mean(); cx = P[:, 0].mean()
        if ez - 0.03 < cz < ez - 0.018 and min(abs(cx - xr), abs(cx - xl)) < rx:
            uv = UV[f].mean(0); cheek.append(img[min(H - 1, int(uv[1] * H)), min(W - 1, int(uv[0] * W))])
    cheek = [c for c in cheek if c.sum() > 360]   # skin, not a hair lock or a stray dark texel
    skin = np.median(np.array(cheek), 0) if cheek else np.array([200, 150, 125.0])
    print("eyes: skin", np.round(skin))
    for side, ex in ((-1, xr), (1, xl)):
        c = np.array([ex, 0, ez])
        for f in h.F:
            P = V[f]
            if np.abs(P[:, 0] - ex).max() > rx * 1.6 or np.abs(P[:, 2] - ez).max() > ry * 4.5: continue
            nrm = np.cross(P[1] - P[0], P[2] - P[0])
            if np.linalg.norm(nrm) < 1e-12 or nrm[1] / np.linalg.norm(nrm) > -0.2: continue   # front-facing only (front = -y)
            T = UV[f] * [W, H]
            x0, y0 = np.floor(T.min(0)).astype(int); x1, y1 = np.ceil(T.max(0)).astype(int)
            M = np.array([[T[1, 0] - T[0, 0], T[2, 0] - T[0, 0]], [T[1, 1] - T[0, 1], T[2, 1] - T[0, 1]]])
            if abs(np.linalg.det(M)) < 1e-9: continue
            Mi = np.linalg.inv(M)
            for py in range(max(0, y0 - 1), min(H, y1 + 2)):
                for px in range(max(0, x0 - 1), min(W, x1 + 2)):
                    b1, b2 = Mi @ (np.array([px + 0.5, py + 0.5]) - T[0])
                    if b1 < -0.02 or b2 < -0.02 or b1 + b2 > 1.02: continue
                    p = P[0] + b1 * (P[1] - P[0]) + b2 * (P[2] - P[0])
                    if done[py, px]: continue
                    r = eye_rgba(p[0] - ex, p[2] - ez, rx, ry, side, iris)
                    q = math.hypot((p[0] - ex) / (rx * 1.15), (p[2] - ez + 0.002) / (ry * 1.9))
                    if q < 1.6:   # skin under everything first, feathered
                        k = 1.0 if q < 1.25 else (1.6 - q) / 0.35
                        img[py, px] = img[py, px] * (1 - k) + skin * k
                    if r is None:
                        if q < 1.6: done[py, px] = True
                        continue
                    col, al = r; img[py, px] = img[py, px] * (1 - al) + col * al; done[py, px] = True; n += 1
    Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(a.out, quality=95)
    print(f"eyes: {n} texels painted at x {xr}/{xl} z {ez}, radii {rx}/{ry}")


if __name__ == "__main__":
    main()
