// A hero's bearing at rest (owner review of the hero page sheet, 2026-12-05: "Maelis needs a stance of confidence").
//   - Maelis idles standing (HeroAnim.HdOverrides) with a posture layer (HeroStance, Client/StanceLayer): chest up, head level,
//     the trident planted upright, its butt on the ground (the weapon hand rises to reach it).
//   - The weapon axis points at the weapon's head: for a weapon held mid-shaft, the wider end (weapon_rest.mjs); before, twelve
//     heroes (Maelis's trident, Nell's scythe...) held theirs head-down at rest.
// `dotnet run -c Release -- stance` runs only these.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class StanceTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);

        // the trident points at its forks, gripped mid-shaft: more shaft behind the grip than in front of it (regenerated model 2026-12-05: 0.77 m to the forks, 0.98 m behind)
        check(WeaponRest.TryGet("maelis", out var e) && e.Back > e.Reach && e.Reach > 0.6 && e.Back < 1.2,
            $"stance: Maelis's trident axis points at its forks, the wider end (reach {e.Reach:0.00}, back {e.Back:0.00})");
        check(WeaponRest.TryGet("nell", out var n) && n.Back > n.Reach * 0.5, "stance: Nell's scythe points at its blade (held mid-shaft too)");
        check(WeaponRest.TryGet("azura", out var az) && az.Reach > 1.6, "stance: Azura's spear keeps its tip (Home, owner-approved)");

        // the stance and the standing idle
        check(HeroStance.TryGet("maelis", out var s), "stance: Maelis has a stance");
        if (s != null)
        {
            check(s.Chest > 0 && s.Chest <= HeroStance.MaxChest && s.HeadLean >= 0 && s.HeadLean <= 10 && s.Weapon, "stance: Maelis stands chest up, head level, weapon held");
            check(s.Shoulders == 0, "stance: Maelis's shoulders stay as the clip has them (the clavicle turn stretched her pauldrons)");
        }
        check(AnimStyle.Hd("maelis").Idle == "Idle_Loop", "stance: Maelis idles standing (not the polearm crouch)");
        check(HeroStance.TryGet("maelis", out var ms) && ms.Thrust == "Spear_Thrust_L" && HeroStance.ThrustWeight(Impact.ClipImpact["Spear_Thrust_L"], Impact.ClipImpact["Spear_Thrust_L"]) == 1 && HeroStance.ThrustWeight(0.05, 0.426) == 0 && HeroStance.ThrustWeight(0.95, 0.426) == 0,
            "stance: Maelis's thrust aims her trident at her facing, full at the impact, none at the clip's ends (it jabbed out to her left side)");
        check(AnimStyle.Hd("maelis").Cast == "Spell_Simple_Enter", "stance: Maelis casts with Spell_Simple_Enter (the shared Spell_Simple_Shoot pointed her trident into her own chest)");
        check(AnimStyle.Hd("maelis").Strike.SequenceEqual(new[] { "Spear_Thrust_L" }) && Impact.ClipImpact.ContainsKey("Spear_Thrust_L"), "stance: Maelis thrusts with her left hand (Spear_Thrust_L, the mirror of the shared thrust; her trident is in her left hand as in her portrait)");
        check(WeaponRest.Upright("maelis", 0.81), "stance: Maelis's trident stands upright at rest");

        // planted: with the grip high enough the trident stands near vertical; lower, it leans just enough that the butt sinks
        // no more than PlantDepth
        var up = WeaponRest.Target(true, false, 0.81, 1.0, 1.04);
        check(up.Y > 0.98, $"stance: with the grip raised the trident stands near vertical (y {up.Y:0.000})");
        for (double hy = 0.6; hy <= 1.2; hy += 0.05)
            for (double back = 0.2; back <= 1.4; back += 0.1)
            {
                var t = WeaponRest.Target(true, true, 1.0, hy, back);
                double lean = Math.Acos(Math.Max(-1, Math.Min(1, t.Y / Math.Sqrt(t.X * t.X + t.Y * t.Y))));   // in the side plane
                double butt = hy - back * Math.Cos(lean);
                bool capped = lean >= WeaponRest.UpMaxLean * Math.PI / 180 - 1e-6;
                if (!capped) check(butt >= -WeaponRest.PlantDepth - 0.01, $"stance: a planted butt sinks at most {WeaponRest.PlantDepth} m (grip {hy:0.00}, back {back:0.0}: {butt:0.000})");
            }

        // wiring
        if (root == null) { check(false, "stance sources: Assets not found"); return; }
        string Read(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string cv = Read("CharacterView.cs"), sl = Read("StanceLayer.cs"), hm = Read("HeroModels.cs");
        check(cv.Contains("StanceLayer.Attach(view);"), "stance: every view of a hero with a stance gets the layer (hero page, battle, Home)");
        check(sl.Contains("bool idle = _m.Idling;") && hm.Contains("public bool Idling"), "stance: the layer holds only while the idle plays (also after a strike hands back to it)");
        check(sl.Contains("GetComponent<HomeLife>() == null"), "stance: on Home the weapon stays HomeLife's");
        check(sl.Contains("StartsWith(\"Hit_\""), "stance: the trident stays upright through hit reactions (Hit_Chest swung it through her legs)");
        check(sl.Contains("lean - (float)_s.HeadLean, 0f,"), "stance: the head only straightens a forward lean (it never tips a leaned-back head forward)");
        check(s != null && s.ChinUp > 0 && s.ChinUp <= HeroStance.MaxChinUp, "stance: Maelis lifts her chin a little");
        check(sl.Contains("cur.Contains(\"Walk\")") && sl.Contains("cur == \"Run\""), "stance: the trident stays upright while she walks or runs (the shared walk swung it through her legs)");
    }
}
