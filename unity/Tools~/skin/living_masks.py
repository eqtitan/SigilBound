#!/usr/bin/env python3
# Where the Battle page's paintings move: one 256x256 RGBA mask per painting (Resources/Skin/mode_<name>_live.png; the channels are
# listed in Client/Shaders/SigilLivingArt.shader), and for three of them what lies
# behind the keep or the Titan (mode_<name>_sky.jpg, 512; no lightning either), so clouds and smoke can pass behind. Shapes are in the paintings' own pixels (1024): if a painting changes, redo them.
#   pip install numpy opencv-python-headless
#   python3 living_masks.py [sheet.jpg]     (sheet: every mask over its painting, to look at)
import os, sys
import cv2
import numpy as np

SKIN = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Skin")
N = 1024
Y, X = np.mgrid[0:N, 0:N].astype(np.float32)

def load(n): return cv2.imread(os.path.join(SKIN, f"mode_{n}.jpg"))
def soft(m, r): return cv2.GaussianBlur(m.astype(np.float32), (0, 0), r)
def poly(*pts, blur=0):
    m = np.zeros((N, N), np.uint8); cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    m = m.astype(np.float32) / 255
    return soft(m, blur) if blur else m
def inside(m, px, blur):   # shrunk by px, then softened, so it is 0 at the shape's own edge
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * px + 1, 2 * px + 1))
    return soft(cv2.erode(m, k), blur)
def ramp(v, a, b): return np.clip((v - a) / (b - a), 0, 1)
def blob(x, y, rx, ry): return np.exp(-((X - x) / rx) ** 2 - ((Y - y) / ry) ** 2)
def hsv(img):
    h = cv2.cvtColor(img, cv2.COLOR_BGR2HSV).astype(np.float32); return h[..., 0], h[..., 1] / 255, h[..., 2] / 255
def save(n, r, g, b, a):
    m = np.stack([b, g, r, a], -1).clip(0, 1); out = cv2.resize(m, (256, 256), interpolation=cv2.INTER_AREA)
    cv2.imwrite(os.path.join(SKIN, f"mode_{n}_live.png"), (out * 255 + 0.5).astype(np.uint8), [cv2.IMWRITE_PNG_COMPRESSION, 9]); return m

