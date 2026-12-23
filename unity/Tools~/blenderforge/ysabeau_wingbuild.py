"""ysabeau_wingbuild.py SRC.glb DST.glb     (env YS_WING="name=value,..." tries other numbers)
Ysabeau's wings rebuilt as two wide pleated sails (L367 pass 17). Before: two flat fans standing up beside her head like ears
(real build 50573054358): edge-on to the battle camera, which sees an ally from the side and from behind, the two fans in
different colours, and dark shards at the right root.

What it does, on any GLB of her that has the rib chains sb_35..38 (left) and sb_70..73 (right) on spine_03:
  - removes every wing face (a face with a vertex on a rib joint) and its vertices; nothing else is touched: every other
    vertex keeps its values and its order (asserted), so it can be re-run after a body, face or texture change
  - poses the 8 rib chains: one root per wing on the shoulder blade, 3 equal bones and a tip per rib. The top rib (sb_38 /
    sb_73, the leading edge) rises diagonally outward as on her card, the lowest points out and down to her hip; the ribs
    are swept back by turns 45 and 25 degrees, so the sail is pleated, not a plane: every camera sees some of it face-on
    (a plane is edge-on to one camera; scored over all directions, the worst view shows 0.2 of the sail instead of 0)
  - builds each sail new: two faces (front and back, the shader culls back faces), 3 sectors a wing, each sector split by a
    slightly shorter middle line (a scalloped trailing edge) that rides the two ribs beside it half and half, so the sail
    closes like a hand fan when the ribs fold together; and a tapered square rod on every rib
  - all sail triangles take their colour from ONE clean patch of the painted parchment (the old sheets used 21 patches of
    different brightness, so the fans differed in colour), all rods from one rod strip. No texel is changed.
The old wing had 24 zero-area triangles on the right root mapped to grey single texels (the dark shards): they are gone.
Rods (L367 pass 18): each rod vertex takes the sail's normal on its side, so a rod is lit as the sail it lies on. Its narrow side
walls faced the sky and caught the light as a pale dotted line a pixel wide along the level ribs (real build 50746133902).
Run LAST on the shipped GLB (after ysabeau_fan / ysabeau_hair / the look scripts); it replaces ysabeau_wingroots.py."""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

P = dict(
    rx=0.10, ry=1.415, rz=-0.150,        # a wing's root on the shoulder blade (model space, metres; her back is at z -0.12, her hair at -0.21)
    # ribs from the lowest (sb_35 / sb_70) to the top one (sb_38 / sb_73): degrees above level, degrees swept back, length
    e0=-38, e1=-8, e2=22, e3=45,
    s0=45, s1=25, s2=45, s3=25,
    l0=0.60, l1=0.74, l2=0.82, l3=0.84,
    mid=0.93,                            # the middle line of a sector, as a share of the two ribs' mean length
    pu0=0.0, pv0=0.0, pu1=0.0, pv1=0.0,  # the painted panel patch (ysabeau_sailpaint.py prints it): u from a rib to mid-panel, v from the root to the edge; all 0 = the old one-triangle patch
    rodflat=0.25,                        # a rod stands this share of its width proud of the sail (1 = a square tube: its own shadow drew a comb-like fringe under every rib at a grazing sun, real build 50807400699)
    sdu=0.0, sdv=0.0,                    # the sail patch's UV offset (ysabeau_sailcalm.py prints it: the copy inside her calm rect)
    sky=1.0, panel=0.5,                  # every wing normal is the sky, tipped this much toward its panel's rearward normal (see SKY below)
    rod0=0.012, rod1=0.008, lead=1.25,   # rod half-width at the root and at the tip; the leading spar is thicker (a 6 mm tip was under a pixel at battle distance)
)
for kv in os.environ.get('YS_WING', '').split(','):
    if '=' in kv: k, v = kv.split('='); assert k in P, k; P[k] = float(v)
