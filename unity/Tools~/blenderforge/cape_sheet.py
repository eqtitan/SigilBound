"""cape_sheet.py - replace a kit cape with a loose cloth SHEET hung from the shoulders (owner review 3, 2026-12-13: "fitted look
around back instead of cape acting as a sheet"; CAPE_STANDARD.md section 3).

    python cape_sheet.py SRC.glb DST.glb [--strands 7] [--bones 5] [--flare 0.6] [--folds 4.5] [--fold-depth 0.05] [--lean 7]

The kit cape (ubc.py make_cape) is a fitted garment: wrapped round the ribs, shaped round the pauldrons, the same width collar to hem.
This builds a new sheet in its place:
- a straight top line between the two shoulder points (upperarm joints), behind the pauldrons and the back; it touches the body only
  there. Flat across the back: no wrap round the ribs or sides; the edges hang straight down past the arms.
- a flared cut: wider at the hem than the collar (flare), falling from the top line with a lean that clears the back and seat.
- gathered folds that start small at the collar pins and deepen to the hem (folds across, fold-depth at the hem).
- thin cloth (two faces 3 mm apart, open edges) and a soft, gently uneven hem.
- its own chains: `strands` x `bones` (sb_20.. nodes _0.._bones, root under spine_03, globals unrotated as physics_rig), the collar
  strip above the roots 100% on spine_03, everything below on the chains only (bilinear between neighbouring strands and bones).
- UVs: one small patch of the old cape's cloth (the middle of its outer face), so the sheet keeps the cape's colour.
The old cape's triangles are dropped and its sb_2x nodes renamed (old_sb_..) so the spring rig ignores them. New attributes and
indices go into new accessors at the end of the buffer (float normals and UVs).
"""
import sys, os, argparse, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402

HALF_THICK = 0.0015
CLASP = ("spine_03", (0.0, 0.18, -0.09))   # Core/Rig/GearMounts.cs Mount_Cape_Clasp_Center (Standard archetype): bone, offset in model axes (m)
STANDOFF = 0.025                            # GearMounts.ArmourStandoff: the top line this far off the armour or body under it


