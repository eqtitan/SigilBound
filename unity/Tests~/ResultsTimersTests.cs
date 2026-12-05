// Results and timers (owner, build 638): the battle clock stops at the last blow and a best time is saved per stage
// (Core/BestTimes.cs, save version 2), the results fit their lines and show XP per hero, the Climb Summary at the
// campaign's end points to the Ember Orchard, the Titan info screen fits and uses one number style, and Orchard XP rises
// with the stage.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class ResultsTimersTests
{
    public static void Run(Action<bool, string> check)
    {
        var now = new DateTime(2026, 12, 3, 19, 0, 0, DateTimeKind.Utc);
        var g = new Game(new SaveData()) { Now = () => now };
        g.StartWith(GameData.Starters[0]);

        // Owner decision tomes-week1 (option A): 1 Skill Tome on each Act I boss first clear, never on a replay, never in Act II.
        {
            int tomes = Enumerable.Range(0, GameData.ClassicStages).Sum(i => Game.StageRewards(i, true).Tome);
            bool replays = Enumerable.Range(0, GameData.TotalStages).All(i => Game.StageRewards(i, false).Tome == 0);
            bool act2 = Enumerable.Range(GameData.ClassicStages, GameData.TotalStages - GameData.ClassicStages).All(i => Game.StageRewards(i, true).Tome == 0);
            bool bossesOnly = Enumerable.Range(0, GameData.ClassicStages).All(i => Game.StageRewards(i, true).Tome == (Game.IsBossStage(i) ? 1 : 0));
            // Owner decision tomes-backpay: once, to saves that cleared bosses before the reward; never to a new save; survives save/load.
            var old = new SaveData { started = true, cleared = 25 };              // an existing save past 4-6: 4 Act I bosses beaten
            var og = new Game(old);
            int paid = og.BackpayBossTomes(), again = og.BackpayBossTomes();
            var re = new Game(SaveCodec.FromJson(SaveCodec.ToJson(og.S)));
            int afterLoad = re.BackpayBossTomes();
            var far = new Game(new SaveData { started = true, cleared = GameData.TotalStages });   // past Act II: Act I bosses only
            int farPaid = far.BackpayBossTomes();
            var fresh = new Game(new SaveData()); fresh.StartWith(GameData.Starters[0]);
            int freshPaid = fresh.BackpayBossTomes();
            check(paid == 4 && old.tomes == 4 && again == 0 && afterLoad == 0 && re.S.bossTomesBackpaid && farPaid == 10 && freshPaid == 0,
                $"back-pay: an existing save gets its Act I boss Tomes once (4 at 4-6, 10 past Act I), never twice, not again after a save/load, never to a new save (got {paid}/{again}/{afterLoad}/{farPaid}/{freshPaid})");
            // Safe after #173 (it ships a build earlier with no marker): only bosses with no best time or a best dated before the
            // cutoff are back-paid; a boss beaten (or bettered) on or after it was paid by #173 itself.
            var mixed = new SaveData { started = true, cleared = 25 };   // bosses 1-6, 2-6, 3-6, 4-6 beaten
            mixed.best[BestTimes.Stage(5)] = new BestTime { t = 300, day = "2026-11-30" };   // before #173: owed
            /* 2-6 (11): no best time, beaten before best times existed: owed */
            mixed.best[BestTimes.Stage(17)] = new BestTime { t = 300, day = Game.BossTomeSince };   // on #173's day: already paid
            mixed.best[BestTimes.Stage(23)] = new BestTime { t = 300, day = "2026-12-09" };   // after #173: already paid
            var mg = new Game(mixed);
            int mixedPaid = mg.BackpayBossTomes();
            var post = new SaveData { started = true, cleared = 12 };   // a player who started on #173's build: both bosses dated after
            post.best[BestTimes.Stage(5)] = new BestTime { t = 300, day = "2026-12-06" };
            post.best[BestTimes.Stage(11)] = new BestTime { t = 300, day = "2026-12-07" };
            int postPaid = new Game(post).BackpayBossTomes();
            check(mixedPaid == 2 && mixed.tomes == 2 && postPaid == 0,
                $"back-pay after #173: only bosses first beaten before its Tome (no best time, or a best dated before {Game.BossTomeSince}) are paid; a player who beat them on #173's build gets nothing twice (got {mixedPaid}, {postPaid})");
            check(Game.BackpayToast(4) == "+4 Skill Tomes: one for each Act I boss you have already beaten" && Game.BackpayToast(1).StartsWith("+1 Skill Tome:"), "back-pay: the toast names the reward");
            check(tomes == 10 && replays && act2 && bossesOnly, $"rewards: 1 Skill Tome on each Act I boss first clear, 10 in all, none on replays or in Act II (got {tomes})");
        }

        // ---------- best times ----------
        string key = BestTimes.Orchard(9);
        var a = g.RecordTime(key, 92.04, 16187, "ulfgar,morwenna");
        var b = g.RecordTime(key, 114.0, 16187, "ulfgar,morwenna");
        var c = g.RecordTime(key, 57.36, 17000, "ulfgar,vex");
        var best = g.BestOf(key);
        check(a.newBest && a.before == null && !b.newBest && c.newBest && c.before.t == 920 && best.t == 574 && best.team == "ulfgar,vex" && best.power == 17000 && best.day == "2026-12-03",
              $"best times: the first win sets it, a slower one keeps it, a faster one replaces it (t={best.t} tenths, set {best.day})");
        check(BestTimes.Clock(57.36) == "0:57" && BestTimes.Clock(92.04) == "1:32" && BestTimes.Clock(0) == "0:00",
              "best times: shown as the battle clock shows them (0:57, 1:32)");
        check(BestTimes.Stage(12) == "stage:12" && BestTimes.Hard(12) == "hard:12" && BestTimes.Orchard(36) == "orchard:36" && BestTimes.Dungeon(DungeonKey.Vault, 3) == "dungeon:vault:3",
              "best times: one key per stage (campaign, Hard, Orchard, dungeon floors), ready for a leaderboard per key");

        // ---------- save round trip and version step ----------
        g.RecordTime(BestTimes.Dungeon(DungeonKey.Forge, 9), 71.2, 15000, "azura");
        var json = SaveCodec.ToJson(g.S);
        var back = SaveCodec.FromJson(json);
        check(Json.Int(Json.Parse(json), "v") == BestTimes.SaveVersion && back != null && back.best.Count == 2 && back.best[key].t == 574 && back.best[key].team == "ulfgar,vex"
              && back.best[key].power == 17000 && back.best["dungeon:forge:9"].t == 712,
              "save: best times round-trip (\"best\" key, tenths, day, power, team) and make the save version 2");
        var plain = new SaveData(); var pj = SaveCodec.ToJson(plain); var pb = SaveCodec.FromJson(pj);
        check(!pj.Contains("\"best\"") && Json.Int(Json.Parse(pj), "v") == 1 && pb.best.Count == 0, "save: a save with no best time stays version 1 with no \"best\" key (web saves load unchanged)");
        var bad = SaveCodec.FromJson(pj.Replace("\"v\":1", "\"v\":2,\"best\":{\"stage:1\":{\"t\":-5},\"stage:2\":7,\"stage:3\":{\"t\":123}}"));
        check(bad != null && bad.best.Count == 1 && bad.best["stage:3"].t == 123, "save: malformed best entries are dropped, good ones kept");

        // The real build's own version 2 save (run 47267493988, L113): its best time loads and it stays version 2.
        var fx = Path.Combine(AppContext.BaseDirectory, "fixtures", "save-realbuild-0.22.0-run47267493988.json");
        if (File.Exists(fx))
        {
            var fj = File.ReadAllText(fx); var fs = SaveCodec.FromJson(fj);
            check(fs != null && fs.best.Count > 0 && Json.Int(Json.Parse(SaveCodec.ToJson(fs)), "v") == 2 && fs.best.Values.All(v => v.t > 0),
                  $"save: the real build's v2 save loads with its {fs?.best.Count ?? 0} best time(s) and saves back as version 2");
        }
        else check(false, "save: the v2 real-build fixture is in Tests~/fixtures");
        // ---------- Orchard XP ----------
        var xs = Enumerable.Range(0, Game.OrchardStages).Select(Game.OrchardXp).ToList();
        bool rising = xs.Zip(xs.Skip(1), (p, q) => q > p).All(x => x);
        int xp14 = Game.StageRewards(Game.OrchardKeyStage, false).Xp;
        check(rising && xs[0] > xp14 && xs[0] == 16907 && xs[1] == 17138 && xs[9] == 18991 && xs[49] == 28255 && xs[99] == 39835 && Game.OrchardRewards(9, true).Xp == xs[9] && Game.OrchardRewards(9, false).Xp == xs[9],
              $"orchard XP: rises every stage from 14-6's {xp14:N0} (Orchard 1 {xs[0]:N0}, 10 {xs[9]:N0}, 100 {xs[99]:N0}), first clear and replay alike (MYTHICAL.md table)");

        // ---------- the Climb Summary's end ----------
        var e = new Game(new SaveData()) { Now = () => now }; e.StartWith(GameData.Starters[0]); e.S.cleared = GameData.TotalStages;
        bool leads = HomeNext.OrchardLeads(e); e.Orchard.built = true;
        check(leads && !HomeNext.OrchardLeads(e), "climb summary: at the campaign's end the Orchard leads until Ashmira is awakened");

        // ---------- client wiring ----------
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "results and timers: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string bc = Src("BattleController.cs"), times = Src("BattleController.Times.cs"), climb = Src("AutoClimbUi.cs"), screens = Src("Screens.cs"), prep = Src("PrepScreens.cs"), orch = Src("OrchardScreen.cs");
        int fin = bc.IndexOf("void Finish()", StringComparison.Ordinal);
        string finish = fin >= 0 ? bc.Substring(fin, 600) : "";
        check(finish.Contains("_battleSecs = ClockNow();") && finish.IndexOf("_battleSecs =", StringComparison.Ordinal) < finish.IndexOf("Time.timeScale = 1", StringComparison.Ordinal)
              && finish.Contains("RecordBattleTime()") && bc.Contains("Mathf.FloorToInt(BattleSecs)") && times.Contains("G.RecordTime(_timeKey"),
              "battle clock: stops at the last blow (game time, before the speed is reset), the HUD shows it, a win records the best time");
        check(bc.Contains("{TimeLine()}") && times.Contains("\" · Best \"") == false && times.Contains("Best {BestTimes.Clock(best.Seconds)}") && bc.Contains("\"New best!\""),
              "results: \"Time 0:57 · Best 0:52\" and a \"New best!\" tag");
        check(!bc.Contains("new Rect(strip.xMax - 180, strip.y - 16, 176, 14), spec.FirstText") && bc.Contains("Ui.Text(new Rect(r.x, r.y + 6, r.width, 18), tags,"),
              "results: the first-clear line gets the full width (\"First clear: a Mythical Seed (1…\" was cut)");
        check(bc.Contains("XpGained(u, reward.Xp)") && bc.Contains("\"Rank up: +10 levels\"") && bc.Contains("\"Highest level\"") && bc.Contains("Level Up!") && bc.Contains("\"Max level\""),
              "results: each hero card shows the XP gained with its bar, Level Up! or Max level");
        check(climb.Contains("\"Ember Orchard \\u25B6\"") && climb.Contains("HomeNext.OrchardLeads(G)") && climb.Contains("(Words.BackTo(place), UiRole.Primary, true)"),
              "climb summary: nothing left to climb shows Ember Orchard (short enough for the serif), or Back to map as the main button");
        check(screens.Contains("TitanMovesHeight(") && screens.Contains("Ui.Round(note,") && screens.Contains("NumText.Full(t.Dmg)") && !screens.Contains("Ui.Fmt(t.Dmg)") && screens.Contains("t.Reward.ToString(), 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true") && screens.Contains("ty += 26 + rewH;"),
              "titan info: moves measured to fit, the ridges note on a plate, rewards wrap, one number style (125,000+)");
        // ---------- stage 12 gate fixes (build 669) ----------
        check(BestTimes.Clock(BestTimes.Tenths(59.97) / 10.0) == "1:00" && BestTimes.Clock(BestTimes.Tenths(59.97) / 10.0) == BestTimes.Clock(new BestTime { t = BestTimes.Tenths(59.97) }.Seconds)
              && times.Contains("BestTimes.Clock(BestTimes.Tenths(BattleSecs) / 10.0)"),
              "results: Time and Best round the same way (59.97 s shows 1:00 for both, from the same tenths; B13)");
        int wait = bc.IndexOf("while (_awaiting && !Auto)", StringComparison.Ordinal);
        check(wait >= 0 && bc.Substring(wait, 80).Contains("ChoiceWait();") && times.Contains("float ClockNow() => Time.time - _tGame0 - _waitGame + _waitReal;") && times.Contains("if (_paused) return;")
              && Src("../Core/BestTimes.cs").Contains("counts ONCE, in real seconds"),
              "battle clock: a manual turn's thinking counts once in real seconds at any speed, a pause counts nothing (B15; the rule is written in BestTimes.cs)");
        int cover = bc.IndexOf("Ui.Cover = PausePanelRect();", StringComparison.Ordinal), bars = bc.IndexOf("UnitBars(cam, manual, targets, hudBottom)", StringComparison.Ordinal);
        check(cover >= 0 && bars > cover && bc.Substring(bars - 20, 120).Contains("finally { Ui.Cover = null; }"),
              "pause panel: blocks the bars' taps under it while it is open (B10)");
        check(bc.Contains("$\"R{_b.Round}") && bc.Contains("if (Ui.Label(BattleText, null, FontStyle.Bold).CalcSize(_gc).x + 22 <= maxPw) break;"),
              "battle pill: the longest wording that fits, so the clock always shows (B12)");
        check(screens.Contains("$\"All-time best: {NumText.Full(G.S.titanBestAllTime)}\"") && !screens.Contains("Ui.Text(Row(ref y, 24), $\"All-time best"),
              "titan info: the all-time best sits inside the rewards card");
        check(Src("App.cs").Contains("case ScreenId.Dungeon: case ScreenId.Orchard:") && Src("BattleController.Bars.cs").Contains("rightEnd - (shown + 1 < total ? 20 : 0)"),
              "lists without the team behind them; the status row keeps room for \"+N\" before the shield chip");        check(prep.Contains("G.BestOf(hard ? BestTimes.Hard(idx) : BestTimes.Stage(idx))") && orch.Contains("G.BestOf(BestTimes.Orchard(k))") && orch.Contains("new Rect(b.x, b.yMax + 1, b.width, OrchardLayout.TileGap - 2)"),
              "best times: shown beside each cleared stage in the stage list and the Orchard grid");
    }
}