LEFT, RIGHT = ('sb_35', 'sb_36', 'sb_37', 'sb_38'), ('sb_70', 'sb_71', 'sb_72', 'sb_73')
# the painted parchment patch (UV, glTF): the old right wing's largest sector, drawn in to 0.7 about its centre (clean paint,
# AO over 235); and the old rod strip (5 texels wide)
SAIL_UV = np.array([[0.4117, 0.5745], [0.4900, 0.4625], [0.4117, 0.4506]]); SAIL_UV = SAIL_UV.mean(0) + 0.7 * (SAIL_UV - SAIL_UV.mean(0)) + np.array([P['sdu'], P['sdv']])
# Rods (L367 pass 20): every rod vertex maps to ONE texel. The old strip (5 texels wide, 195 long) was clean in the albedo but
# not in the other maps: along it the 256 px AO map runs 114..254 and the normal map tilts up to 10 degrees, which drew a
# pale dashed line along every rib (real build 50779383497, turntable 1 and 141). The texel is a plain dark brown one inside
# her calm rect (Client/HeroModels.CalmEdgeOf, where edge-on surfaces take no rim or edge light), found in the albedo
# beside SRC so a repack of that block moves it too; ROD_UV is the fallback (body pass 10's atlas).
def calm_rect():   # her calm rect, read from the client so a moved rect is followed (as ysabeau_sailcalm.py / ysabeau_sailpaint.py do)
    import re
    try:
        cs = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Sigilbound', 'Client', 'HeroModels.cs'), encoding='utf8').read()
        m = re.search(r'\["ysabeau"\] = new CalmEdge \{ rect = new Vector4\(([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f\)', cs[cs.index('CalmEdgeOf ='):]); return tuple(float(x) for x in m.groups())
    except Exception as e:
        print('wingbuild: calm rect from the fallback (', e, ')'); return (0.0, 0.25, 0.40430, 0.75)
CALM = calm_rect(); ROD_RGB = (45, 30, 8); ROD_UV = (0.3813, 0.5610)
def rod_texel(src):
    try:
        from PIL import Image
        im = np.asarray(Image.open(os.path.splitext(src)[0] + '_albedo.jpg').convert('RGB')).astype(float)
    except Exception as e:
        print('wingbuild: rod texel from the fallback', ROD_UV, '(', e, ')'); return ROD_UV
    H, W = im.shape[:2]; best = None
    for y in range(int(CALM[1] * H) + 8, int(CALM[3] * H) - 20, 2):
        for x in range(int(CALM[0] * W) + 8, int(CALM[2] * W) - 20, 2):
            blk = im[y:y + 12, x:x + 12].reshape(-1, 3); sd = blk.std(0).max()
            if sd < 5:
                sc = np.abs(blk.mean(0) - ROD_RGB).sum() + sd
                if best is None or sc < best[0]: best = (sc, (x + 6) / W, (y + 6) / H)
    if best is None or best[0] > 30: print('wingbuild: no plain dark brown block in the calm rect, fallback', ROD_UV); return ROD_UV
    print('wingbuild: rod texel %.4f %.4f (colour distance %.1f)' % (best[1], best[2], best[0])); return (best[1], best[2])

src, dst = sys.argv[1:3]
PANEL = P['pu1'] != P['pu0']
if PANEL: SAIL_UV = np.array([[P['pu0'], P['pv0']], [P['pu1'], P['pv0']], [P['pu1'], P['pv1']], [P['pu0'], P['pv1']]])   # for the calm test below
_ru, _rv = rod_texel(src); ROD_U, ROD_V = (_ru, _ru), (_rv, _rv)
j, b = G.load(src); b = bytearray(b); h = G.Hero(src)
Gm = h.globals_(h.rest); names = h.names; jn = h.jnames
ribj = [k for k, n in enumerate(jn) if n[:5] in LEFT + RIGHT]; assert len(ribj) == 24, len(ribj)
wsb = sum(np.where(np.isin(h.J[:, k], ribj), h.W[:, k], 0) for k in range(4))
wingf = (wsb[h.F] > 0).any(1); wingv = np.zeros(len(h.V), bool); wingv[h.F[wingf]] = True
assert (wsb[wingv] > 0).all() and not wingv[h.F[~wingf]].any(), 'a wing vertex is shared with the body'
keep = ~wingv; remap = np.cumsum(keep) - 1
V0, N0, UV0, J0, W0, F0 = h.V[keep], h.N[keep], h.UV[keep], h.J[keep], h.W[keep], remap[h.F[~wingf]]

