"""Ysabeau's hair as on her card (owner decision: no cap, long hair on spring chains). A patch of the shipped kit GLB
(a kit rebuild would wipe her other patches, L359):
1. deletes the cap and goggles (8 separate Head islands above the hairline: brim, three crown shells, two goggle frames,
   two lenses) and the kit's short hair under them (its edge poked through at her right temple); the counts are asserted;
2. adds a hair shell over the skull (the kit flattened her skull and hair under the cap, L034, so the shell is a dome of
   its own that thins to 2.5 mm over the skin along the lower 3/4 of each strand and meets the forehead flush, its last
   row tucked under the skin; side part 2.5 cm to her right, as on the card), a closed curtain of hair down her back to
   just below the shoulders (lobed, pointed hem, dark inner face; its sides stay behind the neck, not inside the collar)
   and locks that leave the part: three long, near-round, wavy face-framing locks that fall in front of the shoulders
   (Head down to the jaw, then graded through neck_01 to spine_03, no chain: they lie on the chest when she falls), one
   swept back on her left. Every piece is closed and starts inside the shell; the game culls back faces (L035) and the
   new faces point outward (checked);
3. rigs it: shell and lock tops 100% Head; the curtain and the swept lock on four Hair spring chains sb_40..43 of 3
   bones + a tip (12 joints), built as physics_rig.py add_chain() builds them, tent weights down each chain with the root
   band kept on Head, joints at rest outside the Hair kind's colliders by its joint radius (pushed out as
   physics_rig.push_out());
4. paints the hair in two free atlas rectangles (lit strands, darker underside; a cool dark brown near the card's),
   nothing else: every other vertex, weight, UV and texel block stays as it was (the script prints the diff).

    python ysabeau_hair.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

The normal map is already flat and the glow map black in both rectangles, so they need no patch (asserted when the
files sit beside SRC.glb)."""
import sys, os, re, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

HERO = "ysabeau"
JOINT_R = 0.02                       # ChainKinds.Defaults(Hair).JointRadius
RECT_LIT = (464, 552, 64, 72)        # free atlas rectangles in 1024 px albedo texels (x, y, w, h); 4 px unused all round
RECT_DARK = (408, 720, 48, 88)
INSET = 4
C = np.array([0.0, 1.665, -0.008])   # centre of the hair dome (the middle of her skull)
BODY_R = [0.116, 0.042, 0.114, 0.104, 0.082, 0.036, 0.042, 0.086, 0.064, 0.036, 0.042, 0.086, 0.064]   # BodyColliderData ysabeau
SHAPES = [("head", "Head", None, 1), ("neck", "neck_01", "Head", 2), ("chest", "spine_03", "neck_01", 4), ("spine", "spine_01", "spine_03", 4),
          ("hips", "pelvis", "spine_01", 8), ("upperarm_l", "upperarm_l", "lowerarm_l", 16), ("lowerarm_l", "lowerarm_l", "hand_l", 32),
          ("thigh_l", "thigh_l", "calf_l", 64), ("calf_l", "calf_l", "foot_l", 128), ("upperarm_r", "upperarm_r", "lowerarm_r", 16),
          ("lowerarm_r", "lowerarm_r", "hand_r", 32), ("thigh_r", "thigh_r", "calf_r", 64), ("calf_r", "calf_r", "foot_r", 128)]
HAIR_MASK = 1 | 2 | 4 | 16            # ChainKinds.Mask(Hair): head, neck, torso, arms (+ ground)

