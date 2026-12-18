// Retention stage R2 (PLAN step 156, docs/sigilbound/design/RETENTION.md sections 2, 4a, 6.2, 6.4 and 7): the login
// calendar with milestone heroes, Renown with its sources, caps and level rewards, the "calendar" and "renown" blocks of
// the "retention" save key, the migration of older saves (the real-build fixture of #74 included), and the two screens'
// layout at every display shape.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static partial class RetentionTests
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
    // One row of RETENTION_NUMBERS.md's reward table as numbers (gold, essence, worn, mystic, radiant, tome).
    static double[] NumbersRow(string md, string label)
    {
        var line = md.Split('\n').FirstOrDefault(l => l.StartsWith("| " + label + " |", StringComparison.Ordinal));
        if (line == null) return null;
        return line.Split('|').Skip(2).Where(c => c.Trim().Length > 0).Select(c => double.Parse(c.Trim().Replace(",", ""), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    }
    static double[] Totals(IEnumerable<Reward> rs) { var a = new double[6]; foreach (var r in rs.Where(x => x != null)) { a[0] += r.Gold; a[1] += r.Essence; a[2] += r.Common; a[3] += r.Mystic; a[4] += r.Radiant; a[5] += r.Tome; } return a; }

    static void CalendarRenown(Action<bool, string> check)
    {
        // ---- tables: the C# copy against the model's output (change retention-econ.mjs and this together) ----
        var mdPath = RepoFile("docs", "sigilbound", "design", "RETENTION_NUMBERS.md");
        string md = mdPath != null ? File.ReadAllText(mdPath).Replace("\r", "") : "";
        var page = Totals(Calendar.Page); var pageMd = NumbersRow(md, "Login calendar page (30 days, no hero)");
        check(Calendar.Page.Length == 30 && pageMd != null && page.SequenceEqual(pageMd) && page[0] == 66000 && page[2] == 20 && page[3] == 12 && page[4] == 5 && page[5] == 2,
            $"calendar: a 30-day page gives 66,000 gold, 20 Worn, 12 Mystic, 5 Radiant, 2 Tomes, as RETENTION_NUMBERS.md says ({string.Join("/", page)})");
        var ren = Totals(Enumerable.Range(1, 100).Select(Renown.RewardAt)); var renMd = NumbersRow(md, "Renown rewards, levels 5-100");
        check(renMd != null && ren.SequenceEqual(renMd) && ren[0] == 140000 && ren[2] == 10 && ren[3] == 26 && ren[4] == 8 && ren[5] == 20,
            $"renown: levels 5-100 give 140,000 gold, 10 Worn, 26 Mystic, 8 Radiant, 20 Tomes, as RETENTION_NUMBERS.md says ({string.Join("/", ren)})");
        check(md.Contains("| 10 | 2,475 |") && md.Contains("| 100 | 138,600 |") && Renown.TotalFor(10) == 2475 && Renown.TotalFor(100) == 138600 && Renown.ToNext(1) == 175,
            "renown: 150 + 25 x level to the next level (level 10 at 2,475 total, level 100 at 138,600, as the model)");
        bool lvOk = true; for (int k = 1; k <= 150; k++) lvOk &= Renown.LevelOf(Renown.TotalFor(k)) == k && Renown.LevelOf(Renown.TotalFor(k) - 1) == Math.Max(1, k - 1);
        check(lvOk && Renown.LevelOf(0) == 1, "renown: the level from total Renown matches the table at every level to 150");
        check(Renown.RewardAt(4) == null && Renown.RewardAt(7) == null && Renown.RewardAt(105).Mystic == 2 && Renown.RewardAt(105).Tome == 1 && Renown.RewardAt(250).Tome == 1 && Renown.RewardAt(100).Radiant == 3,
            "renown: a reward every 5 levels; past 100, 2 Mystic and 1 Tome forever");
        check(Calendar.Milestones.Select(m => m.Day).SequenceEqual(new[] { 7, 30, 60, 90, 120 }) && Calendar.Milestones.Select(m => m.Hero).SequenceEqual(new[] { "selene", "lucan", "seraphine", "ulfgar", "azura" })
              && Calendar.Milestones.All(m => GameData.Hero(m.Hero) != null) && GameData.Hero("seraphine").Rarity == Rarity.Legendary && GameData.Hero("selene").Rarity == Rarity.Epic,
            "calendar: milestone heroes Selene (7), Lucan (30), Seraphine (60), Ulfgar (90), Azura (120) exist in the roster (decision D1)");
        check(Calendar.CellReward(1).Gold == 3000 && Calendar.CellReward(7).Radiant == 1 && Calendar.CellReward(29).Tome == 1 && Calendar.CellReward(29).Gold == 10000
              && Calendar.CellReward(30).Radiant == 1 && Calendar.CellReward(31).Gold == 3000 && Calendar.CellReward(150).Tome == 1 && Calendar.PageOf(30) == 0 && Calendar.PageOf(31) == 1,
            "calendar: every page repeats the same 30 cells forever (day 31 is day 1 again)");

        // ---- claims: days logged in, not a streak; milestone heroes on their days ----
        var day0 = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc); var clock = day0;
        long up = 60_000; const long DayMs = 86_400_000L; // device uptime in one boot (Core/LoginGuard.cs): real time passing
        var g = new Game(seed: 11) { Now = () => clock, Uptime = () => ("b1", up) };
        g.StartWith("ysolde"); g.EnsureDaily();
        int heroes0 = g.S.heroes.Count, gold0 = g.S.gold;
        check(g.MigrateRetention().Count == 0 && g.RenownXp == 0 && g.CalendarNextMilestone.Hero == "selene" && g.DaysUntil(g.CalendarNextMilestone) == 6,
            "calendar: a new player starts at day 1 with Selene \"in 6 days\" and no Renown");
        var c1 = g.ClaimCalendar();
        check(c1 != null && c1.Day == 1 && c1.Reward.Gold == 3000 && g.S.gold == gold0 + 3000 + c1.Hunts.Sum(x => x.reward.Gold) + c1.Events.Sum(x => x.reward.Gold) && c1.Hunts.Count == 1 && g.ClaimCalendar() == null && g.ClaimLogin() == null && g.RenownXp == Renown.Login && g.DaysUntil(g.CalendarNextMilestone) == 6,
            "calendar: day 1 pays 3,000 gold and 10 Renown once a day (plus Hunt 1's Muster day and The Lamplighting, stages R4 and LO1); Selene is still 6 days away");
        clock = clock.AddDays(4); up += 4 * DayMs; // missed three days: nothing resets
        var c2 = g.ClaimCalendar();
        check(c2.Day == 2 && c2.Reward.Common == 3, "calendar: after missing days the next claim is day 2 (days logged in, never a streak)");
        clock = clock.AddDays(-2);
        check(!g.LoginAvailable && g.ClaimCalendar() == null, "calendar: a clock moved back to an earlier date in the same session can't claim again");
        clock = clock.AddDays(2);
        check(!g.LoginAvailable, "calendar: back on the day already claimed, nothing more");
        for (int d = 3; d <= 6; d++) { clock = clock.AddDays(1); up += DayMs; g.ClaimCalendar(); }
        clock = clock.AddDays(1); up += DayMs;
        int seleneBefore = g.S.heroes.Count(h => h.id == "selene"); g.AddHero("selene"); // a summoned Selene doesn't stop the milestone
        int goldBefore = g.S.gold;
        var c7 = g.ClaimCalendar();
        check(c7.Day == 7 && c7.Hero != null && c7.Hero.id == "selene" && c7.Hero.stars == GameData.NaturalStars(Rarity.Epic) && g.S.heroes.Count(h => h.id == "selene") == seleneBefore + 2 && g.S.gold == goldBefore
              && c7.Reward.Gold == 0 && c7.Reward.Radiant == 0 && g.S.retention.calendar.milestones.SequenceEqual(new[] { "selene" }),
            "calendar: day 7 gives Selene at her natural stars instead of the cell's Radiant Shard, even to a player who already owns her");
        check(g.CalendarNextMilestone.Hero == "lucan" && g.DaysUntil(g.CalendarNextMilestone) == 23, "calendar: then Lucan shows \"in 23 days\"");
        for (int d = 8; d <= 30; d++) { clock = clock.AddDays(1); up += DayMs; g.ClaimCalendar(); }
        check(g.S.loginDay == 30 && g.S.heroes.Any(h => h.id == "lucan") && g.S.retention.calendar.milestones.SequenceEqual(new[] { "selene", "lucan" }) && g.RenownXp == 30 * Renown.Login,
            "calendar: day 30 gives Lucan; 30 claims give 300 Renown");
        clock = clock.AddDays(1); up += DayMs;
        var c31 = g.ClaimCalendar();
        check(c31.Day == 31 && c31.Reward.Gold == 3000 && g.CalendarShownDay == 31 && Calendar.PageOf(g.CalendarShownDay) == 1 && g.CalendarNextMilestone.Hero == "seraphine",
            "calendar: day 31 starts page 2 with day 1's reward; Seraphine (day 60) is next");
        var back = Reload(g, clock);
        check(back.S.retention.calendar.milestones.SequenceEqual(new[] { "selene", "lucan" }) && back.S.loginDay == 31 && !back.LoginAvailable && back.RenownXp == g.RenownXp && back.MigrateRetention().Count == 0,
            "calendar: milestones, the day and Renown survive a save and load, and nothing is granted again");
        // A milestone day can never pay twice, even if its record is lost and the day comes round on a later page.
        var gg = new Game(seed: 3) { Now = () => clock }; gg.StartWith("ysolde"); gg.MigrateRetention(); gg.S.loginDay = 6; gg.S.retention.calendar.milestones.Add("selene");
        int sel = gg.S.heroes.Count(h => h.id == "selene"); var again = gg.ClaimCalendar();
        check(again.Day == 7 && again.Hero == null && gg.S.heroes.Count(h => h.id == "selene") == sel, "calendar: a milestone already granted is not granted again");

        LoginClock(check); // the calendar's clock rules (LoginGuardTests.cs)
        GateLayout(check); // stage 13 gate layout fixes (StageGateUiTests.cs)

        // ---- Renown: sources and caps ----
        var r = new Game(seed: 21) { Now = () => day0 }; r.StartWith("ysolde"); r.EnsureDaily(); r.MigrateRetention();
        for (int i = 0; i < 40; i++) r.BumpQuest("win");
        check(r.RenownXp == Renown.WinCapPerDay * Renown.Win && r.S.retention.renown.winsToday == 30, "renown: battle wins pay 2 each, at most 30 wins a day (60)");
        var r2 = Reload(r, day0.AddDays(1)); r2.BumpQuest("win");
        check(r2.RenownXp == 62 && r2.S.retention.renown.winsToday == 1 && r2.S.retention.renown.winsDay == "2026-12-03", "renown: the win cap starts again the next UTC day (and survives a reload)");
        int x0 = r.RenownXp;
        r.ClaimQuest("win"); r.S.daily.cSummon = r.S.daily.cUpgrade = r.S.daily.cTitan = true; r.ClaimQuest("all");
        check(r.RenownXp == x0 + Renown.DailyQuest + Renown.DailyAll, "renown: a daily quest pays 10 and \"finish all\" 20");
        x0 = r.RenownXp; r.CompleteStage(0); r.CompleteStage(0);
        check(r.RenownXp == x0 + Renown.FirstClear, "renown: a first clear pays 15, a replay nothing more (today's 30 paid wins are used up)");
        r.S.cleared = 5; x0 = r.RenownXp; r.CompleteStage(5);
        check(r.RenownXp == x0 + Renown.FirstClearBoss && r.S.cleared == 6, "renown: a boss first clear pays 40");
        x0 = r.RenownXp; r.CompleteHard(0); r.CompleteHard(0);
        check(r.RenownXp == x0 + Renown.HardClear, "renown: a Hard first clear pays 20 (a Hard replay nothing more)");
        x0 = r.RenownXp; r.S.wins = Math.Max(r.S.wins, 10);
        check(r.ClaimAch("win10") != null && r.RenownXp == x0 + Renown.Achievement, "renown: an achievement claim pays 50");
        var wq = r.EnsurePeriods(); r.S.cleared = 0;
        for (int i = 0; i < 50; i++) r.BumpPeriod(PeriodCounter.Win);
        x0 = r.RenownXp; r.ClaimPeriod("w_win50");
        foreach (var q in Retention.Weekly) if (q.Counter != PeriodCounter.All && r.PeriodUnlocked(q) && !wq.weekly.claimed.Contains(q.Id)) wq.weekly.claimed.Add(q.Id);
        int x1 = r.RenownXp; r.ClaimPeriod("w_all");
        for (int i = 0; i < 200; i++) r.BumpPeriod(PeriodCounter.Win);
        int x2 = r.RenownXp; r.ClaimPeriod("m_win200");
        foreach (var q in Retention.Monthly) if (q.Counter != PeriodCounter.All && r.PeriodUnlocked(q) && !wq.monthly.claimed.Contains(q.Id)) wq.monthly.claimed.Add(q.Id);
        int x3 = r.RenownXp; r.ClaimPeriod("m_all");
        check(x1 - x0 == Renown.WeeklyQuest && r.PeriodClaimed(Retention.Find("w_all")) && x2 - x1 == Renown.WeeklyAll && x3 - x2 == Renown.MonthlyQuest && r.RenownXp - x3 == Renown.MonthlyAll,
            "renown: weekly quests pay 25 (finish all 50), monthly 60 (finish all 120)");

        // ---- Renown: level rewards ----
        var lv = new Game(seed: 4) { Now = () => day0 }; lv.StartWith("ysolde"); lv.MigrateRetention();
        lv.AddRenown((int)Renown.TotalFor(5) - 1);
        check(lv.RenownLevel == 4 && lv.RenownReadyCount == 0 && lv.ClaimRenown(5) == null, "renown: level 4 has nothing to claim");
        lv.AddRenown(1); int worn0 = lv.S.shardCommon;
        check(lv.RenownLevel == 5 && lv.RenownReadyCount == 1 && lv.RenownReady(5) && lv.ClaimRenown(5) != null && lv.S.shardCommon == worn0 + 5 && lv.ClaimRenown(5) == null && lv.RenownReadyCount == 0 && lv.RenownClaimed(5),
            "renown: level 5 pays 5 Worn Shards once");
        lv.AddRenown((int)(Renown.TotalFor(20) - Renown.TotalFor(5)));
        var (have, need) = lv.RenownProgress;
        check(lv.RenownLevel == 20 && lv.RenownReadyCount == 3 && have == 0 && need == Renown.ToNext(20) && !lv.RenownReady(25) && lv.RenownStripTop == 100,
            "renown: at level 20 the 10, 15 and 20 rewards wait; the bar shows 0 of 475 to level 21");

        // ---- save: the calendar and renown blocks ----
        lv.ClaimRenown(15); lv.BumpQuest("win");
        var lb = Reload(lv, day0);
        check(lb.RenownXp == lv.RenownXp && lb.RenownClaimed(5) && lb.RenownClaimed(15) && !lb.RenownClaimed(10) && lb.S.retention.renown.winsToday == 1 && lb.S.retention.calendar != null,
            "renown: xp, claimed levels and today's win count survive a save and load");
        var bad = Json.Parse(SaveCodec.ToJson(lv.S)) as Dictionary<string, object>;
        var bret = (Dictionary<string, object>)bad["retention"];
        bret["renown"] = Json.Parse("{\"xp\":\"x\",\"claimed\":[5,5,7,\"a\",10,-5],\"winsToday\":99,\"future\":1}");
        bret["calendar"] = Json.Parse("{\"milestones\":[\"selene\",\"selene\",3,\"newhero\"],\"page\":2}");
        string badJson = Json.Write(bad);
        var bs = SaveCodec.FromJson(badJson);
        check(bs.retention.renown.xp == 0 && bs.retention.renown.claimed.SequenceEqual(new[] { 5, 10 }) && bs.retention.renown.winsToday == Renown.WinCapPerDay && bs.retention.calendar.milestones.SequenceEqual(new[] { "selene", "newhero" }),
            "renown/calendar: malformed values read as safe ones (bad xp 0, odd or repeated levels dropped, win count capped, repeated heroes once)");
        string reBad = SaveCodec.ToJson(bs);
        check(reBad.Contains("\"future\":1") && reBad.Contains("\"page\":2") && reBad.Contains("\"newhero\""), "renown/calendar: fields and hero ids a newer build added are kept");

        // ---- migration (RETENTION.md section 7; decision D2) ----
        // An old save (no "retention" key) at login day 40: Renown from what it proves, Selene and Lucan granted once.
        var old = new Game(seed: 6) { Now = () => day0 }; old.StartWith("ysolde");
        old.S.loginDay = 40; old.S.loginLast = "2026-12-01"; old.S.cleared = 30; old.S.hardCleared = 6; old.S.ach.AddRange(new[] { "win10", "ch1", "heroes10" });
        string oldJson = SaveCodec.ToJson(old.S);
        int expect = 25 * Renown.FirstClear + 5 * Renown.FirstClearBoss + 6 * Renown.HardClear + 3 * Renown.Achievement + 40 * Renown.Login;
        var m = new Game(SaveCodec.FromJson(oldJson), 1) { Now = () => day0 };
        int h0 = m.S.heroes.Count;
        var got = m.MigrateRetention();
        check(!oldJson.Contains("\"retention\"") && got.Select(h => h.id).SequenceEqual(new[] { "selene", "lucan" }) && m.S.heroes.Count == h0 + 2 && m.RenownXp == expect && expect == 1245,
            $"migration: a day-40 save gets Selene and Lucan once and {expect} Renown from its stages, Hard stages, achievements and login days");
        var mr = new Game(SaveCodec.FromJson(SaveCodec.ToJson(m.S)), 1) { Now = () => day0 };
        check(mr.MigrateRetention().Count == 0 && mr.S.heroes.Count == h0 + 2 && mr.RenownXp == expect && mr.CalendarNextMilestone.Hero == "seraphine" && mr.DaysUntil(mr.CalendarNextMilestone) == 19,
            "migration: after a save and reload nothing is granted again; Seraphine is 19 days away");
        // The first action on an unmigrated save (an achievement claim, a first clear, today's login) is counted once.
        var a = new Game(SaveCodec.FromJson(oldJson), 1) { Now = () => day0 }; a.S.wins = 100;
        a.ClaimAch("win100");
        check(a.RenownXp == expect + Renown.Achievement, "migration: an achievement claimed before anything else migrated counts once (not twice)");
        var l = new Game(SaveCodec.FromJson(oldJson), 1) { Now = () => day0 };
        var lc = l.ClaimCalendar();
        check(lc.Day == 41 && l.RenownXp == expect + Renown.Login && l.S.heroes.Count == h0 + 2, "migration: today's login on an unmigrated save counts once and grants the passed heroes once");
        // A save from the R1 build (a "retention" key with weekly and monthly only) migrates the same way.
        var r1 = new Game(SaveCodec.FromJson(oldJson), 1) { Now = () => day0 }; r1.BumpPeriod(PeriodCounter.Summon);
        r1.S.retention.calendar = null; r1.S.retention.renown = null; // what the R1 build wrote
        string r1Json = SaveCodec.ToJson(r1.S);
        var r1g = new Game(SaveCodec.FromJson(r1Json), 1) { Now = () => day0 };
        check(r1Json.Contains("\"retention\"") && !r1Json.Contains("\"renown\"") && r1g.MigrateRetention().Count == 2 && r1g.RenownXp == expect && r1g.PeriodProgress(Retention.Find("w_summon15")) == 1,
            "migration: a stage-R1 save (weekly and monthly only) gains the calendar and Renown blocks and keeps its quest progress");

        // The real-build save of #74 (Tests~/fixtures/save-realbuild-*.json), as written and at a later login day.
        var fx = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fixtures"), "save-realbuild-*.json");
        foreach (var f in fx)
        {
            string name = Path.GetFileName(f), txt = File.ReadAllText(f);
            var fs = SaveCodec.FromJson(txt);
            var fg = new Game(fs, 1) { Now = () => day0 };
            int hc = fg.S.heroes.Count, gold = fg.S.gold, proven = Renown.FromSave(fg.S);
            var fgot = fg.MigrateRetention();
            var fre = new Game(SaveCodec.FromJson(SaveCodec.ToJson(fg.S)), 1) { Now = () => day0 };
            check(fgot.Count == Calendar.Milestones.Count(ms => ms.Day <= fs.loginDay) && fg.RenownXp == proven && fg.S.gold == gold && fre.MigrateRetention().Count == 0 && fre.RenownXp == proven && fre.S.heroes.Count == hc + fgot.Count,
                $"migration: fixture {name} (login day {fs.loginDay}, {fs.cleared} stages) migrates to {proven} Renown and {fgot.Count} hero(es), once");
            // The same tester save at login day 61 (past Selene, Lucan and Seraphine).
            var root = Json.Parse(txt) as Dictionary<string, object>;
            ((Dictionary<string, object>)root["login"])["day"] = 61;
            var late = new Game(SaveCodec.FromJson(Json.Write(root)), 1) { Now = () => day0 };
            int lh = late.S.heroes.Count;
            var lgot = late.MigrateRetention();
            var lre = new Game(SaveCodec.FromJson(SaveCodec.ToJson(late.S)), 1) { Now = () => day0 };
            check(lgot.Select(h => h.id).SequenceEqual(new[] { "selene", "lucan", "seraphine" }) && lgot.All(h => h.uid > 0 && late.S.heroes.Count(x => x.uid == h.uid) == 1) && lre.MigrateRetention().Count == 0 && lre.S.heroes.Count == lh + 3,
                $"migration: fixture {name} at login day 61 gets Selene, Lucan and Seraphine with fresh ids, once");
        }
        check(fx.Length >= 1, $"migration: ran on {fx.Length} real-build save fixture(s) (#74)");

        // ---- pop-up: the calendar opens by itself once a day on Home ----
        var pc = new PopupContext { OnHome = true, CalendarPending = true, TipPending = true, SinceClose = 10 };
        check(PopupQueue.Next(pc) == Popup.Calendar, "popups: the calendar opens on Home before tips when today's claim waits");
        pc.WhatsNewPending = true;
        check(PopupQueue.Next(pc) == Popup.WhatsNew, "popups: What's New still goes first");
        pc = new PopupContext { OnHome = true, CalendarPending = true, FirstLaunch = true, SinceClose = 10 };
        check(PopupQueue.Next(pc) == Popup.None, "popups: never on the very first launch (the tutorial owns it)");
        pc = new PopupContext { OnHome = false, OnMap = true, CalendarPending = true, SinceClose = 10 };
        check(PopupQueue.Next(pc) == Popup.None && Array.IndexOf(PopupQueue.Order, Popup.Calendar) == Array.IndexOf(PopupQueue.Order, Popup.WhatsNew) + 1,
            "popups: only on Home, right after What's New in the order");

        // Owner 2026-12-04: by itself only while today's reward is unclaimed, at most once a day (the day kept across launches).
        check(PopupQueue.CalendarDue(true, "", "2026-12-04") && !PopupQueue.CalendarDue(false, "", "2026-12-04") && !PopupQueue.CalendarDue(true, "2026-12-04", "2026-12-04")
              && PopupQueue.CalendarDue(true, "2026-12-03", "2026-12-04"), "popups: the calendar opens by itself once a day, only while today's reward is unclaimed");
        {
            string root = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && root != null && !System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = System.IO.Path.GetDirectoryName(root);
            if (root != null)
            {
                string Src(string f) => System.IO.File.ReadAllText(System.IO.Path.Combine(root, "Assets", "Sigilbound", "Client", f));
                string app = Src("App.cs"), home = Src("Screens.cs"), cal = Src("CalendarScreens.cs");
                check(app.Contains("PopupQueue.CalendarDue(G.LoginAvailable, CalendarAutoDay, G.Today)") && cal.Contains("PlayerPrefs.SetString(KCalendarAuto, value)") && home.Contains("OpenCalendar();"),
                    "calendar: the pop-up uses CalendarDue with the day kept on the device; the login card opens it any time");
                int bar = app.IndexOf("void DrawTopBar(Rect r)"), chip = app.IndexOf("RenownChip(x, r.y + 8, w, fit)"), gold = app.IndexOf("(Icons.Cur.Gold, GoldShown()");
                check(bar > 0 && chip > bar && gold > bar && app.Contains("if (lvChip) full[0] = shortT[0] = $\"Lv {G.RenownLevel}\"") && !home.Contains("RenownBadge(") && !home.Contains("RenownRow(") && cal.Contains("OpenRenown();"),
                    "renown: a profile chip in the top bar beside the currencies (tap for details), not on Home's title row or a landscape row");
                // Stage 17+18 QA (tablet-4x3-land/08-matrix-calendar): the hero name was cut to "Lucan Bri..." and the wrapped rule ran
                // into "Then Serap...". The name falls back to the short one, the rule takes shorter wording before it wraps, and a
                // wrapped rule is placed only where both of its lines fit.
                check(cal.Contains("FirstFit(tx.width, 14, hero.Name, hero.ShortName)") && cal.Contains("\"Days logged in, not a streak.\", \"Logins, not a streak.\", \"Not a streak.\")")
                      && cal.Contains("if (Room(ruleH))") && cal.Contains("tx.y += ruleH + 2") && !cal.Contains("tx.y += tall ? 36 : 19"),
                    "calendar panel: the hero name, the rule and the next-hero line each fit their width (short name and shorter wording first; no wrapped rule over the next line)");
            }
        }

        // ---- layout at every display shape (UI_LAYOUT.md rule 1; RETENTION.md 6.2, 6.4) ----
        int bad1 = 0, scrollPhones = 0; string first = null;
        double W(string t, int px) => Accessibility.ApproxWidth(t, px, false);
        foreach (var s in DisplayShapes.Matrix)
        {
            bool land = s.Landscape;
            // App.DrawGui: the calendar is full width in landscape; menus are the 390 column; top bar 44, nav 64.
            var area = new Box(0, 44, land ? s.UnitsW : DisplayShapes.ColumnW, s.UnitsH - 44 - 64);
            var L = CalendarLayout.Calendar(new Box(0, 0, area.W, area.H), land, 48);
            var all = L.Cells.Concat(new[] { L.Panel, L.Claim, L.Header }).ToArray();
            bool overlap = false;
            for (int i = 0; i < all.Length; i++) for (int j = i + 1; j < all.Length; j++) overlap |= all[i].Overlaps(all[j]);
            bool sizes = L.Cells.All(c => c.W >= CalendarLayout.MinCellW - 0.5f && c.H >= CalendarLayout.MinCellH - 0.5f) && L.Claim.H >= 48 && L.Header.H >= 48;
            bool inside = all.All(b => b.X >= -0.25f && b.XMax <= area.W + 0.25f);
            float cw = L.Cells[0].W;
            // The widest cell text: "6k" + "2" with two icons (CalendarScreens.DrawRewardParts), "Claimed" with its check, "Seraphine" (the longest milestone short name).
            bool text = 2 * (14 + 2) + W("6k", 12) + 2 + W("2", 12) + 2 + 3 <= cw - 6 && 16 + W("10k", 12) + 2 <= cw - 6 && 14 + W("Claimed", 11) <= cw - 6
                        && Calendar.Milestones.All(ms => W(GameData.Hero(ms.Hero).ShortName, 11) <= cw - 6);
            // The side panel's text lines (CalendarScreens.CalendarPanel, about 40 px of frame, card padding and margins): every
            // milestone's short name at 14 (bold, so 10% wider), a one-line rule wording and the shortest next-hero line fit (stage 17+18 QA;
            // the 4:3 tablet in landscape has about 120 px, where "Logins, not a streak." is the wording drawn).
            float pt = L.Panel.W - 40;
            text &= Calendar.Milestones.All(ms => 1.1 * W(GameData.Hero(ms.Hero).ShortName, 14) <= pt && W($"Day {ms.Day}: {GameData.Hero(ms.Hero).ShortName}", 12) <= pt)
                    && (W("Logins, not a streak.", 12) <= pt || W("Not a streak.", 12) <= pt);
            bool fits = L.ContentH <= area.H + 0.5f;
            if (s.Mobile && s.Name.StartsWith("phone") && !fits) scrollPhones++;
            var RL = CalendarLayout.Renown(new Box(0, 0, DisplayShapes.ColumnW, area.H), 48);
            // Exactly three whole cards across (none cut at the strip's edges), every reward word on one line beside its icon.
            bool strip = RL.CardW >= CalendarLayout.CardMinW && RL.Strip.XMax <= DisplayShapes.ColumnW && Math.Abs(3 * RL.CardW + 2 * RL.Gap - RL.Strip.W) < 0.5f
                         && RL.ScrollFor(0, 20) == 0 && RL.ScrollFor(19, 20) == 17 * (RL.CardW + RL.Gap)
                         && new[] { "10,000 gold", "60,000 gold", "2 Mystic", "3 Radiant", "5 Worn", "3 Skill Tomes" }.All(x => 17 + W(x, 11) <= RL.CardW - 16) && 24 + 2 * 19 + 48 <= RL.CardH - 12;
            if (overlap || !sizes || !inside || !text || !strip) { bad1++; first ??= $"{s.Name}: overlap={overlap} sizes={sizes} inside={inside} text={text} strip={strip} cell={cw:0}x{L.Cells[0].H:0} panelText={pt:0}px"; }
        }
        check(bad1 == 0, $"calendar/renown layout: at all {DisplayShapes.Matrix.Length} shapes the 30 cells, milestone panel and Claim button don't overlap, cells keep {CalendarLayout.MinCellW}x{CalendarLayout.MinCellH}, text fits and the Renown strip shows three whole cards{(first != null ? "; first bad: " + first : "")}");
        check(scrollPhones == 0, $"calendar layout: on every phone shape the page, the hero panel and Claim fit without scrolling ({scrollPhones} need to scroll)");
    }
}
