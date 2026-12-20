"""Turns single-sided sheet pieces of a shipped HD hero into solid plates, in place (technical artist, 2026-12-13, L326).

Why: Aurelia's kit pauldrons are three nested one-sided plates (lames) a side, built inside-out (about 80% of their faces
point at the arm). The shader culls back faces (L035), so from outside the player looked through each plate at the far
insides and at its bare rim; a rim has no thickness, so at the tour and battle cameras it is a sliver under a pixel wide
and the edge light breaks it into white dashes that twinkle in motion (L325: no per-pixel shader fade can cure that).
A plate with its face turned outward and a real rolled edge reads as a solid plate with a solid line round it.

Per selected piece (a position-welded island of at least MIN_FACES triangles whose dominant bone matches BONES and that
has open edges):
  --flip   turn the piece's triangles and normals round first (for inside-out sheets);
  THICK    then add an inner copy of every vertex THICK metres behind the face (against the welded, seam-free normal),
           wound the other way (the plate's underside), and a wall of two triangles on every open edge joining the two
           rims, shaded like a rounded bead (normals turn from the face across the edge to the underside). THICK 0 = flip only.
New vertices copy the source vertex's whole record (joints, weights, UV), then get a new position and normal, so
skinning and texturing follow the plate exactly. Nothing else in the file changes.

  py sheet_solidify.py SRC.glb DST.glb BONES_REGEX THICK [MIN_FACES] [--flip]
  e.g. py sheet_solidify.py SB_Hero_aurelia_HD.glb out.glb "^upperarm_" 0.007 100 --flip

Works on the interleaved, quantized HD layout (one primitive; one vertex buffer view with byteStride; uint16/uint32
indices; int16-normalized normals). Afterwards: re-bake the AO (bake-maps.mjs, the AO belongs to the mesh), then run
tear_check.mjs and solid_check.mjs on the hero.
"""
import re, sys
from collections import defaultdict
import numpy as np
import glb_io as g


def open_edges(Fw):
    cnt = defaultdict(int)
    for f in Fw:
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            cnt[(min(a, b), max(a, b))] += 1
    return {e for e, c in cnt.items() if c == 1}


def unit(x):
    return x / max(np.linalg.norm(x), 1e-12)


