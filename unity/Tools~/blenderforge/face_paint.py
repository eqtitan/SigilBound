"""Paint on a hero's face by place on the face, not by texture chip (round 3, real build cf01315b: Ansel's smeared, off-centre
mouth with a texture seam through it; Dorian's red and blue patches on temple and cheek).

    py face_paint.py ansel|dorian HERO.glb ALBEDO_IN ALBEDO_OUT

Every texel of the head's outer piece gets its rest-pose position; the paint is a function of that position, so it runs
straight across seams, and the gutter round the chips is refilled. Run once, on the albedo from before (git show)."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.spatial import cKDTree
who, glb, src, dst = sys.argv[1:5]
h = G.Hero(glb); V, F = h.V.astype(float), h.F; im = np.asarray(Image.open(src).convert("RGB")).astype(np.float32); H, W = im.shape[:2]; uv = h.UV * [W, H]
BOX = {"ansel": ((-0.075, 1.625, 0.0), (0.075, 1.80, 0.14)), "dorian": ((-0.125, 1.60, -0.03), (0.125, 1.815, 0.19))}[who]
c = V[F].mean(1); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
fi = (c > BOX[0]).all(1) & (c < BOX[1]).all(1)
if who == "dorian":                                                               # the head only: his coat's collar is a piece of its own, or lies low and behind
    lbf = im[np.clip(uv[F].mean(1)[:, 1].astype(int), 0, H - 1), np.clip(uv[F].mean(1)[:, 0].astype(int), 0, W - 1)]
    fi &= ~((lbf[:, 2] > lbf[:, 0] * 1.12) & (c[:, 1] < 1.70)) & ~((c[:, 1] < 1.67) & (c[:, 2] < 0.04))
fi = np.where(fi)[0]
ty, tx, tp = [], [], []
for t in fi:
    c3 = uv[F[t]]; lo = np.maximum(np.floor(c3.min(0)).astype(int) - 1, 0); hi = np.minimum(np.ceil(c3.max(0)).astype(int) + 2, [W, H]); T = np.c_[c3, np.ones(3)]
    if (hi <= lo).any() or abs(np.linalg.det(T)) < 1e-9: continue
    m = Image.new("L", tuple(int(v) for v in hi - lo), 0); ImageDraw.Draw(m).polygon([tuple(v) for v in c3 - lo], fill=255)
    y, x = np.where(np.asarray(m) > 0); y = y + lo[1]; x = x + lo[0]
    ty.append(y); tx.append(x); tp.append(np.clip(np.c_[x + .5, y + .5, np.ones(len(x))] @ np.linalg.inv(T), 0, 1) @ V[F[t]])
ty, tx, tp = map(np.concatenate, (ty, tx, tp)); col = im[ty, tx].copy(); L = lambda q: q @ [0.2126, 0.7152, 0.0722]
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def lowpass(sel, sig, k=300, step=3, use=None):                                    # mean colour round each texel, by distance on the face
    s = np.where(use if use is not None else np.ones(len(tp), bool))[0][::step]; d, i = cKDTree(tp[s]).query(tp[sel], k=k)
    w = np.exp(-0.5 * (d / sig) ** 2) + 1e-9; return (col[s][i] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
if who == "ansel":
    CX, MY, HW = -0.0050, 1.6760, 0.0225
    r = np.hypot((tp[:, 0] - CX) / 0.036, (tp[:, 1] - 1.6705) / np.where(tp[:, 1] > 1.6705, 0.0255, 0.0300)); sel = np.where((r < 1) & (tp[:, 2] > 0.055))[0]
    p = tp[sel]; w = (1 - sm(0.72, 1.0, r[sel]))[:, None]; base = lowpass(sel, 0.007, k=1500, step=12)
    mean = np.median(base, 0); base = mean + (base - mean) * 0.6
    out = col[sel] * (1 - w) + base * w
    u = (p[:, 0] - CX) / HW; q = np.clip(1 - u * u, 0, 1)
    line = MY - 0.0010 * u * u + 0.0006 * np.exp(-(u / 0.18) ** 2) * -1
    up = 0.0040 * q ** 0.75 * (1 - 0.22 * np.exp(-(u / 0.16) ** 2)); dn = 0.0054 * q ** 0.65; dy = p[:, 1] - line; aa = 0.0007
    mu = sm(-aa, aa, dy) * (1 - sm(up - aa, up + aa, dy)) * (np.abs(u) < 1); ml = sm(-aa, aa, -dy) * (1 - sm(dn - aa, dn + aa, -dy)) * (np.abs(u) < 1)
    out = out * (1 - mu[:, None] * 0.9) + base * [0.80, 0.64, 0.62] * mu[:, None] * 0.9
    hl = np.exp(-((-dy - dn * 0.45) / 0.0014) ** 2) * q                              # light on the lower lip
    out = out * (1 - ml[:, None] * 0.9) + base * [0.95, 0.76, 0.72] * (1 + 0.10 * hl[:, None]) * ml[:, None] * 0.9
    ln = np.exp(-(dy / 0.00085) ** 2) * (1 - sm(0.92, 1.12, np.abs(u))); out *= 1 - 0.62 * ln[:, None]
    sh = np.exp(-((-dy - dn - 0.0024) / 0.0018) ** 2) * q * (np.abs(u) < 1); out *= 1 - 0.13 * sh[:, None]
    ph = np.exp(-((p[:, 0] - CX) / 0.0024) ** 2) * sm(0.004, 0.007, dy) * (1 - sm(0.014, 0.018, dy)); out *= 1 - 0.07 * ph[:, None]
    done_i = sel; new = out
else:
    lum = L(col); x, y, z = tp.T
    side = np.maximum(1 - sm(-0.018, 0.004, x), sm(0.080, 0.092, x))                 # both sides; the nose, eyes and moustache are between
    side *= 1 - sm(1.795, 1.812, y); sel = np.where(side > 0.01)[0]; w = side[sel][:, None]
    clean = (x > 0.005) & (x < 0.055) & (y > 1.735) & (y < 1.765); skin = np.median(col[clean], 0); skin = skin / L(skin)
    base = lowpass(sel, 0.0045, k=500, step=2); lb = L(base); l0 = lum[sel]
    lnew = lb + (l0 - lb) * 0.55                                                    # blotches flattened, stubble and pores kept
    t = sm(55, 125, lb)[:, None]; dark = np.array([1.16, 0.98, 0.80]); dark = dark / L(dark)
    new = np.clip(lnew[:, None] * (dark * (1 - t) + skin * t), 0, 255); new = col[sel] * (1 - w) + new * w; done_i = sel
    print("skin tone", (skin * 100).round(), "texels", len(sel))
im[ty[done_i], tx[done_i]] = new
done = np.zeros((H, W), bool); done[ty[done_i], tx[done_i]] = True; cov = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cov)
for t in F: dr.polygon([tuple(v) for v in uv[t]], fill=255)
d, (iy, ix) = ndimage.distance_transform_edt(~done, return_indices=True); g = ((np.asarray(cov) == 0) & (d <= 5)) | (ndimage.binary_closing(done, np.ones((3, 3)), iterations=2) & ~done);   # the second: single texels between two faces
im[g] = im[iy[g], ix[g]]
Image.fromarray(im.round().clip(0, 255).astype(np.uint8)).save(dst, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
print(who, len(done_i), "texels painted")
