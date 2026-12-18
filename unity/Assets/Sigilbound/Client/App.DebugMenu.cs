#if !SB_STORE
// Developer tools (tester builds only; the Play Store build, SB_STORE, doesn't compile this file: StoreBuildTests).
// Open it from Settings > Developer tools, with F2, or by holding FOUR fingers on the screen. Every button changes the
// real save through the game's own code (Game.AddHero, the save fields), saves, and says what it did, so a testing
// session can jump to any point in the game in seconds. Battle options (god mode, one-hit kills, speed) are session only:
// they are never written to the save and reset when the game closes.
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        public static float DebugSpeed = 1f;            // multiplies the battle clock at the start of a battle (BattleController)
        Vector2 _dbgScroll; float _dbgH = 600;
        float _dbgHold; bool _dbgFired;

        void UpdateDebugMenu()
        {
            bool go = Input.GetKeyDown(KeyCode.F2);
            if (Input.touchCount >= 4)
            {
                _dbgHold += Time.unscaledDeltaTime;
                if (_dbgHold >= 0.6f && !_dbgFired) { _dbgFired = true; go = true; }
            }
            else { _dbgHold = 0f; _dbgFired = false; }
            if (go && !ModalOpen && Screen != ScreenId.Intro) OpenDebugMenu();
        }

        void DebugDo(string what) { if (what == null) return; Save(); Toast(what); }

        // The cheats by key, shared by the menu buttons and the launch flags (App.Launch.cs, -sbDevDo=gold,stages,...).
        // Returns what it did (for the toast), or null for an unknown key.
        public static readonly string[] DebugKeys = { "gold", "essence", "tomes", "shards", "stages10", "stages", "heroes", "levels", "stars" };
        string DebugApply(string key)
        {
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
                Btn("God mode: " + (Core.Battle.DebugGod ? "ON" : "off"), () => { Core.Battle.DebugGod = !Core.Battle.DebugGod; Toast("God mode " + (Core.Battle.DebugGod ? "on" : "off") + ": your heroes take no damage"); });
                Btn("One-hit kills: " + (Core.Battle.DebugOneHit ? "ON" : "off"), () => { Core.Battle.DebugOneHit = !Core.Battle.DebugOneHit; Toast("One-hit kills " + (Core.Battle.DebugOneHit ? "on" : "off")); });
                Head("Battle speed boost (from the next battle)");
                if (!left) { y += t + 6; left = true; }
                Chips(ref y, r, new[] { "×1", "×2", "×3", "×5" }, DebugSpeed >= 5 ? 3 : DebugSpeed >= 3 ? 2 : DebugSpeed >= 2 ? 1 : 0, i => { DebugSpeed = new[] { 1f, 2f, 3f, 5f }[i]; Toast("Speed boost ×" + DebugSpeed); });
                if (!left) { y += t + 6; left = true; }
                _dbgH = y + 4;
                Scroller.End();
                if (Ui.Button(new Rect(b.x, b.yMax - t, b.width, t), "Close", Ui.Kind.Primary, 13)) CloseModal();
            });
        }
    }
}
#endif
