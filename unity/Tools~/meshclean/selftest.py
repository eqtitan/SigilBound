# Self-test for clean_mesh.py: builds deliberately broken meshes, runs the CLI pipeline on them in every input format,
# and checks the promises of the standard (README.md) on the exported files.
#   blender --background --factory-startup --python selftest.py
#   or, with the pip "bpy" module (Python 3.11, bpy==4.2.x):  python selftest.py
# Prints "meshclean selftest: N passed, 0 failed" and exits non-zero on any failure.
import json
import math
import os
import subprocess
import sys
import tempfile

import bpy  # first: the pip bpy module only exposes bmesh after bpy is imported
import bmesh

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import clean_mesh as cm  # noqa: E402

FAILS = []
PASSES = [0]


def check(cond, msg):
    if cond:
        PASSES[0] += 1
        print("  ok  ", msg)
    else:
        FAILS.append(msg)
        print("  FAIL", msg)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def broken_box(name="Crate", textured_dir=None):
    """A box the way AI generators and asset stores ship them: split (unwelded) faces, two faces flipped, one face
    missing (a hole), custom split normals, rotated and scaled object transform under an empty parent."""
    bpy.ops.mesh.primitive_cube_add(size=1.0)
    obj = bpy.context.object
    obj.name = name
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.split_edges(bm, edges=bm.edges[:])       # every face separate: 24 verts instead of 8
    bm.faces.ensure_lookup_table()
    bm.faces[0].normal_flip()
    bm.faces[1].normal_flip()
    bm.faces.ensure_lookup_table()
    bm.faces.remove(bm.faces[5])                        # a hole
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.normals_split_custom_set([(0.0, 0.0, 1.0)] * len(obj.data.loops))
    parent = bpy.data.objects.new(name + "_Root", None)
    bpy.context.collection.objects.link(parent)
    parent.rotation_euler = (math.radians(90), 0, 0)
    obj.parent = parent
    obj.location = (1.0, 2.0, 0.5)
    obj.rotation_euler = (0.3, 0.2, 0.1)
    obj.scale = (2.0, 2.0, 2.0)
    if textured_dir:
        img = bpy.data.images.new(name + "_tex", 64, 64)
        img.generated_type = 'COLOR_GRID'
        path = os.path.join(textured_dir, name + "_tex.png")
        img.filepath_raw = path
        img.file_format = 'PNG'
        img.save()
        mat = bpy.data.materials.new(name + "_Mat")
        mat.use_nodes = True
        tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        tex.image = bpy.data.images.load(path)
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        mat.node_tree.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
        obj.data.materials.append(mat)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project()
        bpy.ops.object.mode_set(mode='OBJECT')
    return obj


def big_open_sheet():
    """An intentionally open grid (36-edge border): larger than --max-hole-sides, so it must be flagged, not filled."""
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=10, y_subdivisions=10, size=1.0, location=(5, 0, 0))
    bpy.context.object.name = "Banner"


def write_inputs(folder):
    reset()
    broken_box(textured_dir=folder)
    paths = {}
    paths["glb"] = os.path.join(folder, "crate.glb")
    bpy.ops.export_scene.gltf(filepath=paths["glb"], export_format='GLB')
    paths["fbx"] = os.path.join(folder, "crate.fbx")
    bpy.ops.export_scene.fbx(filepath=paths["fbx"], path_mode='COPY', embed_textures=True)
    paths["obj"] = os.path.join(folder, "crate.obj")
    bpy.ops.wm.obj_export(filepath=paths["obj"])
    reset()
    broken_box("Crate")
    big_open_sheet()
    paths["sheet"] = os.path.join(folder, "crate_and_banner.glb")
    bpy.ops.export_scene.gltf(filepath=paths["sheet"], export_format='GLB')
    return paths


def run(args):
    """Run the CLI in a fresh Blender state and return its report."""
    reset()
    report_path = args[1] + ".report.json"
    code = cm.main_cli(list(args) + ["--report", report_path])
    with open(report_path, encoding="utf-8") as f:
        return code, json.load(f)


def reimport(path):
    reset()
    if not os.path.exists(path):
        return {}
    cm.import_file(path)
    return {o.name: o for o in bpy.context.scene.objects if o.type == 'MESH'}


