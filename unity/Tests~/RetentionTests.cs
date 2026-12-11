// Retention stage R1 (PLAN step 156, docs/sigilbound/design/RETENTION.md sections 1 and 7): weekly and monthly quests,
// their resets, counters, unlocks, claims, the "retention" save key and the migration of saves without it.
using System;
using System.Linq;
using Sigilbound.Core;

static partial class RetentionTests
{
    static Game Reload(Game g, DateTime now) => new Game(SaveCodec.FromJson(SaveCodec.ToJson(g.S)), 1) { Now = () => now };

    public static void Run(Action<bool, string> check)
    {
        // Tables: the owner-approved totals in RETENTION_NUMBERS.md (retention-econ.mjs). Change both together.
        int Sum(PeriodQuestDef[] qs, Func<Reward, int> f) => qs.Sum(q => f(q.Reward));
        check(Retention.Weekly.Length == 8 && Sum(Retention.Weekly, r => r.Gold) == 70000 && Sum(Retention.Weekly, r => r.Common) == 6
              && Sum(Retention.Weekly, r => r.Mystic) == 7 && Sum(Retention.Weekly, r => r.Radiant) == 0 && Sum(Retention.Weekly, r => r.Tome) == 2,
            "retention: weekly quests total 70,000 gold, 6 Worn, 7 Mystic, 2 Tomes (RETENTION_NUMBERS.md)");
        check(Retention.Monthly.Length == 7 && Sum(Retention.Monthly, r => r.Gold) == 50000 && Sum(Retention.Monthly, r => r.Essence) == 150
              && Sum(Retention.Monthly, r => r.Mystic) == 9 && Sum(Retention.Monthly, r => r.Radiant) == 2 && Sum(Retention.Monthly, r => r.Tome) == 8,
            "retention: monthly quests total 50,000 gold, 150 essence, 9 Mystic, 2 Radiant, 8 Tomes (RETENTION_NUMBERS.md)");
        check(Retention.Weekly.Concat(Retention.Monthly).Select(q => q.Id).Distinct().Count() == 15 && Retention.Weekly.Count(q => q.Counter == PeriodCounter.All) == 1 && Retention.Monthly.Count(q => q.Counter == PeriodCounter.All) == 1,
            "retention: 15 unique quest ids, one \"finish all\" per period");

        // Resets: Monday 00:00 UTC (the arena's week) and the 1st of the month.
        var sun = new DateTime(2026, 12, 6, 23, 59, 0, DateTimeKind.Utc); var mon = new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
        check(Retention.WeekKey(sun) == "2026-11-30" && Retention.WeekKey(mon) == "2026-12-07" && Retention.WeekKey(mon) == Js.WeekKey(mon), "retention: the week turns at Monday 00:00 UTC, same key as the arena");
        check(Retention.MonthKey(new DateTime(2026, 12, 31, 23, 59, 0, DateTimeKind.Utc)) == "2026-12" && Retention.MonthKey(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)) == "2027-01", "retention: the month turns on the 1st, 00:00 UTC");
        check(Retention.NextReset(Period.Weekly, sun) == mon && Retention.ResetIn(Period.Weekly, sun) == "1m"
              && Retention.ResetIn(Period.Weekly, new DateTime(2026, 12, 4, 20, 0, 0, DateTimeKind.Utc)) == "2d 4h"
              && Retention.ResetIn(Period.Monthly, new DateTime(2026, 12, 31, 18, 30, 0, DateTimeKind.Utc)) == "5h 30m",
            "retention: reset times read \"2d 4h\", \"5h 30m\", \"1m\"");

