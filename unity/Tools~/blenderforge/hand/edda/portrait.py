"""Edda's roster portrait from the owner's concept pictures: python portrait.py PICTURES_DIR OUT.jpg [MACE: x y degrees scale]
The three-quarter full-body picture and the mace picture are cut from their plain grey ground and set over a pyre of pale gold light."""
import sys, numpy as np, cv2
D, OUT = sys.argv[1:3]
W, H, S = 384, 512, 2

def cut(path, rect):
    im = cv2.imread(path); m = np.full(im.shape[:2], cv2.GC_BGD, np.uint8)
    x, y, w, h = rect; roi = im[y:y + h, x:x + w].astype(np.int16)
    bg = np.median(np.concatenate([im[:20].reshape(-1, 3), im[:, :20].reshape(-1, 3)]), 0)
    d = np.abs(roi - bg).max(2); chroma = roi.max(2) - roi.min(2)
    m[y:y + h, x:x + w] = np.where((d > 60) | (chroma > 40), cv2.GC_FGD, np.where(d > 22, cv2.GC_PR_FGD, cv2.GC_PR_BGD))
    cv2.grabCut(im, m, None, np.zeros((1, 65)), np.zeros((1, 65)), 4, cv2.GC_INIT_WITH_MASK)
    a = ((m == 1) | (m == 3)).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(a); a = (lab == 1 + st[1:, 4].argmax()).astype(np.uint8) * 255
    a = cv2.erode(a, np.ones((3, 3), np.uint8)); return im, cv2.GaussianBlur(a, (0, 0), .9)

def put(dst, im, a, M, gain=1., tint=(1, 1, 1)):
    i = cv2.warpAffine(im, M, (W * S, H * S), flags=cv2.INTER_AREA if M[0, 0] < 1 else cv2.INTER_CUBIC).astype(np.float32)
    k = cv2.warpAffine(a, M, (W * S, H * S), flags=cv2.INTER_LINEAR).astype(np.float32)[..., None] / 255
    i = 255 * (np.clip(i / 255, 0, 1) ** 1.22) * gain * np.array(tint, np.float32)
    # warm rim: the pyre behind her catches her edges
    e = np.clip(k - cv2.GaussianBlur(np.roll(k[..., 0], (5, 0), (0, 1)), (0, 0), 7)[..., None], 0, 1)
    i += e * np.array([110, 200, 255], np.float32) * 1.1
    return dst * (1 - k) + np.clip(i, 0, 255) * k

yy, xx = np.mgrid[0:H * S, 0:W * S].astype(np.float32); r = np.random.default_rng(7)
g = np.exp(-(((xx - W * S * .5) / 330) ** 2 + ((yy - H * S * .62) / 460) ** 2))
n = sum(cv2.resize(r.random((6 * 2 ** o, 4 * 2 ** o), np.float32), (W * S, H * S), interpolation=cv2.INTER_CUBIC) / 2 ** o for o in range(5)) / 1.94
f = np.clip(g * (.45 + 1.1 * n), 0, 1.2)[..., None]
bg = np.array([16, 20, 30], np.float32) * (1 - f) + np.array([58, 142, 206], np.float32) * f + np.array([150, 150, 90], np.float32) * np.clip(f - .75, 0, 1)
sparks = np.zeros((H * S, W * S), np.float32)
for _ in range(90):
    x, y = r.uniform(0, W * S), H * S * r.uniform(0, 1) ; s = r.uniform(1, 3.2)
    cv2.line(sparks, (int(x), int(y)), (int(x + r.uniform(-6, 6)), int(y - s * 5)), float(r.uniform(.4, 1)), int(s))
glow = cv2.GaussianBlur(sparks, (0, 0), 6) * 2 + sparks
out = bg + glow[..., None] * np.array([120, 215, 255], np.float32)

mx, my, deg, ms = [float(v) for v in sys.argv[3:7]] if len(sys.argv) > 6 else (190, 262, 37, .52)
im, a = cut(D + '/15_weapon_mace_side.png', (5, 5, cv2.imread(D + '/15_weapon_mace_side.png').shape[1] - 10, cv2.imread(D + '/15_weapon_mace_side.png').shape[0] - 10))
M = cv2.getRotationMatrix2D((im.shape[1] / 2, im.shape[0] / 2), deg, ms * S); M[:, 2] += np.array([mx * S - im.shape[1] / 2, my * S - im.shape[0] / 2])
out = put(out, im, a, M, .8)
im, a = cut(D + '/05_full_3q_front.png', (60, 30, 744, 900))
k = .83 * S; out = put(out, im, a, np.float32([[k, 0, W * S * .5 - 452 * k], [0, k, 26 * S - 58 * k]]))
v = 1 - .45 * np.clip((yy / (H * S) - .72) / .28, 0, 1)
out = np.clip(out * v[..., None], 0, 255).astype(np.uint8)
cv2.imwrite(OUT, cv2.resize(out, (W, H), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 88])
