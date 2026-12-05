// Play telemetry and the playtest loop (Core/Telemetry.cs, Core/Playtest.cs, Client/TelemetryHooks.cs, Client/Feedback.cs,
// Client/ConsentScreen.cs; design docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md): nothing is sent, nothing records
// by default, events carry only listed fields with safe values, crash hashes are stable and message-free, sessions and
// limits behave, the feedback store keeps the newest reports, and the weekly summary reads them back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class TelemetryTests
{
    sealed class FakeClock { public double T; public long Unix = 1_796_000_000; }

    static (Telemetry tel, MemorySink sink, FakeClock clock) Make(bool local)
    {
        var c = new FakeClock(); var s = new MemorySink();
        var t = new Telemetry(s, () => c.T, () => c.Unix + (long)c.T) { LocalLog = local };
        return (t, s, c);
    }

    public static void Run(Action<bool, string> check)
    {
        // ---------- off by default, nothing sent ----------
#pragma warning disable CS0162
        check(TelemetryConfig.Upload == false, "telemetry: upload is compiled off (an upload service is an owner action)");
#pragma warning restore CS0162
        check(!Telemetry.ShouldAsk(ConsentState.Unasked, 0), "telemetry: no consent screen while nothing can be uploaded");
        check(Telemetry.ShouldAsk(ConsentState.Unasked, 0, true) && !Telemetry.ShouldAsk(ConsentState.Granted, TelemetryConfig.PolicyVersion, true)
              && !Telemetry.ShouldAsk(ConsentState.Declined, TelemetryConfig.PolicyVersion, true) && Telemetry.ShouldAsk(ConsentState.Granted, TelemetryConfig.PolicyVersion - 1, true),
              "telemetry: with an upload, ask once per wording version (a yes or no to an older wording asks again)");
        {
            var (t, s, _) = Make(false);
            t.Consent = ConsentState.Granted; t.ConsentVersion = TelemetryConfig.PolicyVersion;
            t.BeginSession(700, false, "High", 8000, 34, true);
            bool tracked = t.Track(TelemetryEvents.StageStart, "mode", "stage", "stage", 3, "power", 1200, "team", 4);
            check(!t.Recording && !t.UploadAllowed && !tracked && s.Events.Count == 0 && t.Error("Exception", "NullReferenceException: x", "at A.B ()", "home") == false,
                  "telemetry: with the play log off, even a stored yes records nothing (upload is off)");
        }

        // ---------- the play log records, in a fixed format ----------
        {
            var (t, s, c) = Make(true);
            t.BeginSession(701, false, "High", 7900, 34, false);
            c.T = 12;
            t.Track(TelemetryEvents.StageStart, "mode", "stage", "stage", 14, "power", 23456, "team", 5);
            c.T = 75.4;
            t.Track(TelemetryEvents.StageWin, "mode", "stage", "stage", 14, "secs", 63);
            check(s.Events.Count == 3 && t.Dropped == 0 && s.Events[0].Name == TelemetryEvents.SessionStart, "telemetry: the play log records session start, stage start and win");
            check(s.Events[0].ToJsonLine() == "{\"e\":\"session_start\",\"t\":1796000000,\"s\":1,\"n\":1,\"build\":701,\"store\":0,\"tier\":\"high\",\"ram_gb\":8,\"api\":34,\"first\":0,\"day\":0}",
                  "telemetry: one JSON line per event, fixed key order, invariant numbers, rounded memory, lower-case tokens " + s.Events[0].ToJsonLine());
            check(s.Events[2].ToJsonLine() == "{\"e\":\"stage_win\",\"t\":1796000075,\"s\":1,\"n\":3,\"mode\":\"stage\",\"stage\":14,\"secs\":63}", "telemetry: stage win line " + s.Events[2].ToJsonLine());
        }

        // ---------- validation: only listed fields, only safe values ----------
        {
            var (t, s, _) = Make(true);
            var bad = new List<(string ev, object[] kv, string why)>
            {
                ("player_name", new object[] { "feature", "x" }, "unknown event"),
                (TelemetryEvents.StageStart, new object[] { "mode", "stage", "name", "bob" }, "unlisted field"),
                (TelemetryEvents.FeatureFirstUse, new object[] { "feature", "me@example.com" }, "email-like value"),
                (TelemetryEvents.FeatureFirstUse, new object[] { "feature", "hello there" }, "free text with a space"),
                (TelemetryEvents.FeatureFirstUse, new object[] { "feature", "a5551234567" }, "a long digit run"),
                (TelemetryEvents.FeatureFirstUse, new object[] { "feature", "Campaign" }, "upper case (tokens are lower case)"),
                (TelemetryEvents.FeatureFirstUse, new object[] { "feature", new string('a', 33) }, "too long"),
                (TelemetryEvents.StageStart, new object[] { "mode", "stage", "stage", "12" }, "a number sent as text"),
                (TelemetryEvents.StageStart, new object[] { "mode", "stage", "stage", 99_000_000 }, "a number out of range"),
                (TelemetryEvents.StageStart, new object[] { "mode", "stage", "mode", "hard" }, "a field twice"),
                (TelemetryEvents.StageStart, new object[] { "mode" }, "odd key/value list"),
            };
            var leaked = bad.Where(b => t.Track(b.ev, b.kv)).Select(b => b.why).ToList();
            check(leaked.Count == 0 && s.Events.Count == 0 && t.Dropped == bad.Count,
                  "telemetry: refuses unknown events, unlisted fields, emails, free text, digit runs, upper case, long, mistyped and repeated values " + string.Join(", ", leaked));
            check(TelemetryEvents.Fields.All(kv => kv.Value.All(f => Telemetry.TokenOk(f))) && TelemetryEvents.Features.All(Telemetry.TokenOk) && TelemetryEvents.Features.Distinct().Count() == TelemetryEvents.Features.Length,
                  "telemetry: every field and feature name is itself a valid token");
            check(Telemetry.Token("NullReferenceException") == "nullreferenceexception" && Telemetry.Token("Orchard 3!") == "orchard3" && Telemetry.Token("") == "none" && Telemetry.Token("@@@") == "none",
                  "telemetry: Token lower-cases and strips everything outside the safe alphabet");
        }

        // ---------- crash hashes ----------
        {
            string unityA = "Sigilbound.Client.CharacterView.Attack (UnityEngine.Vector3 dir) (at Assets/Sigilbound/Client/CharacterView.cs:412)\nSigilbound.Client.BattleController+<Turn>d__57.MoveNext () (at Assets/Sigilbound/Client/BattleController.cs:880)\nUnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress) (at <a1b2c3>:0)";
            string unityB = unityA.Replace(":412", ":418").Replace("d__57", "d__61").Replace(":880", ":901").Replace("<a1b2c3>", "<ffeedd>");
            string other = unityA.Replace("CharacterView.Attack", "CharacterView.Idle");
            var a = CrashHash.Of("NullReferenceException: Object reference not set to an instance of an object (hero Ysolde)", unityA);
            var b = CrashHash.Of("NullReferenceException: Object reference not set to an instance of an object (hero Corvan)", unityB);
            var o = CrashHash.Of("NullReferenceException: x", other);
            check(a.Hash == b.Hash && a.Hash.Length == 8 && a.Hash != o.Hash, $"telemetry: the same bug hashes the same across builds (line numbers, state-machine ordinals, module ids), a different frame differs ({a.Hash} {b.Hash} {o.Hash})");
            check(a.ExceptionType == "NullReferenceException" && a.TopFrame == "CharacterView.Attack", $"telemetry: crash type and top frame come from code names ({a.ExceptionType}, {a.TopFrame})");
            var net = CrashHash.Of("System.InvalidOperationException: Sequence contains no elements", "   at System.Linq.Enumerable.First[TSource](IEnumerable`1 source) in /_/src/Enumerable.cs:line 12\n   at Sigilbound.Core.Game.Summon(Shard s, Int32 n) in C:\\Users\\someone\\SigilBound\\Core\\Game.cs:line 300");
            var net2 = CrashHash.Of("System.InvalidOperationException: Sequence contains no elements", "   at System.Linq.Enumerable.First[TSource](IEnumerable`1 source) in /_/src/Enumerable.cs:line 99\n   at Sigilbound.Core.Game.Summon(Shard s, Int32 n) in /home/runner/work/Core/Game.cs:line 310");
            check(net.Hash == net2.Hash && net.ExceptionType == "InvalidOperationException", "telemetry: .NET stack format too: file paths (which could hold a user name) and line numbers don't change the hash");

            var (t, s, _) = Make(true);
            int recorded = Enumerable.Range(0, 6).Count(_ => t.Error("Exception", "NullReferenceException: secret player text", unityA, "Battle"));
            var line = s.Events.Last().ToJsonLine();
            check(recorded == TelemetryConfig.MaxSameErrorPerSession && !s.Events.Any(e => e.ToJsonLine().Contains("secret")) && line.Contains("\"kind\":\"nullreferenceexception\"") && line.Contains("\"where\":\"characterview.attack\"") && line.Contains("\"screen\":\"battle\"") && line.Contains("\"repeat\":3"),
                  "telemetry: errors keep type, hash, frame and screen, never the message, at most 3 times per hash per session " + line);
        }

        // ---------- sessions and limits ----------
        {
            var (t, s, c) = Make(true);
            t.BeginSession(1, false, "Low", 4000, 30, false);
            c.T = 100; t.Background(); c.T = 100 + 600; check(!t.Foreground(), "telemetry: back within 30 minutes is the same session");
            c.T = 900; t.Background(); c.T = 900 + TelemetryConfig.NewSessionAfterSec + 1;
            bool fresh = t.Foreground();
            var end = s.Events.Last();
            check(fresh && end.Name == TelemetryEvents.SessionEnd && end.ToJsonLine().Contains("\"secs\":300"),
                  "telemetry: a long absence ends the session at the moment it went to the background, without the background time " + end.ToJsonLine());
            t.BeginSession(1, false, "Low", 4000, 30, false);
            check(t.Session == 2 && s.Events.Last().Seq == 1, "telemetry: the next session numbers its events from 1");
            int n = 0; for (int i = 0; i < TelemetryConfig.MaxEventsPerSession + 50; i++) if (t.Track(TelemetryEvents.FeatureFirstUse, "feature", "campaign")) n++;
            check(n == TelemetryConfig.MaxEventsPerSession - 1, $"telemetry: at most {TelemetryConfig.MaxEventsPerSession} events per session ({n} + session start)");
        }
        {
            var (t, s, _) = Make(true);
            t.Summon("Mystic", new[] { "Common", "Rare", "Rare", "Epic", "Legendary", "Mythical", "Common", "Common", "Rare", "Common" });
            check(s.Events.Last().ToJsonLine().EndsWith("\"shard\":\"mystic\",\"count\":10,\"common\":4,\"rare\":3,\"epic\":1,\"legendary\":1,\"mythical\":1,\"banner\":\"standard\"}"), "telemetry: summons are counted by rarity " + s.Events.Last().ToJsonLine());
        }
        {
            // Live-ops (live-ops-plan.md): stable event ids are valid tokens; a rate-up banner tags its summons.
            var (t, s, _) = Make(true);
            bool ok = t.Track(TelemetryEvents.LiveOpsOpen, "id", "hunt-1-zephyrine") && t.Track(TelemetryEvents.LiveOpsStart, "id", "hunt-1-zephyrine")
                && t.Track(TelemetryEvents.LiveOpsClaim, "id", "hunt-1-zephyrine", "reward", "hunt_hero")
                && t.Track(TelemetryEvents.LiveOpsEnd, "id", "bossrush-2", "result", "partial", "depth", 14, "season_tier", 0)
                && t.Summon("Radiant", new[] { "Epic" }, "rateup-1-zephyrine");
            check(ok && t.Dropped == 0 && s.Events.Last().ToJsonLine().EndsWith("\"banner\":\"rateup-1-zephyrine\"}") && s.Events[s.Events.Count - 2].ToJsonLine().Contains("\"depth\":14"),
                  "telemetry: live-ops open, start, claim and end with stable ids, and summons tagged with their banner");
        }

        // ---------- first use, local log retention ----------
        {
            var f = new FeatureFirstUse("summon,titan");
            check(!f.Mark("summon") && f.Mark("orchard") && !f.Mark("orchard") && !f.Mark("not_a_feature") && new FeatureFirstUse(f.Stored).Has("orchard"),
                  "telemetry: a feature's first use fires once per install, unknown names never, and the list survives a restart");
            long now = 1_796_000_000; var lines = new List<string>();
            for (int d = 20; d >= 0; d--) for (int k = 0; k < 300; k++) lines.Add($"{{\"e\":\"x\",\"t\":{now - d * 86400L + k},\"s\":1,\"n\":{k}}}");
            var kept = LocalLogPolicy.Trim(lines, now);
            check(kept.Count == TelemetryConfig.LocalLogMaxLines && kept.All(l => LocalLogPolicy.TimeOf(l) >= now - TelemetryConfig.LocalLogMaxDays * 86400L) && kept.Last() == lines.Last(),
                  $"telemetry: the play log keeps the newest {TelemetryConfig.LocalLogMaxLines} lines and nothing older than {TelemetryConfig.LocalLogMaxDays} days");
        }

        // ---------- feedback store ----------
        {
            check(FeedbackStore.FolderName(new DateTime(2026, 12, 5, 9, 4, 7)) == "20261205-090407" && FeedbackStore.IsReportFolder("20261205-090407") && !FeedbackStore.IsReportFolder("notes") && !FeedbackStore.IsReportFolder("2026120x-090407"),
                  "feedback: one folder per report, named by its local time");
            var names = Enumerable.Range(0, 26).Select(i => FeedbackStore.FolderName(new DateTime(2026, 12, 1).AddMinutes(i * 37))).Reverse().Concat(new[] { "keep-me" }).ToList();
            var del = FeedbackStore.Prune(names);
            check(del.Count == 6 && del.All(d => string.CompareOrdinal(d, names.Where(FeedbackStore.IsReportFolder).OrderBy(x => x, StringComparer.Ordinal).ElementAt(6)) < 0) && !del.Contains("keep-me"),
                  $"feedback: the newest {FeedbackStore.Keep} reports stay, the oldest go, other folders are left alone");
            var head = FeedbackStore.Header("812", "looks", "Hero", true, "Kit the tester");
            var rh = FeedbackStore.ReadHeader("Sigilbound feedback\n" + head + "When: x\nNote:\nCategory: fake\n");
            check(rh["Category"] == "looks" && rh["Screen"] == "hero" && rh["Build"] == "812" && rh["Screenshot"] == "shot.jpg" && rh["Tester"] == "Kit the tester",
                  "feedback: the header lines read back, and a line inside the note can't override them");
            check(FeedbackStore.Header("1", "nonsense", "x", false, null).StartsWith("Category: other") && FeedbackStore.CleanNick("me@mail.com") == "" && FeedbackStore.CleanNick("555 123 4567") == "" && FeedbackStore.CleanNick("  Ana  ") == "Ana",
                  "feedback: an unknown kind is 'other'; a tester name that looks like an email or a phone number is dropped");
            check(FeedbackStore.Categories.Length == FeedbackStore.CategoryLabels.Length && FeedbackStore.Categories.All(Telemetry.TokenOk), "feedback: every kind has a label and a token");
        }

        // ---------- weekly summary ----------
        {
            var sum = new PlaytestSummary();
            sum.AddReport("Sigilbound feedback\n" + FeedbackStore.Header("812", "bug", "Battle", true, "Ana") + "When: 2026-12-03\nNote:\nThe Titan froze after its roar\nsecond line");
            sum.AddReport("Sigilbound feedback\n" + FeedbackStore.Header("815", "balance", "Campaign", false, null) + "Note:\nStage 2-3 is a wall");
            var (t, s, c) = Make(true);
            t.BeginSession(815, false, "High", 8000, 34, true);
            t.Track(TelemetryEvents.StageStart, "mode", "stage", "stage", 8, "power", 900, "team", 4); t.Track(TelemetryEvents.StageLose, "mode", "stage", "stage", 8, "secs", 70);
            t.Track(TelemetryEvents.StageStart, "mode", "stage", "stage", 8, "power", 950, "team", 4); t.Track(TelemetryEvents.StageQuit, "mode", "stage", "stage", 8, "secs", 20);
            t.Error("Exception", "NullReferenceException: x", "Sigilbound.Client.TitanBody.Roar () (at Assets/x.cs:1)", "Battle");
            t.Summon("Common", new[] { "Common", "Rare" });
            t.Track(TelemetryEvents.FeatureFirstUse, "feature", "campaign");
            c.T = 600; t.EndSession();
            sum.Logs.AddRange(s.Events.Select(e => e.ToJsonLine()));
            var md = sum.Markdown("2026-W49");
            check(md.Contains("# Playtest summary 2026-W49") && md.Contains("Builds played: 812, 815") && md.Contains("Reports: 2 (1 with a screenshot), from 1 named tester(s)") && md.Contains("median length 10.0 min"),
                  "playtest summary: at a glance (builds, reports, testers, session length)");
            check(md.Contains("**Bug** (1)") && md.Contains("[812 · battle] The Titan froze after its roar") && !md.Contains("second line") && md.Contains("**Balance** (1)"), "playtest summary: reports grouped by kind, first line of each note");
            check(md.Contains("| 2-3 | 2 | 0 | 1 | 1 |") && md.Contains("titanbody.roar on battle: 1x") && md.Contains("2 heroes from 1 pulls: common 1, rare 1"), "playtest summary: stage funnel, errors by hash, summons");
            check(md.Contains("## 6. Features nobody opened") && md.Contains("orchard") && !Regex.IsMatch(md.Split("## 6.")[1].Split("## 7.")[0], @"\bcampaign\b") && md.Contains("## 7. Decisions and actions"),
                  "playtest summary: features nobody opened, and the owner's decisions section");
        }

        // ---------- client wiring (source guards) ----------
        string root = AppContext.BaseDirectory;
        for (int k = 0; k < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); k++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "telemetry: client sources not found here (skipped)"); return; }
        string Src(string dir, string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", dir, f));
        string shots = Src("Client", "ShotsMode.cs");
        check(Regex.Matches(shots, @"yield return PlaytestScreens\(").Count == 3 && shots.Contains("snap(\"feedback\")") && shots.Contains("snap(\"consent\")"),
              "feedback: the feedback dialog and the consent question are shot in the desktop, phone and matrix tours (L139)");
        string hooks = Src("Client", "TelemetryHooks.cs"), fb = Src("Client", "Feedback.cs"), consent = Src("Client", "ConsentScreen.cs"), core = Src("Core", "Telemetry.cs"), play = Src("Core", "Playtest.cs");
        string app = Src("Client", "App.cs"), bc = Src("Client", "BattleController.cs"), screens = Src("Client", "Screens.cs"), set = Src("Client", "SettingsScreen.cs");
        var netApis = new[] { "UnityWebRequest", "WWW(", "HttpClient", "WebClient", "Socket", "TcpClient", "http://", "https://" };
        var ids = new[] { "deviceUniqueIdentifier", "AdvertisingId", "advertisingIdentifier", "GetAdvertisingId", "ANDROID_ID", "android_id", "IMEI" };
        var files = new[] { ("TelemetryHooks.cs", hooks), ("Feedback.cs", fb), ("ConsentScreen.cs", consent), ("Telemetry.cs", core), ("Playtest.cs", play) };
        var hitsNet = files.SelectMany(f => netApis.Where(n => f.Item2.Contains(n)).Select(n => f.Item1 + ":" + n)).ToList();
        var hitsId = files.SelectMany(f => ids.Where(n => f.Item2.Contains(n)).Select(n => f.Item1 + ":" + n)).ToList();
        check(hitsNet.Count == 0, "telemetry: no network code in the telemetry, feedback or consent files " + string.Join(", ", hitsNet));
        check(hitsId.Count == 0, "telemetry: no device or advertising ids anywhere in them " + string.Join(", ", hitsId));

        // Every Track call in the hooks uses only that event's listed fields (keys are the even arguments).
        var bad2 = new List<string>(); int calls = 0;
        foreach (Match m in Regex.Matches(hooks, @"T\.Track\(TelemetryEvents\.(\w+),(.*?)\);"))
        {
            calls++;
            var ev = (string)typeof(TelemetryEvents).GetField(m.Groups[1].Value).GetValue(null);
            var args = SplitTop(m.Groups[2].Value);
            for (int i = 0; i < args.Count; i += 2)
            {
                var key = args[i].Trim().Trim('"');
                if (!TelemetryEvents.Fields[ev].Contains(key)) bad2.Add(ev + "." + key);
            }
            if (args.Count % 2 != 0) bad2.Add(ev + ": odd argument count");
        }
        check(calls >= 6 && bad2.Count == 0, $"telemetry: the hooks' {calls} Track calls use only listed fields " + string.Join(", ", bad2));

        check(app.Contains("TelemetryHooks.SessionStart(_firstLaunch)") && app.Contains("TelemetryHooks.Pause(paused)") && app.Contains("TelemetryHooks.Quit()") && app.Contains("TelemetryHooks.FeatureOf(s)") && app.Contains("TelemetryHooks.Tick()"),
              "telemetry: App wires session start, pause, quit, first use per screen and the graphics tier poll");
        check(bc.Contains("TelemetryHooks.StageStart(spec.Mode, spec.Stage") && bc.Contains("TelemetryHooks.StageEnd(_b.Result == BattleResult.Victory ? \"win\" : \"lose\"") && bc.Contains("TelemetryHooks.StageEnd(\"quit\"") && bc.Contains("if (!_telQuit && _b.Result != BattleResult.None)"),
              "telemetry: battles log start, win or loss, and a retreat once as a quit (never also as a loss)");
        check(screens.Contains("TelemetryHooks.Summon(s.ToString(), res.Select(h => Hero(h.id).Rarity))"), "telemetry: summons log their rarities");
        check(hooks.Contains("if (_inHook ||") && hooks.Contains("never log from here"), "telemetry: the error hook can't feed on its own errors");
        check(hooks.Contains("if (!value) DeleteLocal();"), "telemetry: turning the play log off deletes it");

        // Store build (SB_STORE): no play log switch, the play log can't be on.
        var hooksStore = StoreBuildTests.Visible(hooks, true); var setStore = StoreBuildTests.Visible(set, true);
        check(hooksStore.Contains("LocalLog = false,") && !hooksStore.Contains("GetInt(PrefLocal") && !setStore.Contains("\"Play log\"") && StoreBuildTests.Visible(set, false).Contains("\"Play log\""),
              "telemetry: the Play Store build has no play log switch and never reads it; tester builds do");

        // Consent: equal buttons, honest text, asked through the queue, never first launch or battle.
        check(Regex.Matches(consent, @"ConsentText\.(Yes|No), Ui\.Kind\.Secondary").Count == 2 && consent.Contains("TelemetryHooks.SetConsent(false)") && consent.Contains("TelemetryHooks.SetConsent(true)"),
              "consent: Share and No thanks are the same kind of button, and each stores its answer");
        check(ConsentText.Never.Contains("advertising") && ConsentText.Later.Contains("Settings") && ConsentText.Details.Length >= 5 && ConsentText.Yes.Length <= 12 && ConsentText.No.Length <= 12,
              "consent: says what is never collected, where to change it, and lists what is shared; short answers that fit a button");
        var pc = new PopupContext { ConsentPending = true, OnHome = true, SinceClose = 5 };
        check(PopupQueue.Next(pc) == Popup.Consent && PopupQueue.Next(new PopupContext { ConsentPending = true, OnHome = true, SinceClose = 5, FirstLaunch = true }) == Popup.None
              && PopupQueue.Next(new PopupContext { ConsentPending = true, OnHome = true, SinceClose = 5, InBattle = true }) == Popup.None
              && PopupQueue.Next(new PopupContext { ConsentPending = true, SkyAskPending = true, OnHome = true, SinceClose = 5 }) == Popup.Consent
              && Array.IndexOf(PopupQueue.Order, Popup.Consent) == Array.IndexOf(PopupQueue.Order, Popup.SkyAsk) - 1,
              "consent: on Home only, never on a first launch or in battle, one at a time just before the sky question");
        check(app.Contains("ConsentPending = !NoSave && TelemetryHooks.ShouldAskConsent") && app.Contains("case Popup.Consent: ShowConsent()"), "consent: App asks the queue and shows the question");

        // Feedback: screenshot of the screen behind Settings, saved, pruned, shareable.
        check(set.Contains("CloseModal();") && set.Contains("StartCoroutine(Feedback.Capture(OpenFeedback))") && fb.Contains("WaitForEndOfFrame") && fb.Contains("FeedbackStore.ShotMaxWidth") && fb.Contains("EncodeToJPG"),
              "feedback: Settings closes first, the screen is captured at the end of the frame, scaled and saved as JPEG");
        check(fb.Contains("FeedbackStore.Prune(ListFolders())") && fb.Contains("systemCopyBuffer = text") && fb.Contains("android.intent.action.SEND") && fb.Contains("createChooser"),
              "feedback: newest reports kept, the text copied, and Share opens the system chooser (the tester picks the app)");
        // No new permission (minSdk 24): the picture goes through MediaStore only on Android 10+ (API 29), which needs none;
        // below that the share is text only. Nothing in the client or editor asks for storage access or adds a FileProvider.
        var permHits = Directory.GetFiles(Path.Combine(root, "Assets", "Sigilbound"), "*.cs", SearchOption.AllDirectories)
            .Where(f => { var t = File.ReadAllText(f); return t.Contains("WRITE_EXTERNAL_STORAGE") || t.Contains("READ_EXTERNAL_STORAGE") || t.Contains("READ_MEDIA_IMAGES") || t.Contains("FileProvider"); })
            .Select(Path.GetFileName).ToList();
        check(fb.Contains("GetStatic<int>(\"SDK_INT\") < 29) return null;") && fb.Contains("\"relative_path\", \"Pictures/Sigilbound\"") && permHits.Count == 0,
              "feedback: sharing the picture adds no Android permission (MediaStore on Android 10+, text only below) " + string.Join(", ", permHits));
        check(set.Contains("FeedbackStore.CategoryLabels") && set.Contains("\"Attach this screenshot\"") && set.Contains("\"Attach my play log\"") && set.Contains("DropFeedbackShot()"),
              "feedback: the dialog has a kind, picture, error, phone check and play log choices, and frees the picture");

        UploadChecks(check, root, hooks);
    }

    // ---------- the post-v1 upload (owner GO 2026-12-05; draft until then): Core/TelemetryUpload.cs, Client/TelemetryUpload.cs,
    // functions/api/t + functions-lib/telemetry-ingest.mjs ----------
    static void UploadChecks(Action<bool, string> check, string root, string hooks)
    {
#pragma warning disable CS0162
        check(TelemetryConfig.Upload == false && TelemetryConfig.Endpoint == "" && TelemetryConfig.IngestKey == "",
              "upload: still off (Upload false, no endpoint, no key in the repo); the owner sets it up after v1");
#pragma warning restore CS0162
        string id = "0123456789abcdef0123456789abcdef";
        check(TelemetryUploadPlan.IdOk(id) && !TelemetryUploadPlan.IdOk(id.ToUpperInvariant()) && !TelemetryUploadPlan.IdOk("me@example.com") && !TelemetryUploadPlan.IdOk(id + "0"),
              "upload: the only id is the 32-hex random install id");
        check(!TelemetryUploadPlan.Ready(false, "https://x.example/api/t", id) && !TelemetryUploadPlan.Ready(true, "", id) && !TelemetryUploadPlan.Ready(true, "http://x.example/api/t", id)
              && !TelemetryUploadPlan.Ready(true, "https://x.example/api/t", null) && TelemetryUploadPlan.Ready(true, "https://x.example/api/t", id),
              "upload: sends only with a yes, an https endpoint and an install id");
        var q = Enumerable.Range(0, 1000).Select(i => $"{{\"e\":\"feature_first_use\",\"t\":{1796000000 + i},\"s\":1,\"n\":{i},\"feature\":\"campaign\"}}").ToList();
        var body = TelemetryUploadPlan.NextBatch(q, id, out int n);
        check(n == TelemetryUploadPlan.MaxBatch && body.StartsWith("{\"v\":1,\"id\":\"" + id + "\",\"events\":[{\"e\":") && body.EndsWith("}]}") && System.Text.Encoding.UTF8.GetByteCount(body) <= TelemetryUploadPlan.MaxBytes
              && Json.Parse(body) is System.Collections.Generic.Dictionary<string, object> d && Json.Arr(d, "events").Count == n,
              $"upload: a batch is valid JSON with at most {TelemetryUploadPlan.MaxBatch} events under {TelemetryUploadPlan.MaxBytes / 1024} KB");
        var big = Enumerable.Range(0, 300).Select(i => "{\"e\":\"x\",\"pad\":\"" + new string('a', 400) + "\"}").ToList();
        TelemetryUploadPlan.NextBatch(big, id, out int nb);
        check(nb > 0 && nb < 300 && TelemetryUploadPlan.NextBatch(new List<string>(), id, out int n0) == null && n0 == 0, $"upload: the byte cap splits big batches ({nb} of 300 fit)");
        var capped = TelemetryUploadPlan.Cap(Enumerable.Range(0, 2500).Select(i => "{\"n\":" + i + "}").Concat(new[] { "", "garbage" }).ToList());
        check(capped.Count == TelemetryUploadPlan.MaxQueue && capped[0] == "{\"n\":500}" && capped.Last() == "{\"n\":2499}", "upload: the queue keeps the newest 2000 lines and drops junk");
        check(TelemetryUploadPlan.Classify(200, false) == UploadOutcome.Sent && TelemetryUploadPlan.Classify(400, false) == UploadOutcome.DropBatch && TelemetryUploadPlan.Classify(413, false) == UploadOutcome.DropBatch
              && TelemetryUploadPlan.Classify(403, false) == UploadOutcome.DropBatch && TelemetryUploadPlan.Classify(429, false) == UploadOutcome.Retry && TelemetryUploadPlan.Classify(503, false) == UploadOutcome.Retry
              && TelemetryUploadPlan.Classify(0, true) == UploadOutcome.Retry,
              "upload: sent on 2xx, dropped when the server will never take it, kept and retried when busy or offline");
        check(TelemetryUploadPlan.BackoffSec(0) == 0 && TelemetryUploadPlan.BackoffSec(1) == 60 && TelemetryUploadPlan.BackoffSec(3) == 240 && TelemetryUploadPlan.BackoffSec(40) == TelemetryUploadPlan.MaxRetrySec,
              "upload: back-off doubles from a minute up to six hours");
        check(TelemetryUploadPlan.ForgetPayload(id) == "{\"v\":1,\"id\":\"" + id + "\"}" && TelemetryUploadPlan.ForgetPayload("x") == null, "upload: forget sends only the install id");

        // The sender: tester builds only, no address or key in code, two headers, gated in the hooks.
        string upPath = Path.Combine(root, "Assets", "Sigilbound", "Client", "TelemetryUpload.cs");
        string up = File.ReadAllText(upPath);
        bool storeEmpty = StoreBuildTests.Visible(up, true).Split('\n').All(l => l.Trim().Length == 0 || l.TrimStart().StartsWith("//"));
        int headers = Regex.Matches(up, @"SetRequestHeader\(").Count;
        check(storeEmpty && !up.Contains("http://") && !up.Contains("https://") && headers == 2 && up.Contains("SetRequestHeader(\"content-type\"") && up.Contains("SetRequestHeader(\"x-sb-key\"")
              && !Regex.IsMatch(up, "deviceUniqueIdentifier|AdvertisingId|ANDROID_ID|SystemInfo\\.") ,
              "upload: Client/TelemetryUpload.cs is compiled out of the store build, has no address or key in code, sends two headers and no device data");
        var hooksStore = StoreBuildTests.Visible(hooks, true);
        check(hooks.Contains("TelemetryUploadPlan.Ready(T.UploadAllowed, TelemetryConfig.Endpoint, InstallId)") && !hooksStore.Contains("TelemetryUpload.Flush") && !hooksStore.Contains("TelemetryUpload.Forget")
              && hooks.Contains("ForgetAndDrop(InstallId); PlayerPrefs.DeleteKey(PrefInstallId);") && hooks.Contains("if (T != null && T.UploadAllowed) lock (_pendingUp)"),
              "upload: the hooks queue only with a yes, send only when Ready, never in the store build, and a no forgets the old id and drops the queue");

        // The server's event list is the game's (functions-lib/telemetry-ingest.mjs FIELDS and INT_FIELDS).
        string js = null;
        for (var dir = new DirectoryInfo(root); dir != null && js == null; dir = dir.Parent) { var p = Path.Combine(dir.FullName, "functions-lib", "telemetry-ingest.mjs"); if (File.Exists(p)) js = File.ReadAllText(p); }
        if (js == null) { check(true, "upload: functions-lib not found here (skipped)"); return; }
        var fieldsBlock = js.Substring(js.IndexOf("export const FIELDS = {", StringComparison.Ordinal)); fieldsBlock = fieldsBlock.Substring(0, fieldsBlock.IndexOf("};", StringComparison.Ordinal));
        var server = Regex.Matches(fieldsBlock, @"(\w+): \[([^\]]*)\]").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => Regex.Matches(m.Groups[2].Value, "'([^']+)'").Cast<Match>().Select(x => x.Groups[1].Value).ToArray());
        var ints = Regex.Matches(Regex.Match(js, @"INT_FIELDS = new Set\(\[([^\]]*)\]").Groups[1].Value, "'([^']+)'").Cast<Match>().Select(x => x.Groups[1].Value).ToHashSet();
        var diff = TelemetryEvents.Fields.Where(kv => !server.TryGetValue(kv.Key, out var f) || !f.SequenceEqual(kv.Value)).Select(kv => kv.Key)
            .Concat(server.Keys.Where(k => !TelemetryEvents.Fields.ContainsKey(k))).ToList();
        check(diff.Count == 0 && ints.SetEquals(TelemetryEvents.IntFields) && js.Contains($"SCHEMA_VERSION = {TelemetryUploadPlan.SchemaVersion}") && js.Contains($"MAX_EVENTS_PER_BATCH = {TelemetryUploadPlan.MaxBatch}"),
              "upload: the server accepts exactly the game's events, fields, integer fields, schema version and batch size " + string.Join(", ", diff));
        string tsPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)) ?? root, "functions", "api", "t", "[[path]].ts");   // root is the unity folder
        string ts = File.Exists(tsPath) ? File.ReadAllText(tsPath) : null;
        check(ts != null, "upload: functions/api/t/[[path]].ts exists");
        if (ts == null) return;
        check(!Regex.IsMatch(ts + js, "CF-Connecting-IP|cf-connecting-ip|x-forwarded-for|user-agent|request\\.cf|\\.cf\\.country", RegexOptions.IgnoreCase),
              "upload: the server never reads an IP address, user agent or country");
    }

    // Splits an argument list at top-level commas (not inside parentheses or quotes).
    static List<string> SplitTop(string s)
    {
        var r = new List<string>(); int depth = 0; bool q = false; int start = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '"' && (i == 0 || s[i - 1] != '\\')) q = !q;
            if (q) continue;
            if (c == '(' || c == '[') depth++; else if (c == ')' || c == ']') depth--;
            else if (c == ',' && depth == 0) { var part = s.Substring(start, i - start).Trim(); if (part.Length > 0) r.Add(part); start = i + 1; }
        }
        var last = s.Substring(start).Trim(); if (last.Length > 0) r.Add(last);
        return r;
    }
}
