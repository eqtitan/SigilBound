"""minimal GLB reader: positions (world), uvs, indices, first image bytes of the largest primitive"""
import json, struct, numpy as np
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
def load(path):
    b = open(path, "rb").read(); jl = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + jl]); bin0 = 20 + jl + 8
    def acc(i):
        a = j["accessors"][i]; bv = j["bufferViews"][a["bufferView"]]; n = NC[a["type"]]; dt = np.dtype(CT[a["componentType"]])
        off = bin0 + bv.get("byteOffset", 0) + a.get("byteOffset", 0); st = bv.get("byteStride", 0)
        if st and st != dt.itemsize * n:
            raw = np.frombuffer(b, np.uint8, st * (a["count"] - 1) + dt.itemsize * n, off)
            out = np.stack([np.frombuffer(raw[k * st:k * st + dt.itemsize * n].tobytes(), dt) for k in range(a["count"])])
        else: out = np.frombuffer(b, dt, a["count"] * n, off).reshape(a["count"], n)
        if a.get("normalized"): out = out.astype(np.float32) / np.iinfo(dt).max
        return out
    best = None
    for m in j["meshes"]:
        for p in m["primitives"]:
            c = j["accessors"][p["attributes"]["POSITION"]]["count"]
            if best is None or c > best[0]: best = (c, p)
    p = best[1]; at = p["attributes"]
    out = {"P": acc(at["POSITION"]).astype(np.float64), "UV": acc(at["TEXCOORD_0"]).astype(np.float64), "I": acc(p["indices"]).reshape(-1, 3).astype(np.int64), "json": j}
    for k in ("JOINTS_0", "WEIGHTS_0", "NORMAL"):
        if k in at: out[k] = acc(at[k])
    if j.get("images"):
        im = j["images"][0]
        if "bufferView" in im:
            bv = j["bufferViews"][im["bufferView"]]; out["img"] = b[bin0 + bv.get("byteOffset", 0):bin0 + bv.get("byteOffset", 0) + bv["byteLength"]]
    return out
