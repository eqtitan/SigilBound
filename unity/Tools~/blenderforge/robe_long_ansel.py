"""Ansel's floor-length robe (owner decision ansel-long-robe, option B, 2026-12-22): his card shows the crimson robe with its gold
stole bands down to the feet, the model stopped at the knee over dark trousers and brown boots.

    py robe_long_ansel.py SRC.glb OUT_DIR [--top 0.92] [--hem 0.035] [--seg 48] [--rings 7] [--chains 8] [--bones 3]

Adds a closed underskirt (outside + lining, joined at the waist and hem) from just inside the robe's knee-length hem down to the
floor, on a full ring of Skirt-kind spring chains sb_0..7 (the gown recipe, docs/sigilbound/art/GEAR_PHYSICS.md: the solver's
HoldThighR / HoldCalfR keep every chain outside the legs; ring_blend.py's back-seam blend is built in here). The legs it hides
(trouser and boot shafts between the boot feet and the robe) are removed, so the hero stays in his Rare band. The skirt's paint
goes into the free strip at the right of the atlas: crimson cloth sampled from his own robe, a gold hem band, and on the front
panel the two gold stole bands continued from the tunic's. Normal map flat, AO light, glow off in that strip. COLOR_0 as his
robe (green 0 = dark cloth, HeroModels.ClothLiftOf). Face shapes keep their deltas; new points get none.
Pure numpy (glb_io), no Blender. Run compress-textures.py heroes_hd afterwards.
"""
import os, sys, math, json, argparse, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("out_dir")
ap.add_argument("--top", type=float, default=0.92); ap.add_argument("--hem-start", type=float, default=0.62, help="the front/back kick grows from here down"); ap.add_argument("--hem", type=float, default=0.035)
ap.add_argument("--seg", type=int, default=48); ap.add_argument("--rings", type=int, default=7)
ap.add_argument("--chains", type=int, default=8); ap.add_argument("--bones", type=int, default=3)
ap.add_argument("--margin", type=float, default=0.05, help="m between the legs (T-pose) and the skirt")
ap.add_argument("--flare", type=float, default=1.22, help="hem half-depth front/back over the top ring's (room for a step)")
ap.add_argument("--cut-top", type=float, default=0.55, help="legs are cut only below this (the tunic hem above stays whole)")
ap.add_argument("--keep-feet", type=float, default=0.12, help="leg points below this stay (boot feet under the hem)")
ap.add_argument("--paint", default="88,220", help="w,h in pixels the panels are painted at (then fitted into their cells)")
ap.add_argument("--cell-side", default="978,346,36,304", help="atlas cell x,y,w,h for the side and back panels (free on Ansel's atlas, outside his soft-shade rect)")
ap.add_argument("--cell-front", default="978,78,40,164", help="atlas cell x,y,w,h for the front panel with the stole bands")
ap.add_argument("--band-x", default="0.06,0.095", help="front stole band inner,outer |x| in metres (measured on the tunic)")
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

# ---- ring profile ---------------------------------------------------------------------------------------------------
R, S, K, JB = a.rings, a.seg, a.chains, a.bones
ys = np.linspace(a.top, a.hem, R + 1)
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
tun = (red | gold) & ~legb
def part_r(y, mask, band):
    m = mask & (np.abs(V[:, 1] - y) < band) & (np.abs(V[:, 0] - cx) < 0.4)
    dx, dz = V[m, 0] - cx, V[m, 2] - cz; ang = np.arctan2(dx, dz); rr = np.hypot(dx, dz); out = np.zeros(S + 1)
    for s in range(S + 1):
        d = np.abs((ang - th[s] + math.pi) % (2 * math.pi) - math.pi); k = d < 0.2
        out[s] = rr[k].max() if k.any() else 0
    return out
rings = []; caps = []
for i in range(R + 1):
    y = ys[i]; tr = part_r(y, tun, 0.02); caps.append(np.where(tr > 0, tr * 0.96 + 0.004, 9.0)); legs = part_r(y, legb & ~tun, 0.04) + a.margin
    if i == 0: r = np.where(tr > 0, tr * 0.96, legs); r[r <= a.margin] = tr.max() * 0.9
    else:
        prev = rings[-1]; kick = 1 + (a.flare - 1) * max(0.0, (a.hem_start - y) / (a.hem_start - a.hem)) * np.abs(np.cos(th))
        r = np.where(tr > 0, np.minimum(np.maximum(prev, tr * 0.96), tr * 0.96 + 0.004), np.maximum(prev, legs))
        r = np.maximum(r, prev * np.where(tr > 0, 1.0, kick ** (1.0 / R)))
    rings.append(r)
