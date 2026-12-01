"""Aveline remodel (2026-11-30): fix the TRELLIS mesh of concept D before rigging.

    bpyenv/bin/python i3d_aveline_fix.py -- CLEAN.blend CONCEPT.png CUTOUT.png OUT.blend BRAID.npy

The concept (unity/Tools~/artgen/sources/aveline/) shows translucent wings, an open hoop with threads and a braid
down her back. TRELLIS (sources/aveline/aveline_raw.glb, cleaned by i3d_prep.py) made:
1. the hoop a solid disc -> faces inside the rim are deleted (plane fitted to the disc's pale faces, cut per angle
   to the inner edge of the brown rim) and pale slivers left on the rim are painted from the hoop's wood pixels;
2. the wings pale on the front and dark grey on the back -> every wing texel (both sides) is painted from the
   concept, projected from the front (cut-out alpha bbox registered to the mesh bbox), nearest wing pixel;
3. the braid's end a flared fin, and the gown's back seam and braid tip unpainted -> the flare is deleted, the
   rest painted from the nearest gold / gown-green pixel of the concept.
Then the mesh moves 0.12 m back (Blender +y) so the body, not the box with the wings, is centred on the origin.
Writes OUT.blend (texture packed) and BRAID.npy: the braid's vertex positions (gold texels behind her), which
i3d_landmarks_portrait.py binds rigid to spine_03 (a box test also took the gown's train).
"""
import sys, bpy, bmesh, numpy as np
from PIL import Image
from scipy import ndimage

