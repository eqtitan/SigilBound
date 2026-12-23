"""Shape the base head to a portrait: marked points on the picture, the same points on the mesh, one camera.

    fit(parts, dom, CARD, ...) -> (parts with moved vertices, camera)

1. the camera (turn, nod, tilt, size, place) that best explains the picture with the head as it is; 2. the smallest move of the
points, the SAME on both sides of the face, that puts them on the picture; 3. a smooth field carries every other vertex along
(skull, ears and neck stay). Outline rows (jaw, cheek) pull the edge of the face the same way. Repeated, because each step helps
the next. Coordinates: x her left, y up, z front, metres, the base body's own T-pose.
"""
import math, numpy as np
from scipy.optimize import least_squares
from scipy.interpolate import RBFInterpolator
# where the marked points sit on the CC0 base head (x, y; the front-most vertex near there is taken). x > 0 = her left, mirrored for her right
BASE = dict(eye_in=(.0185, 1.6535), eye_out=(.0500, 1.6545), lid_up=(.0340, 1.6605), lid_low=(.0340, 1.6488), ala=(.0183, 1.6150), nose=(0, 1.6168), nose_base=(0, 1.6046), bridge=(0, 1.6542),
            mouth=(.0280, 1.5845), cupid=(0, 1.5920), lipline=(0, 1.5848), lip_low=(0, 1.5752), chin=(0, 1.5443), chin_side=(.0170, 1.5480))
BROW = dict(brow_in=(.0125, 1.6750), brow_peak=(.0470, 1.6830), brow_out=(.0610, 1.6745))
ANCHOR = [(0, 1.76, 0), (0, 1.735, .07), (.045, 1.735, .05), (.075, 1.70, .01), (.076, 1.67, .0), (.08, 1.65, -.03), (.072, 1.62, -.02), (0, 1.70, -.11), (.06, 1.62, -.09), (0, 1.53, .03), (.04, 1.52, .0), (0, 1.50, -.09), (.05, 1.50, -.04), (0, 1.60, -.10)]

def rot(yaw, pitch, roll):
    cy, sy, cp, sp, cr, sr = math.cos(yaw), math.sin(yaw), math.cos(pitch), math.sin(pitch), math.cos(roll), math.sin(roll)
    return np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]]) @ np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
def project(cam, P): Q = P @ rot(*cam[:3]).T; return np.c_[cam[3] * Q[:, 0] + cam[4], -cam[3] * Q[:, 1] + cam[5]]

def lids(parts, dom, gap=.0007):
    """the eyeballs stay where they are; skin and lashes in front of a ball are pushed out until they lie on it"""
    for sd in (1, -1):
        e = parts[1]["V"]; e = e[e[:, 0] * sd > 0]; c = least_squares(lambda q: np.linalg.norm(e - q[:3], axis=1) - q[3], [*e.mean(0), .016]).x
        for i, g2 in ((2, gap), (0, gap)):
            X = parts[i]["V"]; m = np.where(np.linalg.norm(X - c[:3], axis=1) < .030)[0]; m = m[(X[m, 2] > c[2] + .15 * c[3]) & ((dom[m] == "Head") if i == 2 else True)]; d = X[m] - c[:3]; r = np.linalg.norm(d, axis=1); k = r < c[3] + g2; X[m[k]] = c[:3] + d[k] * ((c[3] + g2) / r[k])[:, None]