def main(src, dst, bones, thick, min_faces=100, flip=False):
    h = g.Hero(src)
    j, binb = g.load(src)
    binb = bytearray(binb)
    prim = j["meshes"][0]["primitives"][0]
    at = prim["attributes"]
    pa = j["accessors"][at["POSITION"]]; na = j["accessors"][at["NORMAL"]]; ia = j["accessors"][prim["indices"]]
    vbv = j["bufferViews"][pa["bufferView"]]
    assert all(j["accessors"][a]["bufferView"] == pa["bufferView"] for a in at.values()), "vertex attributes must share one view"
    assert na["componentType"] == 5122 and na.get("normalized"), "expects int16-normalized normals"
    stride = vbv["byteStride"]; voff = vbv.get("byteOffset", 0)
    V = h.V; F = h.F.copy(); N = h.N.copy()
    nv0 = len(V)
    wid = g.weld(V); lab = g.components(F, wid)
    dom = h.J[np.arange(nv0), h.W.argmax(1)]
    rx = re.compile(bones)

    recs = []          # new vertices: (source vertex, position, normal)
    newF = []
    flipped = set()
    done = []
    for c in np.unique(lab):
        sel = np.where(lab == c)[0]
        if len(sel) < min_faces: continue
        vs = np.unique(F[sel])
        jn = h.jnames[np.bincount(dom[vs]).argmax()]
        if not rx.search(jn): continue
        if not open_edges(wid[F[sel]]): continue
        if flip:
            F[sel] = F[sel][:, [0, 2, 1]]; N[vs] = -N[vs]; flipped.update(vs.tolist())
        fs = F[sel]; fw = wid[fs]
        oe = open_edges(fw)
        done.append((jn, len(fs), len(oe)))
        if thick <= 0: continue
        # seam-free normals: area-weighted face normals summed per welded position
        fn = np.cross(V[fs[:, 1]] - V[fs[:, 0]], V[fs[:, 2]] - V[fs[:, 0]])
        acc = defaultdict(lambda: np.zeros(3))
        for k in range(3):
            for w_, n_ in zip(fw[:, k], fn): acc[w_] += n_
        wn = {w_: unit(n_) for w_, n_ in acc.items()}
        inner = {}
        for v in vs:
            inner[v] = nv0 + len(recs); recs.append((v, V[v] - thick * wn[wid[v]], -wn[wid[v]]))
        for f in fs: newF.append((inner[f[0]], inner[f[2]], inner[f[1]]))
        cen = V[fs].mean(1)
        wall_dir = defaultdict(lambda: np.zeros(3))
        edges = []
        for fi, f in enumerate(fs):
            for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
                if (min(wid[a], wid[b]), max(wid[a], wid[b])) not in oe: continue
                out = unit(np.cross(V[b] - V[a], wn[wid[a]] + wn[wid[b]]))
                if np.dot(out, (V[a] + V[b]) / 2 - cen[fi]) < 0: out = -out
                wall_dir[wid[a]] += out; wall_dir[wid[b]] += out
                edges.append((a, b, out))
        wv = {}
        def wall_vert(v, outer):
            if (v, outer) not in wv:
                p = V[v] if outer else V[v] - thick * wn[wid[v]]
                # shaded like a rounded bead: the normal turns from the face's across the edge to the underside's,
                # so a wall seen edge-on matches the faces beside it instead of flashing as a lit sliver
                side = wn[wid[v]] if outer else -wn[wid[v]]
                wv[(v, outer)] = nv0 + len(recs); recs.append((v, p, unit(unit(wall_dir[wid[v]]) + side)))
            return wv[(v, outer)]
        for a, b, out in edges:
            A, B, Ai, Bi = wall_vert(a, True), wall_vert(b, True), wall_vert(a, False), wall_vert(b, False)
            gn = np.cross(recs[Ai - nv0][1] - V[a], V[b] - V[a])     # normal of (A, Ai, B)
            newF += [(A, Ai, B), (B, Ai, Bi)] if np.dot(gn, out) > 0 else [(A, B, Ai), (B, Bi, Ai)]

    if not done:
        print("no open sheet pieces matched"); return
    nv1 = nv0 + len(recs)
    big = nv1 > 65535
    po = pa.get("byteOffset", 0); no = na.get("byteOffset", 0)
    def qn(n_): return np.clip(np.round(unit(np.asarray(n_, float)) * 32767), -32767, 32767).astype(np.int16).tobytes()
    oldv = bytes(binb[voff:voff + stride * nv0])
    nvb = bytearray(oldv)
    for v in flipped: nvb[v * stride + no:v * stride + no + 6] = qn(N[v])
    for v, p, n_ in recs:
        r = bytearray(oldv[v * stride:(v + 1) * stride])
        r[po:po + 12] = np.asarray(p, np.float32).tobytes(); r[no:no + 6] = qn(n_)
        nvb += r
    allI = np.concatenate([F.reshape(-1), np.asarray(newF, np.int64).reshape(-1)])
    ib = allI.astype(np.uint32 if big else np.uint16).tobytes()
    # rebuild the buffer: every view in its old order, the vertex and index views replaced, 4-byte aligned
    views = j["bufferViews"]
    chunks = []
    for i, bv in enumerate(views):
        if i == pa["bufferView"]: data = bytes(nvb)
        elif i == ia["bufferView"]: data = ib
        else: data = bytes(binb[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]])
        chunks.append((i, data))
    out = bytearray()
    for i, data in sorted(chunks, key=lambda x: views[x[0]].get("byteOffset", 0)):
        while len(out) % 4: out += b"\0"
        views[i]["byteOffset"] = len(out); views[i]["byteLength"] = len(data); out += data
    j["buffers"][0]["byteLength"] = len(out)
    for a in at.values(): j["accessors"][a]["count"] = nv1
    ia["count"] = len(allI); ia["componentType"] = 5125 if big else 5123
    if recs:
        P = np.array([r[1] for r in recs])
        pa["min"] = [float(x) for x in np.minimum(np.array(pa["min"]), P.min(0))]
        pa["max"] = [float(x) for x in np.maximum(np.array(pa["max"]), P.max(0))]
    g.save(dst, j, out)
    for d in done: print(("flipped+" if flip else "") + ("solidified" if thick > 0 else ""), d[0], "faces", d[1], "open edges", d[2])
    print(f"vertices {nv0} -> {nv1}, triangles {len(h.F)} -> {len(allI)//3}, thickness {thick*1000:.1f} mm")


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if x != "--flip"]
    main(a[0], a[1], a[2], float(a[3]), int(a[4]) if len(a) > 4 else 100, "--flip" in sys.argv)