src, concept, cutout, out, braid_out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=src)
o = bpy.data.objects["Body"]; me = o.data; me.calc_loop_triangles()
V = np.array([v.co[:] for v in me.vertices]); T = np.array([t.vertices[:] for t in me.loop_triangles])
L = np.array([t.loops[:] for t in me.loop_triangles]); PI = np.array([t.polygon_index for t in me.loop_triangles])
UVl = np.array([d.uv[:] for d in me.uv_layers.active.data]); UV = UVl[L].copy(); UV[..., 1] = 1 - UV[..., 1]
img = next(n.image for m in me.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
TW, TH = img.size
tex0 = (np.array(img.pixels[:]).reshape(TH, TW, 4)[::-1, :, :3] * 255).clip(0, 255).astype(np.uint8); tex = tex0.copy()
C = V[T].mean(1); u = UV.mean(1)
col = tex0[(u[:, 1] * TH).astype(int).clip(0, TH - 1), (u[:, 0] * TW).astype(int).clip(0, TW - 1)].astype(float)
mx = col.max(1); sat = (mx - col.min(1)) / np.maximum(mx, 1)

# --- 1. hoop disc
box = (C[:, 0] > 0.15) & (C[:, 2] > 0.38) & (C[:, 2] < 0.97)
seed = box & (mx > 150) & (sat < 0.25) & (C[:, 2] < 0.9)
c0 = C[seed].mean(0); n = np.linalg.svd(C[seed] - c0)[2][2]
dist = (C - c0) @ n; rad = np.linalg.norm((C - c0) - np.outer(dist, n), axis=1)
e1 = np.cross(n, [0, 0, 1]); e1 /= np.linalg.norm(e1); e2 = np.cross(n, e1)
ang = np.arctan2((C - c0) @ e2, (C - c0) @ e1); near = (np.abs(dist) < 0.05) & box
brown = near & (sat > 0.22) & (mx < 190) & (rad > 0.12)
bi = (np.digitize(ang, np.linspace(-np.pi, np.pi, 37)) - 1).clip(0, 35)
inner = np.array([np.percentile(rad[brown & (bi == k)], 3) if (brown & (bi == k)).any() else 0.3 for k in range(36)])
inner = np.minimum(inner, np.roll(inner, 1) * 1.15)
kill = (near & (rad < inner[bi] - 0.004) & ~((mx < 170) & (sat > 0.3))) | seed
kill |= box & (np.abs(dist) < 0.05) & (rad < 0.2) & (sat < 0.2) & (mx > 110)
rimfix = box & ~kill & (np.abs(dist) < 0.12) & (sat < 0.25) & (mx > 95) & (rad > 0.12)
print(f"[fix] hoop plane centre {c0.round(3)} normal {n.round(3)}")

# --- 2./3. wings, braid flare, braid tip, gown back
wing = (C[:, 1] > 0.02) & (C[:, 2] > 1.0) & (np.abs(C[:, 0]) > 0.05) & ((sat < 0.3) | (mx < 90))
wing &= ~((np.abs(C[:, 0]) < 0.14) & (C[:, 2] > 1.3)) & ~((C[:, 2] < 1.25) & (np.abs(C[:, 0]) < 0.17))
backlow = (C[:, 1] > 0.08) & (C[:, 2] < 0.8) & (np.abs(C[:, 0]) < 0.2) & ((sat < 0.22) | (mx < 70))
flare = backlow & (C[:, 2] > 0.45) & (C[:, 1] > 0.28); kill |= flare
hairfix = backlow & ~flare & (C[:, 2] >= 0.5); gownfix = backlow & (C[:, 2] < 0.5)

im = np.asarray(Image.open(concept).convert("RGB")).astype(float)
al = np.asarray(Image.open(cutout))[..., 3] > 128
ys, xs = np.nonzero(al)
sx = (xs.max() - xs.min()) / (V[:, 0].max() - V[:, 0].min()); sz = (ys.max() - ys.min()) / (V[:, 2].max() - V[:, 2].min())
cx = (xs.max() + xs.min()) / 2; y0 = ys.max()
R, G, B = im[..., 0], im[..., 1], im[..., 2]; imx = im.max(-1); isat = (imx - im.min(-1)) / np.maximum(imx, 1)
wpix = al & (isat < 0.2) & (imx > 150); wpix &= ~ndimage.binary_dilation(al & ~wpix, iterations=2)
gpix = ndimage.binary_erosion(al & (G > R + 20) & (G > B + 5) & (isat > 0.3) & (imx > 35) & (imx < 200), iterations=2)
hpix = ndimage.binary_erosion(al & (R > 110) & (G - B > 50) & (R >= G) & (R - G < 70) & (isat > 0.35), iterations=1)
opix = al & (R > G) & (G > B) & (isat > 0.25) & (imx < 170) & (np.arange(im.shape[1])[None, :] > cx + 0.17 * sx)
NN = {k: ndimage.distance_transform_edt(~m, return_indices=True)[1] for k, m in
      (("wing", wpix), ("gown", gpix), ("hair", hpix), ("wood", opix))}


def paint(mask, cls):
    iy, ix = NN[cls]; k = 0
    for t in np.nonzero(mask)[0]:
        uv = UV[t] * [TW, TH]; P = V[T[t]]
        x0, x1 = int(np.floor(uv[:, 0].min())) - 2, int(np.ceil(uv[:, 0].max())) + 2
        ya, yb = int(np.floor(uv[:, 1].min())) - 2, int(np.ceil(uv[:, 1].max())) + 2
        gx, gy = np.meshgrid(np.arange(max(x0, 0), min(x1, TW)), np.arange(max(ya, 0), min(yb, TH)))
        q = np.c_[gx.ravel() + 0.5, gy.ravel() + 0.5]; a, b, c = uv; M = np.array([b - a, c - a]).T
        if abs(np.linalg.det(M)) < 1e-9: continue
        w = np.linalg.solve(M, (q - a).T).T; w = np.c_[1 - w.sum(1), w]; ins = (w > -0.15).all(1)   # margin over UV seams
        if not ins.any(): continue
        wc = w[ins].clip(0, 1); wc /= wc.sum(1, keepdims=True); p = wc @ P
        px = (cx + p[:, 0] * sx).round().astype(int).clip(0, im.shape[1] - 1); py = (y0 - p[:, 2] * sz).round().astype(int).clip(0, im.shape[0] - 1)
        tex[gy.ravel()[ins], gx.ravel()[ins]] = im[iy[py, px], ix[py, px]].clip(0, 255).astype(np.uint8); k += ins.sum()
    return k


for m, cls in ((wing, "wing"), (gownfix, "gown"), (hairfix, "hair"), (rimfix, "wood")):
    print(f"[fix] {cls}: {m.sum()} faces, {paint(m, cls)} texels")

# braid vertices: gold texels behind her (after the repaint), above the hem
col2 = tex[(u[:, 1] * TH).astype(int).clip(0, TH - 1), (u[:, 0] * TW).astype(int).clip(0, TW - 1)].astype(int)
gold = (col2[:, 0] >= col2[:, 1]) & (col2[:, 1] - col2[:, 2] > 35) & (col2[:, 0] > 90)
braid = gold & ~kill & (C[:, 1] > 0.0) & (np.abs(C[:, 0]) < 0.18) & (C[:, 2] > 0.45) & (C[:, 2] < 1.3)
bv = np.unique(T[braid].ravel()); np.save(braid_out, V[bv].astype(np.float32))
print(f"[fix] braid: {braid.sum()} faces, {len(bv)} vertices -> {braid_out}")

# recentre: i3d_prep centred the depth on the box, which includes the wings behind her, so her body stood 12 cm in
# front of the origin (the hero turns about it); the landmarks in i3d_landmarks_portrait.py are on the shifted mesh
DY = 0.12
np.save(braid_out, (V[bv] + [0, DY, 0]).astype(np.float32))
for v in me.vertices: v.co.y += DY

# apply: delete faces, write the texture back
polys = sorted(set(PI[kill]))
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[bm.faces[i] for i in polys], context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.to_mesh(me); bm.free()
t = tex.astype(np.float32) / 255
img.pixels.foreach_set(np.dstack([t[::-1], np.ones((TH, TW), np.float32)]).ravel()); img.pack()
bpy.ops.wm.save_as_mainfile(filepath=out)
print(f"[fix] deleted {len(polys)} faces (hoop disc + braid flare), saved {out}")
