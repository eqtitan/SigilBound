// Retention stage R4 (docs/sigilbound/design/RETENTION.md section 3, LIVE_OPS.md 4.1): the Hunt. Tables against the model,
// the start window, 7 of 21 login days, the late understudy, Trail caps and track, Hunt Sigils and Tomes on the featured hero
// only, unused items to essence, a clock set back, and the "hunts" save block.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class HuntTests
{
    static string RepoFile(params string[] rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var p = Path.Combine(new[] { d.FullName }.Concat(rel).ToArray());
            if (File.Exists(p)) return p;
        }
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        // ---- tables: the C# copy against the model (retention-econ.mjs prints these rows) ----
        var mdPath = RepoFile("docs", "sigilbound", "design", "RETENTION_NUMBERS.md");
        string md = mdPath != null ? File.ReadAllText(mdPath).Replace("\r", "") : "";
        var p1 = LiveOps.Sum(Hunts.MusterRewards);
        check(md.Contains("| Hunt phase 1 (days 1-6; day 7 = hero) | 30,000 | 0 | 3 | 3 | 0 | 1 |") && p1.Gold == 30000 && p1.Common == 3 && p1.Mystic == 3 && p1.Tome == 1,
            "hunt: Muster days 1-6 give 30,000 gold, 3 Worn, 3 Mystic, 1 Tome, as RETENTION_NUMBERS.md says");
        var tr = LiveOps.Sum(Hunts.Track.Select(t => t.Reward));
        check(md.Contains("| Hunt phase 2 track (+ 9 Hunt Sigils, 12 Hunt Tomes) | 120,000 | 0 | 5 | 3 | 1 | 0 |") && tr.Gold == 120000 && tr.Common == 5 && tr.Mystic == 3 && tr.Radiant == 1
              && Hunts.Track.Sum(t => t.Sigils) == 9 && Hunts.Track.Sum(t => t.Tomes) == 12 && Hunts.TrackTop == 3000,
            "hunt: the Trail track pays 120,000 gold, 5 Worn, 3 Mystic, 1 Radiant, 9 Hunt Sigils and 12 Hunt Tomes over 3,000 points (decision D3)");
        check(Game.HuntDailyCap == 190 && Hunts.Objectives.Length == 7, "hunt: seven Trail objectives with a daily cap of 190 points in all");
        check(Hunts.Schedule.Count() == 3 && Hunts.Schedule.First().Hero == "zephyrine" && Hunts.Schedule.First().StartDay == 0, "hunt: the schedule is LiveOps' three Hunts, Zephyrine on launch day");

        // ---- a full Hunt: start on launch day, 7 logins, the hero, the Trail ----
        var launch = new DateTime(2027, 3, 1, 9, 0, 0, DateTimeKind.Utc); var clock = launch;
        var g = new Game(seed: 5) { Now = () => clock, Uptime = null };
        g.StartWith("ysolde"); g.EnsureDaily();
        var h1 = Hunts.Schedule.First();
        check(g.EventDay == 0 && g.PhaseOf(h1) == HuntPhase.Open, "hunt: with no launch date set, the first day the save sees is day 0 and Hunt 1 is open");
        int gold0 = g.S.gold;
        var c1 = g.ClaimCalendar();
        check(c1 != null && c1.Hunts.Count == 1 && c1.Hunts[0].reward.Gold == 10000 && g.PhaseOf(h1) == HuntPhase.Muster && g.HuntState(h1.Id).started == "2027-03-01",
            "hunt: the first login claim starts the Hunt and pays Muster day 1 (10,000 gold)");
        check(g.ClaimCalendar() == null && g.HuntLogin().Count == 0, "hunt: one Muster day per UTC day");
        HeroSave zeph = null;
        for (int d = 1; d < 9; d++)
        {
            clock = launch.AddDays(d * 2); // every other day: days logged in, not a streak
            var c = g.ClaimCalendar();
            if (c != null) foreach (var x in c.Hunts) if (x.hero != null) zeph = x.hero;
        }
        var s1 = g.HuntState(h1.Id);
        check(zeph != null && zeph.id == "zephyrine" && zeph.stars == 4 && s1.hero && s1.heroDay == 12 && s1.logins.Count == 7,
            $"hunt: the 7th login day (day 12, logging in every other day) gives Zephyrine at 4 stars (heroDay {s1.heroDay})");
        check(g.PhaseOf(h1) == HuntPhase.Trail && Game.TrailEnd(s1) == 32, "hunt: the Trail opens the day the hero is claimed, for 21 days (to day 32)");
        // "Put in team" on the arrival card (game design FTUE review): a free slot first, else the weakest hero steps out.
        {
            var t = new Game(seed: 31) { Now = () => launch, Uptime = null }; t.StartWith("ysolde");
            var z1 = t.AddHero("zephyrine");
            var out1 = t.PutInTeam(z1, out bool ok1);
            check(ok1 && out1 == null && t.S.team.Contains(z1.uid) && t.S.team.Count == 4, "hunt: Put in team fills a free slot (3 heroes -> 4)");
            var weakest = t.Team.Where(x => x != z1).OrderBy(t.Power).First();
            var z2 = t.AddHero("zephyrine"); z2.level = 30;
            var out2 = t.PutInTeam(z2, out bool ok2);
            check(ok2 && out2 == weakest && t.S.team.Contains(z2.uid) && !t.S.team.Contains(weakest.uid) && t.S.team.Count == 4, "hunt: in a full team, Put in team swaps out the weakest hero");
            t.PutInTeam(z2, out bool ok3);
            check(ok3 && t.S.team.Count(u => u == z2.uid) == 1, "hunt: a hero already in the team stays once");
        }

        // Trail points: caps per objective per day; the hero must be in the team where the objective says so.
        g.HuntPoints(HuntObjective.Win, 50);
        check(s1.points == 0, "hunt: wins without the featured hero in the team earn no Trail points");
        g.S.team[0] = zeph.uid;
        g.HuntPoints(HuntObjective.Win, 50); g.HuntPoints(HuntObjective.Upgrade, 3); g.HuntPoints(HuntObjective.Summon, 30);
        check(s1.points == 40 + 3 + 20 && g.HuntPointsToday(h1) == 63, $"hunt: points stop at each objective's daily cap (40 + 3 + 20, got {s1.points})");
        clock = clock.AddDays(1);
        g.HuntPoints(HuntObjective.Win, 5);
        check(s1.points == 73 && g.HuntPointsToday(h1) == 10, "hunt: the caps start again the next UTC day");
        int sig0 = s1.sigils;
        g.HuntPoints(HuntObjective.DailyAll); g.HuntPoints(HuntObjective.Titan, 3); g.HuntPoints(HuntObjective.Dungeon, 9); g.HuntPoints(HuntObjective.Arena, 5);
        check(s1.points == 73 + 20 + 30 + 45 + 25 && s1.track.Contains(100) && s1.track.Contains(150) == false, $"hunt: the 100-point step paid on reaching it ({s1.points} points)");
        // Push to the top of the track over the following days.
        for (int d = 0; d < 20 && s1.points < Hunts.TrackTop; d++)
        {
            clock = clock.AddDays(1);
            foreach (var o in Hunts.Objectives) g.HuntPoints(o.Id, 100);
        }
        check(s1.track.Count == 12 && s1.sigils == 9 && s1.tomes == 12, $"hunt: the whole track pays 9 Sigils and 12 Hunt Tomes ({s1.track.Count} steps, {s1.sigils}/{s1.tomes})");

        // Hunt Tomes: one skill level each, on the featured hero only.
        var other = g.Team.First(h => h.id != "zephyrine");
        check(!g.CanSkillUpWithHuntTome(other, 0) && g.CanSkillUpWithHuntTome(zeph, 0), "hunt: Hunt Tomes work only on the featured hero");
        int tomes0 = g.S.tomes;
        check(g.SkillUpWithHuntTome(zeph, 0) && zeph.SkillLv(0) == 1 && s1.tomes == 11 && g.S.tomes == tomes0, "hunt: a Hunt Tome gives one skill level and leaves Skill Tomes alone");
        // Hunt Sigils: stand in for fodder heroes on a rank-up.
        zeph.level = GameData.MaxLevelFor(zeph.stars); g.S.gold += 100000;
        check(!g.RankUpWithSigils(other, new List<HeroSave>(), 1), "hunt: Hunt Sigils can't rank up another hero");
        check(!g.RankUpWithSigils(zeph, new List<HeroSave>(), 3), "hunt: a rank-up needs as many Sigils and heroes as the hero's stars (4)");
        check(g.RankUpWithSigils(zeph, new List<HeroSave>(), 4) && zeph.stars == 5 && s1.sigils == 5, "hunt: 4 Sigils take the featured Legendary from 4 to 5 stars");
        zeph.level = GameData.MaxLevelFor(zeph.stars);
        check(g.RankUpWithSigils(zeph, new List<HeroSave>(), 5) && zeph.stars == 6 && s1.sigils == 0, "hunt: 5 more take it to 6 stars (decision D3)");

        // Closing: unused items turn into essence once, and the Hunt never re-opens.
        int ess0 = g.S.essence;
        clock = launch.AddDays(33);
        var outc = g.UpdateHunts();
        check(outc.Count == 1 && outc[0].Essence == 11 * Hunts.TomeEssence && g.S.essence == ess0 + 330 && s1.closed && s1.tomes == 0, "hunt: unused Hunt Tomes turn into 30 essence each when the Trail closes");
        check(g.UpdateHunts().Count == 0 && g.PhaseOf(h1) == HuntPhase.Closed, "hunt: closing pays once");
        clock = launch.AddDays(10);
        check(g.PhaseOf(h1) == HuntPhase.Closed && g.EventDay == 33, "hunt: a clock set back keeps the latest day seen; a closed Hunt stays closed");

        // ---- a late player: started, short of 7 logins -> the understudy ----
        clock = launch; var late = new Game(seed: 6) { Now = () => clock, Uptime = null };
        late.StartWith("ysolde"); late.EnsureDaily();
        clock = launch.AddDays(14); // the last day to start
        check(late.EventDay == 0 && late.PhaseOf(h1) == HuntPhase.Open, "hunt: a save's own day 0 is the first day it saw the Hunts");
        // Re-anchor this save to the shared calendar: launch day 14 days ago.
        late.S.retention.huntClock.launch = "2027-03-01"; late.S.retention.huntClock.seen = "";
        check(late.EventDay == 14 && late.PhaseOf(h1) == HuntPhase.Open && late.StartHunt(h1.Id), "hunt: day 14 is the last day to start");
        for (int d = 0; d < 6; d++) { clock = launch.AddDays(14 + d); late.ClaimCalendar(); }
        check(late.HuntState(h1.Id).logins.Count == 6 && late.PhaseOf(h1) == HuntPhase.Muster, "hunt: 6 login days by day 19");
        clock = launch.AddDays(21);
        int heroesBefore = late.S.heroes.Count;
        var lo = late.UpdateHunts();
        check(lo.Count == 1 && lo[0].Understudy != null && lo[0].Understudy.id == "astrid" && late.S.heroes.Count == heroesBefore + 1 && !late.HuntState(h1.Id).hero,
            "hunt: a Muster that ends short gives the understudy (Astrid), and the Muster rewards stay");
        check(late.UpdateHunts().Count == 0 && late.PhaseOf(h1) == HuntPhase.Closed, "hunt: the understudy is given once");

        // ---- missed: never started by day 14 ----
        clock = launch; var miss = new Game(seed: 7) { Now = () => clock, Uptime = null };
        miss.StartWith("ysolde");
        miss.S.retention.huntClock = new HuntClockSave { launch = "2027-03-01" };
        clock = launch.AddDays(15);
        check(miss.PhaseOf(h1) == HuntPhase.Missed && !miss.StartHunt(h1.Id) && miss.HuntLogin().Count == 0, "hunt: past day 14 an unstarted Hunt is missed and can't start");
        check(miss.PhaseOf(Hunts.Schedule.ElementAt(1)) == HuntPhase.NotOpen && miss.VisibleHunts().Count == 1, "hunt: Hunt 2 isn't open before day 28");

        // ---- save round trip, unknown fields kept, old saves untouched ----
        var json = SaveCodec.ToJson(g.S);
        var back = SaveCodec.FromJson(json);
        var b1 = back.retention.hunts.FirstOrDefault(x => x.id == h1.Id);
        check(b1 != null && b1.closed && b1.hero && b1.heroDay == 12 && b1.logins.Count == 7 && b1.track.Count == 12 && b1.points == s1.points
              && back.retention.huntClock.launch == "2027-03-01" && back.retention.huntClock.seen == "2027-04-03",
            "hunt: the hunts block and the event clock survive a save and load");
        var injected = json.Replace("\"closed\":true", "\"closed\":true,\"futureField\":7");
        check(SaveCodec.ToJson(SaveCodec.FromJson(injected)).Contains("\"futureField\":7"), "hunt: a field a newer build adds to a Hunt entry survives a save");
        var bad = json.Replace("\"heroDay\":12", "\"heroDay\":\"x\"").Replace("\"sigils\":0", "\"sigils\":-5");
        var bb = SaveCodec.FromJson(bad).retention.hunts.First(x => x.id == h1.Id);
        check(bb.sigils == 0 && bb.heroDay == 0, "hunt: malformed values read as safe ones");
        var fresh = new Game(seed: 8) { Now = () => launch, Uptime = null }; fresh.StartWith("ysolde");
        check(!SaveCodec.ToJson(fresh.S).Contains("\"hunts\""), "hunt: a save that never saw a Hunt has no hunts block");

        // ---- the screen's layout at every display shape (the 390-unit menu column, top bar 44, nav 64) ----
        int badLayout = 0; string firstBad = null;
        double W(string txt, int px) => Accessibility.ApproxWidth(txt, px, false);
        string longest = Hunts.Objectives.Select(o => o.Text + " · +" + o.Points).OrderByDescending(x => x.Length).First();
        foreach (var sh in DisplayShapes.Matrix)
        {
            var area = new Box(0, 0, DisplayShapes.ColumnW, sh.UnitsH - 44 - 64);
            var L = HuntLayout.Screen(area, 48);
            var blocks = new List<Box> { L.Header, L.Banner, L.Dates, L.Action, L.MusterLabel, L.MusterLine, L.TrailLabel, L.TrailLine, L.Bar, L.ObjLabel, L.Rules };
            blocks.AddRange(L.Muster); blocks.AddRange(L.Track); blocks.AddRange(L.Objectives);
            bool overlap = false;
            for (int i = 0; i < blocks.Count; i++) for (int j = i + 1; j < blocks.Count; j++) overlap |= blocks[i].Overlaps(blocks[j]);
            bool inside = blocks.All(x => x.X >= 0 && x.XMax <= DisplayShapes.ColumnW + 0.25f);
            bool sizes = L.Muster.All(c => c.W >= HuntLayout.CellMinW - 0.5f) && L.Header.H >= 48 && L.Action.H >= 48;
            // Text is measured inside the painted frames the client draws (card_small at UiLayout.CardFrameK; the banner's card).
            var small = new UiLayout.Border9(64, 64, 64, 64);
            var mIn = HuntLayout.Inner(L.Muster[0], small); var oIn = HuntLayout.Inner(L.Objectives[0], small); var tIn = HuntLayout.Inner(L.Track[0], small);
            var bIn = UiLayout.FrameContent(L.Banner, new UiLayout.Border9(76, 76, 76, 76));
            var (tb, cb) = HuntLayout.ObjectiveRow(oIn); var (pb, rb, sb) = HuntLayout.TrackRow(tIn);
            float hookW = bIn.W - bIn.H * 0.75f - 10;
            bool text = W(longest, 12) <= tb.W * 2 && oIn.H >= 30 && tIn.H >= 30 && W("40/40 today", 12) <= cb.W && W("Done today", 12) * 1.15 + 18 <= cb.W && W("3,000", 13) <= pb.W && W("Earned", 12) + 18 <= sb.W
                        && W("20,000 gold, 5 Worn Shards", 12) <= rb.W * 2 && W("Day 7", 12) <= mIn.W && W("Done", 12) + 16 <= mIn.W && W("20k", 12) + 16 <= mIn.W
                        && W("2,400 points", 15) <= L.Track[0].W - 34 - 22 && W("60,000 gold, 2 Hunt Tomes · 2,400 more points", 12) <= L.Track[0].W - 34 - 22 // Ui.LockedCard's title and reason lines
                        && Hunts.Schedule.All(h => W(Hunts.Hook(h.Id, "Zephyrine"), 12) <= hookW * 3) && W(Hunts.MusterLine("Zephyrine"), 12) <= (L.MusterLine.W - 2 * HuntLayout.PlateInset) * 2 && W(Hunts.TrailLine("Zephyrine"), 12) <= (L.TrailLine.W - 2 * HuntLayout.PlateInset) * 2 && W("Start by 19 Dec · Muster ends 25 Dec · then a 21-day Trail, ending by 15 Jan", 13) <= (L.Dates.W - 2 * HuntLayout.PlateInset) * 2 && W("Muster done · the Trail ends 31 Dec, 21 days after Zephyrine joined", 13) <= (L.Dates.W - 2 * HuntLayout.PlateInset) * 2 && W("Trail · 3,000/3,000 points · today 190/190", 14) <= L.TrailLabel.W - 2 * HuntLayout.PlateInset && L.MusterLine.H >= 2 * 15 && bIn.H - 42 >= 3 * 15 && W("Legendary · Shadow · Support", 12) <= hookW;
            if (overlap || !inside || !sizes || !text) { badLayout++; firstBad ??= $"{sh.Name}: overlap={overlap} inside={inside} sizes={sizes} text={text}"; }
        }
        check(badLayout == 0, $"hunt layout: at all {DisplayShapes.Matrix.Length} shapes the blocks don't overlap, stay in the column, Muster cells keep {HuntLayout.CellMinW} units, buttons 48 and 12-unit text fits inside the painted frames{(firstBad != null ? "; first bad: " + firstBad : "")}");
    }
}
