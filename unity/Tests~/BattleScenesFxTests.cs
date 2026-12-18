// Battle scenes review, effects E1-E4 and E6 (branch claude/battle-effects). The look numbers live in Core BattleFx and
// NumberLayout so they are checked here; the client files that use them are read as source.
//   E1 Hollow bodies: pale albedo bends down before the violet pull (white dresses read as a light pink wash).
//   E2 ground circles: see-through middle, a soft band, soft edge (were solid plates with white-hot centres).
//   E3 dark effect smoke: a glowing element core, the dark only a faint rim (was a black smudge behind targets).
//   E4 the Titan: seams ramp ember -> element colour -> white core (clipped to flat white), a chest core that keeps its hue,
//      a forked glowing storm bolt with a flash where it lands (was one thin grey line).
//   E6 damage numbers keep off the units' bodies where a clear spot is near (they landed on the hero who was hit).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class BattleScenesFxTests
{
    public static void Run(Action<bool, string> check)
    {
        Pools(check);
        Murk(check);
        Seams(check);
        Hollow(check);
        Numbers(check);
        Sources(check);
    }

    static void Pools(Action<bool, string> check)
    {
        double peak = 0, at = 0;
        for (double d = 0; d <= 1; d += 0.01) { double a = BattleFx.PoolAlpha(d); if (a > peak) { peak = a; at = d; } }
        double centre = BattleFx.PoolAlpha(0), rim = BattleFx.PoolAlpha(0.97);
        check(centre <= 0.2 * peak && at >= 0.55 && at <= 0.8 && rim < 0.05 * peak && BattleFx.PoolAlpha(1) == 0 && BattleFx.PoolGain <= 0.6,
            $"E2 ground circles: see-through middle ({centre:0.00} of a {peak:0.00} band at {at:0.00} of the radius), soft edge ({rim:0.000} at 0.97), gain {BattleFx.PoolGain}");
    }

    static void Murk(Action<bool, string> check)
    {
        check(BattleFx.MurkDarkAlpha <= 0.35 && BattleFx.MurkCore >= 0.45 && BattleFx.MurkCore <= 0.8 && BattleFx.MurkGlow > 0,
            $"E3 dark smoke: the dark puff at most {BattleFx.MurkDarkAlpha} opaque, a glowing core {BattleFx.MurkCore:0.00} of its size (only a rim shows dark)");
    }

    // titan.json seams (the shipped day colours), as sRGB 0-1.
    static readonly (string el, string hex)[] SeamHexes = { ("Flame", "#ff7a2a"), ("Gale", "#5cf0a0"), ("Tide", "#4ab8ff"), ("Light", "#ffd860"), ("Shadow", "#b070ff") };
    static double[] Hex(string h) => new[] { Convert.ToInt32(h.Substring(1, 2), 16) / 255.0, Convert.ToInt32(h.Substring(3, 2), 16) / 255.0, Convert.ToInt32(h.Substring(5, 2), 16) / 255.0 };
    static double[] Shown(double[] c) => c.Select(x => Math.Min(1, x)).ToArray();   // what an LDR target keeps
    static double Sat(double[] c) { double mx = c.Max(), mn = c.Min(); return mx <= 0 ? 0 : (mx - mn) / mx; }

    static void Seams(Action<bool, string> check)
    {
        double idle = 1.35, flare = 1.35 * 2.2 * 1.6;   // GlowGain; GlowGain x FlareGain x the hit pulse (TitanBody)
        var flat = new List<string>(); var lost = new List<string>(); bool white = true, ramp = true, oldWhite = true;
        foreach (var (el, hex) in SeamHexes)
        {
            var c = Hex(hex);
            foreach (var g in new[] { idle, flare })
            {
                var body = Shown(BattleFx.TitanSeam(c[0] * g, c[1] * g, c[2] * g, 0.6));
                double want = Sat(c);
                if (Sat(body) < want * 0.6) flat.Add($"{el} x{g:0.0} sat {Sat(body):0.00} of {want:0.00}");
                var edge = BattleFx.TitanSeam(c[0] * g, c[1] * g, c[2] * g, 0.12);
                if (edge.Max() > 0.35 * BattleFx.TitanSeam(c[0] * g, c[1] * g, c[2] * g, 0.6).Max()) ramp = false;
            }
            var core = Shown(BattleFx.TitanSeam(c[0] * flare, c[1] * flare, c[2] * flare, 1.0));
            if (core.Min() < 0.7) white = false;
            var idleCore = Shown(BattleFx.TitanSeam(c[0] * idle, c[1] * idle, c[2] * idle, 1.0));
            if (el != "Light" && Sat(idleCore) < Sat(c) * 0.6) lost.Add(el);
            // the old add (colour x gain x mask) in a flare: every channel over 1, flat white
            var old = Shown(new[] { c[0] * flare, c[1] * flare, c[2] * flare });   // the crack's middle (mask 1)
            if (el != "Light" && Sat(old) > Sat(c) * 0.6) oldWhite = false;
        }
        check(flat.Count == 0, "E4 Titan seams: across the crack the element colour holds at idle and in a flare" + (flat.Count > 0 ? " - not: " + string.Join(", ", flat) : ""));
        check(ramp && white && lost.Count == 0, $"E4 Titan seams: dark ember at the edge, white only in a flaring core (white {white}, idle core keeps its hue{(lost.Count > 0 ? ", not: " + string.Join(", ", lost) : "")})");
        check(oldWhite, "E4 Titan seams: the control - the old colour x gain add clips the flaring crack to white (the bug this ramp fixes)");
        check(BattleFx.CoreHalo <= 1.0 && BattleFx.CoreHot < 0.4, "E4 chest core: halo's brightest channel at most 1 (keeps the hue), a small white centre");
        check(BattleFx.BoltForks >= 2 && BattleFx.BoltWidthTop > 0.5, $"E4 storm bolt: {BattleFx.BoltForks} forks, a {BattleFx.BoltWidthTop} m glowing width at the top (was 0.5 m of grey)");
    }

    static void Hollow(Action<bool, string> check)
    {
        double[] Old(double r, double g, double b)
        {
            double l = r * 0.3 + g * 0.6 + b * 0.1;
            return new[] { ((r + l) * 0.5 + 0.180) * 0.5, ((g + l) * 0.5 + 0.122) * 0.5, ((b + l) * 0.5 + 0.2) * 0.5 };
        }
        double Luma(double[] c) => c[0] * 0.3 + c[1] * 0.6 + c[2] * 0.1;
        var white = BattleFx.HollowTint(1, 1, 1); var pale = BattleFx.HollowTint(0.95, 0.88, 0.82);
        var robe = BattleFx.HollowTint(0.22, 0.2, 0.3); var robeOld = Old(0.22, 0.2, 0.3);
        double midRobe = Luma(Old(0.45, 0.45, 0.45));
        check(Luma(Old(1, 1, 1)) > 0.55 && Luma(white) <= midRobe + 0.02 && Luma(pale) <= midRobe + 0.02,
            $"E1 Hollow body: a white dress comes out at {Luma(white):0.00} (gamma; was {Luma(Old(1, 1, 1)):0.00}, the pink wash), no lighter than a mid robe ({midRobe:0.00})");
        check(robe.Zip(robeOld, (a, b) => Math.Abs(a - b)).Max() < 1e-9 && white[2] >= white[1] && white[0] >= white[1],
            "E1 Hollow body: dark robes (the approved look) unchanged; white still reads violet (red and blue over green)");
    }

    static void Numbers(Action<bool, string> check)
    {
        var bars = new List<NumBox>();
        var plain = NumberLayout.PlaceBattle(800, 400, 100, 30, null, 1600, 720, 86, 30, 0, bars, null, out _, out _, out bool s0);
        var old = NumberLayout.PlaceBattle(800, 400, 100, 30, null, 1600, 720, 86, 30, 0, bars, out _, out _, out _);
        // a hero standing behind, its body where the number would start
        var body = new NumBox(plain.X, plain.Y + 20, 70, 160);
        var moved = NumberLayout.PlaceBattle(800, 400, 100, 30, null, 1600, 720, 86, 30, 0, bars, new List<NumBox> { body }, out double rise, out double sc, out bool s1);
        var swept = new NumBox(moved.X, moved.Y + rise / 2, moved.W, moved.H + rise);
        check(s0 && plain.X == old.X && plain.Y == old.Y && s1 && sc == 1 && plain.Overlaps(body) && !swept.Overlaps(body) && !NumberLayout.Orphan(moved, 800, 400, 30),
            $"E6 numbers: one that would start on a body moves to the nearest clear spot near its unit ({moved.X:0},{moved.Y:0}), full size; without bodies nothing changes");
        // nowhere clear of a huge body near the unit: the old placement (off the bars) still shows it
        var wall = new NumBox(800, 400, 1600, 2000);
        var fall = NumberLayout.PlaceBattle(800, 400, 100, 30, null, 1600, 720, 86, 30, 0, bars, new List<NumBox> { wall }, out _, out _, out bool s2);
        check(s2 && fall.X == old.X && fall.Y == old.Y, "E6 numbers: with no clear spot off the bodies a number is still shown (bars-only placement)");
    }

    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "battle scenes fx: client sources not found here (skipped)"); return; }
        string C(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        var fx = C("SkillFx.cs"); var arena = C("ArenaReact.cs"); var shader = C(Path.Combine("Shaders", "SigilCharacterPainted.shader"));
        var models = C("HeroModels.cs"); var vfx = C("Vfx.cs"); var bars = C("BattleController.Bars.cs");
        check(!fx.Contains("GroundFx(_dot, pos,") && Regex.Matches(fx, @"GroundFx\(_pool,").Count >= 5 && fx.Contains("FxTextures.Pool("),
            "E2 ground circles: heal, buff, death, area and impact circles use the pool, no solid dot plate under a unit");
        check(!Regex.IsMatch(fx, @"Smoke\([^;\n]*\bINK\b") && !fx.Contains("GroundFxA(_glow, g, radius") && Regex.Matches(fx, @"\bMurk\(").Count >= 7 && fx.Contains("sortingFudge"),
            "E3 dark smoke: no ink puff or ink disc drawn plain; shadow, area, death, debuff, smoke and wisp puffs go through Murk");
        check(!fx.Contains("Hdr(seam, Mathf.Clamp(strength, 0, 2.5f))") && fx.Contains("BattleFx.CoreHalo"), "E4 chest core: no seam x 2.5 white blob");
        check(arena.Contains("\"_TintColor\"") && arena.Contains("BattleFx.BoltForks") && arena.Contains("SkyFlash("), "E4 storm bolt: its tint is set, it forks, it flashes where it lands");
        check(shader.Contains("float3 TitanSeam(") && shader.Contains($"kSeamCap = {BattleFx.SeamCap}") && shader.Contains($"kSeamKnee = {BattleFx.SeamKnee}")
              && shader.Contains($"kSeamEmber = {BattleFx.SeamEmber}") && shader.Contains($"kSeamWhite = {BattleFx.SeamWhite}") && shader.Contains("GlowOf(mask.b)")
              && models.Contains("SetFloat(\"_GlowRamp\", 1f)"),
            "E4 Titan seams: the shader's ramp has BattleFx's numbers and the Titan's material turns it on");
        check(shader.Contains($"kHollowKnee = {BattleFx.HollowKnee}, kHollowBend = {BattleFx.HollowBend}") && shader.Contains("s = min(s, kHollowKnee) + over / (1.0 + over * kHollowBend);"),
            "E1 Hollow body: the shader's knee has BattleFx's numbers");
        check(vfx.Contains("Plates, Bodies, out double riseUsed") && bars.Contains("vfx.Bodies.Add("), "E6 numbers: the battle hands the bodies to the number placer");
    }
}
