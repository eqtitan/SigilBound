// L318: CompileCheck builds against every UnityEngine module (the UnityEngine.Modules nuget, or Unity's whole Managed folder),
// whatever unity/Packages/manifest.json enables, so code using a built-in module the project has not enabled passes offline
// and fails only in the Unity build (the cloth test: CS1069 'Cloth'). This check reads the game code for the types of the
// optional built-in modules and requires each such module in the manifest.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class ModuleManifestTests
{
    static readonly (string Module, string[] Types)[] Optional =
    {
        ("cloth", new[] { "Cloth", "ClothSphereColliderPair", "ClothSkinningCoefficient" }),
        ("ai", new[] { "NavMeshAgent", "NavMeshObstacle", "NavMesh" }),
        ("video", new[] { "VideoPlayer", "VideoClip" }),
        ("terrain", new[] { "Terrain", "TerrainData", "TerrainCollider" }),
        ("vehicles", new[] { "WheelCollider" }),
        ("physics2d", new[] { "Rigidbody2D", "Collider2D", "BoxCollider2D", "CircleCollider2D", "Physics2D" }),
        ("wind", new[] { "WindZone" }),
        ("tilemap", new[] { "Tilemap", "TilemapRenderer" }),
        ("uielements", new[] { "UIDocument", "VisualElement" }),
    };

    // a use as a type: a declaration (Cloth cloth), a generic argument (<Cloth>), new, typeof, an array or a cast; an enum
    // member of the same name (AddonKind.Cloth, { Hair, Cloth }) is not one
    static bool UsesType(string text, string t) =>
        Regex.IsMatch(text, $@"(?<![\w.])(UnityEngine\.)?{t}(\[\])?\s+[A-Za-z_]\w*\s*[=;,)]") ||
        Regex.IsMatch(text, $@"[<,(]\s*(UnityEngine\.)?{t}\s*[>\[)]") || Regex.IsMatch(text, $@"\bnew\s+(UnityEngine\.)?{t}\b") ||
        Regex.IsMatch(text, $@"\btypeof\(\s*(UnityEngine\.)?{t}\s*\)");

    public static void Run(Action<bool, string> check)
    {
        string root = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "unity", "Packages", "manifest.json"))) { root = dir.FullName; break; }
        if (root == null) { check(false, "modules: unity/Packages/manifest.json not found"); return; }
        var manifest = File.ReadAllText(Path.Combine(root, "unity", "Packages", "manifest.json"));
        var code = Directory.GetFiles(Path.Combine(root, "unity", "Assets"), "*.cs", SearchOption.AllDirectories)
            .Select(f => (f, text: Regex.Replace(Regex.Replace(File.ReadAllText(f), @"//[^\n]*", ""), "\"(?:[^\"\\\\\\n]|\\\\.)*\"", "\"\""))).ToList();
        var missing = Optional.SelectMany(m => m.Types.SelectMany(t => code.Where(c => UsesType(c.text, t))
                .Select(c => (m.Module, t, file: Path.GetFileName(c.f)))))
            .Where(x => !manifest.Contains($"\"com.unity.modules.{x.Module}\"")).Distinct().ToList();
        check(missing.Count == 0, "modules: every optional built-in Unity module the game code uses is enabled in manifest.json" +
            (missing.Count > 0 ? ": missing " + string.Join(", ", missing.Take(6).Select(x => $"com.unity.modules.{x.Module} ({x.t} in {x.file})")) : ""));
    }
}
