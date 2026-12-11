"""Turn a long prop in its hand (in-house report build 190: Obrecht's 1.7 m pick, held at the middle of its haft and
pointing forward, lay on the ground in front of the next hero in the gallery). The prop (prop_rigid's piece on the
bone) is rotated about the hand joint so its haft runs along the forearm toward the elbow (upright when the arm
hangs), and slid so the hand holds it SHIFT of its length from the butt. Positions and normals rewritten in place.
    python prop_turn.py SRC.glb DST.glb BONE [GRIP=0.3] [--all] [--tilt FWD,OUT] [--dir X,Y,Z] [--out M]   (--all: every piece rigid on BONE, not only the largest)"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc, save
from prop_rigid import props

def rot_to(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = a @ b
    if np.linalg.norm(v) < 1e-8: return np.eye(3) if c > 0 else -np.eye(3)
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + vx + vx @ vx * (1 / (1 + c))

def fix(src, dst, bone, grip=0.3, every=False, tilt=(0.0, 0.0), direction=None, out=0.0):
    h = glbio.Hero(src); j, b = glbio.load(src); binb = bytearray(b)
    P0, G = h.skin(); pos = lambda n: G[h.names.index(n)][:3, 3]
    pieces = [s for bn, s in props(h, P0, h.F) if bn == bone]
    if every:   # a modelled hand is one piece too: what never leaves the hand (12 cm round the joint) is not the prop
        pieces = [s for s in pieces if np.linalg.norm(P0[s] - pos(bone), axis=1).max() > 0.12]
    # --all: every piece rigid on the bone turns together (Kaelith's modelled staff: shaft, bands and crescent are
    # separate pieces; turning only the largest left the rest floating in the air)
    sel = np.any(pieces, axis=0) if every else max(pieces, key=lambda s: s.sum())
    if every:
        # props() skips pieces under 15 cm (her orb): add every vertex rigid on the bone beyond the palm (> 12 cm out)
        wb = (h.W * (h.J == h.jnames.index(bone))).sum(1)
        sel = sel | ((wb > 0.9) & (np.linalg.norm(P0 - pos(bone), axis=1) > 0.12))
    hand = pos(bone); elbow = pos("lowerarm_" + bone[-1])
    Q = h.V[sel]; c = Q.mean(0); _, _, vt = np.linalg.svd(Q - c); ax = vt[0]
    t = (Q - c) @ ax; head_end = np.sign(np.abs(t.max()) - np.abs(t.min())) or 1.0
    # the heavier (wider) end is the head: compare spread at both ends
    w_hi = np.linalg.norm((Q - c)[t > t.max() * 0.7] - np.outer(t[t > t.max() * 0.7], ax), axis=1).mean()
    w_lo = np.linalg.norm((Q - c)[t < t.min() * 0.7] - np.outer(t[t < t.min() * 0.7], ax), axis=1).mean()
    if w_lo > w_hi: ax = -ax; t = -t
    toward = (elbow - hand) / np.linalg.norm(elbow - hand)
    if any(tilt):
        # --tilt FWD,OUT degrees: lean the head forward (+Z in the bind) and outward (bind up: with the arm hanging it
        # points away from the body), so a long staff clears wings or a cape behind the arm (Kaelith r2)
        fwd, up = np.array([0.0, 0.0, 1.0]), np.array([0.0, 1.0, 0.0])
        toward = toward + fwd * np.tan(np.radians(tilt[0])) + up * np.tan(np.radians(tilt[1])); toward /= np.linalg.norm(toward)
    if direction is not None:
        # --dir X,Y,Z: the head's bind-world direction, picked by measurement over every clip (models/grip_sweep.mjs;
        # Kaelith r3: neither the fist axis nor the forearm axis suits both hanging and forward forearms)
        toward = np.asarray(direction, float) / np.linalg.norm(direction)
    R = rot_to(ax, toward)
    L = t.max() - t.min(); g = c + ax * (t.min() + grip * L)   # grip point on the haft before turning
    # --out M: the grip sits M past the hand joint along the hand (into a modelled fist: Kaelith's closed hand)
    gp = hand + out * (hand - elbow) / np.linalg.norm(hand - elbow)
    V = h.V.copy(); V[sel] = (V[sel] - g) @ R.T + gp
    N = h.N.copy(); N[sel] = N[sel] @ R.T
    at = j["meshes"][0]["primitives"][0]["attributes"]
    write_acc(binb, j, at["POSITION"], V); write_acc(binb, j, at["NORMAL"], N); save(dst, j, binb)
    return int(sel.sum()), round(float(L), 2)

if __name__ == "__main__":
    argv = sys.argv[1:]; tl = (0.0, 0.0)
    if "--tilt" in argv: i = argv.index("--tilt"); tl = tuple(float(v) for v in argv[i + 1].split(",")); del argv[i:i + 2]
    dr = None; ot = 0.0
    if "--out" in argv: i = argv.index("--out"); ot = float(argv[i + 1]); del argv[i:i + 2]
    if "--dir" in argv: i = argv.index("--dir"); dr = [float(v) for v in argv[i + 1].split(",")]; del argv[i:i + 2]
    al = "--all" in argv; a = [x for x in argv if x != "--all"]; print(fix(a[0], a[1], a[2], *(float(x) for x in a[3:4]), every=al, tilt=tl, direction=dr, out=ot))
