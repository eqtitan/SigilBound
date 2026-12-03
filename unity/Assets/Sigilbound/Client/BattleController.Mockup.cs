// MOCKUP (branch mockup/battle-layout-b, never merged; see Client/Mockup.cs). Only runs with -sbMockup.
// The battle side: diagonal staggered line-up, a camera fitted to it, one slim bar per unit, no turn strip, a soft ring
// under the acting hero, and a slim HUD (pause, round and timer, small Auto and speed, a top banner for skill names).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class BattleController
    {
        Vector3 _mockCentre;
        // Measured each repaint, for the mockup tour's SBMOCK line.
        public int MockBars { get; private set; }
        public int MockBarOnBody { get; private set; }
        public int MockBarOnBar { get; private set; }
        public int MockBodyAtEdge { get; private set; }
        public float MockMinHeroFrac { get; private set; }
        public float MockMinAllyFrac { get; private set; }
        public float MockMinFoeFrac { get; private set; }
        public float MockMinHeadGapPx { get; private set; }

        float MockHeight(Unit u, CharacterView v)
        {
            if (u.Titan) return TitanHeight(v) * 1.12f;
            float s = u.Boss ? (float)BattleLayout.BossWidth : 1f;
            // HeadTop sits at the top of the head (round 1 divided it by 0.87 and the bars floated ~60 px too high).
            return v != null && v.HeadTop ? Mathf.Max(1f, v.HeadTop.position.y - v.transform.position.y + 0.1f * s) : 2.0f * s;
        }

        // Titan fights keep the shipped close camera (owner, round 2); the team stands a little closer together (TitanSqueeze
        // toward its middle) and the camera backs off along its own line of sight only as far as needed for no hero to touch
        // the screen edge.
        const float TitanSqueeze = 0.8f;
        Vector3 TitanAllyPos(int i, List<double> widths, double maxW)
        {
            var p = Arena.Slot(true, i, widths, maxW);
            var mid = Arena.ToUnity(BattleLayout.TeamCentre);
            return new Vector3(mid.x + (p.x - mid.x) * TitanSqueeze, p.y, p.z);
        }

        // Before framing: where both sides stand, and the camera fitted to them (Arena.FrameBattle reads Mockup.BattleEye).
        void MockPrepare()
        {
            float aspect = Mathf.Max(0.2f, App.Arena.Cam.aspect);
            _mockPull = 0f;
            var pts = new List<Vector3>();
            var aw = _b.Allies.Select(UnitWidth).ToList();
            if (IsTitan)
            {
                var v = BattleLayout.View(CamKey, aspect, true);
                Vector3 eye0 = Arena.ToUnity(v.Eye), tgt = Arena.ToUnity(v.Target);
                var cam = App.Arena.Cam;
                var side = Vector3.Cross(Vector3.up, (tgt - eye0).normalized).normalized;
                for (int i = 0; i < _b.Allies.Count; i++)
                {
                    var p = TitanAllyPos(i, aw, _maxWidth);
                    foreach (float k in new[] { -0.65f, 0.65f }) { pts.Add(p + side * k); pts.Add(p + side * k + Vector3.up * 2.3f); }
                }
                var back = (eye0 - tgt).normalized; Vector3 eye = eye0; int steps = 0;
                for (; steps <= 16; steps++)
                {
                    eye = eye0 + back * (0.35f * steps);
                    if (Mockup.InFrame(pts, eye, tgt, (float)v.Fov, aspect, 0.94f, 99f)) break;   // sides only: the worm view crops the legs by design
                }
                Mockup.BattleEye = eye; Mockup.BattleTarget = tgt; Mockup.BattleFov = (float)v.Fov;
                Debug.Log($"SBMOCK titan view: shipped {CamKey}, pulled back {0.35f * steps:0.00} m (squeeze {TitanSqueeze})");
                return;
            }
            _mockCentre = Mockup.BattleCentre;
            foreach (var s in Mockup.Slots(_b.Allies, true, _mockCentre, aw)) Mockup.FramePoints(pts, s.pos, 2.0f, 0.5f);
            foreach (var wave in _b.Waves)
            {
                var foes = wave.Where(x => !x.Titan).ToList();
                var ws = foes.Select(UnitWidth).ToList();
                var slots = Mockup.Slots(foes, false, _mockCentre, ws);
                for (int i = 0; i < foes.Count; i++) Mockup.FramePoints(pts, slots[i].pos, 2.0f * (foes[i].Boss ? (float)BattleLayout.BossWidth : 1f), 0.5f * (float)ws[i]);
            }
            var (e, t) = Mockup.Fit(pts, Mockup.CamYaw, Mockup.CamPitch, Mockup.CamFov, aspect, -0.94f, 0.94f, -1.14f, 0.8f);   // round 6: the formation fills ~94% of the width; the nearest feet may crop, heads and bars never
            Mockup.BattleEye = e; Mockup.BattleTarget = t; Mockup.BattleFov = Mockup.CamFov;
            Debug.Log($"SBMOCK battle view eye={e} target={t} aspect={aspect:0.00}");
        }

        void MockSpawn(List<Unit> units, bool ally)
        {
            var widths = units.Select(UnitWidth).ToList();
            var slots = IsTitan ? null : Mockup.Slots(units, ally, _mockCentre, widths);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                float scale = u.Titan ? (float)TitanSpec.Current.ViewScale : u.Boss ? (float)BattleLayout.BossWidth : 1f;
                Vector3 pos; float yaw;
                if (IsTitan)
                {
                    pos = u.Titan ? Arena.ToUnity(BattleLayout.TitanSlot()) : TitanAllyPos(i, widths, _maxWidth);
                    yaw = Arena.FacingYaw(pos);   // shipped facing
                }
                else { pos = slots[i].pos; yaw = slots[i].yaw; }
                _views[u] = CharacterView.Create(u, pos, yaw, scale, G.GearLookOf(u));
            }
        }

        // Numbers start on the hit unit's upper body and rise from there (never from a bar).
        Vector3 MockNumberAnchor(Unit u, CharacterView v)
        {
            float h = MockHeight(u, v);
            if (u != null && u.Titan)
            {
                // Round 5: the Titan's numbers start on its upper body, from its head bone (it moves in its cinematics), not
                // from its root ("CRIT 2,501" floated over nobody).
                TitanTagPoint(v);
                if (_titanHead != null) return _titanHead.position + Vector3.down * (TitanHeight(v) * 0.3f);
            }
            // Low enough that the number's start (1.15 heights above this point) plus its rise stays under the bar.
            return v.transform.position + Vector3.up * (u != null && u.Titan ? h * 0.5f : h * 0.42f);
        }

        // The mockup tour's staged frame: a WEAK number, an effect word and a RESIST number at once, through the same
        // Vfx.Number path and anchors a real hit uses.
        public void MockStageNumbers()
        {
            var foes = _views.Where(kv => !kv.Key.Ally && kv.Key.Alive && kv.Value != null).ToList();
            var allies = _views.Where(kv => kv.Key.Ally && kv.Key.Alive && kv.Value != null).ToList();
            if (Vfx.I == null) return;
            if (foes.Count > 0) Vfx.I.Number(NumberAnchor(foes[0].Key, foes[0].Value), "1,284", new Color(1f, 0.55f, 0.3f), 1f, "WEAK!", new Color(1f, 0.62f, 0.25f));
            if (foes.Count > 1) Vfx.I.Number(NumberAnchor(foes[1].Key, foes[1].Value), "Turn Meter -15%", new Color(0.8f, 0.9f, 1f), WordSize);
            if (allies.Count > 1) Vfx.I.Number(NumberAnchor(allies[1].Key, allies[1].Value), "642", new Color(0.7f, 0.7f, 0.8f), 1f, "RESIST", new Color(0.78f, 0.82f, 0.95f));
        }

        // Round 5: a staged team heal (the tour uses it when no real one comes): a heal number at 65% and "Turn Meter +25%" on
        // every living ally, through the same calls a real heal makes (the word merges into one line).
        public void MockStageHeals()
        {
            if (Vfx.I == null) return;
            int i = 0;
            foreach (var kv in _views.Where(kv => kv.Key.Ally && kv.Key.Alive && kv.Value != null).ToList())
            {
                Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), "+" + Ui.Fmt(1200 + 137 * i++), new Color(0.45f, 1f, 0.5f), 0.65f);
                Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), "Turn Meter +25%", new Color(0.8f, 0.9f, 1f), WordSize);
            }
        }

        // ---------- the slim HUD ----------
        void DrawHudMock()
        {
            var safe = Ui.Safe; var cam = App.Arena.Cam;
            float top = safe.y + 6, left = Mathf.Max(8, safe.x + 8), right = Mathf.Min(Ui.W - 8, safe.xMax - 8);
            float bs = Mathf.Max(40, Ui.Tap);
            HudTurns = HudSkills = Rect.zero;
            bool manual = _awaiting && _actor != null && _actor.Ally && !Auto && !_paused;
            var targets = manual ? _b.AffectedBy(_actor, _sel) : NoUnits;

            MockFrames(cam, manual, targets, top + bs + 4);

            // Top left: pause, then round and timer in one small pill.
            if (RoundButton(new Rect(left, top, bs, bs), _paused ? Icon.Play : Icon.Pause, _paused ? "Resume" : "Pause", _paused)) TogglePause();
            int secs = Mathf.FloorToInt(Time.unscaledTime - _t0);
            string rt = _spec.Mode == BattleMode.Titan ? $"Turn {Mathf.Min(_b.BossTurns + 1, TitanTurns)}/{TitanTurns}" : $"Round {_b.Round}";
            int st = _b.EnrageStacks;
            if (st > 0 && !IsTitan) rt += $" · Enrage x{st}";
            string pill = $"{rt}   {secs / 60}:{secs % 60:00}";
            _gc.text = pill;
            float pw = Ui.Label(BattleText, null, FontStyle.Bold).CalcSize(_gc).x + 22;
            var pr = new Rect(left + bs + 8, top + (bs - 24) / 2, pw, 24);
            Ui.Round(pr, st > 0 ? new Color(EnrageRed.r, EnrageRed.g, EnrageRed.b, 0.94f) : new Color(0.06f, 0.05f, 0.08f, Ui.HudBacking), Palette.TrimLo, 10);
            Ui.Text(pr, pill, BattleText, st > 0 ? Color.white : Palette.Hex("#e0d6c4"), FontStyle.Bold, TextAnchor.MiddleCenter);

            // Top right: small Auto and speed.
            float sb = Mathf.Max(36, Ui.Tap * 0.8f);
            var sp = new Rect(right - sb, top + (bs - sb) / 2, sb, sb);
            if (RoundButton(sp, Icon.Speed, $"{G.S.settings.speed}x", G.S.settings.speed > 1))
            { G.S.settings.speed = G.S.settings.speed >= 3 ? 1 : G.S.settings.speed + 1; if (!_paused) Time.timeScale = _finished ? 1 : G.S.settings.speed; App.Save(); }
            var au = new Rect(sp.x - 8 - sb, sp.y, sb, sb);
            if (RoundButton(au, Icon.Auto, "Auto", Auto)) ToggleAuto();
            HudAutoSpeed = new Rect(au.x, au.y, sp.xMax - au.x, sb);

            // Slim top banner: the skill being used (or Paused, or whose turn), centred between the two groups.
            string banner = _paused ? "Paused" : !string.IsNullOrEmpty(_banner) ? _banner : manual ? $"{_actor.Template.ShortName}'s turn" : "";
            if (banner.Length > 0)
            {
                _gc.text = banner;
                float bw = Mathf.Min(au.x - pr.xMax - 24, Ui.Label(15, null, FontStyle.Bold).CalcSize(_gc).x + 48);
                var br = new Rect(Ui.W / 2 - bw / 2, top + (bs - 26) / 2, bw, 26);
                Ui.Round(br, new Color(0.07f, 0.05f, 0.09f, 0.92f), Palette.Gold, 6);
                Ui.Text(br, banner, 15, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            if (_paused && !App.ModalOpen)
            {
                var lb = new Rect(Ui.W / 2 - 90, Ui.H / 2 - 24, 180, Mathf.Max(48, Ui.Tap));
                if (Ui.Button(lb, "Leave battle", Ui.Kind.Secondary, 14)) AskRetreat();
            }

            // Manual turn: the skills as three small discs bottom right.
            if (manual)
            {
                var sks = _actor.Template.Skills; var names = ShortNames(_actor.Template);
                float d = Mathf.Max(56, Ui.Tap), g = 10, bottom = safe.yMax - 8, x0 = right - sks.Length * (d + g) + g;
                HudSkills = new Rect(x0, bottom - d, right - x0, d);
                for (int i = 0; i < sks.Length; i++)
                {
                    int cd = _actor.Cds[i]; bool sel = _sel == i;
                    var b = new Rect(x0 + i * (d + g), bottom - d, d, d);
                    Ui.Round(b, sel ? Palette.Hex("#3d3020") : Palette.Card, sel ? Palette.Gold : Palette.Trim, Mathf.RoundToInt(d / 2));
                    Icons.Draw(new Rect(b.x + d * 0.27f, b.y + d * 0.14f, d * 0.46f, d * 0.46f), SkillIcon(sks[i].Target), cd > 0 ? Palette.Dim : sel ? Palette.Gold : Palette.Text);
                    Ui.Text(new Rect(b.x - 10, b.yMax - d * 0.38f, d + 20, d * 0.32f), cd > 0 ? CooldownText(cd) : names[i], 11, sel ? Palette.Gold : Palette.Hex("#d0c4ae"), FontStyle.Bold, TextAnchor.MiddleCenter);
                    if (cd == 0 && Ui.Button(b, "", Ui.Kind.Ghost)) _sel = i;
                }
            }
        }

        public int MockBodyAtTopBottom { get; private set; }
        public int MockCropBottom { get; private set; }
        public float MockPulled { get; private set; }
        float _mockPull;
        // A unit's on-screen extent in layout units: sideways from its nominal width (heroes in the Titan view a little wider,
        // for staffs and shields), up to the model's renderer top, down to its feet.
        Rect MockExtent(Unit u, CharacterView v, Camera cam, Vector3 side)
        {
            float s = Ui.Scale, hw = (IsTitan ? 0.65f : 0.45f) * (float)Creatures.LineupWidth(u.Template.Id) * (u.Boss ? (float)BattleLayout.BossWidth : 1f);
            var feet = v.transform.position; float top = feet.y + MockHeight(u, v);
            if (v.Model != null)
                foreach (var r in v.Model.GetComponentsInChildren<Renderer>())
                    if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) top = Mathf.Max(top, Mathf.Min(r.bounds.max.y, feet.y + 3.2f * (u.Boss ? 1.35f : 1f)));
            float minx = float.MaxValue, maxx = float.MinValue, miny = float.MaxValue, maxy = float.MinValue;
            foreach (var p in new[] { feet - side * hw, feet + side * hw, new Vector3(feet.x, top, feet.z) - side * hw, new Vector3(feet.x, top, feet.z) + side * hw })
            {
                var q = cam.WorldToScreenPoint(p); if (q.z < 0.1f) continue;
                float gx = q.x / s - Ui.Offset, gy = (Screen.height - q.y) / s;
                minx = Mathf.Min(minx, gx); maxx = Mathf.Max(maxx, gx); miny = Mathf.Min(miny, gy); maxy = Mathf.Max(maxy, gy);
            }
            return new Rect(minx, miny, maxx - minx, maxy - miny);
        }

        // ---------- one slim bar above each head ----------
        readonly List<(Unit u, CharacterView v, Rect body, Rect bar, float headY)> _mock = new List<(Unit, CharacterView, Rect, Rect, float)>();
        void MockFrames(Camera cam, bool manual, List<Unit> targets, float hudBottom)
        {
            _mock.Clear();
            float s = Ui.Scale, marginPx = 10f;
            var side = cam.transform.right; side.y = 0; side.Normalize();
            foreach (var kv in _views)
            {
                var u = kv.Key; var v = kv.Value;
                if (v == null) continue;
                v.SetHighlight(manual && targets.Contains(u) ? (u.Ally ? new Color(0.36f, 0.82f, 0.48f, 0.8f) : new Color(1f, 0.35f, 0.35f, 0.85f)) : (u == _actor ? Mockup.TurnRing : u.Boss && !u.Ally ? Mockup.BossGlow : (Color?)null));
                if (!u.Alive) continue;
                var feet = v.transform.position; float h = MockHeight(u, v);
                float hw = (u.Titan ? 2.0f : 0.42f * (float)Creatures.LineupWidth(u.Template.Id)) * (u.Boss ? (float)BattleLayout.BossWidth : 1f);
                var topW = u.Titan ? TitanTagPoint(v) - Vector3.up * 0.3f : feet + Vector3.up * (h + 0.04f);
                float minx = float.MaxValue, maxx = float.MinValue, miny = float.MaxValue, maxy = float.MinValue; bool behind = false;
                foreach (var p in new[] { feet - side * hw, feet + side * hw, new Vector3(feet.x, topW.y, feet.z) - side * hw, new Vector3(feet.x, topW.y, feet.z) + side * hw })
                {
                    var q = cam.WorldToScreenPoint(p); if (q.z < 0.1f) { behind = true; break; }
                    float gx = q.x / s - Ui.Offset, gy = (Screen.height - q.y) / s;
                    minx = Mathf.Min(minx, gx); maxx = Mathf.Max(maxx, gx); miny = Mathf.Min(miny, gy); maxy = Mathf.Max(maxy, gy);
                }
                if (behind) continue;
                var head = cam.WorldToScreenPoint(topW);
                float hx = head.x / s - Ui.Offset, hy = (Screen.height - head.y) / s;
                var body = new Rect(minx, miny, maxx - minx, maxy - miny);
                float w = u.Titan ? Mockup.BarW * 1.6f : u.Boss ? Mockup.BarW * 1.35f : Mockup.BarW;   // boss and Titan: wider bars
                float plateH = u.Boss && !u.Ally ? Mockup.BossPlateH : 0f;   // round 4: the boss's name plate sits on top of its bar box
                var bar = new Rect(hx - w / 2 + Mockup.BadgeS / 2, hy - marginPx / s - Mockup.FrameH - plateH, w, Mockup.FrameH + plateH);
                _mock.Add((u, v, body, bar, hy));
            }
            // Nudge each bar (highest first) to the nearest spot that sits on no body and no other bar.
            var order = Enumerable.Range(0, _mock.Count).OrderBy(i => _mock[i].bar.y).ToList();
            var placed = new List<Rect>();
            float minX = Mathf.Max(0, Ui.Safe.x) + 4, maxX = Mathf.Min(Ui.W, Ui.Safe.xMax) - 4;
            bool Hits(Rect b, int self)
            {
                for (int j = 0; j < _mock.Count; j++) if (j != self && b.Overlaps(_mock[j].body)) return true;
                foreach (var p in placed) if (new Rect(p.x - 3, p.y - 3, p.width + 6, p.height + 6).Overlaps(b)) return true;
                return false;
            }
            MockBarOnBody = MockBarOnBar = 0;
            foreach (int i in order)
            {
                var m = _mock[i]; var b0 = m.bar;
                b0.x = Mathf.Clamp(b0.x, minX, maxX - b0.width);
                Rect best = b0; float bestCost = float.MaxValue;
                for (int up = 0; up <= 10; up++)
                    for (int k = -14; k <= 14; k++)
                    {
                        var c = new Rect(b0.x + k * 10f, b0.y - up * 8f, b0.width, b0.height);
                        if (c.x < minX || c.xMax > maxX || c.y < hudBottom) continue;
                        float cost = Mathf.Abs(k) * 10f + up * 8f * 1.6f;
                        if (cost < bestCost && !Hits(c, i)) { bestCost = cost; best = c; }
                    }
                if (bestCost == float.MaxValue)
                {
                    for (int j = 0; j < _mock.Count; j++) if (j != i && best.Overlaps(_mock[j].body)) { MockBarOnBody++; break; }
                    foreach (var p in placed) if (p.Overlaps(best)) { MockBarOnBar++; break; }
                }
                placed.Add(best);
                _mock[i] = (m.u, m.v, m.body, best, m.headY);
            }
            // Measurements for the tour, and the bars as obstacles for the numbers (pixels, y up).
            if (Event.current.type == EventType.Repaint)
            {
                MockBars = _mock.Count; MockBodyAtEdge = MockBodyAtTopBottom = MockCropBottom = 0; MockMinHeroFrac = MockMinAllyFrac = MockMinFoeFrac = 1; MockMinHeadGapPx = float.MaxValue;
                bool settled = true; int pullFor = 0;
                foreach (var m in _mock)
                {
                    // Round 3: the edge check covers all four edges, from the model's real top (renderer bounds, which catch a
                    // raised weapon) and the feet plus a margin; the Titan's own legs are cropped by the shipped worm view.
                    if (m.u.Titan) continue;
                    var ext = MockExtent(m.u, m.v, cam, side);
                    bool sides = ext.x < Ui.Safe.x + 2 || ext.xMax > Ui.Safe.xMax - 2;
                    bool tb = ext.y < 2;                      // round 5: only the top (head, bar) counts; the nearest feet may crop (reference)
                    if (ext.yMax > Ui.H) MockCropBottom++;
                    if (sides) MockBodyAtEdge++;
                    if (tb) MockBodyAtTopBottom++;
                    bool home = (m.v.transform.position - m.v.Home).sqrMagnitude < 0.01f;
                    if (m.v.Hero == null) settled = false;
                    if (home && (sides || (tb && !IsTitan))) pullFor++;
                }
                // Back the camera off along its line of sight, a little per frame, until every unit standing at its spot is
                // fully on screen (after the models have loaded; at most 6 m).
                if (settled && pullFor > 0 && _mockPull < 6f && Mockup.BattleEye.HasValue && Mockup.BattleTarget.HasValue)
                {
                    _mockPull += 0.12f;
                    var e0 = Mockup.BattleEye.Value; var t0 = Mockup.BattleTarget.Value;
                    App.Arena.MockPose(e0 - (t0 - e0).normalized * _mockPull, t0, Mockup.BattleFov);
                }
                MockPulled = _mockPull;
                foreach (var m in _mock)
                {
                    if (!m.u.Titan) MockMinHeroFrac = Mathf.Min(MockMinHeroFrac, m.body.height / Ui.H);
                    if (m.u.Ally) MockMinAllyFrac = Mathf.Min(MockMinAllyFrac, m.body.height / Ui.H);
                    else if (!m.u.Titan) MockMinFoeFrac = Mathf.Min(MockMinFoeFrac, m.body.height / Ui.H / (m.u.Boss ? (float)BattleLayout.BossWidth : 1f));
                    MockMinHeadGapPx = Mathf.Min(MockMinHeadGapPx, (m.headY - m.bar.yMax) * s);
                }
                var vfx = Vfx.I;
                if (vfx != null)
                {
                    vfx.Plates.Clear();
                    foreach (var m in _mock) vfx.Plates.Add(new NumBox((m.bar.center.x + Ui.Offset) * s, Screen.height - m.bar.center.y * s, (m.bar.width + 8) * s, (m.bar.height + 6) * s));
                    vfx.TopPx = hudBottom * s;
                }
                PlateCount = _mock.Count; PlateOverlaps = MockBarOnBar;
                for (int i = _pops.Count - 1; i >= 0; i--) if (Time.time - _pops[i].t > PopTime) _pops.RemoveAt(i);
            }
            foreach (var m in _mock) DrawMockBar(m.u, m.v, m.bar, manual && targets.Contains(m.u), cam);
        }

        void DrawMockBar(Unit u, CharacterView v, Rect r, bool target, Camera cam)
        {
            bool boss = u.Boss && !u.Ally;
            if (boss)
            {
                // Round 4: the boss reads as the boss: its name on a slightly larger gold-rimmed plate above the bar, a crown,
                // and a "BOSS" badge on the bar itself (below).
                string nm = u.Name;
                _gc.text = nm;
                float nw = Mathf.Min(r.width + 40, Ui.Label(13, null, FontStyle.Bold).CalcSize(_gc).x + 34);
                var plate = new Rect(r.center.x - nw / 2, r.y, nw, Mockup.BossPlateH - 2);
                Ui.Round(plate, new Color(0.16f, 0.07f, 0.05f, 0.92f), Palette.Gold, 5);
                Icons.Draw(new Rect(plate.x + 5, plate.y + 3, 12, 12), Icon.Crown, Palette.Gold);
                Ui.Text(new Rect(plate.x + 20, plate.y, plate.width - 24, plate.height), nm, 13, Palette.Hex("#ffe2a0"), FontStyle.Bold, TextAnchor.MiddleCenter);
                r = new Rect(r.x, r.y + Mockup.BossPlateH, r.width, r.height - Mockup.BossPlateH);
            }
            float bS = Mockup.BadgeS, iy = r.y, by = r.y + Mockup.IconS + Mockup.IconGap;
            // Status icons: up to three in a row above the bars (buffs first), "+N" when there are more.
            if (u.Effects.Count > 0)
            {
                var fx = u.Effects.OrderBy(e => FxDef.IsBuff(e.Type) ? 0 : 1).ToList();
                int n = Mathf.Min(3, fx.Count);
                for (int i = 0; i < n; i++)
                {
                    var ir = new Rect(r.x + bS + 2 + i * (Mockup.IconS + 2), iy, Mockup.IconS, Mockup.IconS);
                    Ui.Round(ir, new Color(0.05f, 0.04f, 0.07f, 0.85f), FxDef.IsBuff(fx[i].Type) ? Palette.Gold : Palette.Bad, 3);
                    var tex = StatusIcons.Get(fx[i].Type);
                    if (tex != null) GUI.DrawTexture(new Rect(ir.x + 1, ir.y + 1, ir.width - 2, ir.height - 2), tex, ScaleMode.ScaleToFit);
                }
                if (fx.Count > 3) Ui.Text(new Rect(r.x + bS + 2 + 3 * (Mockup.IconS + 2), iy - 1, 22, Mockup.IconS + 2), $"+{fx.Count - 3}", 11, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            }
            // Round 5: a shield shows as a shield icon and its value at the right end of the icon row (no floating text).
            var shv = u.Shield;
            if (shv != null && shv.Val > 0)
            {
                string sv = Ui.Fmt(shv.Val);
                _gc.text = sv; float tw = Ui.Label(11, null, FontStyle.Bold).CalcSize(_gc).x;
                var sr = new Rect(r.xMax - tw - Mockup.IconS - 8, iy - 1, tw + Mockup.IconS + 8, Mockup.IconS + 2);
                Ui.Round(sr, new Color(0.05f, 0.08f, 0.14f, 0.88f), new Color(0.6f, 0.85f, 1f), 3);
                Icons.Draw(new Rect(sr.x + 2, sr.y + 1, Mockup.IconS, Mockup.IconS), Icon.Shield, new Color(0.75f, 0.9f, 1f));
                Ui.Text(new Rect(sr.x + Mockup.IconS + 3, sr.y, tw + 4, sr.height), sv, 11, new Color(0.85f, 0.94f, 1f), FontStyle.Bold, TextAnchor.MiddleLeft);
            }
            // Badge, then HP over a thin turn-meter strip, on one dark backing.
            var back = new Rect(r.x, by, r.width, bS);
            Ui.Round(new Rect(back.x - 1, back.y - 1, back.width + 2, back.height + 2), new Color(0.04f, 0.03f, 0.06f, 0.82f), target ? (Color?)Palette.Gold : null, 4);
            var badge = new Rect(r.x, by, bS, bS);
            var ec = Palette.Element(u.El);
            Ui.Round(badge, new Color(ec.r * 0.45f, ec.g * 0.45f, ec.b * 0.45f, 1f), ec, 3);
            Ui.Text(new Rect(badge.x - 3, badge.y, badge.width + 6, badge.height), NumText.Of(u.Level), 11, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            float bx = r.x + bS + 3, bw = r.width - bS - 5 - (boss ? 38 : 0);
            if (boss)
            {
                var bb = new Rect(r.xMax - 36, by, 36, bS);
                Ui.Round(bb, Palette.Gold, Palette.Hex("#5a3a10"), 4);
                Ui.Text(bb, "BOSS", 11, Palette.Hex("#2a1606"), FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            var hp = new Rect(bx, by + 2, bw, Mockup.HpH);
            float frac = u.Titan ? (float)TitanSpec.Health(_titanShown) : u.Hp / (float)u.MaxHp;
            Ui.Bar(hp, frac, u.Ally ? Palette.Good : Palette.Bad);
            var sh = u.Shield;
            if (sh != null)
            {
                float sw = hp.width * Mathf.Clamp01(sh.Val / (float)u.MaxHp), sx = Mathf.Min(hp.x + hp.width * Mathf.Clamp01(frac), hp.xMax - sw);
                GUI.DrawTexture(new Rect(sx, hp.y, sw, hp.height), Ui.Solid(new Color(0.87f, 0.91f, 1f, 0.9f)));
            }
            Ui.Bar(new Rect(bx, hp.yMax + 1.5f, bw, Mockup.TmH), (float)(u.Tm / Core.Battle.TmFull), TmGold);
            if (u.Break > 0) BreakBar(new Rect(bx, hp.yMax + 1.5f + Mockup.TmH + 0.5f, bw, 1.5f), u.Break);
            if (App.ModalOpen || !target) return;
            Vector3 feet = cam.WorldToScreenPoint(v.transform.position);
            float fy = (Screen.height - feet.y) / Ui.Scale;
            var tap = new Rect(r.center.x - Mathf.Max(48, r.width / 2), r.y, Mathf.Max(96, r.width), Mathf.Max(70, fy - r.y + 30));
            if (Ui.Button(tap, "", Ui.Kind.Ghost))
            {
                var sk = _actor.Template.Skills[_sel];
                _chosen = sk.Target == Target.Enemy || sk.Target == Target.Ally ? u : null;
                _awaiting = false;
            }
        }
    }
}
