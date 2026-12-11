"""Press the back of a kit hero's vest in under its cape (docs/sigilbound/art/GEAR_PHYSICS.md 3): for clothing that stands through
the cape at REST, at the same spot in every clip, which no spring setting can move (Clemence, 2026-12-11).

    python under_cape.py SRC.glb DST.glb --y LO HI --push METRES [--z FROM FULL] [--x FULL TO]

Every vertex outside the cape piece that rides the trunk (spine_*, clavicles, no arm) moves forward (+z) by push x a
smooth band over height (0 at LO - 3 cm and HI + 3 cm, full between) x a ramp over depth (0 in front of FROM, full behind FULL) x a
fade to the side (full inside x FULL, 0 past TO: the sleeve keeps its shape). One smooth field for all
layers keeps shirt, vest and straps in order. Positions only: vertex order, weights, UVs and every index-based tool still fit.

    --paint ALBEDO_IN.jpg ALBEDO_OUT.jpg [--below 195]

Also cleans smudges painted on the cape: pixels only cape triangles use and darker than --below take the colour of the clean
cape around them (a wide blur of the clean pixels); every other pixel is copied.

    --clear THIGH CALF

Moves cape pivots (sb_2k_i, i >= 1) that rest inside the thigh or calf at these radii (the hero's ThighR / CalfR in SpringRigs.cs)
straight out to 3 mm clear of them plus the 2.5 cm joint radius (PhysicsTests rest rule), and the cloth with them: moving the pivots alone left the cloth as close to the legs as before."""
import os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def main():
    a = sys.argv[1:]
    if len(a) < 2: raise SystemExit(__doc__)
    num = lambda f, n, d: [float(x) for x in a[a.index(f) + 1:a.index(f) + 1 + n]] if f in a else d
    lo, hi = num("--y", 2, None); push, = num("--push", 1, None); z0, z1 = num("--z", 2, [0.0, -0.07]); x0, x1 = num("--x", 2, [0.15, 0.20])
    j, b = g.load(a[0]); b = bytearray(b); at = j["meshes"][0]["primitives"][0]["attributes"]
    P = np.array(g.acc(j, b, at["POSITION"]), float); J = np.array(g.acc(j, b, at["JOINTS_0"]), int); W = np.array(g.acc(j, b, at["WEIGHTS_0"]), float)
    F = np.array(g.acc(j, b, j["meshes"][0]["primitives"][0]["indices"]), int).reshape(-1, 3)
    nm = np.array([j["nodes"][i].get("name", "") for i in j["skins"][0]["joints"]])
    share = lambda test: (W * np.array([test(n) for n in nm])[J]).sum(1) / np.maximum(W.sum(1), 1e-9)
    # the cape: the pieces whose vertices ride the cape chains, whole (its top edge rides the spine)
    _, wid = np.unique(np.round(P, 5), axis=0, return_inverse=True); wid = wid.ravel(); par = np.arange(wid.max() + 1)
    def find(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for t in wid[F]:
        r = find(t[0]); par[find(t[1])] = r; par[find(t[2])] = r
    isl = np.array([find(x) for x in wid]); cape = np.isin(isl, np.unique(isl[share(lambda n: n.startswith("sb_2")) > 0.5]))
    trunk = share(lambda n: n.startswith(("spine", "clavicle"))) > 0.9
    w = smooth(lo - 0.03, lo, P[:, 1]) * (1 - smooth(hi, hi + 0.03, P[:, 1])) * smooth(-z0, -z1, -P[:, 2]) * (1 - smooth(x0, x1, np.abs(P[:, 0]))) * (trunk & ~cape)
    P[:, 2] += push * w
    if "--clear" in a: P += clear(j, b, num("--clear", 2, None), J, W)
    g.write_acc(b, j, at["POSITION"], P.astype(np.float32)); g.save(a[1], j, b)
    print(f"{os.path.basename(a[0])}: cape {cape.sum()} vertices left alone, {(w > 0.01).sum()} trunk vertices pressed in, most {100 * push * w.max():.1f} cm")

    if "--paint" in a: paint(a[a.index("--paint") + 1], a[a.index("--paint") + 2], num("--below", 1, [195])[0], np.array(g.acc(j, b, at["TEXCOORD_0"]), float), F, cape)


def clear(j, b, radii, J, W, jr=0.025, gap=0.003):
    nodes = j["nodes"]; sk = j["skins"][0]; parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    idx = {n.get("name"): i for i, n in enumerate(nodes)}
    def world(i): return (world(parent[i]) if i in parent else np.eye(4)) @ g.trs(*g.node_trs(nodes[i]))
    at = {i: world(i) for i in range(len(nodes))}; pos = lambda n: at[idx[n]][:3, 3]
    caps = [(pos(p + s), pos(q + s), r + jr + gap) for p, q, r in (("thigh_", "calf_", radii[0]), ("calf_", "foot_", radii[1])) for s in "lr"]
    chain = sorted((i for n, i in idx.items() if n and n.startswith("sb_2")), key=lambda i: nodes[i]["name"])
    ibm = np.array(g.acc(j, b, sk["inverseBindMatrices"]), float).reshape(-1, 4, 4).transpose(0, 2, 1); new = {}; moved = []; shift = np.zeros((len(sk["joints"]), 3))
    for i in chain:
        M = at[i].copy(); p = M[:3, 3].copy(); p0 = p.copy()
        if not nodes[i]["name"].endswith("_0"):
            for _ in range(20):
                for A, B, r in caps:
                    t = np.clip(np.dot(p - A, B - A) / np.dot(B - A, B - A), 0, 1); d = p - (A + t * (B - A)); l = np.linalg.norm(d)
                    if l < r: p = p + d / l * (r - l)
        M[:3, 3] = p; new[i] = M; m = np.linalg.norm(p - p0)
        if m > 1e-6: moved.append(f"{nodes[i]['name']} {100 * m:.1f}")
        Mp = new.get(parent[i], at[parent[i]]); nodes[i]["translation"] = [float(x) for x in (np.linalg.inv(Mp) @ np.append(p, 1))[:3]]
        if i in sk["joints"]: k = sk["joints"].index(i); shift[k] = p - p0; ibm[k] = np.linalg.inv(M) @ at[i] @ ibm[k]
    g.write_acc(b, j, sk["inverseBindMatrices"], ibm.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32))
    print("pivots and their cloth moved (cm):", ", ".join(moved))
    return (W[..., None] * shift[J]).sum(1)


