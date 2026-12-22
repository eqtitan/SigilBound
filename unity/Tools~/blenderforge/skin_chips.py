"""Gives triangles the texture never painted (grey chips in Bastian's neck, ears and nostrils) the colour of the skin round them:
each gets a little cell of its own in an empty part of the texture. No triangle is added.

    py skin_chips.py HERO.glb OUT.glb ALBEDO_IN ALBEDO_OUT X Y TRI,TRI,...      X, Y: corner of the empty texture space (6 px a triangle)"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree
src, dst, ain, aout, x0, y0, tris = sys.argv[1:8]; x0, y0 = int(x0), int(y0); sel = np.array([int(t) for t in tris.split(",")]); h = G.Hero(src); V, F, U = h.V.astype(float), h.F, h.UV.astype(float); alb = np.asarray(Image.open(ain).convert("RGB")).astype(float); H, W = alb.shape[:2]
j, b = G.load(src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]; assert not p.get("targets"), "made for a hero without face shapes"
w = np.array([(1, 1, 1), (4, 1, 1), (1, 4, 1), (1, 1, 4)], float); w /= w.sum(1, keepdims=True); hd = h.jnames.index("Head"); near = np.where(np.linalg.norm(V[F].mean(1) - V[(h.J[:, 0] == hd)].mean(0), axis=1) < .25)[0]; near = near[~np.isin(near, sel)]
P = np.einsum("kc,fcd->fkd", w, V[F[near]]).reshape(-1, 3); q = np.einsum("kc,fcd->fkd", w, U[F[near]]).reshape(-1, 2); C = np.stack([ndimage.map_coordinates(alb[..., k], [q[:, 1] * H - .5, q[:, 0] * W - .5], order=1, mode="nearest") for k in range(3)], 1)
skin = (C[:, 0] > C[:, 2] + 28) & (C @ [.3, .59, .11] > 80); tree = cKDTree(P[skin]); col = np.median(C[skin][tree.query(V[F[sel]].mean(1), k=9)[1]], 1)
nv = len(V); both = F[sel].ravel(); F2 = F.copy(); F2[sel] = nv + np.arange(len(both)).reshape(-1, 3); uv = []
for i, c in enumerate(col): cx, cy = x0 + 6 * (i % 8), y0 + 6 * (i // 8); alb[cy:cy + 6, cx:cx + 6] = c; uv += [[(cx + 3) / W, (cy + 3) / H]] * 3
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
def view(raw, **kw):
    while len(b) % 4: b.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(raw), **kw}); b.extend(raw); return len(j["bufferViews"]) - 1
for i in A.values():
    ac = j["accessors"][i]; bv = j["bufferViews"][ac["bufferView"]]; es = CT[ac["componentType"]]().nbytes * NC[ac["type"]]; st = bv.get("byteStride", es); o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0); w4 = (es + 3) // 4 * 4
    R = np.stack([np.frombuffer(bytes(b[o + r * st:o + r * st + es]), np.uint8) for r in range(nv)]); R = np.concatenate([R, R[both]]); ac["bufferView"] = view(np.pad(R, ((0, 0), (0, w4 - es))).tobytes(), byteStride=w4, target=34962); ac["byteOffset"] = 0; ac["count"] = len(R)
G.write_acc(b, j, A["TEXCOORD_0"], np.concatenate([U, np.array(uv)])); ic = j["accessors"][p["indices"]]; ic["bufferView"] = view(F2.ravel().astype(CT[ic["componentType"]]).tobytes(), target=34963); ic["byteOffset"] = 0
refs = [x for x in j["accessors"] if "bufferView" in x] + [x for x in j.get("images", []) if "bufferView" in x]; nb, vs, m = bytearray(), [], {}
for k in sorted({r["bufferView"] for r in refs}): v = dict(j["bufferViews"][k]); o = v.get("byteOffset", 0); nb.extend(b"\0" * (-len(nb) % 4)); v["byteOffset"] = len(nb); nb += b[o:o + v["byteLength"]]; m[k] = len(vs); vs.append(v)
for r in refs: r["bufferView"] = m[r["bufferView"]]
j["bufferViews"] = vs; j["buffers"][0]["byteLength"] = len(nb); G.save(dst, j, nb); Image.fromarray(alb.clip(0, 255).round().astype(np.uint8)).save(aout, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1"); print(len(sel), "chips; vertices", nv, "->", nv + len(both))