# 1. the rib chains: rest rotations cleared, each bone along its rib (model space -> spine_03's frame)
a3 = names.index('spine_03'); R3 = Gm[a3][:3, :3]; p3 = Gm[a3][:3, 3]
def rib_dir(c, s):
    e, sw = math.radians(P[f'e{c}']), math.radians(P[f's{c}'])
    return np.array([s * math.cos(e) * math.cos(sw), math.sin(e), -math.cos(e) * math.sin(sw)])
root = {s: np.array([s * P['rx'], P['ry'], P['rz']]) for s in (1, -1)}
for s, ns in ((1, LEFT), (-1, RIGHT)):
    for c, n in enumerate(ns):
        d = rib_dir(c, s); seg = P[f'l{c}'] / 3
        for k in range(4):
            ni = names.index(f'{n}_{k}'); nd = j['nodes'][ni]
            assert names[h.parent[ni]] == ('spine_03' if k == 0 else f'{n}_{k - 1}')
            nd['rotation'] = [0.0, 0.0, 0.0, 1.0]; nd.pop('scale', None); nd.pop('matrix', None)
            nd['translation'] = [float(x) for x in (R3.T @ ((root[s] - p3) if k == 0 else d * seg))]

# 2. the sails and rods
V, N, UV, J, W, F = [], [], [], [], [], []; sheets, rodsf, rodn, rodt = [], [], [], []
def add(p, uv, joints):   # joints: [(joint index, weight)]
    V.append(p); UV.append(uv); jj = [q for q, _ in joints] + [0] * (4 - len(joints)); ww = [w for _, w in joints] + [0.0] * (4 - len(joints))
    J.append(jj); W.append(ww); N.append([0.0, 0.0, 0.0]); return len(V) - 1
