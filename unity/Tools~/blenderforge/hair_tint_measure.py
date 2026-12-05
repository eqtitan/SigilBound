"""Measure each fine-fade hero's hair shell for unity/Assets/Resources/HairTint.txt (2026-12-05, with the hero-shading
session): the layer's tint and the AO it should be lit with, by measurement, not by eye.

    python hair_tint_measure.py HEROES_HD_DIR HairTint.txt [--write]

Per hero in the table: the hair shell = the largest Head-weighted island, other than the skin, that reaches the top of the
skull (the fade layer's own triangles, extras hairCap, left out). tint = its area-weighted mean albedo / 0.85 (the shader's
mean shade, 0.55 + 0.6 x B); ao = its area-weighted mean in the hero's _ao map, which the shader uses on the layer in place
of the AO texel (the layer sits on the scalp, which the bake darkened because the shell covers it: 0.52-0.57 against 0.85-0.90
on the short-hair heads). Prints old and measured values; --write replaces the AO column and leaves the tint column alone
unless it is more than 12/255 away from the measurement on some channel (a tuned tint is kept only if it carries a comment
"keep" on its line)."""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image

D, tab = sys.argv[1], sys.argv[2]; write = "--write" in sys.argv
lines = open(tab, encoding="utf-8").read().splitlines(); out = []
for l in lines:
    p = l.split()
    if not p or l.startswith("#") or len(p) < 2: out.append(l); continue
    hid, old = p[0], p[1]; keep = "keep" in l
    h = G.Hero(f"{D}/SB_Hero_{hid}_HD.glb"); V, F = h.V, h.F
    A = np.asarray(Image.open(f"{D}/SB_Hero_{hid}_HD_albedo.jpg").convert("RGB")).astype(float); H, W = A.shape[:2]
    aop = f"{D}/SB_Hero_{hid}_HD_ao.jpg"; AO = np.asarray(Image.open(aop).convert("L").resize((W, H))).astype(float) / 255 if os.path.exists(aop) else None
    j, _ = G.load(f"{D}/SB_Hero_{hid}_HD.glb")
    prim = max((q for m in j["meshes"] for q in m["primitives"]), key=lambda q: j["accessors"][q["attributes"]["POSITION"]]["count"])
    ncap = (prim.get("extras") or {}).get("hairCap", 0); Fo = F[:len(F) - ncap]
    comp = G.components(Fo, G.weld(V)); dom = h.J[np.arange(len(V)), h.W.argmax(1)]; fh = np.all(dom[Fo] == h.jnames.index("Head"), axis=1)
    skin = np.bincount(comp[fh]).argmax(); top = V[np.unique(Fo[comp == skin])][:, 1].max(); best = None
    for c in np.unique(comp[fh]):
        if c == skin: continue
        t = Fo[comp == c]
        if V[t].reshape(-1, 3)[:, 1].max() > top - 0.01 and (best is None or len(t) > len(best)): best = t
    if best is None: print(f"{hid:9s} no hair shell found: line left as it is"); out.append(l); continue
    Uc = h.UV[best].mean(1) % 1; x = np.clip((Uc[:, 0] * W).astype(int), 0, W - 1); y = np.clip((Uc[:, 1] * H).astype(int), 0, H - 1)
    ar = np.linalg.norm(np.cross(V[best[:, 1]] - V[best[:, 0]], V[best[:, 2]] - V[best[:, 0]]), axis=1)
    col = (A[y, x] * ar[:, None]).sum(0) / ar.sum(); ao = float((AO[y, x] * ar).sum() / ar.sum()) if AO is not None else 1.0
    meas = "".join("%02x" % int(c) for c in np.clip(col / 0.85, 0, 255))
    oldc = np.array([int(old[i:i + 2], 16) for i in (0, 2, 4)], float); far = np.abs(oldc - np.clip(col / 0.85, 0, 255)).max() > 12
    tint = old if (keep or not far) else meas
    print(f"{hid:9s} tint {old} measured {meas}{'  (kept)' if keep and far else '  -> measured' if far else ''}   shell ao {ao:.2f}")
    rest = " ".join(w for w in p[3:] if w) if len(p) > 3 else ""
    cm = l[l.index("#"):] if "#" in l else ""
    out.append(f"{hid} {tint} {ao:.2f}" + (f"   {cm}" if cm else ""))
if write: open(tab, "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n"); print("written", tab)
