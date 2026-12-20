# Cross-sections of a cleaned i3d body (i3d_prep's <id>_clean.blend) for reading rig landmarks (L065, L071).
#   python -c "import bpy, runpy, sys; ..." i3d_xsec.py -- CLEAN.blend [STEP=0.02] > xsec.txt
# For each height band: the separate spans along x (gaps over 3 cm split them) with each span's y centre and depth, so
# the leg gap, crotch, arm/torso split, shoulders, elbows and wrists can be read off as numbers instead of the front view.
import bpy, sys
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.open_mainfile(filepath=a[0])
step = float(a[1]) if len(a) > 1 else 0.02
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
V = [o.matrix_world @ v.co for v in o.data.vertices]
GAP, CELL = 0.03, 0.01
z = 0.0
print("z      spans: [x0..x1 | y-centre depth]")
while z < 1.86:
    band = [p for p in V if z <= p.z < z + step]
    if band:
        cells = {}
        for p in band:
            k = int(round(p.x / CELL)); cells.setdefault(k, []).append(p)
        ks = sorted(cells); spans = []; cur = [ks[0]]
        for k in ks[1:]:
            if (k - cur[-1]) * CELL > GAP: spans.append(cur); cur = [k]
            else: cur.append(k)
        spans.append(cur)
        out = []
        for s in spans:
            pts = [p for k in s for p in cells[k]]
            ys = [p.y for p in pts]
            out.append(f"[{s[0]*CELL:+.2f}..{s[-1]*CELL:+.2f} | {sum(ys)/len(ys):+.2f} {max(ys)-min(ys):.2f}]")
        print(f"{z:.2f}  " + " ".join(out))
    z += step
