// Two-sided heroes (Client/TwoSided.cs): single-layer shells draw both faces with no extra pass. Checks the shader flips
// back-face normals, the loader turns Cull off only for listed heroes (never the Titan), and the list names real heroes.
using System;
using System.IO;
using System.Linq;
using static Sigilbound.Core.GameData;

static class TwoSidedTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = FindUp();
        if (root == null) { check(false, "two-sided: unity folder not found"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader"));
        string ts = File.ReadAllText(Path.Combine(client, "TwoSided.cs"));
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        check(sh.Contains("Cull [_Cull]") && sh.Contains("bool frontFace : SV_IsFrontFace") && sh.Contains("(frontFace || dot(nG, GetWorldSpaceNormalizeViewDir(i.positionWS)) > 0.0) ? nG : -nG"),
            "two-sided: the hero shader's cull comes from the material and back faces get a flipped normal, except one already facing the camera (cloth folded inside out, L264; no extra pass)");
        check(ts.Contains("mat.SetFloat(CullId, (float)CullMode.Off)") && models.Contains("if (!cacheKey.StartsWith(\"titan|\")) TwoSided.Apply(e.Mat, id);"),
            "two-sided: listed heroes' materials draw both faces; the Titan keeps its single-sided glow seams");
        var path = Path.Combine(root, "Assets", "Resources", "TwoSided.txt");
        check(File.Exists(path), "two-sided: Resources/TwoSided.txt exists");
        if (!File.Exists(path)) return;
        var ids = File.ReadAllLines(path).Select(l => (l.IndexOf('#') >= 0 ? l.Substring(0, l.IndexOf('#')) : l).Trim()).Where(l => l.Length > 0).ToList();
        var known = Heroes.Select(h => h.Id).ToHashSet();
        var bad = ids.Where(i => !known.Contains(i)).ToList();
        check(bad.Count == 0 && ids.Distinct().Count() == ids.Count, $"two-sided: TwoSided.txt lists only real heroes, once each ({ids.Count} listed; unknown or repeated: {string.Join(", ", bad)})");
    }

    static string FindUp()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }
}