# Spring chains (model space, y up, +z front, +x her left): root, two joints, tip. k -> points.
CHAINS = {
    # behind her right shoulder (the curtain's right side). Not in front: a chain beside the jaw or down onto the chest
    # was pushed out of the chest / raised-arm colliders as a dark spike in front of her face whenever the head tipped
    # back (Death01), so the two locks framing her right cheek end above the collar and ride the head.
    40: [(-0.105, 1.600, -0.070), (-0.135, 1.530, -0.120), (-0.150, 1.470, -0.150), (-0.160, 1.420, -0.170)],
    41: [(-0.055, 1.610, -0.140), (-0.058, 1.530, -0.165), (-0.060, 1.465, -0.172), (-0.062, 1.400, -0.180)],  # back, her right
    42: [(0.055, 1.610, -0.140), (0.058, 1.530, -0.165), (0.060, 1.465, -0.172), (0.062, 1.400, -0.180)],      # back, her left
    43: [(0.105, 1.600, -0.070), (0.135, 1.530, -0.120), (0.157, 1.465, -0.155), (0.185, 1.410, -0.180)],      # swept back on her left
}
# Locks: chain(s), half width, thickness out / in, wave amplitude and phase, control points; the first `ride` points are
# laid just under the hair shell's surface, so a lock leaves the part as a low ridge and only stands out where it hangs.
# The hanging points sit about 1 cm inside the curtain's edge, so a lock grows out of the mass instead of lying on it.
LOCKS = [
    # pass 4: the face-framing locks are long, near-round, wavy tubes that leave the side part, frame the face with volume
    # at the temples and fall in front of the shoulders onto the chest (the card's length). No spring chain (a chain
    # beside the jaw spiked out in Death01, pass 3): Head down to the jaw, then graded through neck_01 to spine_03
    # (body: s where Head starts to give way, where neck_01 peaks, where spine_03 has it all), so the ends lie on the chest.
    dict(ch={}, body=(0.30, 0.50, 0.72), hang=(0.42, 0.8), w=0.028, to=0.021, ti=0.016, amp=0.014, ph=0.6, fq=10.0, ao=0.1, aw=1.5, te=0.35, ride=3, bury=(0.04, 0.16),
         pts=[(-0.028, 1.788, 0.058), (-0.065, 1.762, 0.076), (-0.088, 1.712, 0.066), (-0.097, 1.650, 0.045), (-0.100, 1.590, 0.025),
              (-0.108, 1.530, 0.005), (-0.122, 1.475, 0.005), (-0.134, 1.420, 0.035), (-0.137, 1.370, 0.068), (-0.134, 1.325, 0.080)]),
    dict(ch={}, body=(0.28, 0.48, 0.70), hang=(0.42, 0.8), w=0.022, to=0.018, ti=0.014, amp=0.014, ph=2.4, fq=10.0, ao=0.1, aw=1.5, te=0.35, ride=3, bury=(0.04, 0.16),
         pts=[(-0.035, 1.795, 0.020), (-0.085, 1.750, 0.030), (-0.106, 1.685, 0.012), (-0.114, 1.620, 0.000), (-0.120, 1.560, -0.010),
              (-0.132, 1.500, -0.010), (-0.142, 1.440, 0.020), (-0.140, 1.380, 0.060), (-0.134, 1.330, 0.075)]),
    dict(ch={}, body=(0.30, 0.50, 0.72), hang=(0.42, 0.8), w=0.028, to=0.021, ti=0.016, amp=0.014, ph=4.0, fq=10.0, ao=0.1, aw=1.5, te=0.35, ride=3, bury=(0.04, 0.16),
         pts=[(-0.015, 1.792, 0.060), (0.045, 1.776, 0.076), (0.088, 1.735, 0.062), (0.099, 1.665, 0.036), (0.100, 1.610, 0.020), (0.104, 1.555, 0.000),
              (0.116, 1.500, 0.000), (0.130, 1.440, 0.035), (0.136, 1.390, 0.065), (0.134, 1.345, 0.076)]),
    # pass 4f: 6-10 mm further in, onto the shell (its ridge still stood behind her left ear at Idle 0:20)
    # pass 4c: the swept lock lies inside the curtain's outline (it stood out past her left ear: a rim-lit shard on the
    # hero page) and its start runs under the shell (a flat paddle on the crown)
    dict(ch={43: 1.0}, sw=0.4, w=0.024, to=0.019, ti=0.014, amp=0.006, ph=1.2, ao=0.1, te=0.25, ride=3, bury=(0.10, 0.45), pts=[(-0.010, 1.792, -0.010), (0.066, 1.740, -0.036), (0.084, 1.650, -0.068), (0.089, 1.580, -0.104), (0.095, 1.525, -0.134), (0.102, 1.480, -0.154), (0.107, 1.450, -0.166)]),
    # wavy strand groups in the curtain's edges and hem
    dict(ch={}, w=0.016, to=0.011, ti=0.008, amp=0.012, ph=0.4, pts=[(-0.098, 1.665, -0.045), (-0.110, 1.610, -0.050), (-0.119, 1.565, -0.060), (-0.125, 1.530, -0.070), (-0.127, 1.510, -0.076)]),
    dict(ch={41: 0.7, 42: 0.3}, w=0.017, to=0.011, ti=0.008, amp=0.013, ph=3.1, pts=[(-0.028, 1.610, -0.160), (-0.033, 1.535, -0.176), (-0.030, 1.465, -0.188), (-0.035, 1.415, -0.196), (-0.031, 1.385, -0.199)]),
    dict(ch={42: 0.7, 43: 0.3}, sw=0.6, w=0.017, to=0.011, ti=0.008, amp=0.013, ph=4.7, pts=[(0.070, 1.585, -0.128), (0.076, 1.560, -0.152), (0.084, 1.535, -0.166), (0.099, 1.472, -0.182), (0.116, 1.425, -0.195), (0.126, 1.392, -0.200)]),
]
# The curtain down her back: a closed sheet (lit outside, dark inside) on chains 40..43 by its position across.
CUR_COLS, CUR_ROWS = 16, 11
CUR_CHAINS = [(-0.72, 40), (-0.25, 41), (0.22, 42), (0.72, 43)]     # position across (-1 her right edge .. +1 her left edge) -> chain
HAIR_RGB = (74, 54, 36)   # pass 4g: above the shader's dark band (linear lum 0.07): at (40, 28, 17) the game lifted it, lost the strands and drew a 3x element rim round every lock (the hood outline)
#HAIR_RGB was (40, 28, 17)   # albedo that reads as the card's brown under the game light (gear_sim render: lit median vs the card's)
RINGS = 14      # rings per lock
SIDE = 5        # vertices across each half (outer, inner) of a ring


def set_geometry(j, binb, V, N, UV, J, W, F, ibm_extra=(), raw_old=None):
    """Replace the skinned primitive's vertices and triangles, same interleaved layout (ysabeau_trim.py's copy; glb_io has
    no set_geometry on this branch), and append inverse bind matrices for new skin joints. raw_old: the source's own
    vertex rows for the first len(raw_old) vertices, copied byte for byte. Returns the new binary chunk."""
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = prim["attributes"]
    vbv = j["accessors"][at["POSITION"]]["bufferView"]; ibv = j["accessors"][prim["indices"]]["bufferView"]
    stride = j["bufferViews"][vbv]["byteStride"]; nv = len(V)
    vb = np.zeros((nv, stride), np.uint8)
    data = {"POSITION": V, "NORMAL": N, "TEXCOORD_0": UV, "JOINTS_0": J, "WEIGHTS_0": W}
    for k, ai in at.items():
        a = j["accessors"][ai]; assert a["bufferView"] == vbv, k
        dt = np.dtype(G.CT[a["componentType"]]); nc = G.NC[a["type"]]; arr = np.asarray(data[k], float)
        if a.get("normalized"):
            mx = {5120: 127, 5121: 255, 5122: 32767, 5123: 65535}[a["componentType"]]
            arr = np.clip(np.round(arr * mx), -mx if a["componentType"] in (5120, 5122) else 0, mx)
        o = a.get("byteOffset", 0); vb[:, o:o + dt.itemsize * nc] = np.ascontiguousarray(arr.astype(dt)).view(np.uint8).reshape(nv, -1)
        a["count"] = nv
        if k == "POSITION": a["min"] = [float(x) for x in V.min(0)]; a["max"] = [float(x) for x in V.max(0)]
    if raw_old is not None: vb[:len(raw_old)] = raw_old
    ia = j["accessors"][prim["indices"]]; big = nv > 65535
    ia["componentType"] = 5125 if big else 5123; ia["count"] = int(F.size); ia.pop("byteOffset", None)
    ib = np.asarray(F, np.uint32 if big else np.uint16).ravel().tobytes()
    parts = {vbv: vb.tobytes(), ibv: ib}
    if len(ibm_extra):
        sk = j["skins"][j["nodes"][mi]["skin"]]; acc = j["accessors"][sk["inverseBindMatrices"]]; mbv = acc["bufferView"]
        bv = j["bufferViews"][mbv]; assert acc.get("byteOffset", 0) == 0 and "byteStride" not in bv and bv["byteLength"] == acc["count"] * 64
        o = bv.get("byteOffset", 0)
        parts[mbv] = bytes(binb[o:o + bv["byteLength"]]) + b"".join(np.asarray(M.T, np.float32).tobytes() for M in ibm_extra)
        acc["count"] += len(ibm_extra)
    out = bytearray()
    for i, bv in enumerate(j["bufferViews"]):
        blob = parts.get(i, bytes(binb[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]))
        out += b"\0" * ((4 - len(out) % 4) % 4); bv["byteOffset"] = len(out); bv["byteLength"] = len(blob); out += blob
    j["buffers"][0]["byteLength"] = len(out)
    return out


