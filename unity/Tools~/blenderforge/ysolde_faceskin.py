"""ysolde_faceskin.py - even Ysolde's face skin and paint the cut-back strand as skin (regen-a, 2026-12-18).

    python ysolde_faceskin.py HERO.glb ALBEDO_IN ALBEDO_OUT [--tone 186,124,100] [--mix 0.55] [--sigma 0.012]

Runs on the bind pose before ysolde_lift (eyes at y 1.708), after face_hd_ysolde.py and the atlas fold, before ysolde_eyes.py.
Every texel of a front face-patch triangle (|x| < 0.085, y 1.585-1.80, z > 0.02) gets a 3D point. Skin texels (hue 5-35 deg,
value > 0.45) build a smooth skin field (Gaussian in 3D, --sigma). Hair-dark texels under the hairline arc (the zone shared with
face_hd_ysolde.py: the strand over her right forehead and temple) take the field, feathered 6 mm under the arc; skin texels move --mix of the way to it (the darker cheek patch and
the blotches go, the lips, brows and nostrils are not skin-hued and stay). The face skin is then scaled to the card's --tone."""
import sys, os, argparse, colorsys, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def zone(p):   # under the hairline arc, inside the face oval, front (same in ysolde_faceskin.py)
    hl = 1.756 - 1.6 * p[:, 0] ** 2   # paint stops lower than face_hd_ysolde.py's arc: the fringe above stays hair
    oval = (p[:, 0] / 0.092) ** 2 + ((p[:, 1] - 1.69) / 0.11) ** 2 < 1   
    return oval & (p[:, 1] < hl) & (p[:, 1] > 1.64) & (p[:, 2] > 0.04)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("ain"); ap.add_argument("aout")
    ap.add_argument("--tone", default="186,124,100"); ap.add_argument("--mix", type=float, default=0.55); ap.add_argument("--sigma", type=float, default=0.012)
    a = ap.parse_args(); tone = np.array([float(x) for x in a.tone.split(",")])
    h = G.Hero(a.glb); img = np.asarray(Image.open(a.ain).convert("RGB")).astype(float); H, W = img.shape[:2]
    V, F, UV = h.V, h.F, h.UV; fc = V[F].mean(1)
    sel = np.where((np.abs(fc[:, 0]) < 0.10) & (fc[:, 1] > 1.585) & (fc[:, 1] < 1.86) & (fc[:, 2] > 0.02))[0]
    px, pos = [], []
    for f in sel:
        T = UV[F[f]] * [W, H]; P = V[F[f]]
        xa, ya = np.floor(T.min(0)).astype(int); xb, yb = np.ceil(T.max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(xa, 0), min(xb + 1, W)), np.arange(max(ya, 0), min(yb + 1, H)))
        q = np.c_[xs.ravel() + 0.5, ys.ravel() + 0.5]; M = np.array([T[1] - T[0], T[2] - T[0]]).T
        if abs(np.linalg.det(M)) < 1e-9: continue
        l = np.linalg.solve(M, (q - T[0]).T).T; w = np.c_[1 - l.sum(1), l]; ins = (w > -0.05).all(1)
        if not ins.any(): continue
        w = np.clip(w[ins], 0, None); w /= w.sum(1, keepdims=True)
        px.append(np.c_[ys.ravel()[ins], xs.ravel()[ins]]); pos.append(w @ P)
    px = np.concatenate(px); pos = np.concatenate(pos)
    px, k = np.unique(px, axis=0, return_index=True); pos = pos[k]
    c = img[px[:, 0], px[:, 1]] / 255.0
    hsv = np.array([colorsys.rgb_to_hsv(*x) for x in c]); hue = hsv[:, 0] * 360
    skin = (hue > 5) & (hue < 35) & (hsv[:, 2] > 0.45) & (hsv[:, 1] > 0.15)
    t = cKDTree(pos[skin]); d, ix = t.query(pos, k=24)
    g = np.exp(-(d / a.sigma) ** 2 / 2) + 1e-9; field = (g[..., None] * c[skin][ix]).sum(1) / g.sum(1, keepdims=True)
    st = zone(pos) & ~skin & (pos[:, 1] > 1.69)   # every non-skin texel under the hairline above the nose (the strand, its grey rim)
    fw = np.clip((1.756 - 1.6 * pos[:, 0] ** 2 - pos[:, 1]) / 0.006, 0, 1)[:, None]   # feathered 6 mm under the hairline
    new = c.copy(); new[skin] = c[skin] * (1 - a.mix) + field[skin] * a.mix; new[st] = field[st] * fw[st] + c[st] * (1 - fw[st])
    gain = tone / 255.0 / np.median(new[skin | st], 0); m = skin | st; new[m] = new[m] * gain
    # hairline (the card's side-swept fringe: high on her left, down to her right temple): every pale texel above it is hair.
    # Hair colour = a Gaussian field over the dark hair texels round it, with fine strand streaks along the sweep; dark texels keep
    # their own detail. Feathered 4 mm over the line, so the membrane under the old strand and the pale parting read as fringe.
    HL = 1.756 + 0.49 * pos[:, 0] - 0.86 * pos[:, 0] ** 2 + 0.0012 * np.sin(2 * np.pi * pos[:, 0] / 0.011) - 2.5 * np.clip(-pos[:, 0] - 0.058, 0, None)   # down over her right temple
    hv = new.max(1); hair = (hv < 0.36) & ~skin & (pos[:, 1] > 1.70) & (pos[:, 2] > 0.02)
    th = cKDTree(pos[hair]); d2, i2 = th.query(pos, k=32); g2 = np.exp(-(d2 / 0.015) ** 2 / 2) + 1e-9
    hf = (g2[..., None] * new[hair][i2]).sum(1) / g2.sum(1, keepdims=True)
    dv = np.array([-0.89, -0.45]); u = pos[:, 0] * -dv[1] + pos[:, 1] * dv[0]   # across the sweep
    hf = hf * (1 + 0.14 * np.sin(2 * np.pi * u / 0.0032 + 2.5 * np.sin(2 * np.pi * u / 0.013)))[:, None]
    fh = np.clip((pos[:, 1] - HL) / 0.006, 0, 1) * np.clip((hv - 0.30) / 0.12, 0, 1) * (np.abs(pos[:, 0]) < 0.095) * (pos[:, 2] > 0.03)
    new = new * (1 - fh[:, None]) + hf * fh[:, None]; nh = int((fh > 0.5).sum())
    img[px[:, 0], px[:, 1]] = np.clip(new * 255, 0, 255)
    Image.fromarray(img.astype(np.uint8)).save(a.aout, quality=95)
    print(f"faceskin: {len(px)} texels, {int(skin.sum())} skin evened, {int(st.sum())} strand texels painted, {nh} hair texels over the hairline, gain {np.round(gain, 3)}")


if __name__ == "__main__":
    main()
