"""neck_ring.py - rebuild a kit hero's neck/collar join as one clean ring (Hobb, build 51237415835: after kit_face's skirt and
close_gaps' seams the Close-up still showed dark shards along the neck, a bright sliver under the ear and a pale broken line on
the neckline - patches over patches). In the kit body the neck skin's open bottom edge sits at the shirt collar's open rim, the
two rings about the same height and width. This tool:
 (1) drops every triangle in the neck zone that is not in REF (the hero before kit_face and close_gaps): the old skirt, its caps
     and the seam strips there, so both rings are open again exactly as REF has them;
 (2) runs the neck down inside the collar as one even strip: each bottom-edge corner gets a copy DROP lower and INSET of the way
     toward the neck's axis, with that corner's own normal, UV and skinning (it moves with the neck, reads as neck where it shows,
     no teeth: every corner drops the same);
 (3) closes the collar hole below the rim with a fan (wound to face up) whose centre sinks SINK, painted a dark texel of the collar's own
     cloth colour (the DARKQ share of those texels are darker), each corner keeping the collar's normal there (shaded like the shirt beside it; normals up
     caught the sky and normals down the edge light, both a pale ring) and
     skinned like the collar (a dark lining seen between neck and collar, nothing behind it to see through).
    py neck_ring.py SRC REF OUT     paths without .glb; maps are copied from SRC unchanged
"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from collections import defaultdict
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from PIL import Image
SRC, REF, OUT = sys.argv[1:4]
DROP, INSET, SINK, DARKQ, TOP = [float(os.environ.get(k, d)) for k, d in (('DROP', '0.022'), ('INSET', '0.03'), ('SINK', '0.04'), ('DARKQ', '0.3'), ('TOP', '0'))]

def pieces(V, F):
    wid = G.weld(V); wv = wid[F]; nw = wid.max() + 1
    _, comp = connected_components(coo_matrix((np.ones(len(F) * 3), (wv.ravel(), np.repeat(wv[:, :1], 3, 1).ravel())), shape=(nw, nw)), directed=False)
    return wid, wv, comp

def open_edges(wv):
    E = defaultdict(list)
    for f, t in enumerate(wv):
        for i in range(3): E[(min(t[i], t[(i + 1) % 3]), max(t[i], t[(i + 1) % 3]))].append((f, t[i], t[(i + 1) % 3]))
    return {e: v[0] for e, v in E.items() if len(v) == 1}          # edge -> (triangle, a, b) with a->b as the triangle runs it

def neck_loops(h):
    """the two open rings at the neck: (head piece's bottom edge, collar rim), as lists of positions"""
    V, F = h.V, h.F; wid, wv, comp = pieces(V, F); op = open_edges(wv); rep = np.zeros(wid.max() + 1, int); rep[wid] = np.arange(len(V))
    near = [e for e in op if all(abs(V[rep[v]][0]) < .13 and 1.40 < V[rep[v]][1] < 1.62 and abs(V[rep[v]][2]) < .13 for v in e)]
    adj = defaultdict(list)
    for a, b in near: adj[a].append(b); adj[b].append(a)
    seen, loops = set(), []
    for s in adj:
        if s in seen: continue
        st, cc = [s], []
        while st:
            x = st.pop()
            if x in seen: continue
            seen.add(x); cc.append(x); st += adj[x]
        p = V[rep[cc]]
        if len(cc) >= 12 and abs(p[:, 0].mean()) < .03 and .14 < np.ptp(p[:, 0]) < .34: loops.append((len(cc), cc))
    hd = h.jnames.index('Head'); nk = h.jnames.index('neck_01') if 'neck_01' in h.jnames else hd
    def headshare(cc): vs = rep[cc]; return float((np.isin(h.J[vs], [hd, nk]) * h.W[vs]).sum() / len(vs))
    loops.sort(key=lambda x: -headshare(x[1]))
    assert len(loops) >= 2, f'expected a neck ring and a collar ring, found {len(loops)}'
    return V[rep[loops[0][1]]], V[rep[loops[1][1]]]

ref = G.Hero(REF + '.glb'); neckP, collP = neck_loops(ref)
h = G.Hero(SRC + '.glb'); V, N, U, F, J, W = [np.asarray(x).copy() for x in (h.V, h.N, h.UV, h.F, h.J, h.W)]
j, b = G.load(SRC + '.glb'); prim = j['meshes'][next(n['mesh'] for n in j['nodes'] if 'mesh' in n and 'skin' in n)]['primitives'][0]
assert 'COLOR_0' not in prim['attributes'], 'COLOR_0 not handled here (see faelan_round4.py)'
A = np.asarray(Image.open(SRC + '_albedo.jpg').convert('RGB')).astype(float); S = A.shape[0]

# ---- 1 drop the neck zone's added triangles
def tkeys(V, F): P = np.round(V[F] * 2000).astype(np.int64); P.sort(axis=1); return [tuple(p.ravel()) for p in P]
refk = set(tkeys(ref.V, ref.F)); added = np.array([k not in refk for k in tkeys(V, F)])
ring = np.r_[neckP, collP]; m = ring.mean(0); rad = np.linalg.norm((ring - m)[:, [0, 2]], axis=1).max()
cen = V[F].mean(1); dz = np.linalg.norm((cen - m)[:, [0, 2]], axis=1)
zone = added & (cen[:, 1] > ring[:, 1].min() - .07) & (cen[:, 1] < ring[:, 1].max() + TOP) & (dz < rad + .015)
F = F[~zone]; print('neck zone: dropped', int(zone.sum()), 'added triangles of', int(added.sum()))

# ---- find both rings in SRC (now open again)
wid, wv, comp = pieces(V, F); op = open_edges(wv); tree = cKDTree(V)
def ring_edges(P):
    ids = set(wid[tree.query(P)[1]].tolist()); es = [(e, v) for e, v in op.items() if e[0] in ids and e[1] in ids]
    return es
nE, cE = ring_edges(neckP), ring_edges(collP)
print('ring edges: neck', len(nE), 'of', len(neckP), ' collar', len(cE), 'of', len(collP))
assert len(nE) >= .9 * len(neckP) and len(cE) >= .9 * len(collP), 'a ring did not reopen as in REF'

nV, nN, nU, nJ, nW, nF = [], [], [], [], [], []
def addv(i, p=None, n=None, uv=None, jj=None, ww=None):
    nV.append(V[i] if p is None else p); nN.append(N[i] if n is None else n); nU.append(U[i] if uv is None else uv)
    nJ.append(J[i] if jj is None else jj); nW.append(W[i] if ww is None else ww); return len(V) + len(nV) - 1
def corner(f, wa): return next(v for v in F[f] if wid[v] == wa)

# ---- 2 the neck runs down inside the collar, every corner the same
axis = neckP.mean(0); low = {}
def lowered(i):
    k = (wid[i], tuple(np.round(U[i], 5)))
    if k not in low:
        p = V[i].copy(); p[[0, 2]] += (axis[[0, 2]] - p[[0, 2]]) * INSET; p[1] -= DROP; low[k] = addv(i, p=p)
    return low[k]
for e, (f, a, bb) in nE:
    ia, ib = corner(f, a), corner(f, bb); nF.extend([[ib, ia, lowered(ia)], [ib, lowered(ia), lowered(ib)]])

# ---- 3 a dark cap across the collar hole
cidx = [corner(f, a) for e, (f, a, bb) in cE] + [corner(f, bb) for e, (f, a, bb) in cE]
uvs = U[cidx]; px = A[np.clip((uvs[:, 1] * S).astype(int), 0, S - 1), np.clip((uvs[:, 0] * S).astype(int), 0, S - 1)]
main_hue = np.median(px, 0); same = np.linalg.norm(px / np.maximum(px.sum(1, keepdims=True), 1) - main_hue / max(main_hue.sum(), 1), axis=1) < .08   # the collar's own cloth colour, not its trim or the cream sides
k = np.where(same)[0] if same.any() else np.arange(len(px)); k = k[np.argsort(px[k].sum(1))]; duv = uvs[k[int(len(k) * DARKQ)]]
print('cap paint', px[k[int(len(k) * DARKQ)]].astype(int).tolist(), 'collar median', main_hue.astype(int).tolist())
p = V[cidx]; cm = p.mean(0); up = np.array([0, 1., 0]); c = cm - SINK * up
jw = defaultdict(float)
for i in cidx:
    for jj, ww in zip(J[i], W[i]): jw[int(jj)] += ww
top = sorted(jw.items(), key=lambda x: -x[1])[:4]; cj = np.array([t[0] for t in top] + [0] * (4 - len(top))); cw = np.array([t[1] for t in top] + [0.] * (4 - len(top))); cw /= cw.sum()
cn = N[cidx].mean(0); cn /= np.linalg.norm(cn); cc = addv(cidx[0], p=c, n=cn, uv=duv, jj=cj, ww=cw); capv = {}
def capped(i):
    if wid[i] not in capv: capv[wid[i]] = addv(i, uv=duv)
    return capv[wid[i]]
for e, (f, a, bb) in cE:
    ia, ib = corner(f, a), corner(f, bb); nF.append([capped(ib), capped(ia), cc])

# ---- write
F2 = np.r_[F, np.array(nF, int).reshape(-1, 3)]; assert len(F2) <= 25000, f'over the 25000 cap: {len(F2)}'
V2 = np.r_[V, np.array(nV).reshape(-1, 3)]; N2 = np.r_[N, np.array(nN).reshape(-1, 3)]; U2 = np.r_[U, np.array(nU).reshape(-1, 2)]
J2 = np.r_[J, np.array(nJ).reshape(-1, 4)]; W2 = np.r_[W, np.array(nW).reshape(-1, 4)]
a0, a1, a2 = V2[F2[:, 0]], V2[F2[:, 1]], V2[F2[:, 2]]; ok = np.linalg.norm(np.cross(a1 - a0, a2 - a0), axis=1) > 1e-9; F2 = F2[ok]
out = G.set_geometry(j, b, V2, N2, U2, J2, W2, F2); G.save(OUT + '.glb', j, out)
print('vertices', len(V), '->', len(V2), 'triangles', len(h.F), '->', len(F2))
for x in ('_albedo.jpg', '_ao.jpg', '_glow.png', '_normal.jpg', '_mat.png'):
    if os.path.exists(SRC + x) and os.path.abspath(SRC + x) != os.path.abspath(OUT + x): open(OUT + x, 'wb').write(open(SRC + x, 'rb').read())
