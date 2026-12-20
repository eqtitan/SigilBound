"""ysabeau_wingroots.py SRC.glb DST.glb [UP OUT BACK SCALE INSET ROLL [FACE]]   (metres, metres, metres, factor, factor, degrees, 0-1)
Ysabeau's fan wings (L367 pass 13): both fans grew from one point in the middle of her back, 75 cm long, so a card-like
upright spread put the membranes through her sword arm (175 crossing frames at Lift 70 / Sweep 10) and the zero-crossing
setting (Lift 40 / Sweep 60) put both fans on one side from 3/4 views. This moves each fan's root up and out onto its own
shoulder blade and shortens the fan about its root, in the MODEL:
  - wing vertices (every face with a vertex on an sb_35..38 / sb_70..73 rib): p' = root' + SCALE * (p - root)
  - the rib chain nodes: each root node moves with its fan, each later joint's offset is scaled; inverse binds follow
  - apex vertices that rode the OTHER fan's root joint (both roots were one point, so it never showed) go to their own fan's
  - each fan turns ROLL degrees in its own plane (lowest rib out and up), so the fan opens up and out from the shoulder as on her card
  - FACE (pass 15): each fan turns about the vertical until its plane faces straight back (FACE 1), the two fans in one plane
    like the card's spread wings, so neither is edge-on from the hero screen (az 20) or the clip camera (az 55, el 33)
  - every membrane sheet gets flat normals (pass 15)
  - each membrane sector's UV island is drawn in about its centre to INSET of its size: the sectors are painted with dark
    edges that meet at the apex, and the apex sat on the island's corner, where the 256 px AO map bleeds in the black
    neighbour patches: 78% of the fan's first tenth sampled AO under half and 88% sampled paint under the shader's
    dark-paint band (linear luminance 0.07), which the game lifts and rims: a hard dark wedge at the fan root (build 50526835247)
Geometry and UVs only: no vertex is added or removed, textures are untouched, every non-wing vertex stays byte-identical (asserted).
Run LAST on the shipped GLB (after ysabeau_fan / ysabeau_hair / the look scripts). It was run twice, and a rebuild repeats both:
  pass 13:  ysabeau_wingroots.py SRC DST                              (the defaults: 0.07 0.10 0.02 0.75 0.7 30)
  pass 15:  ysabeau_wingroots.py DST DST 0 0 0.03 1 1 20 1            (3 cm further back, 20 degrees more roll, facing back)"""
import sys, numpy as np, glb_io as G

src, dst = sys.argv[1:3]
UP, OUT, BACK, SCALE, INSET, ROLL = [float(x) for x in sys.argv[3:9]] if len(sys.argv) >= 9 else (0.07, 0.10, 0.02, 0.75, 0.7, 30.0)
FACE = float(sys.argv[9]) if len(sys.argv) > 9 else 0.0
NARROW = 0.3 if INSET < 1 else 1.0
LEFT, RIGHT = ('sb_35', 'sb_36', 'sb_37', 'sb_38'), ('sb_70', 'sb_71', 'sb_72', 'sb_73')

j, b = G.load(src); b = bytearray(b); h = G.Hero(src)
prim = j['meshes'][0]['primitives'][0]; at = prim['attributes']
Gm = h.globals_(h.rest)
jl = [k for k, n in enumerate(h.jnames) if n[:5] in LEFT]; jr = [k for k, n in enumerate(h.jnames) if n[:5] in RIGHT]
wl = sum(np.where(np.isin(h.J[:, k], jl), h.W[:, k], 0) for k in range(4)); wr = sum(np.where(np.isin(h.J[:, k], jr), h.W[:, k], 0) for k in range(4)); wsb = wl + wr
wingf = (wsb[h.F] > 0).any(1); wingv = np.zeros(len(h.V), bool); wingv[h.F[wingf]] = True
assert (wsb[wingv] > 0).all(), 'a wing face has a vertex off the ribs'
root = {s: Gm[h.names.index(n + '_0')][:3, 3] for s, n in ((1, 'sb_35'), (-1, 'sb_70'))}
for s, names in ((1, LEFT), (-1, RIGHT)):
    for n in names: assert np.allclose(Gm[h.names.index(n + '_0')][:3, 3], root[s], atol=1e-5)
