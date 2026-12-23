"""rim_line.py - give the kit shoulder guards an inside, so their rim no longer floats seen from the front (13 heroes share the guard;
Ulfgar's was lined by gear_seat.py, L476).

The guard is a single sheet facing out: the game culls back faces, so from inside only its rim shows. The guards are found by shape:
pieces bound to an upper arm, 300-450 triangles, centred |x| 0.17-0.28 m, y 1.48-1.56 m (the front and back plates below them, y 1.45, are closed). Every face with no inner face behind it
gets one, --gap further in (as gear_seat.py --line) except on the guard's open rim, where the lining's edge is joined to it (pinned), and that lining is then simplified to --keep of its triangles with its border
locked (Tools~/models/lining_simplify.mjs): it is seen only from inside, in the guard's own shade, so it needs no detail, and most of
these heroes may not grow by more than 1% (rarity_bands.json overUntilRemodel).
--front: line the dome and the narrow outer strip of each guard, but only the faces that turn their back to a front view (the
         loops a player sees from the front); the lining's edge stays locked (an edge pulled in left light slits). Kit guards with
         the strip only (Hask, Hobb, Malachar, Silas, Gorrum).
A lining joined to the whole rim keeps every rim vertex (+640 triangles on Hobb): too many for 1%. Its other edges stay open
(tear_check "holes" grows by the lining's edge, hidden inside the guard).
--err E: the lining's border may move too, by at most E of its size (0.01 of a 0.2 m guard = 2 mm), where the locked border cannot
          reach --keep (a strip-shaped lining is nearly all border).
Usage: python rim_line.py SRC.glb DST.glb [--keep 0.3] [--err 0.01] [--gap 0.003] [--max N]   (--max: stop with an error past N triangles)
"""
import argparse
import json
import os
import subprocess
import numpy as np
import glb_io as G

HERE = os.path.dirname(os.path.abspath(__file__))


def patch(prefix, uvs, ao_min=None, ao_max=255, shade=None):
    """One UV on the guard's own paint: no glow, flat normal, plain (low local spread), dark (near the 40th percentile of the guard),
    and not in a baked-shadow pit (the AO there within reach of the guard's median: Hask's inside sat on AO 14 and read pure black)."""
    from PIL import Image
    ld = lambda sfx: np.asarray(Image.open(f"{prefix}_{sfx}").convert("RGB"), float)
    alb, nrm = ld("albedo.jpg"), ld("normal.jpg"); glow = ld("glow.png") if os.path.exists(f"{prefix}_glow.png") else np.zeros_like(alb)
    mat = ld("mat.png") if os.path.exists(f"{prefix}_mat.png") else None
    ao = ld("ao.jpg") if os.path.exists(f"{prefix}_ao.jpg") else None
    def at(img, uv, r=3):
        h, w = img.shape[:2]; x, y = int(uv[0] % 1 * w), int(uv[1] % 1 * h)
        return img[max(0, y - r):y + r + 1, max(0, x - r):x + r + 1].reshape(-1, 3)
    rows = []
    for uv in uvs:
        a = at(alb, uv); lum = a.mean(); spread = a.std(0).mean(); g = at(glow, uv).max()
        nd = np.abs(at(nrm, uv).mean(0) - [128, 128, 255]).max(); ms = at(mat, uv).std(0).max() if mat is not None else 0
        rows.append((lum, spread, g, nd, ms, np.median(at(ao, uv)) if ao is not None else 255, at(ao, uv).std() if ao is not None else 0))
    r = np.array(rows); ok = (r[:, 2] < 8) & (r[:, 3] < 15) & (r[:, 4] < 10) & (r[:, 5] >= (ao_min if ao_min is not None else 0.75 * np.median(r[:, 5]))) & ((r[:, 6] < 15) if ao_min is not None else True) & (r[:, 5] <= ao_max)
    if not ok.any(): raise SystemExit("no plain glow-free patch on this guard")
    q = r[ok]; i = np.nonzero(ok)[0]; dark = q[:, 0] <= np.percentile(q[:, 0], 60)
    best = i[dark][np.argmin(q[dark, 1] + 0.3 * np.abs(q[dark, 0] - np.percentile(q[:, 0], 40)))]
    if shade is not None:   # aim at a shade: paint brightness x baked shadow (an inside should read like the rim's underside)
        best = i[np.argmin(np.abs(q[:, 0] * q[:, 5] - shade) / shade + 0.05 * q[:, 1])]
    print(f"  patch uv {uvs[best].round(4).tolist()} lum {r[best,0]:.0f} spread {r[best,1]:.1f} glow {r[best,2]:.0f} normal-dev {r[best,3]:.0f} ao {r[best,5]:.0f} (spread {r[best,6]:.0f})")
    return uvs[best]

def guards(H, strips=False):
    c = G.components(H.F, G.weld(H.V, 1e-5)); out = []
    for k in np.unique(c):
        f = c == k; v = np.unique(H.F[f]); q = H.V[v]; m = q.mean(0)
        top = H.jnames[np.bincount(H.J[v][:, 0], H.W[v][:, 0]).argmax()]
        if top.startswith("upperarm") and (140 if strips else 300) <= f.sum() <= 450 and .17 <= abs(m[0]) <= (.31 if strips else .28) and 1.48 <= m[1] <= 1.56: out.append(f)
    return out


