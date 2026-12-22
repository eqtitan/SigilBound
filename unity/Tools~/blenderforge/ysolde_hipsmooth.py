"""ysolde_hipsmooth.py - smooth skin weights in the hip / skirt band of a skinned hero GLB (regen-a, 2026-12-18).

    python ysolde_hipsmooth.py SRC.glb DST.glb [--band y0,y1] [--x 0.32] [--iters 8] [--a 0.5]

Ysolde's leather skirt panels are one shell with her thighs (TRELLIS-2 fuses them); i3d_rig gives the panels a pelvis
share and the leg next to them full thigh, so the one row of triangles between them tears (3x+ stretch) when a knee comes
up (Jog_Fwd_Loop, the Sword_Attack lunge). Laplacian smoothing of the weights over the position-welded mesh, inside the
band only, spreads that step over several rows. Joints stay the top four by weight; vertices outside the band are fixed
(they anchor the smoothing). Bones never gain weight on a vertex unless a welded neighbour already has them."""
import sys, json, struct, numpy as np


def main():
    a = sys.argv[1:]; src, dst = a[0], a[1]
    opt = lambda k, d: a[a.index(k) + 1] if k in a else d
    y0, y1 = map(float, opt("--band", "0.50,0.98").split(",")); xm = float(opt("--x", "0.32")); it = int(opt("--iters", "8")); al = float(opt("--a", "0.5"))
    b = bytearray(open(src, "rb").read()); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); bin0 = 20 + n + 8
    acc, bvs = j["accessors"], j["bufferViews"]
    pr = max((p for m in j["meshes"] for p in m["primitives"]), key=lambda p: acc[p["attributes"]["POSITION"]]["count"])

    def arr(ai, dt, nc):
        x = acc[ai]; bv = bvs[x["bufferView"]]; st = bv.get("byteStride", 0) or np.dtype(dt).itemsize * nc
        off = bin0 + bv.get("byteOffset", 0) + x.get("byteOffset", 0); cnt = x["count"]
        raw = np.frombuffer(bytes(b[off:off + st * (cnt - 1) + np.dtype(dt).itemsize * nc]) + b"\0" * st, np.uint8)
        out = np.stack([np.frombuffer(raw[i * st:i * st + np.dtype(dt).itemsize * nc].tobytes(), dt) for i in range(cnt)])
        return out, off, st
    A = pr["attributes"]; assert acc[A["WEIGHTS_0"]]["componentType"] == 5126 and acc[A["JOINTS_0"]]["componentType"] == 5121
    P, _, _ = arr(A["POSITION"], "<f4", 3); Jn, jo, js = arr(A["JOINTS_0"], "u1", 4); Wt, wo, ws = arr(A["WEIGHTS_0"], "<f4", 4)
    ia = acc[pr["indices"]]; ct = {5123: "<u2", 5125: "<u4"}[ia["componentType"]]; bv = bvs[ia["bufferView"]]
    I = np.frombuffer(bytes(b[bin0 + bv.get("byteOffset", 0) + ia.get("byteOffset", 0):][:ia["count"] * np.dtype(ct).itemsize]), ct).reshape(-1, 3)
    nj = len(j["skins"][0]["joints"]); nv = len(P)
    D = np.zeros((nv, nj)); np.add.at(D, (np.repeat(np.arange(nv), 4), Jn.reshape(-1).astype(int)), Wt.reshape(-1))
    key = np.round(P / 1e-4).astype(np.int64); _, wid = np.unique(key, axis=0, return_inverse=True); wid = wid.reshape(-1); nw = wid.max() + 1
    Dw = np.zeros((nw, nj)); cnt = np.bincount(wid, minlength=nw); np.add.at(Dw, wid, D); Dw /= cnt[:, None]
    E = np.r_[I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]]; E = wid[E]; E = E[E[:, 0] != E[:, 1]]; E = np.unique(np.sort(E, 1), axis=0)
    Pw = np.zeros((nw, 3)); np.add.at(Pw, wid, P); Pw /= cnt[:, None]
    free = (Pw[:, 1] > y0) & (Pw[:, 1] < y1) & (np.abs(Pw[:, 0]) < xm)
    deg = np.bincount(E.reshape(-1), minlength=nw).astype(float)
    for _ in range(it):
        S = np.zeros_like(Dw); np.add.at(S, E[:, 0], Dw[E[:, 1]]); np.add.at(S, E[:, 1], Dw[E[:, 0]])
        avg = S / np.maximum(deg, 1)[:, None]; Dw[free] = (1 - al) * Dw[free] + al * avg[free]
    Dn = Dw[wid]; ch = free[wid]
    top = np.argsort(-Dn, 1)[:, :4]; tw = np.take_along_axis(Dn, top, 1); tw /= np.maximum(tw.sum(1, keepdims=True), 1e-9)
    for v in np.where(ch)[0]:
        struct.pack_into("<4B", b, jo + v * js, *[int(x) for x in top[v]]); struct.pack_into("<4f", b, wo + v * ws, *[float(x) for x in tw[v]])
    open(dst, "wb").write(b); print(f"hipsmooth: {int(ch.sum())} of {nv} vertices in the band y {y0}-{y1} |x|<{xm}, {it} passes at {al}")


if __name__ == "__main__":
    main()
