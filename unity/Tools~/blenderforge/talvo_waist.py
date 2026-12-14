# talvo_waist.py - Talvo's coat skirt top tucked up under his jacket (gear-physics, real build 49169900581: Sword_Idle front
# 0-5 and the gear idle showed the skirt's top edge standing off his hip as an open shelf whose lit inside read pale; the
# same box-top edge is in the unchained 9c85655c model, so it is the panel cut, not the chains). talvo_skirt's top ring sat
# at the waist 1.4 cm inside the body, but the ring below it holds the hips, so the panel top sloped in like a lid seen from
# above. This moves the top ring (position only; weights, UVs and the chains untouched) up to Y1 and in to the jacket's own
# inside: per angle, the body/jacket radius there minus INSET, the lining and closing strip keeping their offsets.
#   python talvo_waist.py IN.glb OUT.glb [Y1=1.05] [INSET=0.012]
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from talvo_skirt import RECT, CZ, TOPS
from talvo_coat import contour
src, out = sys.argv[1:3]; Y1 = float(sys.argv[3]) if len(sys.argv) > 3 else 1.05; INSET = float(sys.argv[4]) if len(sys.argv) > 4 else 0.012
h = G.Hero(src); j, b = G.load(src); V = h.V.copy(); UV = h.UV
def inr(n):
    x, y, w, hh = RECT[n]; u = UV[:, 0] * 1024; v = UV[:, 1] * 1024; return (u >= x) & (u <= x + w) & (v >= y) & (v <= y + hh)
sk = inr('cloth') | inr('lining') | inr('edge') | inr('hem')
top = np.where(sk & (np.abs(V[:, 1] - TOPS) < 0.002))[0]
skf = sk[h.F].all(1)
jn = np.array(h.jnames); dom = jn[h.J[np.arange(len(V)), h.W.argmax(1)]][h.F[:, 0]]
ok = (~skf) & np.array([d.startswith(("pelvis", "spine", "thigh")) for d in dom])   # the hip side at the waist is thigh-led
B = np.concatenate([contour(V, h.F[ok], y) for y in np.arange(Y1 - 0.01, Y1 + 0.011, 0.005)])
B = B[np.hypot(B[:, 0], B[:, 2] - CZ) < 0.32]
ab = np.degrees(np.arctan2(B[:, 2] - CZ, B[:, 0])); rb = np.hypot(B[:, 0], B[:, 2] - CZ)
at = np.degrees(np.arctan2(V[top, 2] - CZ, V[top, 0])); rt = np.hypot(V[top, 0], V[top, 2] - CZ)
bins = np.round(at / 2.5).astype(int)
outer = {k: rt[bins == k].max() for k in np.unique(bins)}
moved = []
for i, v in enumerate(top):
    d = np.abs((ab - at[i] + 180) % 360 - 180) < 8
    if not d.any(): continue
    r_new = rb[d].min() - INSET - (outer[bins[i]] - rt[i])   # the jacket's INSIDE there (min radius), lining offset kept
    r_new = min(r_new, rt[i])                                # only ever in
    a = np.radians(at[i]); V[v] = [r_new * np.cos(a), Y1, CZ + r_new * np.sin(a)]; moved.append(rt[i] - r_new)
nb = G.set_geometry(j, b, V, h.N, UV, h.J, h.W, h.F); G.save(out, j, nb)
print(f'[talvo_waist] top ring {len(top)} verts to y {Y1}: moved in by median {np.median(moved)*100:.1f} cm, max {np.max(moved)*100:.1f} cm')