def main():
    p = argparse.ArgumentParser(); p.add_argument("src"); p.add_argument("dst"); p.add_argument("--keep", type=float, default=.3)
    p.add_argument("--gap", type=float, default=.003); p.add_argument("--max", type=int, default=0); p.add_argument("--err", type=float, default=0); p.add_argument("--front", action="store_true"); p.add_argument("--maps", default="", help="map prefix, e.g. ../models/heroes_hd/SB_Hero_silas_HD: lining uses one plain dark guard texel")
    o = p.parse_args(); H = G.Hero(o.src); j, b = G.load(o.src); b = bytearray(b); V, N, UV, J, W, F = H.V, H.N, H.UV, H.J, H.W, H.F
    gs = guards(H, o.front)
    if len(gs) not in ((4,) if o.front else (1, 2)): raise SystemExit(f"found {len(gs)} shoulder guard pieces")
    Vn, Nn, src, Fn, per = [], [], [], [], []; base = len(V)
    for gmask in gs:
        f = F[gmask]; q = V[f]; n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); m = q.mean(1)
        need = [t for t in range(len(f)) if not (lambda d: ((n @ n[t] < -.6) & (d @ n[t] < .002) & (d @ n[t] > -.02) & (np.linalg.norm(d - (d @ n[t])[:, None] * n[t], axis=1) < .02)).any())(m - m[t])]
        if o.front:   # only faces that turn their back to a front view (az -35..35, el 12): their lining is what the front shows
            vw = [np.array([np.sin(np.radians(a)) * np.cos(np.radians(12)), np.sin(np.radians(12)), np.cos(np.radians(a)) * np.cos(np.radians(12))]) for a in (-35, -20, 0, 20, 35)]
            need = [t for t in need if any(n[t] @ x < -.05 for x in vw)]
        g = f[need]; v = np.unique(g); w = G.weld(V[v], 1e-5); vn = np.zeros((w.max() + 1, 3)); at = np.full(len(V), -1); at[v] = np.arange(len(v))
        for t in need: np.add.at(vn, w[at[f[t]]], n[t])
        vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
        # the guard's rim: welded edges of the guard used by one face. Lining vertices there sit ON the rim (no gap) and are pinned,
        # so lining and guard close into one shell: no new open edge (tear_check "holes" is open boundary length)
        gw = G.weld(V, 1e-5); ge = np.sort(np.r_[gw[f][:, [0, 1]], gw[f][:, [1, 2]], gw[f][:, [2, 0]]], 1); ue, cnt = np.unique(ge, axis=0, return_counts=True)
        rim = np.isin(gw[v], ue[cnt == 1].ravel())
        lv = V[v] - vn[w] * o.gap * ~rim[:, None]; lf = at[g][:, [0, 2, 1]]
        # weld the lining for the simplifier (UV seams split vertices; an unwelded sheet has borders everywhere and cannot simplify)
        wl = G.weld(lv, 1e-6); rep = np.zeros(wl.max() + 1, int); rep[wl] = np.arange(len(lv)); lfw = rep[wl[lf]]
        target = max(8, int(round(len(lf) * o.keep)))
        r = subprocess.run(["node", os.path.join(HERE, "..", "models", "lining_simplify.mjs")], input=json.dumps({"V": lv.ravel().tolist(), "F": lfw.ravel().tolist(), "target": target, "err": o.err or .05, "lock": not o.err, "pin": np.unique(rep[wl[np.nonzero(rim)[0]]]).tolist()}), capture_output=True, text=True, check=True)
        out = np.array(json.loads(r.stdout)["F"], int).reshape(-1, 3); keep = np.unique(out); remap = np.full(len(lv), -1); remap[keep] = np.arange(len(keep)); k = base + len(src)
        per.append(len(keep)); Vn += list(lv[keep]); Nn += list(-vn[w][keep]); src += v[keep].tolist(); Fn += (k + remap[out]).tolist()
        print(f"guard {int(np.unique(f).min())}:{int(np.unique(f).max())}: {len(f)} triangles, {len(need)} without an inside, lined with {len(out)}")
    src = np.array(src); luv = UV[src]
    if o.maps:   # every lining corner samples one plain dark patch of its own guard's paint (copied seam UVs ran across the sheet: stripes, specks)
        luv = np.zeros((len(src), 2)); ofs = 0
        for gi, cnt in enumerate(per):
            luv[ofs:ofs + cnt] = patch(o.maps, UV[np.unique(F[gs[gi]])]); ofs += cnt
    V2, N2, UV2, J2, W2 = np.r_[V, Vn], np.r_[N, Nn], np.r_[UV, luv], np.r_[J, J[src]], np.r_[W, W[src]]; F2 = np.r_[F, np.array(Fn)]
    if o.max and len(F2) > o.max: raise SystemExit(f"{len(F2)} triangles is over the limit {o.max}: lower --keep")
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
    for k, arr in {"POSITION": V2, "TEXCOORD_0": UV2, "JOINTS_0": J2, "WEIGHTS_0": W2}.items(): at[k] = put(arr, at[k], j["accessors"][at[k]]["type"])
    n = np.clip(np.round(N2 * 32767), -32767, 32767).astype(np.int16)   # three shorts, tightly packed, as gear_seat.py writes them
    while len(b) % 4: b.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": n.nbytes}); b.extend(n.tobytes()); j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5122, "normalized": True, "count": len(n), "type": "VEC3"}); at["NORMAL"] = len(j["accessors"]) - 1
    pr["indices"] = put(F2.reshape(-1), pr["indices"], "SCALAR")
    for t in pr.get("targets", []):
        for ai in t.values(): assert "bufferView" not in j["accessors"][ai]; j["accessors"][ai]["count"] = len(V2)
    b = G.drop_unused(j, b); G.save(o.dst, j, b); print(f"hero {len(F)} -> {len(F2)} triangles (+{len(F2) - len(F)})")


if __name__ == "__main__": main()
