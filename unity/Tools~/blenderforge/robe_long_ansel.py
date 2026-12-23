"""Ansel's floor-length robe (owner decision ansel-long-robe, option B, 2026-12-22): his card shows the crimson robe with its gold
stole bands down to the feet, the model stopped at the knee over dark trousers and brown boots.

    py robe_long_ansel.py SRC.glb OUT_DIR [--top 0.92] [--hem 0.035] [--seg 48] [--rings 7] [--chains 14] [--bones 3]

Adds a closed underskirt (outside + lining, joined at the waist and hem) from just inside the robe's knee-length hem down to the
floor, on a full ring of Skirt-kind spring chains sb_0..13 (the gown recipe, docs/sigilbound/art/GEAR_PHYSICS.md: the solver's
HoldThighR / HoldCalfR keep every chain outside the legs; ring_blend.py's back-seam blend is built in here). The legs it hides
(trouser and boot shafts between the boot feet and the robe) are removed and capped, so the hero stays in his Rare band. The
skirt takes his own robe's texels, no new paint: crimson quads a window of the tunic's crimson, the gold hem band and the two
stole columns on the front (5 deg wide) a window of its gold (a small painted cell blurred into its pale neighbours at battle
distance, build 51149152521). The trouser left above the cut takes crimson too (a kneel showed it dark at the lap). COLOR_0 as
his robe (green 0 = dark cloth, HeroModels.ClothLiftOf). Face shapes keep their deltas; new points get none.
Pure numpy (glb_io), no Blender. Run compress-textures.py heroes_hd afterwards.
"""
import os, sys, math, json, argparse, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("out_dir")
ap.add_argument("--top", type=float, default=0.92)
ap.add_argument("--waist", type=float, default=1.0, help="the skirt's top ring: a straight seam just outside the tunic, over its folded hem (the rings below and the chain joints keep their --top spacing)")
ap.add_argument("--over", type=float, default=0.006, help="how far outside the tunic the seam sits (m)"); ap.add_argument("--hem-start", type=float, default=0.62, help="the front/back kick grows from here down"); ap.add_argument("--hem", type=float, default=0.035)
ap.add_argument("--seg", type=int, default=48); ap.add_argument("--rings", type=int, default=7)
ap.add_argument("--chains", type=int, default=14, help="14, not 8 or 12: lying on the floor the cloth between two chains 45 deg apart curved 3-6 cm inside their line and went under the ground, and with 12 in the stole layout the gold hem still dipped 2-4 mm under it halfway across the 32 deg side gaps (L528); 14 x 3 + his 2 = 44 joints of the 48 budget"); ap.add_argument("--bones", type=int, default=3)
ap.add_argument("--margin", type=float, default=0.05, help="m between the legs (T-pose) and the skirt")
ap.add_argument("--flare", type=float, default=1.22, help="hem half-depth front/back over the top ring's (room for a step)")
ap.add_argument("--cut-top", type=float, default=0.55, help="legs are cut only below this (the tunic hem above stays whole)")
ap.add_argument("--keep-feet", type=float, default=-1.0, help="leg points below this stay; -1 = none: the boot feet poked up through the robe lying behind him in Defeat (build 51167702775); his card ends above the knee and the floor-length robe hides them in every clip")
ap.add_argument("--phase", type=float, default=-1.0, help="-1 (default): stole layout - chains at the front centre, under each stole column and at the back, the rest even. Else chain angles -pi + 2pi (k + phase) / K: 0 puts a chain under the front panel between the stole columns: with 0.5 the front cloth was half on each of two chains that the thighs push out to either side in a kneel, and its gold hem folded flat between them (Defeat, L528)")
ap.add_argument("--hem-band", type=float, default=0.045, help="m of gold hem at the bottom of the skirt")
ap.add_argument("--paint", default="88,220", help="w,h in pixels the panels are painted at (then fitted into their cells)")
ap.add_argument("--cell-side", default="978,346,36,304", help="atlas cell x,y,w,h for the side and back panels (free on Ansel's atlas, outside his soft-shade rect)")
ap.add_argument("--cell-front", default="978,78,40,164", help="atlas cell x,y,w,h for the front panel with the stole bands")
ap.add_argument("--band-x", default="0.063,0.155", help="front stole band inner,outer |x| in metres (measured on the tunic's texture at 0.9-1.1 m): the skirt's gold columns carry on from the stole at its width, the same |x| all the way down")
ap.add_argument("--tuck", type=float, default=0.96, help="the tunic below this height folds up into a straight hem here (its old knee-length apron hung over the skirt as torn gold-edged flaps at the hips and slits at the back, build 51183206983); 0 = keep it")
a = ap.parse_args()

src = a.src; base = src[:-4]
j, binb = G.load(src); binb = bytearray(binb)
h = G.Hero(src)
mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = prim["attributes"]
V, N, UV, J, W, F = h.V.copy(), h.N.copy(), h.UV.copy(), h.J.copy(), h.W.copy(), h.F.copy()
COL = G.acc(j, binb, at["COLOR_0"]).copy()
def acc_any(ai):
    """dense or sparse accessor (the face shapes are sparse)"""
    ac = j["accessors"][ai]
    if "bufferView" in ac: return G.acc(j, binb, ai).copy()
    out = np.zeros((ac["count"], G.NC[ac["type"]])); sp = ac.get("sparse")
    if sp:
        def raw(d, ctype, n, nc):
            bv = j["bufferViews"][d["bufferView"]]; o = bv.get("byteOffset", 0) + d.get("byteOffset", 0)
            return np.frombuffer(bytes(binb[o:o + n * nc * np.dtype(G.CT[ctype]).itemsize]), G.CT[ctype]).reshape(n, nc)
        ii = raw(sp["indices"], sp["indices"]["componentType"], sp["count"], 1).ravel()
        out[ii] = raw(sp["values"], ac["componentType"], sp["count"], G.NC[ac["type"]])
    return out
