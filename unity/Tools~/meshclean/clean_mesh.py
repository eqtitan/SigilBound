# Sigilbound mesh cleanup for Unity - Blender 4.2 LTS (tested headless on 4.2.17; written for 4.2.16).
#
# One file, two ways to use it:
#   1. Headless, from a shell:
#        blender --background --factory-startup --python-exit-code 1 --python clean_mesh.py -- \
#            <input> <output.fbx|.glb|.gltf> [--remesh] [--voxel-size 0.01] [--reproject-textures]
#            [--generate-lods] [--merge-distance 0.0001] [--smooth-angle 30] [--max-hole-sides 32]
#            [--bake-size 2048] [--report report.json]
#      Input: .glb .gltf .obj .fbx .blend. Output format follows the output extension (.fbx is the Unity default).
#      Exit code: 0 clean, 3 exported but flagged (open geometry left, see the report), 1 failed.
#   2. As a permanent add-on: Edit > Preferences > Add-ons > (v) menu > Install from Disk... > this file.
#      3D Viewport > N panel > "Unity" tab > "Unity Mesh Cleanup".
#
# Standard and setup: unity/Tools~/meshclean/README.md. Where the original brief named a Blender API that 4.2 does not
# have or that misbehaves headless, the 4.2 way is used and the line says so ("4.2:").

bl_info = {
    "name": "Unity Mesh Cleanup (Sigilbound)",
    "author": "Sigilbound",
    "version": (1, 0, 0),
    "blender": (4, 2, 0),
    "location": "View3D > Sidebar (N) > Unity",
    "description": "Clean imported / AI-generated meshes (weld, normals, holes, split normals, smooth by angle), "
                   "optional voxel remesh + texture re-bake and Unity _LOD0/1/2 variants, then export Unity-ready FBX/GLB",
    "category": "Mesh",
    "doc_url": "https://github.com/eqtitan/SigilBound/blob/main/unity/Tools~/meshclean/README.md",
}

import json
import math
import os
import re
import sys
import time

import bpy  # first: the pip bpy module only exposes bmesh after bpy is imported
import bmesh

LOD_RATIOS = (1.0, 0.5, 0.2)          # Unity LODGroup convention: <Base>_LOD0 / _LOD1 / _LOD2
LOG_PREFIX = "[clean_mesh]"
RESULT_TAG = "CLEAN_MESH_RESULT"       # batch_clean.py reads the JSON on this line


class Options:
    """Every knob of the pipeline, with the brief's defaults."""

    def __init__(self, **kw):
        self.remesh = False
        self.voxel_size = 0.01
        self.reproject_textures = False
        self.generate_lods = False
        self.merge_distance = 0.0001
        self.smooth_angle_deg = 30.0
        self.max_hole_sides = 32      # fill boundary loops up to this many edges; 0 = fill every hole
        self.fill_holes = True
        self.bake_size = 2048         # project standard: author maps at 2K (AGENTS.md)
        for k, v in kw.items():
            if not hasattr(self, k):
                raise TypeError("unknown option " + k)
            setattr(self, k, v)


class Log:
    def __init__(self):
        self.lines = []
        self.warnings = []

    def info(self, msg):
        self.lines.append(msg)
        print(LOG_PREFIX, msg, flush=True)

    def warn(self, msg):
        self.warnings.append(msg)
        print(LOG_PREFIX, "WARNING:", msg, flush=True)


# ----------------------------------------------------------------------------------------------------------------------
# helpers

def tri_count(obj):
    me = obj.data
    me.calc_loop_triangles()
    return len(me.loop_triangles)


