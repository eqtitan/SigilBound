"""Marks a hero's parts for calmer edge light in the mesh colour's blue (shader _CalmMark, HeroModels.CalmMarkOf, L505). The game's edge
light takes no shade and no shadow, so a large flat part seen edge-on fills with it: Vorgrim's shin and thigh turned cream when he kneels
(build 51226471283; not his stored directions: normal_fix.py and cloth_normals.py left both patches as they were).

    py calm_mark.py HERO.glb REGEX:KEEP[:YMIN] [...]      in place; adds the mesh colour (white) if the model has none

REGEX picks bones by name, KEEP is the share of the edge light left there (blue; with a CalmMarkOf share of 0 it is exact), YMIN leaves
points below that height (m, bind pose) alone. The mark follows the skin weights, so it fades out over a joint instead of ending in a line."""
import re, sys, numpy as np
import glb_io as G

glb, rules = sys.argv[1], [r.split(":") for r in sys.argv[2:]]; h = G.Hero(glb); j, b = G.load(glb); b = bytearray(b)
keep = np.ones(len(h.V)); W = h.W / np.maximum(h.W.sum(1, keepdims=True), 1e-9)
for r in rules:
    on = np.array([bool(re.search(r[0], n)) for n in h.jnames]); s = (W * on[h.J]).sum(1); s = s * s * (3 - 2 * s)
    if len(r) > 2: s *= np.clip((h.V[:, 1] - float(r[2])) / 0.04, 0, 1)
    keep = np.minimum(keep, 1 - s * (1 - float(r[1]))); print(f"[calm] {r[0]}: {int((s > .5).sum())} points keep {r[1]}")
P = j["meshes"][0]["primitives"][0]["attributes"]; assert j["accessors"][P["POSITION"]]["count"] == len(h.V)
if "COLOR_0" in P: col = np.round(G.acc(j, bytes(b), P["COLOR_0"]) * 255) / 255; col[:, 2] = keep; G.write_acc(b, j, P["COLOR_0"], col)
else:
    col = np.full((len(h.V), 4), 255, np.uint8); col[:, 2] = np.round(keep * 255)
    while len(b) % 4: b.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": col.size, "byteStride": 4, "target": 34962}); b += col.tobytes()
    j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5121, "normalized": True, "count": len(col), "type": "VEC4"})
    P["COLOR_0"] = len(j["accessors"]) - 1; j["buffers"][0]["byteLength"] = len(b)
G.save(glb, j, b)
