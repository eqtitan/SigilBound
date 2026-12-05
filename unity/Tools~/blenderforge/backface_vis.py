"""Which triangles of a hero leave a SEE-THROUGH hole in the game (owner 2026-12-05, Odo: "back not being closed up ...
create solid models"). The game culls back faces, so a single-sided sheet (an image-to-3D cape, hood or hem) or a patch
wound inside out, seen from behind, draws nothing and the background shows through.

Every triangle gets its own flat colour (an id); each view is rendered twice with Blender's workbench, back faces drawn
and back faces culled. A pixel that shows triangle t when back faces are drawn, where t faces away from the camera, and
shows the BACKGROUND when they are culled, is a see-through pixel: t gets a reversed copy (models/backfill.mjs - same UVs,
so its backside is painted like its front). Views: the hero page spin (every 15 degrees: level, slightly and well above)
and the battle camera (33 degrees up, +-55 and +-70); never from below.

    python backface_vis.py HERO.glb OUT.json [--res PX] [--min PIXELS] [--grow N]
      --res   render height in pixels for the whole hero (default 720)
      --min   see-through pixels a triangle needs over all views (default 2)
      --grow  also copy N rings of welded neighbours (default 1: hole edges fall between pixels)
Prints the see-through pixel count per view before (and models/backfill.mjs's copies close them: re-run on its output).
Needs the bpyenv python."""
import sys, os, json, argparse, math
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
import bpy
from mathutils import Vector
from PIL import Image

VIEWS = [(a, e) for e in (0, 10, 30) for a in range(0, 360, 15)] + [(a, 33) for a in (55, -55, 70, -70)]
LV = np.arange(32) * 8 + 4   # 5 bits a channel, sampled mid-step: robust to +-3 of colour rounding


def s2l(c):
    c = c / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def setup(h):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    V = h.V.astype(float); F = h.F
    m = bpy.data.meshes.new("m")
    m.from_pydata([(v[0], -v[2], v[1]) for v in V.tolist()], [], [tuple(f) for f in F.tolist()])   # glTF y-up -> Blender z-up
    ids = np.arange(len(F)) + 1
    rgb = np.stack([LV[(ids >> 10) & 31], LV[(ids >> 5) & 31], LV[ids & 31]], 1).astype(float)
    col = m.color_attributes.new("id", "FLOAT_COLOR", "CORNER")   # workbench draws point/corner colours, not face ones
    lin = np.concatenate([s2l(rgb), np.ones((len(F), 1))], 1)
    col.data.foreach_set("color", np.repeat(lin, 3, 0).ravel().astype(np.float32))   # from_pydata keeps triangle order
    m.color_attributes.active_color = col; m.color_attributes.render_color_index = m.color_attributes.active_color_index
    o = bpy.data.objects.new("m", m); sc = bpy.context.scene; sc.collection.objects.link(o)
    sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
    sh.light = "FLAT"; sh.color_type = "VERTEX"; sh.show_specular_highlight = False; sh.show_object_outline = False
    sh.show_cavity = False; sh.show_shadows = False; sh.show_xray = False
    sh.background_type = "VIEWPORT"; sh.background_color = (0, 0, 0)
    sc.display.render_aa = "OFF"; sc.render.dither_intensity = 0; sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.color_mode = "RGB"; sc.render.film_transparent = False
    return sc, o


def decode(img):
    a = np.asarray(img).astype(int)
    q = np.clip((a - 4 + 4) // 8, 0, 31)   # nearest level
    return (q[..., 0] << 10) | (q[..., 1] << 5) | q[..., 2]   # 0 = background


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb"); ap.add_argument("out")
    ap.add_argument("--res", type=int, default=720); ap.add_argument("--min", type=int, default=2); ap.add_argument("--grow", type=int, default=1)
    a = ap.parse_args()
    h = G.Hero(a.glb); V = h.V.astype(float); F = h.F
    if len(F) >= 32767: sys.exit("more than 32766 triangles: widen the id code")
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    sc, o = setup(h)
    lo, hi = V.min(0), V.max(0); ctr = (lo + hi) / 2; R = np.linalg.norm(hi - lo) / 2 + 0.05
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = 2 * R
    co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    sc.render.resolution_x = sc.render.resolution_y = a.res; sc.render.resolution_percentage = 100
    tmp = os.path.join(os.path.dirname(os.path.abspath(a.out)), "_bfv.png")
    hole = np.zeros(len(F), int); report = []
    cb = Vector((ctr[0], -ctr[2], ctr[1]))
    for az, el in VIEWS:
        ra, re_ = math.radians(az), math.radians(el)
        c = np.array([math.sin(ra) * math.cos(re_), math.sin(re_), math.cos(ra) * math.cos(re_)])   # camera side, glTF (front = +z)
        cbv = Vector((c[0], -c[2], c[1]))
        co.location = cb + cbv * (R + 2); co.rotation_euler = (-cbv).to_track_quat("-Z", "Y").to_euler()
        ids = []
        for cull in (False, True):
            sc.display.shading.show_backface_culling = cull
            sc.render.filepath = tmp; bpy.ops.render.render(write_still=True)
            ids.append(decode(Image.open(tmp).convert("RGB")))
        open_, closed = ids
        m = (open_ > 0) & (closed == 0)
        t = open_[m] - 1; t = t[(t >= 0) & (t < len(F))]
        t = t[fn[t] @ (-c) > 0]   # the triangle faces away from the camera (d = -c)
        np.add.at(hole, t, 1); report.append((az, el, int(len(t)), int((open_ > 0).sum())))
    os.remove(tmp)
    flag = hole >= a.min
    wid = G.weld(h.V)
    for _ in range(a.grow):
        wv = np.zeros(wid.max() + 1, bool); wv[wid[F[flag]].ravel()] = True
        flag |= wv[wid[F]].any(1)
    tot = sum(r[2] for r in report); share = tot / max(sum(r[3] for r in report), 1)
    worst = sorted(report, key=lambda r: -r[2] / max(r[3], 1))[:3]
    page = max(r[2] / max(r[3], 1) for r in report if r[1] in (0, 10))
    json.dump({"glb": os.path.basename(a.glb), "share": share, "pageWorst": page, "triangles": np.nonzero(flag)[0].tolist(), "views": report}, open(a.out, "w"))
    print(f"SEETHRU {os.path.basename(a.glb)} share={share * 100:.2f}% pageWorst={page * 100:.1f}% tris={len(F)}")
    print(f"{os.path.basename(a.glb)}: {tot} see-through pixels over {len(VIEWS)} views ({a.res} px); "
          f"{int((hole >= a.min).sum())} triangles leave holes, {int(flag.sum())} with neighbours get a backside copy "
          f"({flag.mean() * 100:.1f}% of {len(F)}); worst views (az, el, see-through px, hero px): {worst}")


if __name__ == "__main__":
    main()
