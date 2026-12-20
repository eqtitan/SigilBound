# Mesh cleanup for Unity (Blender 4.2 LTS)

Free asset-library meshes and AI 3D generator output usually arrive with unwelded vertices, flipped normals, holes,
broken custom split normals, unapplied transforms and far too many triangles. This folder is the one way such a model
enters the Unity project as an FBX:

```
unity/Tools~/meshclean/raw_assets/   downloads and AI exports go here (Unity never imports a folder ending in ~)
        |  clean_mesh.py  (one file)  /  batch_clean.py, batch_clean.ps1  (a folder)  - Blender 4.2 LTS, headless
        v
unity/Assets/Models/Cleaned/         cleaned .fbx (Git LFS); CleanedMeshPostprocessor sets up the import
```

Hero models are a different path: they are `.glb` files loaded at runtime (`unity/Tools~/models`, `blenderforge`,
the Codex intake `unity/Tools~/artgen/intake/`). This tool can clean an intake drop's mesh too (`--format glb`), but it
does not replace the hero pipeline: it is for static props, scenery and kitbash meshes. Rigged meshes are cleaned
without touching the armature and a warning says so.

## The standard (every FBX in `Assets/Models/Cleaned/`)
1. Made by `clean_mesh.py` from a file in `raw_assets/` (never dropped into `Assets/` by hand).
2. Transforms applied: object at location 0, rotation 0, scale 1; import-root empties removed. In Unity it imports at
   scale (1, 1, 1) with no rotation offset (`FBX_SCALE_UNITS`, -Z forward, Y up, Apply Transform).
3. Vertices merged by distance (0.0001 m) and normals recalculated to face outward.
4. Holes up to 32 edges filled; **zero unflagged non-manifold geometry**: anything still open is listed by count in the
   run's report and the file is marked *flagged* (exit code 3). A flagged file is fixed, re-run with `--remesh`, or
   accepted on purpose (a cape hem, a leaf card), and the PR says which.
5. Custom split normals cleared; faces smooth with the **Smooth by Angle** modifier (30 degrees) applied.
6. Textures packed and embedded in the FBX; the postprocessor extracts them to `Assets/Models/Cleaned/Textures/` and
   the materials to `.../Materials/`.
7. With `--generate-lods`: `<Base>_LOD0` (100% tris), `_LOD1` (50%), `_LOD2` (20%), modifiers applied; Unity gets a
   LODGroup at 60% / 25% / 5% screen height, culled below 5%.
8. Triangle counts fit the budget for the asset's role (`docs/sigilbound/art/MODEL_STANDARD.md` section 5a for heroes;
   props and scenery follow `docs/sigilbound/standards/PERF_BUDGETS.md`). The report prints them before and after.
9. Licence and source recorded in `public/game/models/CREDITS.md` when the cleaned model is committed (CC0, CC-BY-4.0
   with its source URL, or project-original; nothing else without the owner's OK).

## Committing cleaned models (decision 2026-12-20)
Cleaned files stay **local for now**: `unity/Assets/Models/Cleaned/` is git-ignored. The CI build checkout fetches no
Git LFS objects, so a committed `.fbx` would reach the CI Unity build as an LFS pointer and fail to import. When the
game first uses a cleaned model, the same PR turns on LFS in the build job's checkout (`lfs: true` on
`actions/checkout` in `.github/workflows/sigilbound-unity.yml`), narrows the ignore rule in `unity/.gitignore` to what
is still local, and commits the FBX through LFS with its credit line.

## Set up (once)
1. Install **Blender 4.2 LTS** (4.2.16 or any later 4.2.x) from blender.org.
2. Python 3.8+ for the batch wrapper (`py -3 --version` on Windows).
3. Git LFS (`git lfs install`): `.fbx` files are stored with LFS (`.gitattributes`, lesson L418).

### Install the add-on (one-click panel in Blender)
1. Blender 4.2: **Edit > Preferences > Add-ons**, open the **(v)** menu at the top right, **Install from Disk...**
2. Pick `unity/Tools~/meshclean/clean_mesh.py`, then tick **Unity Mesh Cleanup (Sigilbound)** if it is not on already.
   It stays installed across restarts; to update it, install the file again.
3. In the 3D Viewport press **N** and open the **Unity** tab: the **Unity Mesh Cleanup** panel.
   - **Clean for Unity** runs the pipeline on the selected meshes (or all, with *Selected Only* off). Undo works.
   - **Face Orientation + Backface Culling** toggles both in the viewport: blue faces point out, red faces point in;
     with culling on, a face pointing the wrong way disappears.
   - **Tag as Unity Collider** sets the `unity_collider` property: Unity adds a MeshCollider to that object.
   - **Export for Unity** packs textures and writes the path you give (`.fbx`, or `.glb` / `.gltf`).

