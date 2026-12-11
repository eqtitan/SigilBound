"""paint_map.py : where on the body each texel of a hero's texture lies (shared by the card_finish scripts).
texel_map(obj, Q) -> image, pixels (H, W, 4), position per texel (H, W, 3; nan where the texture is unused). Q = vertex positions in metres."""
import bpy, numpy as np
def texel_map(o, Q):
    me = o.data; me.calc_loop_triangles(); uv = np.array([l.uv[:] for l in me.uv_layers.active.data]); im = max(bpy.data.images, key=lambda i: i.size[0] * i.size[1]); W, H = im.size
    px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); pos = np.full((H, W, 3), np.nan, np.float32)
    for pad in (3, 0):
        for t in me.loop_triangles:
            u = uv[list(t.loops)] * [W, H]; d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
            if abs(d) < 1e-9: continue
            x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - pad, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 1 + pad, [W, H]); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = pad / np.sqrt(abs(d)) + .01
            m = (b > -e) & (c > -e) & (b + c < 1 + e); T = Q[list(t.vertices)]; pos[y0:y1, x0:x1][m] = T[0] + b[m][:, None] * (T[1] - T[0]) + c[m][:, None] * (T[2] - T[0])
    return im, px, pos