# side of each wing face: the side its outer (non-apex) vertices lie on
far = np.minimum(np.linalg.norm(h.V - root[1], axis=1), np.linalg.norm(h.V - root[-1], axis=1)) > 0.03
side = np.zeros(len(h.V), int)
for f in h.F[wingf]:
    o = [i for i in f if far[i]]
    if o: s = 1 if np.mean(h.V[o, 0]) > 0 else -1
    else: s = 1 if wl[f].sum() > wr[f].sum() else -1   # a 1 mm rod cap on the root: stays with the fan whose joint it rides
    for i in f:
        assert side[i] in (0, s), 'a vertex is shared by both fans'
        side[i] = s
assert (side[wingv] != 0).all() and (side[~wingv] == 0).all()

# 1. apex vertices riding the other fan's joints -> the same rib of their own fan
J = h.J.copy(); mirror = {}
for a, c in zip(LEFT, RIGHT):
    for k in range(3):
        ia, ic = h.jnames.index(f'{a}_{k}'), h.jnames.index(f'{c}_{k}'); mirror[ia] = ic; mirror[ic] = ia
moved = 0
for i in np.where(wingv)[0]:
    for k in range(4):
        if h.W[i, k] > 0 and ((side[i] == 1 and J[i, k] in jr) or (side[i] == -1 and J[i, k] in jl)):
            assert not far[i], 'a vertex away from the root rides the other fan'
            J[i, k] = mirror[J[i, k]]; moved += 1
# 2. positions
V = h.V.copy(); delta = {s: np.array([s * OUT, UP, -BACK]) for s in (1, -1)}
def tipdir(n): d = Gm[h.names.index(n + '_3')][:3, 3] - Gm[h.names.index(n + '_0')][:3, 3]; return d / np.linalg.norm(d)
def axis_rot(n, a):
    K = np.array([[0, -n[2], n[1]], [n[2], 0, -n[0]], [-n[1], n[0], 0]]); return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K
nL = np.cross(tipdir('sb_35'), tipdir('sb_38')); nL /= np.linalg.norm(nL); nR = np.cross(tipdir('sb_73'), tipdir('sb_70')); nR /= np.linalg.norm(nR)
assert nL[2] > 0 and nR[2] > 0 and np.allclose(nL * [-1, 1, 1], nR, atol=0.03), (nL, nR)
print('fan normal', np.round(nL, 3))
ROT = {1: axis_rot(nL, np.radians(ROLL)), -1: axis_rot(nR, -np.radians(ROLL))}   # each fan turns in its own plane, the lowest rib out and up
if FACE > 0:   # then about the vertical, FACE of the way to facing straight back (its normal loses its sideways part): the two fans in one plane
    yaw = FACE * np.arctan2(nL[0], nL[2]); ROT = {1: axis_rot(np.array([0, 1.0, 0]), -yaw) @ ROT[1], -1: axis_rot(np.array([0, 1.0, 0]), yaw) @ ROT[-1]}
N = h.N.copy()
for s in (1, -1):
    m = side == s; V[m] = root[s] + delta[s] + SCALE * (h.V[m] - root[s]) @ ROT[s].T; N[m] = h.N[m] @ ROT[s].T
# 3. nodes and inverse binds
R3 = Gm[h.names.index('spine_03')][:3, :3]
for s, names in ((1, LEFT), (-1, RIGHT)):
    for n in names:
        r0 = j['nodes'][h.names.index(n + '_0')]; assert h.names[h.parent[h.names.index(n + '_0')]] == 'spine_03'
        r0['translation'] = [float(x) for x in np.array(r0['translation']) + R3.T @ delta[s]]
        for k in (1, 2, 3):
            ni = h.names.index(f'{n}_{k}'); nd = j['nodes'][ni]; Rp = Gm[h.parent[ni]][:3, :3]   # the chain keeps its rest rotations
            nd['translation'] = [float(x) for x in SCALE * (Rp.T @ ROT[s] @ Rp @ np.array(nd['translation']))]
