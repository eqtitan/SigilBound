"""gear_seat.py - close one-sided armour shells and seat floating feather clumps (Ulfgar, L460).

--line A:B,...   pieces (vertex ranges, end included) that are single sheets facing out: every face with no inner face behind it gets one,
                 GAP further in, so the guard does not vanish from the inside and leave its rim floating (the game culls back faces).
--seat X         the small head-bound feather clumps at |x| >= X are moved in by --shift so their roots touch the helm.
--ao N           their occlusion, and that of the --light pieces (black dots on the left guard), is raised to at least N (their own texels only).
Data nothing uses is dropped from the file (glb_io.drop_unused).
Usage: python gear_seat.py SRC.glb DST.glb AO_IN.jpg AO_OUT.jpg --line 18322:18710,19362:19753 --seat 0.12 --shift 0.034 [--ao 150] [--gap 0.003] [--light A:B,...]
"""
import argparse
import numpy as np
from PIL import Image
import glb_io as G


def uv_mask(UV, F, h, w, pad):
    m = np.zeros((h, w), bool)
    for uv in UV[F] * [w, h]:
        lo = np.maximum(np.floor(uv.min(0)).astype(int) - pad, 0); hi = np.minimum(np.ceil(uv.max(0)).astype(int) + pad, [w - 1, h - 1])
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5)
        a1, a2 = uv[1] - uv[0], uv[2] - uv[0]; s = np.sign(a1[0] * a2[1] - a1[1] * a2[0]) or 1; e = np.ones(gx.shape, bool)
        for a, b in ((0, 1), (1, 2), (2, 0)): n = uv[b] - uv[a]; e &= s * (n[0] * (gy - uv[a][1]) - n[1] * (gx - uv[a][0])) / max(np.hypot(*n), 1e-9) >= -pad
        m[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1] |= e
    return m


def main():
    p = argparse.ArgumentParser()
    for a in ("src", "dst", "ao_in", "ao_out"): p.add_argument(a)
    p.add_argument("--line", required=True); p.add_argument("--seat", type=float, required=True); p.add_argument("--shift", type=float, required=True)
    p.add_argument("--ao", type=int, default=150); p.add_argument("--gap", type=float, default=0.003); p.add_argument("--light", default="")
    o = p.parse_args(); H = G.Hero(o.src); j, b = G.load(o.src); b = bytearray(b); V, N, UV, J, W = H.V.copy(), H.N, H.UV, H.J, H.W; F = H.F
    # feathers
    c = G.components(F, G.weld(H.V, 1e-5)); hd = H.jnames.index("Head"); clump = np.zeros(len(F), bool)
    for k in np.unique(c):
        v = np.unique(F[c == k]); q = H.V[v]
        if (J[v] == hd)[W[v] > .5].all() and np.abs(q[:, 0]).min() >= o.seat and q[:, 1].max() < 1.82 and q[:, 2].max() < 0:
            clump |= c == k; V[v, 0] -= np.sign(q[:, 0]) * o.shift
    print(f"feathers: {int(clump.sum())} triangles moved in {o.shift * 1000:.0f} mm")
    # linings
    Vn, Nn, src, Fn = [], [], [], []; base = len(V)
    for r in o.line.split(","):
        lo, hi = (int(x) for x in r.split(":")); f = F[(F >= lo).all(1) & (F <= hi).all(1)]; q = V[f]; n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); m = q.mean(1)
        need = []
        for t in range(len(f)):   # something of the same piece facing the other way close behind it?
            d = m - m[t]; back = (d @ n[t]); side = np.linalg.norm(d - back[:, None] * n[t], axis=1)
            if not ((n @ n[t] < -.6) & (back < .002) & (back > -.02) & (side < .02)).any(): need.append(t)
        g = f[need]; v = np.unique(g); w = G.weld(V[v], 1e-5); vn = np.zeros((w.max() + 1, 3)); at = np.full(len(V), -1); at[v] = np.arange(len(v))
        for t in need: np.add.at(vn, w[at[f[t]]], n[t])
        vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12); k = base + len(src)
        Vn += list(V[v] - vn[w] * o.gap); Nn += list(-vn[w]); src += v.tolist(); Fn += (k + at[g][:, [0, 2, 1]]).tolist()
        print(f"piece {r}: {len(f)} triangles, {len(need)} without an inside, lined")
    src = np.array(src); V2, N2, UV2, J2, W2 = np.r_[V, Vn], np.r_[N, Nn], np.r_[UV, UV[src]], np.r_[J, J[src]], np.r_[W, W[src]]; F2 = np.r_[F, np.array(Fn)]
    pr = next(m for m in j["meshes"] if "WEIGHTS_0" in m["primitives"][0]["attributes"])["primitives"][0]; at = pr["attributes"]
    def put(arr, like, typ):
        a0 = j["accessors"][like]; ct = a0["componentType"]; arr = np.asarray(arr, float)
        if a0.get("normalized"): mx = {5120: 127, 5121: 255, 5122: 32767, 5123: 65535}[ct]; arr = np.clip(np.round(arr * mx), -mx if ct in (5120, 5122) else 0, mx)
        arr = np.ascontiguousarray(arr.astype(np.dtype(G.CT[ct])))
        while len(b) % 4: b.append(0)
        if arr.ndim > 1 and arr.itemsize * arr.shape[1] % 4: raise SystemExit("unaligned layout")
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": arr.nbytes}); b.extend(arr.tobytes())
        ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": len(arr), "type": typ}
        if a0.get("normalized"): ac["normalized"] = True
        if typ == "VEC3" and ct == 5126: ac["min"] = [float(x) for x in arr.min(0)]; ac["max"] = [float(x) for x in arr.max(0)]
        j["accessors"].append(ac); return len(j["accessors"]) - 1
    data = {"POSITION": V2, "TEXCOORD_0": UV2, "JOINTS_0": J2, "WEIGHTS_0": W2}
    for k, arr in data.items(): at[k] = put(arr, at[k], j["accessors"][at[k]]["type"])
    # normals: three shorts are 6 bytes; the reader and Unity take them tightly packed, as the cape tools write them
    n = np.clip(np.round(N2 * 32767), -32767, 32767).astype(np.int16)
    while len(b) % 4: b.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": n.nbytes}); b.extend(n.tobytes()); j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5122, "normalized": True, "count": len(n), "type": "VEC3"}); at["NORMAL"] = len(j["accessors"]) - 1
    pr["indices"] = put(F2.reshape(-1), pr["indices"], "SCALAR")
    for t in pr.get("targets", []):
        for ai in t.values(): assert "bufferView" not in j["accessors"][ai]; j["accessors"][ai]["count"] = len(V2)
    b = G.drop_unused(j, b); G.save(o.dst, j, b)
    im = Image.open(o.ao_in); A = np.asarray(im.convert("L")).copy(); h, w = A.shape; 
    for x in filter(None, o.light.split(",")): lo, hi = (int(q) for q in x.split(":")); clump |= (F >= lo).all(1) & (F <= hi).all(1)
    mine = uv_mask(UV, F[clump], h, w, 2) & ~uv_mask(UV, F[~clump], h, w, 1); B = A.copy(); B[mine] = np.maximum(A[mine], o.ao)
    Image.fromarray(B).convert(im.mode).save(o.ao_out, quality=95, subsampling=0); print(f"occlusion: {int(mine.sum())} texels at {A[mine].mean():.0f} -> {B[mine].mean():.0f}; hero {len(F)} -> {len(F2)} triangles")


if __name__ == "__main__": main()
