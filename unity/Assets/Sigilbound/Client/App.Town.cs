// Home as a town (docs/sigilbound/art/TOWN.md): the buildings are the menus. No plates and no buttons: each place in
// Core/Town.cs carries its name in plain lettering, a trail of light runs to the next thing to do, and whatever holds a
// reward calls out (TownFx.cs). Taps land on the building or its lettering.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        TownView _town; Rect _townArea;
        public static string TownSeason;   // the admin menu's and the tours' choice; null = by the date
        // Home in landscape, unless a tour is posing heroes in the arena.
        bool TownOn => Screen == ScreenId.Home && Ui.Landscape && !_shotNoUi && _shotLineup == null;
        // The town fills the screen: no bars over it. The tutorial points at the bottom bar, so that stays until it is done.
        bool TownBare => TownOn && _town != null && _town.Shown;
        bool TownNoNav => TownBare && !Tutorial.Active;

        // Every frame: the town stands while Home is open.
        bool UpdateTown()
        {
            if (!TownOn) { _town?.Hide(); return false; }   // the next screen sets its own camera
            _town ??= new TownView(Arena);
            _town.Show(Quality.I == null ? 2 : Mathf.Clamp(Quality.I.Tier, 0, 3), TownSeason ?? Town.Season(System.DateTime.Now));
            if (!_town.Shown) return false;
            Arena.TeamView = (TownView.Eye, TownView.Eye + TownView.Look * Vector3.forward * 40f, Town.Fov(Arena.Cam.aspect)); _teamFitKey = "";
            var fx = _town.Fx; fx.Goal = GoalPlace(HomeNext.Best(G).kind); fx.Heroes = _lineup.Count;
            fx.Chests.Clear(); foreach (var id in _chestSince.Keys) { var (x, y, z) = Town.Chest(id); fx.Chests.Add(new Vector3(x, y, z)); }
            _town.Tick();
            return true;
        }
        // Where the next thing to do waits (Core HomeNext.Best).
        static string GoalPlace(NextKind k) => k == NextKind.Titan ? "titan" : k == NextKind.Dungeons || k == NextKind.Arena ? "trials" : "battle";

        // A point of the town in layout units.
        Vector2 TownPoint(float x, float y, float z)
        {
            var (px, py) = Town.OnScreen(x, y, z, Arena.Cam.aspect);
            return new Vector2(px * UnityEngine.Screen.width / Ui.Scale - Ui.Offset, py * UnityEngine.Screen.height / Ui.Scale);
        }

        struct TownSign { public string Id, Name, Note; public bool Lit; public int Badge; public System.Action Go; }

        TownSign SignOf(string id)
        {
            string Nav(ScreenId s, string other) { foreach (var i in NavItems) if (i.id == s) return i.label; return other; }
            switch (id)
            {
                case "battle": return new TownSign { Name = Nav(ScreenId.Modes, "Battle"), Go = () => NavGo(ScreenId.Modes) };
                case "heroes": return new TownSign { Name = Nav(ScreenId.Heroes, "Heroes"), Go = () => NavGo(ScreenId.Heroes) };
                case "summon": return new TownSign { Name = Nav(ScreenId.Summon, "Summon"), Go = () => NavGo(ScreenId.Summon) };
                case "trials": return new TownSign { Name = Nav(ScreenId.Trials, "Trials"), Note = HomeNext.TrialsClaimable(G) > 0 ? Loc.T("town.arena", "Arena prize") : null, Lit = HomeNext.TrialsClaimable(G) > 0, Go = () => NavGo(ScreenId.Trials) };
#if !SB_STORE
                case "news": return new TownSign { Name = NewsShown ? Loc.T("nav.news", "News") : Nav(ScreenId.Friends, "News"), Badge = NavBadge(ScreenId.Friends), Go = () => NavGo(ScreenId.Friends) };
#endif
                case "market": return new TownSign { Name = "Lantern Market", Go = OpenMarket };
                case "help": return new TownSign { Name = "How to play", Go = ShowHelp };
                case "achievements": return new TownSign { Name = "Achievements", Note = G.AchReadyCount > 0 ? $"{G.AchReadyCount} to claim" : null, Lit = G.AchReadyCount > 0, Go = () => Go(ScreenId.Achievements) };
                case "calendar": return new TownSign { Name = "Login Calendar", Note = G.LoginAvailable ? $"Day {G.CalendarShownDay} reward" : "Tomorrow in " + Clock(HomeNext.ResetIn(G.Now())), Lit = G.LoginAvailable, Go = OpenCalendar };
                case "titan":
                    int tries = G.S.daily.titanTries;
                    return new TownSign { Name = "The Titan", Note = tries == 0 ? "Back in " + Clock(HomeNext.ResetIn(G.Now())) : tries == 1 ? "1 try left" : $"{tries} tries left", Go = () => Go(ScreenId.Titan) };
                case "quests":
                    int done = 0, ready = PeriodQuestsReady;
                    foreach (var q in GameData.DailyQuests) { if (G.QuestClaimed(q.Id)) done++; else if (G.QuestProgress(q.Id) >= q.Goal) ready++; }
                    return new TownSign { Name = "Quests", Note = ready > 0 ? $"{ready} to claim" : done == GameData.DailyQuests.Length ? "New in " + Clock(HomeNext.ResetIn(G.Now())) : $"{done} of {GameData.DailyQuests.Length} today", Lit = ready > 0, Go = OpenQuests };
            }
            return default;
        }
        static string Clock(System.TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : $"{Mathf.Max(1, t.Minutes)}m";

        // This frame's signs, for taps and for the tours' check (TownLine): the lettering, and the building over it.
        readonly List<(Rect plate, Rect body, TownSign s)> _townSigns = new List<(Rect, Rect, TownSign)>();
#if SB_STORE
        static readonly int TownSignCount = Town.Places.Length - 1;   // no News page, so the red house has no sign
#else
        static readonly int TownSignCount = Town.Places.Length;
#endif
        // The display matrix's line for the town: every sign on screen and none over another.
        string TownLine()
        {
            var bad = new List<string>();
            for (int i = 0; i < _townSigns.Count; i++)
            {
                var a = _townSigns[i];
                if (a.plate.xMin < _townArea.xMin - 1 || a.plate.xMax > _townArea.xMax + 1 || a.plate.yMin < _townArea.yMin - 1 || a.plate.yMax > _townArea.yMax + 1) bad.Add(a.s.Name + " off the edge");
                for (int k = i + 1; k < _townSigns.Count; k++) if (a.plate.Overlaps(_townSigns[k].plate)) bad.Add(a.s.Name + " on " + _townSigns[k].s.Name);
            }
            return $"signs={_townSigns.Count} light={(_town?.Fx != null && _town.Fx.Adds ? "adds" : "covers")}{(_townSigns.Count != TownSignCount || bad.Count > 0 ? " BROKEN " + string.Join(" | ", bad) : " ok")}";
        }

        static float SignPx => Ui.W / Ui.H < 1.5f ? 14 : 16;   // on a squarish screen the same town is smaller and its names sit closer
        static float NotePx => Ui.W / Ui.H < 1.5f ? 12 : 13;
        static readonly Color WayInk = new Color(0.62f, 0.90f, 1f);   // the arrows' colour (TownFx.Way): where to go next. Gold means a reward.
        void DrawTown(Rect area)
        {
            _townArea = new Rect(area.x + 4, area.y + 2, area.width - 8, area.height - 4);
            if (_town == null || !_town.Shown) return;
            var (kind, label, _) = HomeNext.Best(G); string goal = GoalPlace(kind);
            var signs = _townSigns; signs.Clear();
            foreach (var p in Town.Places)
            {
                var s = SignOf(p.Id); if (s.Name == null) continue;
                s.Id = p.Id; if (p.Id == goal) s.Note = kind == NextKind.Titan ? Loc.F("town.next", "Next: {what}", ("what", s.Note)) : label;
                var foot = TownPoint(p.X, 0, p.Z - p.Foot - 0.5f); var l = TownPoint(p.X - p.HalfW, 0, p.Z); var r = TownPoint(p.X + p.HalfW, 0, p.Z); var top = TownPoint(p.X, p.Top, p.Z);
                // the gate's name stays clear of the statue; on a squarish screen the statue's stays clear of the team
                float w = SerifW(s.Name, SignPx) + 14, h = 23; if (s.Note != null) { w = Mathf.Max(w, (float)Ui.MeasureText(s.Note, (int)NotePx) + 14); h += 16; }
                signs.Add((InTown(new Rect(foot.x - w / 2, foot.y - (p.Id == "battle" ? 18 : SignPx < 16 && p.Id == "achievements" ? 28 : 6), w, h)), Rect.MinMaxRect(l.x, Mathf.Max(area.y, top.y), r.x, foot.y - 6), s));
            }
            Spread(signs);
            // What waits for the team, low in the middle: the first weeks' goals (Core HomeNext.Goal).
            var next = HomeNext.Goal(G);
            // IMGUI gives a tap to the first button drawn under it: the next step's own line, then the lettering, then the buildings, nearest first.
            float tap = Mathf.Max(44, Ui.Tap);
            foreach (var (r, _, s) in signs) if (s.Id == goal)
                {
                    var hit = Tall(new Rect(r.x, r.y + 21, r.width, r.height - 21), tap * 0.8f, 0f); HomeCta = hit;
                    if (Ui.Button(hit, "", Ui.Kind.Ghost)) GoNext();
                }
            foreach (var (r, _, s) in signs) if (Ui.Button(Tall(r, tap, 0.5f), "", Ui.Kind.Ghost)) s.Go();
            foreach (var (r, _, s) in signs) if (_chestSince.ContainsKey(s.Id) && Ui.Button(ChestRect(s.Id), "", Ui.Kind.Ghost)) { s.Go(); break; }
            for (int i = signs.Count - 1; i >= 0; i--) if (signs[i].body.height > 8 && Ui.Button(signs[i].body, "", Ui.Kind.Ghost)) signs[i].s.Go();
            if (next.kind != GoalKind.None)
            {
                var line = new Rect(area.center.x - 160, area.yMax - 22, 320, 20); bool free = true;
                foreach (var (r, _, _) in signs) if (r.Overlaps(line)) free = false;
                if (free) { Lettering(line, next.text, 13, Palette.Text, false); if (Ui.Button(line, "", Ui.Kind.Ghost)) GoGoal(next.kind, next.heroUid); }
            }
            DrawChests();
            foreach (var (r, _, s) in signs)
            {
                float beat = s.Id == goal && !Access.ReduceMotion ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.4f) : 0.5f;
                Lettering(new Rect(r.x, r.y, r.width, 23), s.Name, (int)SignPx, s.Id == goal ? Color.Lerp(WayInk, Color.white, beat * 0.6f) : new Color(1f, 0.95f, 0.85f), true);
                if (s.Note != null) Lettering(new Rect(r.x, r.y + 21, r.width, 17), s.Note, (int)NotePx, s.Lit ? Palette.Gold : s.Id == goal ? WayInk : new Color(0.80f, 0.79f, 0.84f), false);
                if (s.Badge > 0) Ui.Badge(new Vector2(r.xMax + 2, r.y + 4), s.Badge);
            }
        }
        static Rect Tall(Rect r, float h, float from) { if (r.height < h) { r.y -= (h - r.height) * from; r.height = h; } return r; }
        static float SerifW(string s, float px) => (float)Ui.MeasureText(s, (int)px) * 1.16f;

        // Letters straight on the picture: a soft dark cloud behind them and a hard edge under them, so they read over fire and snow.
        static Texture2D _cloud;
        static void Lettering(Rect r, string text, int px, Color c, bool serif, bool cloud = true, TextAnchor side = TextAnchor.MiddleCenter)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (cloud) Cloud(new Rect(r.x - 12, r.y - 5, r.width + 24, r.height + 10), 0.74f);
            var ink = new Color(0.03f, 0.015f, 0.03f, 0.9f);
            foreach (var (dx, dy) in Edge) Ui.Text(new Rect(r.x + dx, r.y + dy, r.width, r.height), text, px, ink, FontStyle.Bold, side, false, serif);
            Ui.Text(r, text, px, c, FontStyle.Bold, side, false, serif);
        }
        static void Cloud(Rect r, float alpha)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_cloud == null)
            {
                const int n = 64; _cloud = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "TownCloud", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1; _cloud.SetPixel(x, y, new Color(0.02f, 0.015f, 0.04f, Mathf.Pow(Mathf.Clamp01(1 - dx * dx), 1.5f) * Mathf.Pow(Mathf.Clamp01(1 - dy * dy), 1.5f))); }
                _cloud.Apply();
            }
            var was = GUI.color; GUI.color = new Color(1, 1, 1, was.a * alpha); GUI.DrawTexture(r, _cloud); GUI.color = was;
        }
        static readonly (float, float)[] Edge = { (0, 1.4f), (0.9f, 0.6f), (-0.9f, 0.6f) };

        // Where signs would touch, each pair moves apart the short way.
        void Spread(List<(Rect plate, Rect body, TownSign s)> l)
        {
            const float gap = 3;
            for (int pass = 0; pass < 10; pass++)
            {
                bool moved = false;
                for (int i = 0; i < l.Count; i++)
                    for (int k = i + 1; k < l.Count; k++)
                    {
                        Rect a = l[i].plate, b = l[k].plate;
                        float dx = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) + gap, dy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) + gap;
                        if (dx <= 0.1f || dy <= 0.1f) continue;
                        moved = true;
                        if (dx < dy) { float s = a.center.x < b.center.x ? 0.5f : -0.5f; a.x -= dx * s; b.x += dx * s; }
                        else { float s = a.center.y < b.center.y ? 0.5f : -0.5f; a.y -= dy * s; b.y += dy * s; }
                        l[i] = (InTown(a), l[i].body, l[i].s); l[k] = (InTown(b), l[k].body, l[k].s);
                    }
                if (!moved) return;
            }
        }
        Rect InTown(Rect r)
        {
            r.x = Mathf.Clamp(r.x, _townArea.x, _townArea.xMax - r.width); r.y = Mathf.Clamp(r.y, _townArea.y, _townArea.yMax - r.height);
            return r;
        }
    }
}
