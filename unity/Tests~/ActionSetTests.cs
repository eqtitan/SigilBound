// Action sets by rarity (docs/sigilbound/standards/ACTION_SETS.md; owner direction 2026-12-05: "as the rarity goes up the more unique and
// dynamic the actions should be"). A RATCHET for now: each number below is today's (2026-12-05 audit); a change that makes a tier
// less unique fails, and each rollout step lowers the number in the same change. The tier rules become hard gates once a tier is
// complete (Legendary first). `dotnet run -c Release -- actionsets` prints the table.
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;

static class ActionSetTests
{
    // Baselines (lower them as the rollout lands; never raise them).
    const int LegendaryOnCommonBasics = 10;   // Legendaries whose idle, strikes, cast, hits and victory equal a Common's
    const int EpicOnCommonBasics = 36;        // Epics likewise (their own strike is rollout step 3's partner)
    const int RareOnCommonBasics = 32;        // Rares likewise (signature touches: step 4)
    const int MaxUltUsersTop = 23;            // the most Epic + Legendary heroes sharing one ultimate clip (Ult_Blessing)
    const int MaxUltUsersLegendary = 4;       // the most Legendaries sharing one ultimate clip
    const int MinDistinctClips = 58;          // clips the roster plays in all

    static string Basic(AnimStyle s) => string.Join("|", s.Idle, s.Ready ?? "-", string.Join("+", s.Strike ?? new string[0]), s.Cast, s.Win, s.Block ?? "-", string.Join("+", s.BigHit ?? new string[0]));

    public static void Run(Action<bool, string> check, bool print = false)
    {
        var rows = GameData.Heroes.Select(h => (h, st: AnimStyle.Hd(h.Id), ult: HeroUlts.ClipFor(h.Id))).ToList();
        var common = new HashSet<string>(rows.Where(r => r.h.Rarity == Rarity.Common).Select(r => Basic(r.st)));
        int OnCommon(Rarity r) => rows.Count(x => x.h.Rarity == r && common.Contains(Basic(x.st)));
        int leg = OnCommon(Rarity.Legendary), epic = OnCommon(Rarity.Epic), rare = OnCommon(Rarity.Rare);
        var top = rows.Where(r => (r.h.Rarity == Rarity.Epic || r.h.Rarity == Rarity.Legendary) && r.ult != null).GroupBy(r => r.ult).Select(g => (g.Key, n: g.Count())).OrderByDescending(g => g.n).ToList();
        var legU = rows.Where(r => r.h.Rarity == Rarity.Legendary && r.ult != null).GroupBy(r => r.ult).Select(g => g.Count()).DefaultIfEmpty(0).Max();
        var clips = new HashSet<string>();
        foreach (var r in rows)
            foreach (var c in new[] { r.st.Idle, r.st.Ready, r.st.Cast, r.st.Win, r.st.Block, r.ult }.Concat(r.st.Strike ?? new string[0]).Concat(r.st.BigHit ?? new string[0]))
                if (c != null) clips.Add(c);

        check(leg <= LegendaryOnCommonBasics, $"action sets: Legendaries on a Common's basic set {leg} (ratchet {LegendaryOnCommonBasics}; target 0)");
        check(epic <= EpicOnCommonBasics, $"action sets: Epics on a Common's basic set {epic} (ratchet {EpicOnCommonBasics})");
        check(rare <= RareOnCommonBasics, $"action sets: Rares on a Common's basic set {rare} (ratchet {RareOnCommonBasics}; target: two signature touches each)");
        check(top.Count == 0 || top[0].n <= MaxUltUsersTop, $"action sets: most Epic/Legendary heroes on one ultimate {(top.Count > 0 ? top[0].n : 0)} ({(top.Count > 0 ? top[0].Key : "-")}; ratchet {MaxUltUsersTop}; target 2)");
        check(legU <= MaxUltUsersLegendary, $"action sets: most Legendaries on one ultimate {legU} (ratchet {MaxUltUsersLegendary}; target 1)");
        check(clips.Count >= MinDistinctClips, $"action sets: the roster plays {clips.Count} distinct clips (ratchet {MinDistinctClips}; only grows)");
        check(rows.Where(r => r.h.Rarity >= Rarity.Epic).All(r => r.ult != null), "action sets: every Epic, Legendary and Mythical hero has a signature ultimate");
        if (print)
        {
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                var rs = rows.Where(x => x.h.Rarity == r).ToList(); if (rs.Count == 0) continue;
                Console.WriteLine($"  {r,-10} heroes {rs.Count,3}  distinct sets {rs.Select(x => Basic(x.st) + "|" + x.ult).Distinct().Count(),3}  on a Common's basic set {OnCommon(r),3}");
            }
            foreach (var (k, n) in top.Take(5)) Console.WriteLine($"  ultimate {k}: {n} Epic/Legendary heroes");
        }
    }
}
