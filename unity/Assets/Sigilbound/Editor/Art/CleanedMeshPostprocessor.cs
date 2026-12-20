// Import rules for meshes cleaned by unity/Tools~/meshclean (clean_mesh.py / batch_clean.py, standard in its README),
// applied automatically whenever an .fbx under Assets/Models/Cleaned/ is imported or re-imported:
//   - file scale 1 (the Blender export writes FBX_SCALE_UNITS with transforms applied), no cameras or lights;
//   - embedded textures extracted once (right after the import; at once in -batchmode) to Assets/Models/Cleaned/Textures/ and the materials extracted to
//     Assets/Models/Cleaned/Materials/ and remapped, so they are editable assets instead of read-only sub-assets;
//   - <Base>_LOD0/_LOD1/_LOD2 children get a LODGroup with LOD0 60%, LOD1 25%, LOD2 5% of screen height, culled below 5%
//     (one LODGroup per base name when a file holds several objects);
//   - MeshColliders per Sigilbound > Cleaned Meshes > Colliders: Tagged (default: objects named *_COL / *_Collider, a
//     collision proxy whose renderer is turned off, or carrying the unity_collider custom property set by the Blender
//     panel), LOD2 Proxy (collider from each _LOD2 mesh) or Non-LOD Meshes; Read/Write is turned on for a model only
//     when it needs it (or always, with the Read/Write menu toggle).
// Settings live in EditorPrefs (per machine); without them the defaults above apply, which is also what CI builds use.
// The script sits in Assets/Sigilbound/Editor/Art (not Assets/Editor) so the Sigilbound.Editor assembly and the
// CompileCheck project build it like every other editor script.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Sigilbound.EditorTools
{
    public enum CleanedColliderMode { None = 0, Tagged = 1, Lod2Proxy = 2, NonLodMeshes = 3 }

    public sealed class CleanedMeshPostprocessor : AssetPostprocessor
    {
        public const string Root = "Assets/Models/Cleaned";
        public const string TexturesDir = Root + "/Textures";
        public const string MaterialsDir = Root + "/Materials";
        public const string ColliderTag = "unity_collider";      // Blender custom property (clean_mesh.py panel)

        // screen-relative height where each LOD hands over to the next; the last one is the cull height
        public static readonly float[] LodThresholds = { 0.60f, 0.25f, 0.05f };

        const string PrefMode = "Sigilbound.CleanedMeshes.ColliderMode";
        const string PrefReadWrite = "Sigilbound.CleanedMeshes.ReadWrite";
        const string FlagExtracted = "extracted";
        const string FlagReadable = "readable";
        const string Menu = "Sigilbound/Cleaned Meshes/";

        static readonly Regex LodName = new Regex(@"^(.*)_LOD(\d+)$", RegexOptions.IgnoreCase);
        static readonly Regex ProxyName = new Regex(@"_(COL|Collider)$", RegexOptions.IgnoreCase);
        static readonly HashSet<string> pendingExtract = new HashSet<string>();
        static readonly HashSet<string> pendingReadable = new HashSet<string>();

        readonly HashSet<string> taggedByProperty = new HashSet<string>();

        public static CleanedColliderMode ColliderMode
        {
            get => (CleanedColliderMode)EditorPrefs.GetInt(PrefMode, (int)CleanedColliderMode.Tagged);
            set => EditorPrefs.SetInt(PrefMode, (int)value);
        }
        public static bool AlwaysReadWrite
        {
            get => EditorPrefs.GetBool(PrefReadWrite, false);
            set => EditorPrefs.SetBool(PrefReadWrite, value);
        }

        public override uint GetVersion() => 1;   // bump when the rules change, so Unity re-imports the cleaned models

        public static bool Ours(string path)
        {
            var p = path.Replace('\\', '/');
            return p.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase)
                && p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        static bool HasFlag(AssetImporter ai, string flag) => (ai.userData ?? "").Split(';').Contains(flag);
        static void AddFlag(AssetImporter ai, string flag)
        {
            if (!HasFlag(ai, flag)) ai.userData = string.IsNullOrEmpty(ai.userData) ? flag : ai.userData + ";" + flag;
        }

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var mi = assetImporter as ModelImporter;
            if (mi == null) return;
            mi.importCameras = false;
            mi.importLights = false;
            mi.useFileScale = true;
            mi.globalScale = 1f;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;   // then extracted and remapped (below)
            mi.isReadable = AlwaysReadWrite || HasFlag(mi, FlagReadable)
                || ColliderMode == CleanedColliderMode.NonLodMeshes || ColliderMode == CleanedColliderMode.Lod2Proxy;
        }

        void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] names, object[] values)
        {
            if (!Ours(assetPath)) return;
            for (int i = 0; i < names.Length; i++)
                if (string.Equals(names[i], ColliderTag, StringComparison.OrdinalIgnoreCase) && Truthy(values[i]))
                    taggedByProperty.Add(go.name);
        }

        static bool Truthy(object v)
        {
            switch (v)
            {
                case bool b: return b;
                case int n: return n != 0;
                case float f: return f != 0f;
                case double d: return d != 0d;
                case string s: return s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase);
                default: return false;
            }
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!Ours(assetPath)) return;
            var groups = SetUpLods(root);
            bool colliders = AddColliders(root, groups);
            var mi = assetImporter as ModelImporter;
            if (colliders && mi != null && !mi.isReadable) pendingReadable.Add(assetPath);
        }

        // ---- LODs ---------------------------------------------------------------------------------------------------

        /// <summary>Base name -> renderers per LOD level, for every *_LOD&lt;n&gt; object in the model.</summary>
        static Dictionary<string, SortedDictionary<int, List<Renderer>>> FindLods(GameObject root)
        {
            var groups = new Dictionary<string, SortedDictionary<int, List<Renderer>>>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var m = LodName.Match(r.gameObject.name);
                if (!m.Success) continue;
                if (!groups.TryGetValue(m.Groups[1].Value, out var levels))
                    groups[m.Groups[1].Value] = levels = new SortedDictionary<int, List<Renderer>>();
                int level = int.Parse(m.Groups[2].Value);
                if (!levels.TryGetValue(level, out var list)) levels[level] = list = new List<Renderer>();
                list.Add(r);
            }
            return groups;
        }

        public static float Threshold(int index, int count)
        {
            float t = index < LodThresholds.Length ? LodThresholds[index]
                : LodThresholds[LodThresholds.Length - 1] * Mathf.Pow(0.5f, index - LodThresholds.Length + 1);
            // fewer levels than the table: the last one still culls at the table's cull height
            if (index == count - 1) t = Mathf.Min(t, LodThresholds[LodThresholds.Length - 1]);
            return t;
        }

        Dictionary<string, SortedDictionary<int, List<Renderer>>> SetUpLods(GameObject root)
        {
            var groups = FindLods(root);
            if (groups.Count == 0) return groups;
            var rootGroup = root.GetComponent<LODGroup>();    // Unity adds one itself for _LOD children
            if (groups.Count > 1 && rootGroup != null) UnityEngine.Object.DestroyImmediate(rootGroup);
            foreach (var kv in groups)
            {
                GameObject owner = root;
                if (groups.Count > 1)
                {
                    // one LODGroup per base name: gather that base's LOD objects under a holder named after it
                    owner = new GameObject(kv.Key);
                    owner.transform.SetParent(root.transform, false);
                    foreach (var r in kv.Value.Values.SelectMany(l => l))
                        r.transform.SetParent(owner.transform, true);
                }
                var lg = owner.GetComponent<LODGroup>();
                if (lg == null) lg = owner.AddComponent<LODGroup>();   // not ??: Unity objects overload ==, not ??
                var levels = kv.Value.Values.ToList();
                var lods = new LOD[levels.Count];
                for (int i = 0; i < levels.Count; i++)
                    lods[i] = new LOD(Threshold(i, levels.Count), levels[i].ToArray());
                lg.SetLODs(lods);
                lg.RecalculateBounds();
            }
            return groups;
        }

        // ---- colliders ----------------------------------------------------------------------------------------------

        bool AddColliders(GameObject root, Dictionary<string, SortedDictionary<int, List<Renderer>>> groups)
        {
            var mode = ColliderMode;
            if (mode == CleanedColliderMode.None) return false;
            int added = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                bool isLod = LodName.IsMatch(go.name);
                bool proxy = ProxyName.IsMatch(go.name);
                bool want = proxy || taggedByProperty.Contains(go.name);       // tags count in every mode
                if (mode == CleanedColliderMode.NonLodMeshes && !isLod) want = true;
                if (mode == CleanedColliderMode.Lod2Proxy && isLod && IsColliderLod(go.name, groups)) want = true;
                if (!want || mf.sharedMesh == null || go.GetComponent<Collider>() != null) continue;
                go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                if (proxy && go.TryGetComponent<MeshRenderer>(out var mr)) mr.enabled = false;   // invisible collision proxy
                added++;
            }
            return added > 0;
        }

        /// <summary>LOD2 when the set has one, else its coarsest level.</summary>
        static bool IsColliderLod(string name, Dictionary<string, SortedDictionary<int, List<Renderer>>> groups)
        {
            var m = LodName.Match(name);
            if (!m.Success || !groups.TryGetValue(m.Groups[1].Value, out var levels)) return false;
            int level = int.Parse(m.Groups[2].Value);
            int target = levels.ContainsKey(2) ? 2 : levels.Keys.Max();
            return level == target;
        }

        // ---- texture and material extraction (needs a finished import, so it runs after it) ---------------------------

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool queued = false;
            foreach (var path in imported)
            {
                if (!Ours(path)) continue;
                var ai = AssetImporter.GetAtPath(path);
                if (ai != null && !HasFlag(ai, FlagExtracted)) { pendingExtract.Add(path); queued = true; }
            }
            if (!queued && pendingReadable.Count == 0) return;
            // delayCall never fires in -batchmode -quit (CI, command-line imports): run there and then instead.
            if (Application.isBatchMode) ProcessPending();
            else EditorApplication.delayCall += ProcessPending;
        }

        /// <summary>Extract textures and materials of every cleaned model that has not had it yet. Menu item, and
        /// for command-line runs: -executeMethod Sigilbound.EditorTools.CleanedMeshPostprocessor.ExtractAll</summary>
        [MenuItem(Menu + "Extract Textures and Materials")]
        public static void ExtractAll()
        {
            if (!AssetDatabase.IsValidFolder(Root)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ai = Ours(path) ? AssetImporter.GetAtPath(path) : null;
                if (ai != null && !HasFlag(ai, FlagExtracted)) pendingExtract.Add(path);
            }
            ProcessPending();
        }

        static void ProcessPending()
        {
            var paths = new HashSet<string>(pendingExtract.Concat(pendingReadable));
            var extract = new HashSet<string>(pendingExtract);
            var readable = new HashSet<string>(pendingReadable);
            pendingExtract.Clear();
            pendingReadable.Clear();
            foreach (var path in paths)
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;
                if (extract.Contains(path))
                {
                    try { ExtractTexturesAndMaterials(path, mi); }
                    catch (Exception e) { Debug.LogWarning($"[CleanedMesh] {path}: extraction failed: {e.Message}"); }
                    AddFlag(mi, FlagExtracted);       // set even after a failure, so a bad file cannot loop
                }
                if (readable.Contains(path))
                {
                    mi.isReadable = true;
                    AddFlag(mi, FlagReadable);
                }
                mi.SaveAndReimport();
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void ExtractTexturesAndMaterials(string path, ModelImporter mi)
        {
            EnsureFolder(TexturesDir);
            EnsureFolder(MaterialsDir);
            if (!mi.ExtractTextures(TexturesDir))
                Debug.Log($"[CleanedMesh] {path}: no embedded textures to extract");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int n = 0;
            foreach (var mat in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var dest = AssetDatabase.GenerateUniqueAssetPath($"{MaterialsDir}/{Sanitize(mat.name)}.mat");
                var err = AssetDatabase.ExtractAsset(mat, dest);   // also adds the importer's remap to the new .mat
                if (string.IsNullOrEmpty(err)) n++;
                else Debug.LogWarning($"[CleanedMesh] {path}: material {mat.name}: {err}");
            }
            Debug.Log($"[CleanedMesh] {path}: textures -> {TexturesDir}, {n} material(s) -> {MaterialsDir}");
        }

        static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return string.IsNullOrEmpty(name) ? "Material" : name;
        }

        // ---- menu ---------------------------------------------------------------------------------------------------

        [MenuItem(Menu + "Colliders/None")] static void ModeNone() => SetMode(CleanedColliderMode.None);
        [MenuItem(Menu + "Colliders/Tagged only")] static void ModeTagged() => SetMode(CleanedColliderMode.Tagged);
        [MenuItem(Menu + "Colliders/LOD2 proxy")] static void ModeLod2() => SetMode(CleanedColliderMode.Lod2Proxy);
        [MenuItem(Menu + "Colliders/Non-LOD meshes")] static void ModeNonLod() => SetMode(CleanedColliderMode.NonLodMeshes);
        [MenuItem(Menu + "Always Read-Write")] static void ToggleReadWrite()
        {
            AlwaysReadWrite = !AlwaysReadWrite;
            Debug.Log($"[CleanedMesh] Always Read/Write: {AlwaysReadWrite}. Use Reimport All to apply.");
        }

        static void SetMode(CleanedColliderMode mode)
        {
            ColliderMode = mode;
            Debug.Log($"[CleanedMesh] collider mode: {mode}. Use Reimport All to apply.");
        }

        [MenuItem(Menu + "Reimport All")]
        static void ReimportAll()
        {
            if (!AssetDatabase.IsValidFolder(Root)) { Debug.Log($"[CleanedMesh] {Root} does not exist yet"); return; }
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Ours(path)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
