"""Small distance-field and noise helpers for Gloam's sculpt (gloam_body.py, gloam_paint.py, gloam_cloth.py). numpy only."""
import numpy as np

A = lambda *v: np.array(v, float)


def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def bump(x, w): return np.exp(-(x / w) ** 2)
def smin(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)
def smax(a, b, k): return -smin(-a, -b, k)


def _h(i, j, k, s):
    n = (i * 374761393 + j * 668265263 + k * 2147483647 + s * 1274126177) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff; return ((n ^ (n >> 16)) & 0xffff) / 65535.


def noise(P, f, s=0):
    Q = P * f + 100; I = np.floor(Q).astype(np.int64); F = Q - I; F = F * F * (3 - 2 * F); r = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = (F[:, 0] if a else 1 - F[:, 0]) * (F[:, 1] if b else 1 - F[:, 1]) * (F[:, 2] if c else 1 - F[:, 2])
                r = r + w * _h(I[:, 0] + a, I[:, 1] + b, I[:, 2] + c, s)
    return r * 2 - 1


def fbm(P, f, s=0, o=3): return sum(noise(P, f * 2 ** i, s + i) * .5 ** i for i in range(o))
def ell(P, c, r):
    q = (P - A(*c)) / A(*r); k0 = np.linalg.norm(q, axis=1); k1 = np.linalg.norm(q / A(*r), axis=1); return k0 * (k0 - 1) / np.maximum(k1, 1e-9)
def seg(P, a, b, r1, r2):
    a, b = A(*a), A(*b); d = b - a; t = np.clip((P - a) @ d / (d @ d), 0, 1); return np.linalg.norm(P - a - t[:, None] * d, axis=1) - (r1 + (r2 - r1) * t)
def box(P, c, h, r):
    q = np.abs(P - A(*c)) - (A(*h) - r); return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0) - r


def path(pts, n=12):
    """Catmull-Rom through pts (x, y, z, r...)"""
    p = np.array(pts, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); o = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, n, endpoint=False):
            a, b, c, d = p[i - 1:i + 3]; o.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(o + [p[-2]])


def curve(P, C):
    """nearest point of a polyline: distance, parameter 0..1, radius, nearest point"""
    best = np.full(len(P), 1e9); T = np.zeros(len(P)); R = np.zeros(len(P)); Q = np.zeros_like(P); n = len(C) - 1
    for i in range(n):
        a, d = C[i, :3], C[i + 1, :3] - C[i, :3]; t = np.clip((P - a) @ d / (d @ d), 0, 1); q = a + t[:, None] * d; e = np.linalg.norm(P - q, axis=1); m = e < best
        best[m] = e[m]; T[m] = (i + t[m]) / n; R[m] = C[i, 3] + t[m] * (C[i + 1, 3] - C[i, 3]); Q[m] = q[m]
    return best, T, R, Q


class Mix:
    def __init__(s, n): s.d = np.full(n, 1e9); s.m = np.zeros(n, int)
    def add(s, d, m, k=0.):
        w = d < s.d; s.m[w] = m; s.d = smin(s.d, d, k) if k else np.minimum(s.d, d)


def stitches(along, across, pitch=.03, w=.0045, half=.016):
    """crossing threads over a seam: 1 on a thread"""
    f = (along / pitch) % 1 - .5; return bump(f * pitch, w) * ss(half, half * .7, np.abs(across))
