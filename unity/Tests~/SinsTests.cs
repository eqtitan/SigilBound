// The Deadly Sins (Core/Sins.cs, docs/sigilbound/art/DEADLY_SINS.md): a Sin stays hidden until its model ships, its kit sits in
// the Legendary balance band, and its action-set timing meets ANIMATION_STANDARD.md (anticipation 0.12-0.40 s for strikes,
// ultimate contact 0.30-0.80 s).
using System;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class SinsTests
{
    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nDeadly Sins (docs/sigilbound/art/DEADLY_SINS.md):");
        foreach (var h in Sins.Unreleased)
        {
            check(Hero(h.Id) == null && !Heroes.Any(x => x.Id == h.Id), $"{h.Id}: hidden (not in GameData.Heroes) until its model ships");
            check(!Game.SummonPool(h.Rarity).Any(x => x.Id == h.Id), $"{h.Id}: not in the {h.Rarity} summon pool");
            check(!Act2EnemyIds.Contains(h.Id), $"{h.Id}: not an Act II enemy");
            check(h.Skills.Length == 3 && h.Skills.Skip(1).All(s => s.Cooldown >= 3), $"{h.Id}: a Legendary kit (basic, skill, ultimate)");
        }
        check(Sins.Series.Length == 7 && Sins.Series[0] == "envy" && Sins.Unreleased.All(h => Sins.Series.Contains(h.Id) && h.Rarity == Rarity.Legendary && h.Element == Element.Sin),
            "the seven Sins in release order (owner Q8: Envy, Wrath, Pride, Greed, Lust, Gluttony, Sloth), each Legendary and Sin");
        var envy = Sins.Envy;
        check(envy.Rarity == Rarity.Legendary && envy.Element == Element.Sin && envy.Name == "Envy, the Covetous Crown",
            "envy: Legendary, the Sin element, named Envy, the Covetous Crown (owner 2026-12-13)");

        // The Sin element (DEADLY_SINS.md 1a): Sin preys on Light, Flame purges Sin, the rest neutral; the five shared
        // elements (chapters, Titan days, Trials, filters) are unchanged and no shipped hero is Sin.
        check(ElementMultiplier(Element.Sin, Element.Light) == 1.3 && ElementMultiplier(Element.Light, Element.Sin) == 0.8
            && ElementMultiplier(Element.Flame, Element.Sin) == 1.3 && ElementMultiplier(Element.Sin, Element.Flame) == 0.8
            && new[] { Element.Gale, Element.Tide, Element.Shadow, Element.Sin }.All(e => ElementMultiplier(Element.Sin, e) == 1 && ElementMultiplier(e, Element.Sin) == 1),
            "Sin element: deals 1.3 to Light and 0.8 to Flame, takes 1.3 from Flame and 0.8 from Light, neutral otherwise");
        check(Elements.SequenceEqual(new[] { Element.Flame, Element.Gale, Element.Tide, Element.Light, Element.Shadow }) && (int)Element.Sin == 5
            && Elements.All(a => Elements.All(d => ElementMultiplier(a, d) == (Strong(a) == d ? 1.3 : Strong(d) == a ? 0.8 : 1))),
            "Sin element: appended (saved numbers unchanged); the five shared elements and their chart unchanged");
        double Avg(Element e, bool dealt) => AllElements.Where(x => x != e).Average(x => dealt ? ElementMultiplier(e, x) : ElementMultiplier(x, e));
        check(Math.Abs(Avg(Element.Sin, true) - Avg(Element.Gale, true)) < 1e-9 && Math.Abs(Avg(Element.Sin, false) - Avg(Element.Gale, false)) < 1e-9 && WeakTo(Element.Sin) == Element.Flame && WeakTo(Element.Gale) == Element.Flame,
            $"Sin element: the same average dealt ({Avg(Element.Sin, true):0.000}) and taken ({Avg(Element.Sin, false):0.000}) as a triangle element");
        check(!Heroes.Any(h => h.Element == Element.Sin) && !Game.SummonPool(Rarity.Legendary).Any(h => h.Element == Element.Sin), "Sin element: no shipped or summonable hero has it yet");
        var simTypes = new[] { new[] { "normal" }, new[] { "deutan", "protan" }, new[] { "tritan" } };
        for (int mode = 0; mode < 3; mode++)
        {
            var six = Accessibility.ElementHex[mode].Concat(new[] { Accessibility.SinHex[mode] }).ToArray();
            double worst = AccessibilityTests.Worst(six, simTypes[mode]), five = AccessibilityTests.Worst(Accessibility.ElementHex[mode], simTypes[mode]);
            double contrast = AccessibilityTests.Contrast(Accessibility.SinHex[mode], "#1b1624");
            check(Accessibility.ElementColour(mode, Element.Sin) == Accessibility.SinHex[mode] && worst >= Math.Min(five, 20) * 0.999 && contrast >= 3.0,
                $"Sin colour, palette {mode}: {Accessibility.SinHex[mode]} keeps the elements' worst distance ({worst:0.0}, five alone {five:0.0}) and reads on the panel ({contrast:0.0}:1)");
        }

        // Balance: the RosterTests yardstick (team swap against the classic Legendaries of her role), 40-60%.
        var peers = RosterTests.Peers(envy);
        var rates = peers.Select(p => (p.Id, rate: RosterTests.WinRate(envy, p))).ToList();
        double avg = rates.Average(r => r.rate);
        check(avg >= 0.4 && avg <= 0.6, $"balance: envy wins {avg:P0} against {string.Join(", ", rates.Select(r => $"{r.Id} {r.rate:P0}"))} (aim 40-60%)");

        // Action set: the 45-frame sheet, contiguous beats, contacts inside their beats and the standard's windows.
        var m = Sins.CovetousReaping;
        bool contiguous = m.Beats[0].First == 1 && m.Beats[m.Beats.Length - 1].Last == m.Frames
            && m.Beats.Zip(m.Beats.Skip(1), (a, b) => b.First == a.Last + 1).All(x => x);
        check(m.Frames == 45 && m.Fps == 30 && Math.Abs(m.Seconds - 1.5) < 1e-9 && contiguous, "Covetous Reaping: 45 frames at 30 fps in three contiguous beats");
        check(m.Beats.Where(b => b.Contact > 0).All(b => b.Contact >= b.First && b.Contact <= b.Last), "Covetous Reaping: each contact inside its beat");
        var contacts = m.Contacts.ToList();
        double first = m.TimeOf(contacts[0]);
        check(contacts.Count == envy.Skills[2].Hits, $"Covetous Reaping: {contacts.Count} contacts = the ultimate's hits");
        check(first >= 0.30 && first <= 0.80, $"Covetous Reaping: first contact {first:0.000} s inside the ultimate band 0.30-0.80 s");
        // The slam lands m.HitGap after the sweep; the battle plays hit 2 at Impact.MultiHitGap. Until the per-clip gap (model
        // plan M7) exists this only reports the difference; the check that they match is added with M7, before she ships.
        check(m.HitGap >= Impact.MultiHitGap, $"Covetous Reaping: slam {m.HitGap:0.000} s after the sweep (battle gap {Impact.MultiHitGap:0.00} s; per-clip gap is model plan M7)");
        double strike = Sins.EnvyStrikeImpact * Sins.EnvyStrikeSeconds;
        check(strike >= 0.12 && strike <= 0.40, $"Grasping Reap: planned contact {strike:0.00} s inside anticipation 0.12-0.40 s");
        check(Sins.EnvyClips.Values.All(c => c.StartsWith("Sig_Envy_")) && Sins.EnvyClips["Ult"] == m.Clip, "envy's clips follow the Sig_<Hero>_<Move> names");
    }

    // `-- sinhex`: for each palette, the Sin colour (a 16-step RGB grid) that keeps the six element colours furthest apart
    // under that palette's vision types and still reads on the dark panel (how SinHex was picked).
    public static void SearchHex()
    {
        var simTypes = new[] { new[] { "normal" }, new[] { "deutan", "protan" }, new[] { "tritan" } };
        for (int mode = 0; mode < 3; mode++)
        {
            string best = null; double bw = -1;
            for (int r = 0; r < 256; r += 17) for (int g = 0; g < 256; g += 17) for (int b = 0; b < 256; b += 17)
            {
                var hx = $"#{r:x2}{g:x2}{b:x2}";
                if (AccessibilityTests.Contrast(hx, "#1b1624") < 3.0) continue;
                var six = Accessibility.ElementHex[mode].Concat(new[] { hx }).ToArray();
                double w = Math.Min(AccessibilityTests.Worst(six, simTypes[mode]), mode == 0 ? 99 : AccessibilityTests.Worst(six, "normal"));
                if (w > bw) { bw = w; best = hx; }
            }
            Console.WriteLine($"SINHEX palette {mode}: {best} worst {bw:0.0} (now {Accessibility.SinHex[mode]})");
        }
    }
}
