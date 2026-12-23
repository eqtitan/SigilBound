"""Did cut_hidden.py open holes? Compares renders of the cut and the uncut model (free).

    python cut_check.py CUT_DIR UNCUT_DIR SHEET.jpg      after render_blockout.py made the same pictures in both folders

cut_hidden.py's own hole check looks from the cameras it cut with, so it cannot see what those cameras missed. This one
uses the real preview cameras. It lists every spot that differs and puts them side by side: cut left, uncut right.
"""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import label, find_objects, binary_dilation
A, B, OUT = sys.argv[1:4]; spots = []
for f in ("cardbody.png", "bent.png", "bust0.png", "bust1.png", "bust2.png", "bust3.png", "views.png", "poses1.png", "poses2.png"):
    if not all(os.path.exists(os.path.join(d, f)) for d in (A, B)): print("[cut_check] MISSING", f); continue
    a, b = (Image.open(os.path.join(d, f)).convert("RGB") for d in (A, B)); d = np.abs(np.asarray(a, int) - np.asarray(b, int)).max(2) > 45; l, n = label(binary_dilation(d, iterations=2)); k = 0
    for i, s in enumerate(find_objects(l)):
        m = int((d[s] & (l[s] == i + 1)).sum())
        if m >= 4: spots.append((m, f, (s[1].start + s[1].stop) // 2, (s[0].start + s[0].stop) // 2, a, b)); k += 1
    print(f"[cut_check] {f}: {k} spots")
spots.sort(key=lambda q: -q[0]); W = Image.new("RGB", (1640, 8 + 200 * max(1, -(-min(len(spots), 32) // 4)))); D = ImageDraw.Draw(W)
for i, (m, f, x, y, a, b) in enumerate(spots[:32]):
    for j, p in enumerate((a, b)): W.paste(p.crop((x - 30, y - 30, x + 30, y + 30)).resize((195, 195)), (i % 4 * 410 + j * 200, i // 4 * 200))
    D.text((i % 4 * 410 + 4, i // 4 * 200 + 4), f"{f} {x},{y} {m}px", fill=(255, 255, 0)); print(f"  {f} at {x},{y}: {m} pixels")
W.save(OUT); print(f"[cut_check] {len(spots)} spots in all"); sys.exit(bool(spots))
