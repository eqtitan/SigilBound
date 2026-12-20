# morw_vfill.py - Morwenna's right-arm V (real build 49176665108, L-notch pass 2): the pale upper-arm piece's top rim has a
# V-shaped dip next to the shoulder feathers; with the arm hanging (Spell_Simple_Idle, Idle, walk) the build sees through
# the dip to her dark side, a near-black window in the skin. morw_notch.py moved the feathers over the dip's mouth but left
# the dip. This step closes it with a small two-sided fan of new triangles over the dip, found where it shows: the pocket
# pixels of the build's own posed dump (closing of the hero's silhouette), the rim vertices that border it, a fan centre
# at their mean rest position. New vertices take the cuff's paint (the left rim vertex's UV) and blended rim weights.
#   python morw_vfill.py SRC.glb OUT.glb RIM.json      (rebuild: the saved rim, ordered round the dip)
#   python morw_vfill.py SRC.glb OUT.glb RIM.json DUMP.obj FID.npy POCKET.npy X0 Y0 [ROWMAX]   (find the rim from a build dump
#   rendered at its camera: FID = face id per pixel, POCKET = the dip's pixels in the X0,Y0 crop; writes RIM.json)
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
import json
src, out, rimp = sys.argv[1:4]
h = G.Hero(src); j, b = G.load(src); V, F, UV, Jn, W, N = h.V, h.F, h.UV, h.J, h.W, h.N
def find_rim():
  dump, fidp, pocp = sys.argv[4:7]; X0, Y0 = int(sys.argv[7]), int(sys.argv[8]); RM = int(sys.argv[9]) if len(sys.argv) > 9 else 30
  from scipy.ndimage import binary_dilation
  fid = np.load(fidp); poc = np.load(pocp).copy(); poc[RM:] = False
  cam = None; D = []
  for l in open(dump):
      if l.startswith('v '): D.append([float(x) for x in l.split()[1:4]])
      elif l.startswith('# cam'): cam = l.split()
  D = np.array(D); c = np.array(cam[3:6], float); fw = np.array(cam[7:10], float); up = np.array(cam[11:14], float); fov = float(cam[15]); asp = float(cam[17])
  fw /= np.linalg.norm(fw); rt = np.cross(up, fw); rt /= np.linalg.norm(rt); up = np.cross(fw, rt); tf = np.tan(np.radians(fov) / 2)
  d = D - c; z = d @ fw; px = ((d @ rt) / (z * tf * asp) * 0.5 + 0.5) * 1280 - X0; py = (0.5 - (d @ up) / (z * tf) * 0.5) * 720 - Y0
  ring = binary_dilation(poc, iterations=2) & ~poc
  fr = np.unique(fid[Y0:Y0 + poc.shape[0], X0:X0 + poc.shape[1]][ring]); fr = fr[fr >= 0]
  cand = np.unique(F[fr].ravel())
  pp = np.argwhere(poc)[:, ::-1] + 0.5   # (x, y)
  dist = np.array([np.min(np.hypot(pp[:, 0] - px[v], pp[:, 1] - py[v])) for v in cand])
  rim = cand[dist < 1.6]
  # one vertex per welded position, nearest the camera
  key = {}
  for v in rim:
      k = tuple(np.round(V[v] / 1e-5).astype(int))
      if k not in key or z[v] < z[key[k]]: key[k] = v
  rim = np.array(list(key.values()))
  # keep the rim on the band itself: points seen THROUGH the dip (the back of the shoulder, 6 cm deeper) made the fan a
  # blade from the band to the back (first reviewer: spikes and fins in Defeat_Slump, Death01, Spell back views)
  med = np.median(V[rim], 0); rim = rim[np.linalg.norm(V[rim] - med, axis=1) < 0.03]
  cx, cy = pp.mean(0); ang = np.arctan2(py[rim] - cy, px[rim] - cx); rim = rim[np.argsort(ang)]
  print('pocket px', poc.sum(), 'rim verts', len(rim))
  json.dump({'rim': [int(v) for v in rim], 'pale_uv_from': int(rim[np.argmin(px[rim])])}, open(rimp, 'w')); return rim, int(rim[np.argmin(px[rim])])
if len(sys.argv) > 4: rim, palev = find_rim()
else: d0 = json.load(open(rimp)); rim, palev = np.array(d0['rim']), d0['pale_uv_from']
ctr = V[rim].mean(0); nv = len(V); k = len(rim)
# the fan gets its own copies of the rim vertices (same position, weights and normal) so it takes one paint: the cuff's
# (the rim vertex furthest from the feathers, leftmost in the shot); sharing the rim's UVs dragged feather texels in
pale = UV[palev]
w = np.zeros(len(h.jnames))
for v in rim:
    for q in range(4): w[int(Jn[v, q])] += W[v, q]
top = np.argsort(-w)[:4]; ww = w[top] / w[top].sum()
nrm = N[rim].mean(0); nrm /= np.linalg.norm(nrm)
# two-sided by two vertex sets, front and back, each with its own normal: one set under both windings had its rebuilt
# normal cancel to zero (the game's -renormal shot rebuilds normals from the triangles), and bloom blew the spot out
# white (real build 49185980444, L327)
fc = np.cross(V[rim[0]] - ctr, V[rim[1]] - ctr); flip = (fc @ nrm) < 0
blkV = np.r_[ctr[None], V[rim]]; blkJ = np.r_[top[None].astype(Jn.dtype), Jn[rim]]; blkW = np.r_[ww[None].astype(W.dtype), W[rim]]
blkN = np.r_[nrm[None], N[rim]]
Vn = np.r_[V, blkV, blkV]; UVn = np.r_[UV, np.repeat(pale[None], 2 * (k + 1), 0)]
Jn2 = np.r_[Jn, blkJ, blkJ]; W2 = np.r_[W, blkW, blkW]; N2 = np.r_[N, blkN, -blkN]
tri = []
for base, back in ((nv, False), (nv + k + 1, True)):
    ids = base + 1 + np.arange(k)
    for a, bb in zip(ids, np.roll(ids, -1)):
        t = [base, a, bb] if (flip == back) else [base, bb, a]   # front faces wind with nrm, back faces against it
        tri.append(t)
F2 = np.r_[F, np.array(tri, F.dtype)]
nb = G.set_geometry(j, b, Vn, N2, UVn, Jn2, W2, F2); G.save(out, j, nb); print("added", len(tri), "triangles,", 2 * (k + 1), "vertices")