def plate(n, img, hole, roll, halo=None):   # what lies behind: the hole filled smoothly from its rim, with brushwork from beside it
    f = img.astype(np.float32); keep = (1 - (hole > 0.02)).astype(np.float32); lv = [(f * keep[..., None], keep)]
    while lv[-1][1].shape[0] > 4: lv.append(tuple(cv2.resize(x, None, fx=0.5, fy=0.5, interpolation=cv2.INTER_AREA) for x in lv[-1]))
    fill = lv[-1][0] / np.maximum(lv[-1][1], 1e-4)[..., None]
    for c, k in lv[-2::-1]:
        fill = cv2.resize(fill, (k.shape[1], k.shape[0]), interpolation=cv2.INTER_CUBIC); k = k[..., None]
        fill = np.where(k > 0.02, c / np.maximum(k, 1e-4), fill) * np.minimum(k * 2, 1) + fill * (1 - np.minimum(k * 2, 1))
    fill = soft(fill, 5); src, good = np.roll(f, roll, 1), np.roll(keep, roll, 1); low = soft(good, 16)[..., None]
    detail = (src - cv2.GaussianBlur(src * good[..., None], (0, 0), 16) / np.maximum(low, 0.05)) * soft(cv2.erode(good, np.ones((9, 9))), 3)[..., None]
    k = soft(cv2.dilate((hole > 0.02).astype(np.float32), np.ones((5, 5))), 2.5)[..., None].clip(0, 1)
    out = f * (1 - k) + (fill + detail) * k
    if halo is not None: out *= 1 - halo[..., None]
    cv2.imwrite(os.path.join(SKIN, f"mode_{n}_sky.jpg"), cv2.resize(out.clip(0, 255).astype(np.uint8), (512, 512), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
    done.append((out.clip(0, 255).astype(np.uint8), None))

LEFT = [(0, 445), (35, 447), (90, 435), (150, 455), (190, 478), (255, 465), (340, 485), (366, 490), (370, 393), (412, 391), (428, 391), (430, 345)]
RIGHT = [(620, 410), (650, 410), (652, 480), (668, 490), (770, 466), (848, 483), (920, 447), (N, 460), (N, 0), (0, 0)]
KEEP = [(438, 308), (449, 345), (464, 345), (459, 235), (468, 204), (477, 235), (503, 226), (513, 184), (524, 220), (546, 235), (554, 207), (563, 235), (560, 342), (577, 348), (575, 326), (621, 324)]
RUIN = [(438, 322), (449, 345), (466, 345), (460, 240), (467, 206), (476, 235), (500, 228), (522, 245), (526, 262), (555, 256), (556, 338), (590, 346), (610, 336), (620, 345)]

def mist(img):   # the pale banks round the hill's foot, by their own brightness, never over the hill, the post or the path
    _, s, v = hsv(cv2.GaussianBlur(img, (0, 0), 5))
    band = ramp(Y, 520, 570) * (1 - ramp(Y, 660, 705))
    hill = poly((365, 490), (650, 480), (775, 610), (640, 640), (600, 700), (450, 720), (430, 600), (270, 580), blur=9)
    post = poly((335, 570), (440, 570), (440, 850), (335, 850), blur=9)
    return soft(ramp(v, 0.22, 0.40), 6) * band * (1 - 0.9 * hill) * (1 - post)

def keep(n, tower):
    img = load(n); h, s, v = hsv(img)
    sky = inside(poly(*LEFT, *tower, *RIGHT), 7, 5) * (1 - 0.9 * ramp(Y, 330, 445))
    lamp = blob(415, 652, 17, 26)
    if n == "campaign": lit = ((h > 8) & (h < 32) & (s > 0.45) & (v > 0.5)).astype(np.float32)
    else: lit = ((h > 128) & (h < 160) & (s > 0.35) & (v > 0.55)).astype(np.float32)
    walls = poly(*[(x, y) for x, y in LEFT[8:]], *tower, (620, 410), (650, 410), (650, 490), (366, 492))
    glow = np.maximum(lamp, soft(lit * inside(walls, 2, 1), 2) * 1.3)
    if n == "hard":
        road = poly((470, 760), (640, 760), (760, 1024), (400, 1024), blur=12)
        glow = np.maximum(glow, soft(((h > 125) & (h < 160) & (s > 0.36) & (v > 0.45)).astype(np.float32) * road, 2.5) * 1.4)
    return img, sky, mist(img), glow

done = []
img, sky, fog, glow = keep("campaign", KEEP); plate("campaign", img, 1 - inside(poly(*LEFT, *KEEP, *RIGHT), 3, 0.5), 300); done.append((img, save("campaign", sky, fog, glow, sky * 0 + 1)))

img, sky, fog, glow = keep("hard", RUIN)
zone = poly((520, 180), (640, 175), (690, 370), (600, 350), (560, 345), (530, 262), blur=4)
f = img.astype(np.float32); edge = f.mean(-1) - cv2.GaussianBlur(f, (0, 0), 9).mean(-1)
bolt = ((edge > 13) & (zone > 0.5) & (X > 527) & (Y > 186) & ((Y > 222) | (X > 592)) & ((X < 640) | (Y > 272))).astype(np.uint8)
parts, lab, st, _ = cv2.connectedComponentsWithStats(bolt, connectivity=8)
for i in range(1, parts):
    if st[i, 4] < 14: bolt[lab == i] = 0
hole = cv2.dilate(bolt, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (13, 13)))
plate("hard", img, np.maximum(hole, 1 - inside(poly(*LEFT, *RUIN, *RIGHT), 3, 0.5)), -190, blob(600, 270, 60, 95) * 0.2)   # the glow round the bolt goes with it
done.append((img, save("hard", sky, fog, glow, soft(hole, 4) * inside(poly(*LEFT, *RUIN, *RIGHT), 1, 1.5))))

img = load("dungeons"); h, s, v = hsv(img)
door = poly((512, 275), (545, 275), (590, 305), (612, 340), (565, 328), (563, 690), (512, 690))
warm = ramp(cv2.GaussianBlur(img, (0, 0), 3).astype(np.float32)[..., 2] - cv2.GaussianBlur(img, (0, 0), 3).astype(np.float32)[..., 0], 20, 110)
light = soft(warm, 3) * (1 - 0.8 * soft(door, 3)) * poly((290, 170), (735, 170), (760, 720), (900, 1024), (250, 1024), (300, 720), blur=40)
fog = (poly((90, 590), (290, 610), (290, 720), (90, 720), blur=22) + poly((740, 590), (900, 590), (900, 720), (740, 720), blur=22))
done.append((img, save("dungeons", inside(door, 4, 4), poly((512, 600), (540, 585), (563, 592), (563, 690), (512, 690), blur=3), light, fog)))

img = load("arena"); h, s, v = hsv(img)
shaft = poly((365, 20), (425, 0), (640, 470), (650, 660), (370, 660), (345, 420), blur=26) * (1 - 0.6 * ramp(Y, 420, 680)) * ramp(Y, -40, 90)
arch = poly((318, 190), (335, 90), (380, 30), (430, 0), (590, 0), (665, 60), (700, 170), (700, 700), (318, 700), blur=6)
flags = np.zeros((N, N), np.float32)
for x0, x1 in ((252, 326), (698, 772)):
    flags = np.maximum(flags, poly((x0, 190), (x1, 190), (x1 + 4, 545), ((x0 + x1) // 2, 570), (x0 - 4, 545), blur=7))
sand = poly((265, 700), (330, 672), (510, 660), (690, 672), (757, 700), (690, 735), (510, 746), (330, 735), blur=10)
blade = poly((498, 490), (526, 490), (523, 688), (501, 688), blur=1.5)
done.append((img, save("arena", shaft * arch, flags * ramp(Y, 200, 520), sand, blade)))

img = load("titan"); f = cv2.GaussianBlur(img, (0, 0), 1.5).astype(np.float32); h, s, v = hsv(img)
half = [(512, 132), (540, 180), (585, 185), (640, 215), (680, 200), (672, 262), (715, 300), (780, 275), (770, 350), (768, 450), (808, 478), (806, 600), (830, 740), (822, 905), (650, 945), (560, 895), (555, 790), (545, 700), (512, 684)]
body = np.maximum(poly(*half, (512, 132)), poly(*[(1024 - x, y) for x, y in half]))
body = np.maximum(body, poly((468, 210), (556, 210), (556, 684), (468, 684)))
back = inside(1 - body, 10, 8); smoke = back * (1 - ramp(Y, 740, 830))
lava = ramp(f[..., 2] - 1.25 * f[..., 0], 95, 190) * soft(body, 2)
fire = blob(512, 760, 60, 90) * (1 - body)
plate("titan", img, 1 - inside(1 - body, 16, 0.5), 330)
done.append((img, save("titan", smoke, body * 0, np.maximum(soft(lava, 1.5) * 1.1, fire * 0.6), back)))

if len(sys.argv) > 1:
    rows = []
    for img, m in done:
        g = (img * 0.35).astype(np.float32)
        def over(c): o = g.copy(); o[..., 1] += c * 170; return cv2.resize(o.clip(0, 255).astype(np.uint8), (384, 384))
        rows.append(np.hstack([cv2.resize(img, (384, 384))] + ([over(m[..., i]) for i in (2, 1, 0, 3)] if m is not None else [np.zeros((384, 384, 3), np.uint8)] * 4)))
    cv2.imwrite(sys.argv[1], np.vstack(rows))
