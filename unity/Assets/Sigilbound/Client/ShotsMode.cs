// Screenshot mode, so the game can be checked visually without a phone. Started only by the
// command-line argument -sbShots=<folder> (or "-sbShots <folder>"). It starts a fresh throwaway
// game (nothing is saved, the real save is never read or written), walks the main screens and a
// short auto battle, writes a PNG of each to the folder, prints "SBSHOTS DONE <n>" and quits.
// Add -sbShotsScenes for the campaign scene tour as well (SceneTour: every chapter's stops 1, 3 and 6 in battle
// and its lair reveal, plus two Hard lairs by night). It adds several minutes on software GL, so the per-commit CI
// smoke leaves it off; the workflow's "scenes" input (workflow_dispatch) turns it on.
// Used by tools/unity-shots.sh on the Linux preview build (see docs/sigilbound/PLAN.md, step 3).
using System;
using System.Collections;
using System.Linq;
using System.IO;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        public static bool NoSave;   // set by the screenshot mode: Save() does nothing
        // Started with -sbShots: true from the very first frame (App.Awake builds the arena before the tour starts),
        // so the sky (SkySun) is on the tour's fixed clock in every shot, the intro included.
        static bool? _inShots;
        public static bool InShots => _inShots ??= !string.IsNullOrEmpty(ShotsArg());
        int _shotCount;
        // Budget gate (PerfBudgets): lines checked, limits broken; render counters for draws/batches/SetPass (release players have them).
        int _budgetChecked, _budgetOver; bool _budgetSummaryDone;
        Unity.Profiling.ProfilerRecorder _recDraws, _recBatches, _recSetPass;
        // SBBUDGET's render counters (L412 round 7): every frame's value, and the frames that also rendered off screen (a capture,
        // a readback, SceneFloor's with/without pair). LogBudget keeps the worst clean frame (PerfBudgets.CleanWorst).
        readonly System.Collections.Generic.List<(int frame, long value)> _bDraws = new System.Collections.Generic.List<(int frame, long value)>(), _bBatches = new System.Collections.Generic.List<(int frame, long value)>(), _bSetPass = new System.Collections.Generic.List<(int frame, long value)>();
        readonly System.Collections.Generic.List<(int from, int to)> _offscreen = new System.Collections.Generic.List<(int from, int to)>();
        // A frame that renders off screen: from `from` (default this frame) to two frames on, so a counter landing a frame
        // late is still excluded.
        void MarkOffscreen(int from = -1)
        {
            int f = Time.frameCount; _offscreen.RemoveAll(r => r.to < f - 64); _offscreen.Add((from < 0 ? f : from, f + 2));
        }
        // L412 round 8 (proof 50433533258: boss-staged frames=366,183,177,...; 03cab192's 200,183,...): the oldest frame of the
        // window was not the shot's. A slow CI player draws fewer than 8 frames in Shot's 0.8 s settle, so the window reached
        // back to the frame the caller set the shot up in (new state drawn for the first time) and before it. Now a shot's
        // window starts after its setup frame plus one (_windowFrom), and every sample carries why it was left out or is
        // suspect (SBBUDGET-FRAMES): cap = a capture or readback, setup = before the shot's window, cam = the camera's
        // projection or viewport changed (re-setup), cams = more than one camera rendered; slow/ts are logged only.
        int _windowFrom = int.MinValue;
        readonly System.Collections.Generic.Dictionary<int, string> _frameWhy = new System.Collections.Generic.Dictionary<int, string>();
        Matrix4x4 _lastProj; Rect _lastRect; float _lastTs = -1;
        void MarkShotSetup() { _windowFrom = Time.frameCount + 2; }
        void EnsureBudgetSampler()
        {
            if (_recDraws.Valid) return;
            _recDraws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            _recBatches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
            _recSetPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += (ctx, c) => NoteRender(c);
            Camera.onPreRender += c => { if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) NoteRender(c); };
            StartCoroutine(BudgetSampler());
        }
        // L412 round 9: every camera render, per frame (PerfBudgets.ExtraRender reads them): the positive signal that catches
        // an off-screen render nobody marked (a glow readback camera, a supersized capture, a camera rendered twice).
        readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<(string cam, bool toScreen)>> _renders = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<(string cam, bool toScreen)>>();
        void NoteRender(Camera c)
        {
            if (c == null || c.cameraType != CameraType.Game) return;
            if (c == Arena.Cam) _battleRenders++;   // round 10: renders since the last recorder read
            int f = Time.frameCount;
            if (!_renders.TryGetValue(f, out var l)) { l = new System.Collections.Generic.List<(string cam, bool toScreen)>(); _renders[f] = l; _renders.Remove(f - 64); }
            l.Add((c.name, c.targetTexture == null));
        }
        int _battleRenders, _carryDraws, _carryBatches, _carrySetPass;
        readonly System.Collections.Generic.Dictionary<int, int> _sampleRenders = new System.Collections.Generic.Dictionary<int, int>();
        int CleanCount() => PerfBudgets.CleanWorst(_bDraws, _offscreen, PerfBudgets.BudgetWindow, _windowFrom).used.Count;
        // Round 10: a shot waits until its window holds BudgetMinClean clean samples (a slow player needs longer than 0.8 s);
        // only on a still picture (Shot's settle, or a frozen ShotNow), so what is captured does not change.
        IEnumerator BudgetSettle()
        {
            EnsureBudgetSampler();
            for (float until = Time.realtimeSinceStartup + 6f; CleanCount() < PerfBudgets.BudgetMinClean && Time.realtimeSinceStartup < until; ) yield return null;
        }
        IEnumerator BudgetSampler()
        {
            while (_recDraws.Valid)
            {
                yield return null;
                int f = Time.frameCount - 1;   // the frame the counters last finished
                var why = new System.Text.StringBuilder();
                var cam = Arena.Cam;
                if (Camera.allCamerasCount > 1) { why.Append("cams" + Camera.allCamerasCount + " "); MarkOffscreen(f); }
                if (cam != null)
                {
                    var proj = cam.projectionMatrix; var rect = cam.pixelRect;
                    if (_lastTs >= 0 && rect != _lastRect) { why.Append("viewport "); MarkOffscreen(f); }   // a re-set-up camera
                    else if (_lastTs >= 0 && proj != _lastProj) why.Append("lens ");   // a zoom or pull: logged only
                    _lastProj = proj; _lastRect = rect;
                }
                if (_lastTs >= 0 && !Mathf.Approximately(_lastTs, Time.timeScale)) why.Append("ts ");
                _lastTs = Time.timeScale;
                if (Time.unscaledDeltaTime > 0.1f) why.Append($"slow{Time.unscaledDeltaTime * 1000:0} ");
                if (_renders.TryGetValue(f, out var rl)) { var extra = PerfBudgets.ExtraRender(rl); if (extra != null) { why.Append("render:" + extra + " "); MarkOffscreen(f); } }
                _frameWhy[f] = why.ToString().Trim(); _frameWhy.Remove(f - 64);
                int renders = _battleRenders; _battleRenders = 0;
                int Add(System.Collections.Generic.List<(int frame, long value)> l, Unity.Profiling.ProfilerRecorder r, ref int carry)
                {
                    var (v, n) = PerfBudgets.PerRender(r.Valid ? r.LastValue : 0, renders, ref carry);
                    l.Add((f, v)); if (l.Count > 32) l.RemoveAt(0); return n;
                }
                _sampleRenders[f] = Add(_bDraws, _recDraws, ref _carryDraws); _sampleRenders.Remove(f - 64);
                Add(_bBatches, _recBatches, ref _carryBatches); Add(_bSetPass, _recSetPass, ref _carrySetPass);
            }
        }
        string _shotDir;

        static string ShotsArg()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith("-sbShots=", StringComparison.Ordinal)) return args[i].Substring(9);
                if (args[i] == "-sbShots" && i + 1 < args.Length) return args[i + 1];
            }
            return null;
        }

        // Called at the end of App.Awake (which certainly runs): a separate RuntimeInitializeOnLoad
        // hook never fired in the Linux preview build. Progress also goes to <dir>/shots.log, so the
        // tour can be followed without relying on the player log.
        void StartShotsIfAsked()
        {
            var dir = ShotsArg();
            if (string.IsNullOrEmpty(dir)) return;
            NoSave = true;
            Ui.NoHover = true;
            Ui.ForceMobileScale = MobileScaleArg();
            // Under xvfb there is no window manager, so the window never gets focus and the Linux
            // player sits in its paused loop (frames frozen, coroutines stopped). Keep running.
            Application.runInBackground = true;
            try { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "shots.log"), $"started {DateTime.Now:O}\n"); } catch (Exception) { }
            StartWatchdog(dir);
            Vfx.Trace = ShotLog;
            StartCoroutine(RunShots(dir));
        }

        // Hang reporter (Core/StallWatch.cs, L045): main build 229 stopped after its first frame and logged nothing for
        // 25 minutes. A background thread now writes "SBSTALL frames ..." (the main thread stopped: no new frame) or
        // "SBSTALL tour ..." (frames run, the tour doesn't move) with the last tour line and the last log line, to
        // shots.log first (plain file IO, works even if Unity's logger is the thing stuck) and then to the player log.
        static readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        static double Now => _clock.Elapsed.TotalSeconds;
        static readonly object _shotsLogLock = new object();
        StallWatch _watch;
        volatile bool _watchStop;

        sealed class ShotsHeartbeat : MonoBehaviour
        {
            public StallWatch Watch;
            void Update() => Watch?.Frame(Time.frameCount, Now);
        }

        void StartWatchdog(string dir)
        {
            _watch = new StallWatch(Now);
            gameObject.AddComponent<ShotsHeartbeat>().Watch = _watch;
            var watch = _watch;
            Application.logMessageReceivedThreaded += (msg, stack, type) => { if (msg != null && !msg.StartsWith("SBSTALL", StringComparison.Ordinal)) watch.Log(msg); };
            var log = Path.Combine(dir, "shots.log");
            var t = new System.Threading.Thread(() =>
            {
                while (!_watchStop)
                {
                    System.Threading.Thread.Sleep(5000);
                    var line = watch.Check(Now);
                    if (line == null) continue;
                    try { lock (_shotsLogLock) File.AppendAllText(log, line + "\n"); } catch (Exception) { }
                    try { Console.Error.WriteLine(line); } catch (Exception) { }
                    Debug.LogWarning(line);
                }
            }) { IsBackground = true, Name = "SBShotsWatchdog" };
            t.Start();
        }

        static bool ScenesArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsScenes");
        // -sbMobileScale: lay the UI out at the phone scale (Ui.RefH 480). -sbShotsPhone: the short phone tour (PhoneShots).
        static bool MobileScaleArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbMobileScale");
        static bool NightArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsNight");
        static bool PhoneArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsPhone");
        // -sbShotsTier=<Low|Medium|High|Ultra>: the game tier the tour is pinned to (default High for the main tour, Medium
        // for the phone tour). Without a pin, Auto stepped the slow CI runner down to Low within the first shots, while the
        // budget lines said "Ultra" (Unity's quality level name): every battle verdict judged the Low look (L076).
        static string TierArg(string fallback)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-sbShotsTier=", StringComparison.Ordinal) && Array.IndexOf(Quality.Tiers, a.Substring(13)) >= 0) return a.Substring(13);
            return fallback;
        }
        void PinTier(string tier, string why)
        {
            var q = Quality.I;
            if (q == null) { ShotLog($"SBTIER no Quality component ({why})"); return; }
            if (q.TierName != tier || q.Choice == "auto") q.Set(tier, q.FpsMode);
            ShotLog($"SBTIER {q.TierName} pinned ({why}; choice={q.Choice}, unity level {QualitySettings.names[QualitySettings.GetQualityLevel()]}, ui scale {(Ui.MobileScale ? "phone 480" : "desktop 600")})");
        }

        void ShotLog(string line)
        {
            // Every tour ends with a summary of the budget checks (PerfBudgets, PERF_BUDGETS.md); the smoke check needs it.
            if (line.StartsWith("DONE ", StringComparison.Ordinal) && !_budgetSummaryDone) { _budgetSummaryDone = true; ShotLog($"SBBUDGETS checked={_budgetChecked} over={_budgetOver} (docs/sigilbound/standards/PERF_BUDGETS.md)"); }
            Debug.Log("SBSHOTS " + line);
            _watch?.Step(line, Now);
            try { lock (_shotsLogLock) File.AppendAllText(Path.Combine(_shotDir, "shots.log"), line + "\n"); } catch (Exception) { }
        }

        const int ClassicChaptersForShots = GameData.ClassicChapters;

        IEnumerator RunShots(string dir)
        {
            _shotDir = dir;
            Directory.CreateDirectory(dir);
            // the tours measure and shoot the battle view; the review videos show the fight as played
            BattleController.ActionCamOn = VideoArg() && !Environment.GetCommandLineArgs().Contains("-sbNoActionCam");
            ShotLog($"start {UnityEngine.Screen.width}x{UnityEngine.Screen.height} -> {Path.GetFullPath(dir)}");
            if (MatrixArg() != null) { yield return MatrixShots(MatrixArg()); yield break; }
            if (PhoneArg()) { yield return PhoneShots(); yield break; }
            if (NightArg()) { yield return NightTour(); ShotLog($"DONE {_shotCount}"); _watchStop = true; Application.Quit(0); yield break; }
            if (PerfArg()) { yield return PerfShots(); yield break; }
            if (LayoutArg()) { yield return LayoutTour(); ShotLog($"DONE {_shotCount}"); _watchStop = true; Application.Quit(0); yield break; }
            if (StoreArg()) { yield return StoreTour(); yield break; }   // Google Play frames (ShotsMode.Store.cs)
            if (TrailerArg()) { yield return TrailerTour(); yield break; }   // Google Play trailer clips (ShotsMode.Trailer.cs)
            PinTier(TierArg("High"), "main tour");
            // Fresh game, beginner tips held back so they don't cover every screen (one is shot on purpose).
            G = new Game(new SaveData());
            G.EnsureDaily();
            _tipAt = float.MaxValue;
            CloseModal();
            Go(ScreenId.Intro);
            yield return new WaitForSecondsRealtime(12f); // models (slow on software GL), arena and fonts settle
            yield return Shot("intro");
            if (ProofArg()) { yield return ProofTour(); yield break; }
            if (VideoArg()) { yield return VideoTour(); yield break; }   // review videos (ShotsMode.Video.cs)

            // The whole tour, or one half of it (-sbShotsHalf=screens|motion; CI runs the halves side by side, L235). Each
            // half is a full run of its own: it pins the tier, starts the same fresh game and ends with DONE.
            string half = HalfArg();
            ShotLog($"SBHALF {half ?? "whole"}");
            if (half != "motion") yield return ScreensTour();
            else { G.StartWith(GameData.Starters[0]); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(3f); }
            if (half != "screens") yield return MotionTour();

            // PLAN step 148 (R32): the save this real build writes after the tour, for Tests~/fixtures/save-realbuild-*.json.
            G.S.gameVersion = Application.version;
            try { File.WriteAllText(Path.Combine(_shotDir, "save-realbuild.json"), SaveCodec.ToJson(G.S)); ShotLog("SBSAVE written"); } catch (Exception e) { ShotLog("SBSAVE failed " + e.Message); }
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // -sbShotsHalf=screens: what the game shows (every screen, the hero gallery, arenas, a battle and its result, story
        // stops, lair reveals, skies, the scene tour when asked, the creature hero, the Titan fight).
        // -sbShotsHalf=motion: how it moves (beat tour, pilot tour and move checks, capes, puzzle, forms, the clip check with
        // its tear detector, maps, LOD, faces, the low-tier battle). tools/unity-smoke-check.sh asks each half for its own
        // lines, and the workflow gates the publish on both. Without the argument the tour runs both, as before.
        static string HalfArg()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == "-sbShotsHalf=screens" || a == "-sbShotsHalf=motion") return a.Substring(13);
            return null;
        }

        IEnumerator ScreensTour()
        {

            G.StartWith(GameData.Starters[0]);
            Go(ScreenId.Home);
            Modal("Welcome!", 230, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 90), "Screenshot mode: a sample modal with body text and a button.", 15, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                Ui.Button(new Rect(b.x, b.yMax - 48, b.width, 46), "Let's go");
            });
            yield return Shot("modal");
            CloseModal();

            // Login calendar and Renown (stage R2): day 7 (Selene) is today and the level 5 reward is ready.
            G.S.loginDay = 6; G.S.loginLast = ""; G.MigrateRetention(); G.AddRenown(900);
            ShotLog($"SBCALENDAR day={G.CalendarShownDay} next={G.CalendarNextMilestone?.Hero} renown={G.RenownLevel} ready={G.RenownReadyCount}");
            foreach (var s in new[] { ScreenId.Home, ScreenId.Modes, ScreenId.Campaign, ScreenId.Heroes, ScreenId.Summon, ScreenId.Trials, ScreenId.Achievements, ScreenId.Quests, ScreenId.Calendar, ScreenId.Renown })
            {
                Go(s);
                yield return Shot(s.ToString().ToLowerInvariant());
            }
            // The states a screen's first open never shows (stage 13 gate, L175): the Weekly and Monthly tabs with a reward
            // ready, today's milestone claimed (the "joins you" pop-up), and the calendar once today is claimed.
            yield return RetentionStates("");
            yield return HuntStates();
            // The Lantern Market (stage R3): a fresh board, then one offer bought ("Bought") and the gold refresh price.
            G.S.gold += 200000; OpenMarket(); yield return Shot("market");
            G.BuyOffer(0); G.RefreshMarket(); G.BuyOffer(1); OpenMarket(); yield return Shot("market-bought");
            ShotLog($"SBMARKET board={G.S.retention.market.board} roll={G.S.retention.market.rolls} refresh={G.MarketRefreshCost}");
            // Sub-screens the UI/UX consistency review could only read from code: hero detail, equip, the Titan,
            // dungeons, the arena and its team setup (the arena opens at stage 12: pretend for these shots).
            if (G.S.heroes.Count > 0)
            {
                _heroUid = G.S.heroes[0].uid; Go(ScreenId.Hero);
                yield return Shot("hero");
                _slot = GameData.Slot.Weapon; Go(ScreenId.Equip);
                yield return Shot("equip");
            }
            int keepTrials = G.S.cleared; G.S.cleared = System.Math.Max(G.S.cleared, Trials.ArenaUnlock);
            foreach (var s in new[] { ScreenId.Titan, ScreenId.Dungeon, ScreenId.ArenaPvp })
            {
                Go(ScreenId.Trials); Go(s);
                yield return Shot(s == ScreenId.ArenaPvp ? "arena" : s.ToString().ToLowerInvariant());
            }
            var shotRivals = G.CurrentRivals();
            if (shotRivals.Count > 0) { OpenArenaPrep(shotRivals[0]); yield return Shot("prep-arena"); }
            G.S.cleared = keepTrials;
            // The campaign map with chapter 1's stage list open (stop names, enemy chips, the gear chance).
            Go(ScreenId.Campaign); _chapterOpen = 0;
            yield return Shot("campaign-stages");
            _chapterOpen = -1;
            // The Act II map (painted storm coast): opens after stage 60, so pretend act 1 is cleared for one
            // shot (nothing is saved in this mode) and skip the one-time Act II intro.
            int keepCleared = G.S.cleared; G.S.cleared = GameData.ClassicStages;
            PlayerPrefs.SetInt("sb.act2Intro", 1); _act = 2;
            yield return Shot("campaign-act2");
            G.S.cleared = keepCleared; _act = 0;
            // The Ember Orchard (Core/Orchard.cs, MYTHICAL.md): its card on the campaign once 14-6 is won, the Orchard screen part
            // way through, and the "MYTHICAL!" awakening at 100 Seeds (nothing is saved in this mode; the hero is taken back).
            {
                var keepOrchard = G.S.orchard; keepCleared = G.S.cleared;
                G.S.cleared = Game.OrchardKeyStage + 1; G.S.orchard = new OrchardSave { cleared = 37, seeds = 37 };
                if (!G.S.modes.tips.Contains(OrchardTip)) G.S.modes.tips.Add(OrchardTip);
                _act = 2; Go(ScreenId.Campaign); yield return Shot("campaign-orchard");
                Go(ScreenId.Orchard); yield return Shot("orchard");
                G.S.orchard = new OrchardSave { cleared = 100, seeds = 100 }; AwakenMythical(); yield return Shot("orchard-mythical");
                CloseModal(); G.S.heroes.RemoveAll(h => h.id == Game.MythicalId);
                G.S.cleared = keepCleared; G.S.orchard = keepOrchard; _act = 0;
            }
            OpenPrep(0, false, ScreenId.Campaign);
            yield return Shot("prep");
            CloseModal();
            OpenSettings();
            yield return Shot("settings");
            yield return PlaytestScreens(n => Shot(n));
            // PLAN step 147: Settings > Credits > Licences, the top and the licence texts further down.
            OpenLicences(); yield return Shot("licences");
            _licScroll.y = _licTotal * 0.55f; yield return Shot("licences-text");
            CloseModal();

            // A beginner tip, to check modal text.
            _tipAt = 0; Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("tip");
            CloseModal(); _tipAt = float.MaxValue;

            // Hero gallery (PLAN step 20): every hero, four at a time, menus hidden, after their
            // models have loaded (or 25 s), with a count of real models vs stand-ins in shots.log.
            _shotNoUi = true;
            var ids = GameData.Heroes.Where(h => h.Id != "titan").Select(h => h.Id).ToList();
            for (int b = 0; b < ids.Count; b += 4)
            {
                _shotLineup = ids.Skip(b).Take(4).ToList();
                Go(ScreenId.Home);
                yield return null; yield return null;
                float wait = Time.realtimeSinceStartup + 25f;
                while (Time.realtimeSinceStartup < wait && !_lineup.All(v => v != null && v.Hero != null)) yield return null;
                yield return new WaitForSecondsRealtime(1.5f); // let idle clips settle into a pose
                ShotLog($"gallery {string.Join(",", _shotLineup)}: {_lineup.Count(v => v != null && v.Hero != null)}/{_lineup.Count} real models");
                LogBounds();
                yield return Shot($"gallery-{b / 4 + 1}");
            }
            // Act 2 arenas (chapters 11-15): each theme behind a lineup.
            for (int c = ClassicChaptersForShots; c < GameData.Chapters.Length; c++)
            {
                Arena.Build(c, false);
                yield return new WaitForSecondsRealtime(1.5f);
                ShotLog($"arena {GameData.Chapters[c]}");
                yield return Shot($"arena-{c + 1}");
            }
            Arena.Build(0, false);
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
            Go(ScreenId.Home);

            // A short auto battle: start, mid-fight, and the result.
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(0);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("battle-start");
            yield return new WaitForSecondsRealtime(4f);
            yield return Shot("battle-mid");
            LogBudget("battle-mid");
            // Stage the new combat UI for one shot: a part-filled Break bar on each enemy, a x3 Poison stack
            // (badge) on the first one, a Broken icon on the second and an enraged round counter (round 12,
            // Enrage x3) (nothing is saved in this mode).
            var core = Battle.Engine;
            if (core != null)
            {
                var foes = Sigilbound.Core.Battle.Living(core.Enemies);
                foreach (var f in foes) f.Break = 68;
                if (foes.Count > 0)
                {
                    var p = foes[0].Effects.Find(e => e.Type == FxType.Poison);
                    if (p != null) p.Stacks = 3; else foes[0].Effects.Add(new Effect { Type = FxType.Poison, Turns = 3, Stacks = 3 });
                }
                if (foes.Count > 1 && !foes[1].Has(FxType.Broken)) { foes[1].Break = 0; foes[1].Effects.Add(new Effect { Type = FxType.Broken, Turns = 1 }); }
                core.SkipToRound(Sigilbound.Core.Battle.EnrageFrom + 2);
                yield return Shot("combat-ui");
            }
            G.S.settings.speed = 3; // finish the fight quickly so the results screen is photographed
            float until = Time.realtimeSinceStartup + 150f;
            while (Battle.InProgress && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("battle-result");

            // Story stops (PLAN step 85) as real fights frame them: a throwaway battle on each stage (auto off,
            // ended before anyone wins, so nothing is rewarded or saved), shot from the battle camera.
            foreach (var (c, st, label) in new[] { (1, 0, "story-mill-1"), (1, 5, "story-mill-6"), (14, 5, "story-storm-6"), (5, 5, "story-glass-6"), (6, 5, "story-crown-6"), (4, 5, "story-bell-6"), (10, 5, "story-light-6") })
            {
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
                G.S.settings.auto = false; int keepSpeed = G.S.settings.speed; G.S.settings.speed = 1;
                Battle.Begin(BattleSpec.ForStage(c * GameData.StagesPerChapter + st));
                HoldTheLine();   // a team that cannot fall, even to one big hit
                // The scene in battle, never the results screen: at the tour's 3x a level-2 team fell to a chapter boss inside the
                // wait, and the shot caught Defeat (stage 16 candidate 47550278111: story-storm-6 and story-light-6 setpass 227 and
                // 226, the results modal over the scene; stage 17's run caught the same scenes mid-fight at 114 and 134).
                float storyUntil = Time.realtimeSinceStartup + (st == GameData.StagesPerChapter - 1 ? 3.2f : 2.5f); // boss stages: after the lair reveal
                while (Time.realtimeSinceStartup < storyUntil)
                {
                    var storyCore = Battle.Engine;
                    if (storyCore != null) foreach (var a in storyCore.Allies) if (a.Alive && a.Hp < a.MaxHp) a.Hp = a.MaxHp;   // nothing is saved
                    yield return null;
                }
                G.S.settings.speed = keepSpeed;
                ShotLog($"SBSTORY {label} inProgress={Battle.InProgress} modal={ModalOpen}");
                ShotLog($"story {GameData.Chapters[c]} stage {st + 1}: {StoryScenes.Of(c, st)?.Name}");
                yield return Shot(label);
                LogBudget(label);
                Battle.End(ScreenId.Home);
            }
            G.S.settings.auto = true;

            // The lair reveal (boss stages): a mid-reveal frame, then the battle view it settles into.
            // The story shots above already visited these lairs; the reveal plays once per lair per session.
            BattleController.ForgetLairReveals();
            foreach (var (c, label) in new[] { (4, "lair-reveal-1"), (14, "lair-reveal-2") })
            {
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
                G.S.settings.auto = false; G.S.settings.speed = 1;
                Battle.Begin(BattleSpec.ForStage(c * GameData.StagesPerChapter + GameData.StagesPerChapter - 1));
                HoldTheLine();
                yield return new WaitForSecondsRealtime(0.35f);   // Shot waits 0.8 s more: the frame lands ~1.1 s in
                yield return Shot(label);
                yield return new WaitForSecondsRealtime(1.6f);
                yield return Shot(label + "-battle");
                Battle.End(ScreenId.Home);
            }
            G.S.settings.auto = true;

            yield return SkyTour();

            if (ScenesArg()) yield return SceneTour();

            // Creature heroes (Core/Kit/Creatures.cs): Vessa in the team, on the home lineup and in a battle
            // (wider slot, her own clips, planted feet). A throwaway hero in the throwaway save.
            {
                var keep = G.S.team.ToList();
                var vh = G.AddHero("vessa"); vh.level = 30; vh.stars = 5;
                G.S.team.Clear(); G.S.team.AddRange(new[] { keep[0], vh.uid }.Concat(keep.Skip(1)).Take(4));
                CloseModal(); _lineupKey = ""; Go(ScreenId.Home); yield return new WaitForSecondsRealtime(3f);
                yield return Shot("creature-home");
                G.S.settings.auto = true; G.S.settings.speed = 1;
                Battle.Begin(BattleSpec.ForStage(12 * GameData.StagesPerChapter + 1));
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Shot("creature-lineup");
                LogBudget("creature-lineup");
                yield return new WaitForSecondsRealtime(4f);
                yield return Shot("creature-battle");
                Battle.End(ScreenId.Home);
                G.S.team.Clear(); G.S.team.AddRange(keep); _lineupKey = "";
            }

            // A Titan practice fight (no rewards, nothing saved): the arrival intro, then the worm's-eye view
            // every few seconds, so Titan framing and cinematics can be checked without a phone.
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(BattleSpec.TitanPractice());
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("titan-intro"); LogTitanBounds("titan-intro");
            yield return new WaitForSecondsRealtime(4f);
            for (int i = 1; i <= 6 && Battle.InProgress; i++) { yield return Shot($"titan-{i}"); LogBudget($"titan-{i}"); LogTitanBounds($"titan-{i}"); yield return new WaitForSecondsRealtime(3.2f); }
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // the Titan practice fight; the motion passes start from Home
        }

        // A framing shot of a stage far above the throwaway team's level: the team gets enough health to stand until the shot
        // (nothing is saved or rewarded; the battle is ended right after).
        void HoldTheLine()
        {
            var eng = Battle.Engine;
            if (eng == null) return;
            foreach (var u in eng.Allies) { u.MaxHp = 5000000; u.Hp = u.MaxHp; }
        }

        // -sbMotionPart=1|2 (CI's motion-tour-part jobs run the two side by side, about half the motion half's 27 minutes each):
        // part 1 = beat tour, pilot tour and move checks; part 2 = capes, puzzle, forms, the clip check, maps, LOD, faces and
        // the low-tier battle. Without it the motion half runs every pass. Each pass logs how long it took (SBPASS), so the
        // split can be rebalanced from a real run's logs.
        static int MotionPartArg()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == "-sbMotionPart=1" || a == "-sbMotionPart=2") return a[a.Length - 1] - '0';
            return 0;
        }

        IEnumerator MotionTour()
        {
            int part = MotionPartArg();
            ShotLog($"SBMOTIONPART {part}");
            float t0 = Time.realtimeSinceStartup;
            string Took(string pass) { var line = $"SBPASS {pass} took {Time.realtimeSinceStartup - t0:0} s"; t0 = Time.realtimeSinceStartup; return line; }
            if (part != 2)
            {
                if (!NoBeatsArg()) { yield return BeatTour(); ShotLog(Took("beat")); }
                if (!NoPilotArg()) { yield return PilotTour(); ShotLog(Took("pilot")); yield return MoveChecks(); ShotLog(Took("moves")); }
            }
            if (part == 1) yield break;
            yield return LoadHeights(); ShotLog(Took("heights"));
            if (!NoCapesArg()) { yield return CapeTour(); ShotLog(Took("capes")); }
            if (!NoPuzzleArg()) { yield return PuzzleTour(); ShotLog(Took("puzzle")); }
            yield return FormTour(); ShotLog(Took("forms"));
            yield return ClipCheckTour(); ShotLog(Took("clipcheck"));
            yield return ClipLookPass(); ShotLog(Took("cliplook"));
            yield return MapsTour(); ShotLog(Took("maps"));
            yield return ShadeTour(); ShotLog(Took("shade"));
            yield return LodTour(); ShotLog(Took("lod"));
            yield return FaceTour(); ShotLog(Took("faces"));
            yield return HairFadeTour(); ShotLog(Took("hair fade"));
            yield return LowTierPass(); ShotLog(Took("lowtier"));
        }

        // The proof tour (-sbShotsProof; CI task=proof, docs/sigilbound/studio/PROOFS.md): only what an agent's proof reads.
        // A fixed short core (Home, one hero page, one battle with its SBBUDGET line), the proof's heroes on the Home
        // line-up with their pose check (SBBOUNDS), then the clip check of those heroes (hero page, every clip frame, the
        // tear detector). The heroes are the clip check's: -sbClipHeroes, else the newest What's New entry. Everything else
        // the main tour does (every screen, the whole gallery, story stops, lairs, skies, the Titan, the beat, pilot, cape,
        // puzzle, form, maps, LOD, face and low-tier passes) is left to full builds and stage candidates, so
        // tools/unity-smoke-check.sh asks less of a tour that logged "proof tour on".
        static bool ProofArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsProof");
        IEnumerator ProofTour()
        {
            ShotLog("proof tour on");
            G.StartWith(GameData.Starters[0]);
            Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("home");
            var heroes = ClipCheckHeroes().Where(id => id != "titan" && GameData.Hero(id) != null).Distinct().ToList();
            // The hero page shows the proof's first named hero, not the starter (Ysabeau's proof run 50441473897 showed Ysolde).
            var pageHero = _clipExplicit && heroes.Count > 0 ? G.AddHero(heroes[0]) : G.S.heroes.Count > 0 ? G.S.heroes[0] : null;
            if (pageHero != null)
            {
                _heroUid = pageHero.uid; Go(ScreenId.Hero);
                float until = Time.realtimeSinceStartup + 25f;
                while (Time.realtimeSinceStartup < until && !_lineup.Any(cv => cv != null && cv.Hero != null)) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                ShotLog($"SBPROOF page {pageHero.id}");
                yield return Shot("hero");
            }

            ShotLog($"SBPROOF heroes={heroes.Count}: {string.Join(" ", heroes)}");
            _shotNoUi = true;
            for (int b = 0; b < heroes.Count; b += 4)
            {
                _shotLineup = heroes.Skip(b).Take(4).ToList();
                Go(ScreenId.Home);
                yield return null; yield return null;
                float wait = Time.realtimeSinceStartup + 25f;
                while (Time.realtimeSinceStartup < wait && !_lineup.All(v => v != null && v.Hero != null)) yield return null;
                yield return new WaitForSecondsRealtime(1.5f);
                ShotLog($"gallery {string.Join(",", _shotLineup)}: {_lineup.Count(v => v != null && v.Hero != null)}/{_lineup.Count} real models");
                LogBounds();
                yield return Shot($"gallery-{b / 4 + 1}");
            }
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
            Go(ScreenId.Home);

            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(0);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("battle-start");
            yield return new WaitForSecondsRealtime(4f);
            yield return Shot("battle-mid");
            LogBudget("battle-mid");
            Battle.End(ScreenId.Home);

            if (_clipExplicit) yield return HairFadeTour();
            yield return LoadHeights();
            yield return ClipCheckTour();
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // The clip heroes in real battles (-sbClipHeroes only; nothing without it): the battle camera, landscape, paused
        // twice mid-fight, by day (stage 3-2 at New York noon, the shade tour's day stage) and in the Sigil Forge (floor 1),
        // named look-<case>-<n>. A colour or cloth fix is judged against the card in the light the player sees, not only
        // in the close-up tours (L454: a cape matched to the card by numbers read teal against the warm scene).
        IEnumerator ClipLookPass()
        {
            var ids = Environment.GetCommandLineArgs().Where(a => a.StartsWith("-sbClipHeroes=", StringComparison.Ordinal))
                .SelectMany(a => a.Substring(14).Split(',')).Where(x => x.Length > 0 && x != "titan" && GameData.Hero(x) != null).Distinct().Take(4).ToList();
            if (ids.Count == 0) yield break;
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            var keep = G.S.team.ToList(); int cleared = G.S.cleared;
            var added = LookTeam(G, ids);
            FixLookSky();
            ShotLog($"SBLOOK heroes={string.Join(",", ids)}");
            foreach (var where in new[] { "day", "forge" })
            {
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
                Battle.Begin(LookSpec(where));
                if (!Battle.InProgress) { ShotLog($"SBLOOK {where} did not start a battle"); continue; }
                for (int n = 0; n < 2; n++)
                {
                    yield return new WaitForSecondsRealtime(n == 0 ? 4f : 2.5f);
                    float ts = Time.timeScale; Time.timeScale = 0f;
                    yield return null; yield return null;
                    ShotLog($"SBLOOK {where}-{n} mood={Arena.Light?.Mood} sun={(Arena.Sun != null ? Arena.Sun.intensity : 0):0.00} amb={RenderSettings.ambientLight.grayscale:0.000}");
                    yield return Shot($"look-{where}-{n}");
                    if (n == 0)
                    {   // the same paused frame under the close-up tour's light (L454: the close-ups match the card, battle size reads
                        // pale): the hero fill off, the sun at the close-ups' 1.15, the cloth sheen off, then all three and the edge
                        // light off together. Restored after; nothing else in the battle changes.
                        var fill = Shader.GetGlobalColor("_SigilFillColor"); float edge = Shader.GetGlobalFloat("_SigilEdge");
                        float sun = Arena.Sun != null ? Arena.Sun.intensity : 0f;
                        var mats = FindObjectsByType<CharacterView>(FindObjectsSortMode.None).SelectMany(x => HeroMats(x)).Where(m => m != null && m.HasProperty("_Sheen")).Distinct().ToList();
                        var sheen = mats.Select(m => m.GetFloat("_Sheen")).ToList();
                        foreach (var (tag, noFill, lowSun, noSheen, noEdge) in new[] { ("nofill", true, false, false, false), ("sun115", false, true, false, false), ("nosheen", false, false, true, false), ("closeup", true, true, true, true) })
                        {
                            Shader.SetGlobalColor("_SigilFillColor", noFill ? Color.black : fill);
                            if (Arena.Sun != null) Arena.Sun.intensity = lowSun ? 1.15f : sun;
                            for (int k = 0; k < mats.Count; k++) mats[k].SetFloat("_Sheen", noSheen ? 0f : sheen[k]);
                            Shader.SetGlobalFloat("_SigilEdge", noEdge ? 0f : edge);
                            yield return null; yield return null;
                            ShotLog($"SBLOOK {where}-{n}-{tag} fill={(noFill ? 0 : fill.grayscale):0.00} sun={(Arena.Sun != null ? Arena.Sun.intensity : 0):0.00} sheenMats={(noSheen ? 0 : mats.Count)} edge={(noEdge ? 0 : edge):0.00}");
                            yield return Shot($"look-{where}-{n}-{tag}");
                        }
                        Shader.SetGlobalColor("_SigilFillColor", fill); Shader.SetGlobalFloat("_SigilEdge", edge);
                        if (Arena.Sun != null) Arena.Sun.intensity = sun;
                        for (int k = 0; k < mats.Count; k++) mats[k].SetFloat("_Sheen", sheen[k]);
                    }
                    Time.timeScale = ts;
                }
                Battle.End(ScreenId.Home);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            UnfixLookSky();
            G.S.team.Clear(); G.S.team.AddRange(keep); G.S.cleared = cleared; _lineupKey = "";
            foreach (var x in added) G.S.heroes.Remove(x);
        }

        // The look battles' setup, shared by ClipLookPass and the review videos (ShotsMode.Video.cs): the heroes as the whole
        // team at level 30, 5 stars; the Sigil Forge open with runs left (a fresh save refuses it: build 47433832882 shot
        // Home instead); auto at speed 1; the battle camera with its UI. The caller restores the team and cleared if it must.
        System.Collections.Generic.List<HeroSave> LookTeam(Game g, System.Collections.Generic.IEnumerable<string> ids)
        {
            var added = ids.Select(x => { var hh = g.AddHero(x); hh.level = 30; hh.stars = 5; return hh; }).ToList();
            g.S.team.Clear(); g.S.team.AddRange(added.Select(x => x.uid));
            g.S.cleared = Math.Max(g.S.cleared, GameData.TotalStages - 1);
            var modes = g.EnsureModes(); modes.floorsForge = Math.Max(modes.floorsForge, 1); g.S.daily.runsForge = 99;
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
            g.S.settings.auto = true; g.S.settings.speed = 1;
            return added;
        }
        // New York noon on 2026-11-29 (the shade tour's day), so two builds light the same fight the same way.
        static void FixLookSky() { SkySun.FixedUtc = new System.DateTime(2026, 11, 29, 17, 0, 0, System.DateTimeKind.Utc); SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "ny-1200"; }
        static void UnfixLookSky() { SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null; }
        // "day" = stage 3-2; "forge" = the Sigil Forge, floor 1.
        static BattleSpec LookSpec(string where) => where == "forge" ? BattleSpec.ForDungeon(DungeonKey.Forge, 1) : BattleSpec.ForStage(2 * GameData.StagesPerChapter + 1);

        // One battle at the Low tier at the end of the main tour (the tour itself is pinned to High): the look and the
        // budget of the lightest tier, shot after everything else so no other check runs on a mid-tour tier change.
        IEnumerator LowTierPass()
        {
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            CloseModal(); _lineupKey = ""; Go(ScreenId.Home);
            PinTier("Low", "low-tier pass");
            yield return new WaitForSecondsRealtime(3f);
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(0);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("lowtier-battle-start");
            yield return new WaitForSecondsRealtime(4f);
            yield return Shot("lowtier-battle-mid");
            LogBudget("lowtier-battle-mid");
            Battle.End(ScreenId.Home);
            PinTier(TierArg("High"), "back after the low-tier pass");
        }

        // The phone tour (-sbShotsPhone, with -sbMobileScale and a phone-shaped screen): the screens and battle frames
        // where layout depends on the UI scale, at the tier a typical phone gets (Medium). Short on purpose (~3 min), so
        // CI can run it portrait and landscape after the main tour. Ends with its own DONE line.
        // The perf tour (-sbShotsPerf, PLAN step 149): the phone check's fixed 60-second sequence (Home, the team screen, the
        // storm coast lair at 1x, the Titan's arrival, back to Home) three times in one build at the High tier, with a team of
        // five maxed high-detail heroes: a warm-up pass (discarded: first loads, shader compiles), then "before" with the old
        // transition behaviour (PerfLog.Spread off: unload at once, figures built together, the menu arena rebuilt) and
        // "after" with the step 149 behaviour. The cached models are evicted before each pass, so both load their heroes again.
        // Each pass writes its report to shots.log ("SBCHECK <pass>" then the report lines); the CI step prints them. On the
        // software-GL runner every frame is slow, so the report's "hitches" line (frames over twice their step's median) is
        // the one to compare, with the SBPERF tags that name what each long frame did.
        static bool PerfArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsPerf");
        IEnumerator PerfShots()
        {
            PinTier(TierArg("High"), "perf tour");
            ShotLog($"SBGC incremental={UnityEngine.Scripting.GarbageCollector.isIncremental} mode={UnityEngine.Scripting.GarbageCollector.GCMode}");
            G = new Game(new SaveData());
            G.EnsureDaily();
            _tipAt = float.MaxValue;
            CloseModal();
            G.StartWith(GameData.Starters[0]);
            G.S.team.Clear();
            foreach (var id in new[] { "ysolde", "hask", "corvan", "pell", "tamsin" })
            {
                if (GameData.Hero(id) == null) continue;
                var h = G.AddHero(id); h.stars = GameData.MaxStars; h.level = GameData.MaxLevelFor(h.stars);
                G.S.team.Add(h.uid);
            }
            if (G.S.team.Count == 0 && G.S.heroes.Count > 0) G.S.team.Add(G.S.heroes[0].uid);
            _lineupKey = "";
            Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(12f); // start-up loads (sound warm-up, fx textures, the menu lineup) settle
            foreach (var (pass, spread) in new[] { ("warm-up", true), ("before", false), ("after", true) })
            {
                PerfLog.Spread = spread;
                int evicted = HeroModels.EvictAllIdle();
                ShotLog($"SBCHECK {pass} start (spread={spread}, {evicted} cached models evicted)");
                yield return RunPhoneCheck(pass);
                foreach (var line in (_lastTourCheck ?? "").Split('\n')) if (line.Length > 0) ShotLog($"SBCHECK {pass} | {line}");
                yield return new WaitForSecondsRealtime(3f);
            }
            PerfLog.Spread = true;
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        IEnumerator PhoneShots()
        {
            PinTier(TierArg("Medium"), "phone tour");
            G = new Game(new SaveData());
            G.EnsureDaily();
            _tipAt = float.MaxValue;
            CloseModal();
            Go(ScreenId.Intro);
            yield return new WaitForSecondsRealtime(12f);
            yield return Shot("phone-intro");
            G.StartWith(GameData.Starters[0]);
            G.S.loginDay = 6; G.S.loginLast = ""; G.MigrateRetention(); G.AddRenown(900);
            foreach (var s in new[] { ScreenId.Home, ScreenId.Heroes, ScreenId.Trials, ScreenId.Achievements, ScreenId.Quests, ScreenId.Calendar, ScreenId.Renown })
            {
                Go(s);
                yield return Shot("phone-" + s.ToString().ToLowerInvariant());
            }
            yield return RetentionStates("phone-");
            if (G.S.heroes.Count > 0) { _heroUid = G.S.heroes[0].uid; Go(ScreenId.Hero); yield return Shot("phone-hero"); }
            int keepTrials = G.S.cleared; G.S.cleared = System.Math.Max(G.S.cleared, Trials.ArenaUnlock);
            Go(ScreenId.Trials); Go(ScreenId.Titan); yield return Shot("phone-titan");
            // "Its moves" and the daily-element note, lower on the screen (story fixes: the player-side move text must fit).
            _scroll = new Vector2(0, 520); yield return new WaitForSecondsRealtime(0.3f); yield return Shot("phone-titan-moves"); _scroll = Vector2.zero;
            Go(ScreenId.Trials); Go(ScreenId.Dungeon); yield return Shot("phone-dungeon");
            G.S.cleared = keepTrials;
            yield return FtueScreens(n => Shot("phone-" + n));
            Go(ScreenId.Campaign); _chapterOpen = 0; yield return Shot("phone-campaign-stages"); _chapterOpen = -1;
            yield return OrchardScreens(n => Shot("phone-" + n));
            yield return PlaytestScreens(n => Shot("phone-" + n));
            yield return CodexShot(n => Shot("phone-" + n));
            OpenPrep(0, false, ScreenId.Campaign); yield return Shot("phone-prep"); CloseModal();
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(0);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("phone-battle-start");
            yield return new WaitForSecondsRealtime(4f);
            yield return Shot("phone-battle-mid");
            LogBudget("phone-battle-mid");
            var core = Battle.Engine;
            if (core != null) { core.SkipToRound(Sigilbound.Core.Battle.EnrageFrom + 2); yield return Shot("phone-combat-ui"); LogBudget("phone-combat-ui"); }
            Battle.End(ScreenId.Home);
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            Battle.Begin(BattleSpec.TitanPractice());
            yield return new WaitForSecondsRealtime(5.6f);
            yield return Shot("phone-titan-1"); LogBudget("phone-titan-1");
            Battle.End(ScreenId.Home);
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // -sbShotsMatrix=<shape>: the display-matrix pass (Core/DisplayShapes, UI_LAYOUT.md, PLAN step 138). One short run
        // per shape, each at that shape's screen size and UI scale, of the screens the owner's S26+ screenshots of build 299
        // showed broken: Home (Daily Quests), Battle modes, the Act I map and chapter 10's stage list, Heroes, Summon, Trials,
        // battle 10-6 (plates, icon rows, numbers) and battle 11-1 (the green wash: a frame before any crit and one after).
        // A save like the owner's: 73-hero roster with Morwenna Abyss-Crowned, Azura, Vex and Ulfgar in the team, campaign
        // 89/90, two Titan tries left. Log lines: SBMATRIX (shape, units), SBFIT (text the fit rule had to cut), SBPLATES,
        // SBFLASH (crit flashes shown / skipped, and whether one was on at the shot). Ends with its own DONE line.
        static string MatrixArg()
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a.StartsWith("-sbShotsMatrix=", StringComparison.Ordinal)) return a.Substring(15);
            return null;
        }
        IEnumerator MatrixShots(string shape)
        {
            PinTier(TierArg("Medium"), "matrix tour");
            var ds = Sigilbound.Core.DisplayShapes.Find(shape);
            ShotLog($"SBMATRIX shape={shape} screen={UnityEngine.Screen.width}x{UnityEngine.Screen.height} expected={(ds.HasValue ? ds.Value.PxW + "x" + ds.Value.PxH : "?")} ui={(Ui.MobileScale ? "phone 480" : "desktop 600")} units={Ui.FullW:0}x{Ui.H:0} scale={Ui.Scale:0.00}");
            G = new Game(new SaveData());
            G.EnsureDaily();
            _tipAt = float.MaxValue;
            CloseModal();
            G.StartWith(GameData.Starters[0]);
            var team = new System.Collections.Generic.List<int>();
            foreach (var id in new[] { "ulfgar", "morwenna", "azura", "vex" })
            {
                var h = G.AddHero(id); h.stars = GameData.MaxStars; h.level = 40; team.Add(h.uid);
            }
            foreach (var t in GameData.Heroes.Where(x => x.Id != "titan").Take(69)) if (G.S.heroes.Count < 73) G.AddHero(t.Id);
            G.S.team.Clear(); G.S.team.AddRange(team);
            G.S.cleared = GameData.TotalStages - 1; G.S.wins = 336;
            G.S.daily.titanTries = 2;
            PlayerPrefs.SetInt("sb.act2Intro", 1);
            Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(8f);   // models, arena and fonts settle
            System.Collections.IEnumerator Snap(string name)
            {
                Ui.Cut.Clear(); Ui.CutNumbers.Clear(); Skin.ResetFrameCheck(); CalPanelLines = CalPanelDropped = -1; CalPanelPortrait = -1;
                yield return Shot("matrix-" + name);
                ShotLog(FrameLine("matrix-" + name, !name.StartsWith("battle-")));   // menus must measure frames; the battle HUD may draw none
                ShotLog($"SBFIT matrix-{name} cut={Ui.Cut.Count}{(Ui.Cut.Count > 0 ? " " + string.Join(" | ", Ui.Cut.Take(Loc.IsPseudo ? 64 : 12)) : "")}");
                // A button that lost a price or a stage number (L289). English only: the pseudo-language is 35% longer on purpose.
                if (!Loc.IsPseudo) ShotLog($"SBLABEL matrix-{name} {(Ui.CutNumbers.Count == 0 ? "ok" : "BROKEN " + string.Join(" | ", Ui.CutNumbers.Take(12)))}");
                // The Login Calendar's milestone panel: a required line with no room (dropped) or no panel drawn at all is BROKEN (L386).
                if (name == "calendar") ShotLog($"SBCALPANEL matrix-calendar lines={CalPanelLines} dropped={CalPanelDropped} portrait={CalPanelPortrait:0}{(CalPanelDropped != 0 || CalPanelLines <= 0 ? " BROKEN" : "")}");
            }
            // Calendar day 19 of page 1 (Lucan on day 30 next) and Renown from the save, level 5 claimed (stage R2).
            G.S.loginDay = 18; G.S.loginLast = ""; G.MigrateRetention(); G.ClaimRenown(5);
            foreach (var s in new[] { ScreenId.Home, ScreenId.Modes, ScreenId.Heroes, ScreenId.Summon, ScreenId.Trials, ScreenId.Achievements, ScreenId.Quests, ScreenId.Calendar, ScreenId.Renown })
            {
                Go(s); yield return new WaitForSecondsRealtime(0.4f);
                yield return Snap(s.ToString().ToLowerInvariant());
                if (s == ScreenId.Home) ShotLog("SBTOWN " + TownLine());
            }
#if !SB_STORE
            Go(ScreenId.Friends); yield return new WaitForSecondsRealtime(0.4f); yield return Snap("news");
            _newsScroll.y = 900; yield return new WaitForSecondsRealtime(0.4f); yield return Snap("news-older"); _newsScroll = Vector2.zero;
#endif
            ShotLog($"SBTOPBAR {shape} level={TopBar?.Level} fits={TopBar?.Fits} total={TopBar?.Total:0} chips={TopBar?.Widths.Length}");
            // The Quests tabs past Daily and the calendar once today is claimed, at every shape (L175).
            G.BumpPeriod(PeriodCounter.Win, 200); G.BumpPeriod(PeriodCounter.Summon, 15);
            for (int tab = 1; tab <= 2; tab++) { _questsTab = tab; _scroll = Vector2.zero; Go(ScreenId.Quests); yield return new WaitForSecondsRealtime(0.4f); yield return Snap(tab == 1 ? "quests-weekly" : "quests-monthly"); }
            _questsTab = 0;
            G.ClaimCalendar(); Go(ScreenId.Calendar); yield return new WaitForSecondsRealtime(0.4f); yield return Snap("calendar-claimed");
            // The Hunt (stage R4): the claim above started Hunt 1 and counted a Muster day.
            OpenHunt(); yield return new WaitForSecondsRealtime(0.4f); yield return Snap("hunt");
            OpenMarket(); yield return new WaitForSecondsRealtime(0.4f); yield return Snap("market");
            OpenEvents(); yield return new WaitForSecondsRealtime(0.4f); yield return Snap("events");
            // Stage 16 items with no shot before (art review r2): the daily quest plates in every state on Home (Done, Claim, in
            // progress), the reward banner right after a claim, and the one-line "all done" card with its real countdown.
            {
                int keepTab = _homeTab; _homeTab = 1;   // portrait shows the quests under the Quests tab
                G.EnsureDaily(); var d = G.S.daily;
                d.win = 5; d.cWin = true; d.summon = 3; d.cSummon = false; d.upgrade = 1; d.cUpgrade = false; d.titan = 0; d.cTitan = false; d.cAll = false;
                Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
                yield return Snap("home-quest-plates");
                var rw = G.ClaimQuest("summon");
                if (rw != null) RewardToast("Quest complete: " + rw, rw, new Rect(Ui.W / 2 - 40, Ui.H / 2, 80, 40));
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Snap("home-reward-banner");
                d.upgrade = 3; d.titan = 1; d.cUpgrade = d.cTitan = d.cAll = true;
                yield return new WaitForSecondsRealtime(RewardSecs);   // the banner gone
                yield return Snap("home-quests-done");
                ShotLog($"SBQUESTS {shape} done-line=\"{HomeNext.QuestsDoneLine(G.Now())}\"");
                _homeTab = keepTab;
            }
            foreach (var s in new[] { ScreenId.Titan, ScreenId.Dungeon, ScreenId.ArenaPvp })
            {
                Go(ScreenId.Trials); Go(s); yield return new WaitForSecondsRealtime(0.4f);
                yield return Snap(s.ToString().ToLowerInvariant());
                if (s == ScreenId.Home) ShotLog("SBTOWN " + TownLine());
            }
            // Act I with every chapter closed (99), then chapter 10 open and scrolled into view. In portrait the campaign is a
            // list that opens the furthest chapter by default and draws it below the fold, so both shots used to be the top of
            // the same list (access-l10n, run 47503687463: 10-matrix-campaign-ch10 a copy of 09).
            _act = 1; Go(ScreenId.Campaign); _chapterOpen = 99; _scroll = Vector2.zero; yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("campaign-act1");
            yield return MapCost("campaign-act1");
            _chapterOpen = 9; _scrollToOpen = true; yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("campaign-ch10");
            // The Act II map too, every chapter closed (owner GO on the map's true shape needs both acts at every shape): it opens
            // after Act I, so pretend that is cleared for one shot (nothing is saved in this mode) and skip the one-time intro.
            int keepCleared = G.S.cleared; G.S.cleared = Mathf.Max(keepCleared, GameData.ClassicStages);
            PlayerPrefs.SetInt("sb.act2Intro", 1); _act = 2; _chapterOpen = 99; _scroll = Vector2.zero; _scrollToOpen = false;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Snap("campaign-act2");
            yield return MapCost("campaign-act2");
            G.S.cleared = keepCleared;
            _chapterOpen = -1; _act = 0; _scroll = Vector2.zero; _scrollToOpen = false;
            yield return OrchardScreens(n => Snap(n));
            yield return FtueScreens(n => Snap(n));
            yield return PlaytestScreens(n => Snap(n));
            yield return CodexShot(n => Snap(n));
            G.S.settings.auto = true; G.S.settings.speed = 1;
            int keepFlashes = SkillFx.FlashesShown;
            foreach (var (idx, label) in new[] { (GameData.StagesPerChapter * 10 - 1, "10-6"), (GameData.StagesPerChapter * 10, "11-1") })
            {
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
                SkillFx.FlashesShown = SkillFx.FlashesSkipped = 0;
                Battle.Begin(BattleSpec.ForStage(idx));
                // The battle layout rules at this shape too (B9, build 669: they ran only at 2000x923): SBLAYOUT per battle shot,
                // measured every frame, after the models load and the camera has backed off for them; the CI matrix step fails
                // on a BROKEN line.
                bool keepMeasure = BattleController.MeasureEveryFrame; BattleController.MeasureEveryFrame = true;
                yield return new WaitForSecondsRealtime(2.5f);
                yield return LayoutQuiet(8f); yield return new WaitForSecondsRealtime(1f);
                yield return Snap($"battle-{label}-start"); LogLayout($"matrix-battle-{label}-start"); LogFlash($"battle-{label}-start");
                yield return new WaitForSecondsRealtime(5f);
                yield return Snap($"battle-{label}-mid"); LogLayout($"matrix-battle-{label}-mid"); LogFlash($"battle-{label}-mid");
                yield return new WaitForSecondsRealtime(5f);
                yield return Snap($"battle-{label}-late"); LogLayout($"matrix-battle-{label}-late"); LogFlash($"battle-{label}-late");
                BattleController.MeasureEveryFrame = keepMeasure;
                if (label == "10-6") { bool keepNames = Access.ShowNames; Access.ShowNames = true; yield return new WaitForSecondsRealtime(0.3f); yield return Snap("battle-10-6-names"); Access.ShowNames = keepNames; }   // Settings > Show names
                Battle.End(ScreenId.Home);
            }
            yield return BossBarShot(n => Snap(n));
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }
        // The boss bar with everything on it at once, at this shape (the matrix battles above never get past wave 1, so no shape
        // showed a boss: access-l10n, run 48819063030): skull, element glyph, shield overlay, a stacked buff with its count
        // badge and a debuff, on stage 10-6's boss. Staged on the running fight and held still for the shot; Battle.End throws
        // the fight (and so the staged effects) away. The SBLAYOUT "staged" line says what the bar really drew, and reads BROKEN
        // (which fails the matrix step) when the boss wave was not reached or any of it was not on screen.
        IEnumerator BossBarShot(Func<string, IEnumerator> snap)
        {
            const string name = "matrix-battle-boss-staged";
            bool keepMeasure = BattleController.MeasureEveryFrame; int keepSpeed = G.S.settings.speed;
            BattleController.MeasureEveryFrame = true;
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            G.S.settings.speed = 3;
            Battle.Begin(BattleSpec.ForStage(GameData.StagesPerChapter * 10 - 1));
            var core = Battle.Engine;
            if (core.Waves.Count > 2) core.Waves.RemoveRange(1, core.Waves.Count - 2);   // straight from the first wave to the boss's
            float until = Time.realtimeSinceStartup + 60f;
            while (Battle.InProgress && core.Wave < core.Waves.Count - 1 && Time.realtimeSinceStartup < until)
            {
                foreach (var e in core.Enemies) if (e.Alive && e.Hp > 1) e.Hp = 1;   // hurry to the boss wave (nothing is saved)
                yield return new WaitForSecondsRealtime(0.25f);
            }
            G.S.settings.speed = 1; Time.timeScale = 1;
            yield return new WaitForSecondsRealtime(3f);   // the wave's models load and take their places
            // A clean screen first (L233): no numbers, everyone at their spot, no cinematic.
            until = Time.realtimeSinceStartup + 12f;
            while (Battle.InProgress && Time.realtimeSinceStartup < until && (Battle.InCinematic || !Battle.LayoutSettled || (Vfx.I != null && Vfx.I.LiveNumbers > 0))) yield return null;
            var boss = Battle.InProgress ? core.Enemies.FirstOrDefault(e => e.Boss && e.Alive) : null;
            if (boss == null) ShotLog($"SBLAYOUT {name} staged inProgress=True BROKEN (no living boss: wave {core.Wave + 1}/{core.Waves.Count}, battle running={Battle.InProgress})");
            else
            {
                // A frame where every unit meets the size rule (run 48838506912: Thrain's idle dips just under 18% / 1.35 on landscape,
                // the layout tour's Hask sits at 18% too). The fight runs until one is measured, freezes there and is measured again;
                // the range seen is logged. None within 8 s: frozen anyway, and the ordinary SBLAYOUT line below reads BROKEN.
                float lo = 1, hi = 0, held = 0, limit = 0; until = Time.realtimeSinceStartup + 8f;
                while (true)
                {
                    Time.timeScale = 1; yield return null;
                    var r = Battle.Layout; limit = (float)(r.MinHeroLimit > 0 ? r.MinHeroLimit : LayoutReport.MinHeroRule);
                    if (Time.frameCount - Battle.LayoutFrame > 1) { if (Time.realtimeSinceStartup < until) continue; }
                    else { lo = Mathf.Min(lo, (float)r.MinHero); hi = Mathf.Max(hi, (float)r.MinHero); }
                    bool good = r.MinHero >= limit && Battle.LayoutSettled && !Battle.InCinematic;
                    if (!good && Time.realtimeSinceStartup < until) continue;
                    Time.timeScale = 0;   // held still: no turn can spend the staged effects before the shot
                    yield return null; yield return null;
                    held = (float)Battle.Layout.MinHero;
                    if (held >= limit || Time.realtimeSinceStartup >= until || !Battle.InProgress) break;
                }
                ShotLog($"SBLAYOUT {name} sized smallest unit {lo * 100:0.0}-{hi * 100:0.0}% over the wait, held at {held * 100:0.0}% (limit {limit * 100:0}%)");
                if (Vfx.I != null) Vfx.I.ClearNumbers();
                boss.Hp = Mathf.RoundToInt(boss.MaxHp * 0.55f);
                boss.Effects.Clear();
                boss.Effects.Add(new Effect { Type = FxType.AtkUp, Turns = 3, Stacks = 2 });
                boss.Effects.Add(new Effect { Type = FxType.Shield, Turns = 3, Val = Mathf.RoundToInt(boss.MaxHp * 0.25f) });
                boss.Effects.Add(new Effect { Type = FxType.Poison, Turns = 3 });
                yield return snap("battle-boss-staged"); LogLayout(name);
                var seen = Battle.BossSeen; var buff = boss.Effects.FirstOrDefault(e => e.Type == FxType.AtkUp);
                ShotLog($"SBLAYOUT {name} staged inProgress=True boss={boss.Template.Id} element={boss.El} hp={boss.Hp}/{boss.MaxHp} shield={(boss.Shield != null ? boss.Shield.Val : 0)} stacks={(buff != null ? buff.Stacks : 0)} "
                    + $"drawn: skull={seen.Skull} glyph={seen.Glyph} shieldWidth={seen.Shield:0.0} countBadge={seen.Count} icons={seen.Icons} debuffs={seen.Debuffs} {seen.Verdict(Time.frameCount - seen.Frame <= 3)}");
            }
            Battle.End(ScreenId.Home);   // also sets the game speed back to normal
            G.S.settings.speed = keepSpeed; BattleController.MeasureEveryFrame = keepMeasure;
        }
        // The Ember Orchard's screens at this tour's screen shape (in-house report on build 628: they were shot at desktop scale
        // only, L139): the Orchard part way through (87/100: the opening scroll must reach Grove 9), the "MYTHICAL!" awakening
        // pop-up and the Mythical hero's page. Throwaway progress; the hero and the old state are put back.
        // The first-hour screens (FTUE_AND_PACING.md changes A and C; L139: new screens join the phone tour and the matrix): on a
        // fresh save of their own, tutorial step 4 ringing Train on the starter's page, the summon card with "joined your
        // team", a campaign defeat card with its advice line and button (1-6 lost by the level-1 start, Auto at 3x), and the
        // Rank Up panel's Prepare fodder card (change D).
        // The tour's own save comes back afterwards; nothing is saved (App.NoSave), and the tutorial's step is reset.
        IEnumerator FtueScreens(Func<string, IEnumerator> snap)
        {
            var keepG = G;
            // Seeded (Core FtueTourSeed): every shape summons the same hero, one not already in the team, so the "joined" line shows
            // on every shot (a random roll gave a duplicate on one shape in proof 47554703617, and correctly nothing joined).
            G = new Game(new SaveData(), Game.FtueTourSeed); G.EnsureDaily(); G.StartWith(GameData.Starters[0]);
            foreach (var tip in Tips.All) Tips.MarkShown(G, tip.Id);   // no first-time tip may cover a shot or end the defeat wait
            CloseModal();
            _heroUid = G.Team[0].uid; Tutorial.Step = 4; Go(ScreenId.Hero); _scroll = Vector2.zero;
            yield return new WaitForSecondsRealtime(2f);
            yield return snap("ftue-tutorial-train");
            Tutorial.Step = 0;
            Go(ScreenId.Summon); yield return new WaitForSecondsRealtime(0.5f);
            G.S.shardCommon = Math.Max(1, G.S.shardCommon);
            DoSummon(GameData.Shard.Common, 1); yield return new WaitForSecondsRealtime(1.5f);
            ShotLog($"SBFTUE summon joined={string.Join(",", G.LastJoined.Select(j => j.id))} team={G.S.team.Count}");
            yield return snap("ftue-summon-joined");
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            // Change F (#164, #166): the Home line under the title on a fresh save (the next modes to open, Hard included), the
            // locked Hard card on Battle modes and the map's Normal/Hard switch before 1-6, then the rank-up goal for a capped hero.
            yield return new WaitForSecondsRealtime(2f);
            ShotLog($"SBFTUE home goal=\"{HomeNext.Goal(G).text}\" hardOpen={G.HardUnlocked}");
            yield return snap("ftue-home-next");
            Go(ScreenId.Modes); yield return new WaitForSecondsRealtime(0.5f);
            yield return snap("ftue-modes-hard-locked");
            _act = 1; _chapterOpen = -1; Go(ScreenId.Campaign); yield return new WaitForSecondsRealtime(0.5f);
            yield return snap("ftue-map-hard-locked");
            _act = 0;
            int keepCl = G.S.cleared; var lead = G.Team[0]; int keepLv = lead.level;
            G.S.cleared = Trials.ArenaUnlock; lead.level = GameData.MaxLevelFor(lead.stars);
            Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
            ShotLog($"SBFTUE home goal=\"{HomeNext.Goal(G).text}\"");
            yield return snap("ftue-home-rankup");
            G.S.cleared = keepCl; lead.level = keepLv;
            Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            G.S.settings.auto = true; G.S.settings.speed = 3;
            int stage = GameData.StagesPerChapter - 1;
            Battle.Begin(BattleSpec.ForStage(stage));
            for (float t = 0; t < 120f && !ModalOpen; t += 0.5f) yield return new WaitForSecondsRealtime(0.5f);
            ShotLog($"SBFTUE defeat modal={ModalOpen} advice=\"{StrengthAdvice.For(G, stage).Text}\"");
            yield return new WaitForSecondsRealtime(1f);
            yield return snap("ftue-defeat-advice");
            Battle.End(ScreenId.Home); CloseModal();
            // Change D: the Rank Up panel's Prepare fodder card, for a capped 3-star Epic in the team with spare 1-star duplicates.
            var ep = G.AddHero("kaito"); ep.level = GameData.MaxLevelFor(ep.stars); G.S.team[G.S.team.Count - 1] = ep.uid;
            foreach (var id in new[] { "pell", "odo" }) for (int i = 0; i < 6; i++) G.AddHero(id);
            G.S.gold = 200000;
            OpenRankUp(ep); yield return new WaitForSecondsRealtime(1.5f);
            var prep = G.PlanFodder(ep);
            ShotLog($"SBFTUE prepare ready={G.FodderReady(ep)}/{ep.stars} steps={prep.Steps.Count} short={prep.Short} gold={prep.Gold}");
            yield return snap("ftue-prepare-fodder");
            CloseModal();
            // Power-level food card (Rank Up All): spare 1-star heroes below max level, shot scrolled to the card.
            OpenRankAll(); _rpScroll = Vector2.zero; yield return new WaitForSecondsRealtime(1f);
            _rpScroll = new Vector2(0, Mathf.Max(0, _rankH)); yield return new WaitForSecondsRealtime(0.5f);
            var pl = G.PlanPowerLevel(G.S.gold);
            ShotLog($"SBFTUE powerlevel heroes={pl.Heroes} gold={pl.Gold} waiting={pl.Waiting}");
            yield return snap("ftue-power-level");
            CloseModal();
            G = keepG; Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
        }

        // The feedback dialog (with the real screenshot of Home behind it) and the play-data consent question, which today
        // only shows when an upload service is built in. New screens join every tour in the same PR (L139).
        IEnumerator PlaytestScreens(Func<string, IEnumerator> snap)
        {
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
            _feedbackScreen = "Home";
            yield return Feedback.Capture(OpenFeedback);
            yield return snap("feedback");
            CloseModal(); DropFeedbackShot();
            ShowConsent(); yield return snap("consent");
            _consentDetails = true; yield return snap("consent-details");
            CloseModal(); _consentDetails = false;
        }

        IEnumerator OrchardScreens(Func<string, IEnumerator> snap)
        {
            var keepOrchard = G.S.orchard; int keepCleared = G.S.cleared;
            G.S.cleared = Math.Max(G.S.cleared, Game.OrchardKeyStage + 1);
            if (G.S.modes != null && !G.S.modes.tips.Contains(OrchardTip)) G.S.modes.tips.Add(OrchardTip);
            G.S.orchard = new OrchardSave { cleared = 87, seeds = 87 };
            // The 14-6 "A secret path opens" pop-up (story text, hook A), then the Orchard with the current grove open (its line).
            Go(ScreenId.Campaign); OrchardRevealModal(); yield return new WaitForSecondsRealtime(0.5f);
            yield return snap("orchard-reveal");
            // Best times on the open grove's cleared tiles 81-87, so the line under each tile is in the shot (UI batch 1 review:
            // the time line next to the painted row frame was never drawn in any tour). Put back afterwards.
            var addedBest = new System.Collections.Generic.List<string>();
            for (int k = 80; k < 87; k++) { var key = BestTimes.Orchard(k); if (!G.S.best.ContainsKey(key)) { G.S.best[key] = new BestTime { t = 2400 + 130 * (k - 80), day = "2026-12-01", power = 1, team = "staged" }; addedBest.Add(key); } }
            CloseModal(); _groveOpen = -1; Go(ScreenId.Orchard); yield return new WaitForSecondsRealtime(0.5f);
            yield return snap("orchard");
            // The top of the screen at scroll 0 (QA build 631, L141): the title, the intro plate (B4) and the Seeds card with its
            // button beside the portrait (B2).
            // Only when the screen opened scrolled down: landscape (and any shape where the grove fits) opens at the title, so a
            // second shot would repeat "orchard" and trip the matrix's SBSHOTDIFF SAME gate (first combined run 47561313182).
            bool openedScrolled = _scroll.y > 1f;
            _scroll = Vector2.zero; yield return new WaitForSecondsRealtime(0.3f);
            if (openedScrolled) yield return snap("orchard-top");
            else ShotLog("SBSHOT orchard-top skipped: the Orchard opened at the top (same as orchard)");
            G.S.orchard = new OrchardSave { cleared = 100, seeds = 100 }; AwakenMythical(); yield return new WaitForSecondsRealtime(0.5f);
            yield return snap("orchard-mythical");
            CloseModal();
            var ash = G.S.heroes.FirstOrDefault(h => h.id == Game.MythicalId);
            if (ash != null) { _heroUid = ash.uid; yield return HeroPageShots(snap); G.S.heroes.Remove(ash); }
            G.S.orchard = keepOrchard; G.S.cleared = keepCleared;
            foreach (var key in addedBest) G.S.best.Remove(key);
            Go(ScreenId.Home);
        }
        // The hero page in its three states: the hero still loading (held for the shot: the model is hidden, the portrait card
        // stands in), the hero there (proof 51187276935 shot after 2.5 s, before the model had loaded, at two shapes), and the
        // skills pane scrolled to its end.
        IEnumerator HeroPageShots(Func<string, IEnumerator> snap)
        {
            LoadingPlaceholder.ShotHold = true; Go(ScreenId.Hero);
            CharacterView View() => _lineup.Count == 1 ? _lineup[0] : null;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < t0 + 5f && (View() == null || View().Unit?.Template?.Id != Game.MythicalId)) yield return null;
            var v = View(); if (v != null && v.Model != null) v.Model.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return snap("ashmira-hero-loading");
            LoadingPlaceholder.ShotHold = false; if (v != null && v.Model != null) v.Model.gameObject.SetActive(true);
            while (Time.realtimeSinceStartup < t0 + 40f && (View() == null || View().Hero == null)) yield return null;
            ShotLog($"SBHEROPAGE model={(View() != null && View().Hero != null ? "shown" : "MISSING")} after {Time.realtimeSinceStartup - t0:0.0} s");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return snap("ashmira-hero");
            _paneScroll.y = _scroll.y = _heroPaneMax; yield return new WaitForSecondsRealtime(0.4f);
            ShotLog($"SBHEROPAGE skills pane scrolls {_heroPaneMax:0} units");
            yield return snap("ashmira-hero-skills-end");
            _paneScroll = _scroll = Vector2.zero;
        }
        // The Heroes screen's Codex tab (UI batch 1 painted its tiles; no tour drew it).
        IEnumerator CodexShot(Func<string, IEnumerator> snap)
        {
            CloseModal(); _scroll = Vector2.zero; _codex = true; Go(ScreenId.Heroes); yield return new WaitForSecondsRealtime(0.5f);
            yield return snap("codex");
            _codex = false; _scroll = Vector2.zero;
        }
        void LogFlash(string name) =>
            ShotLog($"SBFLASH matrix-{name} shown={SkillFx.FlashesShown} skipped={SkillFx.FlashesSkipped} on={(SkillFx.I != null && SkillFx.I.FlashOn ? "yes" : "no")} peak={SkillFx.FlashPeak} fog={RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0} fogColor=#{ColorUtility.ToHtmlStringRGB(RenderSettings.fogColor)}");

        static bool NoPilotArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsNoPilot");
        static bool NoBeatsArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsNoBeats");

        // Beat tour (ANIMATION_STANDARD.md 5, review 2026-12-01-animation-gap.md): one real auto battle with a fixed team, a fixed
        // game seed and a fixed presentation seed, recorded from the battle camera at a fixed 60 steps per game second
        // (Time.captureFramerate), so every frame is exactly 1/60 s of game time however slow the headless renderer is, and
        // two builds give frame-matched before/after GIFs (unity/Tools~/models/beat_gif.mjs: 1x and 0.5x). The battle logs
        // "SBBEAT <frame> contact|cue|hold ..." through BattleController.Beat, so the contact-to-cue delay is measured in
        // frames of the real game. Frames: beats/beat-<frame>.jpg (640x360).
        public const int BeatFps = 60, BeatSeconds = 20, BeatSeed = 20261201;
        public static readonly string[] BeatTeam = { "bastian", "aurelia", "nyssa", "aldric" };   // heavy, shield, daggers, blade
        // The first segment opens with every ultimate (they start ready) and its 20 s end before the basics come round, so two
        // more segments follow (motion audit 2026-12-04): basic strikes and counters (every skill but the first on cooldown,
        // the team holding Counter so the foes' single-target blows are answered), led by Solenne (cast-style strike in a
        // gown); and the Titan's blows. The first segment stays as it was, so its frames still match older builds.
        public const int BasicsSeconds = 12, TitanBeatSeconds = 14;   // about 3 min more of the 35-min smoke tour (it took 26 min on 2026-12-04)
        public static readonly string[] BasicsTeam = { "solenne", "bastian", "nyssa", "aldric" };   // cast-strike, heavy, daggers, blade
        IEnumerator BeatTour()
        {
            int stage = 4 * GameData.StagesPerChapter + 1;   // a fight long enough for basic strikes after the ultimates
            yield return BeatSegment("beats", BeatTeam, BattleSpec.ForStage(stage), BeatSeconds, null);
            yield return BeatSegment("beats-basics", BasicsTeam, BattleSpec.ForStage(stage), BasicsSeconds, BasicsOnly);
            yield return BeatSegment("beats-titan", BeatTeam, BattleSpec.TitanPractice(), TitanBeatSeconds, null);
        }
        // Basics segment: only the first skill is usable for the whole fight (cooldowns far past its end) and the team holds
        // Counter, so the recording shows strikes, their reactions and counters instead of ultimates.
        static void BasicsOnly(Core.Battle b)
        {
            foreach (var u in b.Allies.Concat(b.Waves.SelectMany(w => w)))
                for (int i = 1; i < u.Cds.Length; i++) u.Cds[i] = 99;
            foreach (var u in b.Allies) u.Effects.Add(new Effect { Type = FxType.Counter, Turns = 99 });
        }
        IEnumerator BeatSegment(string name, string[] team, BattleSpec spec, int seconds, System.Action<Core.Battle> setup)
        {
            var real = G; var keepSpeed = real.S.settings.speed; var keepAuto = real.S.settings.auto; bool keepNoSave = NoSave;   // restore what we found (screenshot mode keeps it on for the whole run)
            string dir = Path.Combine(_shotDir, name); Directory.CreateDirectory(dir);
            // The Titan practice fight before this tour is still running (its loop would act in this battle too: run
            // 46603108578 showed two actors at once), so it ends first.
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            Game Fresh()
            {
                var g = new Game(new SaveData(), seed: BeatSeed);
                g.StartWith(GameData.Starters[0]);
                g.S.team.Clear();
                foreach (var id in team) { var h = g.AddHero(id); h.level = 20; h.stars = 3; g.S.team.Add(h.uid); }
                g.S.settings.auto = true; g.S.settings.speed = 1; g.S.settings.autoReplay = false;
                return g;
            }
            G = Fresh(); NoSave = true; _lineupKey = "";
            CloseModal(); Go(ScreenId.Home);
            // A warm-up battle loads every model of the fight (the team and both enemy waves are preloaded too), then ends;
            // the recorded battle starts from the same seed with every model cached, at fixed game time from its first frame,
            // so two builds play the same fight frame for frame.
            if (spec.Mode == BattleMode.Stage) HeroModels.Preload(Game.StageWaves(spec.Stage).SelectMany(w => w).Select(e => (e.Template.Id, e.El, false, true)).ToList());
            Battle.Begin(spec);
            float wait = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < wait && !(Battle.Views.Any() && Battle.Views.All(v => v == null || v.Hero != null))) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            Battle.End(ScreenId.Home);
            yield return null;
            G = Fresh(); _lineupKey = "";
            int frame0 = 0; var beat = new System.Collections.Generic.List<string>();
            System.Action<string> log = s => { string line = $"SBBEAT {Time.frameCount - frame0} {s}"; beat.Add(line); ShotLog(line); };
            UnityEngine.Random.InitState(BeatSeed);
            Time.captureFramerate = BeatFps;
            BattleController.Beat = log;
            frame0 = Time.frameCount;
            Battle.Begin(spec);
            if (setup != null && Battle.Engine != null) setup(Battle.Engine);
            ShotLog($"SBBEAT-START {name} fps={BeatFps} seconds={seconds} team={string.Join(",", team)} seed={BeatSeed}");
            var small = new Texture2D(640, 360, TextureFormat.RGB24, false);
            try
            {
                for (int f = 0; f < BeatFps * seconds && Battle.InProgress; f++)
                {
                    yield return new WaitForEndOfFrame();
                    var rt = RenderTexture.GetTemporary(640, 360, 0);
                    MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    Graphics.Blit(tex, rt); Destroy(tex);
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    MarkOffscreen(); small.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); small.Apply(false);
                    RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                    File.WriteAllBytes(Path.Combine(dir, $"beat-{f:0000}.jpg"), small.EncodeToJPG(85));
                }
            }
            finally
            {
                BattleController.Beat = null; Time.captureFramerate = 0; Destroy(small);
                if (Battle.InProgress) Battle.End(ScreenId.Home);
                G = real; real.S.settings.speed = keepSpeed; real.S.settings.auto = keepAuto; NoSave = keepNoSave; _lineupKey = "";
                CloseModal(); Go(ScreenId.Home);
            }
            try { File.WriteAllLines(Path.Combine(dir, "beats.log"), beat); } catch (Exception) { }
            ShotLog($"SBBEAT-DONE {name} events={beat.Count}");
        }
        static bool NoCapesArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsNoCapes");
        static bool NoPuzzleArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsNoPuzzle");

        // Ashmira's two forms in a real battle (ASHMIRA_FORMS.md): she leads a team on auto in an Act II stage; the tour shoots
        // the moment Ripen makes her the Ember Queen and the moment she is back, and logs the hand items' swap bones each time
        // (acc_form1 = pomegranate, acc_form2 = seed-blade: the inactive one at scale 0). Throwaway save, nothing written.
        // The fight is also recorded frame by frame like the beat tour (beats-ashmira/, 640x360 at FormFps, SBBEAT lines in
        // beats.log) so the art review sees both forms, the swap and the cape and tail physics. A teammate starts hurt so Ripen
        // comes on her first turn; recording stops 2 s after she is back in form 1 (or at FormSeconds). The beat tour's own
        // team stays as it is (its frames are compared build to build).
        public const int FormFps = 30, FormSeconds = 70;
        IEnumerator FormTour()
        {
            ShotLog("form tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            CloseModal();
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
            // A throwaway game with a team fit for Act II (art review of build 47026289855: the tour's own starter team, level 1,
            // fell at once to 12-2 and left her alone 1 vs 3): Ashmira with the strong probe lineup's Maelis, Aurelia and Vaelith,
            // all 6 stars, level 60, Mythic +10 gear (what a player who opened the Orchard has).
            var real = G;
            G = new Game(new SaveData(), seed: BeatSeed);
            G.StartWith(GameData.Starters[0]); G.S.team.Clear();
            HeroSave ash = null;
            foreach (var id in new[] { Game.MythicalId, "maelis", "aurelia", "vaelith" })
            {
                var h = G.AddHero(id); h.stars = GameData.MaxStars; h.level = GameData.MaxLevelFor(h.stars);
                foreach (GameData.Slot sl in System.Enum.GetValues(typeof(GameData.Slot))) { var gr = G.MakeGear(5, sl); gr.level = GameData.GearMaxLevel; G.Equip(h, gr); }
                G.S.team.Add(h.uid); if (ash == null) ash = h;
            }
            _heroUid = ash.uid; Go(ScreenId.Hero); yield return new WaitForSecondsRealtime(3f); yield return Shot("ashmira-hero");
            G.S.settings.auto = true; G.S.settings.speed = 1;
            string dir = Path.Combine(_shotDir, "beats-ashmira"); Directory.CreateDirectory(dir);
            var beat = new System.Collections.Generic.List<string>(); int frame0 = Time.frameCount;
            BattleController.Beat = s => { string line = $"SBBEAT {Time.frameCount - frame0} {s}"; beat.Add(line); ShotLog(line); };
            Time.captureFramerate = FormFps;
            Battle.Begin(BattleSpec.ForStage(GameData.ClassicStages + 7));   // 12-2: a real Act II fight
            var mate = Battle.Engine?.Allies.FirstOrDefault(x => x.Hero?.Id != Game.MythicalId);
            if (mate != null) mate.Hp = mate.MaxHp / 2;   // someone hurt: the AI casts Ripen when it is ready (it starts ready)
            frame0 = Time.frameCount;
            var small = new Texture2D(640, 360, TextureFormat.RGB24, false);
            int lastForm = 1, shots = 0, frames = 0, stopAt = -1, shotAt = -1;
            try
            {
            while (Battle.InProgress && frames < FormFps * FormSeconds && (stopAt < 0 || frames < stopAt))
            {
                yield return new WaitForEndOfFrame();
                var rt = RenderTexture.GetTemporary(640, 360, 0);
                MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();
                Graphics.Blit(tex, rt); Destroy(tex);
                var prevRt = RenderTexture.active; RenderTexture.active = rt;
                MarkOffscreen(); small.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); small.Apply(false);
                RenderTexture.active = prevRt; RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(Path.Combine(dir, $"beat-{frames:0000}.jpg"), small.EncodeToJPG(85)); frames++;
                var u = Battle.Engine?.Allies.FirstOrDefault(x => x.Hero?.Id == Game.MythicalId);
                if (u != null && u.Form != lastForm)
                {
                    lastForm = u.Form; shotAt = frames + FormFps * 9 / 10;   // the still after the transformation beat
                    beat.Add($"SBBEAT {Time.frameCount - frame0} form {u.Form}");
                }
                if (u != null && shotAt >= 0 && frames >= shotAt)
                {
                    shotAt = -1;
                    var v = Battle.Views.FirstOrDefault(x => x != null && x.Unit == u);
                    var root = v != null ? v.transform : null;
                    var a = root != null ? BodyShaper.Find(root, HeroForms.Form1Bone) : null; var b = root != null ? BodyShaper.Find(root, HeroForms.Form2Bone) : null;
                    ShotLog($"SBFORM form={u.Form} acc_form1={(a != null ? a.localScale.x.ToString("0.00") : "none")} acc_form2={(b != null ? b.localScale.x.ToString("0.00") : "none")}");
                    yield return Shot(u.Form == 2 ? "ashmira-queen" : "ashmira-back"); shots++;
                    if (u.Form == 1) stopAt = frames + FormFps * 2;
                }
            }
            }
            finally { BattleController.Beat = null; Time.captureFramerate = 0; Destroy(small); }
            try { File.WriteAllLines(Path.Combine(dir, "beats.log"), beat); } catch (Exception) { }
            ShotLog($"SBFORM-BEATS frames={frames} events={beat.Count}");
            if (shots == 0) ShotLog("SBFORM no switch seen in time");
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            G = real;
            _lineupKey = "";
            ShotLog($"form tour: {shots} shots");
        }

        // Hell's Puzzle (docs/sigilbound/art/HELLS_PUZZLE.md, BattleController.Puzzle.cs): a skeleton-library pilot hero holds
        // it (throwaway save, nothing written), stands on Home with the pendant at its hip, then fights a campaign boss on
        // auto. Each beat of the cinematic freezes the battle (time scale 0) for one cropped frame: dormant, awakening,
        // opening, bloom (the 5 unfold phases with snap and spent), the chains, the impact and the holder's flinch. Log
        // lines: "SBPUZZLE beat <name> glow=<hp_glow scale>" plus the battle's own SBPUZZLE open/crush/price lines with the
        // damage and the cost. Waves before the boss run at 3x; the boss wave at 1x. High quality (Low halves the chains).
        // The close-up (Core/PuzzleCloseup.cs): dormant, awakening, opening and bloom are shot from it, the chains and
        // everything after from the battle view; each beat logs cam=closeup|easing|battle and its weight, and the
        // close-up beats a "SBPUZZLE cam=closeup beat=<name>" line.
        IEnumerator PuzzleTour()
        {
            ShotLog("puzzle tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: never inherit a running battle
            CloseModal();
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
            RigProfiles.ForceLegacy = false;
            var pilot = RigProfiles.Table.Keys.FirstOrDefault(k => k != "titan" && GameData.Hero(k) != null) ?? GameData.Starters[0];
            var keepTeam = G.S.team.ToList(); bool keepOwned = G.S.puzzleOwned; int keepHolder = G.S.puzzleHolder;
            var ph = G.AddHero(pilot); ph.stars = GameData.MaxStars; ph.level = GameData.MaxLevelFor(ph.stars);
            G.S.team.Clear(); G.S.team.Add(ph.uid); G.S.team.AddRange(keepTeam.Where(x => x != ph.uid).Take(3));
            G.S.puzzleOwned = true; G.EquipPuzzle(ph);
            ShotLog($"SBPUZZLE tour holder={pilot}");
            Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(5f);
            var hv = _lineup.FirstOrDefault(x => x != null && x.Unit != null && x.Unit.Template.Id == pilot);
            var hp = HellsPuzzle.Of(hv);
            ShotLog($"SBPUZZLE home hung={(hp != null && hp.Hung ? "true" : "false")} glow={(hp != null ? hp.GlowNow : -1):0.00}");
            yield return Shot("puzzle-home");
            var q = Quality.I; string keepChoice = q != null ? q.Choice : null, keepFps = q != null ? q.FpsMode : null;
            if (q != null) q.Set("High", q.FpsMode);
            string pending = null, pendingHold = null; int n = 0; bool opened = false;
            BattleController.PuzzleBeatHook = b => { pending = b; Time.timeScale = 0f; };
            BattleController.PuzzleHoldHook = h => { pendingHold = h; Time.timeScale = 0f; };   // the breathing hold's extremes
            BattleController.ForgetPuzzleCloseup();   // the close-up plays (awakening, opening and bloom are shot from it)
            ShotLog($"SBPUZZLE tour reduceMotion={(Access.ReduceMotion ? "true" : "false")}");
            G.S.settings.auto = true; G.S.settings.speed = 1;
            int stage = GameData.StagesPerChapter * 2 - 1;   // 2-6, a boss stage
            Battle.Begin(BattleSpec.ForStage(stage));
            float until = Time.realtimeSinceStartup + 240f, spentAt = -1;
            while (Battle.InProgress && Time.realtimeSinceStartup < until)
            {
                var core = Battle.Engine;
                if (pending == null && pendingHold == null && core != null) Time.timeScale = core.Wave < core.Waves.Count - 1 && !opened ? 3f : 1f;
                if (pending != null)
                {
                    var b = pending; pending = null; opened = true; n++;
                    var view = Battle.Engine?.Allies.FirstOrDefault(u => u.Puzzle);
                    yield return ShotCrop($"puzzle-{n}-{b}");
                    var pv = FindObjectsByType<HellsPuzzle>(FindObjectsSortMode.None).FirstOrDefault();
                    float cw = Battle.PuzzleCamWeight;
                    ShotLog($"SBPUZZLE beat {b} cam={(cw >= 0.999f ? "closeup" : cw > 0.001f ? "easing" : "battle")} w={cw:0.00} glow={(pv != null ? pv.GlowNow : -1):0.00} at={Battle.PuzzleClock:0.00} holderHp={view?.Hp}/{view?.MaxHp}");
                    if (cw >= 0.999f) ShotLog($"SBPUZZLE cam=closeup beat={b}");
                    Time.timeScale = 1f;
                    if (b == "spent") spentAt = Time.realtimeSinceStartup;
                }
                if (pendingHold != null)
                {
                    var h = pendingHold; pendingHold = null;
                    var pv = FindObjectsByType<HellsPuzzle>(FindObjectsSortMode.None).FirstOrDefault();
                    string lit = "lit=-1";
                    yield return ShotCrop($"puzzle-{h}", () => lit = BoxLit(pv));
                    float cw = Battle.PuzzleCamWeight;
                    ShotLog($"SBPUZ hold {h} t={Battle.PuzzleClock:0.00} open={(pv != null ? 1f - pv.BreathInNow : -1):0.000} in={(pv != null ? pv.BreathInNow : -1):0.000} glow={(pv != null ? pv.GlowShown : -1):0.00} boneGlow={(pv != null ? pv.GlowNow : -1):0.00} cam={(cw >= 0.999f ? "closeup" : cw > 0.001f ? "easing" : "battle")} w={cw:0.00} {lit}");
                    Time.timeScale = 1f;
                }
                if (spentAt > 0 && Time.realtimeSinceStartup - spentAt > 2f) { yield return ShotCrop("puzzle-after"); break; }
                yield return null;
            }
            if (!opened) ShotLog("SBPUZZLE did not open (the boss wave was not reached in time)");
            BattleController.PuzzleBeatHook = null; BattleController.PuzzleHoldHook = null;
            Time.timeScale = 1f;
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            if (q != null) q.Set(keepChoice, keepFps);
            G.S.team.Clear(); G.S.team.AddRange(keepTeam); G.S.puzzleOwned = keepOwned; G.S.puzzleHolder = keepHolder; G.Release(ph, false);
            _lineupKey = "";
            ShotLog($"puzzle tour: {n} beats");
        }

        // Spring capes in real game frames (docs/sigilbound/art/PHYSICS.md, batches 1 and 2): six caped heroes, each alone
        // on the arena, close up from the battle camera's 33 degrees, side on so the cape shows, playing live (not posed)
        // so the spring solver carries its history from frame to frame. Batch 1: kaija (5 x 4 bones), wick and nocturne
        // (the worst cape severities before the fix), aurelia; batch 2: clemence and ottavia (the two SHIP WITH NOTE heroes).
        // Each hero's attack is the clip its note or its tuning came from (overrides.json), else its first strike, and
        // the frames centre on that note's time. Graphics are forced to High (Low quality runs the chains kinematic) and
        // the frame time is capped at the solver's catch-up limit (4 steps of 1/60 s) so a slow software-GL frame never
        // drops or resets the simulation: animation and cloth slow down together. JPEGs cape-<hero>-<state>, one log
        // line per frame: "SBCAPE <hero> <state> joints=<n> active=<bool> steps=<fixed steps since the last frame> clip=..".
        static readonly (string id, string attack, float[] at, bool backAtNote)[] CapeHeroes =
        {
            ("kaija", "Ult_Uppercut", null, false),          // 4-bone chains: 3 let the knee through the hem at the end of this clip
            ("wick", null, null, false),
            ("nocturne", null, null, false),
            ("ottavia", "Spear_Thrust", new[] { 0.7f, 0.87f, 1.0f }, false),     // note: f26 soft crease at the hem (side)
            ("aurelia", null, null, false),
            ("leofric", null, null, false),        // Legendary batch 1 (step 152): capes on chains, as Aldric
            ("pyrrhus", null, null, false),
            ("stormbearer", null, null, false),
            ("ulfgar", "Sword_Attack", null, true),   // owner 2026-12-04: the cape passed into his back plate (cape_clear.py + inflate)
            ("ysabeau", null, null, false),        // wings on chains: lying flat in Death01 / Defeat (FloorBand 0.25, 2026-12-03)
        };
        // Heroes whose lying pose is also shot from the front and from behind at the battle camera's height (33 degrees), at
        // the end of Death01 and of Defeat: a wing or cape propping the body up reads from the side the camera sees in battle.
        static readonly System.Collections.Generic.HashSet<string> CapeLyingAround = new System.Collections.Generic.HashSet<string> { "ysabeau" };
        static readonly float[] CapeAttackFrac = { 0.3f, 0.5f, 0.75f };
        static readonly float[] CapeDeathFrac = { 0.3f, 0.55f, 0.85f };   // Death01: the fall, then lying on the cape (L043), plus a top view

        // The same hero loaded several times stands at the same height every time (L377: it varied by up to 5 cm, which put lying
        // heroes' arms and tails under the floor in one build and not in the next). Each load logs "SBHEIGHT <hero> load=<k>
        // root=<y> pelvis=<y>" (metres above the view's floor, the idle frozen at its first frame); tools/unity-smoke-check.sh
        // fails a hero whose loads differ by more than 2 mm.
        static readonly string[] HeightHeroes = { "clemence", "kaija" };
        const int HeightLoads = 6;
        IEnumerator LoadHeights()
        {
            ShotLog("load heights on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            foreach (var id in HeightHeroes)
                for (int k = 0; k < HeightLoads; k++)
                {
                    var def = GameData.Hero(id);
                    var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "C0" }, Vector3.zero, 0f, 1f);
                    float wait = Time.realtimeSinceStartup + 40f;
                    while (Time.realtimeSinceStartup < wait && v.Hero == null) yield return null;
                    if (v.Hero == null) ShotLog($"load heights {id}: model did not load");
                    else
                    {
                        yield return new WaitForSecondsRealtime(0.4f);   // past PopIn's settle
                        var pelvis = BodyShaper.Find(v.Hero.Root.transform, "pelvis");
                        v.Hero.Pose(v.Hero.Style.Idle != null && v.Hero.Has(v.Hero.Style.Idle) ? v.Hero.Style.Idle : "Idle", 0f);
                        float floorY = v.transform.position.y;
                        ShotLog(string.Format(System.Globalization.CultureInfo.InvariantCulture, "SBHEIGHT {0} load={1} root={2:0.0000} pelvis={3:0.0000}",
                            id, k, v.Hero.Root.transform.position.y - floorY, pelvis != null ? pelvis.position.y - floorY : 0f));
                    }
                    Destroy(v.gameObject);
                    yield return null;
                }
        }

        IEnumerator CapeTour()
        {
            ShotLog("capes tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: never inherit a running battle
            CloseModal();
            _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true; _lineupKey = "";
            // an empty lineup has the key "", the same as the reset key above, so UpdateLineup returned early and the home team
            // stayed standing in the shot, in front of the hero (seen in runs 47501235035 and 47510713869): clear it by hand
            ClearLineup();
            Go(ScreenId.Home);
            RigProfiles.ForceLegacy = false;
            var q = Quality.I; string keepChoice = q != null ? q.Choice : null, keepFps = q != null ? q.FpsMode : null;
            if (q != null) q.Set("High", q.FpsMode);
            float keepTs = Time.timeScale, keepMaxDt = Time.maximumDeltaTime;
            Time.timeScale = 1f;
            Time.maximumDeltaTime = SpringSolver.Step * SpringSolver.MaxSteps;
            float tourStart = Time.realtimeSinceStartup;
            // the battle light's terms as the close-ups see them (L454: the close-ups matched the card, battle size did not)
            ShotLog($"SBCAPELIGHT edge={Shader.GetGlobalFloat("_SigilEdge"):0.00} lift={Shader.GetGlobalFloat("_SigilLift"):0.00} sun={(Arena.Sun != null ? Arena.Sun.intensity : 0):0.00} amb={RenderSettings.ambientLight.grayscale:0.000}");
            yield return new WaitForSecondsRealtime(1f);
            // Gear pass (docs/sigilbound/art/GEAR_PHYSICS.md 7): the heroes a build was asked to clip-check (-sbClipHeroes) that
            // carry spring chains get the same live frames, named gear-<hero>-<state> with SBGEAR lines (information: the
            // cape gates read SBCAPE only), and in the run the hero really travels at the battle's run-in speed, so the frames
            // show world inertia (L250). The clip tour's frozen poses cannot judge springs (L126).
            var gearIds = new System.Collections.Generic.List<string>();
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-sbClipHeroes=", StringComparison.Ordinal)) gearIds.AddRange(a.Substring(14).Split(',').Where(x => x.Length > 0));
            var tour = CapeHeroes.Select(h => (h.id, h.attack, h.at, h.backAtNote, gear: false)).Concat(gearIds.Select(g => (id: g, attack: (string)null, at: (float[])null, backAtNote: false, gear: true))).ToList();
            foreach (var (id, attackPick, attackAt, backAtNote, gear) in tour)
            {
                string shotTag = gear ? "gear" : "cape", logTag = gear ? "SBGEAR" : "SBCAPE"; float travel = 0f;
                var def = GameData.Hero(id);
                if (def == null) { ShotLog($"capes {id}: no such hero"); continue; }
                var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "C0" }, Vector3.zero, 0f, 1f);
                float wait = Time.realtimeSinceStartup + 40f;
                while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                if (v == null || v.Hero == null) { ShotLog($"capes {id}: model did not load"); if (v) Destroy(v.gameObject); continue; }
                var m = v.Hero;
                var sb = m.Root.GetComponentInChildren<SpringBones>();
                if (sb == null) { ShotLog($"capes {id}: no spring chains"); Destroy(v.gameObject); continue; }
                var pelvis = BodyShaper.Find(m.Root.transform, "pelvis");
                var smr = m.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                const float H = 2.4f;
                float el = 33f * Mathf.Deg2Rad, dist = H * 1.9f, az = 90f;   // side on (the hero faces +Z)
                void Cam()
                {
                    var c = pelvis != null ? pelvis.position : v.transform.position;
                    var look = new Vector3(c.x, H * 0.42f, c.z);
                    float a = az * Mathf.Deg2Rad;
                    Arena.Override(look + new Vector3(Mathf.Sin(a) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(a) * Mathf.Cos(el)) * dist, look, 34f, 1f);
                }
                // game time, frame by frame, the camera re-applied every frame (the menu framing clears overrides)
                IEnumerator Advance(float seconds)
                {
                    float until = Time.time + seconds;
                    while (Time.time < until) { if (travel > 0f) v.transform.position += v.transform.forward * travel * Time.deltaTime; Cam(); yield return null; }
                    Cam();
                }
                long lastSteps = sb.StepsRun; float clipStart = Time.time; string curClip = null;
                IEnumerator Frame(string state, bool turned = false)
                {
                    Cam();
                    if (turned) { yield return null; Cam(); }   // a new camera side: let the arena compose it once first
                    yield return ShotCrop($"{shotTag}-{id}-{state}");
                    long steps = sb.StepsRun - lastSteps; lastSteps = sb.StepsRun;
                    bool active = sb.isActiveAndEnabled && !sb.Kinematic && !SpringBones.LowQuality() && steps > 0;
                    // low: lowest simulated chain node (not the roots on the body) above the hero's floor (m; the solver's ground is the holder's y 0, L043);
                    // bounds: the skinned renderer's world box (y range) and whether it was drawn (stale bounds = culled)
                    float floorY = v.transform.position.y, low = sb.LowestNodeY() - floorY;
                    string bounds = smr != null ? $"{smr.bounds.min.y - floorY:0.00}..{smr.bounds.max.y - floorY:0.00} drawn={(smr.isVisible ? "true" : "false")} offscreenUpdate={(smr.updateWhenOffscreen ? "true" : "false")}" : "none";
                    ShotLog($"{logTag} {id} {state} joints={sb.Joints} active={(active ? "true" : "false")} steps={steps} clip={curClip} t={Time.time - clipStart:0.00} low={low:0.000} bounds={bounds}" + (gear ? $" nodes={sb.NodeHeights(floorY)} lay={sb.LayStates()}" : ""));
                }
                bool Begin(string clip, bool loop, bool clamp = false)
                {
                    if (clip == null || !m.Has(clip)) { ShotLog($"capes {id}: no clip {clip}"); return false; }
                    m.Play(clip, loop, 0.12f, 1f, clamp); curClip = clip; clipStart = Time.time; return true;
                }
                // At (seconds into the current clip): advance to it, then shoot
                IEnumerator At(float t, string state, bool turned = false) { yield return Advance(clipStart + t - Time.time); yield return Frame(state, turned); }

                float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
                // warm-up: a second of idle with the solver live, then the idle frame
                Begin(m.Style.Idle != null && m.Has(m.Style.Idle) ? m.Style.Idle : "Idle", true);
                yield return Advance(1f);
                ShotLog($"capes {id}: {sb.Joints} spring joints, kinematic={sb.Kinematic}, tier={(q != null ? q.TierName : "?")}, warm-up {(Time.frameCount - f0) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0):0.0} fps");
                yield return Frame("idle");
                // run (the battle's own speed, HeroModel.Run): half a second into the stride, three frames over one step, then from behind
                if (m.Has("Run"))
                {
                    m.Run(); curClip = "Run"; clipStart = Time.time; if (gear) travel = 2.6f;
                    yield return At(0.5f, "run-0"); yield return At(0.65f, "run-1"); yield return At(0.8f, "run-2");
                    yield return Advance(clipStart + 0.95f - Time.time);
                    az = 180f; yield return Frame("run-back", true); az = 90f;
                    travel = 0f; v.transform.position = Vector3.zero;   // back home in one jump: not carried (SpringSolver.CarryLimit)
                }
                else ShotLog($"capes {id}: no clip Run");
                // the attack or dash
                var atk = attackPick != null && m.Has(attackPick) ? attackPick : m.Style.Strike.FirstOrDefault(m.Has);
                if (Begin(atk, false))
                {
                    float len = m.Length(atk);
                    for (int k = 0; k < 3; k++)
                    {
                        float t = attackAt != null ? Mathf.Min(attackAt[k], len * 0.98f) : len * CapeAttackFrac[k];
                        if (backAtNote && k == 1) { yield return Advance(clipStart + t - Time.time); az = 180f; yield return Frame("attack-note-back", true); az = 90f; }
                        yield return At(t, $"attack-{k}", backAtNote && k == 1);
                    }
                    yield return Advance(Mathf.Max(0f, clipStart + len - Time.time));
                }
                // a hit, then the Death01 fall straight out of it
                var hit = m.Style.Hit.FirstOrDefault(m.Has);
                if (Begin(hit, false)) yield return At(m.Length(hit) * 0.4f, "hit");
                var death = m.Style.Death.FirstOrDefault(m.Has) ?? "Death01";   // the fall this hero really plays
                if (Begin(death, false, true))
                {
                    float len = m.Length(death);
                    for (int k = 0; k < 3; k++) yield return At(len * CapeDeathFrac[k], $"death-{k}");
                    // lying still: the same pose from high above (70 degrees) - from the battle camera's 33 degrees a cape
                    // flat under the body and a cape missing look the same (L043)
                    el = 70f * Mathf.Deg2Rad; yield return Frame("death-2-top", true); el = 33f * Mathf.Deg2Rad;
                    if (CapeLyingAround.Contains(id)) { az = 0f; yield return Frame("death-2-front", true); az = 180f; yield return Frame("death-2-back", true); az = 90f; }
                }
                // Defeat (the battle-lost fall): its end frame from the front and from behind
                if (CapeLyingAround.Contains(id) && Begin(m.Style.Defeat, false, true))
                {
                    float len = m.Length(m.Style.Defeat);
                    yield return Advance(len * 0.95f);
                    az = 0f; yield return Frame("defeat-end-front", true); az = 180f; yield return Frame("defeat-end-back", true); az = 90f;
                }
                ShotLog($"capes {id}: done in {Time.realtimeSinceStartup - t0:0.0} s");
                Arena.ClearOverride();
                Destroy(v.gameObject);
                yield return null;
            }
            Time.maximumDeltaTime = keepMaxDt; Time.timeScale = keepTs;
            if (q != null) q.Set(keepChoice, keepFps);
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
            ShotLog($"capes tour took {Time.realtimeSinceStartup - tourStart:0.0} s");
        }

        // Skeleton library pilot (docs/sigilbound/art/SKELETON_LIBRARY.md): each migrated hero alone on the arena, battle
        // camera (33 degrees up, three-quarter front), playing ten battle states, frozen at six points of each clip
        // (HeroModel.Pose: exact frames at any frame rate). Shot twice, first on the legacy path (RigProfiles.ForceLegacy),
        // then on the skeleton library, so before and after are the same frames of the same build. Frames are cropped
        // JPEGs named pilot-<pass>-<hero>-<state>-<k>; each logs "SBPOSE <pass> <hero> <state> <k> clip=.. head=.. top=..
        // wide=.." (head height, bounds top and width in units of the figure's height marker) for the review.
        static readonly string[] PilotStates = { "idle", "walk", "run", "attack", "cast", "ultimate", "hit", "heavyhit", "death", "victory" };
        static readonly float[] PilotFrames = { 0.08f, 0.24f, 0.4f, 0.56f, 0.72f, 0.9f };

        static string PilotClip(HeroModel m, string id, string state)
        {
            var st = m.Style;
            if (id == "titan")
            {
                var ts = TitanSpec.Current;
                string move = state switch { "idle" => "idle", "walk" => "walk", "run" => "leap", "attack" => "fists", "cast" => "breath", "ultimate" => "sweep", "victory" => "roar", "death" => "collapse", _ => null };
                if (move != null) { var c = ts.ClipOf(move, null); if (c != null && m.Has(c)) return c; }
                if (state == "hit") return m.Has("Titan_Hit") ? "Titan_Hit" : "HitReact";
                if (state == "heavyhit") return m.Has("Titan_HitBig") ? "Titan_HitBig" : "Hit_Head";
            }
            switch (state)
            {
                case "idle": return st.Idle;
                case "walk": return "Walk_Loop";
                case "run": return "Run";
                case "attack": return st.Strike.FirstOrDefault(m.Has) ?? st.Strike.FirstOrDefault();
                case "cast": return st.Cast;
                case "ultimate": { var u = HeroUlts.ClipFor(id); return u != null && m.Has(u) ? u : st.Ult; }
                case "hit": return st.Hit.FirstOrDefault(m.Has);
                case "heavyhit": return st.BigHit.FirstOrDefault(m.Has);
                case "death": return st.Death.FirstOrDefault(m.Has);
                default: return st.Win;
            }
        }

        IEnumerator PilotTour()
        {
            ShotLog("pilot tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // the Titan practice fight before this is still running
            CloseModal();
            _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true; _lineupKey = "";
            Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1f);
            var keepTs = Time.timeScale;
            foreach (var pass in new[] { "legacy", "library" })
            {
                RigProfiles.ForceLegacy = pass == "legacy";
                foreach (var id in RigProfiles.Table.Keys)
                {
                    bool titan = id == "titan";
                    var def = titan ? GameData.Titan : GameData.Hero(id);
                    if (def == null) { ShotLog($"pilot {id}: no such hero"); continue; }
                    var u = titan ? Sigilbound.Core.Battle.TitanUnit(1000, Element.Flame)
                                  : new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "P0" };
                    float scale = titan ? (float)TitanSpec.Current.ViewScale : 1f;
                    var v = CharacterView.Create(u, Vector3.zero, 0f, scale);
                    float wait = Time.realtimeSinceStartup + 40f;
                    while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                    if (v == null || v.Hero == null) { ShotLog($"pilot {pass} {id}: model did not load"); if (v) Destroy(v.gameObject); continue; }
                    yield return new WaitForSecondsRealtime(0.5f);
                    var m = v.Hero;
                    // battle camera: 33 degrees up, 35 degrees round from the front, framing the whole figure
                    float H = titan ? (float)TitanSpec.Current.ModelHead * scale * 1.25f : 2.3f;
                    var look = new Vector3(0, H * 0.45f, 0);
                    float dist = H * 2.6f, el = 33f * Mathf.Deg2Rad, az = 35f * Mathf.Deg2Rad;
                    var camPos = look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist;
                    Arena.Override(camPos, look, 34f, 1f);
                    ShotLog($"pilot {pass} {id}: rig {(m.Humanoid != null ? "humanoid " + m.Humanoid.Profile.Skeleton + " gait " + m.Humanoid.Profile.Gait : "legacy")}");
                    foreach (var state in PilotStates)
                    {
                        var clip = PilotClip(m, id, state);
                        if (clip == null || !m.Has(clip)) { ShotLog($"pilot {pass} {id} {state}: no clip ({clip})"); continue; }
                        for (int k = 0; k < PilotFrames.Length; k++)
                        {
                            Arena.Override(camPos, look, 34f, 1f);   // the menu framing clears overrides
                            m.Pose(clip, PilotFrames[k]);
                            yield return null; yield return null;
                            m.Pose(clip, PilotFrames[k]);   // after the arena camera and any LateUpdate settled
                            LogPose(pass, id, state, k, clip, v);
                            yield return ShotCrop($"pilot-{pass}-{id}-{state}-{k}");
                        }
                    }
                    // Physics standard (Core/Rig/RigPhysics.cs): the body colliders drawn over the idle, then the run played
                    // live so chains (Nyssa's soft wings) swing; frames named pilot-<pass>-<hero>-physics-<k>.
                    var phys = m.Root.GetComponentInChildren<BodyPhysics>();
                    var marks = new System.Collections.Generic.List<GameObject>();
                    if (phys != null)
                    {
                        var idleClip = PilotClip(m, id, "idle");
                        m.Pose(idleClip, 0.3f);
                        var mat = Materials.Unlit(new Color(0.25f, 1f, 0.45f, 0.38f));
                        foreach (var b in phys.Bodies)
                        {
                            var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                            Destroy(g.GetComponent<Collider>());
                            g.GetComponent<Renderer>().sharedMaterial = mat;
                            var c = b.Collider; var t = c.transform;
                            g.transform.SetParent(t, false);
                            g.transform.localPosition = c.center;
                            g.transform.localRotation = c.direction == 0 ? Quaternion.Euler(0, 0, 90) : c.direction == 2 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
                            g.transform.localScale = new Vector3(c.radius * 2f, Mathf.Max(c.height, c.radius * 2f) * 0.5f, c.radius * 2f);
                            marks.Add(g);
                        }
                        ShotLog($"pilot {pass} {id}: physics {phys.Bodies.Count} colliders, {phys.ChainJoints} chain joints");
                    }
                    Arena.Override(camPos, look, 34f, 1f);
                    yield return null; yield return null;
                    yield return ShotCrop($"pilot-{pass}-{id}-physics-0");
                    foreach (var g in marks) Destroy(g);
                    var runClip = PilotClip(m, id, "run");
                    if (runClip != null && m.Has(runClip))
                    {
                        m.Play(runClip, true, 0f, 1f);
                        for (int k = 1; k < 6; k++)
                        {
                            float until = Time.realtimeSinceStartup + 0.25f;
                            while (Time.realtimeSinceStartup < until) { Arena.Override(camPos, look, 34f, 1f); yield return null; }
                            yield return ShotCrop($"pilot-{pass}-{id}-physics-{k}");
                        }
                    }
                    Arena.ClearOverride();
                    Destroy(v.gameObject);
                    yield return null;
                }
            }
            RigProfiles.ForceLegacy = false;
            Time.timeScale = keepTs;
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        // Clip check (character-td review in the real build, L004/L008): heroes whose model was just re-rigged, each on its
        // hero detail screen, then alone on the arena from the battle camera on both sides (33 degrees up, 55 degrees round),
        // frozen at six points of every clip its style can play (idle, ready, walk, run, strikes, cast, support, ult, hits,
        // big hits, deaths, defeat, victory, fidgets, block). JPEGs clip-<hero>-<side>-<clip>-<k>, one SBPOSE line each.
        // The heroes come from the What's New list (PLAN step 136, Core ClipTour): every hero the newest entries (the top
        // entry's date) name, in order of mention, so every model change is checked without a hand-kept list.
        // -sbClipHeroes=a,b (or ClipCheckOverride, for editor reviews) replaces them. Each frame is measured by the tear
        // detector (TearProbe, SBTEAR lines; SBTEAR-HERO per hero, judged against docs/sigilbound/art/tear_baseline.txt).
        // Smoke time: the first ClipShotHeroes are shot (the first ClipCheckBothSides from both sides, about 200 frames each),
        // the rest are measured without screenshots (a few seconds each).
        static string[] ClipCheckOverride;
        // A named list longer than that is a release asking to see those heroes: its first ClipNamedShotHeroes are shot (art stage 1:
        // nine remodels sat past the sixth place, so the candidate had no frame of them).
        const int ClipCheckBothSides = 2, ClipShotHeroes = 6, ClipNamedShotHeroes = 14, ClipTourMax = 24;

        // A short hand-picked list (-sbClipHeroes / the workflow's clip_heroes, at most ClipBothSidesList heroes) is shot from
        // both sides: a targeted proof (kit gowns lying in Death01, 2026-12-04) needs the back of every hero, not of the first two.
        const int ClipBothSidesList = 3;
        const int ProofFps = 30;
        bool _clipExplicit;
        System.Collections.Generic.List<string> ClipCheckHeroes()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-sbClipHeroes=", StringComparison.Ordinal)) { _clipExplicit = true; return a.Substring(14).Split(',').Where(s => s.Length > 0).ToList(); }
            if (ClipCheckOverride != null) return ClipCheckOverride.ToList();
            var newest = ClipTour.Newest(ChangelogAll());
            var ids = ClipTour.HeroesNamed(newest, GameData.Heroes);
            ShotLog($"SBCLIPTOUR changelog {(newest.Count > 0 ? newest[0].Date : "-")} entries={newest.Count} heroes={ids.Count}: {string.Join(" ", ids)}" + (ids.Count > ClipTourMax ? $" (first {ClipTourMax})" : ""));
            return ids.Take(ClipTourMax).ToList();
        }

        // PLAN step 154 tool 2 (face-rig.mjs): each face-rigged proof hero alone in its idle, at High and at Low (LOD1: the
        // shapes must survive the LOD swap), a head close-up per shape (neutral, Blink, JawOpen, Smile, Frown) and the menu
        // 3/4 view of the battle expressions (Neutral, Pain, Cheer, Dead). SBFACE lines name the shapes each mesh carries.
        static readonly string[] FaceHeroes = { "abel", "odo", "ivo" };

        IEnumerator FaceTour()
        {
            ShotLog("face tour on");
            // a run told which heroes it is about (-sbClipHeroes) shows their expressions too: a new face front would have
            // had no blink or jaw shot to judge (2026-12-21)
            var faces = ClipCheckHeroes(); faces = FaceHeroes.Concat(_clipExplicit ? faces.Where(h => h != "titan") : Enumerable.Empty<string>()).Distinct().ToList();
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            CloseModal();
            _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true;
            foreach (var tier in new[] { "High", "Low" })
            {
                PinTier(tier, "face tour");
                Go(ScreenId.Home);
                yield return new WaitForSecondsRealtime(1f);
                foreach (var id in faces)
                {
                    var def = GameData.Hero(id);
                    if (def == null) { ShotLog($"face {id}: no such hero"); continue; }
                    var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, Vector3.zero, 0f, 1f);
                    float wait = Time.realtimeSinceStartup + 40f;
                    while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                    if (v == null || v.Hero == null) { ShotLog($"face {id}: model did not load"); if (v) Destroy(v.gameObject); continue; }
                    yield return new WaitForSecondsRealtime(0.5f);
                    var m = v.Hero; var idle = m.Style.Idle ?? m.Style.Ready;
                    var rig = m.Root.GetComponent<FaceRig>();
                    var smrs = m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    Debug.Log($"SBFACE {id} tier={tier} rig={(rig != null ? "yes" : "no")} " + string.Join(" ", smrs.Select(r => r.sharedMesh == null ? "-" : $"{r.sharedMesh.name}:{r.sharedMesh.blendShapeCount}shapes")));
                    if (rig != null) rig.enabled = false;   // the tour sets the weights itself
                    const float H = 2.3f;
                    foreach (var s in new[] { "neutral", "Blink", "JawOpen", "Smile", "Frown" })
                    {
                        foreach (var r in smrs) { var sm = r.sharedMesh; if (sm == null) continue; for (int k = 0; k < sm.blendShapeCount; k++) r.SetBlendShapeWeight(k, sm.GetBlendShapeName(k) == s ? FaceRig.FullWeight(sm, k) : 0f); }
                        yield return FaceFrame(m, idle, 10f, 4f, -1f, H * 0.32f, $"face-{id}-{tier.ToLowerInvariant()}-head-{s}");
                    }
                    foreach (var e in new[] { FaceExpression.Neutral, FaceExpression.Pain, FaceExpression.Cheer, FaceExpression.Dead })
                    {
                        var w = FaceExpressions.Target(e);
                        foreach (var r in smrs) { var sm = r.sharedMesh; if (sm == null) continue; for (int k = 0; k < 4; k++) { int bi = sm.GetBlendShapeIndex(FaceExpressions.Shapes[k]); if (bi >= 0) r.SetBlendShapeWeight(bi, w[k] * FaceRig.FullWeight(sm, bi)); } }
                        // aimed at the chest: from the hip (0.5) a tall hero's face was above the frame (run 50747815099, L498)
                        yield return FaceFrame(m, idle, 20f, 8f, H * 0.66f, H * 1.25f, $"face-{id}-{tier.ToLowerInvariant()}-menu-{e}");
                    }
                    if (_clipExplicit && SpringRigs.Of(id, ChainKind.Chain).LowHang > 0f) yield return HangShots(v, id, tier);
                    Arena.ClearOverride();
                    Destroy(v.gameObject);
                    yield return null;
                }
            }
            PinTier(TierArg("High"), "back after the face tour");
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        // A hanging weapon at both qualities, whole in the picture: standing, falling and lying, from both sides. The clip tour films
        // High only and the menu shots cut off below the hand, so nobody could see Dorian's anchor on Low (L474, 2026-12-21).
        IEnumerator HangShots(CharacterView v, string id, string tier)
        {
            const float H = 2.3f; var m = v.Hero; var rest = m.Style.Idle ?? m.Style.Ready; string fall = m.Style.Death != null && m.Style.Death.Length > 0 ? m.Style.Death[0] : null;
            var look = new Vector3(0, H * 0.45f, 0);
            foreach (var (name, clip, at) in new[] { ("stand", rest, 0.4f), ("fall", fall, 0.5f), ("lie", fall, 0.98f) })
            {
                if (clip == null || !m.Has(clip)) { ShotLog($"SBHANG {id} {tier} {name}: no clip"); continue; }
                foreach (var (side, azDeg) in new[] { ("front", 55f), ("back", -125f) })
                {
                    Time.captureFramerate = ProofFps;   // game time, so High's chain settles as in play
                    for (int w = 0; w < ProofFps; w++) { m.Pose(rest, 0f); yield return null; }
                    foreach (var t in ClipTour.Approach(0f, at, m.Length(clip), ProofFps)) { m.Pose(clip, t); yield return null; }
                    if (name != "fall") for (int w = 0; w < ProofFps; w++) { m.Pose(clip, at); yield return null; }
                    var camPos = look + FaceDir(azDeg, 33f) * H * 1.7f;
                    if (FitFrame(v, camPos, look, out var fitPos, out var fitLook)) Arena.Override(fitPos, fitLook, 34f, 1f); else Arena.Override(camPos, look, 34f, 1f);
                    ShotLog($"SBHANG {id} {tier} {name} {side} tier={Quality.I?.TierName}");
                    yield return ShotCrop($"face-{id}-{tier.ToLowerInvariant()}-hang-{name}-{side}");
                    Time.captureFramerate = 0;
                }
            }
        }

        // Fine hair fade proof (Shaders/SigilHairFade.hlsl): the head from the front, the side-back and behind, close enough for
        // the tile's single hairs (no other tour shot gets that close to the hairline from behind). A run told which heroes it is
        // about (-sbClipHeroes) shoots those, else one dark head and one white-haired one. High only (one shader on every tier).
        static readonly string[] HairFadeHeroes = { "kasimir", "abel" };
        IEnumerator HairFadeTour()
        {
            ShotLog("hair fade tour on");
            var ids = ClipCheckHeroes(); ids = _clipExplicit ? ids.Where(h => h != "titan").Distinct().ToList() : HairFadeHeroes.ToList();
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            CloseModal();
            _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true;
            PinTier("High", "hair fade tour");
            Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1f);
            foreach (var id in ids)
            {
                var def = GameData.Hero(id);
                if (def == null) { ShotLog($"hairfade {id}: no such hero"); continue; }
                var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, Vector3.zero, 0f, 1f);
                float wait = Time.realtimeSinceStartup + 40f;
                while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                if (v == null || v.Hero == null) { ShotLog($"hairfade {id}: model did not load"); if (v) Destroy(v.gameObject); continue; }
                yield return new WaitForSecondsRealtime(0.5f);
                var m = v.Hero; var idle = m.Style.Idle ?? m.Style.Ready;
                const float H = 2.3f;
                yield return FaceFrame(m, idle, 25f, 6f, -1f, H * 0.32f, $"hairfade-{id}-front");
                yield return FaceFrame(m, idle, 120f, 6f, -1f, H * 0.32f, $"hairfade-{id}-side");
                yield return FaceFrame(m, idle, 180f, 10f, -1f, H * 0.32f, $"hairfade-{id}-back");
                yield return FaceFrame(m, idle, 120f, 6f, -1f, H * 0.16f, $"hairfade-{id}-side-near");
                Arena.ClearOverride();
                Destroy(v.gameObject);
                yield return null;
            }
            PinTier(TierArg("High"), "back after the hair fade tour");
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        IEnumerator FaceFrame(HeroModel m, string idle, float azDeg, float elDeg, float lookY, float dist, string name)
        {
            m.Pose(idle, 0.4f); yield return null;
            var head = m.Root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head");
            // lookY < 0: aim at the head in the idle pose (a fixed height missed the face on shorter heroes): the centre of the
            // vertices the Head bone carries most of, else a little above the bone's pivot. The pivot alone missed Obrecht,
            // whose head hangs forward and down from it between his shoulder rocks: run 50388988988 filmed the top of his
            // skull and a shoulder from all three sides (L411).
            var look = lookY < 0 && head != null ? head.position + Vector3.up * 0.08f : new Vector3(0, Mathf.Abs(lookY), 0);
            var all = WorldVerts(m.Root);
            var headPts = lookY < 0 ? HeadVerts(m.Root) : null;
            if (headPts != null && headPts.Count > 0)
            {
                var b = new Bounds(headPts[0], Vector3.zero); foreach (var p in headPts) b.Encapsulate(p);
                look = b.center;
                // the whole head in view, and no further off than that: a head bigger than the default distance holds (Dorian, run
                // 50595230408) filled the crop past its forehead. Its widest half size plus 5 cm fits the 34 degree crop, from its near
                // side; the box's half diagonal backed off so far that a head filled a third of the shot (run 50693317486; L471)
                float half = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
                dist = Mathf.Max(dist, (half + 0.05f) / Mathf.Tan(17f * Mathf.Deg2Rad) + half);
                // a side view whose line to the face runs through the hero's own shoulder or arm swings toward the front
                float az0 = azDeg;
                foreach (var f in new[] { 1f, 2f / 3f, 1f / 3f, 0f })
                    if (FaceBlockers(all, headPts, look, FaceDir(az0 * f, elDeg), dist) == 0 || f == 0f) { azDeg = az0 * f; break; }
                if (azDeg != az0) ShotLog($"{name}: camera swung from {az0:0} to {azDeg:0} deg (the hero's own body covered the face)");
            }
            var dir = FaceDir(azDeg, elDeg);
            float clear = FaceClearance(all, look, dir);
            if (clear > dist - 0.1f) { ShotLog($"{name}: camera moved out from {dist:0.00} to {clear + 0.12f:0.00} m (the hero's own mesh stood in front of the face)"); dist = clear + 0.12f; }
            Arena.Override(look + dir * dist, look, 34f, 1f);
            m.Pose(idle, 0.4f); yield return null; yield return null; m.Pose(idle, 0.4f);
            yield return ShotCrop(name);
        }

        static Vector3 FaceDir(float azDeg, float elDeg)
        {
            float el = elDeg * Mathf.Deg2Rad, az = azDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
        }

        // The vertices, as posed now, that the Head bone carries most of (readable skinned meshes only; empty when none are).
        static System.Collections.Generic.List<Vector3> HeadVerts(GameObject root)
        {
            var pts = new System.Collections.Generic.List<Vector3>(); var verts = new System.Collections.Generic.List<Vector3>(); var baked = new Mesh();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                var sm = smr.sharedMesh;
                if (sm == null || !smr.enabled || !sm.isReadable) continue;
                int hi = System.Array.FindIndex(smr.bones, t => t != null && t.name == "Head");
                var bw = sm.boneWeights;
                if (hi < 0 || bw.Length != sm.vertexCount) continue;
                smr.BakeMesh(baked, true); baked.GetVertices(verts);
                var mx = smr.transform.localToWorldMatrix;
                for (int v = 0; v < verts.Count && v < bw.Length; v++)
                {
                    var w = bw[v]; int top = w.boneIndex0; float wt = w.weight0;
                    if (w.weight1 > wt) { wt = w.weight1; top = w.boneIndex1; }
                    if (w.weight2 > wt) { wt = w.weight2; top = w.boneIndex2; }
                    if (w.weight3 > wt) top = w.boneIndex3;
                    if (top == hi) pts.Add(mx.MultiplyPoint3x4(verts[v]));
                }
            }
            Destroy(baked);
            return pts;
        }

        // Vertices of anything but the head that stand between the face and a camera dist out along dir, within 9 cm of the line.
        static int FaceBlockers(System.Collections.Generic.List<Vector3> all, System.Collections.Generic.List<Vector3> headPts, Vector3 look, Vector3 dir, float dist)
        {
            float front = 0f;
            foreach (var p in headPts) { var v = p - look; float a = Vector3.Dot(v, dir); if (a > front && (v - dir * a).sqrMagnitude < 0.09f * 0.09f) front = a; }
            int n = 0;
            foreach (var p in all) { var v = p - look; float a = Vector3.Dot(v, dir); if (a > front + 0.02f && a < dist && (v - dir * a).sqrMagnitude < 0.09f * 0.09f) n++; }
            return n;
        }

        // How far out along dir from the face the hero's own mesh reaches, within 15 cm of that line: the camera stands clear of it.
        static float FaceClearance(System.Collections.Generic.List<Vector3> all, Vector3 look, Vector3 dir)
        {
            float best = 0f;
            foreach (var w in all)
            {
                var v = w - look; float along = Vector3.Dot(v, dir);
                if (along > best && (v - dir * along).sqrMagnitude < 0.15f * 0.15f) best = along;
            }
            return best;
        }

        // PLAN step 154 tool 3 (LOD2, Core.HdLodRule): each proof hero alone in its idle, from the battle camera close up and
        // at battle distance, as High draws it (full mesh), as Low draws it in a small battle (LOD1) and in a crowded one
        // (HeroModels.Crowd at CrowdAt: LOD2; Abel is a kit hero without one and must fall back to LOD1). SBLOD lines give the
        // triangles each figure really draws.
        static readonly string[] LodHeroes = { "odo", "maelis", "abel" };

        IEnumerator LodTour()
        {
            ShotLog("lod tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            CloseModal();
            _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true;
            foreach (var (tier, crowd, tag) in new[] { ("High", 0, "high"), ("Low", 0, "low-small"), ("Low", HdLodRule.CrowdAt, "low-crowded") })
            {
                PinTier(tier, "lod tour");
                HeroModels.Crowd = crowd;
                Go(ScreenId.Home);
                yield return new WaitForSecondsRealtime(1f);
                foreach (var id in LodHeroes)
                {
                    var def = GameData.Hero(id);
                    if (def == null) { ShotLog($"lod {id}: no such hero"); continue; }
                    var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, Vector3.zero, 0f, 1f);
                    float wait = Time.realtimeSinceStartup + 40f;
                    while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                    if (v == null || v.Hero == null) { ShotLog($"lod {id}: model did not load"); if (v) Destroy(v.gameObject); continue; }
                    yield return new WaitForSecondsRealtime(0.5f);
                    var m = v.Hero; var idle = m.Style.Idle ?? m.Style.Ready;
                    Debug.Log($"SBLOD {id} {tag} crowd={crowd} " + string.Join(" ", m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMesh == null ? "-" : $"{r.sharedMesh.name}:{r.sharedMesh.GetIndexCount(0) / 3}tris")));
                    const float H = 2.3f;
                    foreach (var (view, dist) in new[] { ("close", H * 1.7f), ("battle", H * 4.2f) })
                    {
                        var look = new Vector3(0, H * 0.45f, 0); float el = 33f * Mathf.Deg2Rad, az = 55f * Mathf.Deg2Rad;
                        Arena.Override(look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist, look, 34f, 1f);
                        m.Pose(idle, 0.4f); yield return null; yield return null; m.Pose(idle, 0.4f);
                        yield return ShotCrop($"lod-{id}-{tag}-{view}");
                    }
                    Arena.ClearOverride();
                    Destroy(v.gameObject);
                    yield return null;
                }
            }
            HeroModels.Crowd = 0;
            PinTier(TierArg("High"), "back after the lod tour");
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        // PLAN step 154 proof heroes (bake-maps.mjs): a kit hero (Blender normal map, new AO), and two image-to-3D heroes
        // (derived normal map + AO; Maelis holds a trident). Each is shot alone in its idle at High and at Low, from the
        // menu 3/4 view, the battle camera front and back and a head close-up, every view twice: "before" (the shader's
        // _SigilPre154 A/B switch: the old constant tangent, no AO map; derived normal maps off) and "after".
        // 2026-12-01: roster rollout (#63) maps tour; the 7 Legendaries (#66) were checked in their own build
        static readonly string[] MapsHeroes = { "abel", "odo", "maelis", "gloam", "aldric" };   // gloam, aldric: roster rollout check (strongest derived map; a Legendary kit hero)
        static readonly string[] MapsDerivedNormal = { "odo", "maelis", "gloam" };

        IEnumerator MapsTour()
        {
            ShotLog("maps tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            CloseModal();
            _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true;
            foreach (var tier in new[] { "High", "Low" })
            {
                PinTier(tier, "maps tour");
                Go(ScreenId.Home);
                yield return new WaitForSecondsRealtime(1f);
                foreach (var id in MapsHeroes)
                {
                    var def = GameData.Hero(id);
                    if (def == null) { ShotLog($"maps {id}: no such hero"); continue; }
                    var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, Vector3.zero, 0f, 1f);
                    float wait = Time.realtimeSinceStartup + 40f;
                    while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                    if (v == null || v.Hero == null) { ShotLog($"maps {id}: model did not load"); if (v) Destroy(v.gameObject); continue; }
                    yield return new WaitForSecondsRealtime(0.5f);
                    var m = v.Hero; var idle = m.Style.Idle ?? m.Style.Ready;
                    var mats = v.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMaterial).Where(x => x != null && x.HasProperty("_BumpScale")).Distinct().ToList();
                    ShotLog($"maps {id} {tier}: {string.Join(", ", mats.Select(x => $"{x.name} normal={(x.GetTexture("_BumpMap") != null ? "yes" : "no")} ao={(x.HasProperty("_OcclusionMap") && x.GetTexture("_OcclusionMap") != null ? "yes" : "no")}"))}");
                    const float H = 2.3f;
                    var views = new[] { ("menu", 20f, 8f, H * 0.5f, H * 1.25f), ("front", 55f, 33f, H * 0.45f, H * 1.7f), ("back", -125f, 33f, H * 0.45f, H * 1.7f), ("head", 20f, 8f, H * 0.82f, H * 0.55f) };
                    foreach (var (view, azDeg, elDeg, lookY, dist) in views)
                        foreach (var pre in new[] { true, false })
                        {
                            Shader.SetGlobalFloat("_SigilPre154", pre ? 1f : 0f);
                            if (System.Array.IndexOf(MapsDerivedNormal, id) >= 0) foreach (var x in mats) x.SetFloat("_BumpScale", pre ? 0f : 1f);
                            var look = new Vector3(0, lookY, 0);
                            float el = elDeg * Mathf.Deg2Rad, az = azDeg * Mathf.Deg2Rad;
                            Arena.Override(look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist, look, 34f, 1f);
                            m.Pose(idle, 0.4f);
                            yield return null; yield return null;
                            m.Pose(idle, 0.4f);
                            yield return ShotCrop($"maps-{id}-{tier.ToLowerInvariant()}-{view}-{(pre ? "before" : "after")}");
                        }
                    Shader.SetGlobalFloat("_SigilPre154", 0f);
                    foreach (var x in mats) x.SetFloat("_BumpScale", 1f);
                    Arena.ClearOverride();
                    Destroy(v.gameObject);
                    yield return null;
                }
            }
            PinTier(TierArg("High"), "back after the maps tour");
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        // Shading upgrade proof (technical artist, 2026-12-04): two heroes per rarity (kit and image-to-3D, with and without a
        // metal map, skin, a near-black outfit, the Mythical). Every frame twice, "before" (_SigilPreShade 1: the old shader
        // branch, the old hero page camera and light, bilinear maps) and "after", for the owner's before/after sheet:
        //   page   the real hero screen with its UI, front and back (High)
        //   close  alone on the arena from the menu 3/4 view, front and back (High)
        //   battle alone at the battle camera's distance, front and back (High), and front at Low
        //   team   a real battle frame, paused, before and after: a day team at High and Low, and the dark heroes
        //          (Ulfgar, Morwenna, Vex, Azura) at New York 22:00 at High, Medium and Low (their rim specks, must-fix audit)
        static readonly string[] ShadeHeroes = { "abel", "odo", "dunstan", "brega", "aurelia", "maelis", "aldric", "morwenna", "ashmira", "ulfgar", "vex",
            "kasimir", "seraphine", "wendel" };   // ulfgar, vex: dark-hero rim specks; kasimir: very dark paint; seraphine: the palest; wendel: the most deep-crevice AO

        void ShadeBefore(bool pre, System.Collections.Generic.IEnumerable<Material> mats)
        {
            Shader.SetGlobalFloat("_SigilPreShade", pre ? 1f : 0f);
            HeroPresentationOff = pre;
            foreach (var x in mats)
                if (x != null && x.HasProperty("_BaseMap") && x.GetTexture("_BaseMap") is Texture t)
                { t.filterMode = pre ? FilterMode.Bilinear : FilterMode.Trilinear; t.anisoLevel = pre ? 1 : 2; }
        }

        static System.Collections.Generic.List<Material> HeroMats(Component root) =>
            root == null ? new System.Collections.Generic.List<Material>() :
            root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMaterial).Where(x => x != null && x.HasProperty("_BumpScale")).Distinct().ToList();

        IEnumerator ShadeTour()
        {
            ShotLog("shade tour on");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            CloseModal();
            PinTier("High", "shade tour");
            foreach (var id in ShadeHeroes)
            {
                var def = GameData.Hero(id);
                if (def == null) { ShotLog($"shade {id}: no such hero"); continue; }
                // the hero page, as the player sees it
                var h = G.AddHero(id);
                _shotLineup = null; _shotNoUi = false; _lineupKey = ""; _scroll = Vector2.zero;
                _heroUid = h.uid; Go(ScreenId.Hero);
                float wait = Time.realtimeSinceStartup + 25f;
                yield return new WaitForSecondsRealtime(1f);
                while (Time.realtimeSinceStartup < wait && !_lineup.Any(cv => cv != null && cv.Hero != null)) yield return null;
                yield return new WaitForSecondsRealtime(1.5f);
                var pv = _lineup.FirstOrDefault(cv => cv != null);
                var pmats = HeroMats(pv);
                ShotLog($"shade {id}: {def.Rarity} mats={pmats.Count} {string.Join(", ", pmats.Select(x => $"{x.name} metalEnv={(x.HasProperty("_EnvStrength") ? x.GetFloat("_EnvStrength") : 0):0.0}"))}");
                foreach (var side in new[] { "front", "back" })
                {
                    if (pv != null && side == "back") pv.transform.Rotate(0, 180, 0, Space.World);
                    foreach (var pre in new[] { true, false })
                    {
                        ShadeBefore(pre, pmats);
                        yield return new WaitForSecondsRealtime(0.8f);   // the studio light eases (3/s) and the camera refits
                        yield return Shot($"shade-{id}-page-{side}-{(pre ? "before" : "after")}");
                    }
                }
                ShadeBefore(false, pmats);
                // The page's close-up (face and torso), front again; the Mythical showcase and the darkest hero at twice the
                // screen size so the owner's sheet shows full detail (owner, #107 sheet).
                if (pv != null) pv.transform.Rotate(0, 180, 0, Space.World);
                _heroClose = true; yield return CloseUpReady();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot($"shade-{id}-page-close", id == "ashmira" || id == "vex" ? 2 : 1);
                _heroClose = false;
                // alone on the arena: menu 3/4 close view and the battle camera's distance
                _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true;
                Go(ScreenId.Home);
                yield return new WaitForSecondsRealtime(0.5f);
                var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, Vector3.zero, 0f, 1f);
                wait = Time.realtimeSinceStartup + 40f;
                while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                if (v == null || v.Hero == null) { ShotLog($"shade {id}: model did not load"); if (v) Destroy(v.gameObject); G.S.heroes.Remove(h); continue; }
                yield return new WaitForSecondsRealtime(0.5f);
                var m = v.Hero; var idle = m.Style.Idle ?? m.Style.Ready;
                var mats = HeroMats(v);
                const float H = 2.3f;
                // (name, azimuth, elevation, look height, distance, fov): battle = the battle camera's pitch and range
                var views = new[] { ("close-front", 20f, 8f, H * 0.55f, H * 1.25f, 34f), ("close-back", -160f, 8f, H * 0.55f, H * 1.25f, 34f),
                                    ("battle-front", 15f, 33f, H * 0.45f, 11.5f, 34f), ("battle-back", -165f, 33f, H * 0.45f, 11.5f, 34f) };
                foreach (var tier in new[] { "High", "Low" })
                {
                    PinTier(tier, "shade tour");
                    yield return new WaitForSecondsRealtime(0.3f);
                    mats = HeroMats(v);   // Low swaps nothing in the material list, but re-read after the tier change
                    foreach (var (view, azDeg, elDeg, lookY, dist, fov) in views)
                    {
                        if (tier == "Low" && view != "battle-front") continue;
                        foreach (var pre in new[] { true, false })
                        {
                            ShadeBefore(pre, mats);
                            var look = new Vector3(0, lookY, 0);
                            float el = elDeg * Mathf.Deg2Rad, az = azDeg * Mathf.Deg2Rad;
                            Arena.Override(look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist, look, fov, 1f);
                            m.Pose(idle, 0.4f);
                            yield return null; yield return null;
                            m.Pose(idle, 0.4f);
                            yield return ShotCrop($"shade-{id}-{tier.ToLowerInvariant()}-{view}-{(pre ? "before" : "after")}");
                        }
                    }
                }
                PinTier("High", "shade tour");
                ShadeBefore(false, mats);
                Arena.ClearOverride();
                Destroy(v.gameObject);
                G.S.heroes.Remove(h);
                yield return null;
            }
            // real battle frames, paused mid-fight, the same frame before and after
            var teams = new (string name, string[] ids, bool night, string[] tiers)[]
            {
                ("day", new[] { "aldric", "maelis", "odo", "ashmira" }, false, new[] { "High", "Low" }),
                ("night", new[] { "ulfgar", "morwenna", "vex", "azura" }, true, new[] { "High", "Medium", "Low" }),
            };
            foreach (var tm in teams)
            {
                var keep = G.S.team.ToList();
                var added = tm.ids.Select(x => { var hh = G.AddHero(x); hh.level = 30; hh.stars = 5; return hh; }).ToList();
                G.S.team.Clear(); G.S.team.AddRange(added.Select(x => x.uid));
                if (tm.night) { SkySun.FixedUtc = new System.DateTime(2026, 11, 29, 3, 0, 0, System.DateTimeKind.Utc); SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "ny-2200"; }
                _shotLineup = null; _shotNoUi = false; _lineupKey = "";
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
                G.S.settings.auto = true; G.S.settings.speed = 1;
                foreach (var tier in tm.tiers)
                {
                    PinTier(tier, "shade tour team");
                    Battle.Begin(BattleSpec.ForStage(tm.night ? 1 : 2 * GameData.StagesPerChapter + 1));
                    yield return new WaitForSecondsRealtime(4f);
                    var all = FindObjectsByType<CharacterView>(FindObjectsSortMode.None).SelectMany(x => HeroMats(x)).Distinct().ToList();
                    float ts = Time.timeScale; Time.timeScale = 0f;
                    foreach (var pre in new[] { true, false })
                    {
                        ShadeBefore(pre, all);
                        yield return null; yield return null;
                        yield return Shot($"shade-team-{tm.name}-{tier.ToLowerInvariant()}-{(pre ? "before" : "after")}");
                    }
                    ShadeBefore(false, all);
                    Time.timeScale = ts;
                    Battle.End(ScreenId.Home);
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                if (tm.night) { SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null; }
                G.S.team.Clear(); G.S.team.AddRange(keep); _lineupKey = "";
                foreach (var x in added) G.S.heroes.Remove(x);
            }
            Shader.SetGlobalFloat("_SigilPreShade", 0f); HeroPresentationOff = false;
            PinTier(TierArg("High"), "back after the shade tour");
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        IEnumerator ClipCheckTour()
        {
            ShotLog("clip check tour on");
            RigExtras.HoldTime = 0f;   // the same frame measures the same in every build (SBTEAR)
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: never inherit a running battle
            CloseModal();
            RigProfiles.ForceLegacy = false;
            var heroes = ClipCheckHeroes();
            int bothSides = _clipExplicit && heroes.Count <= ClipBothSidesList ? heroes.Count : ClipCheckBothSides;
            for (int hi = 0; hi < heroes.Count; hi++)
            {
                var id = heroes[hi]; bool shoot = hi < (_clipExplicit ? ClipNamedShotHeroes : ClipShotHeroes);
                var def = GameData.Hero(id);
                if (def == null) { ShotLog($"clipcheck {id}: no such hero"); continue; }
                float wait;
                if (shoot)
                {
                    // the hero detail screen, as the owner sees it
                    var h = G.AddHero(id);
                    _shotLineup = null; _shotNoUi = false; _lineupKey = "";
                    _heroUid = h.uid; Go(ScreenId.Hero);
                    wait = Time.realtimeSinceStartup + 25f;
                    yield return new WaitForSecondsRealtime(2f);
                    while (Time.realtimeSinceStartup < wait && !_lineup.Any(cv => cv != null && cv.Hero != null)) yield return null;
                    yield return new WaitForSecondsRealtime(2f);   // the idle settles into its pose
                    yield return Shot($"clip-{id}-detail");
                    // A real head-and-shoulders close-up (the hero page's Close-up), at twice the screen size, so faces and eyes
                    // can be judged: the detail shot above frames the whole hero.
                    if (!HeroPresentationOff) { _heroClose = true; yield return CloseUpReady(); yield return new WaitForSecondsRealtime(0.8f); yield return Shot($"clip-{id}-face", 2); _heroClose = false; }
                }
                // alone on the arena, every clip
                _shotLineup = new System.Collections.Generic.List<string>(); _shotNoUi = true;
                Go(ScreenId.Home);
                yield return new WaitForSecondsRealtime(0.5f);
                var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, Vector3.zero, 0f, 1f);
                wait = Time.realtimeSinceStartup + 40f;
                while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                if (v == null || v.Hero == null) { ShotLog($"clipcheck {id}: model did not load"); ShotLog($"SBTEAR-HERO {id} - BAD model did not load"); if (v) Destroy(v.gameObject); continue; }
                yield return new WaitForSecondsRealtime(0.5f);
                var m = v.Hero;
                var clips = ClipTour.Clips(m.Style, HeroUlts.ClipFor(id), id).Where(m.Has).ToList();
                ShotLog($"clipcheck {id}: {clips.Count} clips: {string.Join(" ", clips)}" + (shoot ? "" : " (measured, not shot)"));
                // the tear detector on every frame (PLAN step 136): the worst of each measure per hero
                var probe = TearProbe.Of(m.Root.transform, m.Height, id);
                float floorY = v.transform.position.y, wArea = 0, wSunk = 0; int wLoose = 0, wStill = 0, frames = 0;
                void Tear(string clip, int k)
                {
                    if (probe == null) return;
                    var f = probe.Measure(floorY, clip == m.Style.Defeat || System.Array.IndexOf(m.Style.Death ?? new string[0], clip) >= 0); frames++;
                    wArea = Mathf.Max(wArea, f.Area); wSunk = Mathf.Max(wSunk, f.Sunk); wLoose = Mathf.Max(wLoose, f.Loose); wStill = Mathf.Max(wStill, f.Still);
                    ShotLog($"SBTEAR {id} {clip} {k} area={f.Area:0} share={f.Share * 100:0.00}% loose={f.Loose} still={f.Still} sunk={f.Sunk:0} scale={f.Scale:0.000}");
                    var pdl = v.GetComponent<PropDropLayer>(); if (pdl != null && IsDown(m, clip) && (pdl.Report != null || pdl.ShieldReport != null || pdl.ItemReport != null)) { ShotLog($"SBPROP {id} {clip} {k} {pdl.Report}{pdl.SkinCheck()} {pdl.ShieldReport} {pdl.ItemReport}"); pdl.Report = null; pdl.ShieldReport = null; pdl.ItemReport = null; }
                }
                const float H = 2.3f;
                // a hero named for this run (-sbClipHeroes): the head from three sides, so a review can judge eyes, face and hair
                // (at the clip distance a face is 40 px wide), and every clip is played up to its shots, cloth included (lesson L342)
                bool proof = shoot && _clipExplicit && heroes.Count <= ClipBothSidesList;
                // game time for every hero named for this run, not only for a proof of three or fewer: a five-hero tour ran on
                // real time (0.2 s a frame headless), the chains caught up at most SpringSolver.MaxSteps (4/60 s) a frame and
                // so moved at a third of the body's speed, and a censer, anchor or ball stood off the hand in the shot (runs
                // 50564851276, 50570261210: SBPOSE gear=steps=4 dt=0.19-0.21 on every shot; L042)
                bool gameTime = shoot && _clipExplicit;
                if (proof)
                    foreach (var (side, azDeg) in new[] { ("front", 0f), ("left", 50f), ("right", -50f) })
                        yield return FaceFrame(m, m.Style.Idle ?? m.Style.Ready, azDeg, 4f, -1f, H * 0.32f, $"head-{id}-{side}");
                var look = new Vector3(0, H * 0.45f, 0);
                var sides = !shoot ? new[] { ("measure", 55f) } : hi < bothSides ? new[] { ("front", 55f), ("back", -125f) } : new[] { ("front", 55f) };
                foreach (var (side, azDeg) in sides)
                {
                    float dist = H * 1.7f, el = 33f * Mathf.Deg2Rad, az = azDeg * Mathf.Deg2Rad;   // closer than the pilot tour: judge the mesh, not the layout
                    var camPos = look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist;
                    bool measure = side != "back";   // the pose is the same from behind: measured once
                    foreach (var clip in clips)
                        for (int k = 0; k < PilotFrames.Length; k++)
                        {
                            Arena.Override(camPos, look, 34f, 1f);   // the menu framing clears overrides
                            // a two-form hero's form 2 clips are shot with the form 2 props (run 47515188998 showed Ashmira's
                            // pomegranate in her Ember Queen clips, so her blade was never on screen)
                            if (def.HasForms) HeroForms.Show(m.Root.transform, HeroActions.FormOf(id, clip));
                            if (gameTime)
                            {
                                Time.captureFramerate = ProofFps;   // game time: 1/30 s per frame however slow the renderer is
                                if (k == 0)
                                {
                                    // each clip starts from the hero's idle, as in the game: the tour runs Death, Defeat and Win back to back,
                                    // and the jump from lying to standing flung a loose chain weapon up over the fist in the next clip's
                                    // first frames (run 50517909329), a jump the game never makes
                                    var rest = m.Style.Idle ?? m.Style.Ready;
                                    if (rest != null && rest != clip) for (int w = 0; w < ProofFps; w++) { m.Pose(rest, 0f); yield return null; }
                                    for (int w = 0; w < ProofFps / 2; w++) { m.Pose(clip, 0f); yield return null; }   // the last clip's cloth comes to rest first
                                }
                                foreach (var t in ClipTour.Approach(k == 0 ? 0f : PilotFrames[k - 1], PilotFrames[k], m.Length(clip), ProofFps)) { m.Pose(clip, t); yield return null; }
                                // game time stays at 1/30 s per frame until the shot is taken: a real-time frame before the shot let the
                                // chains drop time or reset (SpringSolver.MaxSteps, ResetDt) and the shot caught them off the hand (L042)
                            }
                            m.Pose(clip, PilotFrames[k]);
                            yield return null; yield return null;
                            // hand-picked heroes (a proof): a lying pose is shot once the cloth has come to rest. The tour jumps from a
                            // kneel straight to lying, which the game never does, and two frames later a cape still hung in the air
                            // above him (Stormbearer, run 48716194263). The What's New tour and its tear lines keep their timing.
                            if (_clipExplicit && k >= 3 && (clip == "Death01" || clip == "Defeat_Slump" || clip.EndsWith("_Defeat", StringComparison.Ordinal) || clip.EndsWith("_Death", StringComparison.Ordinal)))
                                for (int w = 0; w < 30; w++) yield return null;
                            m.Pose(clip, PilotFrames[k]);
                            // a named hero's shot shows the whole hero, gear included: the fixed camera cut off Dorian lying (Death-2..5),
                            // Bastian's ball raised in Win and his body lying in Defeat-4/5, Ambrose's hook in Strike-1/2 (run 50584134930).
                            // A pose the standard camera already holds keeps it; otherwise the camera aims at the skeleton and backs off.
                            if (gameTime && shoot && FitFrame(v, camPos, look, out var fitPos, out var fitLook))
                            {
                                Arena.Override(fitPos, fitLook, 34f, 1f);
                                ShotLog($"SBFIT {id} {side} {clip} {k} look={fitLook.x:0.00},{fitLook.y:0.00},{fitLook.z:0.00} dist={(fitPos - fitLook).magnitude:0.00}");
                            }
                            // A lying pose leaves the standing framing: from behind, Ysabeau's death frames showed only her legs
                            // (proof run 50441473897). Aim at the skeleton's middle instead, backing off only if it is wider.
                            else if (shoot && k >= 3 && LyingClip(clip) && LyingFrame(v, camPos - look, out var lyPos, out var lyLook))
                            {
                                Arena.Override(lyPos, lyLook, 34f, 1f);
                                ShotLog($"SBLYING {id} {side} {clip} {k} look={lyLook.x:0.00},{lyLook.y:0.00},{lyLook.z:0.00} dist={(lyPos - lyLook).magnitude:0.00}");
                            }
                            if (shoot)
                            {
                                LogPose("check", id, clip, k, clip, v);
                                if ((clip == "Death01" || clip == "Defeat_Slump") && k >= 3) LogRenderers(id, clip, k, v);
                                string c = clip; int kk = k;
                                yield return ShotCrop($"clip-{id}-{side}-{clip}-{k}", measure ? () => Tear(c, kk) : (System.Action)null);
                            }
                            else { yield return new WaitForEndOfFrame(); Tear(clip, k); }
                            if (gameTime) Time.captureFramerate = 0;
                        }
                }
                if (probe != null)
                {
                    var tm = probe.Mesh;
                    ShotLog($"SBTEAR-HERO {id} area={wArea:0} loose={wLoose} still={wStill} sunk={wSunk:0} float={tm.Float} holes={tm.Holes:0} frames={frames} verts={tm.Verts} spring={probe.SpringVerts} unit={tm.Unit:0.000} tier={Quality.I?.TierName}");
                    probe.Dispose();
                }
                else ShotLog($"SBTEAR-HERO {id} - BAD no readable skinned mesh");
#if !SB_STORE
                if (proof && DebugViewHeroes.Contains(id)) yield return DebugViews(m, id, clips);   // test builds only (L371)
#endif
                Arena.ClearOverride();
                Destroy(v.gameObject);
                yield return null;
            }
            RigExtras.HoldTime = null;
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }

        // Per-move checks (SKELETON_LIBRARY.md 7.6): every migrated hero x every clip it can play, sampled at 13 points on
        // its real runtime rig, logged as "SBMOVE <hero> <clip> limits=<largest muscle |value|> slide=<cm a planted foot
        // drifts in a stance clip> intersect=<cm of the deepest limb-into-body overlap of the library's standard collider
        // sizes> (<pair>) colliders=<the same with the game's measured colliders, information only> ok|BAD <why>"
        // in model centimetres; tools/unity-smoke-check.sh fails on BAD unless the pair is accepted in
        // docs/sigilbound/art/move_baseline.txt. No screenshots: poses are evaluated directly (HeroModel.Pose).
        static readonly (string a, string b)[] MovePairs =
        {
            ("lowerarm_l", "head"), ("lowerarm_r", "head"), ("lowerarm_l", "chest"), ("lowerarm_r", "chest"),
            ("upperarm_l", "head"), ("upperarm_r", "head"), ("thigh_l", "thigh_r"), ("calf_l", "calf_r"), ("lowerarm_l", "lowerarm_r"),
        };

        const int FingerMuscles = 55;   // HumanTrait muscle order: 55 body muscles, then the 40 finger muscles

        static float SegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r), sp, t;
            if (a < 1e-8f && e < 1e-8f) return r.magnitude;
            if (a < 1e-8f) { sp = 0; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e < 1e-8f) { t = 0; sp = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    sp = den > 1e-8f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                    t = (b * sp + f) / e;
                    if (t < 0) { t = 0; sp = Mathf.Clamp01(-c / a); } else if (t > 1) { t = 1; sp = Mathf.Clamp01((b - c) / a); }
                }
            }
            return ((p1 + d1 * sp) - (p2 + d2 * t)).magnitude;
        }

        IEnumerator MoveChecks()
        {
            RigProfiles.ForceLegacy = false;
            int total = 0, bad = 0;
            foreach (var id in RigProfiles.Table.Keys)
            {
                bool titan = id == "titan";
                var def = titan ? GameData.Titan : GameData.Hero(id);
                if (def == null) continue;
                var u = titan ? Sigilbound.Core.Battle.TitanUnit(1000, Element.Flame) : new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "M0" };
                var v = CharacterView.Create(u, new Vector3(0, -50f, 0), 0f, 1f);
                float wait = Time.realtimeSinceStartup + 40f;
                while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
                var m = v != null ? v.Hero : null;
                var hr = m?.Humanoid; var bp = m != null ? m.Root.GetComponentInChildren<BodyPhysics>() : null;
                if (hr == null || bp == null) { ShotLog($"SBMOVE {id} - BAD no humanoid rig or body colliders"); bad++; if (v) Destroy(v.gameObject); continue; }
                var space = m.Root.transform;
                var handler = new HumanPoseHandler(hr.Animator.avatar, hr.transform);
                var pose = new HumanPose();
                var bodies = new System.Collections.Generic.Dictionary<string, BodyPhysics.Body>();
                foreach (var b in bp.Bodies) bodies[b.Name] = b;
                Transform fl = BodyShaper.Find(space, "foot_l"), fr = BodyShaper.Find(space, "foot_r");
                int heroBad = 0;
                // A hero's own clips (HeroActions, Sig_<hero>_<move>) are authored for that hero's body and only it plays them:
                // they are checked on their owner, not on every library body (run 47515188998 failed 23 Sig_ moves on heroes
                // that never play them). Every shared clip is still checked on every body.
                var own = new System.Collections.Generic.HashSet<string>(titan ? new string[0] : ClipTour.Clips(AnimStyle.Hd(id), HeroUlts.ClipFor(id), id));
                foreach (var clip in hr.Library.Keys.OrderBy(k => k))
                {
                    if (clip.StartsWith("Sig_", System.StringComparison.Ordinal) && !own.Contains(clip)) continue;
                    float limits = 0, inter = 0, interCol = 0; string pair = "-", muscle = "-"; bool nan = false;
                    var feet = new System.Collections.Generic.List<(Vector3 l, Vector3 r)>();
                    for (int k = 0; k <= 12; k++)
                    {
                        hr.Pose(clip, k / 12f);
                        handler.GetHumanPose(ref pose);
                        // body muscles only, and the worst one named: run 211 flagged 269 of 306 clips, idles included
                        // (max |muscle| median 1.84), most likely the fist/grip finger curls; the next run confirms which
                        for (int mi = 0; mi < pose.muscles.Length; mi++)
                        {
                            float x = pose.muscles[mi];
                            if (float.IsNaN(x)) { nan = true; continue; }
                            if (mi >= FingerMuscles) continue;
                            if (Mathf.Abs(x) > limits) { limits = Mathf.Abs(x); muscle = HumanTrait.MuscleName[mi].Replace(' ', '_'); }
                        }
                        foreach (var (pa, pb) in MovePairs)
                        {
                            if (!bodies.TryGetValue(pa, out var A) || !bodies.TryGetValue(pb, out var B)) continue;
                            float dist = SegDist(space.InverseTransformPoint(A.A.position), space.InverseTransformPoint(A.B.position), space.InverseTransformPoint(B.A.position), space.InverseTransformPoint(B.B.position));
                            // gated on the library's standard sizes, not the measured cloth colliders: run 233 measured the
                            // same motion 2.7-5.9 cm deeper only because the per-hero girth data made the capsules fatter (L044)
                            float pen = A.RStd + B.RStd - dist;
                            if (pen > inter) { inter = pen; pair = pa + "/" + pb; }
                            interCol = Mathf.Max(interCol, A.R + B.R - dist);   // with the game's colliders, logged only
                        }
                        if (fl != null && fr != null) feet.Add((space.InverseTransformPoint(fl.position), space.InverseTransformPoint(fr.position)));
                    }
                    // a stance clip's planted foot should stay put: horizontal spread of its low samples
                    float slide = 0;
                    bool stance = clip.Contains("Idle") && !clip.Contains("Swim") && !clip.Contains("Sitting");
                    if (stance && feet.Count > 0)
                        foreach (var side in new[] { 0, 1 })
                        {
                            var pts = feet.Select(f => side == 0 ? f.l : f.r).ToList();
                            float low = pts.Min(p => p.y);
                            var planted = pts.Where(p => p.y < low + 0.04f).Select(p => new Vector2(p.x, p.z)).ToList();
                            for (int i = 0; i < planted.Count; i++) for (int j = i + 1; j < planted.Count; j++) slide = Mathf.Max(slide, (planted[i] - planted[j]).magnitude);
                        }
                    // every failing reason is listed (run 46126451038: a joint flag hid Titan_Land's forearm in the chest).
                    // Joint range is advisory: muscle values are relative to Unity's default ranges, which the shared
                    // source clips exceed on every path (UpperChest bends in crouches, wrist bends on weapon holds; run
                    // 46126451038: 156 clips, all of them authored poses), so it warns until it measures degrees
                    // against anatomical limits (SKELETON_LIBRARY.md 7.6).
                    var whys = new System.Collections.Generic.List<string>();
                    if (nan) whys.Add("NaN muscle");
                    if (stance && slide > 0.10f) whys.Add("foot sliding");
                    if (inter > 0.08f) whys.Add("limb through body");
                    string warn = limits > 1.5f ? $" warn: past default muscle range ({muscle})" : "";
                    total++; if (whys.Count > 0) { bad++; heroBad++; }
                    ShotLog($"SBMOVE {id} {clip} limits={limits:0.00}({muscle}) slide={slide * 100:0.0}cm intersect={inter * 100:0.0}cm ({pair}) colliders={interCol * 100:0.0}cm " + (whys.Count == 0 ? "ok" : "BAD " + string.Join(", ", whys)) + warn);
                }
                handler.Dispose();
                ShotLog($"SBMOVE-SUMMARY {id} clips={hr.Library.Count} bad={heroBad}");
                Destroy(v.gameObject);
                yield return null;
            }
            ShotLog($"SBMOVE-TOTAL checked={total} bad={bad}");
        }

        // Every renderer alive under the hero's view in its lying frames (2026-12-05: two dark wedges showed beside Ashmira in
        // Death01 frames 4-5 that her mesh does not have): name, path under the view, mesh, enabled, bounds. SBRENDER lines.
        // The camera for a clip-tour shot that shows every bone (chain links included) and every prop inside the square crop's
        // 34 degree view with a 0.2 m margin. False when the standard camera (camPos looking at look) already does.
        static bool FitFrame(CharacterView v, Vector3 camPos, Vector3 look, out Vector3 pos, out Vector3 fitLook)
        {
            pos = camPos; fitLook = look;
            bool any = false; var b = new Bounds();
            void Add(Vector3 p) { if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            foreach (var r in v.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.bones == null) continue;
                foreach (var bone in r.bones) if (bone != null) Add(bone.position);
            }
            foreach (var r in v.GetComponentsInChildren<MeshRenderer>()) if (r.enabled) { Add(r.bounds.min); Add(r.bounds.max); }
            // the posed mesh too: a big boot reaches past its toe bone and the margin (Dorian lying, Death-4 in run 50693317486; L470)
            foreach (var p in WorldVerts(v.gameObject)) Add(p);
            if (!any) return false;
            b.Expand(0.4f);
            float t = Mathf.Tan(17f * Mathf.Deg2Rad);
            var off = camPos - look; var fwd = off.normalized;
            var right = Vector3.Cross(Vector3.up, fwd).normalized; var up = Vector3.Cross(fwd, right);
            float Need(Vector3 c)   // the camera distance from c that holds every corner of b
            {
                float d = 0f;
                for (int i = 0; i < 8; i++)
                {
                    var q = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z) - c;
                    float z = Vector3.Dot(q, fwd);
                    d = Mathf.Max(d, z + Mathf.Abs(Vector3.Dot(q, right)) / t, z + Mathf.Abs(Vector3.Dot(q, up)) / t);
                }
                return d;
            }
            if (Need(look) <= off.magnitude) return false;
            fitLook = b.center;
            pos = fitLook + fwd * Mathf.Max(off.magnitude, Need(fitLook));
            return true;
        }

        static bool LyingClip(string clip) => clip == "Death01" || clip == "Defeat_Slump" || clip.EndsWith("_Defeat", StringComparison.Ordinal) || clip.EndsWith("_Death", StringComparison.Ordinal);

        // The camera for a lying pose: the same direction as the standing shot (offset = camera - look), aimed at the middle
        // of the posed skeleton (bones, not renderer bounds: those lag a frame and miss parts off screen), at the standing
        // distance or further when the body is longer than the standing framing holds.
        static bool LyingFrame(CharacterView v, Vector3 offset, out Vector3 pos, out Vector3 look)
        {
            pos = look = Vector3.zero;
            bool any = false; var b = new Bounds();
            foreach (var r in v.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.bones == null) continue;
                foreach (var bone in r.bones)
                {
                    if (bone == null) continue;
                    if (!any) { b = new Bounds(bone.position, Vector3.zero); any = true; } else b.Encapsulate(bone.position);
                }
            }
            if (!any) return false;
            look = b.center;
            float reach = Mathf.Max(b.extents.x, b.extents.z) + 0.3f;
            float dist = Mathf.Max(offset.magnitude, reach / Mathf.Tan(17f * Mathf.Deg2Rad));
            pos = look + offset.normalized * dist;
            return true;
        }

        void LogRenderers(string id, string clip, int k, CharacterView v)
        {
            foreach (var r in v.GetComponentsInChildren<Renderer>(true))
            {
                string path = r.name; for (var t = r.transform.parent; t != null && t != v.transform; t = t.parent) path = t.name + "/" + path;
                string mesh = r is SkinnedMeshRenderer sm ? (sm.sharedMesh != null ? sm.sharedMesh.name + " v" + sm.sharedMesh.vertexCount : "-") : r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null ? mf.sharedMesh.name + " v" + mf.sharedMesh.vertexCount : r.GetType().Name;
                var b = r.bounds;
                ShotLog($"SBRENDER {id} {clip} {k} {path} mesh={mesh} on={(r.enabled && r.gameObject.activeInHierarchy ? 1 : 0)} c={b.center.x:0.00},{b.center.y:0.00},{b.center.z:0.00} s={b.size.x:0.00},{b.size.y:0.00},{b.size.z:0.00}");
            }
        }

        void LogPose(string pass, string id, string state, int k, string clip, CharacterView v)
        {
            var root = v.Hero.Root.transform; var feet = v.transform.position;
            float H = Mathf.Max(0.1f, v.Hero.Height * root.lossyScale.y / Mathf.Max(1e-4f, root.localScale.y));
            bool any = false; var bb = new Bounds(feet, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (!r.enabled) continue; if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
            var head = BodyShaper.Find(root, "Head");
            float hy = head != null ? (head.position.y - feet.y) / H : -1f;
            var sbs = root.GetComponentInChildren<SpringBones>(); string lay = sbs != null ? sbs.LayStates() : "";   // a LayFlat fan's fold state in each clip frame (L367)
            ShotLog($"SBPOSE {pass} {id} {state} {k} clip={clip} head={hy:0.00} top={(bb.max.y - feet.y) / H:0.00} wide={Mathf.Max(bb.size.x, bb.size.z) / H:0.00}{(lay.Length > 0 ? " lay=" + lay : "")}{(sbs != null ? " gear=" + sbs.StepState() : "")}");
        }

        static bool IsDown(HeroModel m, string clip) => clip == m.Style.Defeat || System.Array.IndexOf(m.Style.Death ?? new string[0], clip) >= 0;
        // A centred square crop of the frame as JPEG (the pilot tour shoots about 600 frames).
        // The box's pixels on the frame as drawn (after bloom and tonemapping): the mean luma of its screen rectangle, the
        // mean of its lit pixels (luma over 0.5) and their share, so the sheet can show the breath's glow pulse in numbers.
        string BoxLit(HellsPuzzle pv)
        {
            var cam = Arena != null && Arena.Cam != null ? Arena.Cam : Camera.main; var rr = pv != null ? pv.ScreenRect(cam) : null;
            if (rr == null) return "lit=-1";
            var r = rr.Value; int w = Mathf.Max(2, (int)r.width), h = Mathf.Max(2, (int)r.height);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                MarkOffscreen(); tex.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0); tex.Apply(false);   // a readback frame never feeds SBBUDGET (L412)
                var px = tex.GetPixels32(); double sum = 0, litSum = 0; int litN = 0;
                foreach (var c in px) { double y = (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0; sum += y; if (y > 0.5) { litSum += y; litN++; } }
                return $"lit={(litN > 0 ? litSum / litN : 0):0.000} mean={sum / px.Length:0.000} litShare={(double)litN / px.Length:0.000} rect={w}x{h}";
            }
            finally { Destroy(tex); }
        }

        IEnumerator ShotCrop(string name, System.Action atEnd = null)
        {
            yield return new WaitForEndOfFrame();
            atEnd?.Invoke();   // measured on the frame as drawn (the tear detector)
            int w = UnityEngine.Screen.width, h = UnityEngine.Screen.height, side = Mathf.Min(w, h);
            var tex = new Texture2D(side, side, TextureFormat.RGB24, false);
            try
            {
                MarkOffscreen(); tex.ReadPixels(new Rect((w - side) / 2, (h - side) / 2, side, side), 0, 0);
                tex.Apply(false);
                _shotCount++;
                var path = Path.Combine(_shotDir, $"{_shotCount:000}-{name}.jpg");
                File.WriteAllBytes(path, tex.EncodeToJPG(88));
            }
            finally { Destroy(tex); }
        }

        // The campaign scenes (CAMPAIGN_SCENES_PLAN.md, M3), with -sbShotsScenes: for every chapter, stops 1, 3 and 6 as a
        // real fight frames them (throwaway battles, auto off, ended before anyone wins: nothing rewarded or saved), and on
        // stop 6 the lair reveal's middle key first, then the tilted boss view it settles into. Two Hard lairs (night)
        // check the tilt and the lanterns after dark. Each battle frame logs its camera pitch and SBBUDGET line.
        IEnumerator SceneTour()
        {
            ShotLog("scenes on");
            BattleController.ForgetLairReveals();
            G.S.settings.auto = false; G.S.settings.speed = 1;
            // Throwaway save: the team at level 60 so a late chapter's foes don't win before the frame (build 182 shot three
            // defeat screens), and every stage and Hard stage open (Begin refuses a locked Hard stage).
            var keepLv = G.S.team.Select(uid => G.HeroByUid(uid)).Where(h => h != null).Select(h => (h, h.level)).ToList();
            foreach (var (h, _) in keepLv) h.level = 60;
            int keepCleared = G.S.cleared, keepHard = G.S.hardCleared;
            G.S.cleared = GameData.TotalStages; G.S.hardCleared = GameData.TotalStages - 1;
            var stops = new System.Collections.Generic.List<(int c, int st, bool hard)>();
            for (int c = 0; c < GameData.Chapters.Length; c++) foreach (int st in new[] { 0, 2, GameData.StagesPerChapter - 1 }) stops.Add((c, st, false));
            stops.Add((1, GameData.StagesPerChapter - 1, true)); stops.Add((GameData.Chapters.Length - 1, GameData.StagesPerChapter - 1, true));
            stops.Add((5, 1, false));   // Glass Wastes stop 2: two glass spires in view (the glass body fix)
            foreach (var (c, st, hard) in stops)
            {
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
                int idx = c * GameData.StagesPerChapter + st;
                bool boss = st == GameData.StagesPerChapter - 1;
                string tag = $"scene-{c + 1:00}-{st + 1}{(hard ? "H" : "")}";
                Battle.Begin(hard ? BattleSpec.ForHard(idx) : BattleSpec.ForStage(idx));
                if (hard && !G.HardOpen(idx)) ShotLog($"scene {tag}: Hard stage still locked");
                if (boss && !hard)
                {
                    yield return new WaitForSecondsRealtime(0.35f);   // Shot waits 0.8 s more: the reveal's middle key (~1.1 s in)
                    yield return Shot(tag + "-reveal");
                    yield return new WaitForSecondsRealtime(2.2f);    // the reveal ends at 2.5 s and blends into the battle view
                }
                else yield return new WaitForSecondsRealtime(2.5f);
                // Round 8 (15-1, 12-1: a foe still loading at the shot, its spot empty under its bar): wait for every model.
                for (float until = Time.realtimeSinceStartup + 6f; Battle.ModelsPending() && Time.realtimeSinceStartup < until; ) yield return null;
                if (Battle.ModelsPending()) ShotLog($"scene {tag}: a model still loading at the shot");
                var fwd = Arena.Cam.transform.forward;
                ShotLog($"scene {GameData.Chapters[c]} stage {st + 1}{(hard ? " hard" : "")}: {StoryScenes.Of(c, st)?.Name} cam pitch {Mathf.Asin(Mathf.Clamp(-fwd.y, -1f, 1f)) * Mathf.Rad2Deg:0.0} tilt {(Arena.BossTilt ? "on" : "off")} landmark {Arena.Layout?.Landmark?.Mesh}");
                yield return Shot(tag);
                LogBudget(tag);
                yield return SceneFloor(tag);
                // Round 8: the skills that showed a fault in these scenes, staged on the team (a random battle casts others).
                // L412 round 3: the battle holds its turns first (the current one finishes) and the last cast's effects fade, so
                // each staged frame measures the staged skill alone.
                var staged = StagedSkills(tag);
                bool held = false;
                if (staged.Length > 0 && Battle.InProgress)
                {
                    Battle.HoldTurns = true;
                    for (float until = Time.realtimeSinceStartup + 10f; Battle.InProgress && !Battle.AtHold && Time.realtimeSinceStartup < until; ) yield return null;
                    held = Battle.AtHold;
                    yield return new WaitForSecondsRealtime(1.6f);
                }
                foreach (var (hero, skillNo, name, skillEl) in staged)
                {
                    float runScale = Time.timeScale; Time.timeScale = 1;
                    float stagedAt = Time.time;
                    if (!Battle.InProgress || !Battle.StageSkill(hero, skillNo, skillEl)) { Time.timeScale = runScale; ShotLog($"SBFX fx-skill-{name}-staged skipped (no battle, SkillFx or hero)"); continue; }
                    // L412 round 4: taken when its ground effects are brightest together (SkillFx.FlatPeak), not at a fixed 0.3 s
                    // (Thousand Winds' hit rings had faded by then).
                    yield return null;
                    var (peakIn, peakLevel) = SkillFx.I.FlatPeak();
                    if (peakIn > 0.02f) yield return new WaitForSeconds(peakIn);
                    float age = Time.time - stagedAt;
                    float keepScale = runScale; Time.timeScale = 0;
                    yield return ShotNow($"fx-skill-{name}-staged"); LogBudget($"fx-skill-{name}-staged");
                    ShotLog($"SBFX peak fx-skill-{name}-staged age={age:0.00}s level={peakLevel:0.00}");
                    yield return SceneFloor($"fx-skill-{name}-staged", Battle.LastAreaAt);
                    Time.timeScale = keepScale;
                    ShotLog($"SBFX fx-skill-{name}-staged hero={hero} skill={skillNo} at=({Battle.LastAreaAt.x:0.0},{Battle.LastAreaAt.z:0.0}) turnsHeld={held}");
                    yield return new WaitForSecondsRealtime(1.6f);
                }
                if (Battle != null) Battle.HoldTurns = false;
                Battle.End(ScreenId.Home);
            }
            foreach (var (h, lv) in keepLv) h.level = lv;
            G.S.cleared = keepCleared; G.S.hardCleared = keepHard;
            G.S.settings.auto = true;
        }

        // The real-sun sky (Client/SkySun, Core/SolarClock): one campaign stop at fixed real moments and places, so the
        // owner can judge the sun and moon against the real sky. Each case: the battle view (shadow direction, band and
        // colour) and "-up", the same eye turned toward the sun or moon (the battle camera looks 30 degrees down and
        // its frame ends below the horizon, so the disc itself only shows in low views). A night-by-design lair at
        // noon must stay night. Logged as "SBSKY <case> <sky> band .. light pitch/yaw .. disc el/yaw .. moon .." and
        // "SBSKY <case> edge glow <0..1>": the battle-view frames show the edge glow (owner: NY 12:00 and 17:30 must).
        // The rest of the tour runs under SkyClock's fixed moment (midsummer noon, New York): shots never change with the hour.
        // The lighting comparison (-sbShotsNight, workflow_dispatch only, the owner's S26+ 2000x923 at the phone UI scale).
        // Step 151 compared the night-light options; since stages D/F (Core/BattleLight) it compares the battle light before
        // and after in every light: day and dusk under a fixed New York sky, a dark (indoor-feeling) lair, the Sigil Forge and
        // night, at High and Low, with the owner's darkest heroes (Ulfgar, Morwenna, Vex) beside Azura. "before" =
        // BattleLight.Before (the old key, ambient, floor and shadows, no edge light or lift); the night lights stay the
        // shipped version in both. Each shot logs SBLIGHT: every hero's mean screen luma inside its box (L104: measure the
        // darkest heroes, not the average), so the sheet's verdict has numbers behind it. After each pair the shipped light's
        // two halves run alone (BattleLight.TourPart) and "before" runs again, each timed against the first "before" as an
        // SBLIGHTPART line (not a budget line): which half costs, and how far the same scene drifts between battles (L374).
        IEnumerator NightTour()
        {
            System.DateTime Ny(int h, int m) => new System.DateTime(2026, 11, 29, 0, 0, 0, System.DateTimeKind.Utc).AddHours(h + 5).AddMinutes(m);   // EST -> UTC
            var cases = new (string name, int stage, int forge, System.DateTime utc)[]
            {
                ("day", 1, -1, Ny(12, 0)),                                         // I-2 under the noon sky
                ("dusk", 1, -1, Ny(16, 20)),                                       // I-2 at sunset (golden/dusk band)
                ("deep", 7 * GameData.StagesPerChapter + 2, -1, Ny(12, 0)),        // the Hollow Deep: a dark, indoor-feeling stop
                ("forge", -1, 1, Ny(12, 0)),                                       // the Sigil Forge, floor 1
                ("night", 9 * GameData.StagesPerChapter + 5, -1, Ny(22, 0)),       // 10-6 The Last Pyre by night
            };
            G = new Game(new SaveData());
            G.EnsureDaily();
            _tipAt = float.MaxValue;
            CloseModal();
            G.StartWith(GameData.Starters[0]);
            G.S.team.Clear();
            foreach (var id in new[] { "ulfgar", "morwenna", "vex", "azura" }) { var h = G.AddHero(id); h.stars = 5; h.level = GameData.MaxLevelFor(5); G.S.team.Add(h.uid); }
            // the Sigil Forge must be open with runs left (a fresh save refuses it: build 47433832882 shot Home instead)
            G.S.cleared = GameData.TotalStages - 1;
            var modes = G.EnsureModes(); modes.floorsForge = Trials.DungeonFloors; G.S.daily.runsForge = 99;
            PlayerPrefs.SetInt("sb.act2Intro", 1);
            _lineupKey = "";
            Go(ScreenId.Intro);
            yield return new WaitForSecondsRealtime(12f);   // models (slow on software GL), arena and fonts settle
            G.S.settings.auto = false; G.S.settings.speed = 1;
            SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "light-tour";
            var lightBefore = new System.Collections.Generic.Dictionary<string, float>();
            foreach (var tier in new[] { "High", "Low" })
            {
                PinTier(tier, "lighting comparison");
                yield return new WaitForSecondsRealtime(1f);
                foreach (var k in cases)
                    // before, after (the budget pair), then the cost split (L374): the shipped light's two halves alone, and
                    // "before" again last, so a drift between the first and the last battle shows as before2 != before.
                    foreach (var (step, before, part) in new[] { ("before", true, 0), ("after", false, 0), ("light", false, 1), ("shader", false, 2), ("before2", true, 0) })
                    {
                        BattleLight.Before = before; BattleLight.TourPart = part;
                        bool pair = step == "before" || step == "after";
                        SkySun.FixedUtc = k.utc;
                        CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
                        bool boss = k.stage >= 0 && k.stage % GameData.StagesPerChapter == GameData.StagesPerChapter - 1;
                        Battle.Begin(k.forge > 0 ? BattleSpec.ForDungeon(DungeonKey.Forge, k.forge) : BattleSpec.ForStage(k.stage));
                        yield return new WaitForSecondsRealtime(boss ? 4.2f : 3.2f);
                        if (!Battle.InProgress || Arena.LineViewFor == null) ShotLog($"SBLIGHT {k.name} did not start a battle");
                        string name = $"light-{k.name}-{tier.ToLowerInvariant()}-{step}";
                        var li = Arena.Light;
                        ShotLog($"SBLIGHT {name} mood={li?.Mood} night={li?.Night} worldTint={li?.WorldTint:0.00} sun={(Arena.Sun != null ? Arena.Sun.intensity : 0):0.00} amb={RenderSettings.ambientLight.grayscale:0.000} {(NightLights.Summary.Length > 0 ? NightLights.Summary : "no night lights")}");
                        yield return Shot(name);
                        yield return HeroLuma(name);
                        if (pair) LogBudget(name);
                        var ft = new System.Collections.Generic.List<float>();
                        for (int fi = 0; fi < 40; fi++) { yield return null; ft.Add(Time.unscaledDeltaTime * 1000f); }
                        ft.Sort(); ShotLog($"SBLIGHTFRAME {name} median {ft[ft.Count / 2]:0.0} ms p90 {ft[ft.Count * 9 / 10]:0.0} ms");
                        // Battle lighting's frame budget (PerfBudgets "battle-lighting"): the shipped light against "before", same shot.
                        if (step == "before") lightBefore[k.name + tier] = ft[ft.Count / 2];
                        else if (lightBefore.TryGetValue(k.name + tier, out var beforeMs))
                        {
                            if (step == "after") BudgetLog(PerfBudgets.FrameCostLine("battle-lighting", k.name, tier, beforeMs, ft[ft.Count / 2]));
                            // the split is not a budget line: "SBLIGHTPART <case> tier=Low part=light before=88.1 ms=90.2 x1.02"
                            else ShotLog($"SBLIGHTPART {k.name} tier={tier} part={step} before={beforeMs:0.0} ms={ft[ft.Count / 2]:0.0} x{ft[ft.Count / 2] / Mathf.Max(0.1f, beforeMs):0.00}");
                        }
                        Battle.End(ScreenId.Home);
                    }
            }
            BattleLight.Before = false; BattleLight.TourPart = 0;
            // The arena floor's frame budget (PerfBudgets "arena-floor", review A2): I-2 at noon without the floor and its clutter
            // (Scenery.FloorOff, the "before") and with them, same build, High and Low; each shot logs its SBBUDGET line too.
            SkySun.FixedUtc = Ny(12, 0);
            foreach (var tier in new[] { "High", "Low" })
            {
                PinTier(tier, "arena floor comparison");
                float floorBefore = 0;
                foreach (bool off in new[] { true, false })
                {
                    Scenery.FloorOff = off;
                    CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
                    Battle.Begin(BattleSpec.ForStage(1));
                    yield return new WaitForSecondsRealtime(3.2f);
                    string name = $"floor-day-{tier.ToLowerInvariant()}-{(off ? "before" : "after")}";
                    if (!Battle.InProgress) ShotLog($"SBFLOOR {name} did not start a battle");
                    ShotLog($"SBFLOOR {name} {Scenery.FloorTiming}");
                    yield return Shot(name);
                    LogBudget(name);
                    var ft = new System.Collections.Generic.List<float>();
                    for (int fi = 0; fi < 40; fi++) { yield return null; ft.Add(Time.unscaledDeltaTime * 1000f); }
                    ft.Sort();
                    if (off) floorBefore = ft[ft.Count / 2];
                    else BudgetLog(PerfBudgets.FrameCostLine("arena-floor", "day", tier, floorBefore, ft[ft.Count / 2]));
                    Battle.End(ScreenId.Home);
                }
            }
            Scenery.FloorOff = false;
            // Tappable props (stages D/F): each scene's fire bowls at rest and mid-flare (as a tap), High, noon.
            PinTier("High", "tap props"); SkySun.FixedUtc = Ny(12, 0);
            foreach (var where in new[] { "home", "forge", "titan" })
            {
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(where == "home" ? 2.5f : 0.4f);
                if (where == "forge") Battle.Begin(BattleSpec.ForDungeon(DungeonKey.Forge, 1));
                if (where == "titan") Battle.Begin(BattleSpec.TitanPractice());
                if (where != "home") yield return new WaitForSecondsRealtime(where == "titan" ? 9f : 3.5f);   // the Titan's intro first
                ShotLog($"SBTAP {where} bowls={TapProps.BowlCount} tappable={TapProps.PropCount}");
                yield return Shot($"tap-{where}-rest");
                int n = TapProps.FlareBowls();
                yield return new WaitForSecondsRealtime(0.15f);   // near the flare's peak (TapPropRules.Pulse at 0.18)
                yield return ShotNow($"tap-{where}-flare");
                ShotLog($"SBTAP {where} flared={n} taps={TapProps.Taps}");
                if (where != "home") Battle.End(ScreenId.Home);
            }
            SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null;
            G.S.settings.auto = true;
        }
        // Each hero's (and enemy's) mean screen luma (Rec. 709, sRGB values 0-1) inside its renderers' screen box, logged as
        // SBLIGHT <shot> luma <key>=<value> ... (allies first). The box holds some ground too, so compare before/after of the
        // same hero in the same shot, not one hero against another.
        // The arena floor against the field in the real frame (review A2 round 3: the offline paint matched, the build did not).
        // Around the ragged outline (Core/ArenaFloor.Edge, every 2 degrees) it reads the screen just inside (0.08-0.2 ring
        // units in) and just outside (0.08-0.2 out), on the ground's height, skipping points off screen or under the HUD
        // strips. dL: the median of the per-angle luma ratio inside/outside - 1 (Rec. 709 on the sRGB values); chroma: each
        // side's median chromaticity (r, g, b over their sum).
        // Round 5 (L433): night stops light the field's ring brighter than its centre (braziers and lamps stand round the
        // edge), and main shows that gradient with no floor at all, so the floor is judged against a baseline with the floor
        // hidden. Round 7 (L435): a baseline one frame later measured the battle's motion (bodies, particles, flicker), so the
        // A/B is now exact: the battle camera renders three pictures into a texture in the same frame, nothing advancing
        // between them: A (floor on), A again (the A/A control: its gap is the measure's own noise) and B (the field's floor
        // and clutter submeshes and the forge rubble off: main's ground). Only the floor differs between A and B. Logged as
        // SBFLOOR <shot> floorL= fieldL= dL= dHue= base dL= dHue= gap dL= dHue= noise dL= dHue= n=: BROKEN when the floor
        // moves the edge's luma ratio by more than 6% or its chromaticity by more than 3 points beyond the baseline;
        // UNRELIABLE (shown, never passed) when the A/A noise reaches half of either; "exempt forge" on the A1 forge floor
        // (the burning ruins and the Sigil Forge, flagstones meant to differ). tools/unity-smoke-check.sh fails the proof on
        // BROKEN and lists UNRELIABLE stops.
        // A side's value is the mean of its middle half, not its median: the graded picture's darks come in steps as wide as the
        // hue limit on the build machine's software renderer (green 13 or 21, nothing between), and the median jumped a whole step between
        // runs (14-3: gap 0.4, then 7.3, L441). Points outside the edge must show the same ground in A and B; where they don't,
        // a pebble, tuft or its shadow lies there, and both pictures skip them (skip=). Over a third skipped is BROKEN.
        public const float FloorSeamMaxDL = 0.06f, FloorSeamMaxHue = 3f, FloorSeamMaxSkip = 1 / 3f;
        const int SeamSame = 12;   // of 255, the largest channel: well over the A/A noise, well under a tuft
        struct SeamPoint { public int Angle; public bool Inside; public Color32 C; }
        struct Seam { public double DL, Fl, Ol; public double[] Chi, Cho; public int N; }
        // Units and effects are switched off for the three seam pictures (L442; they come back before the next frame, so the
        // scene shot itself shows them): every enabled renderer outside the arena scenery (heroes and foes with their rings,
        // contact shadows and bars, skill and hit effects, numbers). A ring or glow in the window had put one side's
        // per-channel median between two colour clusters and flipped the hue gap from run to run (15-6: 1.7, then 7.0); masking
        // their screen boxes instead starved six stops of edge angles. Counted as units (under a CharacterView) and fx.
        readonly System.Collections.Generic.List<Renderer> _seamHidden = new System.Collections.Generic.List<Renderer>();
        int _seamUnits, _seamFx;
        void HideForSeam()
        {
            _seamHidden.Clear(); _seamUnits = 0; _seamFx = 0;
            var scen = Arena != null ? Arena.SceneryRoot : null;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || (scen != null && r.transform.IsChildOf(scen))) continue;
                if (r.GetComponentInParent<CharacterView>() != null) _seamUnits++; else _seamFx++;
                r.enabled = false; _seamHidden.Add(r);
            }
        }
        void RestoreAfterSeam() { foreach (var r in _seamHidden) if (r != null) r.enabled = true; _seamHidden.Clear(); }
        // The ground's colours at the floor's edge, inside and outside: the same points in the same order in every picture of a frame.
        System.Collections.Generic.List<SeamPoint> SeamPoints(Texture2D tex, out string why)
        {
            why = null;
            var L = Arena != null ? Arena.Layout : null; var cam = Arena != null ? Arena.Cam : null;
            if (L == null || cam == null || L.Titan || Scenery.FloorOff) { why = "no floor"; return null; }
            bool forge = L.Biome != null && L.Biome.Forge;
            var px = tex.GetPixels32(); int W = tex.width, H = tex.height;
            var pts = new System.Collections.Generic.List<SeamPoint>();
            void Read(int a, double ang, double ring, bool inside)
            {
                var (x, z) = ArenaFloor.At(ang, ring);
                var sp = cam.WorldToViewportPoint(new Vector3((float)x, L.Height((float)x, (float)z) + ArenaFloor.Lift, (float)z));
                if (sp.z <= 0 || sp.x < 0.02f || sp.x > 0.98f || sp.y < 0.22f || sp.y > 0.9f) return;   // HUD: skill bar below, turn bar above
                pts.Add(new SeamPoint { Angle = a, Inside = inside, C = px[Mathf.Clamp((int)(sp.y * H), 0, H - 1) * W + Mathf.Clamp((int)(sp.x * W), 0, W - 1)] });
            }
            for (int a = 0; a < 180; a++)
            {
                double ang = a / 180.0 * System.Math.PI * 2, e = ArenaFloor.Edge(ang, L.Seed, forge);
                foreach (double d in new[] { 0.08, 0.14, 0.2 }) { Read(a, ang, e - d, true); Read(a, ang, e + d, false); }
            }
            return pts;
        }
        static bool SeamDiffers(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b))) > SeamSame;
        static double MiddleHalf(System.Collections.Generic.List<double> l)
        {
            if (l.Count == 0) return 0;
            l.Sort(); int cut = l.Count / 4; double sum = 0;
            for (int i = cut; i < l.Count - cut; i++) sum += l[i];
            return sum / (l.Count - 2 * cut);
        }
        static Seam? FloorMeasure(System.Collections.Generic.List<SeamPoint> pts, bool[] skip, out string why)
        {
            why = null;
            static double Lu(Color32 c) => 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
            var kept = pts.Where((p, i) => skip == null || !skip[i]).ToList();
            var ratios = new System.Collections.Generic.List<double>();
            foreach (var g in kept.GroupBy(p => p.Angle))
            {
                var si = g.Where(p => p.Inside).Select(p => Lu(p.C)).ToList(); var so = g.Where(p => !p.Inside).Select(p => Lu(p.C)).ToList();
                if (si.Count > 0 && so.Count > 0 && so.Sum() > 1) ratios.Add(si.Average() / so.Average());
            }
            if (ratios.Count < 24) { why = $"n={ratios.Count} too few edge angles on screen"; return null; }
            double Side(bool inside, System.Func<Color32, double> v) => MiddleHalf(kept.Where(p => p.Inside == inside).Select(p => v(p.C)).ToList());
            double[] Chroma(bool inside)
            {
                double cr = Side(inside, c => c.r), cg = Side(inside, c => c.g), cb = Side(inside, c => c.b), t = System.Math.Max(1, cr + cg + cb);
                return new[] { cr / t, cg / t, cb / t };
            }
            return new Seam { DL = MiddleHalf(ratios) - 1, Fl = Side(true, Lu), Ol = Side(false, Lu), Chi = Chroma(true), Cho = Chroma(false), N = ratios.Count };
        }
        // the largest per-channel chromaticity gap inside vs outside, in points of 100 (minus the baseline's own gap when given)
        static double HueGap(Seam s, Seam? b = null)
        {
            double m = 0;
            for (int i = 0; i < 3; i++) m = System.Math.Max(m, System.Math.Abs((s.Chi[i] - s.Cho[i]) - (b.HasValue ? b.Value.Chi[i] - b.Value.Cho[i] : 0)));
            return 100 * m;
        }
        // The battle camera's picture of this frame, rendered into a texture (no HUD: the overlay canvas is not in it).
        Texture2D CameraPicture(Camera cam)
        {
            int w = Mathf.Max(16, UnityEngine.Screen.width), h = Mathf.Max(16, UnityEngine.Screen.height);
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prevT = cam.targetTexture; var prevA = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                MarkOffscreen(); cam.targetTexture = rt; cam.Render();   // an SBFLOOR picture never feeds SBBUDGET's counters (L412)
                MarkOffscreen(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false);
            }
            finally { cam.targetTexture = prevT; RenderTexture.active = prevA; RenderTexture.ReleaseTemporary(rt); }
            return tex;
        }
        System.Collections.Generic.List<SeamPoint> SeamPicture(Camera cam, out string why)
        {
            var tex = CameraPicture(cam);
            try { return SeamPoints(tex, out why); } finally { Destroy(tex); }
        }
        IEnumerator FloorSeam(string name)
        {
            var cam = Arena != null ? Arena.Cam : null;
            if (cam == null || Arena.Layout == null) { ShotLog($"SBFLOOR {name} no floor"); yield break; }
            bool forge = Arena.Layout.Biome != null && Arena.Layout.Biome.Forge;
            Renderer field = null; GameObject clutter = null;
            var root = Arena.SceneryRoot;
            if (root != null)
                foreach (Transform t in root)
                {
                    if (t.name == "Ground" && t.TryGetComponent<MeshRenderer>(out var r) && r.sharedMaterials.Length > 1) field = r;
                    else if (t.name == "FloorClutter" && t.gameObject.activeSelf) clutter = t.gameObject;
                }
            // one frame, three pictures: nothing in the battle advances between them (no Update runs between the renders)
            float keepScale = Time.timeScale; Time.timeScale = 0f;
            HideForSeam();   // units and effects off for A, A and B, back on after (L442)
            System.Collections.Generic.List<SeamPoint> pa = null, pa2 = null, pb = null; string why = null, bwhy = "no floor renderer";
            try
            {
                pa = SeamPicture(cam, out why);
                pa2 = SeamPicture(cam, out _);
                if (field != null)
                {
                    var mats = field.sharedMaterials;
                    field.sharedMaterials = new[] { mats[0] };   // a submesh with no material is not drawn: floor and clutter off
                    if (clutter != null) clutter.SetActive(false);
                    try { pb = SeamPicture(cam, out bwhy); }
                    finally { field.sharedMaterials = mats; if (clutter != null) clutter.SetActive(true); }
                }
            }
            finally { Time.timeScale = keepScale; RestoreAfterSeam(); }
            bool[] skip = null; double skipped = 0;
            if (pa != null && pb != null)
            {
                skip = pa.Select((p, i) => !p.Inside && SeamDiffers(p.C, pb[i].C)).ToArray();
                skipped = skip.Count(k => k) / (double)System.Math.Max(1, pa.Count(p => !p.Inside));
            }
            // a skip that empties the ring is the floor's own fault: measure without it then, and fail below
            bool covered = skipped > FloorSeamMaxSkip; if (covered) skip = null;
            Seam? a = pa != null ? FloorMeasure(pa, skip, out why) : null, a2 = pa2 != null ? FloorMeasure(pa2, skip, out _) : null, b = pb != null ? FloorMeasure(pb, skip, out bwhy) : null;
            if (!a.HasValue) { ShotLog($"SBFLOOR {name} {why}"); yield break; }
            var s = a.Value;
            string head = $"SBFLOOR {name} floorL={s.Fl:0.0} fieldL={s.Ol:0.0} dL={s.DL * 100:+0.0;-0.0}% dHue={HueGap(s):0.0}";
            if (!b.HasValue) { ShotLog($"{head} n={s.N} no baseline ({bwhy}) BROKEN"); yield break; }
            var bv = b.Value;
            double gL = (s.DL + 1) / (bv.DL + 1) - 1, gH = HueGap(s, bv);
            double nL = a2.HasValue ? (s.DL + 1) / (a2.Value.DL + 1) - 1 : 1, nH = a2.HasValue ? HueGap(s, a2.Value) : 100;
            bool unreliable = System.Math.Abs(nL) >= FloorSeamMaxDL / 2 || nH >= FloorSeamMaxHue / 2;
            bool broken = !forge && (covered || !unreliable && (System.Math.Abs(gL) > FloorSeamMaxDL || gH > FloorSeamMaxHue));
            string verdict = forge ? "exempt forge" : broken ? "BROKEN" : unreliable ? "UNRELIABLE" : "ok";
            ShotLog($"{head} base dL={bv.DL * 100:+0.0;-0.0}% dHue={HueGap(bv):0.0} gap dL={gL * 100:+0.0;-0.0}% dHue={gH:0.0} noise dL={nL * 100:+0.0;-0.0}% dHue={nH:0.0} n={s.N} skip={skipped * 100:0}% hidden=units:{_seamUnits} fx:{_seamFx} order=shot,seam,2frames,metrics {verdict}");
        }

        IEnumerator HeroLuma(string name)
        {
            yield return new WaitForEndOfFrame();
            MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                var cam = Arena.Cam; var px = tex.GetPixels32(); int W = tex.width, H = tex.height;
                var parts = new System.Collections.Generic.List<string>();
                foreach (var v in Battle.Views.OrderBy(v => v != null && v.Unit != null && v.Unit.Ally ? 0 : 1))
                {
                    if (v == null || v.Unit == null) continue;
                    var rs = v.GetComponentsInChildren<SkinnedMeshRenderer>(false);
                    if (rs.Length == 0) continue;
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    float x0 = 1, x1 = 0, y0 = 1, y1 = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        var p = cam.WorldToViewportPoint(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z));
                        x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
                    }
                    // the middle 60% of the box: mostly body, little ground
                    float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, hw = (x1 - x0) * 0.3f, hh = (y1 - y0) * 0.3f;
                    int ix0 = Mathf.Clamp((int)((cx - hw) * W), 0, W - 1), ix1 = Mathf.Clamp((int)((cx + hw) * W), 0, W - 1);
                    int iy0 = Mathf.Clamp((int)((cy - hh) * H), 0, H - 1), iy1 = Mathf.Clamp((int)((cy + hh) * H), 0, H - 1);
                    double sum = 0; int n = 0;
                    for (int y = iy0; y <= iy1; y += 2) for (int x = ix0; x <= ix1; x += 2) { var q = px[y * W + x]; sum += (0.2126 * q.r + 0.7152 * q.g + 0.0722 * q.b) / 255.0; n++; }
                    parts.Add($"{(v.Unit.Ally ? "" : "foe-")}{v.Unit.Template?.Id ?? v.Unit.Key}={(n > 0 ? sum / n : 0):0.000}");
                }
                // the floor between the two rows (the middle of the battle rim, where no hero stands): night's floor lift and moon
                // pool show here (review A3), a 3% x 3% screen box around BattleLayout.Centre
                {
                    var fp = cam.WorldToViewportPoint(new Vector3((float)BattleLayout.Centre.X, 0, (float)BattleLayout.Centre.Z));
                    int fx0 = Mathf.Clamp((int)((fp.x - 0.015f) * W), 0, W - 1), fx1 = Mathf.Clamp((int)((fp.x + 0.015f) * W), 0, W - 1);
                    int fy0 = Mathf.Clamp((int)((fp.y - 0.015f) * H), 0, H - 1), fy1 = Mathf.Clamp((int)((fp.y + 0.015f) * H), 0, H - 1);
                    double fs = 0; int fn = 0;
                    for (int y = fy0; y <= fy1; y++) for (int x = fx0; x <= fx1; x++) { var q = px[y * W + x]; fs += (0.2126 * q.r + 0.7152 * q.g + 0.0722 * q.b) / 255.0; fn++; }
                    parts.Add($"floor={(fn > 0 ? fs / fn : 0):0.000}");
                }
                ShotLog($"SBLIGHT {name} luma {string.Join(" ", parts)}");
            }
            finally { Destroy(tex); }
        }

        // ---------- the battle layout tour (-sbShotsLayout, CI: the owner's S26+ 2000x923 at the phone UI scale) ----------
        // The owner-approved battle layout built for real (2026-12-03): Home (night and day), the news page, the
        // dungeon floor list, a Hall of Echoes battle (the whole line-up, real hits, and an area hit staged through the
        // same number path), the Sigil Forge boss wave (Warlord Hask's crown plate, a team heal) and a Titan practice fight.
        // Each battle shot logs SBLAYOUT: the layout rules measured on the real models (Core LayoutRules: no bar on a body
        // or a bar, nobody at the sides or top, no orphan number, no number on a bar, heroes >= 20% tall); the smoke check
        // fails the build on a BROKEN line (tools/unity-smoke-check.sh DIR layout). A fresh save with the owner's line-up
        // (L103: a tour sets up its own team); the global flags it changes are put back as found (L121).
        static bool LayoutArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsLayout");
        // The floor inside a ground circle (round 5): luminance mean and spread, and the share of clipped pixels, sampled on a
        // 48 x 48 grid over the circle's ellipse on screen (radius in metres on the ground).
        IEnumerator FloorStats(Vector3 centre, float radius, Action<(float m, float s, float clip)> done)
        {
            yield return new WaitForEndOfFrame();
            MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try { done(FloorOf(tex, centre, radius)); }
            finally { Destroy(tex); }
        }
        readonly System.Collections.Generic.List<(Vector3 c, float r)> _rings = new System.Collections.Generic.List<(Vector3 c, float r)>();
        // One ring's rimDelta (BattleFx.RimMin): per angle, the brightest channel in its rim band where the effect draws
        // (with minus without > 0.01: a body in front is skipped) minus the median of the floor just outside; the median over
        // the angles that see the ring. -1: off screen or hidden.
        float RingRim(Texture2D with, Texture2D without, Vector3 centre, float radius)
        {
            var cam = Arena.Cam; var fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 c = cam.WorldToScreenPoint(centre), ex = cam.WorldToScreenPoint(centre + cam.transform.right * radius), ey = cam.WorldToScreenPoint(centre + fwd * radius);
            if (c.z <= 0) return -1;
            float rx = Mathf.Abs(ex.x - c.x), ry = Mathf.Max(2f, Mathf.Abs(ey.y - c.y));
            if (rx < 3f) return -1;
            var per = new System.Collections.Generic.List<float>(48); var outs = new System.Collections.Generic.List<float>(8);
            for (int a = 0; a < 48; a++)
            {
                float th = a / 48f * Mathf.PI * 2, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                float band = -1; outs.Clear();
                for (int i = 0; i <= 8; i++)
                {
                    float k = Mathf.Lerp((float)BattleFx.RimBandFrom, (float)BattleFx.RimBandTo, i / 8f);
                    int x = Mathf.RoundToInt(c.x + cs * rx * k), y = Mathf.RoundToInt(c.y + sn * ry * k);
                    if (x < 0 || y < 0 || x >= with.width || y >= with.height) continue;
                    Color p = with.GetPixel(x, y), q = without.GetPixel(x, y);
                    if (Mathf.Max(p.r - q.r, Mathf.Max(p.g - q.g, p.b - q.b)) <= 0.01f) continue;
                    band = Mathf.Max(band, Mathf.Max(p.r, Mathf.Max(p.g, p.b)));
                }
                for (int i = 0; i <= 5; i++)
                {
                    float k = Mathf.Lerp((float)BattleFx.RimOutFrom, (float)BattleFx.RimOutTo, i / 5f);
                    int x = Mathf.RoundToInt(c.x + cs * rx * k), y = Mathf.RoundToInt(c.y + sn * ry * k);
                    if (x < 0 || y < 0 || x >= without.width || y >= without.height) continue;
                    Color q = without.GetPixel(x, y); outs.Add(Mathf.Max(q.r, Mathf.Max(q.g, q.b)));
                }
                if (band < 0 || outs.Count == 0) continue;
                outs.Sort(); per.Add(band - outs[outs.Count / 2]);
            }
            if (per.Count < 12) return -1;
            per.Sort(); return per[per.Count / 2];
        }
        (float m, float s, float clip) FloorOf(Texture2D tex, Vector3 centre, float radius)
        {
            var cam = Arena.Cam; var fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 c = cam.WorldToScreenPoint(centre), ex = cam.WorldToScreenPoint(centre + cam.transform.right * radius), ey = cam.WorldToScreenPoint(centre + fwd * radius);
            if (c.z <= 0) return (0, 0, 0);
            float rx = Mathf.Abs(ex.x - c.x), ry = Mathf.Max(4f, Mathf.Abs(ey.y - c.y));
            double sum = 0, sq = 0; int n = 0, clipped = 0;
            for (int j = 0; j < 48; j++) for (int i = 0; i < 48; i++)
            {
                float u = i / 47f * 2 - 1, v = j / 47f * 2 - 1;
                if (u * u + v * v > 1) continue;
                int x = Mathf.RoundToInt(c.x + u * rx), y = Mathf.RoundToInt(c.y + v * ry);
                if (x < 0 || y < 0 || x >= tex.width || y >= tex.height) continue;
                var p = tex.GetPixel(x, y); float l = 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b;
                sum += l; sq += l * l; n++; if (Mathf.Max(p.r, Mathf.Max(p.g, p.b)) >= 0.97f) clipped++;
            }
            if (n == 0) return (0, 0, 0);
            double m = sum / n; return ((float)m, (float)Math.Sqrt(Math.Max(0, sq / n - m * m)), clipped / (float)n);
        }
        // Round 7: every campaign scene shot checks the floor round each unit's feet with and without the ground effects (the
        // same frozen frame, ground decals and tubes hidden for one capture): where an effect changed the floor, it must keep
        // FloorKeep of the floor's relative contrast (BattleFx.FloorKept) and clip at most FloorClip (SBFX floor <tag> ... SOLID fails the smoke tour).
        // Scene tag -> the skills staged there (round 8): 12-3's Rake (the Tide splash) and Crack the Sigil, 06-1's Dawnbreak
        // (its dust puffs over the team). Round 9: main's green plate on 12-3 was Crack the Sigil cast in the Black Fens' chapter
        // element (Gale: a foe takes it half the time), so it is staged in Gale too.
        // Every scene StagedSkills stages in (the review videos' fx:skill=<name> finds its hero, stage and element here, so a
        // video and its fx-skill-<name>-staged shot are the same cast; CiWorkflowTests keeps this list and the switch in step).
        static readonly string[] StagedSkillScenes = { "scene-12-3", "scene-06-1", "scene-12-6", "scene-15-3", "scene-05-6" };
        static (string tag, string hero, int idx, Element? el)? FindStagedSkill(string name)
        {
            foreach (var tag in StagedSkillScenes)
                foreach (var s in StagedSkills(tag)) if (s.name == name) return (tag, s.hero, s.idx, s.el);
            return null;
        }
        static (string hero, int idx, string name, Element? el)[] StagedSkills(string tag) => tag switch
        {
            "scene-12-3" => new (string, int, string, Element?)[] { ("morag", 0, "rake", null), ("grimsby", 1, "crack-the-sigil", null), ("grimsby", 1, "crack-the-sigil-gale", Element.Gale) },
            "scene-06-1" => new (string, int, string, Element?)[] { ("lumen", 2, "dawnbreak", null) },
            // L412: every ground-disc skill staged where it was caught (or a night scene, the hardest floor), so the floor check
            // measures them on every proof instead of by chance.
            "scene-12-6" => new (string, int, string, Element?)[] { ("zephyrine", 2, "thousand-winds", null), ("gorrum", 2, "eruption", null), ("maelis", 2, "maelstrom", null), ("kaito", 2, "stormrend", null) },
            "scene-15-3" => new (string, int, string, Element?)[] { ("perpetua", 2, "starless-rain", null), ("ignis", 2, "firestorm-rite", null) },   // L425 round 4: the shared Flame ground, cast round a hero at the centre
            "scene-05-6" => new (string, int, string, Element?)[] { ("oriel", 2, "ascend", null), ("dulcie", 1, "fresh-from-the-oven", null) },
            _ => System.Array.Empty<(string, int, string, Element?)>(),
        };
        IEnumerator SceneFloor(string tag, Vector3? stagedAt = null)
        {
            if (Arena.Cam == null || SkillFx.I == null || !Battle.InProgress) yield break;
            float keep = Time.timeScale; Time.timeScale = 0; int floorFrom = Time.frameCount;
            Texture2D with = null, without = null;
            try
            {
                yield return new WaitForEndOfFrame(); MarkOffscreen(); with = ScreenCapture.CaptureScreenshotAsTexture();
                SkillFx.I.HideFlat(true);
                yield return null; yield return new WaitForEndOfFrame(); MarkOffscreen(); without = ScreenCapture.CaptureScreenshotAsTexture();
                SkillFx.I.HideFlat(false);
                int units = 0, touched = 0; float worst = 1f, worstClip = 0f; bool solid = false;
                foreach (var feet in Battle.FeetPoints())
                {
                    units++;
                    var a = FloorOf(with, feet, (float)BattleFx.FloorProbe * 0.6f); var b = FloorOf(without, feet, (float)BattleFx.FloorProbe * 0.6f);
                    if (Mathf.Abs(a.m - b.m) < 0.02f && Mathf.Abs(a.clip - b.clip) < 0.02f) continue;   // no ground effect here
                    touched++;
                    float kept = (float)BattleFx.FloorKept(a.m, a.s, b.m, b.s);
                    worst = Mathf.Min(worst, kept); worstClip = Mathf.Max(worstClip, a.clip);
                    if (BattleFx.FloorSolid(kept, a.clip)) solid = true;
                }
                // L412, readability: the rim against the floor next to it, measured on every ring the effect draws
                // (SkillFx.FlatRings, world centre and radius projected), the best-visible one (BattleFx.RimMin). A staged shot
                // under RimMin logs FAINT? (FAINT, failing the smoke check, once BattleFx.RimGate is on); scene shots only log it.
                float rim = 0; int rings = 0;
                SkillFx.I.FlatRings(_rings);
                foreach (var (rc, rr) in _rings) { float v = RingRim(with, without, rc, rr); if (v > -1) { rings++; rim = Mathf.Max(rim, v); } }
                bool faint = stagedAt.HasValue && BattleFx.RimFaint(rim);
                ShotLog($"SBFX floor {tag} units={units} touched={touched} contrast={worst:0.00} clipped={worstClip * 100:0}% rimDelta={rim:0.000} rings={rings} {(solid ? "SOLID" : faint ? (BattleFx.RimGate ? "FAINT" : "ok FAINT?") : "ok")}");
            }
            finally
            {
                SkillFx.I?.HideFlat(false); Time.timeScale = keep;
                if (with != null) Destroy(with); if (without != null) Destroy(without);
                MarkOffscreen(floorFrom);   // L412 round 7: SBBUDGET never reads a frame this measure drew (LogBudget)
            }
            yield return null; yield return null;   // two clean frames for the next SBBUDGET (L412 round 6)
        }
        IEnumerator ShotNow(string name)
        {
            EnsureBudgetSampler();
            if (Time.timeScale == 0) yield return BudgetSettle();   // round 10: frozen, so waiting changes nothing captured
            yield return new WaitForEndOfFrame();
            MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try { _shotCount++; var path = Path.Combine(_shotDir, $"{_shotCount:00}-{name}.png"); File.WriteAllBytes(path, tex.EncodeToPNG()); ShotLog("saved " + path); }
            finally { Destroy(tex); }
        }
        void LogLayout(string name)
        {
            var b = Battle; var r = b.Layout;
            // A cinematic frame (Titan moves: no HUD, its own camera) or a stale measure is logged as hud=off and never fails.
            r.HudShown = !b.InCinematic && Time.frameCount - b.LayoutFrame <= 3;
            ShotLog($"SBLAYOUT {name} inProgress={b.InProgress} settled={b.LayoutSettled} {r.Line} pulled={b.Pulled:0.00}m liveNumbers={(Vfx.I != null ? Vfx.I.LiveNumbers : -1)} {UnityEngine.Screen.width}x{UnityEngine.Screen.height} ui={(Ui.MobileScale ? "phone" : "desktop")}");
            LogBudget(name);
        }
        void LogTeam(string name)
        {
            var cam = Arena.Cam; float l = 1, r = 0, t = 1, btm = 0;
            foreach (var v in _lineup)
            {
                if (!v) continue;
                foreach (var dx in new[] { -0.5f, 0.5f }) foreach (var dy in new[] { 0f, 2.3f })
                {
                    var q = cam.WorldToViewportPoint(v.Home + Vector3.right * dx + Vector3.up * dy);
                    l = Mathf.Min(l, q.x); r = Mathf.Max(r, q.x); t = Mathf.Min(t, 1 - q.y); btm = Mathf.Max(btm, 1 - q.y);
                }
            }
            ShotLog($"SBLAYOUT {name} team x={l:0.000}..{r:0.000} y={t:0.000}..{btm:0.000} (screen fractions) heroes={_lineup.Count(v => v != null && v.Hero != null)}/{_lineup.Count} cam={(Arena.TeamView.HasValue ? "team" : "menu")} edgeGlow={NightLights.EdgeGlow:0.00} night={Arena.Light?.Night}");
        }
        // Waits (up to `max` seconds) for a battle moment with the HUD up (no cinematic) and every model at its spot.
        IEnumerator LayoutQuiet(float max)
        {
            float until = Time.realtimeSinceStartup + max;
            while (Battle.InProgress && Time.realtimeSinceStartup < until && (Battle.InCinematic || !Battle.LayoutSettled)) yield return null;
        }

        IEnumerator LayoutTour()
        {
            bool keepMeasure = BattleController.MeasureEveryFrame;
            BattleController.MeasureEveryFrame = true;
            try
            {
                PinTier(TierArg("High"), "battle layout tour");
                ShotLog($"SBLAYOUT start screen={UnityEngine.Screen.width}x{UnityEngine.Screen.height} ui={(Ui.MobileScale ? "phone 480" : "desktop 600")} units={Ui.FullW:0}x{Ui.H:0} scale={Ui.Scale:0.00}");
                G = new Game(new SaveData());
                G.EnsureDaily();
                _tipAt = float.MaxValue;
                CloseModal();
                G.StartWith(GameData.Starters[0]);
                G.S.team.Clear();
                foreach (var id in new[] { "ulfgar", "morwenna", "vex", "azura" }) { var h = G.AddHero(id); h.stars = GameData.MaxStars; h.level = 40; G.S.team.Add(h.uid); }
                G.S.cleared = GameData.TotalStages - 1; G.S.wins = 336;
                G.S.daily.titanTries = 2;
                var M = G.EnsureModes(); M.floorsTrial = 6; M.floorsForge = Trials.DungeonFloors; M.floorsVault = 3;
                G.S.daily.runsTrial = 3; G.S.daily.runsForge = 3; G.S.daily.runsVault = 3;
                PlayerPrefs.SetInt("sb.act2Intro", 1);
                _lineupKey = "";
                Go(ScreenId.Intro);
                yield return new WaitForSecondsRealtime(12f);   // models (slow on software GL), arena and fonts settle

                // Home at night (the edge glow on Ulfgar, Morwenna and Vex), then by day.
                foreach (var (tag, utc) in new[] { ("home", new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc)), ("home-day", new DateTime(2026, 11, 29, 17, 0, 0, DateTimeKind.Utc)) })
                {
                    SkySun.FixedUtc = utc; SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "layout-tour";
                    CloseModal(); Go(ScreenId.Home); Arena.Build(0, false); _lineupKey = "";
                    yield return new WaitForSecondsRealtime(8f);
                    LogTeam(tag);
                    yield return Shot(tag);
                }
#if !SB_STORE
                // The news page (tester build, offline in CI): release notes and what is coming next (NewsPage.cs).
                Go(ScreenId.Friends); yield return new WaitForSecondsRealtime(1f);
                yield return Shot("news");
#endif
                // The Hall of Echoes floor list: 6 floors cleared, so it opens at floor 7 with the header pinned.
                _dungeonKey = DungeonKey.Trial; Go(ScreenId.Trials); Go(ScreenId.Dungeon);
                yield return new WaitForSecondsRealtime(1f);
                ShotLog($"SBLAYOUT dungeon scroll={_scroll.y:0} open floor {G.DungeonFloorsCleared(DungeonKey.Trial) + 1}");
                yield return Shot("dungeon");
                SkySun.FixedUtc = new DateTime(2026, 11, 29, 17, 0, 0, DateTimeKind.Utc);

                // A Hall of Echoes battle: the whole formation, real hits with numbers on screen, then a staged area hit.
                G.S.settings.auto = true; G.S.settings.speed = 1;
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
                Battle.Begin(BattleSpec.ForDungeon(DungeonKey.Trial, 5));
                yield return new WaitForSecondsRealtime(3f);
                if (!Battle.InProgress) ShotLog("SBLAYOUT the Hall of Echoes battle did not start");
                yield return LayoutQuiet(20f);
                yield return ShotNow("battle-wide"); LogLayout("battle-wide");
                float until = Time.realtimeSinceStartup + 30f; int real = 0;
                while (Battle.InProgress && Time.realtimeSinceStartup < until && real < 2)
                {
                    if (Vfx.I != null && Vfx.I.LiveNumbers > 0 && !Battle.InCinematic)
                    {
                        yield return new WaitForSecondsRealtime(0.15f);
                        real++;
                        yield return ShotNow($"battle-numbers-{real}"); LogLayout($"battle-numbers-{real}");
                        yield return new WaitForSecondsRealtime(2.5f);
                    }
                    else yield return null;
                }
                if (Battle.InProgress)
                {
                    yield return LayoutQuiet(10f);
                    Battle.StageNumbers();   // through the same Vfx.Number path and anchors a real hit uses (labelled staged)
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return ShotNow("battle-numbers-staged"); LogLayout("battle-numbers-staged");
                }
                // Battle scenes review effects, staged so the proof shows each (E6 numbers over bodies, E2 frost and purple
                // area circles at full size). Held still (timeScale 0) for the frame, then the fight goes on.
                if (Battle.InProgress)
                {
                    if (Vfx.I != null) Vfx.I.ClearNumbers();
                    Vfx.TraceAll = true; Battle.StageBusyHits(); Vfx.TraceAll = false;
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return ShotNow("fx-numbers-busy-staged"); LogLayout("fx-numbers-busy-staged");
                    if (Vfx.I != null) Vfx.I.ClearNumbers();
                    foreach (var (el, tag) in new[] { (Element.Tide, "frost"), (Element.Shadow, "purple") })
                    {
                        // Round 5: the floor inside the circle is measured before and with the effect (FloorStats), so a circle you
                        // can't see the floor through fails the layout tour (SBFX floor ... SOLID; tools/unity-smoke-check.sh).
                        (float m, float s, float clip) before = default, after = default;
                        bool measured = Arena.Cam != null;
                        Vector3 floorAt = Vector3.zero;
                        if (measured) { Battle.StageAreaCentre(out floorAt); yield return FloorStats(floorAt, (float)BattleFx.FloorProbe, r => before = r); }
                        if (!Battle.InProgress || !Battle.StageArea(el)) { ShotLog($"SBFX fx-area-{tag}-staged skipped (no battle or no SkillFx)"); continue; }
                        yield return new WaitForSecondsRealtime(0.3f);
                        float keep = Time.timeScale; Time.timeScale = 0;
                        yield return ShotNow($"fx-area-{tag}-staged"); LogBudget($"fx-area-{tag}-staged");
                        if (measured)
                        {
                            yield return FloorStats(Battle.LastAreaAt, (float)BattleFx.FloorProbe, r => after = r);
                            float kept = before.s > 1e-4f ? after.s / before.s : 1f;
                            bool solid = BattleFx.FloorSolid(kept, after.clip);
                            ShotLog($"SBFX floor fx-area-{tag}-staged contrast={kept:0.00} clipped={after.clip * 100:0}% before=({before.m:0.00},{before.s:0.000}) after=({after.m:0.00},{after.s:0.000}) {(solid ? "SOLID" : "ok")}");
                        }
                        Time.timeScale = keep;
                        ShotLog($"SBFX fx-area-{tag}-staged element={el} (Aoe + Shockwave on the team, 0.3 s in)");
                        yield return new WaitForSecondsRealtime(1.6f);
                    }
                }
                Battle.End(ScreenId.Home);

                // The Sigil Forge boss floor: Warlord Hask when a boss floor rolls him (the last wave's middle foe).
                int bossFloor = 9;
                foreach (int f in new[] { 4, 9 })
                {
                    var w = Trials.DungeonWaves(DungeonKey.Forge, f, G.TodayElement);
                    if (w[w.Count - 1].Count > 1 && w[w.Count - 1][1].Template.Id == "hask") { bossFloor = f; break; }
                }
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
                G.S.settings.speed = 3;
                Battle.Begin(BattleSpec.ForDungeon(DungeonKey.Forge, bossFloor));
                yield return new WaitForSecondsRealtime(2f);
                var core = Battle.Engine;
                until = Time.realtimeSinceStartup + 120f;
                while (core != null && Battle.InProgress && core.Wave < core.Waves.Count - 1 && Time.realtimeSinceStartup < until)
                {
                    foreach (var e in core.Enemies) if (e.Alive && e.Hp > 1) e.Hp = 1;   // hurry to the boss wave (nothing is saved)
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                G.S.settings.speed = 1; Time.timeScale = 1;
                yield return new WaitForSecondsRealtime(3.5f);
                ShotLog($"SBLAYOUT boss wave {(core != null ? core.Wave + 1 : 0)}/{(core != null ? core.Waves.Count : 0)}: {string.Join(", ", core != null ? core.Enemies.Select(e => e.Name + (e.Boss ? " (boss)" : "")) : new string[0])}");
                until = Time.realtimeSinceStartup + 15f;
                while (Battle.InProgress && Vfx.I != null && Vfx.I.LiveNumbers > 0 && Time.realtimeSinceStartup < until) yield return null;
                yield return LayoutQuiet(10f);
                yield return ShotNow("boss"); LogLayout("boss");
                until = Time.realtimeSinceStartup + 45f; bool healSeen = false;
                while (Battle.InProgress && Time.realtimeSinceStartup < until)
                {
                    if (Vfx.I != null && Vfx.I.LiveHeals >= 2) { healSeen = true; break; }
                    yield return null;
                }
                if (!healSeen && Battle.InProgress)
                {
                    // No real team heal came: staged through the same path, once the hits' numbers have cleared (as the boss shot waits),
                    // so the shot holds the staged heal alone. Leftover numbers on top of it (9 live, about 6 text renderers each) put the
                    // stage 16 candidate's boss-heal-staged at 214 renderers against High's 200 (SBOVER); main's real heal had 3 (128).
                    float clear = Time.realtimeSinceStartup + 8f;
                    while (Battle.InProgress && Vfx.I != null && Vfx.I.LiveNumbers > 0 && Time.realtimeSinceStartup < clear) yield return null;
                    if (Vfx.I != null) Vfx.I.ClearNumbers();   // still busy after 8 s: the fight keeps hitting
                    if (Battle.InProgress) Battle.StageHeals();
                }
                yield return new WaitForSecondsRealtime(0.2f);
                ShotLog($"SBLAYOUT boss-heal {(healSeen ? "a real team heal is on screen" : "STAGED team heal (no real one within 45 s)")}");
                yield return ShotNow(healSeen ? "boss-heal" : "boss-heal-staged"); LogLayout(healSeen ? "boss-heal" : "boss-heal-staged");
                Battle.End(ScreenId.Home);

                // A Titan practice fight: the shipped close camera backed off for the team, its bar and plate above its head.
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
                Battle.Begin(BattleSpec.TitanPractice());
                yield return new WaitForSecondsRealtime(6f);
                yield return LayoutQuiet(20f);
                yield return Shot("titan"); LogLayout("titan"); LogTitanBounds("titan");
                yield return new WaitForSecondsRealtime(4f);
                yield return LayoutQuiet(10f);
                yield return Shot("titan-2"); LogLayout("titan-2");
                // Staged effects on the Titan arena run on game time (Time.captureFramerate: 1/30 s per frame however slow the
                // headless renderer is). A wall-clock wait let one slow frame jump past the bolt's 0.28 s impact flash (round 3).
                {
                    float keep = Time.timeScale; int keepCapture = Time.captureFramerate;
                    Time.captureFramerate = 30;
                    // The Titan's heavy stagger and hit shake (review E5): a strip at about 0.03, 0.17 and 0.3 s after the hit.
                    string staggered; int tries = 0;
                    while ((staggered = Battle.StageTitanStagger()) == "busy" && tries++ < 150) yield return null;   // between its moves
                    int[] at3 = { 1, 4, 4 };
                    for (int i = 0; i < 3; i++)
                    {
                        for (int f = 0; f < at3[i]; f++) yield return null;
                        Time.timeScale = 0;
                        yield return ShotNow($"fx-titan-stagger-{i}"); LogBudget($"fx-titan-stagger-{i}");
                        Time.timeScale = keep;
                    }
                    ShotLog($"SBFX fx-titan-stagger {staggered}");
                    // Round 10: -0 and -1 looked alike, so a frame at the stagger's peak too: a second staged hit, the chest's
                    // offset from its rest measured each frame over 0.1-0.35 s, the shot taken when it stops growing (the
                    // biggest recoil), else at 0.35 s.
                    for (int f = 0; f < 20; f++) yield return null;   // the first stagger settles
                    if (Battle.TitanChestOffset(out var rest))
                    {
                        string again; tries = 0;
                        while ((again = Battle.StageTitanStagger()) == "busy" && tries++ < 150) yield return null;
                        float best = 0; int peakAt = -1;
                        for (int f = 1; f <= 11; f++)
                        {
                            yield return null;
                            if (!Battle.TitanChestOffset(out var now)) break;
                            float d = (now - rest).magnitude;
                            if (f >= 3 && d < best * 0.97f) { peakAt = f - 1; break; }   // past the peak: shoot this frame (one after it)
                            if (d > best) best = d;
                        }
                        Time.timeScale = 0;
                        yield return ShotNow("fx-titan-stagger-peak"); LogBudget("fx-titan-stagger-peak");
                        Time.timeScale = keep;
                        ShotLog($"SBFX fx-titan-stagger-peak {again} recoil={best:0.00}m frame={(peakAt < 0 ? "0.35s" : $"{peakAt / 30f:0.00}s")}");
                    }
                    else ShotLog("SBFX fx-titan-stagger-peak skipped (no Titan chest)");
                    for (int f = 0; f < 15; f++) yield return null;   // the shake settles before the bolt
                    // The storm bolt (review E4) mid-strike: its forks and the impact flash, landing on open ground left of the
                    // team (the last strike point lay behind the right-hand hero, who hid the flash).
                    if (ArenaReactor.Live != null && Arena.Cam != null)
                    {
                        var ray = Arena.Cam.ViewportPointToRay(new Vector3(0.16f, 0.5f, 0));
                        float d = ray.direction.y < -0.01f ? Mathf.Min(60f, -ray.origin.y / ray.direction.y) : 40f;
                        var at = ray.origin + ray.direction * d; at.y = 0;
                        if (Battle.TitanBoltSpot() is Vector3 spot) at = spot;   // titan-bolt-read: where a Titan fight's bolt lands (in frame)
                        ArenaReactor.Live.StageStrike(at);
                        for (int f = 0; f < 2; f++) yield return null;   // 0.07 s: the flash is at full strength (ramps in over 0.03 s)
                        Time.timeScale = 0;
                        yield return ShotNow("fx-bolt-staged"); LogBudget("fx-bolt-staged");
                        Time.timeScale = keep;
                        ShotLog($"SBFX fx-bolt-staged at=({at.x:0.0},{at.z:0.0})");
                        // Round 10: the same bolt from main's skill (Abyssal Spear, Azura's ultimate, on the Titan), so before and
                        // after compare one skill.
                        for (int f = 0; f < 50; f++) yield return null;   // the first bolt's cooldown (1.6 s) runs out
                        if (Battle.StageSkillOnTitan("azura", 2))
                        {
                            for (int f = 0; f < 2; f++) yield return null;
                            Time.timeScale = 0;
                            yield return ShotNow("fx-bolt-abyssal-spear-staged"); LogBudget("fx-bolt-abyssal-spear-staged");
                            Time.timeScale = keep;
                            ShotLog("SBFX fx-bolt-abyssal-spear-staged azura skill=2 on the Titan");
                        }
                        else ShotLog("SBFX fx-bolt-abyssal-spear-staged skipped (no Titan or SkillFx)");
                    }
                    else ShotLog("SBFX fx-bolt-staged skipped (no arena reactor on the Titan arena)");
                    Time.captureFramerate = keepCapture;
                }
                Battle.End(ScreenId.Home);
                // Results and timers (owner, build 638): an Orchard win with a best time to beat (a staged slower best, so the
                // "New best!" tag shows; one hero at its level cap for "Max level"), the Climb Summary as a campaign climb that
                // reached 15-6, the Titan info screen top and rewards, and the stage list and Orchard grid with best times.
                G.S.cleared = GameData.TotalStages; G.S.orchard = new OrchardSave { cleared = 9, seeds = 9 };
                G.S.best[BestTimes.Orchard(9)] = new BestTime { t = 3000, day = "2026-12-01", power = 1, team = "staged" };
                for (int s = 0; s < 6; s++) G.S.best[BestTimes.Stage(GameData.TotalStages - 6 + s)] = new BestTime { t = 520 + 37 * s, day = "2026-12-02", team = "staged" };
                foreach (var h in G.Team) if (h.id == "vex") h.level = GameData.MaxLevelFor(h.stars);
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
                G.S.settings.speed = 3;
                Battle.Begin(BattleSpec.ForOrchard(9));
                yield return new WaitForSecondsRealtime(2f);
                var ocore = Battle.Engine;
                float ountil = Time.realtimeSinceStartup + 150f;
                while (ocore != null && Battle.InProgress && Time.realtimeSinceStartup < ountil)
                {
                    foreach (var e in ocore.Enemies) if (e.Alive && e.Hp > 1) e.Hp = 1;   // hurry to the win (nothing is saved)
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                G.S.settings.speed = 1;
                yield return new WaitForSecondsRealtime(4f);   // the victory pose, then the results
                var ob = G.BestOf(BestTimes.Orchard(9));
                ShotLog($"SBRESULTS orchard-10 won={(ocore != null && ocore.Result == BattleResult.Victory)} best={(ob != null ? BestTimes.Clock(ob.Seconds) : "none")} v={G.S.v} modal={ModalOpen}");
                yield return Shot("results-orchard");
                // Auto Climb switched on at the results (stage 16 item with no shot before): the Climb switch lit, Replay off.
                bool keepClimb = G.S.settings.autoClimb, keepReplay = G.S.settings.autoReplay, keepAuto = G.S.settings.auto;
                AutoClimb.SetClimb(G.S.settings, true); yield return new WaitForSecondsRealtime(0.5f);
                ShotLog($"SBCLIMB results climb={G.S.settings.autoClimb} replay={G.S.settings.autoReplay} auto={G.S.settings.auto}");
                yield return Shot("results-climb-on");
                G.S.settings.autoClimb = keepClimb; G.S.settings.autoReplay = keepReplay; G.S.settings.auto = keepAuto;
                Battle.StageClimbEnd(); yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("climb-summary-end");
                Battle.End(ScreenId.Home); yield return new WaitForSecondsRealtime(1f);
                CloseModal(); Go(ScreenId.Trials); Go(ScreenId.Titan); _scroll = Vector2.zero; yield return new WaitForSecondsRealtime(1f);
                yield return Shot("titan-info");
                _scroll.y = 520; yield return new WaitForSecondsRealtime(0.5f); yield return Shot("titan-info-moves");
                _scroll.y = 5000; yield return new WaitForSecondsRealtime(0.5f); yield return Shot("titan-info-rewards");
                _scroll = Vector2.zero;
                _hardTab = false; _act = 2; Go(ScreenId.Campaign); _chapterOpen = GameData.TotalStages / GameData.StagesPerChapter - 1; yield return new WaitForSecondsRealtime(1f);
                yield return Shot("stage-list"); _chapterOpen = -1; _act = 0;
                _groveOpen = 0; Go(ScreenId.Orchard); yield return new WaitForSecondsRealtime(1f); _scroll.y = 330; yield return new WaitForSecondsRealtime(0.5f);   // grove 1 (with stage 10's best) sits under the current grove
                yield return Shot("orchard-grid"); _groveOpen = -1;
            }
            finally
            {
                BattleController.MeasureEveryFrame = keepMeasure;
                SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null;
            }
        }

        IEnumerator SkyTour()
        {
            var nyDay = new System.DateTime(2026, 11, 28, 0, 0, 0, System.DateTimeKind.Utc);   // EST = UTC-5; Sydney AEDT = UTC+11
            var cases = new (string name, System.DateTime utc, double lat, double lon, int stage)[]
            {
                ("ny-0700", nyDay.AddHours(12), 40.7, -74.0, 1),
                ("ny-1200", nyDay.AddHours(17), 40.7, -74.0, 1),
                ("ny-1730", nyDay.AddHours(22.5), 40.7, -74.0, 1),
                ("ny-2200", nyDay.AddHours(27), 40.7, -74.0, 1),
                ("sydney-1200", nyDay.AddHours(1), -33.9, 151.2, 1),
                ("lair-ny-1200", nyDay.AddHours(17), 40.7, -74.0, 6 * GameData.StagesPerChapter + GameData.StagesPerChapter - 1),
            };
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: never inherit a running battle
            G.S.settings.auto = false;
            foreach (var k in cases)
            {
                SkySun.FixedUtc = k.utc; SkySun.FixedLat = k.lat; SkySun.FixedLon = k.lon; SkySun.FixedName = k.name;
                CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
                bool boss = k.stage % GameData.StagesPerChapter == GameData.StagesPerChapter - 1;
                Battle.Begin(BattleSpec.ForStage(k.stage));
                yield return new WaitForSecondsRealtime(boss ? 3.2f : 2.5f);   // boss stages: after the lair reveal
                var li = Arena.Light; var sky = SkyClock.Current;
                ShotLog($"SBSKY {k.name} {sky} band {li?.Mood} light pitch {li?.SunPitch:0.0} yaw {li?.SunYaw:0.0} disc el {li?.DiscElevation:0.0} yaw {li?.DiscYaw:0.0} (compass {(sky != null && li != null ? SolarClock.AzimuthOf(li.DiscYaw, sky.Lat) : 0):0}) {(li != null && li.DiscMoon ? "moon" : "sun")}{(li != null && li.DesignNight ? " night-by-design" : "")}");
                ShotLog($"SBSKY {k.name} edge glow {(Arena.Sky != null ? Arena.Sky.EdgeGlow : 0f):0.00} in the battle view");
                ShotLog($"SBSKY {k.name} shader {SkyDisc.ShaderStatus}; sun {Arena.Sun?.intensity:0.00} {(Arena.Sun != null ? ColorUtility.ToHtmlStringRGB(Arena.Sun.color) : "-")} ambient {ColorUtility.ToHtmlStringRGB(RenderSettings.ambientLight)} hero fill {(li != null && li.HasLook ? li.Look.Fill : 0f):0.00}");
                yield return Shot("sky-" + k.name);
                if (Arena.Sky != null)
                {
                    var eye = Arena.PosePosition; var d = Arena.Sky.Direction;
                    float yaw = Mathf.Atan2(d.x, d.z), el = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float p = Mathf.Clamp(el - 14f, -8f, 40f) * Mathf.Deg2Rad;
                    Arena.Override(eye, eye + new Vector3(Mathf.Sin(yaw) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(yaw) * Mathf.Cos(p)) * 10f, 62f, 1f);
                    yield return Shot("sky-" + k.name + "-up");
                    Arena.ClearOverride();
                }
                Battle.End(ScreenId.Home);
            }
            yield return NightHeroStop();
            SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null;
            G.S.settings.auto = true;
        }

        // Night metal (CharacterPainted _SigilEnvNight, 2026-12-03): a night battle stop with Ulfgar in the team, shot from
        // the battle camera and close on him with his blade in frame - his steel must read as dim moonlit metal, not white.
        // Logged as "SBNIGHTHERO <hero> night <bool> envNight <0|1> found <bool>". A throwaway hero in the throwaway save;
        // the team is put back afterwards.
        static readonly string[] NightHeroes = { "ulfgar" };
        IEnumerator NightHeroStop()
        {
            var keepTeam = new System.Collections.Generic.List<int>(G.S.team);
            G.S.team.Clear();
            foreach (var id in NightHeroes) { var h = G.AddHero(id); h.stars = 5; h.level = GameData.MaxLevelFor(5); G.S.team.Add(h.uid); }
            foreach (var uid in keepTeam) if (G.S.team.Count < 4 && !G.S.team.Contains(uid)) G.S.team.Add(uid);
            _lineupKey = "";
            SkySun.FixedUtc = new System.DateTime(2026, 11, 29, 3, 0, 0, System.DateTimeKind.Utc); SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "night-hero";
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.4f);
            Battle.Begin(BattleSpec.ForStage(1));
            float wait = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < wait && !(Battle.Views.Any() && Battle.Views.All(x => x == null || x.Hero != null))) yield return null;
            yield return new WaitForSecondsRealtime(2.5f);
            foreach (var id in NightHeroes)
            {
                var v = Battle.Views.FirstOrDefault(x => x != null && x.Unit != null && x.Unit.Ally && x.Unit.Template != null && x.Unit.Template.Id == id);
                ShotLog($"SBNIGHTHERO {id} night {(Arena.Light != null && Arena.Light.Night ? "true" : "false")} envNight {Shader.GetGlobalFloat("_SigilEnvNight"):0} found {(v != null && v.Hero != null ? "true" : "false")}");
                yield return Shot($"night-{id}-battle");
                if (v == null) continue;
                // close: chest height, three-quarter front from the side the hero faces, wide enough for a raised blade
                var p = v.transform.position; var fwd = v.transform.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                var side = Vector3.Cross(Vector3.up, fwd);
                var look = p + Vector3.up * 1.0f;
                for (int f = 0; f < 3; f++) { Arena.Override(look + (fwd * 0.82f + side * 0.57f) * 3.6f + Vector3.up * 1.3f, look, 34f, 1f); yield return null; }
                yield return Shot($"night-{id}-close");
                Arena.ClearOverride();
            }
            Battle.End(ScreenId.Home);
            G.S.team.Clear(); G.S.team.AddRange(keepTeam); _lineupKey = "";
        }

        // Scene budget probe (PLAN step 81): what the current frame asks of a phone. Logged as
        // "SBBUDGET <shot> tier=.. renderers=.. tris=.. skinned=.. particles=.. systems=.. lights=.. audio=..".
        // The renderer's own triangles. A static-batched renderer's MeshFilter holds the arena's whole combined
        // mesh; only its submesh range (subMeshStartIndex, one per material) is its own. Counting the whole
        // combined mesh for every batched prop inflated the build-138 numbers several times over.
        static long Tris(Renderer r, Mesh m)
        {
            if (m == null) return 0;
            int first = 0, count = m.subMeshCount;
            if (r is MeshRenderer mr && r.isPartOfStaticBatch) { first = mr.subMeshStartIndex; count = Mathf.Min(r.sharedMaterials.Length, m.subMeshCount - first); }
            long t = 0;
            for (int i = first; i < first + count; i++) t += m.GetIndexCount(i) / 3; // works on non-readable meshes too
            return t;
        }

        void LogBudget(string name)
        {
            int renderers = 0, skinned = 0, particles = 0, systems = 0, lights = 0, audio = 0; long tris = 0;
            long heroes = 0, scenery = 0, other = 0;
            var by = new System.Collections.Generic.Dictionary<string, (int n, long t)>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || !r.isVisible || r.forceRenderingOff) continue;   // forceRenderingOff: Low's merged pieces, drawn by their group (L446)
                renderers++;
                Mesh m = null;
                if (r is SkinnedMeshRenderer smr) { skinned++; m = smr.sharedMesh; }
                else if (r is MeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) m = f.sharedMesh; }
                long t = Tris(r, m);
                tris += t;
                if (t == 0) continue;
                // Breakdown: heroes (anything under a CharacterView), the arena scenery, everything else;
                // and the heaviest names (the prop's object name for scenery, else the mesh name).
                bool hero = r.GetComponentInParent<CharacterView>() != null, scen = !hero && r.transform.root.name == "Scenery";
                if (hero) heroes += t; else if (scen) scenery += t; else other += t;
                string key = (hero ? "hero:" : scen ? "" : "other:") + (scen || m == null ? r.gameObject.name : m.name);
                by[key] = by.TryGetValue(key, out var e) ? (e.n + 1, e.t + t) : (1, t);
            }
            // Plates (PLAN step 137, L068/L083): how many name plates the battle HUD laid out, how many still overlap,
            // and how many floating numbers sit on one, at this shot's screen and UI scale.
            if (Battle != null && Battle.InProgress)
                ShotLog($"SBPLATES {name} plates={Battle.PlateCount} overlaps={Battle.PlateOverlaps} numbersOnPlates={(Vfx.I != null ? Vfx.I.NumbersOnPlates() : -1)} ui={(Ui.MobileScale ? "phone" : "desktop")} {UnityEngine.Screen.width}x{UnityEngine.Screen.height}");
            ShotLog($"SBBUDGET-SPLIT {name} heroes={heroes} scenery={scenery} other={other}");
            ShotLog($"SBBUDGET-TOP {name} " + string.Join(", ", by.OrderByDescending(kv => kv.Value.t).Take(14).Select(kv => $"{kv.Key} x{kv.Value.n}={kv.Value.t}")));
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) if (ps.particleCount > 0) { systems++; particles += ps.particleCount; }
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.gameObject.activeInHierarchy) lights++;
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (a.isPlaying) audio++;
            // tier= is the GAME tier (Quality.I, what picks LOD1, render scale and skinning); unity= is Unity's quality level
            // name, which this line used to print as "tier" (L076).
            // scenery= (arena triangles) and the render counters draws/batches/setpass (n/a when the player has none) close the line;
            // every field is checked against PerfBudgets for the game tier, and each broken limit is an SBOVER line (smoke gate).
            // L412 rounds 6-7 (proof 50418346571: matrix-battle-boss-staged on one screen size read draws 372 / setpass 310,
            // exactly twice its ~186 on main and every other size): the counters were read once, in the frame the shot was
            // captured, and that read counted the capture too. Now each frame is sampled (BudgetSampler), frames that also
            // rendered off screen are excluded (MarkOffscreen) and the worst clean frame is kept; frames= lists the draws used.
            EnsureBudgetSampler();
            int from = _windowFrom;
            var used = PerfBudgets.CleanWorst(_bDraws, _offscreen, PerfBudgets.BudgetWindow, from).used;
            string Rc(System.Collections.Generic.List<(int frame, long value)> l) { long w = PerfBudgets.CleanWorst(l, _offscreen, PerfBudgets.BudgetWindow, from).worst; return w > 0 ? w.ToString() : "n/a"; }
            // Every recent sample with its frame (relative to now) and why it was left out or is suspect (round 8).
            {
                var parts = new System.Collections.Generic.List<string>();
                for (int i = System.Math.Max(0, _bDraws.Count - 14); i < _bDraws.Count; i++)
                {
                    var (f, v) = _bDraws[i]; bool off = f < from;
                    var tags = new System.Collections.Generic.List<string>();
                    foreach (var (a, b) in _offscreen) if (f >= a && f <= b) { off = true; break; }
                    if (f < from) tags.Add("setup");
                    if (_sampleRenders.TryGetValue(f, out var rn) && rn != 1) tags.Add(rn == 0 ? "r0" : $"r{rn}/");
                    if (_frameWhy.TryGetValue(f, out var w) && w.Length > 0) tags.Add(w.Replace(' ', '+'));
                    bool cap = false; foreach (var (a, b) in _offscreen) if (f >= a && f <= b) cap = true;
                    if (cap && !(_frameWhy.TryGetValue(f, out var w2) && (w2.Contains("viewport") || w2.Contains("cams") || w2.Contains("render:")))) tags.Add("cap");
                    parts.Add($"{f - Time.frameCount}:{v}{(off ? "x" : "")}{(tags.Count > 0 ? "[" + string.Join("|", tags) + "]" : "")}");
                }
                ShotLog($"SBBUDGET-FRAMES {name} " + string.Join(" ", parts));
                // Round 10: fewer than BudgetMinClean clean samples is not a measure: it fails loudly (SBOVER).
                if (_recDraws.Valid && used.Count < PerfBudgets.BudgetMinClean) { _budgetOver++; ShotLog($"SBOVER {name} clean render samples {used.Count} under {PerfBudgets.BudgetMinClean} (SBBUDGET-FRAMES)"); }
            }
            BudgetLog($"SBBUDGET {name} tier={(Quality.I != null ? Quality.I.TierName : "?")} unity={QualitySettings.names[QualitySettings.GetQualityLevel()]} ui={(Ui.MobileScale ? "phone" : "desktop")} renderers={renderers} tris={tris} skinned={skinned} particles={particles} systems={systems} lights={lights} audio={audio} scenery={scenery} draws={Rc(_bDraws)} batches={Rc(_bBatches)} setpass={Rc(_bSetPass)} frames={(used.Count > 0 ? string.Join(",", used) : "n/a")}");
            if (ArenaLifeView.Count > 0) BudgetLog($"SBLIFE {name} tier={(Quality.I != null ? Quality.I.TierName : "?")} creatures={ArenaLifeView.Count} plants=0 animated=0 kinds=0 plantDraws=0");
            if (Quality.I != null && Quality.I.Tier == 0) ShotLog($"SBFXCAP {name} dropped={FxBudget.Dropped} kept={FxBudget.Kept} cap={PerfBudgets.LowFxRenderers}/{PerfBudgets.LowFxKeyRenderers} kept/dropped {FxBudget.Counts()}");
            FxBudget.Reset();
        }

        // Logs a budget line (SBBUDGET, SBLIFE, SBFRAMECOST) and an "SBOVER <why>" line for every PerfBudgets limit it breaks.
        // The campaign map's CPU cost (L370): labels laid out afresh once after clearing the cache (open; code already warm), then the median of 30 passes that reuse them.
        // Landscape only (portrait draws the stage list). PerfBudgets turns a slow open or pass into SBOVER, which fails the job.
        IEnumerator MapCost(string shot)
        {
            if (!Ui.Landscape) yield break;
            _mapLabels.Clear(); MapOpenMs = -1; MapPassMs = -1;
            int seen = MapPasses; var pass = new System.Collections.Generic.List<float>();
            for (int f = 0; f < 90 && pass.Count < 30; f++)
            {
                yield return null;
                if (MapPasses != seen) { seen = MapPasses; if (MapPassMs >= 0) pass.Add(MapPassMs); MapPassMs = -1; }
            }
            pass.Sort();
            BudgetLog(PerfBudgets.MapCostLine(shot, Quality.I != null ? Quality.I.TierName : "?", MapOpenMs, pass.Count > 0 ? pass[pass.Count / 2] : -1, pass.Count));
        }

        void BudgetLog(string line)
        {
            ShotLog(line);
            _budgetChecked++;
            foreach (var o in PerfBudgets.Check(line)) { _budgetOver++; ShotLog("SBOVER " + o); }
        }

        // Pose sanity per gallery hero (in-house report on build 180: Tansy smeared into a sheet with her head on
        // the ground, Corran's body flung into the sky, while "4/4 real models" and skinned>0 still passed).
        // Logged as "SBBOUNDS <id> head=.. top=.. wide=.. ok" or "... BAD <why>"; tools/unity-smoke-check.sh
        // fails on any BAD line. Measured from the figure's feet, in units of its own height marker
        // (HeroModel.Height, about 1.25x the standing height): the Head bone stands between 0.25 and 1.1 of it
        // above the feet and within 0.6 of it sideways, and the skinned meshes' bounds (bone-driven,
        // updateWhenOffscreen) reach no higher than 1.8 of it and stay under 2.8 wide (long polearms and wings
        // included). Calibrated on run 186: every sane hero had head 0.42-0.87, top up to 1.44 (Crusk's horns),
        // wide up to 1.77; the full bounds height is not checked (golems' bounds reach below their feet).
        void LogBounds()
        {
            foreach (var v in _lineup)
            {
                if (v == null || v.Hero == null || v.Hero.Root == null || v.Unit == null) continue;
                var id = v.Unit.Template.Id;
                if (Creatures.Of(id) != null) continue;   // creature heroes have their own body plan
                var root = v.Hero.Root.transform; var feet = root.position;
                float H = Mathf.Max(0.1f, v.Hero.Height * root.lossyScale.y / Mathf.Max(1e-4f, root.localScale.y));
                bool any = false; var bb = new Bounds(feet, Vector3.zero);
                foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!r.enabled) continue;
                    if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
                }
                if (!any) continue;
                var head = BodyShaper.Find(root, "Head");
                float hy = head != null ? (head.position.y - feet.y) / H : 0.6f;
                float hx = head != null ? new Vector2(head.position.x - feet.x, head.position.z - feet.z).magnitude / H : 0f;
                float top = (bb.max.y - feet.y) / H, tall = bb.size.y / H, wide = Mathf.Max(bb.size.x, bb.size.z) / H;
                string why = hy < 0.25f ? "head on the ground" : hy > 1.1f ? "head too high" : hx > 0.6f ? "head off the body"
                           : top > 1.8f ? "stretched up" : wide > 2.8f ? "stretched sideways" : null;
                ShotLog($"SBBOUNDS {id} head={hy:0.00}/{hx:0.00} top={top:0.00} tall={tall:0.00} wide={wide:0.00} " + (why == null ? "ok" : "BAD " + why));
            }
        }

        // The Titan's pose in each Titan shot (in-house report on build 190: its limbs stretched into sheets and it
        // hovered spread-eagled while skinned>0 still passed). "SBBOUNDS titan-<shot> ..." in units of its head height
        // (TitanSpec.Head), measured from the figure's feet (it flies with them in a leap). Its own clips, baked and
        // measured in titan_moves.py, keep the head 0.59-1.08 high and within 0.47 sideways, the mesh top under 1.74
        // and its width under 1.85; the bind (T) pose is 2.65 wide. BAD past head 0.4-1.3 / 0.8, top 2.3 or wide 2.6.
        void LogTitanBounds(string shot)
        {
            var v = Battle != null ? Battle.TitanView : null;
            if (v == null || v.Hero == null || v.Hero.Root == null) { ShotLog($"SBBOUNDS {shot} BAD no Titan figure"); return; }
            var root = v.Hero.Root.transform; var feet = v.transform.position;
            float H = Mathf.Max(0.5f, (float)TitanSpec.Current.Head);
            bool any = false; var bb = new Bounds(feet, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled) continue;
                if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
            }
            if (!any) { ShotLog($"SBBOUNDS {shot} BAD no skinned mesh"); return; }
            var head = BodyShaper.Find(root, TitanSpec.Current.HeadBone);
            float hy = head != null ? (head.position.y - feet.y) / H : 0.8f;
            float hx = head != null ? new Vector2(head.position.x - feet.x, head.position.z - feet.z).magnitude / H : 0f;
            float top = (bb.max.y - feet.y) / H, wide = Mathf.Max(bb.size.x, bb.size.z) / H;
            string why = hy < 0.4f ? "head on the ground" : hy > 1.3f ? "head too high" : hx > 0.8f ? "head off the body"
                       : top > 2.3f ? "stretched up" : wide > 2.6f ? "stretched sideways or bind pose" : null;
            ShotLog($"SBBOUNDS {shot} head={hy:0.00}/{hx:0.00} top={top:0.00} wide={wide:0.00} " + (why == null ? "ok" : "BAD " + why));
        }

        // Stage 13 retention states for the main and phone tours (prefix "" or "phone-"): the Weekly and Monthly quest tabs
        // with rewards ready, today's milestone claimed (day 7: the "Selene joins you" pop-up) and the calendar after it.
        // The Hunt screen (stage R4) in its two main states, and the Modes card. Screenshot mode never saves, so the state is
        // set straight on the save: a Muster at 3 of 7 login days, then a Trail at 1,250 points with Hunt items to spend.
        IEnumerator HuntStates()
        {
            var e = Hunts.Schedule.First();
            G.StartHunt(e.Id);
            var hs = G.HuntState(e.Id);
            if (hs == null) { ShotLog("SBHUNT no hunt state (not open?)"); yield break; }
            hs.logins = new System.Collections.Generic.List<string> { "2000-01-01", "2000-01-02", "2000-01-03" };
            ShotLog($"SBHUNT {e.Id} phase={G.PhaseOf(e)} day={G.EventDay} logins={hs.logins.Count}");
            OpenHunt(e.Id); yield return Shot("hunt-muster");
            Go(ScreenId.Modes); yield return Shot("modes-hunt");
            // The Events hub (live ops LO1): launch day (Hunt 1 and The Lamplighting), then day 42 (The Night of Lamps).
            OpenEvents(); yield return Shot("events");
            ShotLog($"SBEVENT hub={string.Join(",", G.HubEvents().ConvertAll(x => x.Id))} day={G.EventDay}");
            hs.logins = Enumerable.Range(1, Hunts.LoginsNeeded).Select(i => $"2000-01-0{i}").ToList();
            // heroDay 6: as early as 7 logins allow (a heroDay of 0 showed a Trail end before the Muster's).
            hs.hero = true; hs.heroDay = 6; hs.points = 1250; hs.pointsDay = G.Today;
            hs.today = new System.Collections.Generic.List<CounterSave> { new CounterSave { id = "Win", n = 24 }, new CounterSave { id = "DailyAll", n = 20 } };
            hs.track = Hunts.Track.Where(t => t.Points <= hs.points).Select(t => t.Points).ToList(); hs.sigils = 4; hs.tomes = 5;
            ShotLog($"SBHUNT {e.Id} phase={G.PhaseOf(e)} points={hs.points} steps={hs.track.Count}");
            OpenHunt(e.Id); _huntScroll = Vector2.zero; yield return Shot("hunt-trail");
            _huntScroll = new Vector2(0, 640); yield return Shot("hunt-trail-track"); // earned steps with a check and "Earned" (reviewer: no shot showed them)
            _huntScroll = new Vector2(0, 1330); yield return Shot("hunt-trail-objectives");
            hs.logins.Clear(); hs.hero = false; hs.heroDay = -1; hs.points = 0; hs.track.Clear(); hs.today.Clear(); hs.sigils = 0; hs.tomes = 0; hs.started = "";
            G.S.retention.hunts.Remove(hs);
            // Day 42 (The Night of Lamps) last: jumping ahead settles the Hunt (first combined build: the Trail shots showed it closed).
            if (G.SetEventPreviewDay(42)) { OpenEvents(); yield return Shot("events-day42"); G.SetEventPreviewDay(0); }
        }

        IEnumerator RetentionStates(string prefix)
        {
            // Weekly "Win 50" and "Summon 15" and monthly "Win 200" reach their goals, so the tabs show rows ready to claim.
            G.BumpPeriod(PeriodCounter.Win, 200); G.BumpPeriod(PeriodCounter.Summon, 15);
            ShotLog($"SBQUESTS weeklyReady={G.PeriodReadyCount(Period.Weekly)} monthlyReady={G.PeriodReadyCount(Period.Monthly)}");
            for (int tab = 1; tab <= 2; tab++)
            {
                _questsTab = tab; _scroll = Vector2.zero; Go(ScreenId.Quests);
                yield return Shot(prefix + (tab == 1 ? "quests-weekly" : "quests-monthly"));
            }
            _questsTab = 0;
            Go(ScreenId.Calendar);
            ClaimCalendarNow();   // day 7: Selene joins (the milestone pop-up)
            ShotLog($"SBCALENDAR claimed day={G.S.loginDay} modal={ModalOpen}");
            yield return Shot(prefix + "calendar-milestone");
            ShotLog($"SBPOPUP {prefix}calendar-milestone room={MilestoneRoom:0} overflow={MilestoneOverflow:0}{(MilestoneRoom < 18 || MilestoneOverflow > 0 ? " BROKEN" : "")}");
            CloseModal();
            yield return Shot(prefix + "calendar-claimed");
        }

        // Painted frames drawn away from their rects since the last shot (Skin.Snap; L178). A frame more than 1 px off is
        // BROKEN, and the matrix step of the smoke gate fails on it.
        // The counts are read in Shot, just before it resets them for the next screen (QA r3 N6: the line used to be printed
        // after the reset and read frames=0 forever). A menu screen whose painted skin is on but measured no frame at all is
        // BROKEN too: a green line has to prove something was measured (L180).
        static int _shotFrames, _shotDrifted; static float _shotDriftMax;
        static string FrameLine(string shot, bool mustMeasure = false) => $"SBFRAME {shot} frames={_shotFrames} drifted={_shotDrifted} maxPx={_shotDriftMax:0.0}{(_shotDrifted > 0 || (mustMeasure && Skin.On && Skin.Any && _shotFrames == 0) ? " BROKEN" : "")}";

        float[] _prevThumb, _prevWindow; string _prevThumbName;
        public const float ShotSameMax = 0.004f;   // mean grey difference under 0.4%: the same screen
        public const int ThumbW = 64, ThumbH = 36;
        // Pairs whose change is a dialog's text: compared on the dialog's own box, in both pictures. On the whole dimmed
        // screen the consent dialog's page change measured 0.39-0.53% on desktop, against the 0.4% line (builds 2493-2500);
        // in the box it is 2.9-3.2% on every matrix shape and the same page twice is 0.00% (L510).
        public static readonly string[] WindowPairs = { "matrix-consent-details" };
        static float[] Thumb(Texture2D t) => Thumb(t, 0, 0, t.width, t.height);
        // Point samples on a ThumbW x ThumbH grid over the pixel box (x0, y0, w, h), bottom-left origin like GetPixels32.
        static float[] Thumb(Texture2D t, int x0, int y0, int w, int h)
        {
            var px = t.GetPixels32(); var th = new float[ThumbW * ThumbH];
            for (int y = 0; y < ThumbH; y++)
                for (int x = 0; x < ThumbW; x++)
                {
                    var c = px[(y0 + y * h / ThumbH + h / ThumbH / 2) * t.width + x0 + x * w / ThumbW + w / ThumbW / 2];
                    th[y * ThumbW + x] = (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f) / 255f;
                }
            return th;
        }
        // The open dialog's box (App.ModalPx, screen pixels) in the captured picture's pixels, or null with no dialog open.
        float[] WindowThumb(Texture2D t)
        {
            if (!ModalOpen) return null;
            float k = t.width / (float)UnityEngine.Screen.width; var r = ModalPx;
            int x0 = Mathf.Clamp(Mathf.RoundToInt(r.xMin * k), 0, t.width - 1), y0 = Mathf.Clamp(Mathf.RoundToInt(r.yMin * k), 0, t.height - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(r.xMax * k), x0 + 1, t.width), y1 = Mathf.Clamp(Mathf.RoundToInt(r.yMax * k), y0 + 1, t.height);
            return x1 - x0 < ThumbW || y1 - y0 < ThumbH ? null : Thumb(t, x0, y0, x1 - x0, y1 - y0);
        }
        static float ThumbDiff(float[] a, float[] b) { float s = 0; for (int i = 0; i < a.Length; i++) s += Mathf.Abs(a[i] - b[i]); return s / a.Length; }

        IEnumerator Shot(string name, int superSize = 1)
        {
            EnsureBudgetSampler(); MarkShotSetup();   // L412 round 8: the budget window starts after this setup frame plus one
            yield return new WaitForSecondsRealtime(0.8f);
            yield return BudgetSettle();   // round 10: at least BudgetMinClean clean samples
            yield return new WaitForEndOfFrame();
            _shotFrames = Skin.FramesDrawn; _shotDrifted = Skin.FramesDrifted; _shotDriftMax = Skin.FrameDriftMax;
            if (_shotDrifted > 0) ShotLog(FrameLine(name));
            Skin.ResetFrameCheck();
            MarkOffscreen(); var tex = superSize > 1 ? ScreenCapture.CaptureScreenshotAsTexture(superSize) : ScreenCapture.CaptureScreenshotAsTexture();
            bool seamShot = false;
            try
            {
                // Two matrix shots in a row that look the same mean a tour step didn't change the screen (SBSHOTDIFF ... SAME
                // fails the matrix step). Compared on a small grey thumbnail, so the idling 3D scene behind the menus doesn't count.
                if (name.StartsWith("matrix-"))
                {
                    var th = Thumb(tex); var win = WindowThumb(tex);
                    if (_prevThumb != null)
                    {
                        bool inWin = Array.IndexOf(WindowPairs, name) >= 0 && win != null && _prevWindow != null;
                        float d = inWin ? ThumbDiff(win, _prevWindow) : ThumbDiff(th, _prevThumb);
                        ShotLog($"SBSHOTDIFF {name} vs {_prevThumbName}{(inWin ? " window" : "")} {d * 100:0.00}%{(d < ShotSameMax ? " SAME" : "")}");
                    }
                    _prevThumb = th; _prevWindow = win; _prevThumbName = name;
                }
                if ((name.StartsWith("scene-") && !name.EndsWith("-reveal")) || name.StartsWith("lowtier-battle") || name.StartsWith("floor-day-"))
                    seamShot = true;
                _shotCount++;
                var path = Path.Combine(_shotDir, $"{_shotCount:00}-{name}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                ShotLog("saved " + path);
            }
            finally { Destroy(tex); }
            if (seamShot)
            {
                yield return FloorSeam(name);   // after the save: exact A / A / B pictures of one frame (L435)
                // then two normal frames before any caller measures (SBBUDGET, SBPLATES, SBLAYOUT...): the units' isVisible and
                // the render counters come back from a fully visible frame, not from the hidden-unit floor renders (L443)
                yield return null; yield return null; yield return new WaitForEndOfFrame();
            }
        }
    }
}