TG = [{k: acc_any(t[k]) for k in t} for t in prim.get("targets", [])]
jn = h.jnames; sk = j["skins"][0]
IBM = G.acc(j, binb, sk["inverseBindMatrices"]).reshape(-1, 16).copy()
nv0, nf0 = len(V), len(F)

# ---- the robe and the legs -------------------------------------------------------------------------------------------
dom = np.array([jn[J[i, W[i].argmax()]] for i in range(nv0)])
legb = np.isin(dom, ["thigh_l", "thigh_r", "calf_l", "calf_r", "foot_l", "foot_r", "ball_l", "ball_r"])
al = np.asarray(Image.open(base + "_albedo.jpg").convert("RGB")).astype(np.float32); AH, AW = al.shape[:2]
def tex(uv): return al[np.clip((uv[:, 1] * AH).astype(int), 0, AH - 1), np.clip((uv[:, 0] * AW).astype(int), 0, AW - 1)]
C = tex(UV)
red = (C[:, 0] > C[:, 2] * 1.6) & (C[:, 0] > C[:, 1] * 1.8) & (C[:, 0] > 45)   # crimson, not the brown boots
gold = (C[:, 0] > 120) & (C[:, 1] > 85) & (C[:, 2] < C[:, 1] * 0.75)
cx, cz = h.joint_global(h.globals_(h.rest), "pelvis")[[0, 2], 3]

# robe colour sample for the cloth: the robe's red points between hip and hem
robe_c = np.median(C[red & (V[:, 1] > 0.62) & (V[:, 1] < 0.95)], 0)
gold_c = np.median(C[gold & (V[:, 1] > 0.5) & (V[:, 1] < 1.2)], 0)
print("[robe] robe colour", robe_c.astype(int), "gold", gold_c.astype(int))
bi, bo = [float(x) for x in a.band_x.split(",")]
# ---- the tunic's lower part folds into a straight hem at --tuck: every non-leg point below it moves up into a 2 cm band there,
# no wider than the tunic just above, so the faces it carried lie flat along the hem (hidden) and the stole ends square on it
tucked = np.zeros(nv0, bool); stole_keep = tucked
if a.tuck > 0:
    rr0 = np.hypot(V[:, 0] - cx, V[:, 2] - cz)
    # the tunic's points below the line, the thigh-weighted flaps of its apron included (not the trousers or boots)
    G0 = h.globals_(h.rest); jp = lambda n_: G0[h.names.index(n_)][:3, 3]
    def capd(p, a_, b_):
        ab_ = jp(b_) - jp(a_); tt = np.clip(((p - jp(a_)) @ ab_) / (ab_ @ ab_), 0, 1); return np.linalg.norm(p - (jp(a_) + tt[:, None] * ab_), axis=1)
    offleg = np.minimum(capd(V, "thigh_l", "calf_l") - 0.136, capd(V, "thigh_r", "calf_r") - 0.131) > 0.025   # well off the thigh: tunic, not trouser (shaded hem trim fails the colour test)
    tk_m = (~legb | red | gold | offleg) & (V[:, 1] < a.tuck) & (V[:, 1] > a.cut_top) & (rr0 < 0.42)
    tk_m &= ~np.array([any(s_ in d_ for s_ in ("hand", "arm", "finger", "thumb", "index", "middle", "ring", "pinky", "prop")) for d_ in dom])   # not the censer
    wq = {}; wg = np.array([wq.setdefault(tuple(np.round(V[v] / 1e-4).astype(np.int64)), len(wq)) for v in range(nv0)])
    gt = np.zeros(len(wq), bool); np.logical_or.at(gt, wg, tk_m); tk_m = gt[wg]   # copies of one point at a UV seam fold together (else the seam opens)
    ab = ~legb & (V[:, 1] >= a.tuck) & (V[:, 1] < a.tuck + 0.04) & (rr0 < 0.3)
    stole_keep = tk_m & gold & (V[:, 2] > cz) & (np.abs(V[:, 0] - cx) > bi - 0.01) & (np.abs(V[:, 0] - cx) < bo + 0.01)
    ia = np.nonzero(ab)[0]; ang_ab = np.arctan2(V[ia, 0] - cx, V[ia, 2] - cz); r_ab = rr0[ia]
    idx = np.nonzero(tk_m)[0]; ymin = V[idx, 1].min(); J = J.copy(); W = W.copy()
    for v in idx:
        dx, dz = V[v, 0] - cx, V[v, 2] - cz; ang = math.atan2(dx, dz); r = math.hypot(dx, dz)
        d = np.abs((ang_ab - ang + math.pi) % (2 * math.pi) - math.pi); k = d < 0.25
        rc = r_ab[k].max() if k.any() else r; f_ = min(1.0, 0.94 * rc * (1 - 0.06 * (a.tuck - V[v, 1]) / max(a.tuck - ymin, 1e-9)) / max(r, 1e-9))   # 6-12% inside the tunic above, deeper for points from lower down: under the seam ring, never through it, and never a flat 180-degree fold whose faces cancel once prepare-models welds the split copies
        n_ = ia[np.argmin(d)]; J[v] = J[n_]; W[v] = W[n_]     # the folded hem moves with the tunic above it, not with a thigh
        V[v, 0] = cx + dx * f_; V[v, 2] = cz + dz * f_; V[v, 1] = a.tuck - 0.02 * (a.tuck - V[v, 1]) / max(a.tuck - ymin, 1e-9)   # a 2 cm band, not flat: a flat fold has up and down faces on shared points that cancel once prepare-models snaps them
    tucked = tk_m; legb = legb & ~tucked
    print(f"[robe] tunic below {a.tuck} m folded into its hem: {tucked.sum()} points ({stole_keep.sum()} stole points keep their gold)")

