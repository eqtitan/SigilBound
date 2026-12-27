#if !SB_STORE
// The Admin menu, once called Developer tools (tester builds only; the Play Store build, SB_STORE, doesn't compile this file: StoreBuildTests).
// LOCKED until the owner's code is entered on this device (owner decision tester-tools-262; the lock is Core/DevTools.cs):
// hold a finger on the version line at the bottom of Settings for two seconds to get the code box. While locked there is
// no Settings row, F2 and four fingers do nothing, and the -sbDev launch flags are ignored.
// Unlocked: the ADMIN button on every screen, Settings > Admin menu, F2, or FOUR fingers held on the screen. Modelled on
// the admin menu of the owner's game Hexbound (2026-12-24): switches, gifts, "go to", "win this fight", and one copy of the
// save from before the first cheat, which can be put back. Gifts change the real save through the game's own code
// (Game.AddHero, the save fields); switches are session only: never written to the save, off when the game closes.
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        const string DevTokenKey = "sigilbound.devtools";   // PlayerPrefs: this device's unlock token (never the code)
        const float VersionHoldSeconds = 2f;
        Vector2 _dbgScroll; float _dbgH = 600;
        readonly HoldGesture _fourFingers = new HoldGesture(4);
        float _verHold; bool _verFired;
        string _devCode = "", _devSays = ""; bool _devBusy;

        static string DevDevice => SystemInfo.deviceUniqueIdentifier;   // only mixed into the token on this device; never sent or logged
        void RestoreDevTools()
        {
            DevTools.BeforeCheat = KeepHonestSave;
            var token = PlayerPrefs.GetString(DevTokenKey, "");
            if (token.Length > 0) DevTools.Open(token, DevDevice);
        }

        void UpdateDebugMenu()
        {
            if (!DevTools.Unlocked) return;
            bool go = Input.GetKeyDown(KeyCode.F2) | _fourFingers.Step(_fingers, _fingersMovedDp, Time.unscaledDeltaTime);
            if (go && !ModalOpen && !PhoneCheckRunning && Screen != ScreenId.Intro) OpenDebugMenu();
        }

        // Settings draws the version line and calls this: one finger (or the mouse) held still on it for two seconds.
        void VersionHold(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!Input.GetMouseButton(0) || Input.touchCount > 1 || Scroller.WasDragging || !r.Contains(Event.current.mousePosition)) { _verHold = 0f; _verFired = false; return; }
            _verHold += Time.unscaledDeltaTime;
            if (_verHold < VersionHoldSeconds || _verFired) return;
            _verFired = true;
            if (DevTools.Unlocked) OpenDebugMenu(); else OpenDevUnlock();
        }

        void OpenDevUnlock()
        {
            _devCode = ""; _devSays = "";
            Modal("Enter code", 132 + 2 * Tap, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 22), "This unlocks tools for the developer on this device.", 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
                _devCode = Ui.Field(new Rect(b.x, b.y + 30, b.width - 108, Tap), "devcode", _devCode, DevCodeMax, false, true, b.height - 30 - Tap);
                if (Ui.Button(new Rect(b.xMax - 100, b.y + 30, 100, Tap), "Paste", Ui.Kind.Secondary, 13)) PasteDevCode();
                Ui.Text(new Rect(b.x, b.y + 34 + Tap, b.width, 22), _devBusy ? "Checking..." : _devSays, 13, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
                float w = (b.width - 8) / 2, by = b.yMax - Tap;
                if (Ui.Button(new Rect(b.x, by, w, Tap), "Cancel", Ui.Kind.Secondary, 13)) { _devCode = ""; CloseModal(); }
                if (Ui.Button(new Rect(b.x + w + 8, by, w, Tap), "Unlock", Ui.Kind.Primary, 13, !_devBusy && _devCode.Length > 0)) { SoftKeyboard.Close(); var typed = _devCode; _devCode = ""; StartCoroutine(TryDevCode(typed)); }
            });
        }

        const int DevCodeMax = 120;
        // Whatever was copied, without the spaces and line breaks a copied line brings along. It replaces what was typed.
        void PasteDevCode()
        {
            SoftKeyboard.Close();
            var clip = (GUIUtility.systemCopyBuffer ?? "").Trim();
            _devSays = clip.Length == 0 ? "Nothing to paste. Copy the code first." : clip.Length > DevCodeMax ? "That's too long to be the code." : "Pasted.";
            if (clip.Length > 0 && clip.Length <= DevCodeMax) _devCode = clip;
        }

        // The check is slow on purpose, so it runs off the main thread. Nothing typed here is logged or kept.
        IEnumerator TryDevCode(string typed)
        {
            _devBusy = true; int serial = ModalSerial; var device = DevDevice; var gate = DevTools.Lock;
            var check = Task.Run(() => gate.Unlock(typed, device));
            while (!check.IsCompleted) yield return null;
            _devBusy = false;
            bool open = ModalOpen && ModalSerial == serial;   // closed meanwhile: the answer is dropped
            if (check.Status != TaskStatus.RanToCompletion) { _devSays = "Couldn't check the code on this device."; Debug.LogWarning("SBDEV: the code check failed: " + check.Exception?.GetBaseException().GetType().Name); yield break; }
            if (!open) yield break;
            if (check.Result == null || !DevTools.Open(check.Result, device)) { _devSays = "That code isn't right."; yield break; }
            PlayerPrefs.SetString(DevTokenKey, check.Result); PlayerPrefs.Save();
            CloseModal(); OpenDebugMenu();
        }

        void LockDevTools()
        {
            DevTools.Close(); PlayerPrefs.DeleteKey(DevTokenKey); PlayerPrefs.Save();
            if (Screen == ScreenId.Battle) Battle.HoldForWindow();   // so the clock is set again when this window closes
            CloseModal(); Toast("The admin menu is locked on this device");
        }

        string _adminNote = "";
        int _adminChapter = -1; bool _adminKept;   // _adminKept: there is a save to put back (looked up when the menu opens, not every frame)
        void DebugDo(string what) { if (what == null) return; Save(); _adminNote = what; }

        // One copy of the honest save, made just before the first cheat (DevTools.BeforeCheat). Throwaway runs have nothing to keep.
        void KeepHonestSave() { if (!NoSave && Store != null && Store.CanWrite && AdminBackup.Keep(new PrefsStorage(), G.S)) _adminKept = true; }

        // The cheats by key, shared by the menu buttons and the launch flags (App.Launch.cs, -sbDevDo=gold,stages,...).
        // Returns what it did (for the toast), or null for an unknown key or while the tools are locked.
        public static readonly string[] DebugKeys = { "gold", "essence", "tomes", "shards", "stages10", "stages", "heroes", "levels", "stars", "skills", "gear", "tries" };
        string DebugApply(string key)
        {
            if (System.Array.IndexOf(DebugKeys, key) < 0 || !DevTools.Use(key)) return null;
            var S = G.S;
            switch (key)
            {
                case "gold": S.gold += 100000; return "+100,000 gold";
                case "essence": S.essence += 1000; return "+1,000 essence";
                case "tomes": S.tomes += 50; return "+50 skill tomes";
                case "shards": S.shardCommon += 20; S.shardMystic += 20; S.shardRadiant += 20; return "+20 of every shard";
                case "stages10": S.cleared = Mathf.Min(GameData.TotalStages, S.cleared + 10); return $"Stages cleared: {S.cleared}";
                case "stages": S.cleared = GameData.TotalStages; return "All stages cleared";
                case "heroes":
                    int n = 0;
                    foreach (var d in GameData.Heroes) if (!S.heroes.Any(h => h.id == d.Id)) { G.AddHero(d.Id); n++; }
                    return $"Added {n} heroes";
                case "levels": foreach (var h in S.heroes) { h.level = GameData.MaxLevelFor(h.stars); h.xp = 0; } return "All heroes at max level for their stars";
                case "stars": foreach (var h in S.heroes) h.stars = Mathf.Min(GameData.MaxStars, h.stars + 1); return "+1 star on every hero";
                case "skills":
                    foreach (var h in S.heroes)
                    {
                        int n2 = GameData.Hero(h.id)?.Skills.Length ?? 0;
                        for (int i = 0; i < n2; i++) if (i < h.skillLv.Count) h.skillLv[i] = Game.SkillMaxLv; else h.skillLv.Add(Game.SkillMaxLv);
                    }
                    return "Every skill is at its top level";
                case "gear":
                    if (G.Team.Count == 0) G.FillTeam(S.heroes);
                    int best = GameData.GearRarityNames.Length - 1;
                    foreach (var h in G.Team)
                        foreach (GameData.Slot slot in System.Enum.GetValues(typeof(GameData.Slot)))
                        {
                            var worn = G.GearByUid(h.GetGear(slot));
                            if (worn != null && worn.rarity == best && worn.level == GameData.GearMaxLevel) continue;   // pressed twice: no pile of spares
                            var g = G.MakeGear(best, slot); g.level = GameData.GearMaxLevel; G.Equip(h, g);
                        }
                    return $"The team wears full {GameData.GearRarityNames[best]} gear";
                case "tries":
                    G.EnsureDaily(); var fresh = new DailySave(); var day = S.daily;
                    day.titanTries = fresh.titanTries; day.arenaTries = fresh.arenaTries;
                    day.runsVault = fresh.runsVault; day.runsTrial = fresh.runsTrial; day.runsForge = fresh.runsForge;
                    return "Titan, arena and dungeon tries are full again";
            }
            return null;
        }

        // ---- going places ----
        void AdminFight(BattleSpec spec)
        {
            if (!DevTools.Use("jumped to a fight")) return;
            if (G.Team.Count == 0) G.FillTeam(G.S.heroes);
            if (Screen == ScreenId.Battle) Battle.End(ScreenId.Home);   // leaves the running fight, replay or climb cleanly
            CloseModal(); Battle.Begin(spec);
        }
        void AdminHome() { if (Screen == ScreenId.Battle) Battle.End(ScreenId.Home); else Go(ScreenId.Home); }
        void AdminWin()
        {
            if (Screen != ScreenId.Battle || !Battle.InProgress) { _adminNote = "Start a fight first"; return; }
            CloseModal(); Battle.AdminWin();
        }

        void AskPutBack()
        {
            var old = AdminBackup.Read(new PrefsStorage());
            if (old == null) { _adminNote = "The kept save can't be read"; return; }
            Modal("Put back this save?", 260, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 120), $"{old.heroes.Count} heroes · campaign {old.cleared}/{GameData.TotalStages} · {Ui.Fmt(old.gold)} gold\n\nThis is your game from before the first cheat. Everything since then is lost, and all cheats go off.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                float w = (b.width - 8) / 2, by = b.yMax - Tap;
                if (Ui.Button(new Rect(b.x, by, w, Tap), "Cancel", Ui.Kind.Secondary, 13)) OpenDebugMenu();
                if (Ui.Button(new Rect(b.x + w + 8, by, w, Tap), "Put it back", Ui.Kind.Primary, 13)) PutBackSave(old);
            });
        }
        void PutBackSave(SaveData old)
        {
            DevTools.SetGod(false); DevTools.SetOneHit(false); DevTools.SetReady(false); DevTools.SetSpeed(1f);
            if (Screen == ScreenId.Battle) Battle.End(ScreenId.Home);   // before the swap: nothing of that fight reaches the old save
            UseSave(old); AdminBackup.Drop(new PrefsStorage());
            ClearLineup(); Go(Screen);
            Arena.Build(Mathf.Min(GameData.Chapters.Length - 1, G.S.cleared / GameData.StagesPerChapter), false); Arena.FrameMenu();
            Toast("Your save from before the cheats is back");
        }

        // ---- the ADMIN button: right end of the bottom bar, or under Auto and speed in a fight ----
        void DrawAdminButton()
        {
            if (!DevTools.Unlocked || ModalOpen || PhoneCheckRunning || Screen == ScreenId.Intro) return;
            bool fight = Screen == ScreenId.Battle;
            if (fight && (Battle.InCinema || !Battle.InProgress)) return;
            var sc = Ui.SafeContent(8); float w = Mathf.Max(66, Tap), h = Tap;
            Rect r;
            if (fight) r = new Rect(sc.xMax - w, sc.y + 6 + Mathf.Max(48, Tap) + 8, w, h);
            else
            {
                float nav = sc.yMax - 64;
                if (sc.xMax - w < NavCell(NavItems.Length - 1, nav).xMax + 4) return;   // 4:3 tablets: no free spot; Settings, F2 or four fingers open it
                r = new Rect(sc.xMax - w, nav + (64 - h) / 2, w, h);
            }
            if (Ui.Button(r, "ADMIN", Ui.Kind.Secondary, 12)) OpenDebugMenu();
        }

        void OpenDebugMenu()
        {
            if (!DevTools.Unlocked) return;
            _dbgScroll = Vector2.zero; _adminKept = AdminBackup.Has(new PrefsStorage());
            _adminNote = "Only you can open this. The Play Store version won't have it.";
            if (_adminChapter < 0) _adminChapter = Mathf.Clamp(G.S.cleared / GameData.StagesPerChapter, 0, GameData.Chapters.Length - 1);
            Modal("Admin menu", Mathf.Min(Ui.Safe.height - 40, 640), DrawAdminMenu, WideModalW);
            if (Screen == ScreenId.Battle) Battle.HoldForWindow();   // the fight waits, and goes on at the chosen speed (locked again: the player's own)
        }

        void DrawAdminMenu(Rect b)
        {
            float t = Tap, foot = t + 8;
            var view = new Rect(b.x, b.y, b.width, b.height - foot);
            _dbgScroll = Scroller.Begin(view, _dbgScroll, _dbgH);
            bool two = b.width >= 600;   // side by side like Hexbound's; one under the other on a narrow screen
            float cw = two ? (b.width - 1 - 20) / 2 : b.width - 1;
            float x = 0, y = 0; int col = 0, cols = 2;
            void Row() { if (col > 0) { col = 0; y += t + 6; } }
            void Head(string s) { Row(); Ui.Text(new Rect(x, y, cw, 20), s, 13, Palette.TrimHi, FontStyle.Bold); y += 24; }
            void Btn(string label, System.Action act, bool on = false, bool enabled = true)
            {
                float w = (cw - 6 * (cols - 1)) / cols;
                if (Ui.Button(new Rect(x + col * (w + 6), y, w, t), label, on ? Ui.Kind.ChipOn : Ui.Kind.Secondary, 12, enabled)) act();
                if (++col >= cols) Row();
            }
            void Give(string label, string key) => Btn(label, () => DebugDo(DebugApply(key)));
            void Switch(string label, bool on, System.Action<bool> set) => Btn(label + (on ? ": on" : ": off"), () => { set(!on); _adminNote = label + (on ? ": off" : ": on"); }, on);
            var S = G.S; bool fight = Screen == ScreenId.Battle && Battle.InProgress;

            Head("Cheats (until the game closes)");
            Switch("Can't be hurt", DevTools.God, DevTools.SetGod);
            Switch("One-hit kills", DevTools.OneHit, DevTools.SetOneHit);
            Switch("Skills always ready", DevTools.Ready, on => { DevTools.SetReady(on); if (on) Battle.AdminRefill(false); });
            Switch("Show frame rate", PerfOverlay.Enabled, on => PerfOverlay.Enabled = on);
            Head("Battle speed"); cols = 4;
            foreach (float v in new[] { 1f, 2f, 3f, 5f }) Btn("×" + v, () => { DevTools.SetSpeed(v); _adminNote = "Battles run at ×" + v; }, DevTools.Speed == v);
            Head("Give me"); cols = 2;
            Btn("Heal and refill team", () => { if (Battle.AdminRefill()) _adminNote = "The team is at full health, skills ready"; }, false, fight);
            Give("Refill today's tries", "tries");
            Give("+100,000 gold", "gold"); Give("+1,000 essence", "essence");
            Give("+50 skill tomes", "tomes"); Give("+20 of every shard", "shards");
            Give("Every missing hero", "heroes"); Give("+1 star, all heroes", "stars");
            Give("Max level, all heroes", "levels"); Give("Max all skills", "skills");
            Give("Best gear for the team", "gear");
            Row(); float leftH = y;

            if (two) { x = cw + 20; y = 0; }
            Head("Go to");
            // The chapter, with an arrow either side, then its six stages.
            int last = GameData.Chapters.Length - 1;
            if (Ui.Button(new Rect(x, y, t, t), "<", Ui.Kind.Secondary, 16, _adminChapter > 0)) _adminChapter--;
            if (Ui.Button(new Rect(x + cw - t, y, t, t), ">", Ui.Kind.Secondary, 16, _adminChapter < last)) _adminChapter++;
            Ui.Text(new Rect(x + t + 6, y, cw - 2 * t - 12, t), $"{_adminChapter + 1}. {GameData.Chapters[_adminChapter]}", 15, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            y += t + 6; cols = 3;
            for (int i = 0; i < GameData.StagesPerChapter; i++)
            {
                int stage = _adminChapter * GameData.StagesPerChapter + i;
                Btn((Game.IsBossStage(stage) ? "Boss " : "Stage ") + Game.StageLabel(stage), () => AdminFight(BattleSpec.ForStage(stage)));
            }
            cols = 2;
            Btn("Titan (practice)", () => AdminFight(BattleSpec.TitanPractice()));
            Btn("Home", AdminHome);
            Head("Home town (until the game closes)"); cols = 3;
            Btn("By date", () => { TownSeason = null; _adminNote = "The town follows the calendar"; }, TownSeason == null);
            Btn("Dark", () => { TownSeason = ""; _adminNote = "The dark town, whatever the date"; }, TownSeason == "");
            Btn("Krampus", () => { TownSeason = "krampus"; _adminNote = "Krampus month, whatever the date"; }, TownSeason == "krampus");
            cols = 2;
            Head($"Progress: {S.cleared} of {GameData.TotalStages} stages, {S.heroes.Count} heroes");
            Give("Clear 10 more stages", "stages10"); Give("Clear all stages", "stages");
            cols = 1;
            Btn("Win this fight", AdminWin, false, fight);
            Btn("Put back my save from before cheating", AskPutBack, false, _adminKept);
            Head("This device");
            Btn("Lock the admin menu", LockDevTools);
            Row();
            _dbgH = Mathf.Max(leftH, y) + 4;
            Scroller.End();
            float dw = Mathf.Min(200, b.width * 0.35f);
            Ui.Text(new Rect(b.x, b.yMax - t, b.width - dw - 12, t), _adminNote, 13, Palette.Gold, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            if (Ui.Button(new Rect(b.xMax - dw, b.yMax - t, dw, t), "Done", Ui.Kind.Primary, 14)) CloseModal();
        }
    }
}
#endif