def fbx_node_transforms(path):
    """{model name: non-default Lcl transform properties} read from the FBX file itself, the way Unity sees it
    (Blender's own FBX importer would re-apply its axis conversion and show a 90 degree rotation)."""
    from io_scene_fbx import parse_fbx
    root, _ = parse_fbx.parse(path)
    out = {}
    objects = [e for e in root.elems if e.id == b'Objects']
    for m in (objects[0].elems if objects else []):
        if m.id != b'Model':
            continue
        name = m.props[1].split(b'\x00')[0].decode()
        props = {}
        for p70 in (c for c in m.elems if c.id == b'Properties70'):
            for p in p70.elems:
                key = p.props[0].decode()
                val = list(p.props[4:])
                default = [1.0, 1.0, 1.0] if key == "Lcl Scaling" else [0.0, 0.0, 0.0]
                if key.startswith("Lcl ") and any(abs(a - b) > 1e-5 for a, b in zip(val, default)):
                    props[key] = [round(v, 4) for v in val]
        out[name] = props
    return out


def fbx_texture_files(path):
    """RelativeFilename of every Video (embedded image) in the FBX: what Unity names the extracted texture."""
    from io_scene_fbx import parse_fbx
    root, _ = parse_fbx.parse(path)
    objects = [e for e in root.elems if e.id == b'Objects']
    out = []
    for e in (objects[0].elems if objects else []):
        if e.id == b'Video':
            for c in e.elems:
                if c.id == b'RelativeFilename':
                    out.append(c.props[0].decode())
    return out


def cleaned_scene_checks(label):
    """Checks on the scene clean_mesh leaves behind, before any re-import (FBX and glTF importers always write
    custom normals, so 'cleared split normals' can only be checked here)."""
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    check(meshes and not any(o.data.has_custom_normals for o in meshes), "%s: custom split normals cleared" % label)
    crate = bpy.context.scene.objects.get("Crate")
    if crate is not None and label != "remesh":
        attr = crate.data.attributes.get("sharp_edge")
        sharp = sum(1 for v in attr.data if v.value) if attr else 0
        check(sharp == 12, "%s: Smooth by Angle 30 deg kept the 12 box edges hard (got %d)" % (label, sharp))


def addon_checks():
    """The same file as an add-on: register, run the panel's operators, unregister."""
    print("[add-on]")
    reset()
    cm.register()
    try:
        broken_box("Barrel")
        obj = bpy.context.scene.objects["Barrel"]
        cm.only_select(bpy.context, obj)
        bpy.context.scene.umc.generate_lods = True
        r = bpy.ops.umc.clean()
        names = sorted(o.name for o in bpy.context.scene.objects if o.type == 'MESH')
        check(r == {'FINISHED'} and names == ["Barrel_LOD0", "Barrel_LOD1", "Barrel_LOD2"],
              "add-on: umc.clean finished with LODs (got %s %s)" % (r, names))
        bpy.ops.umc.tag_collider()
        check(all(o.get("unity_collider") == 1 for o in bpy.context.selected_objects), "add-on: collider tag set")
        check(hasattr(bpy.types, "UMC_PT_panel"), "add-on: N-panel registered")
    finally:
        cm.unregister()
    check(not hasattr(bpy.types.Scene, "umc"), "add-on: unregisters cleanly")


def mesh_checks(label, obj, expect_closed=True):
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    open_v = len({v.index for e in bm.edges if not e.is_manifold for v in e.verts})
    # outward normals: for a closed mesh the signed volume is positive
    vol = bm.calc_volume(signed=True) if open_v == 0 else 1.0
    bm.free()
    if expect_closed:
        check(open_v == 0, "%s: 0 non-manifold verts (got %d)" % (label, open_v))
        check(vol > 0, "%s: normals face outward (signed volume %.4f > 0)" % (label, vol))
    check(any(p.use_smooth for p in me.polygons), "%s: faces smooth-shaded" % label)