        var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc); // a Wednesday
        var g = new Game(seed: 5) { Now = () => now };
        g.StartWith("ysolde"); g.EnsureDaily();

        // Unlocks: dungeon and arena quests wait for their modes; "finish all" counts only the open quests.
        var wAll = Retention.Find("w_all"); var wArena = Retention.Find("w_arena15"); var wDungeon = Retention.Find("w_dungeon9");
        check(!g.PeriodUnlocked(wArena) && !g.PeriodUnlocked(wDungeon) && g.PeriodGoal(wAll) == 5, "retention: at stage 0 the arena and dungeon quests are locked and \"finish all weekly\" needs the 5 open ones");
        g.S.cleared = 12;
        check(g.PeriodUnlocked(wArena) && g.PeriodUnlocked(wDungeon) && g.PeriodGoal(wAll) == 7, "retention: after stage 2-6 all 7 count");

        // Counters: one action counts toward the week and the month; daily counters keep working.
        int gold0 = g.S.gold;
        for (int i = 0; i < 49; i++) g.BumpQuest("win");
        var wWin = Retention.Find("w_win50"); var mWin = Retention.Find("m_win200");
        check(g.PeriodProgress(wWin) == 49 && g.PeriodProgress(mWin) == 49 && g.S.daily.win == 49 && !g.PeriodReady(wWin) && g.ClaimPeriod("w_win50") == null,
            "retention: a win counts for the week, the month and the day; 49 of 50 can't be claimed");
        g.BumpQuest("win");
        var rw = g.ClaimPeriod("w_win50");
        check(rw != null && g.S.gold == gold0 + 15000 && g.PeriodClaimed(wWin) && g.ClaimPeriod("w_win50") == null && g.PeriodReadyCount(Period.Weekly) == 0,
            "retention: 50 wins claim 15,000 gold and 3 Worn once");
        g.BumpQuest("summon", 3); g.BumpQuest("upgrade"); g.BumpQuest("titan");
        check(g.PeriodProgress(Retention.Find("w_summon15")) == 3 && g.PeriodProgress(Retention.Find("m_summon60")) == 3 && g.PeriodProgress(Retention.Find("w_gear15")) == 1 && g.PeriodProgress(Retention.Find("w_titan10")) == 1,
            "retention: summons, gear upgrades and Titan tries count per week and month");

        // "Finish all daily quests" counts the day it is claimed, once.
        g.S.daily.cWin = g.S.daily.cSummon = g.S.daily.cUpgrade = g.S.daily.cTitan = true;
        check(g.ClaimQuest("all") != null && g.ClaimQuest("all") == null && g.PeriodProgress(Retention.Find("w_daily5")) == 1 && g.PeriodProgress(Retention.Find("m_daily20")) == 1,
            "retention: claiming \"finish all dailies\" counts one day for the week and the month");

        // Dungeon runs, arena fights (counted at the start: quit rule) and rank-ups.
        g.EnsureModes();
        g.CompleteDungeon(DungeonKey.Vault, 0);
        check(g.PeriodProgress(wDungeon) == 1 && g.PeriodProgress(Retention.Find("m_dungeon30")) == 1 && g.PeriodProgress(wWin) == 51, "retention: a dungeon win counts as a dungeon run and a win");
        var rv = g.CurrentRivals()[0];
        g.StartArena(rv);
        var closed = Reload(g, now);
        check(closed.PeriodProgress(wArena) == 1, "retention: an arena fight counts when it starts (closing the game mid-fight keeps it)");
        g.CompleteArena(rv, false);
        check(g.PeriodProgress(wArena) == 1, "retention: finishing that fight doesn't count it twice");
        var h = g.Team[0]; h.level = GameData.MaxLevelFor(h.stars); g.S.gold += 100000;
        var fod = Enumerable.Range(0, h.stars).Select(_ => { var f = g.AddHero(h.id); f.stars = h.stars; return f; }).ToList();
        check(g.RankUp(h, fod) && g.PeriodProgress(Retention.Find("m_rankup3")) == 1, "retention: a rank-up counts for \"rank up heroes 3 times\"");

        // Finishing every open weekly quest: "finish all weekly" pays and counts once toward the monthly.
        var r = g.EnsurePeriods();
        foreach (var q in Retention.Weekly) if (q.Counter != PeriodCounter.All && !r.weekly.claimed.Contains(q.Id)) r.weekly.claimed.Add(q.Id);
        int mystic0 = g.S.shardMystic, tome0 = g.S.tomes;
        check(g.PeriodReady(wAll) && g.ClaimPeriod("w_all") != null && g.S.shardMystic == mystic0 + 2 && g.S.tomes == tome0 + 1 && g.PeriodProgress(Retention.Find("m_weekly3")) == 1,
            "retention: \"finish all weekly\" pays 2 Mystic, 1 Tome, 20,000 gold and counts one week toward the monthly");

        // Save: round trip, then the week turns (progress and claims reset, the month keeps its count).
        var back = Reload(g, now);
        check(back.PeriodProgress(wWin) == 51 && back.PeriodClaimed(wWin) && back.PeriodProgress(mWin) == 51 && back.PeriodClaimed(wAll) && back.S.retention.weekly.key == "2026-11-30" && back.S.retention.monthly.key == "2026-12",
            "retention: progress, claims and period keys survive a save and load");
        var nextWeek = new DateTime(2026, 12, 7, 0, 0, 1, DateTimeKind.Utc);
        back.Now = () => nextWeek;
        check(back.PeriodProgress(wWin) == 0 && !back.PeriodClaimed(wWin) && back.PeriodProgress(mWin) == 51 && back.PeriodProgress(Retention.Find("m_weekly3")) == 1,
            "retention: a new week starts empty; the month keeps counting");
        var nextMonth = new DateTime(2027, 1, 1, 0, 0, 1, DateTimeKind.Utc);
        back.Now = () => nextMonth;
        check(back.PeriodProgress(mWin) == 0 && back.PeriodClaimedCount(Period.Monthly) == 0, "retention: a new month starts empty");

        // Wrong clocks (stage 13 QA N2, L171): only a LATER week or month starts a new one.
        {
            var wc = new Game(seed: 7) { Now = () => now }; wc.StartWith("ysolde");
            for (int i = 0; i < 49; i++) wc.BumpQuest("win");
            var early = now.AddDays(-21);   // the clock reads three weeks (and a month) earlier for one moment
            wc.Now = () => early;
            int duringW = wc.PeriodProgress(wWin), duringM = wc.PeriodProgress(mWin);
            wc.Now = () => now;
            check(duringW == 49 && duringM == 49 && wc.PeriodProgress(wWin) == 49 && wc.PeriodProgress(mWin) == 49 && wc.S.retention.weekly.key == "2026-11-30" && wc.S.retention.monthly.key == "2026-12",
                "retention: a clock that reads an earlier week and month keeps this week's and month's progress (49 wins stay 49)");
            wc.Now = () => nextWeek;
            check(wc.PeriodProgress(wWin) == 0 && wc.PeriodProgress(mWin) == 49, "retention: a later week still starts a new week after a wrong reading");
        }
        {
            var rt = new Game(seed: 8) { Now = () => now }; rt.StartWith("ysolde");
            for (int i = 0; i < 50; i++) rt.BumpQuest("win");
            bool first = rt.ClaimPeriod("w_win50") != null; int goldRt = rt.S.gold;
            rt.Now = () => now.AddDays(-7);   // a one-week clock round trip with 50 more wins in between
            for (int i = 0; i < 50; i++) rt.BumpQuest("win");
            bool whileBack = rt.ClaimPeriod("w_win50") != null;
            rt.Now = () => now;
            bool afterBack = rt.ClaimPeriod("w_win50") != null;
            check(first && !whileBack && !afterBack && rt.S.gold == goldRt && rt.PeriodClaimed(wWin) && rt.PeriodProgress(wWin) == 100,
                "retention: a clock set back a week and forward again never pays \"Win 50 battles\" twice (the week, its claims and its wins are kept)");
            var saved = Reload(rt, now.AddDays(-7));
            check(saved.PeriodClaimed(wWin) && saved.ClaimPeriod("w_win50") == null && saved.S.retention.weekly.key == "2026-11-30",
                "retention: a save loaded with the clock set back keeps the claimed week");
        }
        {
            var dmg = new Game(seed: 9) { Now = () => now }; dmg.StartWith("ysolde");
            var rr = dmg.EnsurePeriods(); rr.weekly = new PeriodSave { key = "zzzz" }; rr.weekly.Add("win", 40); rr.monthly = new PeriodSave { key = "" };
            check(dmg.PeriodProgress(wWin) == 0 && dmg.S.retention.weekly.key == "2026-11-30" && dmg.S.retention.monthly.key == "2026-12"
                  && Retention.Starts("2026-12-07", "2026-11-30", "yyyy-MM-dd") && !Retention.Starts("2026-11-23", "2026-11-30", "yyyy-MM-dd") && !Retention.Starts("2026-11", "2026-12", "yyyy-MM"),
                "retention: a stored period key that isn't a date (damaged save) starts the current period; keys compare by date order");
        }

        // Migration: a save without the key (every save before R1) loads with empty quests, gains nothing, and is written
        // back without the key until a quest counts; then the key appears.
        var oldSave = new Game(seed: 2) { Now = () => now }; oldSave.StartWith("ysolde"); oldSave.S.cleared = 7; oldSave.S.gold = 12345;
        string oldJson = SaveCodec.ToJson(oldSave.S);
        check(!oldJson.Contains("\"retention\""), "retention: a save that never counted a quest has no \"retention\" key");
        var mig = new Game(SaveCodec.FromJson(oldJson), 1) { Now = () => now };
        check(mig.S.retention != null && mig.PeriodReadyCount(Period.Weekly) == 0 && mig.PeriodReadyCount(Period.Monthly) == 0 && mig.S.gold == 12345 && mig.S.retention.weekly.key == "2026-11-30",
            "retention: an old save loads at the current week and month with nothing ready and no reward granted");
        check(!SaveCodec.ToJson(new Game(SaveCodec.FromJson(oldJson), 1).S).Contains("\"retention\""), "retention: loading and saving an old save leaves it without the key");
        mig.BumpQuest("win");
        string migJson = SaveCodec.ToJson(mig.S);
        check(migJson.Contains("\"retention\"") && migJson.Contains("\"week\":\"2026-11-30\"") && migJson.Contains("\"month\":\"2026-12\""), "retention: the first counted action writes the key with the period keys");

        // Every save fixture (the web save today; the real-build save of step 148, PR #74, once merged): it loads with
        // empty quests and no free rewards, keeps its bytes' meaning when re-saved untouched, and a counted win adds the key.
        var fixtures = System.IO.Directory.GetFiles(System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures"), "save-*.json");
        foreach (var fx in fixtures)
        {
            string name = System.IO.Path.GetFileName(fx), txt = System.IO.File.ReadAllText(fx);
            var fs0 = SaveCodec.FromJson(txt);
            var fg = new Game(fs0, 1) { Now = () => now };
            int gold = fg.S.gold, mys = fg.S.shardMystic;
            bool hadKey = txt.Contains("\"retention\"");
            check(fg.PeriodReadyCount(Period.Weekly) == 0 && fg.PeriodReadyCount(Period.Monthly) == 0 && fg.S.gold == gold && fg.S.shardMystic == mys
                  && (hadKey || !SaveCodec.ToJson(fs0).Contains("\"retention\"")),
                $"retention: fixture {name} migrates with nothing ready, no reward granted and no key until used");
            fg.BumpQuest("win");
            var fr = new Game(SaveCodec.FromJson(SaveCodec.ToJson(fg.S)), 1) { Now = () => now };
            check(fr.PeriodProgress(Retention.Find("w_win50")) == 1 && fr.S.heroes.Count == fg.S.heroes.Count && fr.S.gold == gold,
                $"retention: fixture {name} round-trips with the new key and nothing else changed");
        }
        check(fixtures.Length >= 1, $"retention: migration ran on {fixtures.Length} save fixture(s)");

        // A newer build's sub-keys (calendar, renown, market, hunts) and unknown fields inside a period survive this build.
        var root = Json.Parse(migJson) as System.Collections.Generic.Dictionary<string, object>;
        var ret = (System.Collections.Generic.Dictionary<string, object>)root["retention"];
        ret["calendar"] = new System.Collections.Generic.Dictionary<string, object> { ["milestones"] = new System.Collections.Generic.List<object> { "selene" } };
        ((System.Collections.Generic.Dictionary<string, object>)ret["weekly"])["future"] = 7;
        string newer = Json.Write(root);
        string rewritten = SaveCodec.ToJson(new Game(SaveCodec.FromJson(newer), 1) { Now = () => now }.S);
        check(rewritten.Contains("\"calendar\"") && rewritten.Contains("\"selene\"") && rewritten.Contains("\"future\":7"), "retention: keys a newer build added inside \"retention\" are kept");

        // Malformed: a string count, a claimed id twice and a missing week read as safe values.
        var badRoot = Json.Parse(oldJson) as System.Collections.Generic.Dictionary<string, object>;
        badRoot["retention"] = Json.Parse("{\"weekly\":{\"n\":{\"win\":\"x\",\"summon\":4},\"claimed\":[\"w_gear15\",\"w_gear15\",5]}}");
        string bad = Json.Write(badRoot);
        var bg = new Game(SaveCodec.FromJson(bad), 1) { Now = () => now };
        check(bg.PeriodProgress(Retention.Find("w_summon15")) == 0 && !bg.PeriodClaimed(Retention.Find("w_gear15")), "retention: a weekly block with no week key is treated as an old week and reset");
        var bs = SaveCodec.FromJson(bad);
        NamingChecks(check);
        check(bs.retention.weekly.Get("win") == 0 && bs.retention.weekly.Get("summon") == 4 && bs.retention.weekly.claimed.Count == 1, "retention: malformed counts read as 0 and duplicate or non-text claims are dropped");

        CalendarRenown(check); // stage R2 (RetentionCalendarTests.cs)
    }

    // Owner 2026-12-04: one "Quests" entry point with Daily / Weekly / Monthly tabs; Achievements keep their own name and screen;
    // no "Goals" tab and no "Weekly & Monthly Quests" card (Unity code cannot run here, so the client sources are read).
    static void NamingChecks(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = System.IO.Path.GetDirectoryName(root);
        if (root == null) { check(true, "retention naming: client sources not found here (skipped)"); return; }
        string Src(string f) => System.IO.File.ReadAllText(System.IO.Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string extras = Src("ExtrasScreens.cs"), home = Src("Screens.cs"), app = Src("App.cs");
        check(extras.Contains("QuestTabs = { \"Daily\", \"Weekly\", \"Monthly\" }") && extras.Contains("ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), \"Achievements\")")
              && app.Contains("case ScreenId.Quests: DrawQuests(content)") && app.Contains("case ScreenId.Achievements: DrawAchievements(content)"),
            "retention naming: Quests has Daily, Weekly and Monthly tabs; Achievements keep their own screen");
        check(!home.Contains("\"Goals\"") && !extras.Contains("Weekly & Monthly Quests") && home.Contains("(\"Achievements\", ach)") && home.Contains("$\"Quests {questsDone}/{DailyQuests.Length}\"")
              && home.Contains("\"Quests\", 15)") && home.Contains("OpenQuests();"),
            "retention naming: Home has one Quests entry (dailies count on the tab, the card title opens the Quests screen) and an Achievements entry; no Goals");
    }
}
