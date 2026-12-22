"""Ysabeau, round-3 review of build 50241177858 (L367 pass 7), separate islands only, so deleting them opens nothing:
- two flat image-to-3D plates under the cap brim at her temples (6 mm thick, 6.5 x 5 cm, Head-weighted): black/red cards beside
  her head in close-ups (main 1894 has them too);
- the image-to-3D sash (about 310 faces, rigid on spine_03) from her LEFT shoulder to her right hip and round the back: it
  crossed the card's strap (right shoulder to left hip, ysabeau_strap.py) as an X. Pass 5 only repainted it vest-olive, but as
  raised geometry it still caught the light as a second band.
(The "bare rod past the panel at her hip" in the same review is the folded fan panel itself seen edge-on, not the six spar rods:
removing the rods left it, removing the fan removed it. It goes with the fold decision, not here.)
    python ysabeau_trim.py SRC_HD.glb DST_HD.glb"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G



def set_geometry(j, binb, V, N, UV, J, W, F):
    """Replace the skinned primitive's vertices and triangles, same interleaved layout (as glb_io.set_geometry on the
    Talvo/Morwenna branches; kept here until that lands on main). Returns the new binary chunk."""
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
    ia = j["accessors"][prim["indices"]]; big = nv > 65535
    ia["componentType"] = 5125 if big else 5123; ia["count"] = int(F.size); ia.pop("byteOffset", None)
    ib = np.asarray(F, np.uint32 if big else np.uint16).ravel().tobytes()
    parts = {vbv: vb.tobytes(), ibv: ib}
    out = bytearray()
    for i, bv in enumerate(j["bufferViews"]):
        blob = parts.get(i, bytes(binb[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]))
        out += b"\0" * ((4 - len(out) % 4) % 4); bv["byteOffset"] = len(out); bv["byteLength"] = len(blob); out += blob
    j["buffers"][0]["byteLength"] = len(out)
    return out


src, dst = sys.argv[1:3]
j, b = G.load(src); h = G.Hero(src)
V, F = h.V, h.F; names = h.jnames
lab = G.components(F, G.weld(V))
dom = np.array([names[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
cards, sash = [], []
for c in np.unique(lab):
    fs = np.where(lab == c)[0]; v = np.unique(F[fs]); P = V[v]; ext = P.max(0) - P.min(0); bones = set(dom[v])
    if len(fs) <= 20 and ext[0] < 0.01 and 0.04 < ext[1] < 0.08 and 0.03 < ext[2] < 0.07 and P[:, 1].mean() > 1.65 \
            and 0.08 < abs(P[:, 0].mean()) < 0.12 and bones == {'Head'}:
        cards.append(c)
    elif 250 <= len(fs) <= 400 and bones == {'spine_03'} and ext[0] > 0.3 and ext[1] > 0.45 and P[:, 2].max() > 0.08 and P[:, 2].min() < -0.05:
        sash.append(c)
assert len(cards) == 2 and len(sash) == 1, (cards, sash)
drop = np.isin(lab, cards + sash)
keep = F[~drop]; used = np.zeros(len(V), bool); used[keep.ravel()] = True
rm = -np.ones(len(V), int); rm[used] = np.arange(used.sum())
b2 = set_geometry(j, b, V[used], h.N[used], h.UV[used], h.J[used], h.W[used], rm[keep])
G.save(dst, j, b2)
print(f"[trim] {len(cards)} temple plates and the old sash ({(lab == sash[0]).sum()} faces) deleted: faces {len(F)} -> {len(keep)}, verts {len(V)} -> {used.sum()}")