def vertex_rows(j, binb):
    """The skinned primitive's interleaved vertex rows as bytes (n, stride)."""
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]; a = j["accessors"][at["POSITION"]]
    bv = j["bufferViews"][a["bufferView"]]; st = bv["byteStride"]
    return np.frombuffer(binb, np.uint8, a["count"] * st, bv.get("byteOffset", 0)).reshape(-1, st).copy()


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def unit(v):
    v = np.asarray(v, float); return v / max(float(np.linalg.norm(v)), 1e-12)


# ---- hair shell --------------------------------------------------------------------------------------------------
def raycast(dirs, T):
    """Farthest hit of each ray C + t*d on the triangles T (n, 3, 3); nan = no hit."""
    v0 = T[:, 0]; e1 = T[:, 1] - v0; e2 = T[:, 2] - v0; tv = C - v0; q = np.cross(tv, e1); out = []
    for d in dirs:
        p = np.cross(d, e2); det = (e1 * p).sum(1); ok = np.abs(det) > 1e-14; inv = 1.0 / np.where(ok, det, 1.0)
        u = (tv * p).sum(1) * inv; v = (q @ d) * inv; t = (e2 * q).sum(1) * inv
        hit = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 0)
        out.append(float(t[hit].max()) if hit.any() else np.nan)
    return np.array(out)


def dome_r(d):
    """Her hair volume: an ellipsoid round the skull, taller and deeper behind than the flattened head under the cap."""
    ax = 0.106; ay = 0.134 if d[1] > 0 else 0.115; az = 0.114 if d[2] > 0 else 0.134
    return 1.0 / np.sqrt((d[0] / ax) ** 2 + (d[1] / ay) ** 2 + (d[2] / az) ** 2)


def hairline_y(d):
    """Height of the hairline by direction round the head (0 = front): forehead, temple, in front of the ear, nape."""
    phi = abs(np.degrees(np.arctan2(d[0], d[2])))
    return float(np.interp(phi, [0, 22, 55, 75, 95, 180], [1.750, 1.746, 1.708, 1.640, 1.615, 1.600]))


def build_shell(T):
    """A grid of strands that run from the part (a line along the top of the head, 2 cm to her left, front to crown) down
    to the hairline: forward off its front end, down her right side, round the crown, down her left side. Rows 0..M from
    part to hairline; the last row sits under the skin so no open edge shows."""
    M = 9; px = -0.25; a0, a1 = np.radians(58), np.radians(122)
    q_of = lambda a: unit([px, np.sin(a), np.cos(a)])
    # where each strand starts on the part: 3 columns off its front end, 5 along it (her right), 8 round the crown,
    # 5 back along it (her left), 4 off the front end again (the last column is the first)
    al = [a0] * 3 + list(np.linspace(a0, a1, 6)[:-1]) + [a1] * 8 + list(np.linspace(a1, a0, 6)[:-1]) + [a0] * 4
    K = len(al) - 1; assert K % 8 == 0, K
    dirs = np.zeros((K + 1, M + 1, 3))
    for k, a in enumerate(al):
        # ... and where it ends on the hairline: evenly round the head, starting in front under the part
        phi = np.radians(12.0 - 360.0 * k / K); hd = None
        for el in np.radians(np.arange(70, -70, -1.0)):
            d = np.array([np.sin(phi) * np.cos(el), np.sin(el), np.cos(phi) * np.cos(el)])
            if C[1] + d[1] * dome_r(d) < hairline_y(d): hd = d; break
        q = q_of(a); om = np.arccos(np.clip(q @ hd, -1, 1))
        for m in range(M + 1):
            t = m / M; dirs[k, m] = unit((np.sin((1 - t) * om) * q + np.sin(t * om) * hd) / np.sin(om))
    ray = raycast(dirs.reshape(-1, 3), T).reshape(K + 1, M + 1)
    V = np.zeros((K + 1, M + 1, 3)); UV = np.zeros((K + 1, M + 1, 2))
    for k in range(K + 1):
        for m in range(M + 1):
            d = dirs[k, m]; t = m / M; rd = dome_r(d); rr = ray[k, m]
            if np.isnan(rr): rr = rd * 0.85
            back = float(smooth(70, 100, abs(np.degrees(np.arctan2(d[0], d[2])))))   # behind the ears the curtain covers the hairline
            if m == M: r = (rr - 0.004) * (1 - back) + rd * 0.88 * back    # tucked under the skin / inside the curtain
            else:
                # pass 4: the volume thins to 2.5 mm over the skin along the lower 3/4 of each strand, so the hairline meets
                # the forehead flush (pass 3 kept the full volume to 1 row above the skin: a rolled rim read as a cap)
                # pass 4d: over the forehead the strands lie on the skin from just below the part (the dome's volume
                # ended in a thick rolled band framing the forehead in the game, real build 009)
                fr = 1 - float(smooth(35, 75, abs(np.degrees(np.arctan2(d[0], d[2])))))
                s = float(smooth(0.2 - 0.17 * fr, 0.95 - 0.5 * fr, t)) * (1 - back); r = max(rd * (1 - s) + (rr + 0.0025) * s, rr + 0.0025)
                if m == 0: r -= 0.008 * {3: 0.0, 4: 0.5, 19: 0.5, 20: 0.0}.get(k, float(3 <= k <= 20))   # the part is a groove (not where the strands fan off its front end)
            V[k, m] = C + d * r
            UV[k, m] = (abs(((k / 4.0) + 1) % 2 - 1), t * 0.9)          # mirrored repeat round the head: no seam
    idx = np.arange((K + 1) * (M + 1)).reshape(K + 1, M + 1); F = []
    tuck = []
    for k in range(K):
        for m in range(M):
            a, b, c, d = idx[k, m], idx[k + 1, m], idx[k + 1, m + 1], idx[k, m + 1]
            F += [(a, b, c), (a, c, d)]; tuck += [m == M - 1] * 2
    V = V.reshape(-1, 3); F = np.array(F); tuck = np.array(tuck)
    ar = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1); F = F[ar > 1e-10]; tuck = tuck[ar > 1e-10]
    n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); out = (n * (V[F].mean(1) - C)).sum(1)
    if (out < 0).mean() > 0.5: F = F[:, ::-1]; out = -out
    # the tucked row turns under the skin and may face anywhere; every face above it must face out
    if not (out[~tuck] > 0).all():
        cen = V[F].mean(1)
        for i in np.nonzero((out <= 0) & ~tuck)[0]: print("inward", F[i] // (M + 1), F[i] % (M + 1), cen[i].round(3))
    assert (out[~tuck] > 0).all(), ("shell faces not outward", float((out[~tuck] > 0).mean()))
    return V, UV.reshape(-1, 2), F


# ---- locks -------------------------------------------------------------------------------------------------------
def catmull(pts, n):
    P = np.array(pts, float); P = np.r_[[2 * P[0] - P[1]], P, [2 * P[-1] - P[-2]]]; seg = len(P) - 3; out = []
    for s in np.linspace(0, seg, n):
        i = min(int(s), seg - 1); u = s - i; p0, p1, p2, p3 = P[i:i + 4]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u ** 3))
    return np.array(out)


