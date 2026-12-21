"""Do the stored surface directions still suit a hero when a face shape is on? The shapes carry no direction changes, so a lid that is
folded away at rest and swings forward keeps its folded direction, and the game's edge light draws it pale (Bastian's Blink, run 50841339990).

    py shape_facing.py HERO.glb ...      for every shape: share of the area it moves that faces the front with a direction over 60 degrees off
"""
import sys, numpy as np
import glb_io as G
def shapes(j, b):
    p = j["meshes"][0]["primitives"][0]; n = j["accessors"][p["attributes"]["POSITION"]]["count"]; CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; out = {}
    for name, t in zip(j["meshes"][0].get("extras", {}).get("targetNames", []), p.get("targets", [])):
        a = j["accessors"][t["POSITION"]]; D = np.zeros((n, 3)); s = a.get("sparse"); o = lambda e: j["bufferViews"][e["bufferView"]].get("byteOffset", 0) + e.get("byteOffset", 0)
        if s: ix = np.frombuffer(bytes(b), CT[s["indices"]["componentType"]], s["count"], o(s["indices"])); D[ix] = np.frombuffer(bytes(b), np.float32, s["count"] * 3, o(s["values"])).reshape(-1, 3)
        elif "bufferView" in a: D = np.array(G.acc(j, b, t["POSITION"]), float)
        out[name] = D
    return out
def measure(h, D):
    F = h.F; X = h.V.astype(float) + D; mv = np.linalg.norm(D, axis=1) > 1e-4; g = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); A = np.linalg.norm(g, axis=1); u = g / (A[:, None] + 1e-15)
    n = h.N.astype(float)[F].sum(1); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-9; s = mv[F].any(1) & (u[:, 2] > .3); bad = s & ((n * u).sum(1) < .5); return s, bad, A, n, u
if __name__ == "__main__":
    for f in sys.argv[1:]:
        h = G.Hero(f); j, b = G.load(f)
        for name, D in shapes(j, b).items():
            s, bad, A, n, u = measure(h, D); print(f"{f[-24:]:26}{name:9} moved front area {A[s].sum()/2*1e4:6.1f} cm2, off by 60+ degrees {100*A[bad].sum()/max(A[s].sum(),1e-12):5.1f}%", "mean stored", n[bad].mean(0).round(2) if bad.any() else "")
