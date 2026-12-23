"""close_gaps.py - close the openings a kit hero's tear check counts and a Close-up shows (Hobb, build 51217617114: slits in the side of
his neck, dark shards by the jaw, a bright dashed neckline; holes 5110 over his 5055 limit). Every target is found by rule:
 (1) Holes with nothing behind: a closed loop of open edges on the head's main piece, under MAXLOOP long, with no vertex of another
     piece within BEHIND of any loop point, is capped by a fan; each wedge takes the UV of the triangle on its edge, so it is painted
     like the skin around it (the slits by the ear and down the neck were these).
 (2) Seams: an open edge in a stitched zone is joined to the nearest vertex within REACH that is not on its own sheet (at least HOPS
     edges away): a strip from the edge to that vertex, with fill triangles between neighbouring targets, so neither side stays
     open. The strip's corners on the far side are new vertices at the target's position with the target's skinning (they move with
     it) and the near side's UV and normal (painted and lit like the edge it closes). Zones: the shoulder guards' linings (3 mm under
     the guard), the head skin below the mouth (the skirt's tucked bottom inside the shirt, the gaps beside the jaw pieces).
 (3) Collar lip: shirt triangles beside the neck whose normal turns up (y > LIP_UP) were lit by the sun as a one-pixel bright line all
     along the neckline; their corners take the outward direction from the neck instead (shaded like the shirt front).
    py close_gaps.py HERO SRC OUT       SRC/OUT without .glb; copies the maps (geometry and normals only)
"""
import sys, os, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from collections import defaultdict, deque
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

HERO, SRC, OUT = sys.argv[1:4]
CFG = {   # per hero: which zones are stitched (bones whose skin marks the zone), reach in metres
    "hobb": dict(stitch_bones=("upperarm_l", "upperarm_r", "clavicle_l", "clavicle_r"), head_below_mouth=True),
    "silas": dict(stitch_bones=("upperarm_l", "upperarm_r", "clavicle_l", "clavicle_r"), head_below_mouth=True),
    "gorrum": dict(stitch_bones=("upperarm_l", "upperarm_r", "clavicle_l", "clavicle_r"), head_below_mouth=True),
}[HERO]
MAXLOOP, BEHIND, SKIN, HOPS, LIP_UP = 0.30, 0.012, 0.8, 4, 0.5
REACH = float(os.environ.get("REACH", "0.012")); SKIN_SEAM = float(os.environ.get("SKIN_SEAM", "0.8")); REACH_HEAD = float(os.environ.get("REACH_HEAD", "0.02"))
h = G.Hero(SRC + ".glb"); V, N, U, F, J, W = [np.asarray(x).copy() for x in (h.V, h.N, h.UV, h.F, h.J, h.W)]; n0 = len(V)
j, b = G.load(SRC + ".glb"); prim = j["meshes"][next(n["mesh"] for n in j["nodes"] if "mesh" in n and "skin" in n)]["primitives"][0]
assert "COLOR_0" not in prim["attributes"] and not prim.get("targets"), "close_gaps.py writes geometry only: no vertex colours or face shapes"
jn = h.jnames; hd = jn.index("Head"); H = V[:, 1].max()
wb = G.weld(V); nw = wb.max() + 1; rep = np.zeros(nw, int); rep[wb[::-1]] = np.arange(len(V))[::-1]; P = V[rep]
wv = wb[F]
_, comp = connected_components(coo_matrix((np.ones(len(F) * 3), (wv.ravel(), np.repeat(wv[:, :1], 3, 1).ravel())), shape=(nw, nw)), directed=False)
tcomp = comp[wv[:, 0]]
headw = np.where(J == hd, W, 0).sum(1)
main = np.bincount(tcomp[headw[F].mean(1) > .5]).argmax()
ed = defaultdict(list); und = defaultdict(int); nb = defaultdict(set)
for f, t in enumerate(wv):
    for a, c in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])): ed[(a, c)].append(f); und[(min(a, c), max(a, c))] += 1; nb[a].add(c); nb[c].add(a)
opn = {(a, c): fs[0] for (a, c), fs in ed.items() if und[(min(a, c), max(a, c))] == 1}
out = defaultdict(list)
for (a, c) in opn: out[a].append(c)
loops, used = [], set()
for (a, c) in opn:                      # traced edge by edge: a point where two openings touch keeps both loops whole
    if (a, c) in used: continue
    used.add((a, c)); l = [a]; x = c; closed = False
    while len(l) < 4000:
        if x == a: closed = True; break
        l.append(x); nxt = next((y for y in out[x] if (x, y) not in used), None)
        if nxt is None: break
        used.add((x, nxt)); x = nxt
    loops.append((l, closed))
