// Live ops stage LO1 (docs/sigilbound/design/LIVE_OPS.md 4.6 and 7): the login campaigns through the calendar claim, the Events
// hub's list, the tester preview day, the owner-approved story text (verbatim, no canon slips), the "events" save block and the
// hub's layout at every display shape.
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;

static class EventTests
{
    public static void Run(Action<bool, string> check)
    {
        var S = LiveOps.Schedule;
        LiveEvent Ev(string id) => S.First(e => e.Id == id);

        // ---- the approved text (story-lo1-text.md, owner GO 2026-12-05) ----
        check(Ev("founders-week").Name == "The Lamplighting" && Ev("lantern-festival").Name == "The Night of Lamps" && Ev("seasons-close").Name == "The Turning"
              && Ev("renown-rally-1").Name == "The Ringing · Renown Rally" && Ev("bossrush-1").Name == "The Echo Gauntlet" && Ev("rift-1").Name == "The Gale Breach"
              && Ev("titan-season-1").Name == "Season of Ash" && Ev("titan-season-2").Name == "Season of Stone" && Ev("titan-season-3").Name == "Season of the Molten Heart"
              && Ev("chronicle-1").Name == "The Hunter's Chronicle",
            "events: the owner-approved names (The Lamplighting, The Night of Lamps, The Turning, The Ringing, The Echo Gauntlet, the Breaches, the three Titan seasons, The Hunter's Chronicle)");
        check(Ev("hunt-1-zephyrine").Hook == "The Gale shard's spirit has been seen riding the storms over Stormcrown." && Ev("hunt-2-nocturne").Hook == "Something hunts the hunters after dark."
              && Ev("hunt-3-aelira").Hook == "The drowned queen has been seen walking up out of the Sunken Cathedral." && Hunts.Hook("hunt-1-zephyrine", "Zephyrine") == Ev("hunt-1-zephyrine").Hook,
            "events: the Hunt hooks are the approved lines, and the Hunt screen reads them from the table");
        var banned = new[] { "Founders", "bearer", "Bearer", "witch", "tear in the map", "Gale passes", " him ", " kin", "Rift", "slay", "Ember" };
        var hits = S.SelectMany(e => banned.Where(b => (e.Name + " " + e.Hook + " ").Contains(b)).Select(b => $"{e.Id}: {b}")).ToList();
        check(hits.Count == 0, "events: no canon slips in names or hooks (players aren't bearers; the Titan is \"it\"; no meta words, no new Ember names)" + (hits.Count > 0 ? ": " + string.Join(", ", hits) : ""));
        check(LiveOps.Playable.SequenceEqual(new[] { EventKind.Hunt, EventKind.LoginCampaign }), "events: LO1 runs Hunts and login campaigns only; the hub lists nothing it can't play");

        // ---- login campaigns through the calendar claim ----
        var day0 = new DateTime(2027, 3, 1, 10, 0, 0, DateTimeKind.Utc); var clock = day0;
        var g = new Game(seed: 21) { Now = () => clock, Uptime = null };
        g.StartWith("ysolde");
        var lamp = Ev("founders-week");
        int gold0 = g.S.gold;
        var c1 = g.ClaimCalendar();
        check(c1 != null && c1.Events.Count == 1 && c1.Events[0].ev.Id == "founders-week" && c1.Events[0].claim == 1 && c1.Events[0].reward.Gold == 10000,
            "events: day 0's login claim pays The Lamplighting's first reward (10,000 gold)");
        check(g.EventLogin().Count == 0 && g.CampaignClaims(lamp) == 1, "events: one campaign claim per UTC day");
        var got = new List<Reward> { c1.Events[0].reward };
        for (int d = 2; d <= 13; d += 2) { clock = day0.AddDays(d); var c = g.ClaimCalendar(); if (c != null) got.AddRange(c.Events.Where(x => x.ev.Id == "founders-week").Select(x => x.reward)); }
        var tot = LiveOps.Sum(got);
        check(g.CampaignDone(lamp) && got.Count == 7 && tot.Gold == 25000 && tot.Common == 5 && tot.Mystic == 3 && tot.Tome == 1 && tot.Radiant == 2,
            $"events: seven logins in the first two weeks (every other day) pay the whole Lamplighting: 25,000 gold, 5 Worn, 3 Mystic, 1 Tome, 2 Radiant ({got.Count} claims)");
        clock = day0.AddDays(16);
        var after = g.ClaimCalendar();
        check(after != null && after.Events.Count == 0, "events: past its window (day 13) The Lamplighting pays nothing");
        clock = day0.AddDays(42); var c42 = g.ClaimCalendar();
        check(c42 != null && c42.Events.Any(x => x.ev.Id == "lantern-festival" && x.claim == 1), "events: The Night of Lamps opens on day 42");

        // ---- the hub ----
        var h0 = new Game(seed: 22) { Now = () => day0, Uptime = null }; h0.StartWith("ysolde");
        var hub0 = h0.HubEvents().Select(e => e.Id).ToList();
        check(hub0.Contains("hunt-1-zephyrine") && hub0.Contains("founders-week") && hub0.Count == 2, $"events: on launch day the hub shows Hunt 1 and The Lamplighting ({string.Join(", ", hub0)})");
        check(h0.SetEventPreviewDay(42) && h0.EventDay == 42 && h0.HubEvents().Any(e => e.Id == "lantern-festival") && !h0.HubEvents().Any(e => e.Kind == EventKind.RateUp || e.Kind == EventKind.TitanSeason),
            "events: the tester preview day jumps to day 42 (The Night of Lamps shows; rate-ups and Titan seasons don't until their stages)");
        check(!h0.SetEventPreviewDay(-1) && h0.SetEventPreviewDay(0) && h0.EventDay == 0, "events: the preview day goes back to day 0, never below");

        // ---- save ----
        var json = SaveCodec.ToJson(g.S); var back = SaveCodec.FromJson(json);
        var e0 = back.retention.events.FirstOrDefault(x => x.id == "founders-week");
        check(e0 != null && e0.claims.Count == 7 && back.retention.events.Any(x => x.id == "lantern-festival"), "events: the events block survives a save and load");
        check(SaveCodec.ToJson(SaveCodec.FromJson(json.Replace("\"id\":\"founders-week\"", "\"id\":\"founders-week\",\"zz\":3"))).Contains("\"zz\":3"), "events: a field a newer build adds to an event entry survives a save");
        var fresh = new Game(seed: 23) { Now = () => day0, Uptime = null }; fresh.StartWith("ysolde");
        check(!SaveCodec.ToJson(fresh.S).Contains("\"events\""), "events: a save that never claimed a campaign has no events block");

        // ---- the hub's layout at every display shape ----
        int bad = 0; string first = null;
        double W(string txt, int px) => Accessibility.ApproxWidth(txt, px, false);
        string longestHook = S.Where(e => LiveOps.Playable.Contains(e.Kind)).Select(e => e.Hook).OrderByDescending(x => x.Length).First();
        foreach (var sh in DisplayShapes.Matrix)
        {
            var L = EventsLayout.Screen(new Box(0, 0, DisplayShapes.ColumnW, sh.UnitsH - 44 - 64), 48, 4);
            var blocks = new List<Box> { L.Header, L.Preview }; blocks.AddRange(L.Cards);
            bool overlap = false;
            for (int i = 0; i < blocks.Count; i++) for (int j = i + 1; j < blocks.Count; j++) overlap |= blocks[i].Overlaps(blocks[j]);
            var inner = UiLayout.FrameContent(L.Cards[0], new UiLayout.Border9(76, 76, 76, 76));
            var (title, hook, info, go) = EventsLayout.Card(inner, 48);
            bool ok = !overlap && blocks.All(x => x.X >= 0 && x.XMax <= DisplayShapes.ColumnW + 0.25f) && go.H >= 48 && go.Inside(inner)
                      && W(longestHook, 12) <= hook.W * 3 && hook.H >= 3 * 15 && W("The Ringing · Renown Rally", 16) <= title.W && W("Ends 14 Mar · 5/7 logins", 12) <= info.W;
            if (!ok) { bad++; first ??= $"{sh.Name}: overlap={overlap}"; }
        }
        check(bad == 0, $"events hub layout: at all {DisplayShapes.Matrix.Length} shapes the cards don't overlap, Open is 48 units and the approved hooks fit in three lines{(first != null ? "; first bad: " + first : "")}");
    }
}