def build_lock(L, shellT=None, body=None):
    """A closed tube along the lock's curve: a near-round ring (outer half on the lit strands, inner half on the dark
    underside, both side edges are UV seams), a soft wave that grows toward the tip, tapered at both ends.
    shellT: the shell's triangles (the riding points are laid just under its surface); body: (points, normals) of the old
    mesh, the hanging centre line is pushed out of it by the lock's thickness + 4 mm."""
    pts = [np.array(p, float) for p in L["pts"]]; n = max(RINGS, 3 * len(pts))
    for i in range(L.get("ride", 0)):
        d = unit(pts[i] - C)
        rs = raycast([d], shellT)[0] if shellT is not None else np.nan
        if np.isnan(rs): rs = dome_r(d)
        pts[i] = C + d * (rs - (0.004 if i else 0.015))
    cen = catmull(pts, n); s = np.linspace(0, 1, n); V = []; UV = []; half = []
    fq = L.get("fq", 7.2); ao = L.get("ao", 0.35); aw = L.get("aw", 1.6); te = L.get("te", 0.12)
    cs = []
    for i in range(n):
        t = unit(cen[min(i + 1, n - 1)] - cen[max(i - 1, 0)])
        o = unit(cen[i] - np.array([0.0, min(cen[i][1], C[1]), -0.015])); o = unit(o - (o @ t) * t); wd = np.cross(t, o)
        hang = float(smooth(0.3, 0.7, s[i])) if L.get("ride") else float(smooth(0.1, 0.5, s[i]))
        if L.get("hang"): hang = float(smooth(L["hang"][0], L["hang"][1], s[i]))
        c = cen[i] + L["amp"] * hang * (aw * np.sin(s[i] * fq + L["ph"]) * wd + ao * np.cos(s[i] * fq + L["ph"]) * o)
        sw = max(float(smooth(0, 0.22, s[i]) * (1 - (1 - te) * smooth(0.5, 1.0, s[i]))), 0.1)      # width: widest at the cheek, a long taper
        st = max(float(smooth(0.05, 0.45, s[i]) * (1 - (1 - te - 0.03) * smooth(0.6, 1.0, s[i]))), 0.1)   # thickness: thin on the head, round where it hangs
        if shellT is not None and c[1] > 1.68:
            # on the skull the lock lies on the shell (a third of its thickness out), so it never loops off the head
            d = unit(c - C); rs = raycast([d], shellT)[0]
            if not np.isnan(rs):
                # pass 4c: the first part of a lock runs under the shell (it leaves the hair mass at the temple): lying on
                # the shell from the part, its narrow start read as a flat pointed paddle on top of the head in the game
                e_ = float(smooth(L.get("bury", (0.0, 0.0))[0], L.get("bury", (0.0, 0.0))[1], s[i])) if L.get("bury") else 1.0
                off_ = 0.35 * L["to"] * st * e_ - 0.012 * (1 - e_)
                k_ = float(smooth(1.68, 1.73, c[1])); c = c * (1 - k_) + (C + d * (rs + off_)) * k_
        if body is not None and hang > 0.02:
            r = L["to"] * st + 0.004; Bp, Bn = body
            for _ in range(4):
                k = int(np.argmin(((Bp - c) ** 2).sum(1))); dd = float((c - Bp[k]) @ Bn[k])
                if dd >= r: break
                c = c + Bn[k] * (r - dd)
        cs.append((c, t, o, wd, sw, st))
    for i, (c, t, o, wd, sw, st) in enumerate(cs):
        w = L["w"] * sw
        for side, th in ((0, L["to"] * st), (1, -L["ti"] * st)):
            for a in range(SIDE):
                x = -1 + 2 * a / (SIDE - 1); xx = x if side == 0 else -x
                V.append(c + wd * (w * xx) + o * (th * (1 - x * x) ** 0.5)); UV.append((a / (SIDE - 1), s[i])); half.append(side)
    cen = np.array([c for c, *_ in cs])
    for side in (0, 1):                                                 # end points, one per half (a face never spans both rectangles)
        V += [cen[0] - unit(cen[1] - cen[0]) * 0.004, cen[-1] + unit(cen[-1] - cen[-2]) * 0.002]
        UV += [(0.5, 0.0), (0.5, 1.0)]; half += [side, side]
    R = 2 * SIDE; F = []
    for i in range(n - 1):
        for a in range(R):
            if a % SIDE == SIDE - 1:                                    # across a side edge: outer end -> inner start
                p, q = i * R + a, i * R + (a + 1) % R
                if np.allclose(V[p], V[q]): continue
            p0, p1 = i * R + a, i * R + (a + 1) % R; q0, q1 = p0 + R, p1 + R
            F += [(p0, q0, q1), (p0, q1, p1)]
    top, tip = n * R, n * R + 1
    for a in range(SIDE - 1):
        F += [(top, a + 1, a), (top + 2, SIDE + a + 1, SIDE + a)]
        b = (n - 1) * R
        F += [(tip, b + a, b + a + 1), (tip + 2, b + SIDE + a, b + SIDE + a + 1)]
    V = np.array(V); F = np.array(F)
    vol = float((V[F[:, 0]] * np.cross(V[F[:, 1]], V[F[:, 2]])).sum() / 6)
    if vol < 0: F = F[:, ::-1]
    return V, np.array(UV), F, np.array(half), cen


