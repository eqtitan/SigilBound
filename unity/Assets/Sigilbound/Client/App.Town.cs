// Home as a town (docs/sigilbound/art/TOWN.md): the buildings are the menus. Each place in Core/Town.cs carries a name
// plate, what waits there and a tap area over the building; the bottom bar and the gold button stay where they were.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        TownView _town; string _townFit = ""; Rect _townArea;
        public static string TownSeason;   // the admin menu's and the tours' choice; null = by the date
        // Home in landscape, unless a tour is posing heroes in the arena.
        bool TownOn => Screen == ScreenId.Home && Ui.Landscape && !_shotNoUi && _shotLineup == null;

        // Every frame: the town stands while Home is open.
        bool UpdateTown()
        {
            if (!TownOn) { _town?.Hide(); _townFit = ""; return false; }   // the next screen may set its own camera
            _town ??= new TownView(Arena);
            _town.Show(Quality.I == null ? 2 : Mathf.Clamp(Quality.I.Tier, 0, 3), TownSeason ?? Town.Season(System.DateTime.Now)); _town.Tick();
            if (!_town.Shown || _townArea.width <= 0) return _town.Shown;
            var b = NdcBox(_townArea.x, _townArea.y, _townArea.xMax, _townArea.yMax); float aspect = Arena.Cam.aspect;
            string key = $"{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}";
            if (key != _townFit || !Arena.TeamView.HasValue)
            {
                _townFit = key; var v = BattleLine.Fit(Town.MustSee(), 0, Town.Pitch, Town.Fov, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
                Arena.TeamView = (Arena.ToUnity(v.Eye), Arena.ToUnity(v.Target), Town.Fov); _teamFitKey = "";
            }
            return true;
        }

        // A point of the town in layout units.
        Vector2 TownPoint(float x, float y, float z)
        {
            var p = Arena.Cam.WorldToScreenPoint(new Vector3(x, y, z));
            return new Vector2(p.x / Ui.Scale - Ui.Offset, (UnityEngine.Screen.height - p.y) / Ui.Scale);
        }

        struct TownSign { public string Name, Note; public bool Lit; public int Badge; public System.Action Go; }

        TownSign SignOf(string id)
        {
            string Nav(ScreenId s, string other) { foreach (var i in NavItems) if (i.id == s) return i.label; return other; }
            switch (id)
            {
                case "battle": return new TownSign { Name = Nav(ScreenId.Modes, "Battle"), Go = () => NavGo(ScreenId.Modes) };
                case "heroes": return new TownSign { Name = Nav(ScreenId.Heroes, "Heroes"), Go = () => NavGo(ScreenId.Heroes) };
                case "summon": return new TownSign { Name = Nav(ScreenId.Summon, "Summon"), Go = () => NavGo(ScreenId.Summon) };
                case "trials": return new TownSign { Name = Nav(ScreenId.Trials, "Trials"), Badge = NavBadge(ScreenId.Trials), Go = () => NavGo(ScreenId.Trials) };
#if !SB_STORE
                case "news": return new TownSign { Name = Nav(ScreenId.Friends, "News"), Badge = NavBadge(ScreenId.Friends), Go = () => NavGo(ScreenId.Friends) };
#endif
                case "market": return new TownSign { Name = "Lantern Market", Go = OpenMarket };
                case "help": return new TownSign { Name = "How to play", Go = ShowHelp };
                case "achievements": return new TownSign { Name = "Achievements", Badge = G.AchReadyCount, Go = () => Go(ScreenId.Achievements) };
                case "calendar": return new TownSign { Name = "Login Calendar", Badge = G.LoginAvailable ? 1 : 0, Note = G.LoginAvailable ? $"Day {G.CalendarShownDay} · Claim" : "Tomorrow in " + Clock(HomeNext.ResetIn(G.Now())), Lit = G.LoginAvailable, Go = OpenCalendar };
                case "titan":
                    int tries = G.S.daily.titanTries;
                    return new TownSign { Name = "The Titan", Note = tries == 0 ? "Back in " + Clock(HomeNext.ResetIn(G.Now())) : tries == 1 ? "1 try left" : $"{tries} tries left", Lit = tries > 0, Go = () => Go(ScreenId.Titan) };
                case "quests":
                    int done = 0, ready = PeriodQuestsReady;
                    foreach (var q in GameData.DailyQuests) { if (G.QuestClaimed(q.Id)) done++; else if (G.QuestProgress(q.Id) >= q.Goal) ready++; }
                    return new TownSign { Name = "Quests", Badge = ready, Note = done == GameData.DailyQuests.Length ? "New in " + Clock(HomeNext.ResetIn(G.Now())) : $"{done} of {GameData.DailyQuests.Length} today", Lit = ready > 0, Go = OpenQuests };
            }
            return default;
        }
        static string Clock(System.TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : $"{Mathf.Max(1, t.Minutes)}m";

        // This frame's signs, for taps and for the tours' check (TownLine).
        readonly List<(Rect plate, Rect body, TownSign s)> _townSigns = new List<(Rect, Rect, TownSign)>();
        Rect _townCta;
#if SB_STORE
        static readonly int TownSignCount = Town.Places.Length - 1;   // no News page, so the red house has no sign
#else
        static readonly int TownSignCount = Town.Places.Length;
#endif
        // The display matrix's line for the town: every sign on screen, none over another or over the gold button.
        string TownLine()
        {
            var bad = new List<string>();
            for (int i = 0; i < _townSigns.Count; i++)
            {
                var a = _townSigns[i];
                if (a.plate.Overlaps(_townCta)) bad.Add(a.s.Name + " on the button");
                if (a.plate.xMin < _townArea.xMin - 8 || a.plate.xMax > _townArea.xMax + 8 || a.plate.yMin < _townArea.yMin - 4 || a.plate.yMax > _townArea.yMax + 8) bad.Add(a.s.Name + " off the edge");
                for (int k = i + 1; k < _townSigns.Count; k++) if (a.plate.Overlaps(_townSigns[k].plate)) bad.Add(a.s.Name + " on " + _townSigns[k].s.Name);
            }
            return $"signs={_townSigns.Count} eye={(Arena.TeamView.HasValue ? Arena.TeamView.Value.eye.ToString("0.0") : "-")}{(_townSigns.Count != TownSignCount || bad.Count > 0 ? " BROKEN " + string.Join(" | ", bad) : " ok")}";
        }

        void DrawTown(Rect area)
        {
            _townArea = new Rect(area.x + 6, area.y + 2, area.width - 12, area.height - 8);
            if (_town == null || !_town.Shown || Arena.Cam == null) return;
            float tap = Mathf.Max(44, Ui.Tap);
            // the gold button, bottom right: the next best thing to do, as before
            float cw = Mathf.Clamp(area.width * 0.22f, 200, 300), ch = Mathf.Max(56, tap + 8);
            var cta = new Rect(area.xMax - cw - 10, area.yMax - ch - 8, cw, ch);
            HomeContinue(cta); _townCta = cta;


            var plates = _townSigns; plates.Clear();
            foreach (var p in Town.Places)
            {
                var s = SignOf(p.Id); if (s.Name == null) continue;
                var foot = TownPoint(p.X, 0, p.Z - p.Foot); var l = TownPoint(p.X - p.HalfW, 0, p.Z); var r = TownPoint(p.X + p.HalfW, 0, p.Z); var top = TownPoint(p.X, p.Top, p.Z);
                float w = Mathf.Max(64, (float)Ui.MeasureText(s.Name, 13) * 1.06f + 26); if (s.Note != null) w = Mathf.Max(w, (float)Ui.MeasureText(s.Note, 11) + 22);
                float h = s.Note != null ? 38 : 24;
                var plate = InTown(new Rect(foot.x - w / 2, foot.y - 8, w, h), area, cta);
                plates.Add((plate, Rect.MinMaxRect(l.x, Mathf.Max(area.y, top.y), r.x, plate.y), s));
            }
            Spread(plates, area, cta);
            // plates first (IMGUI gives a tap to the first button drawn under it), then the buildings behind them, nearest first
            foreach (var (plate, _, s) in plates) DrawTownPlate(plate, s, tap);
            for (int i = plates.Count - 1; i >= 0; i--) if (plates[i].body.height > 8 && !plates[i].body.Overlaps(cta) && Ui.Button(plates[i].body, "", Ui.Kind.Ghost)) plates[i].s.Go();
            // the goal line, over the button; last, so its tap area never takes a sign's
            var (kind, _, _) = HomeNext.Goal(G);
            if (kind != GoalKind.None)
            {
                var line = new Rect(cta.x, cta.y - 22, cta.width, 20);
                foreach (var t in plates) if (t.plate.Overlaps(line)) { line = new Rect(area.x + 8, area.y + 6, area.width * 0.4f, 20); break; }   // no room: the top corner is free
                HomeSubtitleLine(line, 12);
            }
        }

        // On a tablet the town is small and its signs touch: each pair moves apart the short way.
        static void Spread(List<(Rect plate, Rect body, TownSign s)> l, Rect area, Rect cta)
        {
            const float gap = 4;
            for (int pass = 0; pass < 8; pass++)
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
                        l[i] = (InTown(a, area, cta), l[i].body, l[i].s); l[k] = (InTown(b, area, cta), l[k].body, l[k].s);
                    }
                if (!moved) return;
            }
        }
        static Rect InTown(Rect r, Rect area, Rect cta)
        {
            r.x = Mathf.Clamp(r.x, area.x + 4, area.xMax - r.width - 4); r.y = Mathf.Clamp(r.y, area.y + 4, area.yMax - r.height - 4);
            if (r.Overlaps(cta)) r.y = cta.y - r.height - 6;
            return r;
        }

        void DrawTownPlate(Rect r, TownSign s, float tap)
        {
            var hit = r; if (hit.height < tap) { hit.y -= (tap - hit.height) / 2; hit.height = tap; }
            bool go = Ui.Button(hit, "", Ui.Kind.Ghost);
            Ui.Round(r, new Color(0.05f, 0.045f, 0.085f, 0.86f), s.Lit ? Palette.Gold : new Color(0.62f, 0.5f, 0.3f, 0.75f), 7);
            Ui.Text(new Rect(r.x + 6, r.y + 2, r.width - 12, 20), s.Name, 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (s.Note != null) Ui.Text(new Rect(r.x + 6, r.y + 19, r.width - 12, 16), s.Note, 11, s.Lit ? Palette.Gold : Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
            if (s.Badge > 0) Ui.Badge(new Vector2(r.xMax - 2, r.y + 1), s.Badge);
            if (go) s.Go();
        }
    }
}
