// The Titan's caldera light (Core/TitanLight): it missed every lift the other arenas got and measured 25 of 255 (owner, 2027-01-01:
// "the titan looks dark"). These keep it lit like the others, still red, and wired into the arena and the grade.
using System;
using System.IO;
using Sigilbound.Core;

static class TitanLightTests
{
    static double[] Lin(string hex)
    {
        double C(int i) { double v = Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return new[] { C(1), C(3), C(5) };
    }
    public static void Run(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "Assets", "Sigilbound"))) root = Path.Combine(root, "..");
        string Src(params string[] p) { var at = Path.Combine(root, "Assets", "Sigilbound"); foreach (var x in p) at = Path.Combine(at, x); return File.ReadAllText(at); }

        var top = Lin(TitanLight.SkyTop); double was = SkyLight.Luma(Lin("#1a0a0a"));
        check(SkyLight.Luma(top) > was * 5 && top[0] > top[1] * 3 && top[0] > top[2] * 3, "titan light: the sky overhead is not black any more, and still red");
        check(SkyLight.Luma(top) < SkyLight.Luma(Lin(TitanLight.SkyLow)), "titan light: the fire on the horizon stays the brightest part of the sky");
        check(TitanLight.FillK >= 0.25 && TitanLight.FillK <= 0.5 && TitanLight.Fill[2] / TitanLight.Fill[0] > 0.7, "titan light: a soft, nearly white front light, so heroes keep their own colours and the Titan stays dark stone");
        check(TitanLight.KeyK * 1.15 <= BattleLight.KeyMax && TitanLight.Exposure <= 0.85, "titan light: no stronger than the other battles' key and daylight");
        var a = Src("Client", "Arena.cs");
        check(a.Contains("TitanLight.SkyTop") && a.Contains("TitanLight.KeyK") && a.Contains("TitanLight.AmbientK") && a.Contains("TitanLight.FillK") && a.Contains("TitanLight.Edge") && a.Contains("TitanLight.Bounce"),
            "titan light: the arena reads every number");
        check(a.Contains("bool lightOff = !BattleLight.ShaderOn;"), "titan light: dark heroes get the same lift there as in every other fight");
        check(Src("Client", "PostFx.cs").Contains("Day = (float)Sigilbound.Core.TitanLight.Exposure"), "titan light: the grade has its exposure");
    }
}
