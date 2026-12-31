using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // Team setup on a wide screen (rects: Core/MenuLayout.TeamPage). The team itself stands there, live and in the gear it wears; the
    // foes are faces over it, the roster is a grid of faces, and Battle is the one lit button. It was four small cards, an element
    // wheel, three empty preset boxes and nine framed chips over a dimmed scene.
    public sealed partial class App
    {
        Vector2 _pickScroll;
        Vector4? _prepBox; string _prepFitKey = "";
        (int uid, float t0) _prepNew;                       // who was picked last (light rises at their feet)
        const float PrepStep = 1.5f, PrepHalfW = 0.76f, PrepTop = 2.2f, PrepZ = 0.4f, PrepNewSecs = 0.8f, PrepSlide = 7f, PrepStudio = 0.85f;

        bool PrepStage => Screen == ScreenId.Prep && Ui.Landscape && _shotLineup == null && !_shotNoUi;
        static Vector3 PrepSpot(int i) => new Vector3((i - 1.5f) * PrepStep, 0, PrepZ);

        // A soft light behind the team and on the ground at their feet, so dark outfits stand out from a night sky (L104).
        GameObject _prepHalo, _prepPool;
        void PrepGlow(bool on)
        {
            if (!on) { if (_prepHalo) _prepHalo.SetActive(false); if (_prepPool) _prepPool.SetActive(false); return; }
            if (!_prepHalo) { _prepHalo = BackdropQuad("PrepHalo", RadialTexture(false, HaloGroundV)); }
            bool dark = Arena.Light != null && BattleLight.NightLook(Arena.Light.Night, Arena.Layout?.Biome?.DarkSky ?? false);   // by day the scene is light enough: a hint only
            Materials.SetBase(_prepHalo.GetComponent<Renderer>().sharedMaterial, new Color(0.42f, 0.5f, 0.68f, dark ? 0.75f : 0.25f));
            if (!_prepPool) { _prepPool = BackdropQuad("PrepPool", RadialTexture(true, -1f)); Materials.SetBase(_prepPool.GetComponent<Renderer>().sharedMaterial, new Color(1f, 0.86f, 0.62f, 0.5f)); }
            _prepHalo.SetActive(true); _prepPool.SetActive(true);
            var mid = new Vector3(0, 0, PrepZ); var away = Vector3.ProjectOnPlane(mid - Arena.Cam.transform.position, Vector3.up).normalized;
            _prepHalo.transform.SetPositionAndRotation(mid + Vector3.up * 1.3f + away * 2.2f, Quaternion.LookRotation(away));
            _prepHalo.transform.localScale = new Vector3(4 * PrepStep + 6f, 6f, 1f);
            _prepPool.transform.SetPositionAndRotation(mid + Vector3.up * 0.015f, Quaternion.Euler(90, 0, 0));
            _prepPool.transform.localScale = new Vector3(4 * PrepStep + 2f, 3.2f, 1f);
        }

        // Every frame: the view that holds four places, whoever stands on them, so it never moves when the team changes.
        bool UpdatePrepCamera()
        {
            if (!PrepStage || _prepBox == null) { _prepFitKey = ""; PrepGlow(false); return false; }
            // Picking heroes is a presentation screen: they stand in the hero page's studio light, not in the hour outside (L316).
            UpdateStudioLight(PrepStudio); UpdateBackdrop(false); PrepGlow(true);
            var b = _prepBox.Value; float aspect = Arena.Cam.aspect; string key = $"{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}";
            if (key != _prepFitKey || !Arena.TeamView.HasValue)
            {
                _prepFitKey = key; _teamFitKey = "";
                var pts = new List<V3>();
                for (int i = 0; i < 4; i++) { var s = PrepSpot(i); foreach (float k in new[] { -PrepHalfW, PrepHalfW }) { pts.Add(new V3(s.x + k, 0, s.z)); pts.Add(new V3(s.x + k, PrepTop, s.z)); } }
                var view = BattleLine.Fit(pts, 0, 5, TeamFov, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
                Arena.TeamView = (Arena.ToUnity(view.Eye), Arena.ToUnity(view.Target), TeamFov);
            }
            var eye = Arena.TeamView.Value.eye;
            Arena.ClearStage(new Vector3(0, 0, PrepZ), eye, PrepTop, 3 * PrepStep);
            for (int i = 0; i < _lineup.Count && i < 4; i++)
            {
                if (!_lineup[i]) continue;
                var to = PrepSpot(i); var at = Access.ReduceMotion ? to : Vector3.MoveTowards(_lineup[i].Home, to, Time.deltaTime * PrepSlide);
                var look = eye - at; look.y = 0; var face = Quaternion.LookRotation(look);
                if ((at - _lineup[i].Home).sqrMagnitude > 1e-8f || Quaternion.Angle(face, _lineup[i].transform.rotation) > 0.5f) _lineup[i].ShiftTo(at, face);
            }
            return true;
        }

        // Where place i is on the page, in layout units.
        float PrepX(Box stage, int i)
        {
            if (!Arena.TeamView.HasValue) return stage.X + stage.W * (i + 0.5f) / 4;
            var q = Arena.Cam.WorldToScreenPoint(PrepSpot(i)); return Mathf.Clamp(q.x / Ui.Scale - Ui.Offset, stage.X, stage.XMax);
        }

        // The plates stand right under the heroes' feet (on a tall screen the team is held by its width and stands higher).
        float PrepFeet(MenuLayout.TeamPageRects L)
        {
            if (!Arena.TeamView.HasValue) return L.Plates.Y;
            var q = Arena.Cam.WorldToScreenPoint(PrepSpot(0)); return Mathf.Clamp((UnityEngine.Screen.height - q.y) / Ui.Scale + 4, L.Heroes.Y + 60, L.Plates.Y);
        }

        void DrawPrepWide(Rect area)
        {
            float tap = Mathf.Max(44, Ui.Tap);
            var team = G.Team; var waves = PrepWaves(); var L = MenuLayout.TeamPage(Ui.ToBox(area), tap, waves?.Count ?? 1, waves?.Sum(w => w.Count) ?? 1);
            _prepBox = NdcBox(L.Heroes.X, L.Heroes.Y, L.Heroes.XMax, L.Heroes.YMax);
            var theirs = waves == null ? new List<Element> { TitanElement(DateTime.Now) } : waves.SelectMany(w => w).Select(e => e.El).ToList();

            // ---- header ----
            if (Ui.BackButton(Ui.ToRect(L.Back))) { GoBack(); return; }
            var tr = Ui.ToRect(L.Title); tr = new Rect(tr.x, tr.center.y - 22, tr.width, 44); string title = PrepTitle();
            string about = PrepSub(waves), power = Ui.ColorTag(Loc.F("prep.power", "Your power {n}", ("n", Ui.Fmt(G.TeamPower))), Palette.Gold), sub = $"{about} · {power}"; int ts = Ui.FitSize(title, tr.width - 20, 17, 12, true);
            bool apart = Ui.Label(12).CalcSize(new GUIContent(sub)).x > tr.width - 12; if (apart) sub = about;   // a narrow screen: the power stands over the team
            float back = Mathf.Min(tr.width, Mathf.Max(Ui.Label(ts, null, FontStyle.Bold, TextAnchor.MiddleLeft, false, true).CalcSize(new GUIContent(title)).x, Ui.Label(12).CalcSize(new GUIContent(sub)).x) + 22);
            Ui.Round(new Rect(tr.x - 10, tr.y, back, tr.height), new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 12);
            Ui.Text(new Rect(tr.x, tr.y + 2, tr.width - 10, 24), title, ts, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(tr.x, tr.y + 25, tr.width - 10, 18), sub, 12, Palette.Hex("#e0d6c4"));
            bool brief = L.Tools[0].W < MenuLayout.PrepToolW;   // a narrow screen: one word each
            if (PrepTool(Ui.ToRect(L.Tools[0]), Icon.Crown, brief ? Loc.T("prep.best.short", "Best") : Loc.T("prep.best", "Best team"))) { G.TeamBest(); Save(); Toast(Loc.T("prep.best.done", "Strongest 4 heroes selected")); }
            if (PrepTool(Ui.ToRect(L.Tools[1]), Icon.Shield, brief ? Loc.T("prep.equip.short", "Equip") : Loc.T("gear.auto", "Auto-equip"))) { G.AutoEquipTeam(); Save(); Toast(Loc.T("prep.equip.done", "Best gear equipped on your team")); }
            if (PrepTool(Ui.ToRect(L.Tools[2]), Icon.Friends, brief ? Loc.T("prep.saved.short", "Saved") : Loc.T("prep.saved", "Saved teams"))) SavedTeams();

            PrepFoes(Ui.ToRect(L.Foes), waves, team, theirs);
            PrepTeam(L, team, theirs);
            if (apart) Ui.TextOnArt(new Rect(L.Foes.X + 10, L.Foes.YMax + 3, L.Heroes.W - 20, 20), power, 12, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            PrepRoster(L, team, theirs, tap);
            PrepCta = Ui.ToRect(L.Go);
            if (Ui.Button(PrepCta, PrepGoLabel(), Ui.Kind.Primary, 18, PrepCanGo())) PrepGo();
        }

        // A page's tool: a lit mark and a word, no frame.
        static bool PrepTool(Rect r, Icon icon, string label, bool on = false, bool dim = false)
        {
            var d = new Rect(r.x, r.center.y - 15, 30, 30);
            Ui.TextOnArt(new Rect(d.xMax + 5, r.center.y - 12, r.xMax - d.xMax - 5, 24), label, 12, on ? Palette.Gold : dim ? Palette.Dim : Palette.Hex("#f3e3c3"), FontStyle.Bold, TextAnchor.MiddleLeft);
            if (on) Motion.Glow(d.center, 56, Palette.Gold, 0.55f);
            Ui.Dot(d, on ? Palette.Hex("#3a2c14") : new Color(0.04f, 0.03f, 0.06f, 0.85f), on ? Palette.Gold : dim ? Palette.Line : Palette.Trim); Icons.Draw(new Rect(d.x + 7, d.y + 7, 16, 16), icon, dim ? Palette.Dim : Palette.Hex("#ffe7b0"));
            return Ui.Button(r, "", Ui.Kind.Ghost);
        }

        // Over all the foes: 1 when this element beats more of them than beat it, -1 the other way round, 0 when it comes out even.
        static int Matchup(Element mine, List<Element> theirs) => Math.Sign(theirs.Count(e => ElementMultiplier(mine, e) > 1) - theirs.Count(e => ElementMultiplier(e, mine) > 1));
        static void MatchMark(Rect r, int m)
        {
            if (m == 0) return;
            var c = m > 0 ? Palette.Good : Palette.Bad;   // an arrow up or down as well as green or red (UX review #4)
            Ui.Dot(r, m > 0 ? Palette.Hex("#123d22") : Palette.Hex("#45161a"), c);
            Icons.Draw(new Rect(r.x + r.width * 0.2f, r.y + r.height * 0.2f, r.width * 0.6f, r.height * 0.6f), m > 0 ? Icon.Climb : Icon.Fall, c);
        }

        // ---- who waits there ----
        void PrepFoes(Rect r, List<List<EnemySpec>> waves, List<HeroSave> team, List<Element> theirs)
        {
            Ui.Round(r, new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 12);
            var info = new Rect(r.xMax - 48, r.y, 48, Mathf.Min(r.height, MenuLayout.FoesH)); float x = r.x + 10, room = info.x - x; bool stacked = r.height > MenuLayout.FoesH + 1;
            if (RoadArrow(info, Icon.Info)) ElementHelp(team, theirs);
            if (waves == null)
            {
                var el = TitanElement(DateTime.Now);
                Ui.ElementBadge(new Rect(x + 4, r.center.y - 20, 40, 40), el, Palette.Gold);
                Ui.Text(new Rect(x + 56, r.y, room - 60, r.height), Loc.F("prep.titan", "{element} Titan", ("element", el)), 18, Palette.Text, FontStyle.Bold);
                return;
            }
            float label = waves.Count > 1 ? 38 : 0; int foes = stacked ? waves.Max(w => w.Count) : waves.Sum(w => w.Count); float ew = Mathf.Min(84, (room - label * (stacked ? 1 : waves.Count)) / foes), d = Mathf.Min(38, ew - 6);
            // Nine foes on a phone: a name would be cut to a few letters, so each wave stands as a group of faces under its number.
            bool names = !waves.SelectMany(w => w).Any(e => Ui.Label(11, null, FontStyle.Bold).CalcSize(new GUIContent(e.Template.ShortName)).x > ew - 2);
            if (!names && !stacked && waves.Count > 1)
            {
                float cell = room / waves.Count;
                for (int w = 0; w < waves.Count; w++)
                {
                    int n = waves[w].Count; float fd = Mathf.Clamp((cell - 8) / n - 2, 26, 38), step = n > 1 ? Mathf.Min(fd + 3, (cell - 6 - fd) / (n - 1)) : 0, fx = x + cell * (w + 0.5f) - (fd + step * (n - 1)) / 2, badge = fd < 32 ? 13 : 16;
                    Ui.Text(new Rect(x + cell * w, r.y + 3, cell, 15), Loc.F("prep.waveN", "Wave {n}", ("n", w + 1)), 11, Palette.Dim, FontStyle.Bold, TextAnchor.MiddleCenter);
                    foreach (var e in waves[w])
                    {
                        var f = new Rect(fx, r.y + 19 + (38 - fd) / 2, fd, fd);
                        RoadFace(f, e, e.Boss ? Palette.Gold : Palette.Element(e.El), 1, 2);
                        Ui.ElementBadge(new Rect(f.x - 3, f.yMax - badge + 3, badge, badge), e.El);
                        if (e.Boss) Icons.Draw(new Rect(f.xMax - 9, f.y - 4, 13, 11), Icon.Crown, Palette.Gold);
                        fx += step;
                    }
                }
                return;
            }
            for (int w = 0; w < waves.Count; w++)
            {
                if (stacked) { r.height = MenuLayout.FoesH; if (w > 0) r.y += MenuLayout.FoesH; x = r.x + 10; }   // a narrow screen: one wave to a line
                if (label > 0)
                {
                    Ui.Text(new Rect(x, r.y + 12, label, 16), Loc.T("prep.wave", "Wave"), 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
                    Ui.Text(new Rect(x, r.y + 26, label, 20), (w + 1).ToString(), 16, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
                }
                x += label;
                foreach (var e in waves[w])
                {
                    var f = new Rect(x + ew / 2 - d / 2, names ? r.y + 5 : r.center.y - d / 2, d, d);
                    RoadFace(f, e, e.Boss ? Palette.Gold : Palette.Element(e.El), 1, 2);
                    Ui.ElementBadge(new Rect(f.x - 6, f.yMax - 15, 17, 17), e.El);
                    if (e.Boss) Icons.Draw(new Rect(f.xMax - 9, f.y - 3, 15, 13), Icon.Crown, Palette.Gold);
                    if (names) Ui.Text(new Rect(x + 1, r.yMax - 17, ew - 2, 15), e.Template.ShortName, 11, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                    x += ew;
                }
            }
        }

        void ElementHelp(List<HeroSave> team, List<Element> theirs) => Modal(Loc.T("prep.elements", "Who beats whom"), 300, b =>
        {
            float t = Mathf.Max(44, Ui.Tap), s = Mathf.Min(b.width, b.height - t - 34);
            DrawElementWheel(new Rect(b.center.x - s / 2, b.y - 4, s, s), new HashSet<Element>(team.Select(h => Hero(h.id).Element)), new HashSet<Element>(theirs));
            Ui.Text(new Rect(b.x, b.y + s + 2, b.width, 18), $"{Ui.ColorTag("gold", Palette.Gold)} ring = your team · {Ui.ColorTag("red", Palette.Bad)} ring = foes", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
            if (Ui.ButtonRow(new Rect(b.x, b.yMax - t, b.width, t), new[] { (Loc.T("common.close", "Close"), UiRole.Primary, true) }) == 0) CloseModal();
        });

        // ---- the four places ----
        void PrepTeam(MenuLayout.TeamPageRects L, List<HeroSave> team, List<Element> theirs)
        {
            LoadingPlaceholder.DrawLineup(Arena.Cam, _lineup);   // soft cards where heroes are still loading
            float step = (PrepX(L.Stage, 3) - PrepX(L.Stage, 0)) / 3, pw = Mathf.Min(step - 4, 150), t = Motion.Now, py = PrepFeet(L);
            for (int i = 0; i < 4; i++)
            {
                float cx = PrepX(L.Stage, i); var p = new Rect(cx - pw / 2, py, pw, L.Plates.H); var spot = new Rect(cx - step / 2, L.Heroes.Y, step, p.yMax - L.Heroes.Y);
                if (i >= team.Count)
                {
                    if (i < _lineup.Count || _lineup.Any(v => v && v.Home.x > PrepSpot(i).x - PrepStep * 0.6f)) continue;   // somebody is still on the way out of this place
                    float k = Access.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(t * 2.4f + i); var o = new Rect(cx - 21, p.y - 54, 42, 42); bool next = i == team.Count;
                    if (next) Motion.Glow(o.center, 100, Palette.Gold, 0.3f + 0.25f * k);
                    Ui.Dot(o, new Color(0.04f, 0.03f, 0.06f, 0.6f), next ? Palette.Gold : Palette.Bronze); Icons.Draw(new Rect(cx - 9, o.center.y - 9, 18, 18), Icon.Plus, next ? Palette.Gold : Palette.Bronze);
                    if (next) Ui.TextOnArt(new Rect(p.x, p.y, p.width, 20), Loc.T("prep.pick", "Pick a hero"), 12, Palette.Text);
                    continue;
                }
                var h = team[i]; var d = Hero(h.id); var rare = Palette.Rarity(d.Rarity);
                if (_prepNew.uid == h.uid && t - _prepNew.t0 < PrepNewSecs)
                {
                    float k = (t - _prepNew.t0) / PrepNewSecs; Motion.Shine(new Vector2(cx, p.y - 6), 90 + 120 * k, t, Color.Lerp(Color.white, rare, k), 1.2f * (1 - k));
                }
                Ui.Round(p, new Color(0.04f, 0.03f, 0.06f, 0.74f), null, 10);
                var was = GUI.color; GUI.color = new Color(rare.r, rare.g, rare.b, was.a); Motion.Beam(new Rect(p.x + 6, p.y - 1, p.width - 12, 2)); GUI.color = was;
                int m = Matchup(d.Element, theirs); float side = m == 0 ? 0 : 20;
                Ui.ElementBadge(new Rect(p.x + 4, p.y + 3, 17, 17), d.Element); MatchMark(new Rect(p.xMax - 20, p.y + 3, 16, 16), m);
                Ui.Text(new Rect(p.x + 24, p.y + 2, p.width - 28 - side, 19), d.ShortName, 13, Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(p.x + 6, p.y + 19, p.width - 10, 16), (p.width < 112 ? "" : Ui.ColorTag(h.stars + "★", Palette.Gold) + " ") + $"Lv {h.level} · {Ui.Fmt(G.Power(h))}", 11, Palette.Hex("#d6c7a6"));
                if (Ui.Button(spot, "", Ui.Kind.Ghost)) { G.S.team.Remove(h.uid); Save(); Sound.I?.Play(UiAudio.Tap); }
            }
        }

        // ---- everyone you have ----
        void PrepRoster(MenuLayout.TeamPageRects L, List<HeroSave> team, List<Element> theirs, float tap)
        {
            Ui.Round(Ui.ToRect(L.Panel), new Color(0.045f, 0.035f, 0.07f, 0.86f), Palette.Trim, 12);
            for (int i = 0; i < 6; i++)
            {
                var r = Ui.ToRect(L.Filters[i]); if (r.width < 1) continue; Element? el = i == 0 ? (Element?)null : Elements[i - 1]; bool on = _prepFilter == el; var c = new Rect(r.center.x - 17, r.center.y - 17, 34, 34);
                if (on) Motion.Glow(c.center, 64, el == null ? Palette.Gold : Palette.Element(el.Value), 0.6f);
                Ui.Dot(c, on ? Palette.Hex("#3a2c14") : new Color(0.04f, 0.03f, 0.06f, 0.8f), on ? Palette.Gold : Palette.Line);
                if (el == null) Ui.Text(c, Loc.T("prep.all", "All"), 12, on ? Palette.Gold : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                else Icons.Draw(new Rect(c.x + 8, c.y + 8, 18, 18), Icons.ForElement(el.Value), Palette.Element(el.Value));
                if (Ui.Button(r, "", Ui.Kind.Ghost)) { _prepFilter = on ? null : el; _pickScroll = Vector2.zero; }
            }
            string[] sorts = { "power", "level", "rarity" }; int so = Mathf.Max(0, Array.IndexOf(sorts, _sort)); var sr = Ui.ToRect(L.Sort);
            Icons.Draw(new Rect(sr.x + 6, sr.center.y - 7, 14, 14), Icon.Sort, Palette.Gold);
            Ui.Text(new Rect(sr.x + 24, sr.y, sr.width - 24, sr.height), so == 0 ? Loc.T("sort.power", "Power") : so == 1 ? Loc.T("sort.level", "Level") : Loc.T("sort.rarity", "Rarity"), 13, Palette.Text, FontStyle.Bold);
            if (Ui.Button(sr, "", Ui.Kind.Ghost)) { _sort = sorts[(so + 1) % 3]; _pickScroll = Vector2.zero; }

            var list = SortedHeroes().Where(h => _prepFilter == null || Hero(h.id).Element == _prepFilter).ToList(); var view = Ui.ToRect(L.Grid);
            float content = list.Count == 0 ? 0 : MenuLayout.RosterTile(L.Grid.W, list.Count - 1).YMax + 6;
            _pickScroll = Scroller.Begin(view, _pickScroll, content);
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i]; var d = Hero(h.id); var r = Ui.ToRect(MenuLayout.RosterTile(L.Grid.W, i)); bool inTeam = G.S.team.Contains(h.uid);
                float s = r.height - MenuLayout.RosterLabelH - 6; var f = new Rect(r.center.x - s / 2, r.y + 4, s, s); var rare = Palette.Rarity(d.Rarity);
                if (inTeam) Motion.Glow(f.center, s * 1.5f, Palette.Gold, 0.6f);
                Ui.Dot(new Rect(f.x - 2, f.y - 2, s + 4, s + 4), rare); Ui.Dot(f, Palette.Bg);
                if (!Portraits.Round(f, d.Id, inTeam ? 0.55f : 1)) Ui.ElementBadge(new Rect(f.center.x - 12, f.center.y - 12, 24, 24), d.Element);
                if (inTeam) Icons.Draw(new Rect(f.center.x - 11, f.center.y - 11, 22, 22), Icon.Check, Palette.TrimHi);
                Ui.ElementBadge(new Rect(f.x - 5, f.yMax - 15, 18, 18), d.Element); MatchMark(new Rect(f.xMax - 13, f.yMax - 15, 16, 16), Matchup(d.Element, theirs));
                Ui.Text(new Rect(r.x - 2, f.yMax + 2, r.width + 4, 15), d.ShortName, 11, inTeam ? Palette.Gold : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(r.x - 2, f.yMax + 15, r.width + 4, 14), _sort == "level" ? $"{Ui.ColorTag(h.stars + "★", Palette.Gold)} Lv {h.level}" : Ui.Fmt(G.Power(h)), 11, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.MiddleCenter);
                if (!Ui.Button(r, "", Ui.Kind.Ghost)) continue;
                if (inTeam) G.S.team.Remove(h.uid);
                else if (G.S.team.Count < 4) { G.S.team.Add(h.uid); _prepNew = (h.uid, Motion.Now); }
                else Toast(Loc.T("prep.full", "Team is full (4). Tap a team member to remove them."));
                Save(); Sound.I?.Play(UiAudio.Tap);
            }
            Scroller.End();
            if (content > view.height + 1) ScrollFade(view, _pickScroll.y, content);
        }

        // The three saved teams, as faces.
        void SavedTeams()
        {
            float t = Mathf.Max(44, Ui.Tap), row = Mathf.Max(56, t + 8);
            Modal(Loc.T("prep.saved", "Saved teams"), Game.TeamPresets * row + 50, b =>
            {
                for (int k = 0; k < Game.TeamPresets; k++)
                {
                    var r = new Rect(b.x, b.y + k * row, b.width, row - 6); var ph = G.PresetHeroes(k);
                    Ui.Text(new Rect(r.x + 4, r.y, 20, r.height), (k + 1).ToString(), 18, Palette.Gold, FontStyle.Bold);
                    for (int i = 0; i < 4; i++)
                    {
                        var f = new Rect(r.x + 28 + i * 44, r.center.y - 19, 38, 38);
                        if (i < ph.Count) { var d = Hero(ph[i].id); Ui.Dot(new Rect(f.x - 2, f.y - 2, 42, 42), Palette.Rarity(d.Rarity)); Portraits.Round(f, d.Id); }
                        else Ui.Dot(f, new Color(0, 0, 0, 0.35f), Palette.Line);
                    }
                    float bw = (r.width - 212 - 8) / 2; var save = new Rect(r.x + 212, r.center.y - t / 2, bw, t);
                    if (Ui.Button(save, Loc.T("prep.save", "Save"), Ui.Kind.Secondary, 14, G.Team.Count > 0)) { CloseModal(); AskSavePreset(k); return; }
                    if (Ui.Button(new Rect(save.xMax + 8, save.y, bw, t), Loc.T("prep.load", "Load"), Ui.Kind.Primary, 14, ph.Count > 0)) { CloseModal(); if (G.TeamLoad(k)) { Save(); Toast(Loc.F("prep.loaded", "Team {n} loaded", ("n", k + 1))); } return; }
                }
            }, 480);
        }
    }
}
