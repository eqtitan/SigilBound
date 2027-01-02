// The baked backdrop (Client/BackdropKit, Core/BackdropLook, Shaders/SigilBackdrop, Resources/Backdrops): every land that asks for one
// has its sheets, its colours follow the hour, and the wiring keeps the painted sky for the other lands.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class BackdropTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound")); i++) root = Path.GetDirectoryName(root);
        check(root != null, "backdrop: the project's Assets found");
        if (root == null) return;
        string A(params string[] p) => Path.Combine(new[] { root, "Assets" }.Concat(p).ToArray());
        string Src(params string[] p) => File.ReadAllText(A(p)).Replace("\r\n", "\n");

        var lands = Enumerable.Range(0, 15).Select(c => Biomes.Of(c)).Where(b => b.Backdrop != null).ToList();
        check(lands.Count == 15 && lands.Select(b => b.Backdrop).Distinct().Count() == 15, "backdrop: each of the 15 chapters has a landscape of its own");
        foreach (var name in lands.SelectMany(b => new[] { b.Backdrop + "0", b.Backdrop + "1", b.Backdrop + "2" }).Append("clouds").Distinct())
        {
            var p = A("Resources", "Backdrops", name + ".png");
            check(File.Exists(p), $"backdrop: sheet {name} exists"); if (!File.Exists(p)) continue;
            var h = new byte[24]; using (var f = File.OpenRead(p)) f.ReadExactly(h, 0, 24);
            int w = h[16] << 24 | h[17] << 16 | h[18] << 8 | h[19], t = h[20] << 24 | h[21] << 16 | h[22] << 8 | h[23];
            check((w & (w - 1)) == 0 && (t & (t - 1)) == 0 && w <= 4096 && t <= 512, $"backdrop: {name} is a power of two within 4096 x 512 (is {w} x {t})");
        }
        check(lands.All(b => (b.DaySkyTop != null) == (b.DaySkyBottom != null) && (b.DaySkyTop != null) == (b.DayAir != null)), "backdrop: a daytime sky comes with its horizon and its air (the lands dark by nature have none)");

        // the colours follow the hour
        Rgb noonH = new Rgb(.66, .78, .88), noonT = new Rgb(.18, .4, .69), nightH = new Rgb(.09, .09, .16), nightT = new Rgb(.03, .04, .1), paint = new Rgb(.4, .45, .2);
        var day = BackdropLook.Clouds(noonH, noonT); var night = BackdropLook.Clouds(nightH, nightT);
        check(day.lit.Luma > day.shade.Luma + 0.15 && day.lit.Luma > 0.85, "backdrop: a noon cloud is near white with a clear shaded side");
        check(night.lit.Luma < 0.25 && night.lit.Luma > night.shade.Luma, "backdrop: a night cloud is dim and still has a lit side");
        check(BackdropLook.Land(paint, nightH, 1).Luma < 0.35 * BackdropLook.Land(paint, noonH, 1).Luma, "backdrop: the hills go dark with the night");
        check(BackdropLook.DaySky(-2) == 0 && BackdropLook.DaySky(20) == 1 && BackdropLook.DaySky(5) > 0 && BackdropLook.DaySky(5) < 1, "backdrop: the daytime sky eases in with the sun and is gone after sunset");
        check(Enumerable.Range(1, 2).All(i => BackdropLook.Haze[i] < BackdropLook.Haze[i - 1]), "backdrop: nearer hills are clearer");

        string scen = Src("Sigilbound", "Client", "Scenery.cs"), kit = Src("Sigilbound", "Client", "BackdropKit.cs"), sh = Src("Sigilbound", "Client", "Shaders", "SigilBackdrop.shader");
        check(Src("Sigilbound", "Editor", "UrpSetup.cs").Contains("\"Sigilbound/Backdrop\""), "backdrop: its shader is in the build's shader list");
        check(scen.Contains("_baked ? _backMats[0] : _domeMat") && scen.Contains("else _backMats = new Material[4];") && kit.Contains("if (th.Backdrop == null) return null;"), "backdrop: other lands, and a build without the shader, keep the painted sky");
        check(kit.Contains("Access.ReduceMotion ? 0"), "backdrop: the clouds stand still under Reduce motion");
        check(sh.Contains("_WorldSpaceCameraPos") && sh.Contains("SAMPLE_TEXTURE2D_GRAD") && sh.Contains("ZWrite Off"), "backdrop: clouds are read by direction, without a seam, and write no depth");
    }
}
