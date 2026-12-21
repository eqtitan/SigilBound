#if !SB_STORE
// Developer tools (tester builds only; the Play Store build, SB_STORE, doesn't compile this file: StoreBuildTests).
// LOCKED until the owner's code is entered on this device (owner decision tester-tools-262; the lock is Core/DevTools.cs):
// hold a finger on the version line at the bottom of Settings for two seconds to get the code box. While locked there is
// no Settings row, F2 and four fingers do nothing, and the -sbDev launch flags are ignored.
// Unlocked: Settings > Developer tools, F2, or FOUR fingers held on the screen. Every button changes the
// real save through the game's own code (Game.AddHero, the save fields), saves, and says what it did, so a testing
// session can jump to any point in the game in seconds. Battle options (god mode, one-hit kills, speed) are session only:
// they are never written to the save and reset when the game closes.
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
        static void RestoreDevTools()
        {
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
            Modal("Enter code", 230, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 22), "This unlocks tools for the developer on this device.", 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
                _devCode = Ui.Field(new Rect(b.x, b.y + 30, b.width, Tap), _devCode, 120, false, true);
                Ui.Text(new Rect(b.x, b.y + 34 + Tap, b.width, 22), _devBusy ? "Checking..." : _devSays, 13, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
                float w = (b.width - 8) / 2, by = b.yMax - Tap;
                if (Ui.Button(new Rect(b.x, by, w, Tap), "Cancel", Ui.Kind.Secondary, 13)) { _devCode = ""; CloseModal(); }
                if (Ui.Button(new Rect(b.x + w + 8, by, w, Tap), "Unlock", Ui.Kind.Primary, 13, !_devBusy && _devCode.Length > 0)) { var typed = _devCode; _devCode = ""; StartCoroutine(TryDevCode(typed)); }
            });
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
            CloseModal(); Toast("Developer tools are locked on this device");
        }

        void DebugDo(string what) { if (what == null) return; Save(); Toast(what); }

        // The cheats by key, shared by the menu buttons and the launch flags (App.Launch.cs, -sbDevDo=gold,stages,...).
        // Returns what it did (for the toast), or null for an unknown key or while the tools are locked.
        public static readonly string[] DebugKeys = { "gold", "essence", "tomes", "shards", "stages10", "stages", "heroes", "levels", "stars" };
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
            }
            return null;
        }

        void OpenDebugMenu()
        {
            if (!DevTools.Unlocked) return;
            _dbgScroll = Vector2.zero;
            Modal("Developer tools", Mathf.Min(Ui.Safe.height - 40, 700), b =>
            {
                float t = Tap, foot = t + 8;
                var view = new Rect(b.x, b.y, b.width, b.height - foot);
                _dbgScroll = Scroller.Begin(view, _dbgScroll, _dbgH);
                var r = new Rect(0, 0, b.width - 1, view.height);
                float y = 0, w = (r.width - 8) / 2;
                bool left = true;
                void Head(string s) { if (!left) { y += t + 6; left = true; } Ui.Text(new Rect(r.x, y, r.width, 20), s, 12, Palette.TrimHi, FontStyle.Bold); y += 24; }
                void Btn(string label, System.Action act)
                {
                    var rc = new Rect(left ? r.x : r.x + w + 8, y, w, t);
                    if (Ui.Button(rc, label, Ui.Kind.Secondary, 12)) act();
                    if (left) left = false; else { left = true; y += t + 6; }
                }
                var S = G.S;
                Head($"Save: {S.gold:N0} gold · {S.essence:N0} essence · stage {S.cleared}/{GameData.TotalStages} · {S.heroes.Count} heroes");
                Head("Resources");
                Btn("+100,000 gold", () => DebugDo(DebugApply("gold")));
                Btn("+1,000 essence", () => DebugDo(DebugApply("essence")));
                Btn("+50 skill tomes", () => DebugDo(DebugApply("tomes")));
                Btn("+20 of every shard", () => DebugDo(DebugApply("shards")));
                Head("Progress");
                Btn("Clear +10 stages", () => DebugDo(DebugApply("stages10")));
                Btn("Clear all stages", () => DebugDo(DebugApply("stages")));
                Btn("Add every missing hero", () => DebugDo(DebugApply("heroes")));
                Btn("Max level, all heroes", () => DebugDo(DebugApply("levels")));
                Btn("+1 star, all heroes", () => DebugDo(DebugApply("stars")));
                Head("Battle (this session only)");
                Btn("God mode: " + (DevTools.God ? "ON" : "off"), () => { DevTools.SetGod(!DevTools.God); Toast(DevTools.God ? "God mode on: your heroes take no damage" : "God mode off"); });
                Btn("One-hit kills: " + (DevTools.OneHit ? "ON" : "off"), () => { DevTools.SetOneHit(!DevTools.OneHit); Toast("One-hit kills " + (DevTools.OneHit ? "on" : "off")); });
                Head("Battle speed boost");
                if (!left) { y += t + 6; left = true; }
                Chips(ref y, r, new[] { "×1", "×2", "×3", "×5" }, DevTools.Speed >= 5 ? 3 : DevTools.Speed >= 3 ? 2 : DevTools.Speed >= 2 ? 1 : 0, i => { DevTools.SetSpeed(new[] { 1f, 2f, 3f, 5f }[i]); Toast("Speed boost ×" + DevTools.Speed); });
                Head("This device");
                Btn("Lock developer tools", LockDevTools);
                if (!left) { y += t + 6; left = true; }
                _dbgH = y + 4;
                Scroller.End();
                if (Ui.Button(new Rect(b.x, b.yMax - t, b.width, t), "Close", Ui.Kind.Primary, 13)) CloseModal();
            });
            if (Screen == ScreenId.Battle) Battle.HoldForWindow();   // the fight waits, and goes on at the chosen speed (locked again: the player's own)
        }
    }
}
#endif
