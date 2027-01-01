// The owner's 22-point review (2026-12-31): light from the sky (Core/SkyLight), moving water (Shaders/SigilWater, Client/WaterKit),
// and daylight that is not darker than night (Client/PostFx).
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class SkyWaterTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..");
        while (!Directory.Exists(Path.Combine(root, "Assets", "Sigilbound"))) root = Path.Combine(root, "..");
        string Src(params string[] p) => File.ReadAllText(Path.Combine(new[] { root, "Assets", "Sigilbound" }.Concat(p).ToArray()));

        // ---------- sky light ----------
        var paints = new[] { new[] { 0.1, 0.02, 0.3 }, new[] { 0.0, 0.0, 0.0 }, new[] { 0.9, 0.1, 0.05 }, new[] { 0.2, 0.5, 0.3 }, new[] { 1.0, 1.0, 1.0 } };
        bool energy = true, order = true, band = true;
        foreach (var amb in paints) foreach (var sky in paints) foreach (var ground in paints)
        {
            var (up, down, side) = SkyLight.Of(amb, sky, paints[4], ground); double l = SkyLight.Luma(amb);
            energy &= Math.Abs((SkyLight.Luma(up) + SkyLight.Luma(down)) / 2 - l * SkyLight.Level) < 1e-6 && Math.Abs(SkyLight.Luma(side) - l * SkyLight.SideK) < 1e-6;
            order &= l < 1e-5 || SkyLight.Luma(up) > SkyLight.Luma(down);
            band &= up.Concat(down).Concat(side).All(x => x >= 0 && !double.IsNaN(x));
        }
        check(energy && Math.Abs(SkyLight.Level - 1) < 0.02, "sky light: the mean of above and below keeps the old flat light's strength, for every paint");
        check(order && band, "sky light: more from above than from below, never negative or NaN (black paint too)");
        var purple = SkyLight.SkyHue(new[] { 0.2, 0.05, 0.6 });
        check(purple.Max() / purple.Min() < 4.5, "sky light: a deep purple sky does not turn the shade neon");
        check(!SkyLight.On(0) && SkyLight.On(1) && SkyLight.On(3), "sky light: Low keeps the flat light");
        var amb2 = Src("Client", "SkyAmbient.cs");
        check(amb2.Contains("SkyLight.On(") && amb2.Contains("ambientProbe"), "sky light: SkyAmbient writes the probe and asks SkyLight for the tier");

        // ---------- water ----------
        var water = Src("Client", "Shaders", "SigilWater.shader");
        check(water.Contains("Shader \"Sigilbound/Water\"") && water.Contains("FallBack Off") && !water.Contains("shader_feature") && Src("Editor", "UrpSetup.cs").Contains("\"Sigilbound/Water\""),
            "water: its shader is Always Included and has no material keywords, so nothing of it is stripped on Android");
        check(water.Contains("\"DepthOnly\"") && Src("Client", "WaterKit.cs").Contains("tier >= 1"), "water: writes depth, and Low keeps the painted sea");

        // ---------- daylight ----------
        var post = Src("Client", "PostFx.cs");
        check(post.Contains("SplitK = 0.9f") && !post.Contains("* 2.5f"), "grade: the split toning no longer paints a dark scene in its own colour (noon was one hue, and darker than night)");
    }
}
