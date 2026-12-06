"""Drop hole caps that bridge two moving parts on a shipped i3d hero (Brega follow-up, 2026-12-05).
i3d_rig.py closes the holes its tear step opens with flat caps that share ONE texel. A cap whose corners are led by
different bones (a thigh and the pelvis, both thighs) stretches into a flat, evenly lit blade when the legs lunge: in the game's
rim light it stood out past Brega's hip as a pale sliver (Sword_Attack 1-2, builds 47492662575 and 47503583797).
Caps = triangles whose three UVs are the same point. Those between Y0 and Y1 (glTF metres) with corners on more than one
leading bone become degenerate (the buffers keep their layout). In place, nothing else changes.
    python cap_trim.py SRC DST [Y0 Y1]
NOT applied to Brega's shipped model: trimming 73 of his 263 caps opened 560 cm of holes and left most caps in place. His
caps are all over the body (hips, armpits, neck); the real fix is a closed body from the P0 solidify step, which has no caps.
Kept as a diagnostic: paint the caps' texels a loud colour and render (see lesson L235 on aaa/brega-specks)."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc, save

def fix(src, dst, y0=0.55, y1=1.10):
    h = glbio.Hero(src); j, b = glbio.load(src); binb = bytearray(b)
    prim = j["meshes"][0]["primitives"][0]; UV = np.asarray(glbio.acc(j, b, prim["attributes"]["TEXCOORD_0"]), float)
    F = h.F.copy(); V = h.V; live = F[:, 0] != F[:, 1]
    u = UV[F]; flat = (np.abs(u[:, 0] - u[:, 1]).max(1) < 1e-4) & (np.abs(u[:, 0] - u[:, 2]).max(1) < 1e-4) & live
    lead = h.J[np.arange(len(V)), h.W.argmax(1)]
    c = V[F].mean(1); mixed = (lead[F[:, 0]] != lead[F[:, 1]]) | (lead[F[:, 0]] != lead[F[:, 2]])
    drop = flat & mixed & (c[:, 1] > y0) & (c[:, 1] < y1)
    F[drop] = F[drop][:, [0, 0, 0]]
    write_acc(binb, j, prim["indices"], F.reshape(-1, 1)); save(dst, j, binb)
    return int(flat.sum()), int(drop.sum())

if __name__ == "__main__":
    a = sys.argv; print(fix(a[1], a[2], *[float(x) for x in a[3:5]]))
