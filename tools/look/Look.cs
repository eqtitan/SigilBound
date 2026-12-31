// The fast look (tools/look/look.mjs): this file is compiled into a throwaway copy of the game, never into a build.
// It lives outside Assets/ so that any branch, old or new, can be looked at without changing its source. look.mjs copies the
// branch's own Client source, adds this file, hooks LookTour into App.RunShots and puts the result in a released player.
// A stop is  what[:arg][@t1,t2,...][~secs]  -  @ takes stills at those game seconds after it opens, ~ films that long.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        static string LookOpt(string key, string fallback = null)
        {
            string p = "-look" + key + "=";
            foreach (var a in Environment.GetCommandLineArgs()) if (a.StartsWith(p, StringComparison.Ordinal)) return a.Substring(p.Length);
            return fallback;
        }
        static float LookF(string s, float fallback) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : fallback;

        IEnumerator LookTour()
        {
            bool shaped = true;   // by name, so a branch from before 2026-12-27 (no test insets) still compiles
            foreach (var (field, opt) in new[] { ("TestInsetLeft", "InsetL"), ("TestInsetRight", "InsetR"), ("TestDpi", "Dpi") })
            { var f = typeof(Ui).GetField(field); if (f != null) f.SetValue(null, LookF(LookOpt(opt), 0)); else shaped = false; }
            if (!shaped) ShotLog("SBLOOK-TOUR this branch has no test insets: the camera hole and touch sizes are NOT shown");
            Ui.ForceMobileScale = LookOpt("Phone", "1") == "1";
            PinTier(LookOpt("Tier", "High"), "look");
            BattleController.ActionCamOn = true;   // what the player sees, unlike the measuring tours
            FixLookSky();
            if (LookOpt("Clock") != null && TimeSpan.TryParse(LookOpt("Clock"), out var hour)) { SkySun.FixedUtc = SkySun.FixedUtc.Value.Date + hour + TimeSpan.FromHours(5); SkySun.FixedName = "look " + LookOpt("Clock"); }
            float t0 = Time.realtimeSinceStartup;
            ShotLog($"SBLOOK-TOUR units={Ui.FullW:0}x{Ui.H:0} scale={Ui.Scale:0.00} tap={Ui.Tap:0} safe={Ui.Safe}");
            foreach (var raw in LookOpt("Stops", "home").Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                string rest = raw; float film = 0; List<float> at = null;
                int k = rest.IndexOf('~'); if (k > 0) { film = LookF(rest.Substring(k + 1), 3); rest = rest.Substring(0, k); }
                k = rest.IndexOf('@'); if (k > 0) { at = rest.Substring(k + 1).Split(',').Select(x => LookF(x, 0)).OrderBy(x => x).ToList(); rest = rest.Substring(0, k); }
                k = rest.IndexOf(':'); string what = (k > 0 ? rest.Substring(0, k) : rest).ToLowerInvariant(), arg = k > 0 ? rest.Substring(k + 1) : "";
                string name = rest.Replace(':', '-').Replace('/', '-');
                float s0 = Time.realtimeSinceStartup;
                LookReset();
                Ui.Cut.Clear(); Ui.CutNumbers.Clear(); Skin.ResetFrameCheck();
                bool timed = film > 0 || at != null;
                IEnumerator open = null; bool ok = true;
                try { open = LookOpen(what, arg, timed); } catch (Exception e) { ok = false; ShotLog($"SBLOOK-STOP {name} FAILED {e.Message}"); }
                if (!ok) continue;
                if (open == null) { ShotLog($"SBLOOK-STOP {name} FAILED unknown stop '{what}'"); continue; }
                yield return open;
                if (film > 0) yield return LookFilm(name, film);
                else if (at != null) yield return LookStills(name, at);
                else
                {
                    yield return LookSettled(20f);
                    yield return new WaitForSecondsRealtime(LookF(LookOpt("Settle"), 0.7f));
                    yield return LookSnap(name);
                }
                ShotLog($"SBLOOK-STOP {name} ok {Time.realtimeSinceStartup - s0:0.0}s cut={Ui.Cut.Count}{(Ui.Cut.Count > 0 ? " " + string.Join(" | ", Ui.Cut.Take(8)) : "")}{(Ui.CutNumbers.Count > 0 ? " NUMBERS " + string.Join(" | ", Ui.CutNumbers.Take(8)) : "")}");
            }
            ShotLog($"SBLOOK-TOUR took {Time.realtimeSinceStartup - t0:0} s");
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // Every stop starts from the same save, so the order of stops never changes a picture.
        void LookReset()
        {
            Time.timeScale = 1; Time.captureFramerate = 0;
            if (Battle.InProgress || Screen == ScreenId.Battle) Battle.End(ScreenId.Home);   // a finished fight still stands on its results
            CloseModal(); _tipAt = float.MaxValue; Tutorial.Step = 0; _toasts.Clear(); _rewards.Clear();
            UnityEngine.Random.InitState(7);
            string save = LookOpt("Save", "mid");
            var g = new Game(new SaveData(), seed: 7);
            g.EnsureDaily(); g.StartWith(GameData.Starters[0]);
            foreach (var tip in Tips.All) Tips.MarkShown(g, tip.Id);
            PlayerPrefs.SetInt("sb.act2Intro", 1);
            if (save != "new")
            {
                bool late = save == "late";
                // a mixed team by default: one of each rarity the player would own by then
                var ids = LookOpt("Team", late ? "ulfgar,morwenna,azura,vex" : "bastian,aurelia,nyssa,ignis").Split(',').Where(id => GameData.Hero(id) != null).ToList();
                g.S.team.Clear();
                foreach (var id in ids) { var h = g.AddHero(id); h.stars = late ? GameData.MaxStars : 4; h.level = late ? 40 : 30; g.S.team.Add(h.uid); }
                foreach (var t in GameData.Heroes.Where(x => x.Id != "titan" && !ids.Contains(x.Id)).Where((x, i) => i % (late ? 1 : 4) == 0)) g.AddHero(t.Id);
                g.S.cleared = late ? GameData.TotalStages - 1 : 40; g.S.wins = 120; g.S.gold = 48200; g.S.essence = 640; g.S.tomes = 12;
                var modes = g.EnsureModes(); modes.floorsForge = Math.Max(modes.floorsForge, 1); g.S.daily.runsForge = 99;
                g.S.shardCommon = 14; g.S.shardMystic = 5; g.S.shardRadiant = 2;
                // a bag of every set and rarity, the first hero wearing three pieces of it and one better still in the bag
                foreach (GameData.Slot slot in Enum.GetValues(typeof(GameData.Slot)))
                    for (int i = 0; i < 9; i++) { var p = g.MakeGear(1 + (i * 2 + (int)slot) % 5, slot); p.set = (i + (int)slot) % 5; p.level = i * 3 % 8; if (i == 3 && slot != GameData.Slot.Boots) g.Equip(g.S.heroes.First(x => x.uid == g.S.team[0]), p); }
                g.S.loginDay = 18; g.S.loginLast = "";
            }
            g.S.settings.auto = true; g.S.settings.speed = 1;
            G = g; G.MigrateRetention();
            if (LookOpt("Chapter") != null) G.S.cleared = Mathf.Clamp((int)LookF(LookOpt("Chapter"), 1) - 1, 0, GameData.Chapters.Length - 1) * GameData.StagesPerChapter;
            Arena.Build(Mathf.Min(GameData.Chapters.Length - 1, G.S.cleared / GameData.StagesPerChapter), false);   // the scene behind the menus: this save's chapter, at this clock
            _codex = false; _act = 0; _chapterOpen = -1; _questsTab = 0; _lineupKey = "";
            Go(ScreenId.Home);
        }

        IEnumerator LookOpen(string what, string arg, bool timed)
        {
            switch (what)
            {
                case "hero": case "equip":
                {
                    var h = arg.Length > 0 && GameData.Hero(arg) != null ? G.S.heroes.FirstOrDefault(x => x.id == arg) ?? G.AddHero(arg) : G.Team[0];
                    _heroUid = h.uid; if (what == "equip") { _slot = GameData.Slot.Weapon; Go(ScreenId.Equip); } else Go(ScreenId.Hero);
                    return LookNothing();
                }
                case "codex": _codex = true; Go(ScreenId.Heroes); return LookNothing();
                case "settings": OpenSettings(); return LookNothing();
                case "whatsnew": OpenWhatsNew(); return LookNothing();
                case "rankup": OpenRankUp(G.Team[0]); return LookNothing();
                case "release": Go(ScreenId.Heroes); OpenRelease(); return LookNothing();
                case "news": Go(ScreenId.Friends); return LookNothing();
                case "arena": Go(ScreenId.ArenaPvp); return LookNothing();
                case "map": Go(ScreenId.Campaign); if (arg == "hard") _hardTab = true; else if (arg.Length > 0) { int c = int.Parse(arg); _act = c > 10 ? 2 : 1; _chapterOpen = c - 1; _scrollToOpen = true; } return LookNothing();
                case "prep": OpenPrep(Mathf.Max(0, StageOf(arg)), false, ScreenId.Campaign); return LookNothing();
                case "prep-arena": { var rv = G.CurrentRivals(); if (rv.Count > 0) OpenArenaPrep(rv[0]); return LookNothing(); }
                case "prep-dungeon": OpenDungeonPrep((DungeonKey)Enum.Parse(typeof(DungeonKey), arg.Length > 0 ? arg : "Forge", true), 0); return LookNothing();
                case "tutorial": Tutorial.Step = int.Parse(arg); return LookNothing();
                case "summoned": Go(ScreenId.Summon); return LookSummoned(arg);
                case "battle": return LookBattle(BattleSpec.ForStage(Mathf.Max(0, StageOf(arg))), timed);
                case "hard": return LookBattle(BattleSpec.ForHard(Mathf.Max(0, StageOf(arg))), timed);
                case "dungeonfight": return LookBattle(BattleSpec.ForDungeon((DungeonKey)Enum.Parse(typeof(DungeonKey), arg.Length > 0 ? arg : "Forge", true), arg.Length > 0 && !arg.Equals("forge", StringComparison.OrdinalIgnoreCase) ? 0 : 1), timed);
                case "titanfight": return LookBattle(BattleSpec.TitanPractice(), timed);
                case "victory": return LookEnd(LookSpec(arg == "stats" ? "" : arg, "03-2"), true, timed, arg == "stats");
                case "defeat": return LookEnd(LookSpec(arg, "08-6"), false, timed);
            }
            if (Enum.TryParse(what, true, out ScreenId id) && id != ScreenId.Battle && id != ScreenId.Hero && id != ScreenId.Equip && id != ScreenId.Prep) { Go(id); return LookNothing(); }
            return null;
        }
        const int LookFps = 15;   // steps per game second for stills; films use Clip's own 30
        static IEnumerator LookNothing() { yield break; }

        IEnumerator LookSummoned(string shard)
        {
            yield return null;
            var s = Enum.TryParse(shard.Split(',')[0], true, out GameData.Shard v) ? v : GameData.Shard.Mystic;
            DoSummon(s, shard.EndsWith(",10", StringComparison.Ordinal) ? 10 : 1);
        }

        IEnumerator LookBattle(BattleSpec spec, bool timed, bool exact = true)
        {   // load every model in a first fight, then start the same fight again, so second 0 is its first frame
            if (spec.Mode == BattleMode.Stage) HeroModels.Preload(Game.StageWaves(spec.Stage).SelectMany(w => w).Select(e => (e.Template.Id, e.El, false, true)).ToList());
            Battle.Begin(spec);
            if (spec.Mode == BattleMode.Titan) { yield return LookSettled(60f); yield break; }   // its entrance can't be cut short
            yield return new WaitForSecondsRealtime(1f); Battle.HoldTurns = true; yield return LookSettled(60f); Battle.HoldTurns = false;
            Battle.End(ScreenId.Home); yield return null; UnityEngine.Random.InitState(7);
            if (exact) Time.captureFramerate = LookFps;
            Battle.Begin(spec);
            if (timed) yield break;
            for (int f = 0; f < 4 * LookFps; f++) yield return null;   // a still: 4 seconds into the fight
            Time.captureFramerate = 0;
        }

        // The real end of a real fight: one side is left on 1 health, the last blow and everything after it play as they do for a player.
        BattleSpec LookSpec(string arg, string stage)
        {
            switch (arg)
            {
                case "titan": return BattleSpec.TitanPractice();
                case "dungeon": return BattleSpec.ForDungeon(Trials.Dungeons[0].Key, 0);
                case "hard": return BattleSpec.ForHard(0);
                case "next": return BattleSpec.ForStage(Mathf.Min(G.S.cleared, GameData.TotalStages - 1));   // a first clear
                default: return BattleSpec.ForStage(Mathf.Max(0, StageOf(arg.Length > 0 ? arg : stage)));
            }
        }
        IEnumerator LookEnd(BattleSpec spec, bool win, bool timed, bool stats = false)
        {
            yield return LookBattle(spec, true, false);
            yield return LookSettled(60f);   // the slow software renderer: never film the block stand-ins
            var core = Battle.Engine; G.S.settings.speed = 3;
            if (core.Waves.Count > 1) core.Waves.RemoveRange(1, core.Waves.Count - 1);
            float until = Time.realtimeSinceStartup + 90f;
            while (Battle.InProgress && !ModalOpen && core.Result == BattleResult.None && Time.realtimeSinceStartup < until)
            {
                foreach (var u in win ? core.Enemies : core.Allies) if (u.Alive && u.Hp > 1) u.Hp = 1;
                foreach (var u in win ? core.Allies : core.Enemies) if (u.Alive) u.Hp = u.MaxHp;
                yield return null;
            }
            ShotLog($"SBLOOK end result={core.Result}");
            while (!ModalOpen && Time.realtimeSinceStartup < until) yield return null;   // the last blows, still at the fight's pace
            G.S.settings.speed = 1; Time.timeScale = 1;
            foreach (var tier in (LookOpt("EndTier") ?? "").Split(',').Where(x => x.Length > 0)) { PinTier(tier, "look, as the fight ends"); for (int i = 0; i < 5; i++) yield return null; }   // what Auto does with a step it decided mid-fight
            if (stats) Battle.SendMessage("ShowEndStats", UnityEngine.SendMessageOptions.DontRequireReceiver);
            if (timed) { Time.captureFramerate = LookFps; yield break; }   // second 0 = the results open
            yield return new WaitForSecondsRealtime(2.5f);
        }

        IEnumerator LookSettled(float max)
        {
            float until = Time.realtimeSinceStartup + max;
            for (float some = Time.realtimeSinceStartup + 2f; Time.realtimeSinceStartup < some && Screen != ScreenId.Battle && _lineup.Count == 0;) yield return null;   // the menu heroes stand up a few frames later
            yield return null; yield return null;
            while (Time.realtimeSinceStartup < until && (Screen == ScreenId.Battle && Battle.InProgress ? Battle.Views.Any(v => v != null && v.Hero == null) : _lineup.Any(v => v != null && v.Hero == null))) yield return null;
        }

        IEnumerator LookSnap(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(_shotDir, name + ".png"), tex.EncodeToPNG()); _shotCount++; }
            finally { Destroy(tex); }
        }

        IEnumerator LookStills(string name, List<float> at)
        {
            const int fps = LookFps; Time.captureFramerate = fps; int frame = 0;   // exact game time, however slow the picture is to draw
            foreach (var t in at)
            {
                for (int want = Mathf.RoundToInt(t * fps); frame < want; frame++) yield return null;
                yield return LookSnap($"{name}@{t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}");
            }
            Time.captureFramerate = 0;
        }

        IEnumerator LookFilm(string name, float seconds)
        {
            yield return Clip(name, seconds, null, "film");
        }
    }

    // Resources that changed since the player was built, read from loose files (pictures and text; not sound, shaders or materials).
    public static class LookRes
    {
        static readonly Dictionary<string, UnityEngine.Object> _loaded = new Dictionary<string, UnityEngine.Object>();
        static string _dir; static bool _asked;
        static string Dir { get { if (!_asked) { _asked = true; foreach (var a in Environment.GetCommandLineArgs()) if (a.StartsWith("-lookRes=", StringComparison.Ordinal)) _dir = a.Substring(9); } return _dir; } }
        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            if (Dir != null && (typeof(T) == typeof(Texture2D) || typeof(T) == typeof(TextAsset)))
            {
                string key = typeof(T).Name + ":" + path;
                if (_loaded.TryGetValue(key, out var hit) && hit != null) return (T)hit;
                foreach (var ext in typeof(T) == typeof(Texture2D) ? new[] { ".png", ".jpg" } : new[] { ".txt", ".json", ".csv" })
                {
                    var f = Path.Combine(Dir, path + ext);
                    if (!File.Exists(f)) continue;
                    UnityEngine.Object o;
                    if (typeof(T) == typeof(TextAsset)) o = new TextAsset(File.ReadAllText(f));
                    else
                    {
                        var was = Resources.Load<Texture2D>(path); var t = new Texture2D(2, 2, TextureFormat.RGBA32, was == null || was.mipmapCount > 1);
                        t.LoadImage(File.ReadAllBytes(f)); t.wrapMode = was != null ? was.wrapMode : TextureWrapMode.Clamp; if (was != null) { t.filterMode = was.filterMode; t.anisoLevel = was.anisoLevel; }
                        o = t;
                    }
                    o.name = Path.GetFileName(path); _loaded[key] = o; Debug.Log("SBLOOK resource " + path); return (T)o;
                }
            }
            return Resources.Load<T>(path);
        }
    }
}