def tri(a, c, d): F.append([a, c, d])
for s, ns in ((1, LEFT), (-1, RIGHT)):
    D = [rib_dir(c, s) for c in range(4)]; L = [P[f'l{c}'] for c in range(4)]
    jk = lambda c, k: jn.index(f'{ns[c]}_{min(k, 2)}')
    # columns of a sail: rib 0, middle, rib 1, middle, rib 2, middle, rib 3; rows: 0 (the root) .. 3 (the edge)
    cols = []
    for c in range(4):
        cols.append(('rib', c))
        if c < 3: cols.append(('mid', c))
    def point(col, k):
        kind, c = col
        if kind == 'rib': return root[s] + D[c] * (L[c] * k / 3), [(jk(c, k), 1.0)]
        dm = D[c] + D[c + 1]; dm /= np.linalg.norm(dm)
        return root[s] + dm * (P['mid'] * (L[c] + L[c + 1]) / 2 * k / 3), [(jk(c, k), 0.5), (jk(c + 1, k), 0.5)]
    def uv_of(ci, k):   # the sector's corner of the patch at the root, its edge at the far side; columns alternate so a middle line maps to the patch's middle
        t = k / 3 * (P['mid'] if cols[ci][0] == 'mid' else 1.0); x = (ci % 4) / 2 if ci % 4 < 3 else 0.5   # 0, .5, 1, .5, 0, .5, 1
        if PANEL:   # the painted panel: every rib column on the patch's rib side, every middle line on its mid-panel side (the paint is its own mirror), root to edge along v
            return np.array([P['pu1'] if cols[ci][0] == 'mid' else P['pu0'], P['pv0'] + (P['pv1'] - P['pv0']) * k / 3])
        return SAIL_UV[0] + t * ((1 - x) * (SAIL_UV[1] - SAIL_UV[0]) + x * (SAIL_UV[2] - SAIL_UV[0]))
    for face in (1, -1):   # front (+z when the wing is flat), back
        f0 = len(F); idx = {}
        for ci, col in enumerate(cols):
            for k in range(4):
                if k == 0 and ci > 0: idx[ci, 0] = idx[0, 0]; continue
                p, jw = point(col, k)
                if k == 0: jw = [(jk(0, 0), 1.0)]
                idx[ci, k] = add(p, uv_of(ci, k), jw)
        for ci in range(len(cols) - 1):
            for k in range(3):
                a, c_, d_, e_ = idx[ci, k], idx[ci + 1, k], idx[ci + 1, k + 1], idx[ci, k + 1]
                quads = [(a, d_, e_)] if k == 0 else [(a, c_, d_), (a, d_, e_)]
                for t in quads: tri(*t)
        sheets.append((f0, len(F), face))
    # rods: a tapered square tube along each rib, each ring on its joint
    for c in range(4):
        d = D[c]; u = np.cross(d, [0.0, 0.0, 1.0]); u /= np.linalg.norm(u); w = np.cross(d, u); th = P['lead'] if c == 3 else 1.0
        rings = []
        for k in range(4):
            r = th * (P['rod0'] + (P['rod1'] - P['rod0']) * k / 3); cen = root[s] + d * (L[c] * k / 3); ring = []
            for q in range(4):
                ang = math.pi / 4 + q * math.pi / 2; off = (math.cos(ang) * u + math.sin(ang) * P['rodflat'] * w) * r
                # each side of the tube has its own vertices (hard edges): corner q is used by side q and side q - 1
                ring.append([add(cen + off, [ROD_U[0] + (ROD_U[1] - ROD_U[0]) * (m % 2), ROD_V[0] + (ROD_V[1] - ROD_V[0]) * k / 3], [(jk(c, k), 1.0)]) for m in range(2)])
                rodn.extend((i, w * (1.0 if math.sin(ang) > 0 else -1.0)) for i in ring[-1])
            rings.append(ring)
        f0 = len(F)
        for k in range(3):
            for q in range(4):
                a, c_ = rings[k][q][0], rings[k][(q + 1) % 4][1]; d_, e_ = rings[k + 1][(q + 1) % 4][1], rings[k + 1][q][0]
                tri(a, c_, d_); tri(a, d_, e_)
        t0 = add(root[s] + d * (L[c] + 0.004), [ROD_U[0], ROD_V[1]], [(jk(c, 3), 1.0)])   # a small point closes the tip
        rodt.append(t0)
        for q in range(4): tri(rings[3][q][0], rings[3][(q + 1) % 4][1], t0)
        rodsf.append((f0, len(F), root[s], d))
V, N, UV, J, W, F = np.array(V), np.array(N), np.array(UV), np.array(J), np.array(W), np.array(F)
# normals: smooth over each sheet and each rod side (area-weighted); a rod's outward test fixes its winding
def face_n(): return np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
fn = face_n()
for f0, f1, face in sheets:   # a sheet's front faces +z, its back -z
    if fn[f0:f1, 2].sum() * face < 0: F[f0:f1] = F[f0:f1, ::-1]
for f0, f1, r0, d in rodsf:   # a rod's sides face away from its axis
    cen = V[F[f0:f1]].mean(1) - r0; out = cen - np.outer(cen @ d, d)
    flip = (fn[f0:f1] * out).sum(1) < 0; F[f0:f1][flip] = F[f0:f1][flip][:, ::-1]
