// Balance probe for Ashmira's skill numbers (`dotnet run -c Release -- ashmira`): the RosterTests balance check (her team
// against the same team holding a classic Support raised to Mythical, both ways round) for a grid of candidate numbers,
// so the first numbers in ASHMIRA_FORMS.md can be tuned into the 40-60% band. Prints only; changes nothing it keeps.
using System;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class AshmiraProbe
{
    public static void Run()
    {
        var h = Hero(Game.MythicalId);
        var peers = RosterTests.Peers(h);
        // (Seed Toss mult, Grace heal, Ripen heal, Seed-Blade mult, Blaze mult, Pyre mult, form ATK)
        var grid = new (double toss, double grace, double ripen, double blade, double blaze, double pyre, double atk)[]
        {
            (1.0, 0.30, 0.20, 1.3, 0.8, 3.0, 1.3),   // the design's first numbers
            (1.2, 0.40, 0.30, 1.6, 1.1, 3.6, 1.3),   // shipped
            (1.1, 0.40, 0.30, 1.5, 1.0, 3.4, 1.3),
        };
        var keep = (h.Skills[0].Mult, Heal(h, 1), Heal(h, 2), h.FormSkills[0].Mult, h.FormSkills[1].Mult, h.FormSkills[2].Mult, h.FormAtk);
        foreach (var g in grid)
        {
            Set(h, g.toss, g.grace, g.ripen, g.blade, g.blaze, g.pyre, g.atk);
            var rates = peers.Select(p => (p.Id, rate: RosterTests.WinRate(h, p))).ToList();
            Console.WriteLine($"toss {g.toss} grace {g.grace} ripen {g.ripen} blade {g.blade} blaze {g.blaze} pyre {g.pyre} atk {g.atk}: avg {rates.Average(r => r.rate):P0}  ({string.Join(", ", rates.Select(r => $"{r.Id} {r.rate:P0}"))})");
        }
        Set(h, keep.Item1, keep.Item2, keep.Item3, keep.Item4, keep.Item5, keep.Item6, keep.Item7);
    }
    static double Heal(HeroDef h, int i) => h.Skills[i].Fx.First(f => f.Type == FxType.Heal).Pct;
    static void Set(HeroDef h, double toss, double grace, double ripen, double blade, double blaze, double pyre, double atk)
    {
        h.Skills[0].Mult = toss; h.Skills[1].Fx.First(f => f.Type == FxType.Heal).Pct = grace; h.Skills[2].Fx.First(f => f.Type == FxType.Heal).Pct = ripen;
        h.FormSkills[0].Mult = blade; h.FormSkills[1].Mult = blaze; h.FormSkills[2].Mult = pyre; h.FormAtk = atk;
    }
}