def quat_of(R):
    w = math.sqrt(max(0.0, 1 + R[0, 0] + R[1, 1] + R[2, 2])) / 2
    if w > 1e-6: return [(R[2, 1] - R[1, 2]) / (4 * w), (R[0, 2] - R[2, 0]) / (4 * w), (R[1, 0] - R[0, 1]) / (4 * w), w]
    i = int(np.argmax(np.diag(R))); q = [0.0, 0.0, 0.0, 0.0]; q[i] = 1.0; return q


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--strands", type=int, default=7); ap.add_argument("--bones", type=int, default=5)
    ap.add_argument("--flare", type=float, default=0.6); ap.add_argument("--folds", type=float, default=4.5)
    ap.add_argument("--fold-depth", type=float, default=0.05); ap.add_argument("--lean", type=float, default=7.0)
    ap.add_argument("--clear", type=float, default=0.04); ap.add_argument("--nu", type=int, default=57); ap.add_argument("--nt", type=int, default=40)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    V, UV = h.V, h.UV
    isb = np.array([n.startswith("sb_2") for n in h.jnames])
    capew = (h.W * isb[h.J]).sum(1)
    wid = G.weld(V); comp = G.components(h.F, wid)
    fcape = capew[h.F].mean(1) > 0.5
    if not fcape.any(): sys.exit("no cape (sb_20..29) on this hero")
    ci = np.bincount(comp[fcape]).argmax()
    cf = comp == ci
    cv = np.zeros(len(V), bool); cv[h.F[cf].ravel()] = True
    body = ~cv
    Gl = h.globals_(h.rest)
    gpos = lambda n: Gl[h.names.index(n)][:3, 3]
    back = -1.0 if np.mean(V[cv, 2]) < np.mean(V[body, 2]) else 1.0
    out = lambda z: z * back
    ua, ub = gpos("upperarm_l"), gpos("upperarm_r")
    cx = float((ua[0] + ub[0]) / 2); hw0 = float(abs(ua[0] - ub[0]) / 2)
    # the collar line hangs from the Cape_Clasp mount socket (Mount_Cape_Clasp_Center, CAPE_STANDARD 9, Core/Rig/GearMounts.cs): rigid on its bone
    cb, co = CLASP; y0 = float(gpos(cb)[1] + co[1])
    lo = float(np.percentile(V[cv, 1], 1)); L = y0 - lo
    # the top line: behind everything between the shoulder points (pauldrons included), the armour standoff off
    B = V[body]; near = (np.abs(B[:, 0] - cx) < hw0 + 0.08)
    up = near & (B[:, 1] > y0 - 0.30) & (B[:, 1] < y0 + 0.05)
    o0 = float(out(B[up, 2]).max()) + STANDOFF
    # lean: just enough to clear the body below by `clear`, at least `lean` degrees
    slope = math.tan(math.radians(a.lean))
    for y in np.arange(y0 - 0.05, lo, -0.02):
        m = (np.abs(B[:, 0] - cx) < hw0) & (np.abs(B[:, 1] - y) < 0.01)
        if m.any(): slope = max(slope, (float(out(B[m, 2]).max()) + a.clear - o0) / (y0 - y))
    slope = min(slope, math.tan(math.radians(25)))
    # the sheet's mid-surface: u -1..1 across, t 0..1 down
    nu, nt = a.nu, a.nt
    us = np.linspace(-1, 1, nu); ts = np.linspace(0, 1, nt)
    def surf(u, t):
        hw = np.clip((t - 0.8) / 0.2, 0, 1); hw = hw * hw * (3 - 2 * hw)
        tt = t * (1 + (0.022 * np.sin(u * 3.9 + 0.4) + 0.012 * np.sin(u * 7.3 + 2.1)) / L * hw)   # soft, uneven hem (no notches)
        y = y0 - tt * L
        x = cx + u * hw0 * (1 + a.flare * tt ** 0.8)
        amp = 0.006 + a.fold_depth * tt
        # the folds the owner chose (6f091d85; "previous wrinkles looked much better", 2026-12-13): keep these as they are
        ph = math.pi * a.folds * (u + 1) + 0.9 * np.sin(u * 2.3 + 0.7)               # uneven fold spacing
        amp = amp * (0.75 + 0.25 * np.sin(u * 5.1 + 2.0))                              # and depth
        o = o0 + slope * (y0 - y) + amp * np.cos(ph)
        return np.stack([x, y, o * back], -1) if np.ndim(u) else np.array([x, y, o * back])
    U, T = np.meshgrid(us, ts)            # (nt, nu)
    P = surf(U, T)                        # mid-surface
    # normals of the mid-surface
    du = np.gradient(P, axis=1); dt = np.gradient(P, axis=0)
    N = np.cross(dt, du); N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9)
    if (N[..., 2] * back).mean() < 0: N = -N                     # outer face points away from the body
    outer = P + N * HALF_THICK; inner = P - N * HALF_THICK
    nv1 = nt * nu
    NV = np.concatenate([outer.reshape(-1, 3), inner.reshape(-1, 3)])
    NN = np.concatenate([N.reshape(-1, 3), -N.reshape(-1, 3)])
    UT = np.concatenate([np.stack([U, T], -1).reshape(-1, 2)] * 2)
    quads = []
    for r in range(nt - 1):
        for c in range(nu - 1):
            a0 = r * nu + c; quads.append((a0, a0 + 1, a0 + nu + 1, a0 + nu))
    quads = np.array(quads)
    tri_o = np.concatenate([quads[:, [0, 1, 2]], quads[:, [0, 2, 3]]])
    # winding: outer faces wind to N
    e = np.cross(NV[tri_o[:, 1]] - NV[tri_o[:, 0]], NV[tri_o[:, 2]] - NV[tri_o[:, 0]])
    if (e * NN[tri_o[:, 0]]).sum(1).mean() < 0: tri_o = tri_o[:, [0, 2, 1]]
    tri_i = tri_o[:, [0, 2, 1]] + nv1
    NF = np.concatenate([tri_o, tri_i])
    # UVs from the old cape at the same place (across, down)
    oc = np.nonzero(cv)[0]; OP = V[oc]
    otop = OP[:, 1].max(); ot = np.clip((otop - OP[:, 1]) / max(otop - lo, 1e-3), 0, 1)
    ou = np.zeros(len(oc))
    for k in range(20):
        m = (ot >= k / 20) & (ot <= (k + 1) / 20)
        if m.any():
            xs = OP[m, 0]; lo_, hi_ = np.percentile(xs, 2), np.percentile(xs, 98); ou[m] = np.clip((xs - (lo_ + hi_) / 2) / max((hi_ - lo_) / 2, 1e-3), -1, 1)
    oo = out(OP[:, 2]); keep = np.ones(len(oc), bool)
    for k in range(20):   # outer face only (the side that shows): the furthest back half of each row
        m = (ot >= k / 20) & (ot <= (k + 1) / 20)
        if m.sum() > 4: keep[m] = oo[m] >= np.median(oo[m])
    # one clean patch of the old cape's own cloth: the UV of the old outer face in the middle of the cape (nearest-point UVs across an
    # atlas speckled the sheet with seams), spread over a few texels so the cloth keeps the texture's grain
    mid = keep & (np.abs(ou) < 0.35) & (ot > 0.25) & (ot < 0.6)
    c = np.median(UV[oc][mid if mid.sum() > 8 else keep], 0)
    NUV = c + (UT - [0, 0.5]) * [0.004, 0.006]
    # chains: strands across, bones down from the root row
    t_root = min(0.06 / L, 0.1)
    su = np.linspace(-0.88, 0.88, a.strands)
    bt = np.linspace(t_root, 1.0, a.bones + 1)
    names = h.names
    sp3 = names.index("spine_03"); Gp = Gl[sp3]; Rp = Gp[:3, :3] / np.linalg.norm(Gp[:3, :3], axis=0)
    for i, n in enumerate(j["nodes"]):   # the old chains: renamed, so the spring rig no longer builds them
        nm = n.get("name", "")
        if nm.startswith("sb_2") and nm[4:5].isdigit(): n["name"] = "old_" + nm
    joints = list(j["skins"][0]["joints"]); ibm = list(h.IBM)
    jidx = np.zeros((a.strands, a.bones), int)
    for s in range(a.strands):
        pts = [surf(su[s], t) for t in bt]
        prev = None
        for q, p in enumerate(pts):
            node = {"name": f"sb_2{s}_{q}"}
            if q == 0:
                node["translation"] = [float(x) for x in (np.linalg.inv(Gp) @ np.r_[p, 1])[:3]]
                node["rotation"] = [float(x) for x in quat_of(Rp.T)]
            else: node["translation"] = [float(x) for x in p - pts[q - 1]]
            j["nodes"].append(node); ni = len(j["nodes"]) - 1
            (j["nodes"][sp3] if q == 0 else j["nodes"][prev]).setdefault("children", []).append(ni)
            if q < a.bones:
                joints.append(ni); M = np.eye(4); M[:3, 3] = p; ibm.append(np.linalg.inv(M)); jidx[s, q] = len(joints) - 1
            prev = ni
    j["skins"][0]["joints"] = joints; ibm = np.array(ibm)
    jsp3 = joints.index(sp3)
    NW = np.zeros((len(NV), 4)); NJ = np.zeros((len(NV), 4), int)
    for v in range(len(NV)):
        u, t = UT[v]
        if t < t_root: NW[v, 0] = 1; NJ[v, 0] = jsp3; continue
        fs = np.interp(u, su, np.arange(a.strands)); s0 = int(min(np.floor(fs), a.strands - 2)); fu = fs - s0
        c = np.interp(t, bt, np.arange(a.bones + 1)) - 0.5; b0 = int(np.clip(np.floor(c), 0, a.bones - 1)); b1 = min(b0 + 1, a.bones - 1)
        fb = float(np.clip(c - b0, 0, 1)) if c >= 0 else 0.0
        acc = {}
        for ss, ws in ((s0, 1 - fu), (s0 + 1, fu)):
            for bb, wb in ((b0, 1 - fb), (b1, fb)):
                k = jidx[ss, bb]; acc[k] = acc.get(k, 0) + ws * wb
        top = sorted(acc.items(), key=lambda x: -x[1])[:4]; tot = sum(w for _, w in top)
        for c_, (k, w) in enumerate(top): NW[v, c_] = w / tot; NJ[v, c_] = k
    # write: all attributes and the indices as new accessors (old + new vertices; the old cape's triangles dropped)
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    pr = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = pr["attributes"]
    def add(arr, ctype, typ, normalized=False):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}); binb.extend(arr.tobytes())
        acc = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
        if normalized: acc["normalized"] = True
        if typ == "VEC3" and ctype == 5126 and arr.ndim == 2: acc["min"] = [float(x) for x in arr.min(0)]; acc["max"] = [float(x) for x in arr.max(0)]
        j["accessors"].append(acc); return len(j["accessors"]) - 1
    n0 = len(V)
    Nold = h.N if h.N is not None else np.zeros_like(V)
    at["POSITION"] = add(np.concatenate([V, NV]).astype(np.float32), 5126, "VEC3")
    nall = np.concatenate([Nold, NN]); nall /= np.maximum(np.linalg.norm(nall, axis=1, keepdims=True), 1e-9)
    at["NORMAL"] = add(np.round(nall * 32767).astype(np.int16), 5122, "VEC3", True)          # as the kit GLBs: normalized short
    at["TEXCOORD_0"] = add(np.round(np.clip(np.concatenate([UV, NUV]), 0, 1) * 65535).astype(np.uint16), 5123, "VEC2", True)
    at["JOINTS_0"] = add(np.concatenate([h.J, NJ]).astype(np.uint8), 5121, "VEC4")
    at["WEIGHTS_0"] = add(np.concatenate([h.W, NW]).astype(np.float32), 5126, "VEC4")
    for k in list(at):
        if k not in ("POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"): del at[k]
    F = np.concatenate([h.F[~cf], NF + n0])
    big = F.max() >= 65535
    pr["indices"] = add(F.reshape(-1).astype(np.uint32 if big else np.uint16), 5125 if big else 5123, "SCALAR")
    j["skins"][0]["inverseBindMatrices"] = add(ibm.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, "MAT4")
    for t in pr.get("targets", []):   # sparse face shapes: more vertices only need a longer count
        for ai in t.values():
            if "sparse" in j["accessors"][ai] and "bufferView" not in j["accessors"][ai]: j["accessors"][ai]["count"] = len(nall)
    binb = G.drop_unused(j, binb); G.save(a.dst, j, binb)
    gap = []
    for frac in (0.3, 0.5, 0.7):
        y = y0 - frac * L; m = (np.abs(B[:, 0] - cx) < hw0) & (np.abs(B[:, 1] - y) < 0.01)
        gap.append(f"{(o0 + slope * frac * L - 0.006 - a.fold_depth * frac - float(out(B[m, 2]).max())) * 100:.0f}" if m.any() else "-")
    print(f"sheet {2 * hw0:.2f} m at the shoulders -> {2 * hw0 * (1 + a.flare):.2f} m at the hem, {L:.2f} m long, lean "
          f"{math.degrees(math.atan(slope)):.0f} deg; {a.strands} strands x {a.bones} bones of {L * (1 - t_root) / a.bones * 100:.0f} cm; "
          f"{len(NV)} vertices; least air off the back at 30/50/70% down: {' / '.join(gap)} cm")


if __name__ == "__main__":
    main()