# ---- ring profile ---------------------------------------------------------------------------------------------------
R, S, K, JB = a.rings, a.seg, a.chains, a.bones
ys = np.r_[np.linspace(a.top, a.hem + a.hem_band, R), a.hem]   # the last band (--hem-band) is the gold hem
if a.waist > 0: ys[0] = a.waist
th = np.linspace(-math.pi, math.pi, S + 1)    # 0 = front (+z), +pi/2 = his left (+x)
def body_r(y, band=0.03, robe_only=False):
    """per-angle radius of the body at height y (all points within +-band; arms are up in the T-pose)"""
    m = (np.abs(V[:, 1] - y) < band) & (np.abs(V[:, 0] - cx) < 0.4)
    if robe_only: m &= ~legb | red
    dx, dz = V[m, 0] - cx, V[m, 2] - cz; ang = np.arctan2(dx, dz); rr = np.hypot(dx, dz)
    out = np.zeros(S + 1)
    for s in range(S + 1):
        d = np.abs((ang - th[s] + math.pi) % (2 * math.pi) - math.pi); k = d < 0.35
        out[s] = rr[k].max() if k.any() else 0
    return out
# per angle: the tunic's radius at each ring height where the tunic is there (the skirt runs 4% inside it, hidden), and below
# the tunic's hem the legs' clearance; going down the radius never shrinks, and toward the floor it kicks out front and back
tun = (red | gold) & ~legb & (np.hypot(V[:, 0] - cx, V[:, 2] - cz) < 0.3)   # not the pouch at his hip (0.34 m out)
def part_r(y, mask, band):
    m = mask & (np.abs(V[:, 1] - y) < band) & (np.abs(V[:, 0] - cx) < 0.4)
    dx, dz = V[m, 0] - cx, V[m, 2] - cz; ang = np.arctan2(dx, dz); rr = np.hypot(dx, dz); out = np.zeros(S + 1)
    for s in range(S + 1):
        d = np.abs((ang - th[s] + math.pi) % (2 * math.pi) - math.pi); k = d < 0.2
        out[s] = rr[k].max() if k.any() else 0
    return out
rings = []; caps = []
for i in range(R + 1):
    y = ys[i]; tr = part_r(y, tun, 0.02)
    if a.tuck > 0 and y >= a.tuck and (tr > 0).sum() > S // 2:   # a gap in the tunic's sampled points is not a gap in the tunic
        ok = np.nonzero(tr[:-1] > 0)[0]; tr[:-1] = np.interp(np.arange(S), ok, tr[ok], period=S); tr[-1] = tr[0]
    sit = (1.0, a.over) if a.waist > 0 and y >= a.tuck else (0.96, 0.0)   # over the tunic at the seam, inside it elsewhere
    caps.append(np.where(tr > 0, tr * sit[0] + sit[1] + 0.004, 9.0)); legs = part_r(y, legb & ~tun, 0.04) + a.margin
    if i == 0: r = np.where(tr > 0, tr * sit[0] + sit[1], legs); r[r <= a.margin] = tr.max() * 0.9
    else:
        prev = rings[-1]; kick = 1 + (a.flare - 1) * max(0.0, (a.hem_start - y) / (a.hem_start - a.hem)) * np.abs(np.cos(th))
        r = np.where(tr > 0, np.minimum(np.maximum(prev, tr * 0.96), tr * 0.96 + 0.004), np.maximum(prev, legs))
        r = np.maximum(r, prev * np.where(tr > 0, 1.0, kick ** (1.0 / R)))
    rings.append(r)