def open_geometry(obj):
    """(non-manifold verts, boundary edges) measured with bmesh, so the count does not depend on select modes."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    # BMVert.is_manifold is True on a plain boundary vertex, so open verts are taken from the non-manifold edges
    # (boundary, wire, 3+ faces) plus any vertex BMesh itself calls non-manifold (bow-tie fans).
    open_verts = {v.index for e in bm.edges if not e.is_manifold for v in e.verts}
    open_verts.update(v.index for v in bm.verts if not v.is_manifold)
    boundary = sum(1 for e in bm.edges if e.is_boundary)
    bm.free()
    return len(open_verts), boundary


def deselect_all(context):
    for o in context.view_layer.objects:
        if o is not None:
            o.select_set(False)


def only_select(context, obj):
    deselect_all(context)
    obj.select_set(True)
    context.view_layer.objects.active = obj


def ensure_object_mode(context):
    if context.object is not None and context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')


def safe_base_name(name):
    base = re.sub(r"_LOD\d+$", "", name, flags=re.IGNORECASE)
    base = re.sub(r"[^A-Za-z0-9_]+", "_", base).strip("_")
    return base or "Mesh"


def has_armature(obj):
    return any(m.type == 'ARMATURE' for m in obj.modifiers) or (obj.parent is not None and obj.parent.type == 'ARMATURE')


# ----------------------------------------------------------------------------------------------------------------------
# pipeline steps (each works on one object; the caller keeps it selected and active)

def apply_transforms(context, meshes, log):
    """Apply Location/Rotation/Scale on every mesh. Parents that are plain empties (glTF/FBX import roots) are cleared
    first with keep-transform, or their rotation and scale would stay outside the mesh and reach Unity as an offset."""
    ensure_object_mode(context)
    deselect_all(context)
    for obj in meshes:
        obj.select_set(True)
        if obj.parent is not None and obj.parent.type != 'ARMATURE':
            context.view_layer.objects.active = obj
            bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    context.view_layer.objects.active = meshes[0]
    # shared mesh data (instanced copies) cannot have transforms applied: give each object its own data first
    bpy.ops.object.make_single_user(type='SELECTED_OBJECTS', object=True, obdata=True)
    rigged = [o for o in meshes if has_armature(o)]
    if rigged:
        log.warn("%d rigged mesh(es) (%s): transforms applied but the armature was left alone. Rigged heroes go "
                 "through the hero pipeline (unity/Tools~/blenderforge), not this static-mesh tool."
                 % (len(rigged), ", ".join(o.name for o in rigged[:5])))
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    log.info("applied transforms on %d mesh(es)" % len(meshes))


def remove_empty_roots(context):
    """Delete childless empties left after parents were cleared (import roots), so the export has no stray nodes."""
    for o in list(context.scene.objects):
        if o.type == 'EMPTY' and not o.children:
            bpy.data.objects.remove(o, do_unlink=True)
    context.view_layer.update()


def source_has_texture(obj):
    for slot in obj.material_slots:
        mat = slot.material
        if mat and mat.use_nodes and any(n.type == 'TEX_IMAGE' and n.image for n in mat.node_tree.nodes):
            return True
    return False


def remesh(context, obj, opts, log):
    """Voxel remesh, optionally re-baking the original colour texture onto the new surface."""
    only_select(context, obj)
    bake_src = None
    if opts.reproject_textures:
        if source_has_texture(obj):
            bake_src = obj.copy()
            bake_src.data = obj.data.copy()
            bake_src.name = obj.name + "__bake_src"
            context.collection.objects.link(bake_src)
        else:
            log.warn("%s: --reproject-textures asked but the mesh has no image texture; remeshing without a bake" % obj.name)

    # The voxeliser reads inside/outside from the surface; an unwelded, holed source gives it a leaky volume and the
    # remesh comes back with open seams. So weld and close small holes on the remesh input first (the bake source
    # above stays the untouched original).
    if obj.data.shape_keys is not None:
        obj.shape_key_clear()
        log.warn("%s: voxel remesh drops the shape keys (blend shapes) and skin weights" % obj.name)
    merge_by_distance(context, obj, opts, Log())
    fill_holes(context, obj, opts, Log())
    before = tri_count(obj)
    mod = obj.modifiers.new("VoxelRemesh", 'REMESH')
    mod.mode = 'VOXEL'
    mod.voxel_size = opts.voxel_size
    mod.adaptivity = 0.0
    mod.use_smooth_shade = True
    only_select(context, obj)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    log.info("%s: voxel remesh at %.4f m: %d -> %d tris" % (obj.name, opts.voxel_size, before, tri_count(obj)))
    if tri_count(obj) > 500000:
        log.warn("%s: remesh made %d tris; raise --voxel-size (a 2 m model at 0.01 m is millions of tris)"
                 % (obj.name, tri_count(obj)))

    # smart UV unwrap of the new surface (voxel remesh throws the old UVs away)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.003)
    bpy.ops.object.mode_set(mode='OBJECT')

    if bake_src is not None:
        try:
            bake_color(context, bake_src, obj, opts, log)
        finally:
            bpy.data.objects.remove(bake_src, do_unlink=True)   # temporary source is deleted in every case
            context.view_layer.update()   # else view_layer.objects still lists the freed object (segfault on access)


def bake_color(context, src, dst, opts, log):
    """Cycles 'selected to active' DIFFUSE colour bake from the original mesh onto the remeshed one."""
    scene = context.scene
    prev_engine = scene.render.engine
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 4
    img = bpy.data.images.new(dst.name + "_BaseColor", opts.bake_size, opts.bake_size, alpha=False)
    img.colorspace_settings.name = 'sRGB'
    mat = bpy.data.materials.new(dst.name + "_Baked")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.location = (-400, 300)
    for n in nt.nodes:
        n.select = False
    tex.select = True
    nt.nodes.active = tex                      # Cycles bakes into the active image node of the target's material
    dst.data.materials.clear()
    dst.data.materials.append(mat)

    deselect_all(context)
    src.select_set(True)
    dst.select_set(True)
    context.view_layer.objects.active = dst
    extrusion = max(opts.voxel_size * 2.0, 0.002)
    t = time.time()
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_selected_to_active=True,
                        cage_extrusion=extrusion, max_ray_distance=extrusion * 4.0, margin=8, use_clear=True)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    img.pack()
    scene.render.engine = prev_engine
    log.info("%s: baked original colour onto %dx%d %s in %.1fs" % (dst.name, opts.bake_size, opts.bake_size, img.name,
                                                                time.time() - t))


def merge_by_distance(context, obj, opts, log):
    only_select(context, obj)
    before = len(obj.data.vertices)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=opts.merge_distance)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    log.info("%s: merge by distance %.5f removed %d verts; normals recalculated outside"
             % (obj.name, opts.merge_distance, before - len(obj.data.vertices)))


def fill_holes(context, obj, opts, log):
    """Select the non-manifold boundary and close small holes, then recount what is still open.
    4.2: bpy.ops.mesh.fill_holes(sides=N) is used rather than edge_face_add()/fill(): it only closes boundary loops up
    to N edges, so a deliberately open edge (a cape hem, a single-sided leaf card) bigger than that is left alone,
    and it never bridges unrelated boundaries as fill() can."""
    verts0, edges0 = open_geometry(obj)
    if verts0 == 0:
        log.info("%s: closed (0 non-manifold verts)" % obj.name)
        return 0
    only_select(context, obj)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='EDGE')    # select_non_manifold() does nothing in face select mode
    bpy.ops.mesh.select_all(action='DESELECT')
    bpy.ops.mesh.select_non_manifold(extend=False, use_wire=False, use_boundary=True, use_multi_face=False,
                                     use_non_contiguous=False, use_verts=False)
    if opts.fill_holes:
        bpy.ops.mesh.fill_holes(sides=opts.max_hole_sides)
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.normals_make_consistent(inside=False)   # new faces follow the outside again
    bpy.ops.object.mode_set(mode='OBJECT')
    verts1, edges1 = open_geometry(obj)
    if verts1:
        log.warn("%s: %d non-manifold vertices still open after filling (%d boundary edges; holes larger than %s "
                 "edges, wire edges or edges shared by 3+ faces). Inspect with Face Orientation or Select > Select "
                 "All by Trait > Non Manifold." % (obj.name, verts1, edges1, opts.max_hole_sides or "any"))
    else:
        log.info("%s: filled holes: %d -> 0 non-manifold verts" % (obj.name, verts0))
    return verts1


def clear_split_normals(context, obj, log):
    if obj.data.has_custom_normals:
        only_select(context, obj)
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
        log.info("%s: cleared custom split normals" % obj.name)


def _smooth_by_angle_group():
    """The "Smooth by Angle" node group that 4.1+ ships in the Essentials asset library, appended once per file."""
    ng = bpy.data.node_groups.get("Smooth by Angle")
    if ng is not None:
        return ng
    rel = os.path.join("datafiles", "assets", "geometry_nodes", "smooth_by_angle.blend")
    for kind in ('LOCAL', 'SYSTEM'):
        path = os.path.join(bpy.utils.resource_path(kind), rel)
        if os.path.exists(path):
            with bpy.data.libraries.load(path, link=False) as (src, dst):
                if "Smooth by Angle" in src.node_groups:
                    dst.node_groups = ["Smooth by Angle"]
            return bpy.data.node_groups.get("Smooth by Angle")
    return None


def smooth_by_angle(context, obj, opts, log):
    """Smooth faces, then split them by angle with the "Smooth by Angle" geometry-nodes modifier, applied.
    4.2: use_auto_smooth is gone (removed in 4.1). The UI's Object > Shade Auto Smooth (bpy.ops.object.shade_auto_smooth)
    adds this modifier, but it loads the asset asynchronously and returns CANCELLED ("Asset loading is unfinished") in
    --background runs, so the node group is appended straight from the Essentials file and the modifier is added by
    hand. If that file is missing, bpy.ops.object.shade_smooth_by_angle() gives the same applied result."""
    only_select(context, obj)
    angle = math.radians(opts.smooth_angle_deg)
    bpy.ops.object.shade_smooth()
    ng = _smooth_by_angle_group() if obj.data.shape_keys is None else None   # modifiers can't apply over shape keys
    if ng is not None:
        mod = obj.modifiers.new("Smooth by Angle", 'NODES')
        mod.node_group = ng
        for key, ident in _node_inputs(mod).items():
            if key == "Angle":
                mod[ident] = angle
            elif key == "Ignore Sharpness":
                mod[ident] = False          # keep edges the source marked sharp
        only_select(context, obj)
        bpy.ops.object.modifier_apply(modifier=mod.name)
        log.info("%s: shade smooth + Smooth by Angle modifier applied at %.1f deg" % (obj.name, opts.smooth_angle_deg))
    else:
        bpy.ops.object.shade_smooth_by_angle(angle=angle, keep_sharp_edges=True)
        why = "shape keys kept" if obj.data.shape_keys is not None else "Essentials asset missing"
        log.info("%s: shade smooth + smooth by angle %.1f deg (%s; sharp edges marked)"
                 % (obj.name, opts.smooth_angle_deg, why))


def _node_inputs(mod):
    out = {}
    if mod.node_group is None:
        return out
    for item in mod.node_group.interface.items_tree:
        if getattr(item, "in_out", None) == 'INPUT' and item.socket_type != 'NodeSocketGeometry':
            out[item.name] = item.identifier
    return out


def make_lods(context, obj, opts, log):
    """<Base>_LOD0 (100%), _LOD1 (50%), _LOD2 (20%) with COLLAPSE decimation applied, so Unity builds a LODGroup."""
    base = safe_base_name(obj.name)
    obj.name = base + "_LOD0"
    obj.data.name = obj.name
    lods = [obj]
    tris0 = tri_count(obj)
    for i, ratio in enumerate(LOD_RATIOS[1:], start=1):
        lod = obj.copy()
        lod.data = obj.data.copy()
        lod.name = "%s_LOD%d" % (base, i)
        lod.data.name = lod.name
        context.collection.objects.link(lod)
        if lod.data.shape_keys is not None:
            # Decimate cannot be applied over shape keys; distant LODs drop them (Unity LODs rarely need morphs)
            lod.shape_key_clear()
            if i == 1:
                log.warn("%s: shape keys (blend shapes) kept on LOD0 only; LOD1/LOD2 have none" % base)
        mod = lod.modifiers.new("Decimate", 'DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = False
        only_select(context, lod)
        bpy.ops.object.modifier_apply(modifier=mod.name)
        smooth_by_angle_quiet(context, lod, opts)
        lods.append(lod)
    log.info("%s: LODs %s" % (base, " / ".join("%s %d tris" % (l.name[-4:], tri_count(l)) for l in lods)))
    if tris0 < 300:
        log.warn("%s: only %d tris at LOD0; LOD1/LOD2 of so small a mesh may collapse visibly" % (base, tris0))
    return lods


def smooth_by_angle_quiet(context, obj, opts):
    """Decimation can merge across sharp edges; re-mark them on the LOD without a second log line."""
    only_select(context, obj)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(opts.smooth_angle_deg), keep_sharp_edges=True)


# ----------------------------------------------------------------------------------------------------------------------
# the pipeline

def run_pipeline(context, objects, opts, log=None):
    """Clean every mesh in `objects` in place. Returns a report dict; never exports (see export())."""
    log = log or Log()
    ensure_object_mode(context)
    # Blender's glTF importer makes an "Icosphere" mesh object as the display shape of imported bones; it is not part
    # of the model and must not be cleaned or exported.
    shapes = {pb.custom_shape for o in context.scene.objects if o.type == 'ARMATURE'
              for pb in o.pose.bones if pb.custom_shape is not None}
    for shp in shapes:
        if shp.name in context.scene.objects:
            bpy.data.objects.remove(shp, do_unlink=True)
    if shapes:
        context.view_layer.update()
        log.info("removed %d bone display shape(s) made by the importer" % len(shapes))
    objects = [o for o in objects if o not in shapes]
    meshes = [o for o in objects if o.type == 'MESH' and o.data is not None and len(o.data.polygons) > 0]
    if not meshes:
        log.warn("no mesh objects with faces to clean")
        return {"status": "failed", "objects": [], "warnings": log.warnings}

    report = {"objects": [], "warnings": log.warnings}
    tris_in = {o.name: tri_count(o) for o in meshes}
    apply_transforms(context, meshes, log)
    remove_empty_roots(context)

    out_objects = []
    for obj in meshes:
        name_in = obj.name
        if opts.remesh:
            remesh(context, obj, opts, log)
        merge_by_distance(context, obj, opts, log)
        open_verts = fill_holes(context, obj, opts, log)
        clear_split_normals(context, obj, log)
        smooth_by_angle(context, obj, opts, log)
        lods = make_lods(context, obj, opts, log) if opts.generate_lods else [obj]
        out_objects.extend(lods)
        report["objects"].append({
            "source": name_in,
            "outputs": [l.name for l in lods],
            "tris_in": tris_in.get(name_in, 0),
            "tris_out": [tri_count(l) for l in lods],
            "open_verts": open_verts,
            "flagged": open_verts > 0,
        })

    ensure_object_mode(context)
    for o in context.view_layer.objects:
        if o is not None:
            o.select_set(o in out_objects)
    context.view_layer.objects.active = out_objects[0]
    report["status"] = "flagged" if any(r["flagged"] for r in report["objects"]) else "clean"
    return report


def pack_textures(log):
    """Pack every external image into the .blend data so the FBX exporter can embed it."""
    missing = [i.name for i in bpy.data.images if i.source == 'FILE' and not i.packed_file
               and i.filepath and not os.path.exists(bpy.path.abspath(i.filepath))]
    if missing:
        log.warn("textures not found on disk, they will be missing in Unity: " + ", ".join(missing[:8]))
    try:
        bpy.ops.file.pack_all()
    except RuntimeError as e:
        log.warn("pack_all: %s" % e)


IMAGE_EXT = {'PNG': "png", 'JPEG': "jpg", 'TARGA': "tga", 'TARGA_RAW': "tga", 'BMP': "bmp", 'TIFF': "tif",
             'OPEN_EXR': "exr", 'OPEN_EXR_MULTILAYER': "exr", 'HDR': "hdr", 'WEBP': "webp"}


def name_packed_images(log):
    """Give every packed image a real file name with an extension. Images that came out of a .glb (or a bake) have
    no file path; the FBX exporter then names the embedded file after the .fbm folder ("model.fbm"), Unity extracts a
    PNG without an extension, imports it as a plain file and the material loses its texture."""
    used = set()
    for img in bpy.data.images:
        if img.type != 'IMAGE' or not (img.packed_file or img.source == 'GENERATED'):
            continue
        current = bpy.path.basename(img.filepath_raw or "")
        if current and os.path.splitext(current)[1]:
            used.add(current.lower())
            continue
        ext = IMAGE_EXT.get(img.file_format, "png")
        stem = re.sub(r"[^A-Za-z0-9_.-]+", "_", os.path.splitext(img.name)[0]).strip("_") or "texture"
        name, n = "%s.%s" % (stem, ext), 1
        while name.lower() in used:
            n += 1
            name = "%s_%d.%s" % (stem, n, ext)
        used.add(name.lower())
        img.filepath_raw = "//textures/" + name    # only the name matters: the pixels stay packed and are embedded
        log.info("named packed image %s -> %s" % (img.name, name))


def export(path, log, selected_only=False):
    """Unity-ready export. .fbx: 1,1,1 scale, no rotation offset, textures embedded. .glb/.gltf: modifiers and Y up."""
    ext = os.path.splitext(path)[1].lower()
    os.makedirs(os.path.dirname(os.path.abspath(path)) or ".", exist_ok=True)
    pack_textures(log)
    name_packed_images(log)
    has_arm = any(o.type == 'ARMATURE' for o in bpy.context.scene.objects)
    if ext == ".fbx":
        # 4.2: path_mode and embed_textures both exist on export_scene.fbx; embedding only happens with path_mode='COPY'.
        bpy.ops.export_scene.fbx(
            filepath=path,
            use_selection=selected_only,
            object_types={'MESH', 'ARMATURE', 'EMPTY'},
            apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS',
            axis_forward='-Z',
            axis_up='Y',
            bake_space_transform=True,
            use_mesh_modifiers=True,
            mesh_smooth_type='FACE',        # write smoothing groups so Unity does not warn and keeps the hard edges
            use_custom_props=True,          # carries the unity_collider tag to CleanedMeshPostprocessor
            add_leaf_bones=False,
            bake_anim=has_arm,
            path_mode='COPY',
            embed_textures=True,
        )
    elif ext in (".glb", ".gltf"):
        bpy.ops.export_scene.gltf(
            filepath=path,
            use_selection=selected_only,
            export_format='GLB' if ext == ".glb" else 'GLTF_SEPARATE',
            export_apply=True,
            export_yup=True,
            export_extras=True,
        )
    else:
        raise ValueError("output must be .fbx, .glb or .gltf: " + path)
    log.info("exported " + path)


# ----------------------------------------------------------------------------------------------------------------------
# CLI

def import_file(path):
    ext = os.path.splitext(path)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)              # 4.x C++ importer (import_scene.obj is gone)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext == ".blend":
        bpy.ops.wm.open_mainfile(filepath=path)
    else:
        raise ValueError("unsupported input type: " + path)


def parse_args(argv):
    import argparse
    p = argparse.ArgumentParser(prog="clean_mesh.py", description="Sigilbound mesh cleanup for Unity (Blender 4.2)")
    p.add_argument("input")
    p.add_argument("output")
    p.add_argument("--remesh", action="store_true", help="voxel remesh (closes every hole, loses UVs)")
    p.add_argument("--voxel-size", type=float, default=0.01, help="remesh voxel size in metres (default 0.01)")
    p.add_argument("--reproject-textures", action="store_true", help="with --remesh: bake the original colour texture")
    p.add_argument("--generate-lods", action="store_true", help="write <Base>_LOD0/1/2 at 100/50/20%% tris")
    p.add_argument("--merge-distance", type=float, default=0.0001)
    p.add_argument("--smooth-angle", type=float, default=30.0, help="smooth by angle, degrees (default 30)")
    p.add_argument("--max-hole-sides", type=int, default=32, help="fill holes up to N edges; 0 = any size")
    p.add_argument("--no-fill-holes", action="store_true", help="report open geometry but do not fill it")
    p.add_argument("--bake-size", type=int, default=2048)
    p.add_argument("--report", help="write the JSON report here too")
    a = p.parse_args(argv)
    if a.reproject_textures and not a.remesh:
        p.error("--reproject-textures needs --remesh")
    if a.voxel_size <= 0:
        p.error("--voxel-size must be > 0")
    return a


def main_cli(argv):
    a = parse_args(argv)
    opts = Options(remesh=a.remesh, voxel_size=a.voxel_size, reproject_textures=a.reproject_textures,
                   generate_lods=a.generate_lods, merge_distance=a.merge_distance, smooth_angle_deg=a.smooth_angle,
                   max_hole_sides=a.max_hole_sides, fill_holes=not a.no_fill_holes, bake_size=a.bake_size)
    log = Log()
    report = {"input": a.input, "output": a.output, "status": "failed", "objects": [], "warnings": log.warnings}
    t = time.time()
    try:
        src = os.path.abspath(a.input)
        if os.path.splitext(src)[1].lower() != ".blend":
            bpy.ops.wm.read_factory_settings(use_empty=True)
        import_file(src)
        report.update(run_pipeline(bpy.context, list(bpy.context.scene.objects), opts, log))
        report["input"], report["output"] = a.input, a.output
        if report["status"] != "failed":
            export(os.path.abspath(a.output), log)
    except Exception as e:  # report it on the result line too, so a batch run can list it
        import traceback
        traceback.print_exc()
        log.warn("failed: %s" % str(e).strip())
        report["status"] = "failed"
    report["seconds"] = round(time.time() - t, 2)
    report["warnings"] = log.warnings
    if a.report:
        with open(a.report, "w", encoding="utf-8") as f:
            json.dump(report, f, indent=2)
    print(RESULT_TAG, json.dumps(report), flush=True)
    return {"clean": 0, "flagged": 3}.get(report["status"], 1)


# ----------------------------------------------------------------------------------------------------------------------
# add-on: N panel "Unity Mesh Cleanup"

class UMC_Props(bpy.types.PropertyGroup):
    remesh: bpy.props.BoolProperty(name="Voxel Remesh", default=False,
                                   description="Rebuild the surface from voxels (closes every hole, loses UVs)")
    voxel_size: bpy.props.FloatProperty(name="Voxel Size", default=0.01, min=0.0005, soft_max=0.1, unit='LENGTH',
                                        precision=4)
    reproject_textures: bpy.props.BoolProperty(name="Re-project Textures", default=False,
                                               description="Bake the original colour texture onto the remeshed object")
    generate_lods: bpy.props.BoolProperty(name="Generate LODs", default=False,
                                          description="Make <Base>_LOD0/1/2 at 100/50/20% tris for a Unity LODGroup")
    merge_distance: bpy.props.FloatProperty(name="Merge Distance", default=0.0001, min=0.0, precision=5,
                                            unit='LENGTH')
    smooth_angle: bpy.props.FloatProperty(name="Smooth Angle", default=math.radians(30.0), min=0.0,
                                          max=math.pi, subtype='ANGLE')
    max_hole_sides: bpy.props.IntProperty(name="Max Hole Sides", default=32, min=0,
                                          description="Fill holes up to this many edges (0 = any size)")
    bake_size: bpy.props.IntProperty(name="Bake Size", default=2048, min=64, max=8192)
    selected_only: bpy.props.BoolProperty(name="Selected Only", default=True,
                                          description="Clean the selected meshes, or every mesh in the scene")
    export_path: bpy.props.StringProperty(name="Export", subtype='FILE_PATH', default="//Cleaned/model.fbx")


def _opts_from(props):
    return Options(remesh=props.remesh, voxel_size=props.voxel_size,
                   reproject_textures=props.reproject_textures and props.remesh, generate_lods=props.generate_lods,
                   merge_distance=props.merge_distance, smooth_angle_deg=math.degrees(props.smooth_angle),
                   max_hole_sides=props.max_hole_sides, bake_size=props.bake_size)


class UMC_OT_clean(bpy.types.Operator):
    bl_idname = "umc.clean"
    bl_label = "Clean for Unity"
    bl_description = "Run the cleanup pipeline on the selected (or all) meshes"
    bl_options = {'REGISTER', 'UNDO'}

    def execute(self, context):
        props = context.scene.umc
        objs = list(context.selected_objects) if props.selected_only else list(context.scene.objects)
        log = Log()
        report = run_pipeline(context, objs, _opts_from(props), log)
        flagged = [r for r in report["objects"] if r["flagged"]]
        if report["status"] == "failed":
            self.report({'ERROR'}, "; ".join(log.warnings) or "nothing to clean")
            return {'CANCELLED'}
        if flagged:
            self.report({'WARNING'}, "%d mesh(es) cleaned, %d flagged with open geometry (see Info log)"
                        % (len(report["objects"]), len(flagged)))
        else:
            self.report({'INFO'}, "%d mesh(es) cleaned, 0 non-manifold" % len(report["objects"]))
        return {'FINISHED'}


class UMC_OT_export(bpy.types.Operator):
    bl_idname = "umc.export"
    bl_label = "Export for Unity"
    bl_description = "Pack textures and export with the Unity settings (.fbx default, .glb/.gltf by extension)"

    def execute(self, context):
        path = bpy.path.abspath(context.scene.umc.export_path)
        if os.path.splitext(path)[1].lower() not in (".fbx", ".glb", ".gltf"):
            self.report({'ERROR'}, "export path must end in .fbx, .glb or .gltf")
            return {'CANCELLED'}
        log = Log()
        export(path, log, selected_only=context.scene.umc.selected_only)
        self.report({'WARNING'} if log.warnings else {'INFO'}, "exported " + path)
        return {'FINISHED'}


class UMC_OT_inspect(bpy.types.Operator):
    bl_idname = "umc.toggle_inspect"
    bl_label = "Face Orientation + Backface Culling"
    bl_description = "Toggle the Face Orientation overlay (blue out, red in) and Backface Culling in this viewport"

    def execute(self, context):
        space = context.space_data if context.space_data and context.space_data.type == 'VIEW_3D' else None
        if space is None:
            for area in context.screen.areas:
                if area.type == 'VIEW_3D':
                    space = area.spaces.active
                    break
        if space is None:
            self.report({'ERROR'}, "no 3D viewport")
            return {'CANCELLED'}
        on = not space.overlay.show_face_orientation
        space.overlay.show_face_orientation = on
        space.shading.show_backface_culling = on
        return {'FINISHED'}


class UMC_OT_tag_collider(bpy.types.Operator):
    bl_idname = "umc.tag_collider"
    bl_label = "Tag as Unity Collider"
    bl_description = "Set the unity_collider custom property: CleanedMeshPostprocessor adds a MeshCollider in Unity"

    def execute(self, context):
        n = 0
        for o in context.selected_objects:
            if o.type == 'MESH':
                o["unity_collider"] = 1
                n += 1
        self.report({'INFO'}, "tagged %d mesh(es)" % n)
        return {'FINISHED'}


class UMC_PT_panel(bpy.types.Panel):
    bl_label = "Unity Mesh Cleanup"
    bl_idname = "UMC_PT_panel"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "Unity"

    def draw(self, context):
        p = context.scene.umc
        col = self.layout.column(align=True)
        col.prop(p, "selected_only")
        col.prop(p, "merge_distance")
        col.prop(p, "max_hole_sides")
        col.prop(p, "smooth_angle")
        box = self.layout.box()
        box.prop(p, "remesh")
        sub = box.column(align=True)
        sub.enabled = p.remesh
        sub.prop(p, "voxel_size")
        sub.prop(p, "reproject_textures")
        sub.prop(p, "bake_size")
        self.layout.prop(p, "generate_lods")
        self.layout.operator(UMC_OT_clean.bl_idname, icon='BRUSH_DATA')
        space = context.space_data
        on = bool(space and space.type == 'VIEW_3D' and space.overlay.show_face_orientation)
        self.layout.operator(UMC_OT_inspect.bl_idname, icon='NORMALS_FACE', depress=on)
        self.layout.operator(UMC_OT_tag_collider.bl_idname, icon='MOD_PHYSICS')
        self.layout.separator()
        self.layout.prop(p, "export_path")
        self.layout.operator(UMC_OT_export.bl_idname, icon='EXPORT')


CLASSES = (UMC_Props, UMC_OT_clean, UMC_OT_export, UMC_OT_inspect, UMC_OT_tag_collider, UMC_PT_panel)


def register():
    for c in CLASSES:
        bpy.utils.register_class(c)
    bpy.types.Scene.umc = bpy.props.PointerProperty(type=UMC_Props)


def unregister():
    del bpy.types.Scene.umc
    for c in reversed(CLASSES):
        bpy.utils.unregister_class(c)


if __name__ == "__main__":
    # blender --background --python clean_mesh.py -- <args>; with no "--" args (e.g. run from the Text Editor) the
    # panel is registered for this session instead.
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args:
        sys.exit(main_cli(args))
    register()