def paint(src, dst, below, U, F, cape):
    from PIL import Image, ImageDraw, ImageFilter
    im = Image.open(src).convert("RGB"); w, h = im.size
    def mask(T):
        m = Image.new("L", (w, h)); d = ImageDraw.Draw(m)
        for t in T: d.polygon([(U[v][0] % 1 * w, U[v][1] % 1 * h) for v in t], fill=255, outline=255)
        return m
    on = cape[F].all(1); mine = np.asarray(mask(F[on]).filter(ImageFilter.MaxFilter(7))) > 0; other = np.asarray(mask(F[~on])) > 0
    A = np.asarray(im).astype(float); lum = A.mean(2); mine &= ~other; bad = mine & (lum < below)
    bad = mine & (np.asarray(Image.fromarray((bad * 255).astype("u1")).filter(ImageFilter.MaxFilter(5))) > 0); good = mine & ~bad
    def box(x, r):
        for ax in (0, 1):
            for _ in range(3):
                c = np.cumsum(np.pad(x, [(r + 1, r) if k == ax else (0, 0) for k in (0, 1)]), axis=ax)
                x = (np.take(c, range(2 * r + 1, c.shape[ax]), ax) - np.take(c, range(0, c.shape[ax] - 2 * r - 1), ax)) / (2 * r + 1)
        return x
    k = box(good.astype(float), 20); mean = A[good].mean(0)
    for c in range(3):
        f = np.where(k > 0.02, box(A[..., c] * good, 20) / np.maximum(k, 1e-9), mean[c]); A[..., c] = np.where(bad, f, A[..., c])
    Image.fromarray(A.round().clip(0, 255).astype("u1")).save(dst, quality=95)
    print(f"{os.path.basename(src)}: {bad.sum()} of {mine.sum()} cape pixels cleaned")


main()
