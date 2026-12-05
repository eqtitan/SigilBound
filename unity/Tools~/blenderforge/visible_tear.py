"""Visible tear: before/after compare of a hero GLB as the player sees it (PLAN step 159, BASE_BODY_PLAN section 11, L167).

For every clip the hero plays (clipcheck.txt) at 8 times, poses both GLBs (each with its own skeleton), paints the faces
whose longest edge grew past 3x its bind length, z-buffers them from six cameras (battle -70/+70 at elevation 33, front,
back, back diagonals) and reports the share of the hero's on-screen pixels that are torn: per clip, per camera, overall,
and how many views got worse/better by more than one point. --sheet writes the 3 most improved and 5 most worsened views
(albedo, torn faces red) to LOOK at before any verdict. The all-triangle stretch share (i3d_group_audit) also counts hidden
inner layers; this one counts only what a camera sees.
Usage: python3 visible_tear.py HERO BEFORE.glb AFTER.glb [--sheet OUT.jpg]     (compiles visible_tear_raster.c once; needs cc)
"""
import ctypes, os, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import glb_io as g

MODELS = os.path.join(HERE, "..", "models")
CAMS = [(-70, 33), (70, 33), (0, 10), (180, 10), (125, 33), (-125, 33)]


def _lib():
    so = os.path.join(tempfile.gettempdir(), "sb_visible_tear_raster.so")
    src = os.path.join(HERE, "visible_tear_raster.c")
    if not os.path.exists(so) or os.path.getmtime(so) < os.path.getmtime(src):
        subprocess.check_call(["cc", "-O2", "-shared", "-fPIC", "-o", so, src, "-lm"])
    return ctypes.CDLL(so)


L = _lib()


def render(V, F, attr, az, el, size, ctr, span):
    W, H = size; a, e = np.radians(az), np.radians(el)
    f = -np.array([np.sin(a) * np.cos(e), np.sin(e), np.cos(a) * np.cos(e)]); r = np.cross(f, [0, 1, 0]); r /= np.linalg.norm(r); u = np.cross(r, f)
    P = V - ctr; s = H / span
    T = np.ascontiguousarray(np.stack([W / 2 + (P @ r) * s, H / 2 - (P @ u) * s, P @ f], 1)[F], np.float32)
    n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    lv = -f + u * .6 + r * .3; sh = np.abs(n @ (lv / np.linalg.norm(lv))) * .75 + .25
    C = np.ascontiguousarray(attr[F] * sh[:, None, None], np.float32)
    zb = np.full(W * H, 1e9, np.float32); img = np.zeros(W * H * 3, np.float32); p = lambda x: x.ctypes.data_as(ctypes.c_void_p)
    L.raster(len(F), p(T), p(C), W, H, p(zb), p(img))
    return img.reshape(H, W, 3), zb.reshape(H, W) < 1e8


def edges(V, F): return np.stack([np.linalg.norm(V[F[:, a]] - V[F[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1)


class Model:
    def __init__(self, path, clips):
        self.H = g.Hero(path); self.clips = clips; self.E0 = edges(self.H.V, self.H.F); self.ok = self.E0.max(1) > 1e-4
        self.Fs = np.arange(len(self.H.F) * 3).reshape(-1, 3)
        tex = path.replace(".glb", "_albedo.jpg")
        if not os.path.exists(tex): tex = os.path.join(MODELS, "heroes_hd", os.path.basename(tex))
        t = np.asarray(Image.open(tex).convert("RGB")) / 255.; th, tw = t.shape[:2]; uv = self.H.UV
        self.col = t[np.clip((uv[:, 1] % 1) * (th - 1), 0, th - 1).astype(int), np.clip((uv[:, 0] % 1) * (tw - 1), 0, tw - 1).astype(int)]

    def pose(self, c, u):
        V = self.H.skin(self.clips.local_pose(self.H, c, u))[0]; r = np.zeros(len(self.H.F))
        r[self.ok] = (edges(V, self.H.F)[self.ok] / self.E0[self.ok]).max(1)
        return V[self.H.F.ravel()], np.repeat(r > 3, 3)

    def torn_share(self, Vs, red, az, el, ctr):
        img, m = render(Vs, self.Fs, np.repeat(red[:, None].astype(float), 3, 1), az, el, (160, 200), ctr, 2.3)
        return float((img[:, :, 0][m] > .1).mean())

    def picture(self, Vs, red, az, el, ctr):
        c = np.clip(self.col[self.H.F.ravel()] * 1.6, 0, 1); c[red] = (1, 0, 0)
        img, m = render(Vs, self.Fs, c, az, el, (380, 440), ctr, 2.6)
        out = np.full(m.shape + (3,), (40, 44, 52), float); out[m] = img[m] * 255
        return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))


def main():
    a = sys.argv[1:]; sheet = None
    if "--sheet" in a: k = a.index("--sheet"); sheet = a[k + 1]; del a[k:k + 2]
    hero, before, after = a
    cl = next(l.split()[1:] for l in open(os.path.join(MODELS, "clipcheck.txt")) if l.split() and l.split()[0] == hero)
    clips = g.Clips(os.path.join(MODELS, "ubc_anims.glb")); A, B = Model(before, clips), Model(after, clips)
    rows = []; per = {}; cams = np.zeros((2, len(CAMS)))
    for c in [c for c in cl if c in clips.clips]:
        for u in np.linspace(.04, .96, 8):
            Va, ra = A.pose(c, u); Vb, rb = B.pose(c, u); ctr = Va.mean(0)
            for k, (az, el) in enumerate(CAMS):
                x = A.torn_share(Va, ra, az, el, ctr); y = B.torn_share(Vb, rb, az, el, ctr)
                rows.append((y - x, c, round(float(u), 2), az, el, x, y)); per.setdefault(c, []).append((x, y)); cams[:, k] += (x, y)
    for c, v in per.items(): print(f"{c:24s} {100 * np.mean([p[0] for p in v]):5.2f} -> {100 * np.mean([p[1] for p in v]):5.2f} %")
    n = len(rows) / len(CAMS)
    print("cameras " + "  ".join(f"az{az}: {100 * cams[0, k] / n:.2f}->{100 * cams[1, k] / n:.2f}" for k, (az, _) in enumerate(CAMS)))
    print(f"ALL {100 * np.mean([r[5] for r in rows]):.2f} -> {100 * np.mean([r[6] for r in rows]):.2f} %   views worse by >1 point: "
          f"{sum(r[0] > .01 for r in rows)}, better by >1 point: {sum(r[0] < -.01 for r in rows)}, of {len(rows)}")
    if sheet:
        rows.sort(); tiles = []; labels = []
        for d, c, u, az, el, x, y in rows[:3] + rows[-5:]:
            for tag, M, v in (("BEFORE", A, x), ("AFTER", B, y)):
                Vs, red = M.pose(c, u); ctr = (Vs.max(0) + Vs.min(0)) / 2      # each framed on its own body (lying clips)
                tiles.append(M.picture(Vs, red, az, el, ctr)); labels.append(f"{tag} {c} {u} az{az} torn {100 * v:.1f}%")
        w, h = tiles[0].size; out = Image.new("RGB", (w * 4, h * ((len(tiles) + 3) // 4)), (20, 20, 20)); dr = ImageDraw.Draw(out)
        for i, t in enumerate(tiles):
            out.paste(t, ((i % 4) * w, (i // 4) * h)); dr.text(((i % 4) * w + 4, (i // 4) * h + 4), labels[i], fill=(255, 255, 120))
        out.save(sheet, quality=84)


if __name__ == "__main__":
    main()