def build_curtain():
    """The hair down her back as one closed sheet: an arc round the back of the head that flattens behind the shoulders,
    in lobes (every other column stands 5 mm proud and hangs lower, so the hem ends in points, not a straight cut), with
    an inner face 2 cm inside it, joined at the hem and at both side edges. Its top row sits inside the shell."""
    NC, NR = CUR_COLS, CUR_ROWS; ys = [1.745, 1.70, 1.66, 1.60, 1.54, 1.48, 1.43, 1.39]   # the top rows sit inside the shell; it comes out under the dome's widest line
    f = lambda y, v: float(np.interp(y, ys[::-1], v[::-1]))
    ax = lambda y: f(y, [0.070, 0.092, 0.105, 0.115, 0.127, 0.148, 0.160, 0.166])      # half width of the arc
    az = lambda y: f(y, [0.085, 0.118, 0.133, 0.143, 0.152, 0.163, 0.174, 0.180])      # depth behind the neck axis
    psi = lambda y: np.radians(f(y, [88, 88, 86, 78, 66, 58, 53, 50]))             # how far round the sides it reaches (pass 4: behind the neck below the ears, not inside the collar)
    out = np.zeros((NR + 1, NC + 1, 3)); inn = np.zeros((NR + 1, NC + 1, 3)); uv = np.zeros((NR + 1, NC + 1, 2)); S = np.zeros(NC + 1)
    for c in range(NC + 1):
        s = -1 + 2 * c / NC; S[c] = s; lobe = c % 2
        hem = 1.405 + 0.125 * abs(s) ** 2.2 - 0.012 * lobe + 0.008 * np.sin(c * 1.9)   # pass 4e: shallow lobes (deep points read as teal shards / pale tufts under the rim light)
        if s > 0.25: hem -= 0.02 * smooth(0.25, 0.8, s)                              # the swept side hangs a little longer
        for r in range(NR + 1):
            t = r / NR; y = 1.745 + (hem - 1.745) * t; a = s * psi(y)
            grow = 1.0 + (0.015 * lobe - 0.006) * smooth(0.3, 0.6, t) + 0.16 * smooth(0.3, 1.0, s) * t * t     # lobes; flare on her left
            low = float(smooth(0.35, 0.9, t))                                        # the lower half waves: an S the columns share
            wave = 0.030 * low * np.sin(t * 9.0 + c * 0.9)
            grow += 0.105 * low * np.sin(t * 9.4 + c * 0.9 + 1.0)
            # pass 4e: the side edges lie in against the head and neck below the shell (seen from the front they stood out
            # past her left ear as a thin fin, rim-lit teal in the game, 009/011)
            grow -= 0.10 * float(smooth(0.7, 1.0, abs(s))) * (1 - float(smooth(0.1, 0.5, t)))
            # pass 4f: and on her left down to the jaw: the flare and the wave are taken off the last columns there, so
            # nothing stands out behind her left ear at the front and three-quarter views
            if s > 0: grow -= float(smooth(0.6, 1.0, s)) * (1 - float(smooth(0.6, 0.95, t))) * (0.07 + 0.16 * t * t + 0.105 * max(0.0, low * np.sin(t * 9.4 + c * 0.9 + 1.0)))
            x = ax(y) * grow * np.sin(a) + wave * np.cos(a); z = -0.02 - az(y) * grow * np.cos(a) + wave * np.sin(a)
            out[r, c] = (x, y, z)
            th = 0.022 * (1 - 0.75 * smooth(0.7, 1.0, t))                             # thinner toward the tips
            n = unit([np.sin(a) / az(y), 0.0, -np.cos(a) / ax(y)])
            inn[r, c] = (x - n[0] * th, y + (0.008 if r == NR else 0.0), z - n[2] * th)
            uv[r, c] = (0.5 * lobe, 0.30 + 0.70 * t)
    # third block: the outer grid again on the dark texels, for the edge, hem and top strips (a face never spans both
    # rectangles); only its border is used, the rest is dropped below
    V = np.r_[out.reshape(-1, 3), inn.reshape(-1, 3), out.reshape(-1, 3)]; UV = np.r_[uv.reshape(-1, 2), uv.reshape(-1, 2), uv.reshape(-1, 2)]
    n1 = out.size // 3; half = np.r_[np.zeros(n1, int), np.ones(2 * n1, int)]; sv = np.tile(S, 3 * (NR + 1))
    io = np.arange(n1).reshape(NR + 1, NC + 1); ii = io + n1; ib = io + 2 * n1; F = []
    for r in range(NR):
        for c in range(NC):
            F += [(io[r, c], io[r + 1, c], io[r + 1, c + 1]), (io[r, c], io[r + 1, c + 1], io[r, c + 1])]
            F += [(ii[r, c], ii[r + 1, c + 1], ii[r + 1, c]), (ii[r, c], ii[r, c + 1], ii[r + 1, c + 1])]
        F += [(ib[r, 0], ii[r, 0], ii[r + 1, 0]), (ib[r, 0], ii[r + 1, 0], ib[r + 1, 0])]                    # her right edge
        F += [(ib[r, NC], ib[r + 1, NC], ii[r + 1, NC]), (ib[r, NC], ii[r + 1, NC], ii[r, NC])]              # her left edge
    for c in range(NC):
        F += [(ib[NR, c], ii[NR, c], ii[NR, c + 1]), (ib[NR, c], ii[NR, c + 1], ib[NR, c + 1])]              # the hem
        F += [(ib[0, c], ii[0, c + 1], ii[0, c]), (ib[0, c], ib[0, c + 1], ii[0, c + 1])]                    # the top (inside the shell)
    F = np.array(F)
    vol = float((V[F[:, 0]] * np.cross(V[F[:, 1]], V[F[:, 2]])).sum() / 6)
    if vol < 0: F = F[:, ::-1]
    used = np.zeros(len(V), bool); used[F.ravel()] = True; rm = -np.ones(len(V), int); rm[used] = np.arange(used.sum())
    V, UV, half, sv, F = V[used], UV[used], half[used], sv[used], rm[F]
    pw = G.weld(V, 1e-6); e = {}                                                       # closed and consistently wound
    for f_ in pw[F]:
        for a_, b_ in ((f_[0], f_[1]), (f_[1], f_[2]), (f_[2], f_[0])): e[(a_, b_)] = e.get((a_, b_), 0) + 1
    assert all(v == 1 and (k[1], k[0]) in e for k, v in e.items()), "curtain is not a closed, consistently wound sheet"
    return V, UV, F, half, sv