rings = np.array(rings)
print("[robe] top ring vs tunic per 30 deg:", [(round(rings[0][s], 3), round(part_r(ys[0], tun, 0.02)[s], 3)) for s in range(0, S, S // 12)])
caps = np.array(caps)
for _ in range(3):   # smooth round each ring, never inside the legs' clearance nor outside the tunic where it covers the skirt
    sm = (np.roll(rings[:, :-1], 1, 1) + 2 * rings[:, :-1] + np.roll(rings[:, :-1], -1, 1)) / 4; sm = np.c_[sm, sm[:, :1]]
    rings[1:] = np.minimum(np.maximum(rings[1:], sm[1:]), caps[1:])
# hang straight across from knee to knee: each ring is its own convex hull (never outside the tunic where it covers the skirt). The
# legs' clearance dipped 6 cm in between his knees at the front, inside the line of the two chains there; lying on the floor that cloth
# lay under the chains and the ground cut the hem out of the kneel and the death (build 51215106474, gear_sim hem_under, L528)
def hull_r(r):
    ang = th[:-1]; P = np.c_[r[:-1] * np.sin(ang), r[:-1] * np.cos(ang)]
    o = sorted(range(len(P)), key=lambda k: (P[k, 0], P[k, 1])); cr = lambda O, A, B: (A[0] - O[0]) * (B[1] - O[1]) - (A[1] - O[1]) * (B[0] - O[0])
    lo, up = [], []
    for k in o:
        while len(lo) >= 2 and cr(P[lo[-2]], P[lo[-1]], P[k]) <= 0: lo.pop()
        lo.append(k)
    for k in reversed(o):
        while len(up) >= 2 and cr(P[up[-2]], P[up[-1]], P[k]) <= 0: up.pop()
        up.append(k)
    H = P[lo[:-1] + up[:-1]]; out = r.copy()
    for s in range(S + 1):
        d = np.array([math.sin(th[s]), math.cos(th[s])]); best = r[s]
        for m in range(len(H)):
            p0, p1 = H[m], H[(m + 1) % len(H)]; e = p1 - p0; den = d[0] * (-e[1]) - d[1] * (-e[0])
            if abs(den) < 1e-12: continue
            tt = (p0[0] * (-e[1]) - p0[1] * (-e[0])) / den; u = (d[0] * p0[1] - d[1] * p0[0]) / den
            if tt > 0 and -1e-9 <= u <= 1 + 1e-9: best = max(best, tt)
        out[s] = best
    return out
hull_gain = [float((hull_r(rings[i]) - rings[i]).max()) for i in range(R + 1)]
rings[1:] = np.minimum(np.array([hull_r(rings[i]) for i in range(1, R + 1)]), caps[1:])
print("[robe] convex rings: most filled per ring (m)", [round(g, 3) for g in hull_gain])
print("[robe] ring radius front/side/back:", [(round(r[S // 2], 3), round(r[3 * S // 4], 3), round(r[0], 3)) for r in rings[[0, R // 2, R]]])
THR = np.tile(th, (R + 1, 1))   # per ring angles: the stole columns keep their |x| down a skirt that widens
def pt(i, s, inset=0.0):
    r = (rings[i, s] if THR[i, s] == th[s] else np.interp(THR[i, s], th, rings[i])) - inset; return np.array([cx + r * math.sin(THR[i, s]), ys[i], cz + r * math.cos(THR[i, s])])

# ---- texture: the skirt uses his own robe's texels, no new paint ----------------------------------------------------------
# A small painted cell blurred into its neighbours at battle distance (build 51149152521: pale pink flanks, the coarse mip
# levels of a 36 px strip are mostly the texels round it). The tunic's own crimson and gold areas are large and surrounded by
# the same paint, so every mip level stays crimson / gold. Crimson quads take a window of the tunic's crimson; the gold hem band
# and the two stole columns on the front take a window of its gold.
def window(test, w, h, step=8):
    best = None
    for y0 in range(0, AH - h, step):
        for x0 in range(0, AW - w, step):
            p = al[y0:y0 + h:2, x0:x0 + w:2]; sc = test(p).mean()
            if best is None or sc > best[0]: best = (sc, x0, y0)
    return best
isred = lambda p: (p[..., 0] > p[..., 2] * 1.6) & (p[..., 0] > p[..., 1] * 1.8) & (p[..., 0] > 45)
isgold = lambda p: (p[..., 0] > 120) & (p[..., 1] > 85) & (p[..., 2] < p[..., 1] * 0.75)
CW = window(isred, 96, 160); GW = window(isgold, 20, 20, 4)
print(f"[robe] crimson window {CW[1:]} ({CW[0]:.2f} red), gold window {GW[1:]} ({GW[0]:.2f} gold)")
def uv_red(fu, fv):   # fu 0..1 across, fv 0..1 down, inside the crimson window with a 6 px margin
    return np.array([(CW[1] + 6 + fu * (96 - 12)) / AW, (CW[2] + 6 + fv * (160 - 12)) / AH])
def uv_gold(fu, fv):
    return np.array([(GW[1] + 5 + fu * 10) / AW, (GW[2] + 5 + fv * 10) / AH])
for suf in ("_albedo.jpg", "_normal.jpg", "_ao.jpg", "_glow.png"):   # the textures stay as they are
    if os.path.exists(base + suf): import shutil; shutil.copy(base + suf, os.path.join(a.out_dir, os.path.basename(base) + suf))

# ---- bones: K chains of JB bones + tip, under the pelvis, at even angles (chain 0 at the back) ------------------------
nodes = j["nodes"]; pel = h.names.index("pelvis")
Gw = h.globals_(h.rest); Ppel = Gw[pel]
def _ang_hem(xe):   # the hem-ring angle whose point sits at x = xe
    lo, hi = (0.0, math.pi / 2) if xe > 0 else (-math.pi / 2, 0.0)
    for _ in range(40):
        m_ = (lo + hi) / 2
        if np.interp(m_, th, rings[R]) * math.sin(m_) < xe: lo = m_
        else: hi = m_
    return (lo + hi) / 2
if a.phase < 0 and K % 2 == 0 and K >= 6:
    # stole layout (L528): a chain at the front centre, one under the middle of each stole column, one at the back, the rest even
    # between: a column riding a chain 18 deg off its inner edge sank 16 mm when that chain rolled, and front cloth shared by two
    # chains the thighs pushed out to either side folded its gold hem flat (Defeat)
    ac = (_ang_hem(bi) + _ang_hem(bo)) / 2; n_side = (K - 4) // 2
    side = [ac + (math.pi - ac) * m / (n_side + 1) for m in range(1, n_side + 1)]
    tk = sorted([-math.pi, 0.0, ac, -ac] + side + [-x for x in side])
else:
    tk = [-math.pi + 2 * math.pi * (k + max(a.phase, 0.0)) / K for k in range(K)]   # --phase 0: a chain at the back (chain 0) and one at the front centre
print("[robe] chain angles (deg):", [round(math.degrees(x), 1) for x in tk])
def ring_at(t_, i, inset=0.003):
    s = np.interp(t_, th, np.arange(S + 1)); s0 = int(min(s, S - 1)); f = s - s0
    return pt(i, s0, inset) * (1 - f) + pt(i, s0 + 1, inset) * f
used = [int(n["name"].split("_")[1]) for n in nodes if n.get("name", "").startswith("sb_") and n["name"].count("_") == 2]
assert not any(u < 20 for u in used), "skirt chains exist already"
# the leg colliders (Core/Rig/BodyColliderData.cs, Ansel's row: thigh_l 0.136, calf_l 0.075, thigh_r 0.131, calf_r 0.072) plus the
# skirt's JointRadius 0.03: a chain joint inside one at rest fails PhysicsTests and starts the solver pushing; such a joint moves
# straight out from the pelvis axis until clear (the cloth's skin follows its bind, so its rest shape does not change)
LEGCAP = [("thigh_l", "calf_l", 0.136), ("calf_l", "foot_l", 0.075), ("thigh_r", "calf_r", 0.131), ("calf_r", "foot_r", 0.072)]
def seg_d(p, a_, b_):
    ab = b_ - a_; t = np.clip(np.dot(p - a_, ab) / max(np.dot(ab, ab), 1e-12), 0, 1); return np.linalg.norm(p - (a_ + t * ab))
def clear_of_legs(p):
    p = p.copy()
    for _ in range(60):
        if all(seg_d(p, Gw[h.names.index(a_)][:3, 3], Gw[h.names.index(b_)][:3, 3]) >= r_ + 0.03 + 0.004 for a_, b_, r_ in LEGCAP): break   # r + JointRadius + 4 mm
        d = np.array([p[0] - cx, 0.0, p[2] - cz]); p += 0.002 * d / max(np.linalg.norm(d), 1e-9)
    return p
chains = []
for k, t_ in enumerate(tk):
    names = []; parent_world = Ppel; parent_idx = pel
    for jj in range(JB + 1):
        ia = round(R * jj / JB); hpos = ring_at(t_, ia)
        if jj == 0 and a.waist > 0: hpos = hpos.copy(); hpos[1] = a.top   # chain roots stay at the old top: the seam ring above is pelvis-held, the physics is unchanged
        if jj == JB: hpos = ring_at(t_, R)
        if jj > 0: hpos = clear_of_legs(hpos)
        M = np.eye(4); M[:3, 3] = hpos
        loc = np.linalg.inv(parent_world) @ M
        # local TRS: translation + rotation of the inverse parent rotation (world rotation identity)
        Rm = loc[:3, :3]; tr = loc[:3, 3]
        w_ = math.sqrt(max(0.0, 1 + Rm[0, 0] + Rm[1, 1] + Rm[2, 2])) / 2
        if w_ > 1e-6: q = [(Rm[2, 1] - Rm[1, 2]) / (4 * w_), (Rm[0, 2] - Rm[2, 0]) / (4 * w_), (Rm[1, 0] - Rm[0, 1]) / (4 * w_), w_]
        else:
            import scipy.spatial.transform as sst; q = list(sst.Rotation.from_matrix(Rm).as_quat())
        nm = f"sb_{k}_{jj}"; nodes.append({"name": nm, "translation": [float(x) for x in tr], "rotation": [float(x) for x in q]})
        ni = len(nodes) - 1; nodes[parent_idx].setdefault("children", []).append(ni)
        sk["joints"].append(ni); IBM = np.vstack([IBM, np.linalg.inv(M).T.reshape(1, 16)])
        names.append(len(sk["joints"]) - 1); parent_world = M; parent_idx = ni
    chains.append(names)
jpel = jn.index("pelvis")

# ---- skirt mesh: outside + lining, waist and hem joined; panels split the UVs --------------------------------------
NV, NN, NUV, NJ, NW, NC, NF = [], [], [], [], [], [], []
skin_col = np.median(COL[red & (V[:, 1] > 0.62) & (V[:, 1] < 0.95)], 0)
COLS = {}   # ring -> [(knot angles, mapped angles)]: a stole column rides one chain whole, its crimson neighbours take the stretch
TKO = [(c - tk[0]) % (2 * math.pi) for c in tk] + [2 * math.pi]
def weights(t_, i, ia=None):   # ia: the ring whose column map sets the chain blend (default i); i sets the bone along the chain
    for xs_, ys_ in COLS.get(i if ia is None else ia, []):
        if xs_[0] <= t_ <= xs_[-1]: t_ = float(np.interp(t_, xs_, ys_)); break
    v = i / R; tt = (t_ - tk[0]) % (2 * math.pi); k0 = max(k for k in range(K) if TKO[k] <= tt); k1 = (k0 + 1) % K; fk = (tt - TKO[k0]) / (TKO[k0 + 1] - TKO[k0])   # uneven chain angles
    g = min(max(v * JB - 0.5, 0), JB - 1); j0 = min(int(g), JB - 2) if JB > 1 else 0; fj = g - j0
    w = {}
    pelw = max(0.0, 1 - v * (a.top - a.hem) / 0.06)   # the top 6 cm stays on the pelvis: hidden under the tunic
    for kk, wa in ((k0, 1 - fk), (k1, fk)):
        for jj_, wb in ((j0, 1 - fj), (j0 + 1, fj)):
            if wa * wb > 0: w[chains[kk][jj_]] = w.get(chains[kk][jj_], 0) + wa * wb * (1 - pelw)
    if pelw > 0: w[jpel] = w.get(jpel, 0) + pelw
    top = sorted(w.items(), key=lambda kv: -kv[1])[:4]; s_ = sum(x for _, x in top)
    jj4 = [x for x, _ in top] + [0] * (4 - len(top)); ww4 = [x / s_ for _, x in top] + [0.0] * (4 - len(top))
    return jj4, ww4
# the stole columns: on the front, per side the columns between the stole's edges (|x| --band-x), at the same |x| on every ring
# (build 51183206983: two 5 deg columns beside the stole, too narrow, splaying apart: they read as another garment's stripes)
def ang_at(i, xe):   # the angle on ring i whose point sits at x = xe (bisection: the ring's radius changes with the angle)
    lo, hi = (0.0, math.pi / 2) if xe > 0 else (-math.pi / 2, 0.0)
    for _ in range(40):
        m_ = (lo + hi) / 2; x_ = np.interp(m_, th, rings[i]) * math.sin(m_)
        if x_ < xe: lo = m_
        else: hi = m_
    return (lo + hi) / 2
stole = set()
for sgn in (-1, 1):
    x_lo, x_hi = sorted([sgn * bi, sgn * bo])
    s_lo = int(np.argmin(np.abs(th - ang_at(0, x_lo)))); s_hi = int(np.argmin(np.abs(th - ang_at(0, x_hi))))
    s_hi = max(s_hi, s_lo + 2)
    for i in range(R + 1):
        a_lo, a_hi = ang_at(i, x_lo), ang_at(i, x_hi)
        THR[i, s_lo:s_hi + 1] = np.linspace(a_lo, a_hi, s_hi - s_lo + 1)
        THR[i, s_lo - 2:s_lo + 1] = np.linspace(th[s_lo - 2], a_lo, 3); THR[i, s_hi:s_hi + 3] = np.linspace(a_hi, th[s_hi + 2], 3)
    stole.update(range(s_lo, s_hi))
    tc = min(tk, key=lambda c: abs(c - (ang_at(R, x_lo) + ang_at(R, x_hi)) / 2))   # the chain under the column at the hem
    for i in range(R + 1):
        k0, k1, k2, k3 = THR[i, s_lo - 2], THR[i, s_lo], THR[i, s_hi], THR[i, s_hi + 2]
        tcc = min(max(tc, k0 + 1e-3), k3 - 1e-3)
        COLS.setdefault(i, []).append(([k0, k1, k2, k3], [k0, tcc, tcc, k3]))
    print(f"[robe] stole column side {sgn:+d} rides chain at {math.degrees(tc):.1f} deg")
print("[robe] stole columns", sorted(stole))
def corner(layer, i, s_, uv):
    inset = 0.006 if layer else 0.0; p = pt(i, s_, inset)
    nrm = np.array([math.sin(THR[i, s_]), 0.0, math.cos(THR[i, s_])]) * (-1 if layer else 1)
    ia = R - 1 if i == R else i   # the gold hem band (rings R-1..R) rides its chains as one piece: per-ring column maps sheared it flat where two chains splay apart (Ansel Death, L528)
    jj4, ww4 = weights(THR[ia, s_], i, ia)
    NV.append(p); NN.append(nrm); NUV.append(uv); NJ.append(jj4); NW.append(ww4); NC.append(skin_col)
    return nv0 + len(NV) - 1
TILE = 4   # segments per crimson window width
def quad_uvs(i, s_, gold_):
    if gold_: return [uv_gold(0, 0), uv_gold(1, 0), uv_gold(1, 1), uv_gold(0, 1)]
    u0 = (s_ % TILE) / TILE; u1 = u0 + 1 / TILE; v0 = max(0.0, (a.top - ys[i]) / (a.top - a.hem)); v1 = max(0.0, (a.top - ys[i + 1]) / (a.top - a.hem))
    return [uv_red(u0, v0), uv_red(u1, v0), uv_red(u1, v1), uv_red(u0, v1)]
for s_ in range(S):
    for layer in (0, 1):
        for i in range(R):
            uvs = quad_uvs(i, s_, i == R - 1 or s_ in stole)
            q = [corner(layer, i, s_, uvs[0]), corner(layer, i, s_ + 1, uvs[1]), corner(layer, i + 1, s_ + 1, uvs[2]), corner(layer, i + 1, s_, uvs[3])]
            if layer == 0: q = q[::-1]
            NF += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
    for i in (0, R):   # join outside and lining at the waist (crimson) and the hem (gold)
        g_ = i == R; u_ = (lambda fu: uv_gold(fu, 1)) if g_ else (lambda fu: uv_red(fu, 0))
        o0, o1, l0, l1 = corner(0, i, s_, u_(0)), corner(0, i, s_ + 1, u_(1)), corner(1, i, s_, u_(0)), corner(1, i, s_ + 1, u_(1))
        q = [o0, o1, l1, l0] if i == R else [o1, o0, l0, l1]
        NF += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
NV = np.array(NV); NN = np.array(NN); NUV = np.array(NUV); NJ = np.array(NJ); NW = np.array(NW); NC = np.array(NC); NF = np.array(NF)
NC = NC.copy(); NC[:, 2] = 0   # calm cloth (blue 0, HeroModels.CalmMarkOf): edge-on flanks and the robe lying flat read pale pink (build 51167702775, L519)
if NC.shape[1] > 3: NC[:, 3] = 1.0   # the skirt is outside the face rect: no soft-shade fade there (SoftShadeTests)
# winding check: outside faces must face out
fc = NF[0]; nrm = np.cross(NV[fc[1] - nv0] - NV[fc[0] - nv0], NV[fc[2] - nv0] - NV[fc[0] - nv0]); ctr = NV[fc[0] - nv0] - [cx, NV[fc[0] - nv0][1], cz]
if np.dot(nrm, ctr) < 0: NF = NF[:, ::-1]; print("[robe] flipped skirt winding")

# ---- hide the legs under it -----------------------------------------------------------------------------------------
def inside(p, shrink=0.012):
    y = p[:, 1]; ok = (y > a.keep_feet) & (y < a.top - 0.02)
    i = np.clip(np.interp(y, ys[::-1], np.arange(R + 1)[::-1]), 0, R)
    ang = np.arctan2(p[:, 0] - cx, p[:, 2] - cz); s = np.interp(ang, th, np.arange(S + 1))
    i0 = np.clip(i.astype(int), 0, R - 1); s0 = np.clip(s.astype(int), 0, S - 1); fi = i - i0; fs_ = s - s0
    r = (rings[i0, s0] * (1 - fi) * (1 - fs_) + rings[i0 + 1, s0] * fi * (1 - fs_) + rings[i0, s0 + 1] * (1 - fi) * fs_ + rings[i0 + 1, s0 + 1] * fi * fs_)
    return ok & (np.hypot(p[:, 0] - cx, p[:, 2] - cz) < r - shrink)
if a.waist > 0:   # under the seam the skirt runs straight from the seam ring to the next: hip points it would pass inside move in under it
    def skirt_r(p):
        y = p[:, 1]; i = np.clip(np.interp(y, ys[::-1], np.arange(R + 1)[::-1]), 0, R); i0 = np.clip(i.astype(int), 0, R - 1); fi = i - i0
        ang = np.arctan2(p[:, 0] - cx, p[:, 2] - cz); s = np.interp(ang, th, np.arange(S + 1)); s0 = np.clip(s.astype(int), 0, S - 1); fs_ = s - s0
        return rings[i0, s0] * (1 - fi) * (1 - fs_) + rings[i0 + 1, s0] * fi * (1 - fs_) + rings[i0, s0 + 1] * (1 - fi) * fs_ + rings[i0 + 1, s0 + 1] * fi * fs_
    arm_ = np.array([any(s_ in d_ for s_ in ("hand", "arm", "finger", "thumb", "index", "middle", "ring", "pinky", "prop")) for d_ in dom])
    rr1 = np.hypot(V[:, 0] - cx, V[:, 2] - cz); rs = skirt_r(V) - 0.012
    pin = (V[:, 1] > a.cut_top) & (V[:, 1] < a.waist - 0.003) & ~arm_ & (rr1 < 0.42) & (rr1 > rs)
    V[pin, 0] = cx + (V[pin, 0] - cx) * rs[pin] / rr1[pin]; V[pin, 2] = cz + (V[pin, 2] - cz) * rs[pin] / rr1[pin]
    print(f"[robe] {pin.sum()} hip points moved in under the skirt (deepest {100 * (rr1[pin] - rs[pin]).max() if pin.any() else 0:.1f} cm)")
inV = inside(V) & legb & ~gold & (V[:, 1] < a.cut_top)   # only the legs: the tunic keeps every face (cutting its hem opened it at the front)
inV &= ~(red & (V[:, 1] > 0.5))          # the tunic's own red stays (its inside faces are hidden anyway)
drop = inV[F].all(1)
F2 = F[~drop]
keepv = np.zeros(nv0, bool); keepv[F2.ravel()] = True
hid = keepv & legb & ~red & ~gold & (V[:, 1] > a.keep_feet + 0.06)   # trouser left above the cut: crimson like the robe's inside
UV_trouser = UV.copy()   # the legs' own paint, for the rounded cut ends below
UV = UV.copy(); UV[hid] = uv_red(0.5, 0.3); print(f"[robe] {hid.sum()} kept trouser points take the robe's crimson")
if a.tuck > 0: UV[tucked & ~stole_keep] = uv_red(0.5, 0.05)   # the folded hem: crimson, no torn gold trim
if a.tuck > 0 and COL.shape[1] > 3: COL[tucked, 3] = 1.0   # hidden in the fold: no face soft-shade fade left outside the face rect (SoftShadeTests)
print(f"[robe] legs hidden: {drop.sum()} triangles, {(~keepv).sum()} points")

NV, NN, NUV, NJ, NW, NC = [list(x) for x in (NV, NN, NUV, NJ, NW, NC)]
# ---- close the cuts: every open loop the leg cut left (thigh and boot tops) gets a fan cap to its centre, so the mesh stays
# closed (tear_check holes) and a hem lifted in a kneel shows no open tube
q_ = lambda x: tuple(np.round(x / 1e-4).astype(np.int64))
wid = {}; weld = np.array([wid.setdefault(q_(V[v]), len(wid)) for v in range(nv0)])
def open_edges(FF):
    cnt = {}
    for t in FF:
        for e in range(3):
            a_, b_ = weld[t[e]], weld[t[(e + 1) % 3]]
            if a_ != b_: k = (min(a_, b_), max(a_, b_)); cnt[k] = cnt.get(k, 0) + 1
    return cnt
before = {k for k, n in open_edges(F).items() if n == 1}
cnt2 = open_edges(F2); nxt = {}
for t in F2:
    for e in range(3):
        a_, b_ = t[e], t[(e + 1) % 3]; wa, wb_ = weld[a_], weld[b_]
        if wa != wb_ and cnt2[(min(wa, wb_), max(wa, wb_))] == 1 and (min(wa, wb_), max(wa, wb_)) not in before: nxt[wb_] = (wa, b_, a_)
seen = set(); CF = []; ncap = 0
for st in list(nxt):
    if st in seen: continue
    loop = []; w_ = st
    while w_ in nxt and w_ not in seen:
        seen.add(w_); wa, vb, va = nxt[w_]; loop.append((vb, va)); w_ = wa
    if len(loop) < 3 or w_ != st: continue
    vs = [vb for vb, _ in loop]; c = V[vs].mean(0)
    jj4, ww4 = J[vs[0]], W[vs[0]]
    # a rounded end in the leg's own trouser paint (the loop's texels), not a flat crimson fan: in a kneel the cut thigh
    # end sits near the floor under the hem and a flat, jagged cap read as a pointed shape (build 4 review)
    r_ = float(np.mean(np.linalg.norm((V[vs] - c)[:, [0, 2]], axis=1)))
    tl_ = tex(UV_trouser[vs]).sum(1); uvc = UV_trouser[vs][int(np.argsort(tl_)[len(vs) // 4])]   # a dark trouser texel of the loop
    print(f"[robe] cut end at y {c[1]:.3f}: trouser paint {tex(uvc[None])[0].astype(int)}")
    down = np.array([0.0, 1.0, 0.0])
    ring = {}
    for vb, _ in loop:
        p = c + 0.6 * (V[vb] - c) - down * 0.35 * r_; nrm = p - (c + down * 0.3 * r_)
        NV.append(p); NN.append(nrm / max(np.linalg.norm(nrm), 1e-9)); NUV.append(uvc); NJ.append(list(J[vb])); NW.append(list(W[vb])); NC.append(COL[vb])
        ring[weld[vb]] = nv0 + len(NV) - 1
    NV.append(c - down * 0.55 * r_); NN.append(-down); NUV.append(uvc); NJ.append(list(jj4)); NW.append(list(ww4)); NC.append(COL[vs[0]])
    ci = nv0 + len(NV) - 1
    for vb, va in loop:
        rb, ra = ring[weld[vb]], ring[weld[va]]
        CF.append([vb, va, ra]); CF.append([vb, ra, rb]); CF.append([rb, ra, ci])
    ncap += 1
NV = np.array(NV); NN = np.array(NN); NUV = np.array(NUV); NJ = np.array(NJ); NW = np.array(NW); NC = np.array(NC)
if CF: NF = np.vstack([NF, np.array(CF)])
print(f"[robe] capped {ncap} cut loops with {len(CF)} triangles")

# ---- assemble ------------------------------------------------------------------------------------------------------
allV = np.vstack([V, NV]); allN = np.vstack([N, NN]); allUV = np.vstack([UV, NUV]); allJ = np.vstack([J, NJ]); allW = np.vstack([W, NW])
allC = np.vstack([COL, NC]); allF = np.vstack([F2, NF])
keep = np.r_[keepv, np.ones(len(NV), bool)]; remap = -np.ones(len(keep), int); remap[keep] = np.arange(keep.sum())
allF = remap[allF]; assert (allF >= 0).all()
outV, outN, outUV, outJ, outW, outC = [x[keep] for x in (allV, allN, allUV, allJ, allW, allC)]
outT = [{k: np.vstack([t[k], np.zeros((len(NV), t[k].shape[1]))])[keep] for k in t} for t in TG]
# a point whose faces point opposite ways (a fold laid flat) gets no normal when the game rebuilds them; zero-normals.mjs --fix
# splits it, but prepare-models welds the copies back by position, so nudge each one 1 mm towards the body axis instead (hidden
# under the skirt) until no welded point cancels (ModelPackTests)
for _ in range(6):
    q = np.round(outV / 5e-4).astype(np.int64); _u, inv = np.unique(q, axis=0, return_inverse=True); inv = inv.ravel()
    fw = inv[allF]; P = np.zeros((inv.max() + 1, 3)); P[inv] = outV
    fn = np.cross(P[fw[:, 1]] - P[fw[:, 0]], P[fw[:, 2]] - P[fw[:, 0]]); fl = np.linalg.norm(fn, axis=1); ok = fl > 1e-12; fn[ok] /= fl[ok, None]
    sn = np.zeros_like(P); cn = np.zeros(len(P))
    for k in range(3): np.add.at(sn, fw[ok, k], fn[ok]); np.add.at(cn, fw[ok, k], 1)
    bad = np.nonzero((cn > 0) & (np.linalg.norm(sn, axis=1) / np.maximum(cn, 1) < 1e-2))[0]
    if len(bad) == 0: break
    for g in bad:
        vs = np.nonzero(inv == g)[0]; d = np.array([cx - P[g, 0], 0.0, cz - P[g, 2]]); d /= max(np.linalg.norm(d), 1e-9)
        outV[vs] += d * 0.001
    print(f"[robe] nudged {len(bad)} cancelling points 1 mm inward")
print(f"[robe] triangles {nf0} -> {len(allF)} (skirt {len(NF)}), points {nv0} -> {len(outV)}, joints {len(jn)} -> {len(sk['joints'])}")

def add(arr, ctype, typ, target=None, mm=False, norm=False):
    global binb
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}[ctype]
    data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    bv = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
    if target: bv["target"] = target
    j["bufferViews"].append(bv)
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
    if norm: ac["normalized"] = True
    if mm: ac["min"] = [float(x) for x in np.min(arr, 0)]; ac["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
def add_like(arr, ai, target=34962, mm=False):
    """in the original's component type (normals, UVs, joints and colours ship as small integers, compress-hd.mjs): float32
    everywhere grew his model from 787 KB to 1.28 MB"""
    global binb
    o = j["accessors"][ai]; ct = o["componentType"]; dt = np.dtype(G.CT[ct]); arr = np.asarray(arr, float)
    if o.get("normalized"):
        mx = {5120: 127, 5121: 255, 5122: 32767, 5123: 65535}[ct]
        arr = np.clip(np.round(arr * mx), -mx if ct in (5120, 5122) else 0, mx)
    elif ct != 5126: arr = np.round(arr)
    data = np.ascontiguousarray(arr.astype(dt)).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": target})
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": len(arr), "type": o["type"]}
    if o.get("normalized"): ac["normalized"] = True
    if mm: ac["min"] = [float(x) for x in np.min(arr, 0)]; ac["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
nl = np.linalg.norm(outN, axis=1, keepdims=True); outN = outN / np.maximum(nl, 1e-9)
old_at = dict(at)
if j["accessors"][old_at["JOINTS_0"]]["componentType"] == 5121 and outJ.max() > 255: old_at["JOINTS_0"] = None
at["POSITION"] = add_like(outV, old_at["POSITION"], mm=True); at["NORMAL"] = add_like(outN, old_at["NORMAL"])
at["TEXCOORD_0"] = add_like(outUV, old_at["TEXCOORD_0"])
at["JOINTS_0"] = add_like(outJ, old_at["JOINTS_0"]) if old_at["JOINTS_0"] is not None else add(outJ, 5123, "VEC4", 34962)
at["WEIGHTS_0"] = add_like(outW, old_at["WEIGHTS_0"]); at["COLOR_0"] = add_like(outC, old_at["COLOR_0"])
prim["indices"] = add(allF.ravel(), 5123 if len(outV) < 65536 else 5125, "SCALAR", 34963)   # u16 while it fits, as shipped
def add_sparse(arr):
    global binb
    nz = np.nonzero(np.abs(arr).max(1) > 0)[0]
    ib = np.ascontiguousarray(nz, np.uint32).tobytes(); vb = np.ascontiguousarray(arr[nz], np.float32).tobytes()
    views = []
    for data in (ib, vb):
        while len(binb) % 4: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": len(data)}); binb += data; views.append(len(j["bufferViews"]) - 1)
    ac = {"componentType": 5126, "count": len(arr), "type": "VEC3", "min": [float(x) for x in arr.min(0)], "max": [float(x) for x in arr.max(0)],
          "sparse": {"count": int(len(nz)), "indices": {"bufferView": views[0], "componentType": 5125}, "values": {"bufferView": views[1]}}}
    j["accessors"].append(ac); return len(j["accessors"]) - 1
prim["targets"] = [{k: add_sparse(t[k]) for k in t} for t in outT]
sk["inverseBindMatrices"] = add(IBM.reshape(-1, 16), 5126, "MAT4")
j["buffers"][0]["byteLength"] = len(binb)
out = os.path.join(a.out_dir, os.path.basename(src)); G.save(out, j, binb)
print("[robe] wrote", out, "- repack it (models/repack-glb.mjs), then models/zero-normals.mjs --fix (the folded hem lays faces on themselves), and run compress-textures.py")
