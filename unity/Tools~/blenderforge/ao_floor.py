"""Lifts the darkest texels of a hero's baked AO map to a floor.
bake-maps.mjs bakes AO in the bind pose. A hero built from solid pieces (Obrecht's stones: stone_joints.py) has each limb
stone's cupped end and the top of each shoulder stone sunk inside its neighbour there, so those texels bake near black.
Once he moves, those surfaces show, and in the real build (48857772484) they read as black slabs on his shoulders, open
rings round his shins and open cuffs at his joints. Above the floor the bake is kept as it is.
    python ao_floor.py SB_Hero_<id>_HD_ao.jpg FLOOR      (FLOOR 0-255; Obrecht 150)
Writes the JPEG in place with the "sb-tex-v1" comment that compress-textures.py and ApkSizeTests expect.
"""
import sys, numpy as np
from PIL import Image
p, floor = sys.argv[1], int(sys.argv[2])
a = np.asarray(Image.open(p).convert("L")).astype(np.int32)
low = (a < floor).mean()
Image.fromarray(np.maximum(a, floor).astype(np.uint8)).save(p, quality=90, comment=b"sb-tex-v1")
print(f"[ao_floor] {p}: {low * 100:.1f}% of texels lifted to {floor}")
