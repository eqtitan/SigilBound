// Live ops (docs/sigilbound/design/LIVE_OPS.md): the baked event table is valid and inside its budget, nothing runs before a
// launch date, a clock set back never re-opens an event, a rate-up never changes the rarity odds, and the disclosed odds are
// GameData's own numbers.
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;

static class LiveOpsTests
{
    public static void Run(Action<bool, string> check)
    {
        var s = LiveOps.Schedule;
        var errors = LiveOps.Validate(s);
        check(errors.Count == 0, "liveops: the 12-week schedule is valid" + (errors.Count > 0 ? ": " + string.Join("; ", errors.Take(6)) : ""));
        check(s.Count(x => x.Kind == EventKind.Hunt) == 3 && s.Count(x => x.Kind == EventKind.RateUp) == 3 && s.Count(x => x.Kind == EventKind.TitanSeason) == 3
              && s.Count(x => x.Kind == EventKind.BossRush) == 3 && s.Count(x => x.Kind == EventKind.ThemeWeek) == 12, "liveops: 3 Hunts, 3 rate-ups, 3 Titan seasons, 3 Boss Rushes, 12 theme weeks");
        check(s.Where(x => x.Kind != EventKind.Hunt).All(x => x.InBudget) && s.Where(x => x.Kind == EventKind.Hunt).All(x => !x.InBudget), "liveops: only Hunts sit outside the budget (RETENTION counts them)");

        // The validator catches what it should (a guard on the guard).
        var bad = s.ToList();
        bad.Add(new LiveEvent { Id = "rateup-seraphine", Kind = EventKind.RateUp, Name = "x", Hook = "x", StartDay = 20, Days = 14, Hero = "seraphine", Music = "" });
        bad.Add(new LiveEvent { Id = "greedy", Kind = EventKind.LoginCampaign, Name = "x", Hook = "x", StartDay = 30, Days = 7, Music = "music_event_festival", Claims = new[] { new Reward { Mystic = 30 } } });
        bad.Add(new LiveEvent { Id = "seeds", Kind = EventKind.Chronicle, Name = "x", Hook = "x", StartDay = 1, Days = 7, Music = "nope", Single = new Reward { Seed = 1 } });
        var be = LiveOps.Validate(bad);
        check(be.Any(e => e.Contains("overlaps")) && be.Any(e => e.Contains("milestone")), "liveops: an overlapping rate-up on a calendar hero is refused");
        check(be.Any(e => e.Contains("Mystic") && e.Contains("over the cap")), "liveops: a reward over the 28-day budget is refused");
        check(be.Any(e => e.Contains("Seeds")) && be.Any(e => e.Contains("music cue")), "liveops: Mythical Seeds and unknown music cues are refused");
        var hunts = s.Where(x => x.Kind == EventKind.Hunt).ToList();
        var closeHunt = s.ToList(); closeHunt.Add(new LiveEvent { Id = "hunt-9-vaelith", Kind = EventKind.Hunt, Name = "x", Hook = "x", StartDay = 10, Days = 42, Hero = "vaelith", Understudy = "astrid", Music = "music_event_hunt", InBudget = false });
        check(LiveOps.Validate(closeHunt).Any(e => e.Contains("28 days apart") || e.Contains("understudy")), "liveops: Hunts closer than 28 days, or with a wrong-element understudy, are refused");

        // Time: nothing before a launch date or before launch day; a clock set back keeps the latest day seen.
        check(LiveOps.LaunchDate != null || LiveOps.Active(DateTime.UtcNow, DateTime.MinValue).Count == 0, "liveops: no launch date means no event is ever active");
        var launch = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc); // a Monday
        check(LiveOps.Active(launch.AddHours(-1), DateTime.MinValue, launch).Count == 0, "liveops: nothing is active the day before launch");
        var d0 = LiveOps.Active(launch.AddHours(3), DateTime.MinValue, launch).Select(x => x.Id).ToList();
        check(d0.Contains("founders-week") && d0.Contains("hunt-1-zephyrine") && d0.Contains("theme-week-1"), "liveops: launch day opens Founders' Week, Hunt 1 and the first theme week");
        check(LiveOps.DayOf(launch, launch.AddDays(13).AddHours(23.9), DateTime.MinValue) == 13 && LiveOps.DayOf(launch, launch.AddDays(14), DateTime.MinValue) == 14, "liveops: days turn at 00:00 UTC");
        var closed = launch.AddDays(20);
        var back = LiveOps.Active(launch.AddDays(5), closed, launch);
        check(!back.Any(x => x.Id == "founders-week") && back.Any(x => x.Id == "theme-week-3"), "liveops: a clock set back does not re-open a closed event");
        check(LiveOps.DateText(LiveOps.EndDate(hunts[0], launch)) == "11 Apr", $"liveops: dates show as plain dates ({LiveOps.DateText(LiveOps.EndDate(hunts[0], launch))})");
        bool everyDay = Enumerable.Range(0, LiveOps.HorizonDays).All(d => LiveOps.ActiveOn(d).Any(x => x.Kind != EventKind.ThemeWeek) || LiveOps.ActiveOn(d).Any());
        check(everyDay && Enumerable.Range(0, LiveOps.HorizonDays).All(d => LiveOps.ActiveOn(d).Any(x => x.Kind == EventKind.Hunt)), "liveops: a Hunt is open on every day of the 12 weeks");

