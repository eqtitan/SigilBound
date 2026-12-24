"""Flipbooks for Ashmira's spells, from a small 2D fluid simulation (numpy, no outside material).
 python fire.py burst|flame out.png     8x8 frames of 128 px, premultiplied RGBA"""
import sys, numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter, zoom
from scipy.fft import dctn, idctn
from PIL import Image
kind, out = sys.argv[1:3]; seed = int(sys.argv[3]) if len(sys.argv) > 3 else 3
N = 128; H = 128; rng = np.random.default_rng(seed)
Y, X = np.mgrid[0:H, 0:N].astype(np.float32)      # y up
k = np.pi * np.arange(N) / N; lam = (2 * np.cos(k)[None, :] - 2) + (2 * np.cos(k)[:, None] - 2); lam[0, 0] = 1
u = np.zeros((H, N), np.float32); v = u.copy(); T = u.copy(); S = u.copy(); F = u.copy()
def adv(q, u, v, dt): return map_coordinates(q, [Y - dt * v, X - dt * u], order=1, mode="constant")
def project(u, v):
    div = np.zeros_like(u); div[1:-1, 1:-1] = .5 * (u[1:-1, 2:] - u[1:-1, :-2] + v[2:, 1:-1] - v[:-2, 1:-1])
    p = idctn(dctn(div, type=2, norm="ortho") / lam, type=2, norm="ortho").astype(np.float32); p -= p.mean()
    gy, gx = np.gradient(p); return u - gx, v - gy
def swirl(sig, amp):
    a = gaussian_filter(rng.standard_normal((H, N)).astype(np.float32), sig); a *= amp / (a.std() + 1e-9); gy, gx = np.gradient(a); return gy * sig, -gx * sig
frames = []; steps = 2 if kind == "burst" else 3; warm = 0 if kind == "burst" else 40
cx, cy = 64, (50 if kind == "burst" else 14); r = np.hypot(X - cx, Y - cy)
if kind == "burst":
    lump = gaussian_filter(rng.standard_normal((H, N)).astype(np.float32), 3.5); lump /= lump.std()
    core = np.clip(1.4 - r / 13 + .22 * lump, 0, 1); T = core * 1.7; F = core.copy()
    ang = np.arctan2(Y - cy, X - cx); jets = 1 + .5 * np.sin(5 * ang + 1) + .35 * np.sin(9 * ang + 2.2) + .25 * lump
    m = np.exp(-(r / 24) ** 2) * jets * 4.6; u = m * (X - cx) / (r + 3); v = m * (Y - cy) / (r + 3) * 1.05 + 0.5 * np.exp(-(r/18)**2)
for f in range(warm + 64):
    for s in range(steps):
        dt = 1.0
        if kind == "flame":
            t = (f * steps + s) * .11
            src = np.exp(-((X - cx - 3 * np.sin(t * 1.7)) / 21) ** 2 - ((Y - cy) / 7) ** 2) * (1 + .3 * np.sin(X * .35 + t * 3)) * (1 + .35 * np.sin(t * 5.1))
            T = np.maximum(T, src * 1.25)
        # keep the divergence of the blast early on: project only the later flow
        a = swirl(5, .16 if kind == "burst" else .2); wt = np.clip(T, 0, 1)
        u += a[0] * wt; v += a[1] * wt + ((.03 if kind == "burst" else .13)) * T
        w = np.gradient(v, axis=1) - np.gradient(u, axis=0); gy, gx = np.gradient(np.abs(w)); L = np.hypot(gx, gy) + 1e-4
        e = .32; u += e * gy / L * w; v += -e * gx / L * w
        if kind == "flame": u, v = project(u, v)
        elif f > 7: pu, pv = project(u, v); q = min(1, (f - 7) / 14); u = u * (1 - q) + pu * q; v = v * (1 - q) + pv * q
        u, v = adv(u, u, v, dt) * .988, adv(v, u, v, dt) * .988
        T = adv(T, u, v, dt); S = adv(S, u, v, dt)
        cool = (.0045 + .0085 * (1 - np.clip(T, 0, 1))) if kind == "burst" else (.011 + .02 * (1 - np.clip(T, 0, 1)))
        S += np.clip(T, 0, .5) * .02; T = np.clip(T - cool, 0, None); S *= .985 if kind == "burst" else .95
    if f >= warm: frames.append((T.copy(), S.copy()))
if kind == "flame":   # loop: cross-fade the last 12 frames into the first
    n = 12
    for i in range(n): w = i / n; frames[52 + i] = tuple(a * (1 - w) + b * w for a, b in zip(frames[52 + i], frames[i] if i else frames[0]))
def ramp(x):   # temperature -> colour: ember red, orange, amber, pale gold (no lime: green stays under red)
    xs = [0, .12, .3, .5, .75, 1.05]; R = [.10, .45, .92, 1, 1, 1]; G = [.01, .035, .17, .42, .72, .95]; B = [.01, .012, .025, .07, .25, .72]
    return np.stack([np.interp(x, xs, c) for c in (R, G, B)], -1)
sheet = np.zeros((1024, 1024, 4), np.float32); edge = np.clip(np.minimum(np.minimum(X, 127 - X), np.minimum(Y, 127 - Y)) / 10, 0, 1); edge = edge * edge * (3 - 2 * edge)
for i, (T, S) in enumerate(frames[:64]):
    t = i / 63; d = T + .10 * (T - gaussian_filter(T, 2)) * 8
    a = np.clip(d * 3.2, 0, 1) ** 1.2; col = ramp(np.clip(d * (.78 if kind == 'burst' else .9), 0, 1.05))
    sm = np.clip(S * (1.1 if kind == "burst" else .35) - .06, 0, .55); soot = np.array([.085, .045, .05])
    A = a + sm * (1 - a); C = (col * a[..., None] + soot * (sm * (1 - a))[..., None])
    e = edge * (np.clip((1 - t) / .25, 0, 1) if kind == "burst" else 1)
    fr = np.dstack([C, A]) * e[..., None]; cxk, cyk = i % 8, i // 8
    sheet[cyk * 128:cyk * 128 + 128, cxk * 128:cxk * 128 + 128] = fr[::-1]
A=sheet[...,3:]; sheet[...,:3]/=np.maximum(A,1e-3)
Image.fromarray((np.clip(sheet, 0, 1) * 255).astype(np.uint8), "RGBA").save(out)