fn = face_n()
for k in range(3): np.add.at(N, F[:, k], fn)
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
# a rod is lit as the sail it lies on: its narrow side walls faced the sky and caught the light as a pale dotted line a
# pixel wide along the level ribs (real build 50746133902, hero screen). Every rod vertex takes the sail's own normal on its side.
for i, n in rodn: N[i] = n / np.linalg.norm(n)
for i in rodt: N[i] = N[i - 1]
# SKY (L367 pass 20, 21): the two faces of a sail had opposite normals, so the sun lit one face and not the other: one wing
# bright cream, the other brown (real builds 50779383497, 50793245030; leaning each face's own normal 0.5 toward the sky
# left a ratio of 1.5 and more). Two more things followed from the opposite normals: the shadow pass moves each face along
# its own normal, so the face turned from the sun was drawn into the shadow map IN FRONT of its twin and striped it
# (stair-stepped shadow edges on the sails), and the leaned face turned from the sun was bright enough to show its twin's
# shadow. Now both faces of the sail, and the rods, share ONE normal per vertex: the sky, tipped P['panel'] toward the
# panel's own rearward normal. Both faces take the same light (ratio 1 between the faces of a sail), the shadow pass moves
# both the same way (down, away from a sun overhead), and the panels still differ a little from each other and between the
# wings. The shader's edge terms count a camera-facing surface as facing whatever its normal says (kEdgeTrue), so no rim.
# ...but ONLY with the sail inside her calm rect (ysabeau_sailcalm.py, P sdu / sdv): a shared sky normal points away from a
# camera in front (the hero page), SigilCharacterPainted reads that as an edge (nv 0) and lays rim, sheen and the studio
# kick over the whole sail. Inside the rect at keep 0 those are off. Outside it the faces keep their own normals, leaned
# 0.5 to the sky, as in the accepted build 50793245030.
calm_sail = bool(((SAIL_UV[:, 0] > CALM[0]) & (SAIL_UV[:, 0] < CALM[2]) & (SAIL_UV[:, 1] > CALM[1]) & (SAIL_UV[:, 1] < CALM[3]) & (1 - SAIL_UV[:, 1] > CALM[1]) & (1 - SAIL_UV[:, 1] < CALM[3])).all())
print('wingbuild: sail', 'inside the calm rect: both faces share a sky normal' if calm_sail else 'outside the calm rect: each face keeps its own normal, leaned 0.5 to the sky')
if not calm_sail:
    N = N + np.array([0.0, 0.5, 0.0]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
elif P['sky'] > 0:
    rear = N * np.where(N[:, 2:3] > 0, -1.0, 1.0)   # the panel normal, pointing behind her
    N = np.array([0.0, P['sky'], 0.0]) + P['panel'] * rear; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)

nb = len(V0); V2 = np.vstack([V0, V]).astype(np.float32); N2 = np.vstack([N0, N]); UV2 = np.vstack([UV0, UV]); J2 = np.vstack([J0, J]); W2 = np.vstack([W0, W]); F2 = np.vstack([F0, F + nb])
G.save(dst, j, b)   # nodes first, so the new rest globals can be read back
h2 = G.Hero(dst); G2 = h2.globals_(h2.rest); IBM = h.IBM.copy()
for k in ribj: IBM[k] = np.linalg.inv(G2[h.joints[k]])
sk = j['skins'][j['nodes'][next(i for i, n in enumerate(j['nodes']) if 'mesh' in n and 'skin' in n)]['skin']]
G.write_acc(b, j, sk['inverseBindMatrices'], IBM.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32))
b = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2)
G.save(dst, j, b)

# checks: the body is untouched, the bind pose skins back onto the rest, rods face outward, no empty triangle
h3 = G.Hero(dst); P3, _ = h3.skin()
assert np.array_equal(h3.V[:nb], h.V[keep]) and np.array_equal(h3.J[:nb], h.J[keep]) and np.array_equal(h3.UV[:nb], h.UV[keep]) and np.array_equal(h3.F[:len(F0)], F0)
assert np.allclose(h3.N[:nb], h.N[keep], atol=1e-2) and np.allclose(h3.W[:nb], h.W[keep], atol=1e-2)
assert np.abs(P3 - h3.V).max() < 1e-4, np.abs(P3 - h3.V).max()
ar = np.linalg.norm(fn, axis=1) / 2; assert ar.min() > 1e-7, ar.min()
tips = {s: [root[s] + rib_dir(c, s) * P[f'l{c}'] for c in range(4)] for s in (1, -1)}
span = max(t[0] for t in tips[1]) - min(t[0] for t in tips[-1])
print(f'wing faces {int(wingf.sum())} -> {len(F)}, wing vertices {int(wingv.sum())} -> {len(V)}; body vertices {nb} unchanged')
print(f'ribs {", ".join(f"{P[f"l{c}"] * 100:.0f}" for c in range(4))} cm (lowest to top), span tip to tip {span * 100:.0f} cm, '
      f'top tip {max(t[1] for t in tips[1]):.2f} m, lowest tip {min(t[1] for t in tips[1]):.2f} m, deepest tip {-min(t[2] for t in tips[1]) * 100:.0f} cm behind her')