def paint(rect, base, seed, shade):
    """Strand streaks down the rectangle (v = root to tip): columns of lighter and darker brown that drift a little,
    darker at the root and the tip, a soft sheen band a third of the way down, darker toward both side edges."""
    x0, y0, w, h = rect; rng = np.random.default_rng(seed)
    col = np.zeros(w + 16)
    for per, amp in ((2, 0.24), (5, 0.18), (11, 0.12)):
        k = rng.standard_normal(w // per + 20); col += amp * np.interp(np.arange(w + 16) / per, np.arange(len(k)), k)
    yy, xx = np.mgrid[0:h, 0:w]; v = yy / (h - 1.0); u = xx / (w - 1.0)
    drift = 6.0 * np.sin(v * 7.5 + 0.7) + 1.2 * np.sin(v * 11.0 + u * 3.0)
    f = 1.0 + np.interp(xx + 8 + drift, np.arange(w + 16), col)
    f *= np.interp(v, [0, 0.06, 0.3, 0.42, 0.7, 1.0], [0.62, 0.9, 1.22, 1.06, 0.98, 0.84])
    f *= 0.86 + 0.14 * np.sin(np.pi * np.clip(u, 0, 1)) ** 0.7
    rgb = np.clip(np.array(base, float)[None, None, :] * (f * shade)[:, :, None], 0, 255)
    rgb[:, :, 0] += 2 * (f - 1); return np.clip(rgb, 0, 255).astype(np.uint8)


def rect_uv(rect, uv, tw=1024.0):
    x0, y0, w, h = rect
    return np.c_[(x0 + INSET + uv[:, 0] * (w - 2 * INSET)) / tw, (y0 + INSET + uv[:, 1] * (h - 2 * INSET)) / tw]


def patch_jpg(src, dst, rects, size):
    """Paste the painted rectangles and save with the source's own quantization tables and subsampling, so the blocks
    outside them decode as before."""
    im = Image.open(src); assert im.format == "JPEG" and im.size == (size, size), (src, im.size); im.load()
    before = np.asarray(im.convert("RGB")).astype(int); k = size / 1024.0; mask = np.zeros((size, size), bool)
    for (x0, y0, w, h), px in rects:
        box = (int(x0 * k), int(y0 * k), int((x0 + w) * k), int((y0 + h) * k)); p = Image.fromarray(px).convert(im.mode)
        im.paste(p.resize((box[2] - box[0], box[3] - box[1]), Image.LANCZOS), box[:2]); mask[box[1]:box[3], box[0]:box[2]] = True
    im.save(dst, quality="keep", subsampling="keep", progressive=bool(im.info.get("progressive")), optimize=True)
    after = np.asarray(Image.open(dst).convert("RGB")).astype(int); d = np.abs(after - before).max(2)
    return float(d[~mask].mean()), int(d[~mask].max()), float((d[~mask] > 8).mean())


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    j, b = G.load(src); h = G.Hero(src); V, F, names = h.V, h.F, h.jnames
    assert not any(n.startswith("sb_4") for n in h.names), "already has hair chains"
    lab = G.components(F, G.weld(V)); dom = np.array([names[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])

    # 1. the cap and goggles: every Head-only island that sits wholly above the hairline
    cap = []; head_isl = hair_isl = None
    for c in np.unique(lab):
        fs = np.where(lab == c)[0]; v = np.unique(F[fs]); P = V[v]
        if P[:, 1].min() > 1.715 and set(dom[v]) == {"Head"}: cap.append(c)
        elif P[:, 1].max() > 1.75 and len(fs) > 800 and "Head" in set(dom[v]): head_isl = c
        elif set(dom[v]) == {"Head"} and len(fs) > 300 and 1.58 < P[:, 1].min() < 1.63 and 1.70 < P[:, 1].max() < 1.75: hair_isl = c
    nf = int(np.isin(lab, cap).sum())
    assert len(cap) == 8 and nf == 983, ("cap + goggles: expected 8 islands / 983 faces", len(cap), nf)
    assert head_isl is not None and hair_isl is not None, (head_isl, hair_isl)
    # pass 4: the kit's short hair under the cap goes too (394 faces): its edge poked through the new hair at her right
    # temple; the skull under it is closed (the head island reaches y 1.766)
    nh = int((lab == hair_isl).sum()); assert nh == 394, ("kit hair: expected 394 faces", nh)
    keep = F[~np.isin(lab, cap + [hair_isl])]; used = np.zeros(len(V), bool); used[keep.ravel()] = True
    rm = -np.ones(len(V), int); rm[used] = np.arange(used.sum()); n_old = int(used.sum())
    raw0 = vertex_rows(j, b)[used]
    F0 = rm[keep]; V0, N0, UV0, J0, W0 = V[used], h.N[used], h.UV[used], h.J[used], h.W[used]

    # 2. geometry
    T = V[F[lab == head_isl]]                      # the skin only: the hair meets the skin, not the deleted kit hair
    sV, sUV, sF = build_shell(T)
    nV = [sV]; nUV = [rect_uv(RECT_LIT, sUV)]; nF = [sF]; lock_of = [np.full(len(sV), -1)]; off = len(sV); cens = []
    lock_s = [np.zeros(len(sV))]
    bm = ~np.char.startswith(dom[used].astype(str), "sb_")             # the old body and head (not the fan) for the push-out
    Bn = N0[bm] / np.maximum(np.linalg.norm(N0[bm], axis=1, keepdims=True), 1e-9); body = (V0[bm], Bn)
    for li, L in enumerate(LOCKS):
        lv, luv, lf, half, cen = build_lock(L, sV[sF], body); cens.append(cen); lock_s.append(luv[:, 1])
        uv = np.where(half[:, None] == 0, rect_uv(RECT_LIT, luv), rect_uv(RECT_DARK, luv))
        nV.append(lv); nUV.append(uv); nF.append(lf + off); lock_of.append(np.full(len(lv), li)); off += len(lv)
    cV, cUV, cF, chalf, cs_ = build_curtain()
    nV.append(cV); nUV.append(np.where(chalf[:, None] == 0, rect_uv(RECT_LIT, cUV), rect_uv(RECT_DARK, cUV))); nF.append(cF + off)
    lock_of.append(np.full(len(cV), len(LOCKS))); cur0 = off; off += len(cV); lock_s.append(np.zeros(len(cV))); lock_s = np.concatenate(lock_s)
    nV = np.concatenate(nV); nUV = np.concatenate(nUV); nF = np.concatenate(nF); lock_of = np.concatenate(lock_of)
    wid = G.weld(nV, 1e-5); fn = np.cross(nV[nF[:, 1]] - nV[nF[:, 0]], nV[nF[:, 2]] - nV[nF[:, 0]])
    acc = np.zeros((wid.max() + 1, 3))
    for c in range(3): np.add.at(acc, wid[nF[:, c]], fn)
    nN = acc[wid]; nN /= np.maximum(np.linalg.norm(nN, axis=1, keepdims=True), 1e-12)

    # 3. chains (physics_rig.py push_out + add_chain) and weights
    Gm = h.globals_(h.rest); pos = lambda n: Gm[h.names.index(n)][:3, 3]
    caps = [(nm, pos(a), pos(t) if t else pos(a), BODY_R[i], g) for i, (nm, a, t, g) in enumerate(SHAPES)]
    cs = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Sigilbound", "Core", "Rig", "BodyColliderData.cs")
    if os.path.exists(cs):
        m = re.search(r'\["%s"\]\s*=\s*new\[\]\s*\{([^}]*)\}' % HERO, open(cs).read())
        if m: assert np.allclose([float(x.strip().rstrip("f")) for x in m.group(1).split(",")], BODY_R), "BodyColliderData changed: update BODY_R"

    def gap(p):
        best = 9.0
        for (nm, A, B, r, g) in caps:
            if not (g & HAIR_MASK): continue
            ab = B - A; t = float(np.clip(((p - A) @ ab) / max(ab @ ab, 1e-12), 0, 1)); best = min(best, float(np.linalg.norm(p - (A + ab * t))) - r - JOINT_R)
        return min(best, p[1] - JOINT_R)

    def push_out(pts):
        jr = JOINT_R + 0.005; out = []
        for p in pts:
            p = np.array(p, float)
            for _ in range(3):
                for (nm, A, B, r, g) in caps:
                    if not (g & HAIR_MASK): continue
                    ab = B - A; t = float(np.clip(((p - A) @ ab) / max(ab @ ab, 1e-12), 0, 1)); c = A + ab * t
                    d = p - c; dl = float(np.linalg.norm(d))
                    if dl < r + jr: p = c + (d / max(dl, 1e-9) if dl > 1e-6 else np.array([0, 0, -1.0])) * (r + jr)
            out.append(p)
        return out

    nodes = j["nodes"]; sk = j["skins"][0]; ibm_new = []; chain_j = {}; chain_p = {}
    ai = h.names.index("Head"); Ga = Gm[ai]; ia = np.linalg.inv(Ga)
    Mr = np.eye(4); Mr[:3, :3] = Ga[:3, :3]; qa = G.qinv(G.mat_rot(Mr))
    for k, pts in CHAINS.items():
        pts0 = [np.array(p, float) for p in pts]; pts = [pts0[0]] + push_out(pts0[1:])
        moved = max(float(np.linalg.norm(a - b_)) for a, b_ in zip(pts, pts0))
        assert moved < 0.012, (k, "chain joint pushed %.1f cm out of a collider: move the lock with it" % (moved * 100))
        prev = None; out = []
        for s_, p_ in enumerate(pts):
            n_ = {"name": f"sb_{k}_{s_}", "translation": list(map(float, (ia @ np.r_[p_, 1])[:3] if s_ == 0 else p_ - pts[s_ - 1]))}
            if s_ == 0: n_["rotation"] = list(map(float, qa))
            nodes.append(n_); ni = len(nodes) - 1
            (nodes[ai] if s_ == 0 else nodes[prev]).setdefault("children", []).append(ni); prev = ni
            if s_ < len(pts) - 1:
                sk["joints"].append(ni); out.append(len(sk["joints"]) - 1)
                M = np.eye(4); M[:3, 3] = p_; ibm_new.append(np.linalg.inv(M))
        chain_j[k] = out; chain_p[k] = pts
    assert len(sk["joints"]) <= 255
    worst = min(gap(p) for pts in chain_p.values() for p in pts[1:])
    assert worst >= 0.0, ("chain joint inside a collider at rest", worst)

    hj = names.index("Head"); nJ = np.zeros((len(nV), 4), int); nW = np.zeros((len(nV), 4)); nJ[:, 0] = hj; nW[:, 0] = 1.0
    Jn = 3
    nj, sj = names.index("neck_01"), names.index("spine_03")
    for i in np.nonzero(lock_of >= 0)[0]:
        if lock_of[i] < len(LOCKS) and "body" in LOCKS[lock_of[i]]:
            b0, b1, b2 = LOCKS[lock_of[i]]["body"]; u = lock_s[i]
            wh = 1 - float(smooth(b0, b1, u)); wsp = float(smooth(b1, b2, u)); wn = max(0.0, 1 - wh - wsp)
            top = sorted([(hj, wh), (nj, wn), (sj, wsp)], key=lambda kv: -kv[1]); s_ = sum(w for _, w in top)
            nJ[i] = [kk for kk, _ in top] + [0]; nW[i] = [w / s_ for _, w in top] + [0.0]
            continue
        ws = {}; f = 0.0; side = 1.0
        # sw: how much of a lock follows its chain (the rest stays on Head). The two left locks at full swing stood off
        # her silhouette beside her chin when she fell back (Death01)
        if lock_of[i] < len(LOCKS): mix = LOCKS[lock_of[i]]["ch"]; low = cens[lock_of[i]][:, 1].min(); side = LOCKS[lock_of[i]].get("sw", 1.0)
        else:
            s = cs_[i - cur0]; xs = [a for a, _ in CUR_CHAINS]; low = 9.0
            k1 = int(np.clip(np.searchsorted(xs, s), 1, len(xs) - 1)); t = float(np.clip((s - xs[k1 - 1]) / (xs[k1] - xs[k1 - 1]), 0, 1))
            mix = {CUR_CHAINS[k1 - 1][1]: 1 - t, CUR_CHAINS[k1][1]: t}
            # the curtain's side edges (beside the neck, short, 9 cm in front of the back chains) stay on Head: on a back
            # chain they swung round under her chin when the head tipped back (Death01)
            side = float(1 - smooth(0.82, 1.0, abs(s)))
        for k, wk in mix.items():
            if wk <= 0: continue
            pts = chain_p[k]; ytop = pts[0][1]; yb = min(pts[-1][1], low)
            spv = float(np.clip((ytop - nV[i, 1]) / max(ytop - yb, 1e-3), 0, 1.15)) * Jn
            for bb in range(Jn):
                tent = 1.0 if (bb == 0 and spv <= 0.5) or (bb == Jn - 1 and spv >= Jn - 0.5) else max(0.0, 1 - abs(spv - (bb + 0.5)))
                if tent > 0: ws[chain_j[k][bb]] = ws.get(chain_j[k][bb], 0) + wk * tent
            f += wk * float(smooth(ytop + 0.03, ytop - 0.08, nV[i, 1]))      # above the chain roots: Head
        f *= side
        if f <= 0 or not ws: continue
        tot = sum(ws.values()); ws = {kk: v / tot * f for kk, v in ws.items()}; ws[hj] = ws.get(hj, 0) + (1 - f)
        top = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; s_ = sum(w for _, w in top)
        nJ[i] = [kk for kk, _ in top] + [0] * (4 - len(top)); nW[i] = [w / s_ for _, w in top] + [0.0] * (4 - len(top))

    b2 = set_geometry(j, b, np.r_[V0, nV], np.r_[N0, nN], np.r_[UV0, nUV], np.r_[J0, nJ], np.r_[W0, nW], np.r_[F0, nF + n_old], ibm_new, raw0)
    G.save(dst, j, b2)

    # 4. texels
    lit = paint(RECT_LIT, HAIR_RGB, 11, 1.0); dark = paint(RECT_DARK, HAIR_RGB, 23, 0.8)   # pass 4g: 0.62 -> 0.8 (keeps the underside out of the dark-lift band)
    da = patch_jpg(src_alb, dst_alb, [(RECT_LIT, lit), (RECT_DARK, dark)], 1024)
    ao_l = np.full((RECT_LIT[3], RECT_LIT[2], 3), 235, np.uint8); ao_d = np.full((RECT_DARK[3], RECT_DARK[2], 3), 200, np.uint8)
    do = patch_jpg(src_ao, dst_ao, [(RECT_LIT, ao_l), (RECT_DARK, ao_d)], Image.open(src_ao).size[0])
    for suf, flat in (("_normal.jpg", (128, 128, 255)), ("_glow.png", (0, 0, 0))):
        p = src[:-4] + suf
        if not os.path.exists(p): continue
        a = np.asarray(Image.open(p).convert("RGB")).astype(int); k = a.shape[0] / 1024.0
        for (x0, y0, w, hh) in (RECT_LIT, RECT_DARK):
            r = a[int(y0 * k):int((y0 + hh) * k), int(x0 * k):int((x0 + w) * k)]
            assert np.abs(r - np.array(flat)).max() <= 6, (suf, "not flat under the hair rectangle")

    # checks on the written file
    h2 = G.Hero(dst); P2, _ = h2.skin()
    assert np.abs(P2 - h2.V).max() < 2e-4, ("rest skin moved", float(np.abs(P2 - h2.V).max()))
    j2, bb2 = G.load(dst)
    same = np.array_equal(vertex_rows(j2, bb2)[:n_old], raw0) and np.array_equal(h2.F[:len(F0)], F0)   # bytes: position, normal, UV, joints, weights
    assert same, "an old vertex, weight, UV or face changed"
    uvpx = h2.UV[:n_old] * 1024
    for (x0, y0, w, hh) in (RECT_LIT, RECT_DARK):
        assert not ((uvpx[:, 0] > x0 - 2) & (uvpx[:, 0] < x0 + w + 2) & (uvpx[:, 1] > y0 - 2) & (uvpx[:, 1] < y0 + hh + 2)).any(), "an old UV sits in a hair rectangle"
    print(f"[hair] cap + goggles: {len(cap)} islands, {nf} faces; kit hair: {nh} faces; {len(V) - n_old} verts deleted; hair: {len(nF)} faces, {len(nV)} verts added "
          f"(shell {len(sF)} faces, curtain {len(cF)}, {len(LOCKS)} locks); faces {len(F)} -> {len(h2.F)}, verts {len(V)} -> {len(h2.V)}")
    print(f"[hair] chains {sorted(CHAINS)}: 3 bones + tip each, {len(ibm_new)} joints, skin joints {len(sk['joints'])}; worst rest gap {worst * 100:.1f} cm")
    print(f"[hair] old geometry identical: {same}; albedo outside the rectangles: mean diff {da[0]:.3f}, max {da[1]}, share > 8: {da[2]:.5f}; "
          f"ao: mean {do[0]:.3f}, max {do[1]}, share > 8: {do[2]:.5f}")


if __name__ == "__main__":
    main()
