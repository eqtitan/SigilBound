// App shell: starts itself when you press Play in any scene, owns the save,
// routes between screens, and shows your heroes standing in the 3D arena behind the menus.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Bootstrap
    {
        // Runs automatically after the first scene loads; no scene setup required.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (UnityEngine.Object.FindAnyObjectByType<App>() != null) return;
            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.gameObject.SetActive(false);
            var go = new GameObject("Sigilbound");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<App>();
        }
    }

    public enum ScreenId { Intro, Home, Campaign, Prep, Heroes, Hero, Equip, Summon, Titan, Battle, Friends, FriendProfile, Chat, Blocked, Trials, Dungeon, ArenaPvp, Achievements, Modes, Orchard, Calendar, Renown, Quests, Hunt, Market, Events }

    public sealed partial class App : MonoBehaviour
    {
        public const string SaveKey = SaveStore.MainKey;
        public Game G;
        public Arena Arena;
        public ScreenId Screen = ScreenId.Home;
        public BattleController Battle;

        // screen state
        bool _scrollToOpen;   // the portrait campaign list scrolls its open chapter into view once (screenshot tours)
        int _heroUid; GameData.Slot _slot; Dictionary<int, int> _gearOrder; int _chapterOpen = -1; int _prepStage = -1; bool _prepTitan, _prepPractice; ScreenId _prepBack;
        Vector2 _scroll; // the hero-list sort (_sort) is saved: RosterUi.cs
        readonly List<CharacterView> _lineup = new List<CharacterView>();
        List<string> _shotLineup; bool _shotNoUi; // screenshot mode: a chosen lineup, menus hidden (ShotsMode gallery)
        string _lineupKey = "";

        // modal + toasts
        string _modalTitle; Action<Rect> _modalBody; float _modalHeight = 260, _modalMaxW = ModalW; bool _modalClosable;
        // Modals keep a readable width on wide screens (UX review #10: they stretched to about 1040 units);
        // the results screens get more room for their hero columns. The width comes from the safe screen, not
        // from the screen behind (UI/UX consistency review #7: the same dialog was 560 over Home, 358 over Heroes).
        public const float ModalW = UiLayout.ModalW, WideModalW = UiLayout.WideModalW;
        float _modalClosedAt = -10f;
        readonly List<(string text, float until, float born)> _toasts = new List<(string, float, float)>();

        void Awake()
        {
            // Landscape on phones, either way round (the owner chose landscape for phone and PC).
            UnityEngine.Screen.autorotateToPortrait = false;
            UnityEngine.Screen.autorotateToPortraitUpsideDown = false;
            UnityEngine.Screen.autorotateToLandscapeLeft = true;
            UnityEngine.Screen.autorotateToLandscapeRight = true;
            UnityEngine.Screen.orientation = ScreenOrientation.AutoRotation;
            UnityEngine.Screen.sleepTimeout = SleepTimeout.SystemSetting; // kept awake only in battle (UpdatePower)
            Game.DefaultUptime = DeviceUptime.Read; // the login calendar's elapsed-time guard (Core/LoginGuard.cs)
            G = new Game(Load());
            G.EnsureDaily();
#if !SB_STORE
            ApplyLaunchEarly();   // the Developer tools lock, then the -sbDev... flags if it is open (App.Launch.cs)
#endif
            MigrateRetentionNow();
            Arena = Arena.Create();
            // Frame-rate cap (60, or 30 to run cooler) and graphics tier mapped to URP settings.
            Quality.Create(gameObject, G.S.settings.quality, Quality.SavedFpsMode(G.S.settings.fpsCap)).Sun = Arena.Sun;
            Background.Apply(); // desktop: keep running when the window loses focus (Settings)
            Quality.Busy = () => Battle != null && Battle.InProgress; // Auto holds tier changes until the battle ends
            Quality.ReplayCapped = () => Screen == ScreenId.Battle && Battle != null && Battle.Replaying; // auto-replay and Auto Climb run at 30 fps
            Quality.I.Apply();
            Quality.Notice = Toast; // thermal fallback messages
            Motion.Prepare();       // the summon reveal's shapes, on another thread
            Access.Warm();          // Settings > Accessibility (device preferences)
            Lang.Warm();            // the language: English until translations ship (Core/Loc.cs)
            Vfx.ShakeSetting = () => Access.Shake; // Settings > Accessibility: Screen shake, off with Reduce motion
            PerfOverlay.Sync();     // debug FPS / draw-call overlay, if turned on in Settings
            Vfx.Create(Arena.Cam);
            SkillFx.Create(Arena.Cam).SetTier(Quality.I.Tier); // vfx.mjs-style skill effects
            PostFx.Init(Arena.Cam); PostFx.SetTier(Quality.I.Tier);
            Sound.Create(this);
            Battle = gameObject.AddComponent<BattleController>();
            PerfLog.BattleRunning = () => Battle != null && Screen == ScreenId.Battle && Battle.InProgress; // no unload mid-fight (step 149)
            Battle.App = this;
#if !SB_STORE
            Online = gameObject.AddComponent<Online>(); // Friends and chat (not in Play Store builds for v1)
            Online.App = this;
#endif
            Screen = G.S.started ? ScreenId.Home : ScreenId.Intro;
            _firstLaunch = !G.S.started; // no save yet: What's New waits for the next update (PopupQueue)
            if (_firstLaunch) MarkChangelogSeen();
            Tips.Seed(G); // existing players skip beginner tips for things they've done
            Arena.Build(Math.Min(GameData.Chapters.Length - 1, G.S.cleared / GameData.StagesPerChapter), false);
            Arena.FrameMenu();
            StartShotsIfAsked(); // -sbShots=DIR: screenshot tour (ShotsMode.cs)
#if !SB_STORE
            ApplyLaunchLate();
#endif
            PreloadModels();
            ShowLoadProblem();
            // Play telemetry (TelemetryHooks.cs): records only with the tester's Play log switch on; nothing is sent.
            TelemetryHooks.CurrentScreen = () => Screen.ToString();
            TelemetryHooks.SessionStart(_firstLaunch);
        }

        // Starts loading the high-detail models the player will see first (the menu lineup: the team, or
        // the starters on a new game) and today's Titan, so they appear as themselves instead of the
        // block stand-ins swapping over (owner report 2026-11-26).
        void PreloadModels()
        {
            var want = new List<(string, Element, bool, bool)>();
            foreach (var h in G.Team) { var d = GameData.Hero(h.id); if (d != null) want.Add((d.Id, d.Element, false, false)); }
            if (!G.S.started) foreach (var id in GameData.Starters) { var d = GameData.Hero(id); if (d != null) want.Add((d.Id, d.Element, false, false)); }
            want.Add(("titan", GameData.TitanElement(G.Now()), true, false));
            HeroModels.Preload(want);
        }

        // ---------- save ----------
        // Stored in the web game's JSON layout (SaveCodec), so save codes move between the two.
        // SaveStore (Core) owns the safety rules: an unreadable save is kept as a copy and never
        // overwritten, the previous save is kept as a backup, and nothing is written while a failed
        // load is unresolved (QA review 2026-11-27, P0-1).
        sealed class PrefsStorage : ISaveStorage
        {
            public string Get(string key) => PlayerPrefs.GetString(key, "");
            public void Set(string key, string value) => PlayerPrefs.SetString(key, value);
            public void Flush() => PlayerPrefs.Save();
        }
        public SaveStore Store;
        SaveData Load()
        {
            Store = new SaveStore(new PrefsStorage());
            var s = Store.Load(DateTime.Now);
            if (Store.State == SaveLoadState.FromBackup || Store.State == SaveLoadState.Failed)
                Debug.LogWarning($"Sigilbound: save unreadable ({Store.Error}), kept as {Store.CorruptKey}; state {Store.State}");
            return s;
        }
        public void Save()
        {
            if (NoSave) return; // screenshot mode (ShotsMode.cs) never touches the real save
            if (Store == null || !Store.CanWrite) return; // failed load: never overwrite the real save
            G.S.gameVersion = Application.version;
            Store.Write(G.S);
        }

        // After a failed load: explain, and let the player load a save code or start over on purpose.
        void ShowLoadProblem()
        {
            if (Store == null || NoSave) return;
            if (Store.State == SaveLoadState.FromBackup)
            {
                Modal("Save restored from backup", 230, b =>
                {
                    Ui.Text(new Rect(b.x, b.y, b.width, b.height - 56), "Your save couldn't be read, so the backup from just before your last save was loaded. A copy of the damaged save is kept on this device.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                    if (Ui.ButtonRow(new Rect(b.x, b.yMax - Mathf.Max(44, Ui.Tap), b.width, Mathf.Max(44, Ui.Tap)), new[] { ("OK", UiRole.Primary, true) }) == 0) CloseModal();
                });
                return;
            }
            if (Store.State != SaveLoadState.Failed) return;
            Modal("Your save couldn't be read", 330, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 150), "Your progress is kept safe on this device and nothing will be saved over it.\n\nIf you have a save code, load it in Settings. Or copy the damaged save to send with a bug report. Starting a new game keeps the damaged copy too.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                float bw = (b.width - 10) / 2, t = Mathf.Max(44, Ui.Tap);
                if (Ui.Button(new Rect(b.x, b.yMax - 2 * t - 6, bw, t), "Load a save code", Ui.Kind.Secondary)) OpenSettings();
                if (Ui.Button(new Rect(b.x + bw + 10, b.yMax - 2 * t - 6, bw, t), "Copy damaged save", Ui.Kind.Secondary)) { GUIUtility.systemCopyBuffer = Store.CorruptText; Toast("Copied"); }
                if (Ui.Button(new Rect(b.x, b.yMax - t, b.width, t), "Start a new game", Ui.Kind.Danger)) { Store.AcceptFresh(); CloseModal(); }
            });
        }

        // Replace this device's progress with a save code from the web game (or another device).
        public bool ImportSaveCode(string code)
        {
            var s = SaveCodec.FromCode(code);
            if (s == null) return false;
            UseSave(s);
            return true;
        }
        void UseSave(SaveData s)
        {
            Store?.AcceptFresh(); // the player chose this save over the unreadable one
            G = new Game(s);
            G.EnsureDaily();
            MigrateRetentionNow();
            _undo = null; _rp = RosterPanel.None; // a pending release undo belongs to the old save
            Save();
            _lineupKey = "";
            Quality.I?.Set(G.S.settings.quality, Quality.SavedFpsMode(G.S.settings.fpsCap));
            Screen = G.S.started ? ScreenId.Home : ScreenId.Intro;
        }
        public string ExportSaveCode() { Save(); return SaveCodec.ToCode(G.S); }
        void OnApplicationPause(bool paused) { if (paused) Save(); TelemetryHooks.Pause(paused); }
        void OnApplicationFocus(bool focused) => Background.OnFocus(focused);
        void OnApplicationQuit() { Save(); TelemetryHooks.Quit(); }

        const float ToastLife = 2.4f;
        // A message of the same kind takes the old one's place (UiLayout.ToastKind) and does not slide in again: training a hero
        // five times piled five bars up over the buttons (playthrough 2026-12-26).
        public void Toast(string text)
        {
            float now = Time.unscaledTime, born = now;
            string kind = UiLayout.ToastKind(text);
            int old = _toasts.FindIndex(t => t.until > now && UiLayout.ToastKind(t.text) == kind);
            if (old >= 0) { born = _toasts[old].born; _toasts.RemoveAt(old); }
            _toasts.Add((text, now + ToastLife, born));
        }

        // A reward (owner, build 715 review): a small banner just under the currency bar for RewardSecs, never over the
        // buttons (the bottom toast sat on How to play and Continue), coins flying from the tapped button to the gold chip,
        // and the gold amount counting up as they land. from: the tapped button, in the caller's GUI space (it may be
        // inside a scroll view; converted here).
        public const float RewardSecs = 3f, CoinFly = 0.65f, CountUp = 0.7f;
        readonly List<(string text, float until)> _rewards = new List<(string, float)>();
        readonly List<(Vector2 from, float t0)> _coins = new List<(Vector2, float)>();
        public float TopBarBottom => _topBarBottom;   // the tutorial keeps its card under the bar
        float _topBarBottom = 52, _goldFrom = -1, _goldAt;
        Rect _goldChip;
        public void RewardToast(string text, Reward rw, Rect from)
        {
            _rewards.Add((text, Time.unscaledTime + RewardSecs));
            if (rw == null || rw.Gold <= 0) return;
            var p = GUIUtility.GUIToScreenPoint(from.center);
            Vector2 u = GUI.matrix.inverse.MultiplyPoint3x4(new Vector3(p.x, p.y, 0));   // screen to Ui units (outside any clip)
            float now = Time.unscaledTime;
            for (int i = 0; i < CoinCount; i++) _coins.Add((u, now + i * 0.05f));
            _goldFrom = Mathf.Max(0, G.S.gold - rw.Gold); _goldAt = now + CoinFly;
        }
        public const int CoinCount = 8;
        // The gold chip's amount while coins are landing: from the old amount up to the new one over CountUp.
        long GoldShown()
        {
            if (_goldFrom < 0) return G.S.gold;
            float k = (Time.unscaledTime - _goldAt) / CountUp;
            if (k >= 1) { _goldFrom = -1; return G.S.gold; }
            return k <= 0 ? (long)_goldFrom : (long)Mathf.Lerp(_goldFrom, G.S.gold, k);
        }
        void DrawRewards(Rect safe)
        {
            float now = Time.unscaledTime;
            _rewards.RemoveAll(t => t.until < now);
            float y = _topBarBottom + 6;
            for (int i = _rewards.Count - 1; i >= 0; i--)
            {
                float tw = Mathf.Min(UiLayout.ToastWidth(safe.width), 420), left = _rewards[i].until - now;
                var r = new Rect(safe.center.x - tw / 2, y, tw, 30);
                var keep = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(left / 0.3f) * Mathf.Clamp01((RewardSecs - left) / 0.15f));
                Ui.Panel(r, new Color(0.08f, 0.06f, 0.03f, 0.92f), Palette.Gold, 9);
                Icons.Draw(new Rect(r.x + 10, r.center.y - 8, 16, 16), Icon.Check, Palette.Good);
                Ui.Text(new Rect(r.x + 30, r.y, r.width - 40, r.height), _rewards[i].text, 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                GUI.color = keep;
                y += 34;
            }
            if (_goldChip.width <= 0) { _coins.Clear(); return; }
            var to = new Vector2(_goldChip.x + 15, _goldChip.center.y);
            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                float k = (now - _coins[i].t0) / CoinFly;
                if (k >= 1) { _coins.RemoveAt(i); continue; }
                if (k < 0) continue;
                float e = k * k * (3 - 2 * k), lift = Mathf.Sin(k * Mathf.PI) * 60;   // eased, on an arc
                var p = Vector2.Lerp(_coins[i].from, to, e) + new Vector2(((i % 3) - 1) * 14 * (1 - k), -lift);
                float s = Mathf.Lerp(18, 13, k);
                Icons.Currency(new Rect(p.x - s / 2, p.y - s / 2, s, s), Icons.Cur.Gold);
            }
        }
        public void Modal(string title, float height, Action<Rect> body, float maxWidth = ModalW) { SoftKeyboard.Close(); _reveal = null; if (_modalBody == null && _modalClosedAt < Time.unscaledTime) _modalT0 = Motion.Now; _modalTitle = title; _modalHeight = height; _modalBody = body; _modalMaxW = maxWidth; _modalClosable = _modalBare = false; ModalSerial++; }
        // A modal with no frame and no dimming: its body draws the whole page itself (the end of a fight). It blocks the screen behind
        // it, and Back and the tours see it, like any other modal.
        public void BareModal(Action<Rect> body) { Modal(null, Ui.H, body); _modalBare = true; }
        bool _modalBare;
        public bool ModalBare => _modalBare && ModalOpen;
        // An information modal (tips, help, the status legend, What's New): a 48 dp close X in its corner and a tap
        // outside closes it too. Confirms and results stay plain Modals (they need an answer). Design rule 6.
        public void InfoModal(string title, float height, Action<Rect> body, float maxWidth = ModalW) { Modal(title, height, body, maxWidth); _modalClosable = true; }
        // The one footer for an info modal: a single Primary button across the bottom.
        public bool ModalFooter(Rect b, string label = "Got it") { float t = Mathf.Max(44, Ui.Tap); return Ui.Button(new Rect(b.x, b.yMax - t, b.width, t), label, Ui.Kind.Primary); }
        public int ModalSerial { get; private set; } // counts modals opened: Auto Climb notices one that isn't its results screen
        public void CloseModal() { SoftKeyboard.Close(); if (_modalBody != null) _modalClosedAt = Time.unscaledTime; _modalBody = null; _modalTitle = null; }
        public bool ModalOpen => _modalBody != null;
        // The open dialog's box in screen pixels, bottom-left origin like a captured screenshot's pixels; set where it is drawn.
        public Rect ModalPx { get; private set; }
        static Rect BoxPx(Rect r)
        {
            Vector3 a = GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMin, r.yMin, 0)), b = GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax, r.yMax, 0));
            return Rect.MinMaxRect(a.x, UnityEngine.Screen.height - b.y, b.x, UnityEngine.Screen.height - a.y);
        }

        // Where a screen with more than one way in was opened from (UI/UX consistency review #10: Back from the Titan,
        // dungeons or arena always went to Trials, even when they were opened from the Battle tab).
        readonly Dictionary<ScreenId, ScreenId> _cameFrom = new Dictionary<ScreenId, ScreenId>();
        static bool TabRoot(ScreenId s) => s == ScreenId.Home || s == ScreenId.Modes || s == ScreenId.Heroes || s == ScreenId.Summon || s == ScreenId.Trials || s == ScreenId.Friends;
        static bool ManyWaysIn(ScreenId s) => s == ScreenId.Titan || s == ScreenId.Dungeon || s == ScreenId.ArenaPvp || s == ScreenId.Campaign || s == ScreenId.Achievements || s == ScreenId.Quests || s == ScreenId.Renown || s == ScreenId.Hunt || s == ScreenId.Events; // Events: Modes; Hunt: Modes or a login claim; Renown: the top bar chip, on any screen
        ScreenId CameFrom(ScreenId s, ScreenId otherwise) => _cameFrom.TryGetValue(s, out var f) ? f : otherwise;

        public void Go(ScreenId s)
        {
#if SB_STORE
            if (FriendsScreen(s)) s = ScreenId.Home; // no Friends screens in Play Store builds (v1)
#endif
            if (s != Screen && ManyWaysIn(s) && TabRoot(Screen)) _cameFrom[s] = Screen;
            if (s != Screen) { PerfLog.ScreenChanged(); HeroModels.TrimSoon(); var feat = TelemetryHooks.FeatureOf(s); if (feat != null) TelemetryHooks.Feature(feat); } // let go of hero models the new screen doesn't show
            Screen = s; _scroll = Vector2.zero; CloseModal();
            _rp = RosterPanel.None; // a roster panel closes when you go anywhere (RosterUi.cs)
            _gearPick = 0; _gearOrder = null;      // the gear page sorts afresh each time it opens
        }

        void Update()
        {
            Motion.Tick(); PageCheck(); RevealTick();   // menu motion (Motion.cs)
            LivingArt.Tick();
            Scroller.Tick();
            TelemetryHooks.Tick();
            if (Input.GetKeyDown(KeyCode.Escape)) Back(); // Android back button
            if (Screen != ScreenId.Battle) UpdateLineup();
            if (Arena != null) Arena.MenuShift = Screen == ScreenId.Home && Ui.Landscape && !_shotNoUi && _shotLineup == null ? _homeShiftX : 0f;
            UpdateTeamCamera(); if (Arena != null && Arena.TeamView.HasValue) Arena.MenuShift = 0f;   // Home: the team camera (App.TeamCamera.cs)
            if ((Screen == ScreenId.Hero || GearStage || RankStage || TitanStage) && !ModalOpen) UpdateHeroViewer();
            CheckPopups();
#if !SB_STORE
            ReadFingers();
            UpdateDebugMenu();       // F2 or four fingers, only once unlocked: the Admin menu (App.DebugMenu.cs)
            UpdateQuickFeedback();   // tester builds: F1 or three fingers held = feedback with the screen as it is (App.QuickFeedback.cs)
#endif
            UpdatePower();
        }

        // Battery and heat (owner decision 2026-11-27, performance review #2): the screen may sleep in menus
        // and stays awake only in battle (auto-replay included); the arena isn't drawn behind a menu that
        // covers the whole screen with an opaque painting (the title screen and every page with a MenuBackdrop).
        void UpdatePower()
        {
            var sleep = Screen == ScreenId.Battle ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (UnityEngine.Screen.sleepTimeout != sleep) UnityEngine.Screen.sleepTimeout = sleep;
            bool covered = !_shotNoUi && ((Screen == ScreenId.Intro && Skin.Tex("bg_title") != null) || BackdropOf(Screen) != null);
            Arena?.SetCovered(covered && !(PageMoving && _pageFrom == null));   // coming from a 3D page it is seen until the painting has faded in
        }

        void Back()
        {
            if (Screen == ScreenId.Battle) { Battle.BackPressed(); return; }
            if (SkipReveal()) return;
            if (ModalOpen) { CloseModal(); return; }
            GoBack();
        }

        // Every Back button and the Android back key: the screen the player came from.
        public void GoBack()
        {
            if (RosterBack()) return; // Release Heroes / Rank Up panels step back inside the Heroes screen
            _pageBack = true;   // it slides in from the left
            switch (Screen)
            {
                case ScreenId.Titan: case ScreenId.Dungeon: case ScreenId.ArenaPvp: Go(CameFrom(Screen, ScreenId.Trials)); break;
                case ScreenId.Achievements: case ScreenId.Quests: case ScreenId.Renown: case ScreenId.Campaign: Go(CameFrom(Screen, ScreenId.Home)); break;
                case ScreenId.Hero: Go(ScreenId.Heroes); break;
                case ScreenId.Orchard: Go(ScreenId.Campaign); break;
                case ScreenId.Hunt: Go(CameFrom(Screen, ScreenId.Events)); break;
                case ScreenId.Events: Go(CameFrom(Screen, ScreenId.Modes)); break;
                case ScreenId.Equip: Go(ScreenId.Hero); break;
                case ScreenId.Prep: Go(_prepBack); break;
                case ScreenId.FriendProfile: case ScreenId.Blocked: Go(ScreenId.Friends); break;
                case ScreenId.Chat: Go(ScreenId.FriendProfile); break;
                case ScreenId.Home: case ScreenId.Intro: Application.Quit(); break;
                default: Go(ScreenId.Home); break;
            }
        }

        // ---------- pop-ups, one at a time (QA review #8: Core/PopupQueue.cs) ----------
        // What's New, the Act II intro, first-time tips (modes.js checkTips) and the update banner all ask the
        // queue, so only one shows, in order, and never over the tutorial's coach panel.
        float _tipAt; bool _firstLaunch, _bannerOk;
        public bool UpdateBannerAllowed => _bannerOk; // Updater.cs draws its banner only when this is true
        void CheckPopups()
        {
            if (Time.unscaledTime < _tipAt || PhoneCheckRunning) return; // no pop-ups over the phone check
            _tipAt = Time.unscaledTime + 0.35f;
            bool battleScreen = Screen == ScreenId.Battle, inBattle = battleScreen && Battle.InProgress;
            // The tutorial already walks a new player through Home and the battle screen.
            if (Tutorial.Step >= 6) Tips.MarkShown(G, "welcome");
            if (Tutorial.Step >= 8) Tips.MarkShown(G, "battle");
#if !SB_STORE
            // Testers' thank-you (owner decision 2026-11-29): Hell's Puzzle, granted once to every save in the tester build
            // (GitHub APK, Windows); the Play Store build (SB_STORE) doesn't compile this (StoreBuildTests).
            if (!NoSave && G.S.started && G.GrantTesterGift()) { Save(); Debug.Log("SBPUZZLE granted (tester build)"); }
#endif
            // Owner decision tomes-backpay: Act I boss Tomes for bosses beaten before the reward existed, once, with a toast.
            if (!NoSave && G.S.started && !G.S.bossTomesBackpaid) { int bt = G.BackpayBossTomes(); Save(); if (bt > 0) Toast(Game.BackpayToast(bt)); }
            var ctx = new PopupContext
            {
                ModalOpen = ModalOpen, TutorialBlocking = Tutorial.Blocking, FirstLaunch = _firstLaunch,
                InBattle = battleScreen, OnHome = Screen == ScreenId.Home, OnMap = Screen == ScreenId.Campaign,
                GiftPending = !NoSave && G.S.puzzleOwned && !G.S.puzzleThanked,
                WhatsNewPending = WhatsNewPending(), Act2Pending = Act2IntroPending(),
                TipPending = (!battleScreen || inBattle) && Tips.Peek(G, Screen == ScreenId.Home, inBattle) != null,
                UpdateAvailable = Updater.LatestBuild > 0,
                SkyAskPending = SkySun.AskPending(G.S.cleared),
                CalendarPending = !NoSave && G.S.started && PopupQueue.CalendarDue(G.LoginAvailable, CalendarAutoDay, G.Today),
                ConsentPending = !NoSave && TelemetryHooks.ShouldAskConsent,
                SinceClose = Time.unscaledTime - _modalClosedAt,
            };
            var next = PopupQueue.Next(ctx);
            _bannerOk = next == Popup.UpdateBanner;
            switch (next)
            {
                case Popup.Gift: ShowPuzzleThanks(); break;
                case Popup.WhatsNew: ShowWhatsNewOnce(); break;
                case Popup.Calendar: CalendarAutoDay = G.Today; OpenCalendar(); break; // first launch of the day (RETENTION.md 6.2)
                case Popup.Act2Intro: ShowAct2Intro(); break;
                case Popup.SkyAsk: ShowSkyAsk(); break;
                case Popup.Consent: ShowConsent(); break;
                case Popup.Tip:
                    var tip = Tips.Next(G, Screen == ScreenId.Home, inBattle);
                    if (tip == null) break;
                    Save();
                    if (inBattle) Battle.WaitForTip();   // Auto fought on behind the tip: turns the player never saw
                    // Height from the text (the tip box was about half empty: UI/UX review #18).
                    // (estimated here: this runs in Update, outside OnGUI, where text can't be measured)
                    int lines = Mathf.CeilToInt(tip.Body.Length * 6.8f * Ui.TextGrow / (ModalW - 32)) + tip.Body.Split('\n').Length;
                    float tipH = 56 + 16 + Mathf.Max(60, lines * 18f) + 12 + Mathf.Max(44, Ui.Tap);
                    InfoModal(tip.Title, Mathf.Min(tipH, 340), b =>
                    {
                        Ui.Text(new Rect(b.x, b.y, b.width, b.height - Mathf.Max(44, Ui.Tap) - 8), tip.Body, 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                        if (ModalFooter(b)) CloseModal();
                    });
                    break;
            }
        }

        // The one-time sky question (Client/SkySun): says why before the system's location prompt; "Not now" keeps the
        // time zone estimate, and Settings > Sky > Use my location asks again later.
        void ShowSkyAsk()
        {
            SkySun.MarkAsked();
            Modal("The real sun", 250, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, b.height - Tap - 12), SkySun.Why + "\n\n" + SkySun.Stays + " Without it, your time zone places the sun.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                float w = (b.width - 8) / 2, by = b.yMax - Tap;
                if (Ui.Button(new Rect(b.x, by, w, Tap), "Not now", Ui.Kind.Secondary, 13)) { CloseModal(); Toast("Using your time zone for the sun"); }
                if (Ui.Button(new Rect(b.x + w + 8, by, w, Tap), "Allow", Ui.Kind.Primary, 13))
                {
                    CloseModal();
                    StartCoroutine(SkySun.RequestLocation(msg => { if (Screen != ScreenId.Battle) Arena.Build(Mathf.Min(GameData.Chapters.Length - 1, G.S.cleared / GameData.StagesPerChapter), false); Toast(msg); }));
                }
            });
        }

        // The testers' thank-you (PopupQueue Gift): shown once; the puzzle then waits in the relic slot of any hero screen.
        void ShowPuzzleThanks()
        {
            G.S.puzzleThanked = true; Save();
            Debug.Log("SBPUZZLE thank-you shown");
            InfoModal(Relics.ThanksTitle, 300, b =>
            {
                float t = Mathf.Max(44, Ui.Tap);
                Ui.Heading(new Rect(b.x, b.y, b.width, 30), "Thank you for testing: " + Relics.PuzzleName, 18, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(b.x, b.y + 36, b.width, b.height - 36 - t - 10),
                    $"A small gift for helping us test Sigilbound. {Relics.PuzzleBlurb}\n\nOne per account. Give it to any hero from their hero screen.\n\n{Ui.ColorTag("\u201c" + Relics.PuzzleLine + "\u201d", HellsPuzzle.Ember)}",
                    13, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (ModalFooter(b, "Thank you")) CloseModal();
            });
        }

        // ---------- 3D lineup behind the menus ----------
        // Menu lineup x: 1.4 m per gap for normal heroes, more next to wide ones (Creatures.LineupXs).
        static float LineupX(List<string> ids, int i) => ids.Count <= 1 ? 0 : (float)Creatures.LineupXs(ids)[i];

        void UpdateLineup()
        {
            List<(HeroDef def, Element el)> want;
            List<GearLook> gear = null; // equipped gear on our own heroes (helm, chest, boots, weapon)
            List<bool> puzzle = null;   // which of them holds Hell's Puzzle (HellsPuzzle.cs hangs it on the hip)
            float scale = 1f; bool single = false;
            switch (Screen)
            {
                case ScreenId.Hero: case ScreenId.Equip: case ScreenId.Heroes when RankHero:
                    var h = G.HeroByUid(RankHero ? _rankUid : _heroUid);
                    want = h == null ? new List<(HeroDef, Element)>() : new List<(HeroDef, Element)> { (GameData.Hero(h.id), GameData.Hero(h.id).Element) };
                    gear = new List<GearLook> { G.GearLookOf(h) };
                    puzzle = new List<bool> { G.HoldsPuzzle(h) };
                    scale = HeroViewScale; single = true; break;
#if !SB_STORE
                case ScreenId.FriendProfile:
                    var fr = Online.Friend(_friendId);
                    want = fr?.profile?.heroes == null ? new List<(HeroDef, Element)>()
                        : fr.profile.heroes.Where(x => GameData.Hero(x.id) != null).Take(4).Select(x => (GameData.Hero(x.id), GameData.Hero(x.id).Element)).ToList();
                    break;
#endif
                // Long list screens with cards edge to edge: no team behind them (it showed through the gaps between the cards
                // and the dungeon's pinned header: stage 12 art gate).
                case ScreenId.Titan when TitanStage:   // the Titan itself (TitanPage.cs)
                    want = new List<(HeroDef, Element)> { (GameData.Titan, GameData.TitanElement(G.Now())) }; single = true; break;
                case ScreenId.Dungeon: case ScreenId.Orchard:
                case ScreenId.Chat: case ScreenId.Blocked:
                    want = new List<(HeroDef, Element)>(); break;
                case ScreenId.Intro:
                    want = GameData.Starters.Select(id => (GameData.Hero(id), GameData.Hero(id).Element)).ToList(); break;
                default:
                    want = G.Team.Select(x => (GameData.Hero(x.id), GameData.Hero(x.id).Element)).ToList();
                    gear = G.Team.Select(x => G.GearLookOf(x)).ToList();
                    puzzle = G.Team.Select(G.HoldsPuzzle).ToList(); break;
            }
            if (_shotLineup != null)
            {
                want = _shotLineup.Select(id => (GameData.Hero(id), GameData.Hero(id).Element)).ToList();
                gear = null; puzzle = null; scale = 1f; single = false;
            }
            GearLook GearAt(int i) => gear != null && i < gear.Count ? gear[i] : null;
            bool PuzzleAt(int i) => puzzle != null && i < puzzle.Count && puzzle[i];
            string key = string.Join(",", want.Select((w, i) => w.def.Id + ":" + (GearAt(i)?.Key ?? "-") + (PuzzleAt(i) ? "+pz" : ""))) + (single ? "!" : "");
            bool team = TeamScreen && !single;   // Home: the closer staggered group (App.TeamCamera.cs)
            if (team) key += "#team" + Screen;
            bool prep = PrepStage && !single; if (prep) key += "#prep";   // team setup: four places in a row (TeamPage.cs)
            // an empty line-up has the key "", the same as a reset key: heroes still standing must go all the same (L498)
            if (_lineupStay && (!GearStage || _lineup.Count != 1 || !_lineup[0] || !_lineup[0].AwaitingModel)) { Destroy(_lineupStay.gameObject); _lineupStay = null; }
            if (key == _lineupKey && (want.Count > 0 || _lineup.Count == 0)) return;
            // The gear page: the hero as they stand waits until the one in the new gear has loaded, or every Equip blinked.
            if (GearStage && want.Count == 1 && _lineup.Count == 1 && _lineup[0] && !_lineup[0].AwaitingModel && _lineup[0].Unit?.Template?.Id == want[0].def.Id)
            { if (_lineupStay) Destroy(_lineupStay.gameObject); _lineupStay = _lineup[0]; _lineup.Clear(); }
            string One(int i) => want[i].def.Id + ":" + (GearAt(i)?.Key ?? "-") + (PuzzleAt(i) ? "+pz" : "");
            var kept = new CharacterView[want.Count];
            if (prep)   // who already stands there stays: a new pick or a removal never blinks the others
                for (int i = 0; i < want.Count; i++)
                {
                    int at = _lineup.FindIndex(v => v && v.LineupKey == One(i));
                    if (at >= 0) { kept[i] = _lineup[at]; _lineup.RemoveAt(at); }
                }
            ClearLineup();       // resets _lineupKey, so set the key after it (the other way round rebuilt
            _lineupKey = key;    // the menu heroes every frame, and their models never finished loading)
            for (int i = 0; i < want.Count; i++)
            {
                if (kept[i]) { _lineup.Add(kept[i]); continue; }
                var u = new Unit { Template = want[i].def, Name = want[i].def.Name, El = want[i].el, Ally = true, Key = "L" + i };
                var pos = single ? new Vector3(0, 0, 0.4f) : new Vector3(LineupX(want.Select(x => x.def.Id).ToList(), i), 0, 0.6f + (i % 2) * 0.5f);
                if (want.Count == 1 && !single) pos = new Vector3(0, 0, 0.6f);
                var toCam = Arena.Cam.transform.position - pos; toCam.y = 0;
                float size = scale;
                if (team && TownOn) { var (hx, hz) = Town.HeroSpot(i, want.Count); pos = new Vector3(hx, 0, hz); toCam = new Vector3(0, 0, -1); size = Town.HeroScale; }
                else if (team)
                {
                    pos = TeamPos(want.Select(x => x.def.Id).ToList(), i);
                    toCam = new Vector3(0, 0, -9f) - pos; toCam.y = 0;
                }
                if (prep) { pos = PrepSpot(i); toCam = new Vector3(0, 0, -9f) - pos; toCam.y = 0; }
                var v = CharacterView.Create(u, pos, Quaternion.LookRotation(toCam, Vector3.up).eulerAngles.y, size, GearAt(i));
                v.LineupKey = single ? null : One(i);   // the hero page's big one is never kept
                v.OnMenu = true;   // every menu hero is placed here; battles and review captures create their own views
                if (PuzzleAt(i)) HellsPuzzle.Attach(v);
                if (_lineupStay) v.transform.rotation = _lineupStay.transform.rotation;   // as the player turned them
                _lineup.Add(v);
            }
        }
        // Hero screen viewer: drag sideways on the hero to spin them, tap to see an attack.
        CharacterView _lineupStay;
        Vector2 _viewDown; bool _viewTouch, _viewSpin; float _viewDownT;
        void UpdateHeroViewer()
        {
            if (_lineup.Count != 1 || !_lineup[0]) return;
            var v = _lineup[0];
            v.FlourishTick();
            if (Input.GetMouseButtonDown(0))
            {
                // Only touches on the hero (screen box around the model) count.
                var c = Arena.Cam.WorldToScreenPoint(v.Center);
                Vector2 p = Input.mousePosition;
                _viewTouch = c.z > 0 && Mathf.Abs(p.x - c.x) < 110 * Ui.Scale && Mathf.Abs(p.y - c.y) < 150 * Ui.Scale;
                _viewSpin = false; _viewDown = p; _viewDownT = Time.unscaledTime;
            }
            if (!_viewTouch) return;
            if (Input.GetMouseButton(0))
            {
                Vector2 p = Input.mousePosition; float dx = p.x - _viewDown.x;
                if (!_viewSpin && Mathf.Abs(dx) > 12 * Ui.Scale / 2 && Mathf.Abs(dx) > Mathf.Abs(p.y - _viewDown.y)) _viewSpin = true;
                if (_viewSpin) { v.transform.Rotate(0, -(p.x - _viewDown.x) / Ui.Scale * 0.6f, 0, Space.World); _viewDown = p; }
            }
            if (Input.GetMouseButtonUp(0))
            {
                if (!_viewSpin && !Scroller.WasDragging && Time.unscaledTime - _viewDownT < 0.4f) { if (TitanStage) TitanShow(_titanMove); else v.Showcase(); }
                _viewTouch = false;
            }
        }

        public void ClearLineup()
        {
            foreach (var v in _lineup) if (v) Destroy(v.gameObject);
            _lineup.Clear(); _lineupKey = "";
        }

        // ---------- GUI ----------
        public static bool Running { get; private set; }
        void OnEnable() => Running = true;
        void OnDisable() => Running = false;

        // Everything the game draws, then the update banner last so it always sits on top (Updater.Overlay).
        void OnGUI()
        {
            if (_shotNoUi) return;
            Ui.OnHint ??= Toast;   // press-and-hold hints (Ui.Hint) show as a toast
            try { DrawGui(); }
            finally { GUI.enabled = true; GUI.matrix = Matrix4x4.identity; SoftKeyboard.EndFrame(); Motion.DrawTouch(); Updater.Overlay(); }
        }

        void DrawGui()
        {
            // Battle, the modes hub and (in landscape) Home, the map and team setup use the whole width; menus a column.
            PageCheck();
            bool wide = Screen == ScreenId.Battle || Screen == ScreenId.Modes || ((Screen == ScreenId.Campaign || Screen == ScreenId.Prep || Screen == ScreenId.Home || Screen == ScreenId.Calendar) && Ui.Landscape);
            if (Ui.Landscape && WidePage(Screen)) wide = true;   // full-width menu pages (MenuPages.cs)
            if (Screen == ScreenId.Friends && NewsShown) wide = true;   // release notes and what's next, side by side (NewsPage.cs)
            Ui.Begin(wide, !ModalOpen, wide && Screen != ScreenId.Battle);   // the battle's own HUD keeps clear of the camera hole itself
            Column(0, 0);
            GUI.enabled = !ModalOpen; // a modal blocks taps on the screen behind it
            if (Screen == ScreenId.Battle) { Battle.DrawHud(); Tutorial.DrawBattle(this); DrawModalAndToasts(); return; }
            var safe = Ui.Safe;
            float top = safe.y, bottom = safe.yMax;
            if (Screen == ScreenId.Intro) { DrawIntro(new Rect(0, top, Ui.W, bottom - top)); DrawModalAndToasts(); return; }

            // The campaign map's Normal/Hard and Act switches sit in a taller top bar (UX review #7).
            float barH = Screen == ScreenId.Campaign && Ui.Landscape ? Mathf.Max(44f, Ui.Tap + 8) : 44f;
            DrawTopBar(new Rect(0, top, Ui.W, barH));
            // Full-width screens keep their content inside the safe area (camera hole, rounded corners: UX review #6).
            float cx0 = wide ? Mathf.Max(0, safe.x) : 0, cx1 = wide ? Mathf.Min(Ui.W, safe.xMax) : Ui.W;
            var content = new Rect(cx0, top + barH, cx1 - cx0, bottom - top - barH - (TownNoNav ? 0 : 64));
            MenuBackdrop(content);
            PageIn();
            switch (Screen)
            {
                case ScreenId.Home: DrawHome(content); break;
                case ScreenId.Modes: DrawModes(content); break;
                case ScreenId.Campaign: if (Ui.Landscape) DrawWorldMap(content); else if (_hardTab && G.S.cleared > 0) DrawHardCampaign(content); else DrawCampaign(content); break;
                case ScreenId.Prep: if (Ui.Landscape) DrawPrepWide(content); else DrawPrep(content); break;
                case ScreenId.Heroes: if (_codex) DrawCodex(content); else DrawHeroes(content); break;
                case ScreenId.Achievements: DrawAchievements(content); break;
                case ScreenId.Quests: DrawQuests(content); break;
                case ScreenId.Orchard: DrawOrchard(content); break;
                case ScreenId.Calendar: DrawCalendar(content); break;
                case ScreenId.Renown: DrawRenown(content); break;
                case ScreenId.Hunt: DrawHunt(content); break;
                case ScreenId.Market: DrawMarket(content); break;
                case ScreenId.Events: DrawEvents(content); break;
                case ScreenId.Hero: DrawHero(content); break;
                case ScreenId.Equip: DrawEquip(content); break;
                case ScreenId.Summon: DrawSummon(content); break;
                case ScreenId.Titan: DrawTitan(content); break;
                case ScreenId.Trials: DrawTrials(content); break;
                case ScreenId.Dungeon: DrawDungeon(content); break;
                case ScreenId.ArenaPvp: DrawArenaPvp(content); break;
#if !SB_STORE
                case ScreenId.Friends: DrawFriends(content); break;
                case ScreenId.FriendProfile: DrawFriendProfile(content); break;
                case ScreenId.Chat: DrawChat(content); break;
                case ScreenId.Blocked: DrawBlocked(content); break;
#endif
            }
            PageOut();
            if (!TownNoNav) DrawNav(new Rect(0, bottom - 64, Ui.W, 64 + (Ui.H - bottom)));
            Tutorial.Draw(this, bottom - 64); // first-time guide (new saves only)
            DrawModalAndToasts();
        }

        // Shards spent (owner's screenshot plan, 2026-12-02): when a shard count drops (a summon), its chip flashes and the
        // spent amount drops out under it with the shard's picture, fading over SpentSecs. Display only.
        readonly Dictionary<string, long> _shardSeen = new Dictionary<string, long>();
        readonly Dictionary<string, (long n, float at)> _shardSpent = new Dictionary<string, (long, float)>();
        const float SpentSecs = 1.2f;
        void ShardsSpent(Rect chip, Icons.Cur cur, long amount, string key)
        {
            float now = Time.unscaledTime;
            if (_shardSeen.TryGetValue(key, out var was) && amount < was)
            {
                long more = _shardSpent.TryGetValue(key, out var sp) && now - sp.at < SpentSecs ? sp.n : 0;   // a quick second summon adds up
                _shardSpent[key] = (more + was - amount, now);
            }
            _shardSeen[key] = amount;
            if (!_shardSpent.TryGetValue(key, out var s) || Event.current.type != EventType.Repaint) return;
            float t = (now - s.at) / SpentSecs;
            if (t >= 1) { _shardSpent.Remove(key); return; }
            float a = 1 - t * t;
            Ui.Round(new Rect(chip.x - 2, chip.y - 2, chip.width + 4, chip.height + 4), new Color(0, 0, 0, 0), new Color(1f, 0.9f, 0.6f, 0.9f * (1 - t)), 15);
            float y = chip.yMax + 2 + 16 * Mathf.SmoothStep(0, 1, t);
            var keep = GUI.color; GUI.color = new Color(keep.r, keep.g, keep.b, keep.a * a);
            Icons.Currency(new Rect(chip.x + 6, y + 2, 14, 14), cur);
            Ui.Text(new Rect(chip.x + 22, y, Mathf.Max(40, chip.width), 18), "−" + Ui.Fmt(s.n), 12, new Color(Icons.CurColor(cur).r, Icons.CurColor(cur).g, Icons.CurColor(cur).b, a), FontStyle.Bold, TextAnchor.MiddleLeft);
            GUI.color = keep;
        }
        // The top bar's last layout (ShotsMode logs it as SBTOPBAR).
        public TopBarLayout TopBar { get; private set; }

        // Carved top bar with a gold rule: currencies and the settings button.
        void DrawTopBar(Rect r)
        {
            bool bare = TownBare;   // over the town: no bar and no chips, just the pictures and the amounts
            if (!bare) { GUI.DrawTexture(new Rect(Ui.Left, 0, Ui.FullW, r.yMax), Ui.GradientTex(Palette.Card, Palette.WellFocus, null, 2)); Ui.GoldRule(new Rect(Ui.Left, r.yMax - 1, Ui.FullW, 1)); }
            else { var was = GUI.color; GUI.color = new Color(1, 1, 1, was.a * 0.6f); GUI.DrawTexture(new Rect(Ui.Left, 0, Ui.FullW, r.yMax + 14), Ui.GradientTex(new Color(0.02f, 0.02f, 0.05f, 1f), new Color(0.02f, 0.02f, 0.05f, 0f), null, 2)); GUI.color = was; }
            // Contents inside the safe area, so the gold and the menu never sit under a camera hole or a rounded corner.
            var sc = Ui.SafeContent(8);
            float x = Ui.Landscape ? sc.x : Mathf.Max(8, sc.x);
            var bar = r;
            r = new Rect(r.x, r.y + (r.height - 44) / 2, r.width, 44); // chips stay centred when the bar is taller (the campaign map)
            // Currency chips: a drawn icon (Icons.cs) plus the amount. A tap (or press and hold) says what it is and where
            // more comes from (owner's choices, 2026-12-02: Worn, Mystic and Radiant differed by colour only).
            float chipsEnd = (Ui.Landscape ? sc.xMax : Mathf.Min(Ui.W - 8, sc.xMax)) - Mathf.Max(44, Ui.Tap) - 6;
            _topBarBottom = bar.yMax; _goldChip = default;
            // Gold counts up as reward coins land (RewardToast, GoldShown).
            // Owner decision "Fit all" (stage 13 gate): the level and every currency always fit on the row. Core/TopBarFit
            // condenses the chips (short amounts, smaller icons, tighter padding, never smaller text) until they do.
            bool lvChip = G.S.started;
            var curs = new[] { (Icons.Cur.Gold, GoldShown(), "gold"), (Icons.Cur.WornShard, (long)G.S.shardCommon, "worn"), (Icons.Cur.MysticShard, (long)G.S.shardMystic, "mystic"),
                               (Icons.Cur.RadiantShard, (long)G.S.shardRadiant, "radiant"), (Icons.Cur.Essence, (long)G.S.essence, "essence"), (Icons.Cur.Tome, (long)G.S.tomes, "tomes") };
            int n0 = lvChip ? 1 : 0;
            var full = new string[curs.Length + n0]; var shortT = new string[full.Length];
            if (lvChip) full[0] = shortT[0] = $"Lv {G.RenownLevel}";
            for (int i = 0; i < curs.Length; i++) { full[i + n0] = Ui.Fmt(curs[i].Item2); shortT[i + n0] = TopBarFit.Compact(curs[i].Item2); }
            var fit = TopBarFit.Layout(chipsEnd - x, full, shortT, Ui.MeasureText, lvChip);
            TopBar = fit;
            for (int i = 0; i < full.Length; i++)
            {
                float w = fit.Widths[i];
                if (x + w > chipsEnd + 0.5f) break;   // only past TopBarFit's last level (amounts no real save reaches)
                if (lvChip && i == 0) { RenownChip(x, r.y + 8, w, fit); x += w + fit.Gap; continue; }
                var (cur, amount, key) = curs[i - n0];
                string text = fit.Texts[i]; var c = Icons.CurColor(cur);
                var cr = new Rect(x, r.y + 8, w, 28);
                if (cur == Icons.Cur.Gold) _goldChip = cr;
                if (!bare) Ui.Panel(cr, Palette.Well, Palette.Bronze, 13);
                // The same picture as everywhere else for this item (Icons.Currency: painted, vector fallback).
                Icons.Currency(new Rect(x + fit.PadL, r.y + 22 - fit.Icon / 2, fit.Icon, fit.Icon), cur);
                float tx = x + fit.PadL + fit.Icon + (fit.Level == 0 ? TopBarFit.RoomyGap : 2);
                Ui.Text(new Rect(tx, r.y + 8, cr.xMax - fit.PadR - tx + (fit.Level == 0 ? 0 : 2), 28), text, TopBarFit.TextPx, bare ? Palette.Text : c, FontStyle.Bold, TextAnchor.MiddleCenter);
                if (Ui.Button(new Rect(cr.x, r.y, cr.width + fit.Gap, Mathf.Max(r.height, Ui.Tap)), "", Ui.Kind.Ghost)) Toast(HomeNext.CurrencyInfo(key));
                if (cur == Icons.Cur.WornShard || cur == Icons.Cur.MysticShard || cur == Icons.Cur.RadiantShard) ShardsSpent(cr, cur, amount, key);
                x += w + fit.Gap;
            }
            // The menu button: 44 wide and the bar's full height to tap, the plate as before.
            float mx1 = Ui.Landscape ? sc.xMax : Mathf.Min(Ui.W - 8, sc.xMax);
            var menu = new Rect(mx1 - 38, r.y + 6, 38, 32);
            float tap = Mathf.Max(44, Ui.Tap);
            var menuHit = new Rect(mx1 - tap, r.y, tap, Mathf.Max(bar.yMax - r.y, tap)); // at least 48 dp square
            if (Ui.Button(menu, "", Ui.Kind.Secondary, 16) | Ui.Button(menuHit, "", Ui.Kind.Ghost)) OpenSettings();
            Icons.Draw(new Rect(menu.x + 10, menu.y + 7, 18, 18), Icon.Menu, Palette.Hex("#f3e3c3"));
            float switchRoom = menuHit.x - x - 24;
            SwitchesInBar = UiLayout.CampaignSwitchesInBar(switchRoom);   // else the map draws them on its own top row
            if (Screen == ScreenId.Campaign && Ui.Landscape && SwitchesInBar) DrawCampaignSwitches(new Rect(x + 12, bar.y + 4, switchRoom, bar.height - 8));
        }

        // The bottom nav's tabs, in order (the tutorial points at Home 0, Battle 1, Heroes 2 and Summon 3). Play Store
        // builds (SB_STORE) have no Friends tab for v1 (owner decision 2026-11-28: the server isn't live); the other
        // five share the band (UiLayout.NavCell), in both orientations.
        public static readonly (ScreenId id, string label, Icon icon)[] NavItems =
        {
            (ScreenId.Home, "Home", Icon.Home), (ScreenId.Modes, "Battle", Icon.Sword), (ScreenId.Heroes, "Heroes", Icon.Helm),
            (ScreenId.Summon, "Summon", Icon.Portal), (ScreenId.Trials, "Trials", Icon.Tower),
#if !SB_STORE
            (ScreenId.Friends, "Friends", Icon.Friends),
#endif
        };
        public static bool FriendsScreen(ScreenId s) => s == ScreenId.Friends || s == ScreenId.FriendProfile || s == ScreenId.Chat || s == ScreenId.Blocked;

        // Cells of the bottom nav: a centred band (at most 560 wide) inside the safe area, the same on every screen.
        public static Rect NavCell(int i, float top)
        {
            var sc = Ui.SafeContent(8);
            float w = Ui.Landscape ? Mathf.Min(sc.width, 560) : Ui.W;
            float x0 = Ui.Landscape ? sc.center.x - w / 2 : 0;
            var b = UiLayout.NavCell(i, NavItems.Length, x0, w, top);
            return new Rect(b.X, b.Y, b.W, b.H);
        }

        // Friends: the profile push after a win, the tab's tap and badge. Nothing in Play Store builds.
        public void PushProfile()
        {
#if !SB_STORE
            Online.PushProfile();
#endif
        }
        void NavGo(ScreenId id)
        {
#if !SB_STORE
            if (id == ScreenId.Friends) { OpenFriends(); return; }
#endif
            Go(id);
        }
        int NavBadge(ScreenId id)
        {
            if (id == ScreenId.Home) return HomeBadge();
            if (id == ScreenId.Trials) return HomeNext.TrialsClaimable(G);   // red only for something to claim (a neutral dot for tries left)
#if !SB_STORE
            if (id == ScreenId.Friends && Online.SignedIn) return Online.Unread.messages + Online.Unread.requests;
#endif
            return 0;
        }

        void DrawNav(Rect r)
        {
            // Stone bar with a gold edge and a glowing active tab (style.css .nav).
            GUI.DrawTexture(new Rect(Ui.Left, r.y, Ui.FullW, r.height), Ui.GradientTex(Palette.CardAlt, Palette.Well, null, 2));
            Ui.GoldRule(new Rect(Ui.Left, r.y, Ui.FullW, 1));
            var items = NavItems;
            int lit = NavTab(Screen); var (at, moved) = NavMark(lit);
            if (at >= 0)
            {
                var c0 = NavCell(0, r.y); float mx = c0.x + at * c0.width;
                Ui.Round(new Rect(mx + 6, r.y + 4, c0.width - 12, 56), new Color(0.95f, 0.77f, 0.36f, 0.12f), null, 12); Ui.GoldRule(new Rect(mx + c0.width * 0.22f, r.y + 1, c0.width * 0.56f, 2));
            }
            for (int i = 0; i < items.Length; i++)
            {
                var cell = NavCell(i, r.y); float w = cell.width;
                var it = items[i];
                bool on = i == lit;
                if (Ui.Button(cell, "", Ui.Kind.Ghost)) NavGo(it.id);
                var tint = on ? Palette.Gold : Palette.Hex("#c4b89f"); // inactive labels 9:1 on the bar (art review H5: they were under 3:1 at phone size)
                // Painted nav icons (dimmed when not selected) with the skin on; drawn ones without.
                string pn = it.id == ScreenId.Home ? "home" : it.id == ScreenId.Modes ? "sword" : it.id == ScreenId.Heroes ? "helm" : it.id == ScreenId.Summon ? "portal" : it.id == ScreenId.Trials ? "tower" : NewsShown ? "tome" : "heart";
                var sunk = Motion.Sink(cell, 0.06f); float grow = sunk.width / cell.width * (on ? 1 + 0.16f * Mathf.Sin(moved * Mathf.PI) : 1), big = 30 * grow, drawn = 24 * grow;
                if (!Icons.Painted(new Rect(cell.x + w / 2 - big / 2, r.y + 19 - big / 2, big, big), pn, on ? 1f : 0.55f)) Icons.Draw(new Rect(cell.x + w / 2 - drawn / 2, r.y + 20 - drawn / 2, drawn, drawn), it.icon, tint);
                Ui.FitText(new Rect(cell.x + 1, r.y + 34, w - 2, 22), it.id == ScreenId.Friends && NewsShown ? Loc.T("nav.news", "News") : it.label, 12, tint); // shrinks to its cell at any text size
                int badge = NavBadge(it.id);
                Ui.Badge(new Vector2(cell.x + w / 2 + 22, r.y + 16), badge); // the one red badge: something to claim
                if (badge == 0 && it.id == ScreenId.Trials && HomeNext.TrialsWaiting(G)) Ui.NeutralDot(new Vector2(cell.x + w / 2 + 20, r.y + 10));   // tries or runs waiting
            }
        }
        int HomeBadge()
        {
            int n = G.LoginAvailable ? 1 : 0;
            foreach (var q in GameData.DailyQuests) if (!G.QuestClaimed(q.Id) && G.QuestProgress(q.Id) >= q.Goal) n++;
            return n + PeriodQuestsReady + G.AchReadyCount + G.RenownReadyCount; // + weekly, monthly, achievements and Renown rewards ready to claim (extras.js homeBadge)
        }

        void DrawModalAndToasts()
        {
            GUI.enabled = true;
            // Modals and toasts are laid out across the whole safe screen, whatever the screen behind used (a 390
            // column or the full width), so a dialog is the same size everywhere (design rule 6).
            Ui.Begin(true, ModalOpen);
            var safe = Ui.SafeContent();
#if !SB_STORE
            DrawAdminButton();   // only once unlocked (App.DebugMenu.cs)
#endif
            if (ModalBare) { ModalPx = BoxPx(Ui.Screen01); _modalBody(safe); }
            else if (ModalOpen)
            {
                var dim = Ui.Screen01; dim.yMax += SoftKeyboard.Lift;   // moved up for the keyboard, it still reaches the bottom
                float dark = Motion.On ? UiMotion.ModalAlpha(Motion.Now - _modalT0) : 1;
                GUI.color = new Color(1, 1, 1, dark); GUI.DrawTexture(dim, Ui.Solid(new Color(0, 0, 0, 0.7f))); GUI.color = Color.white;
            }
            if (ModalOpen && !ModalBare && !DrawReveal(safe))
            {
                float mw = UiLayout.ModalWidth(safe.width, _modalMaxW); // centred, at most ModalW (or WideModalW) wide
                var box = new Rect(safe.center.x - mw / 2, Mathf.Max(Ui.Safe.y + 20, (Ui.H - _modalHeight) / 2), mw, _modalHeight);
                ModalPx = BoxPx(box);   // the shot tours compare a dialog's own area (ShotsMode SBSHOTDIFF window, L510)
                ModalIn(box);
                Ui.Card(box, true); // the web's framed .mbox
                float xw = _modalClosable ? Mathf.Max(44, Ui.Tap) + 8 : 0;
                if (!string.IsNullOrEmpty(_modalTitle)) Ui.Heading(new Rect(box.x + xw, box.y + 14, box.width - 2 * xw, 34), _modalTitle, 24, TextAnchor.MiddleCenter);
                if (_modalClosable)
                {
                    // Info modals: the close X (48 dp) in the corner, and a tap outside the box closes it.
                    float t = Mathf.Max(44, Ui.Tap);
                    var x = new Rect(box.xMax - t - 4, box.y + 4, t, t);
                    if (Ui.Button(x, "", Ui.Kind.Ghost)) { CloseModal(); return; }
                    Icons.Draw(new Rect(x.center.x - 9, x.center.y - 9, 18, 18), Icon.Close, Palette.Text);
                    var e = Event.current;
                    if (e.type == EventType.MouseDown && !box.Contains(e.mousePosition)) { CloseModal(); e.Use(); return; }
                }
                _modalBody?.Invoke(new Rect(box.x + 16, box.y + 56, box.width - 32, box.height - 72));
                ModalSettled();
            }
            DrawRewards(safe);
            DrawDone();   // something was finished: a chest waits (App.Waiting.cs)
            _toasts.RemoveAll(t => t.until < Time.unscaledTime);
            float y = Ui.Safe.yMax - 120;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                float tw = Mathf.Min(UiLayout.ToastWidth(safe.width), (float)Ui.MeasureText(_toasts[i].text, 13) + 48);   // as wide as its words: a full-width bar hid the buttons beside them
                float left = _toasts[i].until - Time.unscaledTime, come = Motion.On ? UiMotion.EaseOut((Time.unscaledTime - _toasts[i].born) / UiMotion.ToastSecs) : 1;   // up into place, and away at its end
                var r = new Rect(safe.center.x - tw / 2, y + (Motion.Moves ? 14 * (1 - come) : 0), tw, 36);
                GUI.color = new Color(1, 1, 1, Motion.On ? come * UiMotion.Clamp01(left / UiMotion.ToastSecs) : 1);
                Ui.Panel(r, new Color(0, 0, 0, 0.85f), Palette.Line, 10);
                Ui.Text(r, _toasts[i].text, 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter, true);
                y -= 42;
            }
            GUI.color = Color.white;
            DrawPhoneCheckBar(); // Settings > Run phone check (PhoneCheckRun.cs)
        }
    }
}
