"""Paints Bastian's face after portrait_bastian.jpg on the three pieces face_chart.py made for his head (front and both sides):
heavy shadowed eyes, frown creases, cheek folds, a hard downturned mouth, stubble and a jagged fringe. Every stroke is placed in
metres on the head, so front and side pieces agree where they meet.

    py bastian_paint.py HERO.glb ALBEDO_IN ALBEDO_OUT"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
glb, src, dst = sys.argv[1:4]; h = G.Hero(glb); F, V, U = h.F, h.V.astype(float), h.UV.astype(float).copy(); alb = np.asarray(Image.open(src).convert("RGB")).astype(float); H, W = alb.shape[:2]; TOP = 1346
# the mouth: faces behind the lips go to one dark spot of their own, and the front faces that missed the front piece join it (face_chart.py's frame)
lipz = lambda ax: np.interp(ax, [0, .008, .018, .0255, .0355], [.0912, .0894, .0863, .0819, .0775]); av = np.abs(V[:, 0]); box = (av < .040) & (V[:, 1] > 1.6165) & (V[:, 1] < 1.6285) & (V[:, 2] > .06) | (np.abs(av - .0319) < .0004) & (np.abs(V[:, 1] - 1.6060) < .0004) & (np.abs(V[:, 2] - .0699) < .0006)
deep = box & (V[:, 2] < lipz(av) - .0012); hd = ((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5; ins = deep[F].any(1) & box[F].all(1) & hd[F].all(1)
iv = np.where(ins)[0]; use = np.bincount(F[~ins].ravel(), minlength=len(V)) == 0; print(len(iv), "faces inside the mouth,", (~use[np.unique(F[ins])]).sum(), "shared points left as they are"); q0 = np.unique(F[ins]); q0 = q0[use[q0]]; DARK = (560, 1180); U[q0] = [DARK[0] / W, DARK[1] / H]
# the inner ear: faces painted from single dots of other parts share one spot; and the black dot under his fringe joins the hair beside it
EAR = (640, 1180); px = U * [W, H]; e1, e2 = px[F[:, 1]] - px[F[:, 0]], px[F[:, 2]] - px[F[:, 0]]; dot = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) < 6
P3 = np.stack([np.abs(V[F][..., 0]), V[F][..., 1], V[F][..., 2]], -1)
inner = dot & hd[F].all(1) & (P3 > [.069, 1.6745, -.0130]).all((1, 2)) & (P3 < [.0840, 1.6945, .0065]).all((1, 2)); q1 = np.unique(F[inner]); q1 = q1[np.bincount(F[~inner].ravel(), minlength=len(V))[q1] == 0]; U[q1] = [EAR[0] / W, EAR[1] / H]
fr = (np.abs(px - [246, 357]) < 1.5).all(1); ff = fr[F].all(1) & (V[F][..., 1] > 1.75).all(1) & (V[F][..., 2] > .06).all(1); fr = np.zeros(len(V), bool); fr[F[ff]] = True; fr[F[~ff]] = False; U[fr] = [746 / W, 715 / H]; nn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); lo_ = (nn[:, 1] < 0) & (np.abs(V[F][..., 0]) < .031).all(1) & (V[F][..., 1] > 1.762).all(1) & (V[F][..., 1] < 1.777).all(1) & (V[F][..., 2] > .066).all(1); lip_ = np.unique(F[lo_]); lip_ = lip_[np.bincount(F[~lo_].ravel(), minlength=len(V))[lip_] == 0]; print(lo_.sum(), "faces under the edge of his hair,", len(lip_), "points lit like the hair")
print(inner.sum(), "inner ear faces,", fr.sum(), "fringe points")
n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); miss = np.where((av[F] < .045).all(1) & (V[F][..., 1] > 1.598).all(1) & (V[F][..., 1] < 1.642).all(1) & (V[F][..., 2] > .07).all(1) & (n[:, 2] > .4 * np.linalg.norm(n, axis=1)) & (U[F][..., 1] * H < TOP).all(1) & ~ins)[0]; cnt = np.bincount(F.ravel(), minlength=len(V)); print("front faces to bring in", len(miss))
for i in miss:
    if (cnt[F[i]] == np.bincount(F[miss].ravel(), minlength=len(V))[F[i]]).all(): U[F[i]] = np.c_[(8 + V[F[i], 0] / .00055 + 200) / W, (1352 + 214 - (V[F[i], 1] - 1.686) / .00055) / H]
j_, b_ = G.load(glb); b_ = bytearray(b_); G.write_acc(b_, j_, j_["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_0"], U); A_ = j_["meshes"][0]["primitives"][0]["attributes"]["NORMAL"]; N_ = G.acc(j_, b_, A_).astype(float).copy(); N_[q0] = [0, 0, 1]; N_[fr] = [0, .55, .835]; N_[lip_] = [0, .55, .835]; G.write_acc(b_, j_, A_, N_); G.save(glb, j_, b_)      # one light for the whole inside, or its faces show as slivers
pos = np.zeros((H, W, 3)); hit = np.zeros((H, W), bool); q = U * [W, H]
k = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel()[F]; cc = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[k[:, 0], k[:, 1]], np.r_[k[:, 1], k[:, 2]])), (k.max() + 1,) * 2), False)[1][k[:, 0]]
hw = (np.isin(h.J, [h.jnames.index("Head"), h.jnames.index("neck_01")]) * h.W).sum(1); new = (q[F][..., 1] > TOP).all(1); skin = (cc == np.bincount(cc[(hw > .5)[F].all(1)]).argmax()) & (hw[F] > .02).any(1); print("skin faces", skin.sum(), "of them still on old pieces", (skin & ~new).sum())
new = (U[F][..., 1] * H > TOP).all(1); q = U * [W, H]
for t in F[(skin | new) & ~ins]:                                                              # where on the head every texel lies; the old pieces are painted by the same rule
    A, B, D = q[t]; lo, hi = np.floor(q[t].min(0)).astype(int) - 1, np.ceil(q[t].max(0)).astype(int) + 2; X, Y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], min(hi[1], H))); x, y = X + .5, Y + .5
    den = (B[1] - D[1]) * (A[0] - D[0]) + (D[0] - B[0]) * (A[1] - D[1])
    if abs(den) < 1e-9: continue
    l1 = ((B[1] - D[1]) * (x - D[0]) + (D[0] - B[0]) * (y - D[1])) / den; l2 = ((D[1] - A[1]) * (x - D[0]) + (A[0] - D[0]) * (y - D[1])) / den; l = np.stack([l1, l2, 1 - l1 - l2], -1); m = l.min(-1) > -.02
    pos[Y[m], X[m]] = l[m] @ V[t]; hit[Y[m], X[m]] = True
x, y, z = pos[hit].T; ax = np.abs(x); ss = lambda a, b, v: (lambda q: q * q * (3 - 2 * q))(np.clip((v - a) / (b - a), 0, 1)); front = ss(.005, .035, z)
ell = lambda cx, cy, rx, ry, p=2: np.exp(-(np.abs((ax - cx) / rx) ** p + np.abs((y - cy) / ry) ** p))
def stroke(pts, r0, r1=None):                                                         # a soft line through points, tapering from r0 to r1; both sides of the face
    r1 = r0 if r1 is None else r1; P = np.array(pts, float); best = np.zeros(len(x)); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; L /= L[-1]
    for i in range(len(P) - 1):
        d = P[i + 1] - P[i]; t = np.clip(((ax - P[i, 0]) * d[0] + (y - P[i, 1]) * d[1]) / (d @ d), 0, 1); r = r0 + (r1 - r0) * (L[i] + t * (L[i + 1] - L[i])); best = np.maximum(best, np.exp(-(((ax - P[i, 0] - t * d[0]) ** 2 + (y - P[i, 1] - t * d[1]) ** 2) / r ** 2)))
    return best
dk = np.zeros(len(x)); lt = np.zeros(len(x))                                          # darkness and light, added up in log space
def D(v, s): global dk; dk = dk + s * v * front
def Lt(v, s): global lt; lt = lt + s * v * front
# eyes: deep sockets, darkest at the nose; heavy bags
D(ell(.034, 1.7015, .027, .0125), .50); D(ell(.017, 1.7010, .011, .012), .55); D(stroke([(.016, 1.690), (.030, 1.6845), (.047, 1.6885)], .0022), .42); Lt(stroke([(.020, 1.6805), (.034, 1.6785), (.050, 1.683)], .0032), .14)
# scowl: two creases over the nose, a fold across its root, two lines on the forehead
D(stroke([(.0055, 1.704), (.0065, 1.714), (.0050, 1.724)], .0021, .0013), .62); D(stroke([(0, 1.7005), (.009, 1.6985)], .0013), .45); D(stroke([(.010, 1.722), (.024, 1.729), (.045, 1.733)], .0034, .0024), .22); D(stroke([(0, 1.737), (.020, 1.739), (.042, 1.744)], .0030), .15); Lt(ell(.022, 1.7345, .020, .0035), .10)
# nose: light ridge, dark side planes, wings, nostrils
Lt(ell(0, 1.679, .0060, .020), .20); Lt(ell(0, 1.6585, .0085, .0060), .20); D(stroke([(.012, 1.694), (.0125, 1.676), (.016, 1.664)], .0042), .36); D(stroke([(.0205, 1.664), (.0275, 1.657), (.0245, 1.649)], .0016), .60); D(ell(.0105, 1.6495, .0062, .0026), 1.15); D(ell(0, 1.6455, .021, .0040), .45)
# folds from the nose to below the mouth, hollow cheeks under hard cheekbones
D(stroke([(.0265, 1.659), (.0365, 1.645), (.0435, 1.627), (.0440, 1.613)], .0042, .0030), .52); Lt(stroke([(.034, 1.6565), (.0435, 1.644), (.0490, 1.628)], .0042), .13); D(stroke([(.080, 1.668), (.064, 1.652), (.055, 1.632)], .0120, .0090), .25); Lt(stroke([(.040, 1.6735), (.060, 1.6790), (.076, 1.6860)], .0055), .20)
# mouth: a hard dark line, corners down; heavy lower lip with a shadow under it
D(stroke([(0, 1.6222), (.017, 1.6232), (.0255, 1.6208), (.0355, 1.6188)], .0014, .0018), 1.25); D(stroke([(.0345, 1.6190), (.0395, 1.6120)], .0022, .0012), .60); D(ell(.0, 1.6272, .021, .0032), .24); D(ell(0, 1.6360, .0045, .0065), .16); Lt(ell(0, 1.6168, .018, .0026), .14); D(ell(0, 1.6090, .021, .0036), .46)
# the hollow of the ear, and the neck in the shade of the jaw
earhole = np.exp(-(((ax - .099) / .0085) ** 2 + ((y - 1.683) / .017) ** 2)); dk = dk + .55 * earhole * (ax > .083); under = ss(1.588, 1.570, y); dk = dk + .20 * under
# chin and jaw
Lt(ell(.010, 1.5980, .011, .0075), .16); D(stroke([(0, 1.605), (0, 1.590)], .0020, .0014), .26); D(ss(1.592, 1.576, y), .16)
rng = np.random.default_rng(7); g = lambda s: (lambda n: n / n.std())(ndimage.gaussian_filter(rng.normal(size=(H, W)), s))[hit]
jaw = ss(1.560, 1.578, y) * ss(1.657, 1.640, y + .010 * np.clip((ax - .03) / .05, 0, 1.4) * -1) * ss(-.045, -.015, z); lip = np.clip(1 - ell(0, 1.6212, .029, .0066, 4), 0, 1); beard = jaw * lip * (.85 + .15 * np.clip(g(3), -1, 1))
ear = ss(.0860, .0905, ax) * ss(1.640, 1.650, y); side = 1 - front
base = np.array([134., 98., 97.]) + np.outer(ell(0, 1.66, .06, .02), [3, -2, -1]); lum = np.exp(lt - dk - .11 * beard - .10 * side); col = base * lum[:, None]
shade = np.clip(1 - np.exp(-dk), 0, 1)[:, None]; col = col * (1 - .22 * shade * [0, .6, .25]); gr = col.mean(1, keepdims=True); col += (gr * [.93, .98, 1.05] - col) * (.26 * beard)[:, None]      # shadows warm, stubble blue-grey
col *= (1 + .030 * g(.7) + .035 * g(5) * front)[:, None]; col *= (1 - .07 * beard * np.clip(g(.8), 0, 2))[:, None]
# the lip itself
lp = ell(0, 1.6208, .028, .0052, 4) * front; col = col * (1 - .10 * lp[:, None] * [0, 1, .7])
# fringe: hair locks painted down over the forehead, swept to his left, and the temples closed
u = x / .0125 + .35 * np.sin(x * 190) + (y - 1.75) * 34; f = u - np.floor(u); lock = np.floor(u).astype(int); length = np.array([.0165, .0090, .0190, .0120, .0215, .0080, .0150, .0110])[lock % 8]
tip = np.minimum(f / .72, (1 - f) / .28); line = 1.7615 - length * tip + .0045 * np.cos(np.clip(x / .06, -1.5, 1.5) * 2.2) - .030 * ss(.050, .078, ax); hair = ss(-.0006, .0006, y - line) * ss(-.02, .0, z) * (1 - ear)
D0 = ss(-.0075, 0, y - line) * (1 - hair) * front * .30; col *= np.exp(-D0)[:, None]; strand = 1 + .30 * np.sin((x + .35 * (y - 1.75)) * 2600 + 2 * g(3)) * .5
col = col + (np.array([30., 29., 30.]) * strand[:, None] * (1 + .10 * g(1))[:, None] - col) * hair[:, None]
out = np.zeros((H, W, 3)); out[hit] = col; ii = ndimage.distance_transform_edt(~hit, return_distances=False, return_indices=True); alb[TOP:] = out[ii[0], ii[1]][TOP:]; low = hit & (np.arange(H)[:, None] < TOP); alb[low] = out[low]
full = Image.new('L', (W, H), 0); d = ImageDraw.Draw(full); [d.polygon([tuple(p) for p in q[t]], fill=255, outline=255) for t in F[~(skin | new)]]; near = ndimage.binary_dilation(low, iterations=5) & ~hit & (np.asarray(full) == 0); near[TOP:] = False; alb[near] = out[ii[0], ii[1]][near]      # and a gutter of its own colour
alb[DARK[1] - 10:DARK[1] + 10, DARK[0] - 10:DARK[0] + 10] = (27, 13, 13); alb[EAR[1] - 10:EAR[1] + 10, EAR[0] - 10:EAR[0] + 10] = alb[1568:1578, 510:515].mean((0, 1)) * .78
# his eyes sit in the shade of the brow: the two eyeball patches of bastian_eyes.py darken toward the top
yy, xx = np.mgrid[1040:1128, 304:488]; alb[1040:1128, 304:488] *= (.80 - .34 * np.clip((1088 - yy) / 14, 0, 1))[..., None]
Image.fromarray(alb.clip(0, 255).round().astype(np.uint8)).save(dst, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1"); print("painted", hit.sum(), "texels")