def fit(parts, dom, card, rows=(), rounds=2, soft=(.0026, .0030, .0016), px=1.1, log=print):
    """card: {name: (x, y)} with _l (her left) / _r on paired points; rows: (y, x, side) outline of the face, side +1 = right edge of the picture"""
    V0 = [p["V"].copy() for p in parts]; body, brow = parts[2]["V"], parts[0]["V"]; ids = {}
    for tab, src in ((BASE, 2), (BROW, 0)):
        for n, (x, y) in tab.items():
            for sd in ((1, -1) if x else (1,)):
                W = parts[src]["V"]; ok = np.where((np.hypot(W[:, 0] - sd * x, W[:, 1] - y) < .0035) & (W[:, 2] > .03) & (W[:, 1] > 1.53))[0]
                if not len(ok): ok = np.array([np.argmin(np.hypot(W[:, 0] - sd * x, W[:, 1] - y) + 9 * (W[:, 2] < .03))])
                d = np.hypot(W[ok, 0] - sd * x, W[ok, 1] - y) - .15 * W[ok, 2]; ids[n + ("_l" if sd > 0 else "_r") if x else n] = (src, ok[np.argmin(d)])
    names = [n for n in ids if n in card]; T = np.array([card[n] for n in names], float); half = sorted({n[:-2] if n[-2:] in ("_l", "_r") else n for n in names}); mid = {n for n in half if n in names}
    at = lambda: np.array([parts[ids[n][0]]["V"][ids[n][1]] for n in names]); cam = np.array([.35, 0, 0, 700., 195., 1250.]); cam[5] = T[:, 1].mean() + 700 * at()[:, 1].mean()
    skin = np.where((dom == "Head") & (body[:, 2] > -.01))[0]
    for r in range(rounds):
        P = at(); w = np.where([n.startswith("brow") for n in names], .4, 1.)[:, None]
        cam = least_squares(lambda c: ((project(c, P) - T) * w).ravel(), cam, x_scale=[.1, .1, .1, 50, 10, 60], loss="soft_l1").x
        E0 = project(cam, P) - T; sc = cam[3]; R = rot(*cam[:3]); idx = {h: i for i, h in enumerate(half)}
        edge = []                                               # outline rows: the vertex that makes the edge of the face at that height
        q = project(cam, body[skin])
        for (yy, xx, sd) in rows:
            m = np.abs(q[:, 1] - yy) < 3.
            if m.any(): k = np.argmax(q[m, 0] * sd); edge.append((skin[m][k], xx, sd))
        A, B = [], []
        def eq(h, sgn, J, e, wt):                               # J: pixel change per metre (2x3 or 1x3)
            for j, ee in zip(J, e): row = np.zeros(3 * (len(half) + len(edge))); row[3 * h:3 * h + 3] = j * [sgn, 1, 1] * wt; A.append(row); B.append(-ee * wt)
        Jc = np.array([sc * R[0], -sc * R[1]])
        for n, e, ww in zip(names, E0, w[:, 0]): h = n[:-2] if n[-2:] in ("_l", "_r") else n; eq(idx[h], 0 if h in mid else (1 if n.endswith("_l") else -1), Jc, e, ww / px)
        for i, (k, xx, sd) in enumerate(edge): eq(len(half) + i, np.sign(body[k, 0]) or 1, Jc[:1], [project(cam, body[k:k + 1])[0, 0] - xx], .35 / px)
        for h in range(len(half) + len(edge)):
            for c in range(3): row = np.zeros(3 * (len(half) + len(edge))); row[3 * h + c] = 1 / soft[c]; A.append(row); B.append(0)
        D = np.linalg.lstsq(np.array(A), np.array(B), rcond=None)[0].reshape(-1, 3); C, M = [], []
        for n in names: h = n[:-2] if n[-2:] in ("_l", "_r") else n; s = 0 if h in mid else (1 if n.endswith("_l") else -1); C.append(parts[ids[n][0]]["V"][ids[n][1]]); M.append(D[idx[h]] * [s, 1, 1])
        for i, (k, xx, sd) in enumerate(edge):
            for s in (1, -1): C.append(body[k] * [s, 1, 1]); M.append(D[len(half) + i] * [s * (np.sign(body[k, 0]) or 1), 1, 1])
        for a in ANCHOR:
            for s in ((1, -1) if a[0] else (1,)): C.append(np.array(a) * [s, 1, 1]); M.append(np.zeros(3))
        C, M = np.array(C), np.array(M); _, u = np.unique(C.round(4), axis=0, return_index=True); f = RBFInterpolator(C[u], M[u], kernel="linear", smoothing=1e-5)
        for i, p in enumerate(parts[:3]):
            m = np.arange(len(p["V"])) if i < 2 else np.where((dom == "Head") | (dom == "neck_01"))[0]; X = p["V"][m]; fade = np.clip((X[:, 1] - 1.50) / .035, 0, 1)[:, None]
            if i != 1: p["V"][m] = X + .5 * (f(X) + f(X * [-1, 1, 1]) * [-1, 1, 1]) * fade
        lids(parts, dom)
        e1 = np.linalg.norm(project(cam, at()) - T, axis=1); log(f"[face] round {r + 1}: turn {math.degrees(cam[0]):.0f}, nod {math.degrees(cam[1]):.0f}, tilt {math.degrees(cam[2]):.0f}, {cam[3]:.0f} px/m; points off by {np.linalg.norm(E0, axis=1).mean():.2f} -> {e1.mean():.2f} px (worst {names[int(e1.argmax())]} {e1.max():.2f})")
    return cam, ids, max(np.linalg.norm(p["V"] - v, axis=1).max() for p, v in zip(parts[:3], V0))
