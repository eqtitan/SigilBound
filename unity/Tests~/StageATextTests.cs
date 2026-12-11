// Stage A text fixes (owner's choices, screenshot review 2026-12-02; Core/HomeNext.cs): the Home main button points to the
// best next thing on one line, Daily Quests collapse to "All done · resets in Xh" with grey Done plates, the login card
// counts down to tomorrow's reward, the currency chips (with a Skill Tomes chip) say what they are, one settings entry,
// the Trials tab's neutral dot, and press-and-hold hints on icons.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class StageATextTests
{
    public static void Run(Action<bool, string> check)
    {
        var now = new DateTime(2026, 12, 3, 19, 20, 0, DateTimeKind.Utc);
        Game New() { var g = new Game(new SaveData()) { Now = () => now }; g.EnsureDaily(); g.StartWith(GameData.Starters[0]); return g; }

        var g1 = New(); g1.S.cleared = 7;
        var b1 = HomeNext.Best(g1);
        check(b1.kind == NextKind.Campaign && b1.label == "Continue · Stage 2-2" && b1.stage == 7, $"home button: the campaign while it lasts ({b1.label})");
        var g2 = New(); g2.S.cleared = GameData.TotalStages; g2.S.daily.titanTries = 2; g2.Orchard.built = true;   // Ashmira awakened: the fallbacks
        var b2 = HomeNext.Best(g2);
        check(b2.kind == NextKind.Titan && b2.label == "Titan · 2 tries left", $"home button: with Ashmira awakened, a finished campaign points to a Titan try first ({b2.label})");
        g2.S.daily.titanTries = 0; g2.S.hardCleared = 3;
        var b3 = HomeNext.Best(g2);
        check(b3.kind == NextKind.Hard && b3.stage == 3, $"home button: then the next Hard stage ({b3.label})");
        g2.S.hardCleared = GameData.TotalStages;
        var b4 = HomeNext.Best(g2);
        check(b4.kind == NextKind.Dungeons || b4.kind == NextKind.Arena || b4.kind == NextKind.Replay, $"home button: then a dungeon run or an arena fight, else replaying ({b4.label})");
        int longest = new[] { b1, b2, b3, b4 }.Max(b => b.label.Length);
        check(longest <= 26, $"home button: labels stay short enough for one line (longest {longest} characters; the button also shrinks its text)");

        // Owner (2026-12-03): the campaign first; once it is done the Ember Orchard leads until Ashmira is awakened.
        var g6 = New(); g6.S.cleared = Game.OrchardKeyStage + 1; g6.Orchard.cleared = 36;   // 14-6 won, 15-1 to 15-6 still open
        var c1 = HomeNext.Best(g6);
        check(GameData.TotalStages > Game.OrchardKeyStage + 1 && c1.kind == NextKind.Campaign && c1.label == "Continue · Stage 15-1",
              $"home button: the campaign before the Orchard while any stage up to 15-6 is uncleared ({c1.label})");
        g6.S.cleared = GameData.TotalStages; g6.S.daily.titanTries = 3;
        var o1 = HomeNext.Best(g6);
        check(o1.kind == NextKind.Orchard && o1.stage == 36 && o1.label == "Continue · Orchard 37", $"home button: campaign done, the next Orchard stage leads, before a Titan try ({o1.label})");
        g6.Orchard.cleared = Game.OrchardStages; g6.Orchard.seeds = Game.SeedsToBuild;
        var o2 = HomeNext.Best(g6);
        check(o2.kind == NextKind.Orchard && o2.label == "Awaken Ashmira", $"home button: with 100 seeds, awaken Ashmira ({o2.label})");
        g6.BuildMythical();
        var o3 = HomeNext.Best(g6);
        check(o3.kind == NextKind.Titan, $"home button: once Ashmira is awakened, back to the Titan, Hard mode, dungeons, arena, replay ({o3.label})");
        check(HomeNext.Countdown(now) == "4h 40m" && HomeNext.Countdown(new DateTime(2026, 12, 3, 23, 35, 0, DateTimeKind.Utc)) == "25m" && HomeNext.Countdown(new DateTime(2026, 12, 3, 23, 0, 30, DateTimeKind.Utc)) == "1h"
              && HomeNext.Countdown(new DateTime(2026, 12, 3, 18, 48, 0, DateTimeKind.Utc)) == "5h 12m" && HomeNext.Countdown(new DateTime(2026, 12, 4, 0, 57, 0, DateTimeKind.Utc)) == "23h 3m",
              $"daily reset countdown: hours and minutes to the real UTC-midnight reset, \"5h 12m\"; just after the reset \"23h 3m\", never \"24h\" (build 715) ({HomeNext.Countdown(now)})");
        var g3 = New();
        foreach (var q in GameData.DailyQuests) { g3.S.daily.win = g3.S.daily.summon = g3.S.daily.upgrade = g3.S.daily.titan = 99; }
        g3.S.daily.cWin = g3.S.daily.cSummon = g3.S.daily.cUpgrade = g3.S.daily.cTitan = true;
        bool beforeAll = HomeNext.QuestsAllDone(g3); g3.S.daily.cAll = true;
        check(!beforeAll && HomeNext.QuestsAllDone(g3) && HomeNext.QuestsDoneLine(now) == "All done · resets in 4h 40m", "daily quests: collapse to \"All done · resets in 4h 40m\" only once every quest is claimed");

        var g4 = New(); var tomorrow = HomeNext.TomorrowReward(g4); g4.ClaimLogin();
        check(tomorrow.ToString() == Calendar.CellReward(2).ToString() && HomeNext.TomorrowReward(g4).ToString() == Calendar.CellReward(2).ToString()
              && HomeNext.LoginWaitLine(g4, now) == $"Tomorrow in 4h 40m: {Calendar.CellReward(2)}",
              $"login: once claimed, a countdown and tomorrow's calendar reward ({HomeNext.LoginWaitLine(g4, now)})");
        var g4b = New(); g4b.S.loginDay = 6; g4b.S.loginLast = g4b.Today;   // day 6 claimed today: tomorrow is Selene's milestone day
        check(HomeNext.TomorrowDay(g4b) == 7 && HomeNext.LoginWaitLine(g4b, now).EndsWith(GameData.Hero(Calendar.MilestoneOn(7).Hero).Name),
              $"login: a milestone day tomorrow names its hero ({HomeNext.LoginWaitLine(g4b, now)})");

        var g5 = New(); g5.S.cleared = 18; g5.S.daily.titanTries = 3;
        check(HomeNext.TrialsClaimable(g5) == 0 && HomeNext.TrialsWaiting(g5), "trials tab: tries waiting are a neutral dot, not a red count");
        g5.EnsureModes().arena.pendingTier = "Silver";
        check(HomeNext.TrialsClaimable(g5) == 1, "trials tab: red only when there is something to claim (the Arena's weekly reward)");
        check(new[] { "gold", "worn", "mystic", "radiant", "essence", "tomes" }.All(k => HomeNext.CurrencyInfo(k).Contains(": ") && HomeNext.CurrencyInfo(k).Length > 30),
              "currency chips: each says what it is and where more comes from");

        // Client wiring (Unity code can't run here).
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "stage A: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string app = Src("App.cs"), home = Src("Screens.cs"), ui = Src("Ui.cs"), bars = Src("BattleController.Bars.cs");
        check(home.Contains("HomeNext.Best(G)") && home.Contains("Ui.FitSize(label") && home.Contains("case NextKind.Orchard: Go(ScreenId.Orchard)"), "home button: the best next thing, its label fitted to one line");
        check(home.Contains("HomeNext.QuestsAllDone(G)") && home.Contains("DonePlate(qb,") && home.Contains("DonePlate(cb, \"Claimed\", true)") && home.Contains("HomeNext.LoginWaitLine(")
              && ui.Contains("public static void StatePlate(") && ui.Contains("Skin.DrawButton(r, SkinName(Kind.Secondary), false)") && !home.Contains("Ui.Round(r, Ui.DisabledPlate")
              && home.Contains("bool scroll = contentH > list.height + 0.5f;") && home.Contains("bh = UiLayout.QuestRowH - UiLayout.QuestPlateGap"),
              "home: quests collapse when done; in-progress, Done and Claimed keep the painted frame (dimmed with a check when done), one plate per row with a gap, and the list scrolls before a row is cut (build 715)");
        check(app.Contains("(Icons.Cur.Tome, (long)G.S.tomes, \"tomes\")") && app.Contains("Toast(HomeNext.CurrencyInfo(key))"), "top bar: a Skill Tomes chip; a tap on a chip says what it is and where to get more");
        check(!home.Contains("\"Settings\", Ui.Kind.Chip") && app.Contains("OpenSettings();"), "settings: one entry (the top bar's menu button)");
        check(app.Contains("HomeNext.TrialsClaimable(G)") && app.Contains("Ui.NeutralDot("), "trials tab: a neutral dot for tries waiting, the red badge only to claim");
        check(ui.Contains("public static void Hint(Rect r, string text)") && ui.Contains("Hint(r, ElementHint(e))") && bars.Contains("Ui.Hint(ir, StatusIcons.Describe(type))") && app.Contains("Ui.OnHint ??= Toast"),
              "hints: press and hold an element badge, a status icon, an intent icon or the BOSS badge to see what it is");
    }
}
