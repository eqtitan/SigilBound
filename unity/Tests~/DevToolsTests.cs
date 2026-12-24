// The lock on Developer tools (owner decision tester-tools-262; Core/DevTools.cs, Client/App.DebugMenu.cs, App.Launch.cs):
// locked, wrong code, unlocked and locked again; what a report says after a cheat; and the finger holds. The real code is
// not here (nor anywhere in the repo): these tests use a lock of their own.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class DevToolsTests
{
    public static void Run(Action<bool, string> check)
    {
        var real = DevTools.Lock;
        DevTools.ResetForTests();
        try { LockRules(check, real); CheatsAndReports(check); AdminFights(check); AdminSave(check); }
        finally { DevTools.ResetForTests(); DevTools.Lock = real; }
        Holds(check);
        Wiring(check);
    }

    static DevLock TestLock(string code, int iterations = 50)
    {
        var salt = Encoding.ASCII.GetBytes("a test-only salt");
        return new DevLock(salt, iterations, DevLock.Sha(DevLock.Pbkdf2(Encoding.UTF8.GetBytes(code), salt, iterations)));
    }

    static void LockRules(Action<bool, string> check, DevLock real)
    {
        var pw = Encoding.UTF8.GetBytes("plain words here"); var salt = Encoding.ASCII.GetBytes("0123456789abcdef");
        bool same = true;
        foreach (int n in new[] { 1, 2, 777 }) same &= DevLock.Pbkdf2(pw, salt, n).SequenceEqual(Rfc2898DeriveBytes.Pbkdf2(pw, salt, n, HashAlgorithmName.SHA256, 32));
        check(same, "dev lock: the slow hash is standard PBKDF2-HMAC-SHA256");

        var gate = TestLock("four example words only"); DevTools.Lock = gate;
        check(!DevTools.Unlocked && !DevTools.Open("", "phone") && !DevTools.Open(null, "phone") && !DevTools.Open("1", "phone") && !DevTools.Open("true", "phone") && !DevTools.Open(Convert.ToBase64String(new byte[32]), "phone") && !DevTools.Unlocked,
            "dev lock: a new device is locked, and a made-up stored value doesn't open it");
        check(gate.Unlock("four example words", "phone") == null && gate.Unlock("", "phone") == null && gate.Unlock(null, "phone") == null && gate.Unlock("   ", "phone") == null && gate.Unlock("four example words only please", "phone") == null,
            "dev lock: a wrong, short or empty code is refused");
        string token = gate.Unlock("  Four  example words-ONLY ", "phone");
        check(token != null && !token.Contains("example") && DevTools.Open(token, "phone") && DevTools.Unlocked, "dev lock: the right code opens it, whatever the capitals and spaces");
        DevTools.Close();
        check(!DevTools.Unlocked, "dev lock: it can be locked again");
        check(!DevTools.Open(token, "another phone") && !DevTools.Unlocked, "dev lock: a token copied to another device doesn't open it");
        check(DevTools.Open(token, "phone"), "dev lock: the stored token opens the same device at the next start");
        DevTools.Close();
        DevTools.Lock = TestLock("a new code was made");
        check(!DevTools.Open(token, "phone"), "dev lock: a new code locks every device again");

        check(DevToolsCode.Iterations >= 200000 && Convert.FromBase64String(DevToolsCode.Salt).Length >= 16 && Convert.FromBase64String(DevToolsCode.Check).Length == 32,
            "dev lock: the shipped hash is salted and slow");
        check(new[] { "sigilbound", "developer", "password", "four example words only", "tester tools" }.All(g => real.Unlock(g, "phone") == null), "dev lock: obvious guesses don't open the shipped lock");
    }

    static void CheatsAndReports(Action<bool, string> check)
    {
        DevTools.ResetForTests(); DevTools.Lock = TestLock("four example words only");
        DevTools.SetGod(true); DevTools.SetOneHit(true); DevTools.SetSpeed(5);
        check(!DevTools.Use("gold") && !DevTools.God && !DevTools.OneHit && DevTools.Speed == 1f && DevTools.Note == "" && DevTools.State("screen Home") == "screen Home",
            "dev tools: locked, no cheat works and a report says nothing about cheats");
        var plain = Fight();
        DevTools.Open(DevTools.Lock.Unlock("four example words only", "d"), "d");
        check(DevTools.Note == "" && DevTools.State("screen Home") == "screen Home", "dev tools: unlocking alone isn't a cheat");
        check(Same(plain, Fight()), "dev tools: unlocked with nothing switched on, a battle plays out as before");
        DevTools.Use("gold"); DevTools.Use("gold"); DevTools.SetGod(true); DevTools.SetSpeed(9);
        var s = DevTools.State("screen Battle · battle Stage stage 4 floor 0 (running)");
        check(DevTools.God && DevTools.Speed == 5f && s.StartsWith("CHEATS USED this session (gold, god mode, battle speed) · screen Battle"), "dev tools: the State line opens with the cheats used: " + s);
        check(DevTools.State(null).StartsWith("CHEATS USED") && DevTools.State("").StartsWith("CHEATS USED"), "dev tools: the State line still says so when the rest can't be read");
        var god = Fight();
        check(god.allyLost == 0, "dev tools: god mode takes no damage once unlocked");
        DevTools.SetGod(false); DevTools.Close();
        check(DevTools.State("screen Home").StartsWith("CHEATS USED") && !DevTools.God && DevTools.Speed == 1f, "dev tools: locking again stops the cheats but the session's reports still say they were used");
        DevTools.ResetForTests();
        check(Same(plain, Fight()), "dev tools: locked again, a battle plays out as before");
    }

    // The Admin menu's battle buttons: refused while locked, and what they do once unlocked.
    static void AdminFights(Action<bool, string> check)
    {
        DevTools.ResetForTests(); DevTools.Lock = TestLock("four example words only");
        Battle Start() { var g = new Game(seed: 7); g.StartWith("ysolde"); return Battle.ForStage(g, 5); }
        var b = Start(); var hurt = b.Allies[0]; hurt.Hp = 1; hurt.Cds[1] = 3;
        DevTools.SetReady(true);
        check(!b.WinNow() && !b.RefillTeam() && !b.Over && hurt.Hp == 1 && hurt.Cds[1] == 3 && !DevTools.Ready, "admin menu: locked, it can't win a fight, heal the team or ready its skills");
        DevTools.Open(DevTools.Lock.Unlock("four example words only", "d"), "d");
        b.Allies[1].Hp = 0; b.Allies[1].Alive = false;
        check(b.RefillTeam(false) && hurt.Hp == 1 && hurt.Cds[1] == 0, "admin menu: skills can be readied without healing");
        check(b.RefillTeam() && hurt.Hp == hurt.MaxHp && b.Allies[1].Hp == 0 && !b.Allies[1].Alive, "admin menu: healing fills the living and leaves the fallen down");
        check(b.WinNow() && b.Over && b.Result == BattleResult.Victory && b.Waves.All(w => w.All(u => !u.Alive)) && !b.WinNow(), "admin menu: win this fight ends it as a victory, once");
        DevTools.SetReady(true);
        var c = Start(); var u = c.Allies[0]; int skill = Array.FindIndex(u.Template.Skills, s => s.Cooldown > 0);
        c.Act(u, skill, c.ValidTargets(u, skill).FirstOrDefault());
        bool ally = u.Cds[skill] == 0;
        var foe = c.Enemies.First(e => e.Template.Skills.Any(s => s.Cooldown > 1)); int fs = Array.FindIndex(foe.Template.Skills, s => s.Cooldown > 1);
        c.Act(foe, fs, c.ValidTargets(foe, fs).FirstOrDefault());
        check(ally && foe.Cds[fs] > 0, "admin menu: skills always ready is for the player's team only");
        DevTools.Close();
        check(!DevTools.Ready, "admin menu: locking switches skills always ready off");
    }

    sealed class Mem : ISaveStorage
    {
        public readonly System.Collections.Generic.Dictionary<string, string> D = new System.Collections.Generic.Dictionary<string, string>();
        public string Get(string k) => D.TryGetValue(k, out var v) ? v : ""; public void Set(string k, string v) => D[k] = v; public void Flush() { }
    }
    // The honest save: copied before the first cheat takes effect, never replaced by a later one, and put back whole.
    static void AdminSave(Action<bool, string> check)
    {
        DevTools.ResetForTests(); DevTools.Lock = TestLock("four example words only");
        var st = new Mem(); var g = new Game(seed: 7);
        check(!AdminBackup.Keep(st, g.S) && !AdminBackup.Has(st), "admin save: a game that hasn't started isn't kept");
        g.StartWith("ysolde"); g.S.gold = 1234; g.S.cleared = 3;
        DevTools.BeforeCheat = () => AdminBackup.Keep(st, g.S);
        DevTools.Use("gold"); check(!AdminBackup.Has(st), "admin save: nothing is copied while locked");
        DevTools.Open(DevTools.Lock.Unlock("four example words only", "d"), "d");
        if (DevTools.Use("gold")) g.S.gold += 100000;
        if (DevTools.Use("stages")) g.S.cleared = GameData.TotalStages;
        var old = AdminBackup.Read(st);
        check(old != null && old.gold == 1234 && old.cleared == 3 && old.heroes.Count == g.S.heroes.Count && old.started, "admin save: the copy is from before the first cheat, whatever came after");
        new SaveStore(st).Load(new DateTime(2026, 12, 24)); var store = new SaveStore(st); store.Load(new DateTime(2026, 12, 24)); store.Write(g.S); store.Write(old);
        check(AdminBackup.Has(st) && new SaveStore(st).Load(new DateTime(2026, 12, 24)).gold == 1234, "admin save: normal saving leaves the copy alone, and the copy loads as a normal save");
        st.Set(AdminBackup.Key, "{broken"); check(AdminBackup.Read(st) == null && AdminBackup.Has(st), "admin save: a copy that can't be read is refused and kept");
        AdminBackup.Drop(st); check(!AdminBackup.Has(st) && AdminBackup.Read(st) == null, "admin save: gone once it is put back");
    }

    static bool Same((BattleResult r, long allyLost) a, (BattleResult r, long allyLost) b) => a.r == b.r && a.allyLost == b.allyLost;
    static (BattleResult r, long allyLost) Fight()
    {
        var g = new Game(seed: 7); g.StartWith("ysolde");
        var b = Battle.ForStage(g, 0); var r = b.RunAuto();
        return (r, b.Allies.Sum(u => (long)(u.MaxHp - u.Hp)));
    }

    static void Holds(Action<bool, string> check)
    {
        const float dt = 1f / 60f;
        // Each step: fingers down, how far one slid (dp), for how long. Returns how often it fired.
        int Play(int fingers, params (int n, float dp, float secs)[] steps)
        {
            var h = new HoldGesture(fingers); int fired = 0;
            foreach (var (n, dp, secs) in steps) for (float t = 0; t < secs; t += dt) if (h.Step(n, dp, dt)) fired++;
            return fired;
        }
        check(Play(3, (1, 0, 0.03f), (2, 0, 0.05f), (3, 6, 2f), (0, 0, 0.1f)) == 1, "holds: three fingers held still open feedback once");
        check(Play(3, (3, 0, 0.4f), (0, 0, 0.1f)) == 0 && Play(3, (1, 0, 5f)) == 0 && Play(3, (2, 0, 5f)) == 0 && Play(3, (1, 80, 1f), (0, 0, 0.1f), (1, 0, 0.1f)) == 0, "holds: taps, drags and one or two resting fingers don't");
        check(Play(3, (2, 0, 1f), (3, 0, 2f)) == 0, "holds: two thumbs already on the screen and a third finger doesn't");
        check(Play(3, (3, 0, 0.1f), (3, 60, 1.5f)) == 0, "holds: a three-finger swipe (the phone's own screenshot) doesn't");
        check(Play(3, (3, 0, 0.1f), (4, 0, 2f), (3, 0, 2f)) == 0 && Play(4, (3, 0, 0.1f), (4, 0, 2f)) == 1, "holds: four fingers are never taken for three");
        check(Play(4, (3, 0, 3f)) == 0 && Play(4, (5, 0, 3f)) == 0, "holds: three or five fingers are never taken for four");
        check(Play(3, (3, 0, 0.3f), (2, 0, 0.1f), (3, 0, 2f)) == 0 && Play(3, (3, 0, 2f), (0, 0, 0.1f), (3, 0, 2f)) == 2, "holds: all fingers lift before it can fire again");
        var slow = new HoldGesture(3);
        check(!slow.Step(3, 0, 2f) && !slow.Step(0, 0, dt), "holds: one frozen frame can't turn a three-finger tap into a hold");
        var paused = new HoldGesture(3); bool none = true; for (int i = 0; i < 100; i++) none &= !paused.Step(3, 0, 0f);
        check(none, "holds: a stopped clock doesn't count as holding");
    }

    static void Wiring(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", f)).Replace("\r\n", "\n");
        string menu = Src("Client/App.DebugMenu.cs"), launch = Src("Client/App.Launch.cs"), quick = Src("Client/App.QuickFeedback.cs"), set = Src("Client/SettingsScreen.cs"), fb = Src("Client/Feedback.cs"), phone = Src("Client/PhoneCheckRun.cs");
        string Body(string s, string from) { int a = s.IndexOf(from, StringComparison.Ordinal); int b = a < 0 ? -1 : s.IndexOf("\n        }\n", a, StringComparison.Ordinal); return a < 0 || b < 0 ? "" : s.Substring(a, b - a); }

        check(Body(menu, "void UpdateDebugMenu()").Contains("if (!DevTools.Unlocked) return;\n            bool go") && Body(menu, "void OpenDebugMenu()").Contains("if (!DevTools.Unlocked) return;") && Body(menu, "string DebugApply(string key)").Contains("!DevTools.Use(key)) return null;"),
            "dev tools: F2, four fingers, the menu itself and every cheat ask the lock");
        check(Regex.IsMatch(set, @"if \(DevTools\.Unlocked\)[^\n]*\n\s*\{\n\s*SettingRow\(ref y, b, ""Admin menu""") && set.Contains("VersionHold(new Rect("), "dev tools: the Settings row shows only when unlocked; the version line is the way in");
        check(launch.Contains("static bool LaunchAny() => DevTools.Unlocked && LaunchAsked();") && Regex.Matches(launch, @"if \(!LaunchAny\(\)\)").Count == 2 && Regex.IsMatch(Body(launch, "void ApplyLaunchEarly()"), @"RestoreDevTools\(\);[^\n]*\n\s*if \(!LaunchAny\(\)\)"),
            "dev tools: every -sbDev launch flag is ignored while locked");
        check(new[] { "loaded save", "fixed seed", "new game", "started battle" }.All(w => launch.Contains($"DevTools.Use(\"{w}\")")), "dev tools: launch flags that change play are on the record for reports");
        check(!quick.Contains("Unlocked"), "quick feedback: works for every tester, unlocked or not");
        check(Body(set, "void StartFeedback()").Contains("if (PrivateOnScreen()) { OpenFeedback(null);") && quick.Contains("FriendsScreen(Screen) || Time.unscaledTime < _privateUntil") && launch.Contains("if (PrivateOnScreen())")
              && !Regex.IsMatch(Src("Client/Online.cs") + Src("Client/FriendsScreens.cs"), @"(?<!Private)Toast\(") && Src("Client/Online.cs").Contains("PrivateToast("),
            "quick feedback: no picture of the Friends screens, or while a message from them (a name, a friend code) is showing");
        var battle = Src("Client/BattleController.cs");
        check(Regex.Matches(battle, @"PlaySpeed\b").Count == 4 && !Regex.IsMatch(battle, @"timeScale = [^;]*settings\.speed") && Body(menu, "void LockDevTools()").Contains("Battle.HoldForWindow();"),
            "dev tools: the speed boost holds through pause and the speed button, and ends when the tools are locked");
        check(Body(fb, "public static string Report(").Contains("\"State: \" + DevTools.State(Where())") && phone.Contains("\\nState: \" + DevTools.Note"), "dev tools: feedback and phone-check reports carry the State line");
        check(Body(menu, "void RestoreDevTools()").Contains("DevTools.BeforeCheat = KeepHonestSave;") && menu.Contains("if (!NoSave &&") && Body(menu, "void DrawAdminButton()").Contains("if (!DevTools.Unlocked ||") && Body(menu, "void AdminFight(BattleSpec spec)").Contains("if (!DevTools.Use("),
            "admin menu: the save is kept before the first cheat; the ADMIN button and the jumps ask the lock");
        // Nothing typed or stored is logged or shown.
        var talk = (menu + launch).Split('\n').Where(l => Regex.IsMatch(l, @"Debug\.Log|Toast\(|Ui\.Text\(|_adminNote = "))
            .Select(l => Regex.Replace(l, @"(?<!\$)""[^""]*""", "\"\"")).ToList();   // plain words in a message don't count; what is put into it does
        check(talk.Count > 5 && !talk.Any(l => Regex.IsMatch(l, @"\b(typed|token|_devCode|device|DevDevice|check\.Result)\b")), "dev lock: the code, the token and the device id are never logged or shown");
        check(Regex.IsMatch(menu, @"_devCode = Ui\.Field\([^\n]*, DevCodeMax, false, true,") && Src("Client/Ui.cs").Contains("GUI.PasswordField("), "dev lock: the code box hides what is typed");
    }
}
