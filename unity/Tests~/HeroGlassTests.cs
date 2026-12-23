// Glass parts on heroes (Client/HeroGlass.cs, Shaders/SigilHeroGlass.shader; Clemence's lens shield, owner decision
// clemence-shield). Checks: only a slot named SB_Glass gets the glass, every other slot keeps the hero material (so a hero
// without the slot gets the same materials and draws as before); the shader is transparent, after the opaques and before
// effects, two-sided, keyword-free (nothing to strip on Android), casts no shadow and is Always Included; the outline skips
// it; the LOD goes on the body mesh; and which shipped heroes carry the slot (none until Clemence's shield lands).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

static class HeroGlassTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = FindUp();
        if (root == null) { check(false, "hero-glass: unity folder not found"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string glass = File.ReadAllText(Path.Combine(client, "HeroGlass.cs"));
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilHeroGlass.shader"));
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        string hollow = File.ReadAllText(Path.Combine(client, "HollowLook.cs"));
        string urp = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Editor", "UrpSetup.cs"));

        check(glass.Contains("public const string GlassSlot = \"SB_Glass\"") && glass.Contains("if (IsGlassSlot(mats[i]))") && glass.Contains("mats[i] = hero; all = false;"),
            "hero-glass: only the SB_Glass slot gets the glass; every other slot gets the hero material, as before");
        check(models.Contains("bool glassOnly = HeroGlass.Dress(r, bk.Mat);") && !models.Contains("for (int i = 0; i < mats.Length; i++) mats[i] = bk.Mat;"),
            "hero-glass: the HD loader dresses each renderer through HeroGlass.Dress (one code path for every hero)");
        check(models.Contains("glassOnly ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On"),
            "hero-glass: a glass-only renderer casts no shadow; every other renderer casts as before");
        check(models.Contains("gltf.Meshes.Count == 1 ? gltf.Meshes.First()") && models.Contains("OrderByDescending(m => m.vertexCount).First()"),
            "hero-glass: the LOD goes on the body (the one mesh, or the largest when a lens mesh is beside it)");
        check(sh.Contains("\"Queue\" = \"Transparent-1\"") && sh.Contains("ZWrite Off") && sh.Contains("Cull Off") && sh.Contains("Blend SrcAlpha OneMinusSrcAlpha"),
            "hero-glass: the shader is alpha-blended, two-sided, writes no depth, and draws after the opaques and before effects (queue 2999)");
        check(!sh.Contains("\"LightMode\" = \"ShadowCaster\"") && !sh.Contains("\"LightMode\" = \"DepthOnly\"") && System.Text.RegularExpressions.Regex.Matches(sh, @"^\s*Pass\s*$", System.Text.RegularExpressions.RegexOptions.Multiline).Count == 1, "hero-glass: the shader has no shadow-caster or depth pass");
        check(!sh.Contains("shader_feature") && !sh.Contains("multi_compile_local") && !sh.Contains("_Time"),
            "hero-glass: no keywords that a build could strip, and nothing animated (still streaks, no shimmer at battle size)");
        check(sh.Contains("_GlintMax") && sh.Contains("min(col, _GlintMax.xxx"), "hero-glass: the glint is clamped below the bloom threshold");
        check(sh.Contains("_SigilEdge") && sh.Contains("_Hollow") && sh.Contains("_RimColor"), "hero-glass: follows the battle edge light and the hollow-enemy look");
        check(urp.Contains("\"Sigilbound/HeroGlass\""), "hero-glass: the shader is Always Included in the build (UrpSetup.RuntimeShaders)");
        check(hollow.Contains("shader.name == \"Sigilbound/HeroGlass\")) continue;"), "hero-glass: the hollow outline skips a glass part");

        // Shipped heroes with a glass slot: none today, so every hero draws exactly as before. When Clemence's shield lands, add
        // her here and nobody else.
        var expected = new HashSet<string>();
        string dir = Path.Combine(root, "Tools~", "models", "heroes_hd");
        var found = new List<string>();
        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir, "SB_Hero_*_HD.glb"))
                if (GlbJson(f).Contains("\"name\":\"SB_Glass\"")) found.Add(Path.GetFileName(f).Replace("SB_Hero_", "").Replace("_HD.glb", ""));
        check(found.ToHashSet().SetEquals(expected), $"hero-glass: shipped heroes with an SB_Glass slot are exactly [{string.Join(", ", expected)}] (found [{string.Join(", ", found)}])");
    }

    static string GlbJson(string path)
    {
        using var fs = File.OpenRead(path);
        var head = new byte[20];
        if (fs.Read(head, 0, 20) != 20 || BitConverter.ToUInt32(head, 0) != 0x46546C67) return "";
        int len = (int)BitConverter.ToUInt32(head, 12);
        var json = new byte[len];
        int got = 0; while (got < len) { int n = fs.Read(json, got, len - got); if (n <= 0) break; got += n; }
        return Encoding.UTF8.GetString(json, 0, got).Replace(" ", "");
    }

    static string FindUp()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }
}
