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
        var envy = Sins.Envy;
        check(envy.Rarity == Rarity.Legendary, "envy is Legendary (owner 2026-12-13)");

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
}
