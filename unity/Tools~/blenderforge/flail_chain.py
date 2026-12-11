"""Turn a flail that is skinned rigidly to the hand (links + ball) into a hanging chain (docs/sigilbound/art/GEAR_PHYSICS.md).

    python flail_chain.py SRC.glb DST.glb [--anchor hand_r] [--bones 6] [--scale 1.2] [--k 64]

Bastian's flail (2026-12-10): every link and the ball hung on hand_r, so the weapon stood out like a pole in every clip, and
each link was modelled with its ring facing along the chain (1.5 cm discs 5 cm apart that never touch). This
  1. finds the links (small separate pieces on the anchor bone, in a line) and the ball (the biggest piece past them),
  2. turns every link so its long side runs along the chain, alternating by a quarter turn, and closes the gaps so they interlock,
  3. moves the ball to the end of the last link,
  4. adds one Chain-kind spring chain sb_<k>_0.. from the grip to the ball's centre; links and ball follow one bone each, rigidly.
Vertex order and count stay as they are. Pure numpy (glb_io), no Blender. Run it last, as physics_rig.py."""
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc
import physics_rig as pr


class Flail(pr.Builder):
    def __init__(self, src, hid):   # as Builder, but a hero that already has other chains (a cape) is welcome
        import physics_classify as pc
        self.hid = hid; self.body = b = pc.Body(src)
        self.j, binb = glbio.load(src); self.bin = bytearray(binb)
        self.h = b.h; self.W = b.h.W.copy(); self.J = b.h.J.copy(); self.P = b.P
        self.sk = self.j["skins"][0]; self.ibm_new = []; self.nodes = self.j["nodes"]; self.report = []


def main():
    a = sys.argv[1:]; opt = lambda k, d: a[a.index(k) + 1] if k in a else d
    src, dst = a[:2]; anchor = opt("--anchor", "hand_r"); bones = int(opt("--bones", 6)); scale = float(opt("--scale", 1.2)); k = int(opt("--k", 64))
    f = Flail(src, "flail"); b = f.body
    if any(n.startswith(f"sb_{k}_") for n in b.names): raise SystemExit(f"chain {k} exists already")
    P = b.P.copy(); at = f.j["meshes"][0]["primitives"][0]["attributes"]
    raw = glbio.acc(f.j, f.bin, at["POSITION"]).astype(float); N = glbio.acc(f.j, f.bin, at["NORMAL"]).astype(float)
    T = glbio.acc(f.j, f.bin, at["TANGENT"]).astype(float) if "TANGENT" in at else None
    if np.abs(raw - P).max() > 1e-3: raise SystemExit("the rest pose is not the bind pose: positions cannot be written back")
    isl = b.isl_v; pieces = []
    for i in np.unique(isl[isl >= 0]):
        m = isl == i
        if (b.dom[m] == anchor).mean() < 0.95: continue
        pieces.append((i, m, (P[m].max(0) + P[m].min(0)) / 2, P[m].max(0) - P[m].min(0)))
    ball = max((p for p in pieces if p[3].min() > 0.1), key=lambda p: p[3].min())
    link = [p for p in pieces if p[0] != ball[0] and p[3].max() < 0.06 and np.sort(p[3])[0] < 0.02]
    link.sort(key=lambda p: -np.linalg.norm(p[2] - ball[2]))
    if len(link) < 4: raise SystemExit(f"only {len(link)} links found")
    d = ball[2] - link[0][2]; d /= np.linalg.norm(d)
    e1 = np.cross(d, [0, 1, 0]); e1 /= np.linalg.norm(e1); e2 = np.cross(d, e1)
    start = link[0][2] - d * np.sort(link[0][3])[0] / 2                  # where the first link meets the grip
    L0 = float(np.median([p[3].max() for p in link])) * scale            # link length along the chain
    wire = float(np.median([np.sort(p[3])[0] for p in link])) * scale    # a ring lying flat: its thickness is the wire
    pitch = L0 - 1.7 * wire                                              # the next ring sits inside this one
    cen = []
    for n, (i, m, c, s) in enumerate(link):
        V = P[m] - c; w, U = np.linalg.eigh(np.cov(V.T)); U = U[:, ::-1]  # long, middle, thin
        nrm = e1 if n % 2 == 0 else e2; R1 = np.stack([d, np.cross(nrm, d), nrm], 1)
        if np.linalg.det(U) < 0: U[:, 1] *= -1
        if np.linalg.det(R1) < 0: R1[:, 1] *= -1
        R = R1 @ U.T; nc = start + d * (pitch * n + L0 / 2 - wire * 0.5); cen.append(nc)
        P[m] = (V @ R.T) * scale + nc; N[m] = N[m] @ R.T
        if T is not None: T[m, :3] = T[m, :3] @ R.T
    r = float(ball[3].max()) / 2; bc = cen[-1] + d * (L0 / 2 + r - wire); P[ball[1]] += bc - ball[2]
    end = cen[-1] + d * (L0 / 2 - wire * 0.5); pts = [start + (end - start) * t for t in np.linspace(0, 1, bones)] + [bc]
    js = f.add_chain(k, anchor, pts); s0 = np.array([(p - start) @ d for p in pts])
    for (i, m, c, s), nc in zip(link + [ball], cen + [bc]):
        q = int(np.clip(np.searchsorted(s0, (nc - start) @ d, side="right") - 1, 0, bones - 1))
        f.J[m] = [js[q], 0, 0, 0]; f.W[m] = [1, 0, 0, 0]
    f.P = P; f.moved = True; write_acc(f.bin, f.j, at["NORMAL"], N)
    if T is not None: write_acc(f.bin, f.j, at["TANGENT"], T)
    pa = f.j["accessors"][at["POSITION"]]; pa["min"] = P.min(0).tolist(); pa["max"] = P.max(0).tolist()
    f.save(dst)
    print(json.dumps(dict(links=len(link), pitch=round(pitch, 4), length=round(float(np.linalg.norm(bc - start)), 3), ball_r=round(r, 3), joints=len(js), chain=f"sb_{k}")))


if __name__ == "__main__":
    main()