def main():
    work = tempfile.mkdtemp(prefix="meshclean_")
    print("meshclean selftest in", work)
    src = write_inputs(work)

    for kind in ("glb", "fbx", "obj"):
        print("[%s -> fbx]" % kind)
        out = os.path.join(work, "out_%s.fbx" % kind)
        code, rep = run([src[kind], out])
        check(code == 0 and rep["status"] == "clean", "%s: exit 0, status clean (got %s, %s)" % (kind, code, rep["status"]))
        check(os.path.exists(out), "%s: fbx written" % kind)
        cleaned_scene_checks(kind)
        lcl = fbx_node_transforms(out)
        check(lcl and all(not v for v in lcl.values()),
              "%s: FBX model nodes carry no Lcl Rotation/Scaling/Translation, so Unity reads 0 rotation, scale 1 "
              "(got %s)" % (kind, lcl))
        objs = reimport(out)
        crate = objs.get("Crate")
        check(crate is not None, "%s: object name kept (got %s)" % (kind, list(objs)))
        if crate:
            mesh_checks(kind, crate)
            check(len(crate.data.vertices) == 8, "%s: welded to 8 verts (got %d)" % (kind, len(crate.data.vertices)))
            # transforms applied in Blender: FBX re-import with Unity axes lands at identity rotation and unit scale
            check(all(abs(s - 1.0) < 1e-4 for s in crate.scale), "%s: scale 1,1,1 (got %s)" % (kind, tuple(crate.scale)))
            check(crate.parent is None, "%s: no import-root parent left" % kind)

    print("[textures embedded]")
    with open(os.path.join(work, "out_glb.fbx"), "rb") as f:
        data = f.read()
    check(data.count(b"\x89PNG") >= 1, "fbx embeds the PNG texture")
    for kind in ("glb", "fbx", "obj"):
        names = fbx_texture_files(os.path.join(work, "out_%s.fbx" % kind))
        check(names and all(os.path.splitext(n)[1].lower() in (".png", ".jpg", ".jpeg") for n in names),
              "%s: embedded texture has an image file name, not the .fbm folder (got %s)" % (kind, names))

    print("[lods]")
    out = os.path.join(work, "lods.fbx")
    code, rep = run([src["glb"], out, "--generate-lods"])
    objs = reimport(out)
    names = sorted(objs)
    check(names == ["Crate_LOD0", "Crate_LOD1", "Crate_LOD2"], "LOD names (got %s)" % names)
    tris = rep["objects"][0]["tris_out"] if rep["objects"] else []
    check(len(tris) == 3 and tris[0] >= tris[1] >= tris[2], "LOD tris descend (got %s)" % tris)

    print("[lods on a dense mesh]")
    reset()
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32)
    bpy.context.object.name = "Orb"
    dense = os.path.join(work, "orb.glb")
    bpy.ops.export_scene.gltf(filepath=dense, export_format='GLB')
    code, rep = run([dense, os.path.join(work, "orb.fbx"), "--generate-lods"])
    t = rep["objects"][0]["tris_out"]
    check(abs(t[1] / t[0] - 0.5) < 0.08 and abs(t[2] / t[0] - 0.2) < 0.06, "LOD1 ~50%%, LOD2 ~20%% of LOD0 (got %s)" % t)

    print("[open sheet is flagged, not filled]")
    out = os.path.join(work, "sheet.fbx")
    code, rep = run([src["sheet"], out])
    banner = [r for r in rep["objects"] if r["source"].startswith("Banner")]
    check(code == 3 and rep["status"] == "flagged", "exit 3, status flagged (got %s, %s)" % (code, rep["status"]))
    check(banner and banner[0]["open_verts"] > 0, "Banner reports its open verts")
    check(os.path.exists(out), "flagged file still exported")

    print("[remesh + reproject -> glb]")
    out = os.path.join(work, "remesh.glb")
    code, rep = run([src["glb"], out, "--remesh", "--voxel-size", "0.05", "--reproject-textures", "--bake-size", "128"])
    check(code == 0, "remesh exit 0 (got %s, warnings %s)" % (code, rep["warnings"]))
    cleaned_scene_checks("remesh")
    objs = reimport(out)
    crate = objs.get("Crate")
    if crate:
        # glTF splits vertices along UV seams; weld them back before judging closure
        bpy.context.view_layer.objects.active = crate
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=0.0001)
        bpy.ops.object.mode_set(mode='OBJECT')
        mesh_checks("remesh", crate)
        mats = [s.material for s in crate.material_slots if s.material]
        imgs = [n.image for m in mats if m.use_nodes for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image]
        check(bool(imgs), "remesh: baked image assigned")
        if imgs:
            px = list(imgs[0].pixels[:])
            lum = [px[i] + px[i + 1] + px[i + 2] for i in range(0, len(px), 4)]
            check(max(lum) - min(lum) > 0.3, "remesh: bake has texture detail (lum range %.2f)" % (max(lum) - min(lum)))
    check(not any(o.name.endswith("__bake_src") for o in objs.values()), "remesh: temporary bake source deleted")

    addon_checks()
    print("meshclean selftest: %d passed, %d failed" % (PASSES[0], len(FAILS)))
    return 1 if FAILS else 0


if __name__ == "__main__":
    code = main()
    sys.stdout.flush()
    # the pip bpy module can crash in its own teardown after a Cycles bake; the result is already printed
    os._exit(code)