tree = cKDTree(P)
nV, nN, nU, nJ, nW, nF = [], [], [], [], [], []
def addv(i, p=None, n=None, uv=None, jj=None, ww=None):
    nV.append(V[i] if p is None else p); nN.append(N[i] if n is None else n); nU.append(U[i] if uv is None else uv)
    nJ.append(J[i] if jj is None else jj); nW.append(W[i] if ww is None else ww); return n0 + len(nV) - 1
def corner(f, w):   # the vertex of triangle f at welded point w (its own UV and normal)
    return next(v for v in F[f] if wb[v] == w)
# mouth level: the lowest point of the largest open loop on the head piece that has another piece close inside it (lips over teeth)
mouth_y = None
for l, closed in loops:
    if closed and comp[l[0]] == main and len(l) >= 30:
        q = P[l]
        if q[:, 2].mean() < .03: continue                                   # the face side
        d, ix = tree.query(q, k=16); od = [min([dd for dd, ii in zip(d[r], ix[r]) if comp[ii] != main] + [9]) for r in range(len(q))]
        if np.median(od) < .01: mouth_y = q[:, 1].min() if mouth_y is None else min(mouth_y, q[:, 1].min())
print("head piece", main, "mouth bottom y", None if mouth_y is None else round(float(mouth_y), 3))
# ---- 1 holes with nothing behind
capped = set(); ncap = 0
for l, closed in loops:
    if not closed or len(l) < 3: continue
    q = P[l]; L = np.linalg.norm(np.diff(np.r_[q, q[:1]], axis=0), axis=1).sum()
    if L > MAXLOOP: continue
    near = tree.query_ball_point(q, BEHIND)
    if any(comp[i] != comp[l[0]] for ns in near for i in ns): continue
    m = q.mean(0); fs = [opn[(l[i], l[(i + 1) % len(l)])] for i in range(len(l))]
    nm = N[[corner(fs[i], l[i]) for i in range(len(l))]].mean(0); nm /= np.linalg.norm(nm) + 1e-12
    jw = defaultdict(float)
    for w in l:
        for jj, ww in zip(J[rep[w]], W[rep[w]]): jw[int(jj)] += ww
    top = sorted(jw.items(), key=lambda x: -x[1])[:4]; cj = np.array([t[0] for t in top] + [0] * (4 - len(top))); cw = np.array([t[1] for t in top] + [0.] * (4 - len(top))); cw /= cw.sum()
    for i in range(len(l)):
        a, c = l[i], l[(i + 1) % len(l)]; f = fs[i]; ia, ic = corner(f, a), corner(f, c)
        cc = addv(ia, p=m, n=nm, uv=U[F[f]].mean(0), jj=cj, ww=cw)
        nF.append([addv(ic), addv(ia), cc])          # the open edge runs a->c in its triangle: the cap takes c->a
    capped.update(l); ncap += 1
    if os.environ.get("LIST"): print("  cap piece %d len %.3f centre %s" % (comp[l[0]], L, np.round(m, 3).tolist()))
print("holes capped:", ncap)
# ---- 2 seams
zb = [jn.index(x) for x in CFG["stitch_bones"] if x in jn]
inzone_guard = np.isin(J, zb) & (W > .3)
def hopset(w, k=HOPS):
    s = {w}; fr = [w]
    for _ in range(k):
        fr = [y for x in fr for y in nb[x] if y not in s]; s.update(fr)
    return s
def same_skin(u, v):   # share of skinning two vertices have in common: a strip between them does not stretch in motion
    wu = defaultdict(float); s = 0.
    for jj, ww in zip(J[u], W[u]): wu[int(jj)] += ww
    for jj, ww in zip(J[v], W[v]): s += min(wu.get(int(jj), 0.), ww); wu[int(jj)] = max(0., wu.get(int(jj), 0.) - ww)
    return s
LINING = .006
def mate(w, pc, lining):
    """The point an open edge's corner is zipped to: for a lining, the guard point right over it on the same piece (facing the
    other way, within LINING); for a seam, the nearest point of another piece within REACH. Both must move with it."""
    best = None; near = hopset(w, 2)
    for i in tree.query_ball_point(P[w], LINING if lining else (REACH_HEAD if pc == main else REACH)):
        if i in near or (comp[i] == pc) != lining: continue
        if lining and N[rep[w]] @ N[rep[i]] > -.3: continue
        if same_skin(rep[w], rep[i]) < (SKIN if lining else SKIN_SEAM): continue
        d = np.linalg.norm(P[i] - P[w])
        if best is None or d < best[0]: best = (d, i)
    return None if best is None else best[1]