## Run it
One file:
```
blender --background --factory-startup --python-exit-code 1 --python unity/Tools~/meshclean/clean_mesh.py -- unity/Tools~/meshclean/raw_assets/chair.glb unity/Assets/Models/Cleaned/chair.fbx --generate-lods
```
A folder, from PowerShell (repo root):
```powershell
pwsh -File unity\Tools~\meshclean\batch_clean.ps1                       # raw_assets -> Assets\Models\Cleaned
pwsh -File unity\Tools~\meshclean\batch_clean.ps1 -GenerateLods
pwsh -File unity\Tools~\meshclean\batch_clean.ps1 -Remesh -VoxelSize 0.02 -ReprojectTextures -GenerateLods
pwsh -File unity\Tools~\meshclean\batch_clean.ps1 -Blender "D:\Blender 4.2\blender.exe" -Strict
```
or the same with `python unity/Tools~/meshclean/batch_clean.py --generate-lods ...` on any OS. Each file prints
CLEAN, FLAGGED or FAILED with its triangle counts and warnings, then a summary; the full report is
`raw_assets/_batch_report.json`.

| Flag | Default | What it does |
|---|---|---|
| `--remesh` | off | voxel remesh: closes every hole and rebuilds the topology (UVs are lost, so new ones are made) |
| `--voxel-size` | 0.01 | voxel size in metres. 0.01 on a 2 m model is millions of triangles; start at 0.02-0.05 and decimate with LODs |
| `--reproject-textures` | off | with `--remesh`: bakes the original colour texture onto the remeshed mesh (Cycles, `--bake-size` 2048) |
| `--generate-lods` | off | `_LOD0/_LOD1/_LOD2` at 100/50/20% triangles |
| `--merge-distance` | 0.0001 | weld distance in metres |
| `--max-hole-sides` | 32 | largest hole filled, in edges (0 = every hole); bigger openings are reported |
| `--no-fill-holes` | off | only report open geometry |
| `--smooth-angle` | 30 | Smooth by Angle, degrees |
| `--format` (batch) | fbx | `glb` writes glTF for the runtime model pipeline instead |

## Unity side
`unity/Assets/Sigilbound/Editor/Art/CleanedMeshPostprocessor.cs` runs on every `.fbx` imported under
`Assets/Models/Cleaned/`. Menu **Sigilbound > Cleaned Meshes**: collider mode (None, Tagged only (default), LOD2 proxy,
Non-LOD meshes), Always Read-Write, Reimport All, Extract Textures and Materials (also
`-executeMethod Sigilbound.EditorTools.CleanedMeshPostprocessor.ExtractAll`; in `-batchmode` extraction runs right
after the import, since `EditorApplication.delayCall` never fires there). Tagged means objects named `*_COL` / `*_Collider` (an invisible
collision proxy) or carrying the `unity_collider` property. Read/Write is turned on only for models that get colliders.

## Where this differs from the original brief (Blender 4.2 facts)
- **Smooth by Angle**: `use_auto_smooth` was removed in 4.1. `bpy.ops.object.shade_auto_smooth()` adds the modifier in
  the UI but loads its asset asynchronously and returns CANCELLED in `--background` runs, so the script appends the
  node group from Blender's Essentials file (`datafiles/assets/geometry_nodes/smooth_by_angle.blend`), adds the
  modifier itself and applies it; `shade_smooth_by_angle()` is the fallback with the same result.
- **Hole filling** uses `bpy.ops.mesh.fill_holes(sides=32)` rather than `edge_face_add()` / `fill()`: it closes only
  boundary loops up to N edges and never bridges unrelated openings. Holes are counted with bmesh on non-manifold
  *edges*, because `BMVert.is_manifold` calls a plain boundary vertex manifold.
- **Remesh input**: the mesh is welded and its small holes filled before the voxel remesh (the bake source stays the
  untouched original); a leaky input otherwise comes back with open seams.
- **FBX textures**: `path_mode='COPY'` and `embed_textures=True` both exist in 4.2's FBX exporter; embedding only
  happens with COPY. glTF has neither (images are always inside a .glb).
- FBX export also writes `mesh_smooth_type='FACE'` (smoothing groups, so Unity keeps the hard edges and does not warn)
  and `use_custom_props=True` (carries the collider tag).
- Packed images with no file path (everything that comes out of a `.glb`) are given `<name>.png` before the FBX
  export; otherwise the exporter names the embedded file after the `.fbm` folder and Unity extracts it without an
  extension, as a plain file the material can't use.
- `.obj` import is `bpy.ops.wm.obj_import` (the old `import_scene.obj` is gone in 4.x).

## Tests
`selftest.py` builds broken meshes (unwelded, flipped faces, a hole, custom normals, rotated and scaled under an
empty parent, a deliberately open 40-edge sheet, a textured box for the bake), runs the CLI on .glb, .fbx and .obj
inputs and checks every promise above on the exported files, including that the FBX model nodes carry no rotation,
scale or translation (what Unity reads), plus the add-on's register / panel operators / unregister:
```
blender --background --factory-startup --python unity/Tools~/meshclean/selftest.py
```
Last line: `meshclean selftest: 58 passed, 0 failed`. It also runs with the pip `bpy==4.2.x` module on Python 3.11
(`python selftest.py`), which is how it was checked in the cloud session (bpy 4.2.17).