rings = np.array(rings)
caps = np.array(caps)
for _ in range(3):   # smooth round each ring, never inside the legs' clearance nor outside the tunic where it covers the skirt
    sm = (np.roll(rings[:, :-1], 1, 1) + 2 * rings[:, :-1] + np.roll(rings[:, :-1], -1, 1)) / 4; sm = np.c_[sm, sm[:, :1]]
    rings[1:] = np.minimum(np.maximum(rings[1:], sm[1:]), caps[1:])
print("[robe] ring radius front/side/back:", [(round(r[S // 2], 3), round(r[3 * S // 4], 3), round(r[0], 3)) for r in rings[[0, R // 2, R]]])
def pt(i, s, inset=0.0):
    r = rings[i, s] - inset; return np.array([cx + r * math.sin(th[s]), ys[i], cz + r * math.cos(th[s])])

# ---- texture strip --------------------------------------------------------------------------------------------------
rw, cell_h = [int(x) for x in a.paint.split(",")]
CELLS = {False: [int(x) for x in a.cell_side.split(",")], True: [int(x) for x in a.cell_front.split(",")]}
alb = Image.open(base + "_albedo.jpg").convert("RGB"); A = np.asarray(alb).copy()
# cloth: a crimson patch of his own robe (the window with the most red, least gold), tiled with mirroring
best = None
for y0 in range(0, AH - cell_h, 16):
    for x0 in range(0, AW - rw, 16):
        p = al[y0:y0 + cell_h:4, x0:x0 + rw:4]; rr_ = (p[..., 0] > p[..., 2] * 1.6) & (p[..., 0] > p[..., 1] * 1.8) & (p[..., 0] > 45)
        sc = rr_.mean()
        if best is None or sc > best[0]: best = (sc, x0, y0)
print("[robe] cloth sample at", best[1:], "red share", round(best[0], 2))
# cloth: the robe's colour with soft vertical folds, periodic across the cell so the panels meet without a seam; the sampled patch
# of his robe (best) gives only the fine grain, blurred, so its specular flecks do not come along
from PIL import ImageFilter
grain = np.asarray(Image.fromarray(al[best[2]:best[2] + cell_h, best[1]:best[1] + rw].astype(np.uint8)).filter(ImageFilter.GaussianBlur(3))).astype(np.float32).mean(2)
grain = 1 + 0.12 * np.clip((grain - np.median(grain)) / max(1.0, grain.std()), -1.5, 1.5)
xx = np.linspace(0, 2 * math.pi, rw, endpoint=False); yy = np.linspace(0, 1, cell_h)[:, None]
fold = 1 + 0.16 * np.sin(2 * xx + 0.6) * (0.5 + 0.5 * yy) + 0.08 * np.sin(5 * xx + 1.9 + 0.8 * yy)
lum = (grain * fold)[..., None]; cloth = np.clip(robe_c * lum, 0, 255)
def cellimg(front):
    c = cloth.copy(); Hc = c.shape[0]
    hb = max(3, int(Hc * 0.07)); c[Hc - hb:] = gold_c * 0.95; c[Hc - hb - 2:Hc - hb] = gold_c * 0.6   # gold hem band + dark line
    if front:   # the two stole bands: u across the front panel is x from -xw..xw
        bi, bo = [float(x) for x in a.band_x.split(",")]
        for sgn in (-1, 1):
            u0 = 0.5 + sgn * bi / (2 * FRONT_HALF_X); u1 = 0.5 + sgn * bo / (2 * FRONT_HALF_X)
            x0, x1 = sorted((int(u0 * rw), int(u1 * rw))); c[:, x0:x1] = gold_c * (0.9 + 0.1 * (lum[:, x0:x1] / max(1.0, float(np.median(lum)))))
            c[:, max(0, x0 - 1):x0] *= 0.6; c[:, x1:x1 + 1] *= 0.6
    return c
# front panel: the panel centred on +z; its half width in x
PANELS = 6; FRONT_HALF_X = None
pan_of = lambda s: int(((th[s] + math.pi) / (2 * math.pi)) * PANELS) if s < S else PANELS - 1
# x span of the front panel at mid height
fs = [s for s in range(S + 1) if abs(th[s]) <= math.pi / PANELS + 1e-6]
FRONT_HALF_X = max(abs(pt(R // 2, s)[0] - cx) for s in fs)
for fr in (False, True):
    cx_, cy_, cw_, ch_ = CELLS[fr]
    A[cy_:cy_ + ch_, cx_:cx_ + cw_] = np.asarray(Image.fromarray(cellimg(fr).astype(np.uint8)).resize((cw_, ch_), Image.LANCZOS))
Image.fromarray(A).save(os.path.join(a.out_dir, os.path.basename(base) + "_albedo.jpg"), quality=95)
for suf, val in (("_normal.jpg", (128, 128, 255)), ("_ao.jpg", (225, 225, 225))):
    p = base + suf
    if os.path.exists(p):
        im = np.asarray(Image.open(p).convert("RGB")).copy(); sy, sx = im.shape[0] / AH, im.shape[1] / AW
        for cx_, cy_, cw_, ch_ in CELLS.values(): im[int(cy_ * sy):int((cy_ + ch_) * sy) + 1, int(cx_ * sx):int((cx_ + cw_) * sx) + 1] = val
        Image.fromarray(im).save(os.path.join(a.out_dir, os.path.basename(base) + suf), quality=95)
p = base + "_glow.png"
if os.path.exists(p):
    im = Image.open(p); arr = np.asarray(im).copy(); sy, sx = arr.shape[0] / AH, arr.shape[1] / AW
    for cx_, cy_, cw_, ch_ in CELLS.values(): arr[int(cy_ * sy):int((cy_ + ch_) * sy) + 1, int(cx_ * sx):int((cx_ + cw_) * sx) + 1] = 0
    Image.fromarray(arr).save(os.path.join(a.out_dir, os.path.basename(base) + "_glow.png"))

def uvof(s_frac, v, front):   # s_frac 0..1 across one panel, v 0 (top) .. 1 (hem)
    cx_, cy_, cw_, ch_ = CELLS[front]
    return np.array([(cx_ + 1 + s_frac * (cw_ - 2)) / AW, (cy_ + 1 + v * (ch_ - 2)) / AH])

# ---- bones: K chains of JB bones + tip, under the pelvis, at even angles (chain 0 at the back) ------------------------
nodes = j["nodes"]; pel = h.names.index("pelvis")
Gw = h.globals_(h.rest); Ppel = Gw[pel]
tk = [-math.pi + 2 * math.pi * (k + 0.5) / K for k in range(K)]
def ring_at(t_, i, inset=0.003):
    s = np.interp(t_, th, np.arange(S + 1)); s0 = int(min(s, S - 1)); f = s - s0
    return pt(i, s0, inset) * (1 - f) + pt(i, s0 + 1, inset) * f
used = [int(n["name"].split("_")[1]) for n in nodes if n.get("name", "").startswith("sb_") and n["name"].count("_") == 2]
assert not any(u < 20 for u in used), "skirt chains exist already"
# the leg colliders (Core/Rig/BodyColliderData.cs, Ansel's row: thigh_l 0.136, calf_l 0.075, thigh_r 0.131, calf_r 0.072) plus the
# skirt's JointRadius 0.025: a chain joint inside one at rest fails PhysicsTests and starts the solver pushing; such a joint moves
# straight out from the pelvis axis until clear (the cloth's skin follows its bind, so its rest shape does not change)
LEGCAP = [("thigh_l", "calf_l", 0.136), ("calf_l", "foot_l", 0.075), ("thigh_r", "calf_r", 0.131), ("calf_r", "foot_r", 0.072)]
def seg_d(p, a_, b_):
    ab = b_ - a_; t = np.clip(np.dot(p - a_, ab) / max(np.dot(ab, ab), 1e-12), 0, 1); return np.linalg.norm(p - (a_ + t * ab))
def clear_of_legs(p):
    p = p.copy()
    for _ in range(60):
        if all(seg_d(p, Gw[h.names.index(a_)][:3, 3], Gw[h.names.index(b_)][:3, 3]) >= r_ + 0.025 + 0.004 for a_, b_, r_ in LEGCAP): break
        d = np.array([p[0] - cx, 0.0, p[2] - cz]); p += 0.002 * d / max(np.linalg.norm(d), 1e-9)
    return p
chains = []
for k, t_ in enumerate(tk):
    names = []; parent_world = Ppel; parent_idx = pel
    for jj in range(JB + 1):
        ia = round(R * jj / JB); hpos = ring_at(t_, ia)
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
def weights(t_, i):
    v = i / R; f = ((t_ - tk[0]) % (2 * math.pi)) / (2 * math.pi / K); k0 = int(f) % K; k1 = (k0 + 1) % K; fk = f - int(f)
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
idx = {}
def vert(layer, i, s, panel_side):
    """panel_side: (panel, 0|1) which panel's UV this copy carries"""
    key = (layer, i, s, panel_side)
    if key in idx: return idx[key]
    inset = 0.006 if layer else 0.0; p = pt(i, s, inset)
    nrm = np.array([math.sin(th[s]), 0.0, math.cos(th[s])]) * (-1 if layer else 1)
    pn, side = panel_side; s_frac = ((th[s] + math.pi) / (2 * math.pi) * PANELS) - pn
    s_frac = min(max(s_frac, 0.0), 1.0)
    front = pn in (PANELS // 2 - 1, PANELS // 2) and False
    uv = uvof(s_frac, i / R, pn == FRONT_PANEL)
    jj4, ww4 = weights(th[s], i)
    NV.append(p); NN.append(nrm); NUV.append(uv); NJ.append(jj4); NW.append(ww4); NC.append(skin_col)
    idx[key] = nv0 + len(NV) - 1; return idx[key]
# panels: front panel centred on theta 0
PANELS = 6
FRONT_PANEL = None
def panel_of(tmid): return int(((tmid + math.pi + math.pi / PANELS) % (2 * math.pi)) / (2 * math.pi / PANELS))
FRONT_PANEL = panel_of(0.0)
def sfrac(s, pn):
    a0 = -math.pi - math.pi / PANELS + pn * 2 * math.pi / PANELS
    return ((th[s] - a0) % (2 * math.pi)) / (2 * math.pi / PANELS)
def vert2(layer, i, s, pn):
    key = (layer, i, s, pn)
    if key in idx: return idx[key]
    inset = 0.006 if layer else 0.0; p = pt(i, s, inset)
    nrm = np.array([math.sin(th[s]), 0.0, math.cos(th[s])]) * (-1 if layer else 1)
    f_ = sfrac(s, pn); f_ = 1.0 if f_ < 1e-6 and s > 0 and pn == panel_of((th[s - 1] + th[s]) / 2) else f_
    uv = uvof(min(max(f_, 0), 1), i / R, pn == FRONT_PANEL)
    jj4, ww4 = weights(th[s], i)
    NV.append(p); NN.append(nrm); NUV.append(uv); NJ.append(jj4); NW.append(ww4); NC.append(skin_col)
    idx[key] = nv0 + len(NV) - 1; return idx[key]
# the stole's projected x at the front: FRONT_HALF_X = the front panel's half width in x
fs = [s for s in range(S + 1) if panel_of(th[s]) == FRONT_PANEL or abs(th[s]) < 1e-9]
for s in range(S):
    pn = panel_of((th[s] + th[s + 1]) / 2)
    for layer in (0, 1):
        for i in range(R):
            q = [vert2(layer, i, s, pn), vert2(layer, i, s + 1, pn), vert2(layer, i + 1, s + 1, pn), vert2(layer, i + 1, s, pn)]
            if layer == 0: q = q[::-1]
            NF += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
    for i in (0, R):   # join outside and lining at the waist and the hem
        o0, o1, l0, l1 = vert2(0, i, s, pn), vert2(0, i, s + 1, pn), vert2(1, i, s, pn), vert2(1, i, s + 1, pn)
        q = [o0, o1, l1, l0] if i == R else [o1, o0, l0, l1]
        NF += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
NV = np.array(NV); NN = np.array(NN); NUV = np.array(NUV); NJ = np.array(NJ); NW = np.array(NW); NC = np.array(NC); NF = np.array(NF)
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
inV = inside(V) & legb & ~gold & (V[:, 1] < a.cut_top)   # only the legs: the tunic keeps every face (cutting its hem opened it at the front)
inV &= ~(red & (V[:, 1] > 0.5))          # the tunic's own red stays (its inside faces are hidden anyway)
drop = inV[F].all(1)
F2 = F[~drop]
keepv = np.zeros(nv0, bool); keepv[F2.ravel()] = True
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
    jj4, ww4 = J[vs[0]], W[vs[0]]; d = np.cross(V[vs[1]] - V[vs[0]], V[vs[2]] - V[vs[0]])
    NV.append(c); NN.append(d / max(np.linalg.norm(d), 1e-9)); NUV.append(UV[vs[0]]); NJ.append(list(jj4)); NW.append(list(ww4)); NC.append(COL[vs[0]])
    ci = nv0 + len(NV) - 1
    for vb, va in loop: CF.append([vb, va, ci])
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
nl = np.linalg.norm(outN, axis=1, keepdims=True); outN = outN / np.maximum(nl, 1e-9)
at["POSITION"] = add(outV, 5126, "VEC3", 34962, True); at["NORMAL"] = add(outN, 5126, "VEC3", 34962)
at["TEXCOORD_0"] = add(outUV, 5126, "VEC2", 34962); at["JOINTS_0"] = add(outJ, 5123, "VEC4", 34962)
at["WEIGHTS_0"] = add(outW, 5126, "VEC4", 34962); at["COLOR_0"] = add(outC, 5126, "VEC4", 34962)
prim["indices"] = add(allF.ravel(), 5125, "SCALAR", 34963)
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
print("[robe] wrote", out, "- repack it (models/repack-glb.mjs) and run compress-textures.py")