nst = 0
for l, closed in loops:
    if set(l) & capped: continue
    pc = comp[l[0]]; ids = list(range(len(l) if closed else len(l) - 1)); lining = pc != main
    def zone(w):
        if pc == main:   # below the mouth, and the sides of the face below the eyes (beside the jaw pieces), never the lips or eyelids
            if mouth_y is None: return False
            q = P[w]; return q[1] < mouth_y - .005 or (q[1] < mouth_y + .1 and abs(q[0]) > .045 and q[2] < .06)
        return bool(inzone_guard[rep[w]].any())
    mt = {w: mate(w, pc, lining) for w in l if zone(w)}
    for i in ids:
        a, c = l[i], l[(i + 1) % len(l)]; ma, mc = mt.get(a), mt.get(c)
        if ma is None or mc is None: continue
        f = opn[(a, c)]; ia, ic = corner(f, a), corner(f, c)
        nF.append([addv(ic), addv(ia), addv(rep[ma], uv=U[ia], n=N[ia])]); nst += 1          # c, a, a's mate
        if mc != ma: nF.append([addv(ic), addv(rep[ma], uv=U[ic], n=N[ic]), addv(rep[mc], uv=U[ic], n=N[ic])])   # c, a's mate, c's mate
print("seam strips:", nst)
# ---- 3 collar lip
neck = P[(headw[rep] > .5)]; nc = neck.mean(0) if len(neck) else np.zeros(3)
lipv = set()
for f in np.where(tcomp != main)[0]:
    t = F[f]; cen = V[t].mean(0); nt = N[t].mean(0)
    if nt[1] < LIP_UP or not (mouth_y is not None and mouth_y - .09 < cen[1] < mouth_y - .02): continue
    r = cen[[0, 2]] - nc[[0, 2]]
    if np.linalg.norm(r) > .11: continue
    near_head = [any(comp[i] == main for i in tree.query_ball_point(V[v], .015)) for v in t]
    if not all(near_head) or max(np.linalg.norm(V[t[k]] - V[t[(k + 1) % 3]]) for k in range(3)) > .022: continue   # only the thin lip right at the neck skin
    lipv.update(t.tolist())
lipl = sorted(lipv); src = np.array([v for v in range(n0) if v not in lipv and comp[wb[v]] != main and N[v][1] < LIP_UP and abs(V[v][1] - (mouth_y or 0) + .05) < .06])
if len(lipl) and len(src):
    st = cKDTree(V[src]); _, ix = st.query(V[lipl])
    for v, k in zip(lipl, ix): N[v] = N[src[k]]           # shaded like the shirt just beside the lip
print("collar lip corners turned outward:", len(lipv))
# ---- write
V2 = np.r_[V, np.array(nV).reshape(-1, 3)]; N2 = np.r_[N, np.array(nN).reshape(-1, 3)]; U2 = np.r_[U, np.array(nU).reshape(-1, 2)]
J2 = np.r_[J, np.array(nJ).reshape(-1, 4)]; W2 = np.r_[W, np.array(nW).reshape(-1, 4)]; F2 = np.r_[F, np.array(nF, int).reshape(-1, 3)]
cr = np.linalg.norm(np.cross(V2[F2[:, 1]] - V2[F2[:, 0]], V2[F2[:, 2]] - V2[F2[:, 0]]), axis=1)
keep = np.r_[np.ones(len(F), bool), cr[len(F):] > 1e-9]    # no new zero-area triangle (its corners get a zero normal: model-pack test)
print("zero-area new triangles dropped:", int((~keep).sum())); F2 = F2[keep]
assert len(F2) <= 25000, f"over the 25000 triangle cap: {len(F2)}"
print(HERO, "vertices", n0, "->", len(V2), "triangles", len(F), "->", len(F2))
G.save(OUT + ".glb", j, bytearray(G.set_geometry(j, b, V2, N2, U2, J2, W2, F2)))
for x in ("albedo.jpg", "ao.jpg", "glow.png", "mat.png", "normal.jpg"):
    if os.path.exists(f"{SRC}_{x}") and SRC != OUT: shutil.copyfile(f"{SRC}_{x}", f"{OUT}_{x}")