        // Tiers: the best tier pays once.
        var boss = s.First(x => x.Kind == EventKind.BossRush);
        check(LiveOps.TierFor(boss, 2) == -1 && LiveOps.TierFor(boss, 3) == 0 && LiveOps.TierFor(boss, 11) == 2 && LiveOps.TierFor(boss, 99) == 3, "liveops: Boss Rush pays by bosses beaten (3/6/9/12)");
        var season = s.First(x => x.Kind == EventKind.TitanSeason);
        check(season.TierAt.SequenceEqual(GameData.TitanTiers.Select(t => t.Dmg)), "liveops: Titan seasons use the Titan's own damage tiers");

        // Rate-up: exactly FeaturedShare of Legendaries, rarity odds untouched.
        var pool = Game.SummonPool(Rarity.Legendary);
        var rng = new Random(7); int feat = 0, n = 20000; var others = new HashSet<string>();
        for (int i = 0; i < n; i++) { var h = LiveOps.PickLegendary(pool, "vaelith", rng.NextDouble(), rng.NextDouble()); if (h.Id == "vaelith") feat++; else others.Add(h.Id); }
        double share = feat / (double)n;
        check(Math.Abs(share - LiveOps.FeaturedShare) < 0.015, $"liveops: the featured hero is {LiveOps.FeaturedShare:P0} of Legendaries ({share:P1})");
        check(others.Count == pool.Count - 1, $"liveops: every other Legendary can still come up ({others.Count} of {pool.Count - 1})");
        check(LiveOps.PickLegendary(pool, null, 0.0, 0.0) == pool[0] && LiveOps.PickLegendary(pool, "nobody", 0.0, 0.999) == pool[pool.Count - 1], "liveops: no rate-up means an even pick");

        // Disclosure: GameData's numbers, adding to 100%, with the featured share and the pity.
        foreach (var sh in new[] { GameData.Shard.Common, GameData.Shard.Mystic, GameData.Shard.Radiant })
            check(Math.Abs(GameData.ShardRates(sh).Sum() - 100) < 1e-9, $"liveops: {sh} odds add up to 100%");
        var m = LiveOps.RatesText(GameData.Shard.Mystic, "vaelith");
        check(m.Contains("Rare: 82.5%") && m.Contains("Epic: 15%") && m.Any(l => l.StartsWith("Legendary: 2.5% (") && l.Contains(": 1.25%)")) && m.Any(l => l.Contains("within 60 summons")),
            "liveops: the Mystic odds text shows 82.5 / 15 / 2.5% (featured 1.25%) and pity 60: " + string.Join(" | ", m));
        var c = LiveOps.RatesText(GameData.Shard.Common);
        check(c.Count == 3 && !c.Any(l => l.Contains("guaranteed")), "liveops: Worn odds list three rarities and no pity");
    }
}
