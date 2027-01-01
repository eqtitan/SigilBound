// Real surfaces on heroes (shader _Surface, HeroModels.SurfaceOf; Ashmira first, owner 2027-01-01): only listed heroes change, Low never does.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class HeroSurfaceTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "Assets", "Sigilbound"))) root = Path.Combine(root, "..");
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader")), hm = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));

        check(Regex.IsMatch(sh, @"_Surface \(""[^""]*"", Range\(0, 1\)\) = 0\s") && sh.Contains("_StrandRect (") && sh.Contains("Vector) = (2, 2, 2, 2)"),
              "hero surfaces: off by default, so a hero who is not listed looks as before");
        check(sh.Contains("float surface = _EnvStrength > 0.0 ? _Surface : 0.0;") && sh.Contains("if (surface > 0.0)"), "hero surfaces: none of the extra work on Low (_EnvStrength is 0 there)");
        check(sh.Contains("if (_Surface > 0.0 && frontFace)"), "hero surfaces: only a listed hero's folded cloth has its normal turned to the viewer");
        check(hm.Contains("if (!hollow && !titan && SurfaceOf.TryGetValue(id, out var surf)"), "hero surfaces: not on Hollow copies or the Titan");

        // Burning horns (Ashmira, owner 2027-01-01)
        string hf = File.ReadAllText(Path.Combine(client, "HornFire.cs")), cv = File.ReadAllText(Path.Combine(client, "CharacterView.cs"));
        check(Regex.IsMatch(sh, @"_HornFire \(""[^""]*"", Range\(0, 2\)\) = 0\s") && sh.Contains("if (_HornFire > 0.0 && surface > 0.0 && InRect(_HornRect, i.uv) > 0.0)"), "burning horns: off by default, only on the horns, and off on Low (surface is 0 there)");
        check(hm.Contains("if (!hollow && !titan && HornFireOf.ContainsKey(id)) root.AddComponent<HornFire>()"), "burning horns: not on Hollow copies or the Titan");
        check(hf.Contains("Quality.I.Tier == 0") && cv.Contains("GetComponentsInChildren<HornFire>(true)) f.Out()"), "burning horns: no flying flames on Low, and they go out when she falls");

        var rows = Regex.Match(hm, @"SurfaceOf = new Dictionary<string, \(Vector4, float, float, float\)>\s*\{(.*?)\};", RegexOptions.Singleline).Groups[1].Value;
        var ids = Regex.Matches(rows, @"\[""(\w+)""\]").Select(m => m.Groups[1].Value).ToArray();
        check(ids.Contains("ashmira"), "hero surfaces: Ashmira is listed");
        string dir = Path.Combine(root, "Assets", "StreamingAssets", "Models", "heroes_hd"), list = Path.Combine(dir, "index_mat.txt");
        if (File.Exists(list))
        {
            var mapped = File.ReadAllLines(list).Select(l => l.Trim().Split(' ')[0]).ToHashSet();
            var bare = ids.Where(i => !mapped.Contains(i)).ToArray();
            check(bare.Length == 0, "hero surfaces: every listed hero ships a smoothness map" + (bare.Length > 0 ? " (missing: " + string.Join(", ", bare) + ")" : ""));
        }
    }
}
