"""Ilsabet's hip cloth (regen worker A, 2026-12-11): worn dark red wool in uneven folds with a scorched hem. cloth_ilsabet.py OUT.png"""
import sys, numpy as np
from PIL import Image
N = 512; r = np.random.default_rng(3); x = np.linspace(0, 1, N)[None, :]; y = np.linspace(0, 1, N)[:, None]
nz = lambda s: np.asarray(Image.fromarray((r.random((s, s)) * 255).astype(np.uint8)).resize((N, N), Image.BICUBIC)) / 255.0
u = x + .035 * np.sin(3.1 * y + 1) + .02 * (nz(5) - .5)                       # folds wander and widen toward the hem
f = sum(a * np.exp(-((u - c) / (w * (.7 + .6 * y))) ** 2) for a, c, w in ((.34, .16, .05), (-.36, .27, .045), (.24, .43, .07), (-.30, .60, .04), (.36, .71, .055), (-.28, .86, .05)))
v = (1 + f * (.5 + .6 * y)) * (1.08 - .30 * y) * (.84 + .32 * nz(128)) * (.88 + .24 * nz(9))
a = np.array([64., 15., 13.])[None, None] * v[..., None]
burn = np.clip((y - .86 + .10 * (nz(12) - .5)) / .12, 0, 1)[..., None]; a = a * (1 - burn * .72) + np.array([20., 13., 11.]) * burn * .5
Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(sys.argv[1])
