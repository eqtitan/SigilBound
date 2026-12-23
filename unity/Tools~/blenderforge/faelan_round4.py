"""Faelan, round 4 (lead's hero-page Close-up review of build 51220204488), run once on faelan_lining.py's output.
 (16) Shoulder guards: each guard is three nested one-sided dishes (upper arm 65%, spine_03 35%). From the front the camera
      looks into the left one, the game culls the dishes' backs, and only the outer dish's dark rim shows: a thin black ring
      with the background inside it. The outer dish's rim (one closed ring of 24 open edges) gets a flat cap facing the
      hollow side, one colour (the dish's own median paint, its dark leather), shaded as
      the inside of a dish (rim corners take the dish's inner-side normals), 24 triangles a side: he ships at the 25000 cap, so a back
      side for the dishes (+984) does not fit.
 (17) Cape cord: the cape's front band (the strip that wraps round his neck at the collar) is skinned to the neck and
      floats 2-4 cm off the shirt in motion. Laid onto the shirt it broke into scraps, so the band in front of z -4 cm (rest
      pose) is dropped; the cape hangs from under the shoulder guards (checked front, side and back), the V shows skin.
 Face: the olive and pale blocks the lead saw on his cheek, forehead and temple are not in the albedo (under each eye the
      skin is the same plain colour, green/red 0.69-0.77): ETC1S makes them in the game, as with Hobb's squares (L324, L507).
      He joins ALBEDO_HQ in prepare-models.mjs instead (UASTC albedo); this script leaves the maps alone.
    py faelan_round4.py SRC OUT   paths without .glb
"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
from collections import defaultdict
SRC, OUT = sys.argv[1:3]; BAND_Z = float(os.environ.get('BAND_Z', '-0.04'))
h = G.Hero(SRC + '.glb'); V, N, U, F, J, W = [np.asarray(x).copy() for x in (h.V, h.N, h.UV, h.F, h.J, h.W)]
j, b = G.load(SRC + '.glb'); prim = j['meshes'][next(n['mesh'] for n in j['nodes'] if 'mesh' in n and 'skin' in n)]['primitives'][0]
ca = prim['attributes'].pop('COLOR_0'); COL = G.acc(j, b, ca); COL = np.round(np.asarray(COL, float) * (255 if np.asarray(COL).max() <= 1.0001 else 1)).astype(np.uint8)
cbv = j['accessors'][ca]['bufferView']; assert cbv == len(j['bufferViews']) - 1 and ca == len(j['accessors']) - 1, 'COLOR_0 is expected last'
A = np.asarray(Image.open(SRC + '_albedo.jpg').convert('RGB')).astype(float); S = A.shape[0]
jn = h.jnames
wid = G.weld(V); nw = wid.max() + 1
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
wv = wid[F]; _, comp = connected_components(coo_matrix((np.ones(len(F) * 3), (wv.ravel(), np.repeat(wv[:, :1], 3, 1).ravel())), shape=(nw, nw)), directed=False)
vc = comp[wid]; tc = comp[wv[:, 0]]
def share(vs, names):
    ids = [jn.index(x) for x in names if x in jn]; return float((np.isin(J[vs], ids) * W[vs]).sum() / max(len(vs), 1))
def fp(f):
    e = U[F[f]] * S; lo = np.floor(e.min(0)).astype(int); hi = np.ceil(e.max(0)).astype(int) + 1
    m = Image.new('L', tuple(hi - lo + 1)); ImageDraw.Draw(m).polygon([tuple(p) for p in e - lo], fill=1, outline=1); ys, xs = np.where(np.asarray(m) > 0); ys += lo[1]; xs += lo[0]
    k = (ys < S) & (xs < S) & (ys >= 0) & (xs >= 0); return ys[k], xs[k]
def tex(uv): x = np.clip((uv[:, 0] * S).astype(int), 0, S - 1); y = np.clip((uv[:, 1] * S).astype(int), 0, S - 1); return A[y, x]
nV, nN, nU, nJ, nW, nC, nF = [], [], [], [], [], [], []
def addv(v, p=None, n=None, uv=None):
    nV.append(V[v] if p is None else p); nN.append(N[v] if n is None else n); nU.append(U[v] if uv is None else uv)
    nJ.append(J[v]); nW.append(W[v]); nC.append(COL[v]); return len(V) + len(nV) - 1
pieces = defaultdict(list)
for f in range(len(F)): pieces[tc[f]].append(f)
# ---- 16 guard caps
def rim_loops(fs):
    nxt = {}; cnt = defaultdict(int)
    for f in fs:
        for a, c in ((0, 1), (1, 2), (2, 0)):
            x, y = wid[F[f][a]], wid[F[f][c]]; cnt[(min(x, y), max(x, y))] += 1
    for f in fs:
        for a, c in ((0, 1), (1, 2), (2, 0)):
            x, y = wid[F[f][a]], wid[F[f][c]]
            if cnt[(min(x, y), max(x, y))] == 1: nxt[x] = (y, F[f][a])
    loops, seen = [], set()
    for s in list(nxt):
        if s in seen: continue
        l, w = [], s
        while w in nxt and w not in seen: seen.add(w); l.append(nxt[w][1]); w = nxt[w][0]
        loops.append((l, w == s))
    return loops
caps = 0
for side in ('l', 'r'):
    cand = []
    for k, fs in pieces.items():
        vs = np.unique(F[fs])
        if len(fs) < 60 or share(vs, ['upperarm_' + side]) < .5: continue
        lp = rim_loops(fs)
        if len(lp) != 1 or not lp[0][1]: continue
        q = V[lp[0][0]]; L = np.linalg.norm(np.diff(np.r_[q, q[:1]], axis=0), axis=1).sum(); cand.append((L, k, lp[0][0]))
    assert cand, side
    L, k, l = max(cand); fs = pieces[k]
    T = V[F[fs]]; fn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]).sum(0); out_n = fn / np.linalg.norm(fn)   # convex side
    want = -out_n
    med = np.median(tex(U[np.unique(F[fs])]), 0); vs = np.unique(F[fs]); uv = U[vs[np.argmin(np.linalg.norm(tex(U[vs]) - med, axis=1))]]
    c = V[l].mean(0); cv = addv(l[0], p=c, n=want, uv=uv)
    def inner(v): n = -.4 * N[v] + want; return n / (np.linalg.norm(n) + 1e-12)   # shaded as the inside of a dish, not a flat disc
    rv = [addv(v, n=inner(v), uv=uv) for v in l]
    for i in range(len(l)):
        a, d = rv[i], rv[(i + 1) % len(l)]; tri = [cv, a, d]
        P3 = np.array([c, V[l[i]], V[l[(i + 1) % len(l)]]]); n = np.cross(P3[1] - P3[0], P3[2] - P3[0])
        nF.append(tri if n @ want > 0 else [cv, d, a]); caps += 1
    print('guard', side, 'piece', k, 'rim', len(l), 'edges', round(L * 100, 1), 'cm: cap', len(l), 'triangles')
# ---- 17 cape cord: the cape's front band (the strip across his chest at the collar) is dropped; the cape hangs from under the guards
big = [k for k, fs in pieces.items() if len(fs) > 1000]
head = max(big, key=lambda k: share(np.unique(F[pieces[k]]), ['head']))
cape = max((k for k in big if k != head), key=lambda k: share(np.unique(F[pieces[k]]), ['neck_01']))
cf = np.array(pieces[cape]); cen = V[F[cf]].mean(1); band = cf[(cen[:, 2] > BAND_Z) & (cen[:, 1] > 1.45)]
keepF = np.ones(len(F), bool); keepF[band] = False
print('cape cord: piece', cape, 'front band triangles dropped', len(band))
# ---- write
F2 = np.r_[F[keepF], np.array(nF, int).reshape(-1, 3)]; assert len(F2) <= 25000, f'over the 25000 cap: {len(F2)}'
V2 = np.r_[V, np.array(nV).reshape(-1, 3)]; N2 = np.r_[N, np.array(nN).reshape(-1, 3)]; U2 = np.r_[U, np.array(nU).reshape(-1, 2)]; J2 = np.r_[J, np.array(nJ).reshape(-1, 4)]; W2 = np.r_[W, np.array(nW).reshape(-1, 4)]
C2 = np.r_[COL, np.array(nC, np.uint8).reshape(-1, 4)].astype(np.uint8)
out = G.set_geometry(j, b, V2, N2, U2, J2, W2, F2); out = bytearray(out)
bv_ = j['bufferViews'][cbv]; out = out[:bv_['byteOffset']]; out += b'\0' * (-len(out) % 4); bv_['byteOffset'] = len(out); bv_['byteLength'] = C2.nbytes; out += C2.tobytes()
ac = j['accessors'][ca]; ac['count'] = len(V2); ac['componentType'] = 5121; ac['normalized'] = True; ac['type'] = 'VEC4'; ac.pop('byteOffset', None); prim['attributes']['COLOR_0'] = ca; j['buffers'][0]['byteLength'] = len(out)
G.save(OUT + '.glb', j, out); print('vertices', len(V), '->', len(V2), 'triangles', len(F), '->', len(F2))
for x in ('_albedo.jpg', '_ao.jpg', '_glow.png', '_normal.jpg', '_mat.png'):
    if os.path.exists(SRC + x) and os.path.abspath(SRC + x) != os.path.abspath(OUT + x): open(OUT + x, 'wb').write(open(SRC + x, 'rb').read())