G.save(dst, j, b)   # nodes first, so the new rest globals can be read back
h2 = G.Hero(dst); G2 = h2.globals_(h2.rest); IBM = h.IBM.copy()
for k in jl + jr: IBM[k] = np.linalg.inv(G2[h.joints[k]])
# 4. apex UVs into their island
WF = h.F[wingf]; uw = G.weld(h.UV, 1e-4); isl = G.components(WF, uw)   # UV islands of the wing faces
UV = h.UV.copy(); ins = 0; done = np.zeros(len(h.V), bool)
for c in (np.unique(isl) if INSET < 1 else []):
    fs = WF[isl == c]; vs = np.unique(fs); ext = (h.UV[vs].max(0) - h.UV[vs].min(0)) * 1024
    if ext.min() < 12: continue   # a rod's strip, a few texels wide: left as painted
    a, b_, c_ = h.UV[fs[:, 0]], h.UV[fs[:, 1]], h.UV[fs[:, 2]]; ar = 0.5 * np.abs((b_ - a)[:, 0] * (c_ - a)[:, 1] - (b_ - a)[:, 1] * (c_ - a)[:, 0])
    cen = (((a + b_ + c_) / 3) * ar[:, None]).sum(0) / ar.sum()
    k = INSET if ext.min() >= 40 else NARROW   # a one-triangle sector 25 texels wide is under 8 texels wide for its first third
    assert not done[vs].any(); done[vs] = True; UV[vs] = cen + k * (h.UV[vs] - cen); ins += 1

# 5. flat membrane normals: each membrane island (by UV; rods are under 150 cm2) is a flat sheet, but the left fan's front
# sheet carried apex normals up to 135 degrees off its faces, so the shader's rim (1 - n.v) washed that fan pale (build 50565610424)
flat = 0; A3 = np.cross(V[WF[:, 1]] - V[WF[:, 0]], V[WF[:, 2]] - V[WF[:, 0]])
for c in np.unique(isl):
    m = isl == c
    if np.linalg.norm(A3[m], axis=1).sum() / 2 < 150e-4: continue
    acc = np.zeros((len(V), 3)); 
    for k in range(3): np.add.at(acc, WF[m][:, k], A3[m])
    vs = np.unique(WF[m]); N[vs] = acc[vs] / np.linalg.norm(acc[vs], axis=1, keepdims=True); flat += 1

sk = j['skins'][j['nodes'][next(i for i, n in enumerate(j['nodes']) if 'mesh' in n and 'skin' in n)]['skin']]
G.write_acc(b, j, at['POSITION'], V.astype(np.float32)); G.write_acc(b, j, at['NORMAL'], N); G.write_acc(b, j, at['JOINTS_0'], J)
G.write_acc(b, j, at['TEXCOORD_0'], UV); G.write_acc(b, j, sk['inverseBindMatrices'], IBM.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32))
G.save(dst, j, b)

# checks: nothing but the wings moved; the bind pose skins back onto the new rest
h3 = G.Hero(dst); P3, _ = h3.skin()
assert np.array_equal(h3.V[~wingv], h.V[~wingv]) and np.array_equal(h3.J[~wingv], h.J[~wingv]) and np.array_equal(h3.UV[~wingv], h.UV[~wingv])
assert np.array_equal(h3.F, h.F) and np.allclose(h3.W, h.W)
assert np.abs(P3 - h3.V).max() < 1e-4, np.abs(P3 - h3.V).max()
ln = lambda hh, n: sum(np.linalg.norm(hh.rest[hh.names.index(f'{n}_{k}')][0]) for k in (1, 2, 3))
print(f'wing vertices {wingv.sum()} (left {(side == 1).sum()}, right {(side == -1).sum()}), faces {wingf.sum()}; {moved} apex weights to their own fan; {ins} membrane UV islands drawn in to {INSET} of their size ({NARROW} for one-triangle sectors)')
print(f'roots up {UP * 100:.1f} cm, out {OUT * 100:.1f} cm, back {BACK * 100:.1f} cm, fans rolled up {ROLL:.0f} deg, turned {FACE:.1f} of the way to facing back, {flat} membrane sheets given flat normals; longest rib {max(ln(h, n) for n in LEFT + RIGHT) * 100:.1f} -> {max(ln(h3, n) for n in LEFT + RIGHT) * 100:.1f} cm; non-wing vertices identical')
