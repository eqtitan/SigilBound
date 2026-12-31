// The end of a fight as a scene, in place of the results table (owner, 2026-12-27: "AAA studio", objects instead of big boxes).
// A win: a flash, then the heroes who are still standing side by side before the camera, the title landing over them, each
// hero's name and level under their feet and the rewards dropping in one by one. A loss: the camera sinks towards the fallen in
// a cold light. The table is one tap away (Stats). Landscape only; upright keeps the table. Times and places: Core/EndScene.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class BattleController
    {
        ResultsSpec _end; string _endTitle; float _endT0; bool _endTable; int _endHeard; bool _endLevels;
        GameObject _endStage; readonly List<(Unit u, CharacterView v)> _endLine = new List<(Unit, CharacterView)>();
        Transform _endRays, _endGlow;
        // The scene is up: the battle's own buttons and bars step aside.
        public bool EndSceneUp => _end != null && _finished && App.ModalBare;
        public bool EndSettled => _end != null && EndT > EndScene.Done(Mathf.Max(1, _endLine.Count), RewardItems(_end).Count) + 0.3f;   // the rewards are in
        // Seconds into the scene. Still pictures and Replay or Climb (the next fight is seconds away) show it finished.
        float EndT => !Motion.On || _climbPending || G.S.settings.autoReplay ? 99 : Motion.Now - _endT0;
        static readonly Color Cold = new Color(0.62f, 0.72f, 0.86f);

        // Heroes take point lights only while this is on (NightLights, night arenas); the scene's own lamps need it everywhere.
        static readonly int ExtraLights = Shader.PropertyToID("_SigilExtraLights"); float _endExtra;
        void ClearEndScene()
        {
            _end = null; _endTable = false; _endLine.Clear(); _endRays = _endGlow = null;
            if (_endStage != null) { Destroy(_endStage); Shader.SetGlobalFloat(ExtraLights, _endExtra); } _endStage = null;
        }

        void OpenEndScene(string title, ResultsSpec spec)
        {
            ClearEndScene();
            _end = spec; _endTitle = title; _endT0 = Motion.Now; _endHeard = 0; _endLevels = false;
            if (!IsTitan) { if (spec.Win) StageWinners(); else StageFallen(); }
            App.BareModal(DrawEndScene);
        }

        // ---------- the picture ----------
        void StageWinners()
        {
            foreach (var kv in _views) if (kv.Value != null && !(kv.Key.Ally && kv.Key.Alive)) kv.Value.gameObject.SetActive(false);
            var alive = _b.Allies.Where(u => u.Alive && _views.TryGetValue(u, out var v) && v != null).ToList();
            if (alive.Count == 0) return;
            var home = HomeView(); var fwd = Arena.ToUnity(home.Target) - Arena.ToUnity(home.Eye); fwd.y = 0; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd); var mid = Arena.ToUnity(BattleLayout.Centre);
            int best = _end.Mvp ? alive.IndexOf(alive.OrderByDescending(u => u.DmgDealt).First()) : -1;
            var order = EndScene.Order(alive.Count, best);
            var widths = order.Select(i => UnitWidth(alive[i])).ToList(); var spots = EndScene.Spots(widths, best < 0 ? -1 : order.IndexOf(best));
            for (int k = 0; k < order.Count; k++)
            {
                var u = alive[order[k]]; var v = _views[u];
                var at = mid + right * (float)spots[k].x - fwd * (float)spots[k].z; at.y = v.Home.y;
                v.StandAt(at, Quaternion.LookRotation(-fwd - right * (float)spots[k].x * 0.06f));
                v.SetHighlight(null); v.Win(); _endLine.Add((u, v));
            }
            float aspect = App.Arena.Cam.aspect; double half = spots.Count > 1 ? spots[spots.Count - 1].x : 0, d = EndScene.Distance(half, aspect);
            CamView At(double dist, double eyeY, double lookY)
            {
                var eye = mid - fwd * (float)dist; eye.y = (float)eyeY; var look = mid; look.y = (float)lookY;
                return new CamView { Eye = V(eye), Target = V(look), Fov = EndScene.Fov };
            }
            var rest = At(d, EndScene.EyeY, EndScene.LookY);
            _camRun++; _closeUp = false;
            if (Motion.Moves) { _rig.To(home, At(d * 0.72, 0.55, 1.15), 0, 1); _rig.To(home, rest, 1.1, 1); } else _rig.To(home, rest, 0, 1);
            LightWinners(mid, fwd, right, best < 0 ? 0 : (float)spots[order.IndexOf(best)].x);   // the rays stand behind the best hero
        }

        // A warm key from the front, a gold rim from behind, and slowly turning rays of light behind the team.
        void LightWinners(Vector3 mid, Vector3 fwd, Vector3 right, float side)
        {
            _endExtra = Shader.GetGlobalFloat(ExtraLights); Shader.SetGlobalFloat(ExtraLights, 1);
            _endStage = new GameObject("EndStage"); var root = _endStage.transform;
            Light Lamp(string name, Vector3 at, Color c, float power)   // power: about how bright it is at the heroes (URP falls off with 1/d^2)
            {
                var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.position = at;
                l.type = LightType.Point; l.color = c; float d = (at - mid - Vector3.up).magnitude; l.intensity = power * d * d; l.range = d * 3; l.shadows = LightShadows.None; return l;
            }
            Lamp("EndKey", mid - fwd * 3.2f - right * 2.2f + Vector3.up * 3.2f, new Color(1f, 0.86f, 0.66f), 0.5f);
            Lamp("EndRim", mid + fwd * 2.6f + right * 1.2f + Vector3.up * 3.4f, new Color(1f, 0.72f, 0.32f), 1.1f);
            var sh = Shader.Find("Legacy Shaders/Particles/Additive"); if (sh == null) return;
            Transform Quad(string name, Texture2D t, Color c, float size, float back, float up, bool flat = false)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name; Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.position = mid + right * side + fwd * back + Vector3.up * up; g.transform.rotation = flat ? Quaternion.Euler(90, 0, 0) : Quaternion.LookRotation(fwd); g.transform.localScale = Vector3.one * size;
                var m = new Material(sh) { mainTexture = t }; m.SetColor("_TintColor", c); var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return g.transform;
            }
            _endGlow = Quad("EndGlow", Motion.GlowTex, new Color(0.4f, 0.25f, 0.09f, 0.5f), 7f, 1.6f, 1.9f);
            _endRays = Quad("EndRays", Motion.RaysTex, new Color(0.6f, 0.4f, 0.16f, 0.5f), 11f, 1.7f, 1.9f);
            Quad("EndPool", Motion.GlowTex, new Color(0.7f, 0.45f, 0.16f, 0.5f), 9.5f, 1.2f, 0.04f, true);   // the same light on the ground, so the rays do not end in a line
        }

        void StageFallen()
        {
            foreach (var v in _views.Values) if (v != null) v.SetHighlight(null);
            var fallen = _b.Allies.Where(u => _views.TryGetValue(u, out var v) && v != null).Select(u => _views[u].transform.position).ToList();
            var foes = _b.Enemies.Where(u => u.Alive && _views.TryGetValue(u, out var v) && v != null).Select(u => _views[u].transform.position).ToList();
            if (fallen.Count == 0) return;
            Vector3 Middle(List<Vector3> l) { var m = Vector3.zero; foreach (var p in l) m += p; m /= l.Count; m.y = 0; return m; }
            var home = HomeView(); var fwd = Arena.ToUnity(home.Target) - Arena.ToUnity(home.Eye); fwd.y = 0; fwd.Normalize();
            var down = Middle(fallen); var to = foes.Count > 0 ? Middle(foes) - down : fwd; to.y = 0;
            // Low behind the fallen, looking up at the ones who beat them; never further round than the arena has a backdrop for.
            float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, to, Vector3.up), -EndScene.DefeatYaw, EndScene.DefeatYaw);
            var look = Quaternion.Euler(0, yaw, 0) * fwd;
            CamView At(float back, float up) => new CamView { Eye = V(down - look * back + Vector3.up * up), Target = V(down + look * 2.2f + Vector3.up * 0.55f), Fov = 36 };
            _camRun++; _closeUp = false;
            if (Motion.Moves) { _rig.To(home, At(6.6f, 2.3f), 0, 1); _rig.To(home, At(5.4f, 1.5f), 5, 1); } else _rig.To(home, At(5.4f, 1.5f), 0, 1);
        }

        // ---------- the page over it ----------
        static List<(Icon icon, int cur, Color c, long n, string what)> RewardItems(ResultsSpec spec)
        {
            var l = new List<(Icon, int, Color, long, string)>(); var r = spec.Reward;
            if (r != null)
            {
                if (r.Gold > 0) l.Add((Icon.Coin, (int)Icons.Cur.Gold, Palette.Gold, r.Gold, "gold"));
                if (r.Common > 0) l.Add((Icon.Shard, (int)Icons.Cur.WornShard, Palette.Hex("#c9a37b"), r.Common, ShardName(Shard.Common, r.Common)));
                if (r.Mystic > 0) l.Add((Icon.Shard, (int)Icons.Cur.MysticShard, Palette.Blue, r.Mystic, ShardName(Shard.Mystic, r.Mystic)));
                if (r.Radiant > 0) l.Add((Icon.Shard, (int)Icons.Cur.RadiantShard, Palette.Hex("#ffb02e"), r.Radiant, ShardName(Shard.Radiant, r.Radiant)));
                if (r.Essence > 0) l.Add((Icon.Essence, (int)Icons.Cur.Essence, Palette.Hex("#8fd8ff"), r.Essence, "essence"));
                if (r.Tome > 0) l.Add((Icon.Tome, (int)Icons.Cur.Tome, Palette.Gold, r.Tome, TomeName(r.Tome)));
            }
            foreach (var g in spec.Gear) l.Add((Icon.Shield, -1, Palette.GearRarity(g.rarity), 0, $"{GearRarityNames[g.rarity]} {g.Slot}"));
            return l;
        }

        void DrawEndScene(Rect _)
        {
            var spec = _end; if (spec == null) return;
            var full = Ui.Screen01; var s = Ui.SafeContent(); float tap = Mathf.Max(44, Ui.Tap), t = EndT;
            if (_endTable) { DrawEndTable(s, tap); return; }
            var page = EndScene.Lay(Ui.ToBox(s), tap);
            var items = RewardItems(spec); int heroes = Mathf.Max(1, _endLine.Count);
            float done = EndScene.Done(heroes, items.Count);
            if (Event.current.type == EventType.Repaint && _endRays != null) { _endRays.localRotation = Quaternion.LookRotation(_endRays.forward) * Quaternion.identity; _endRays.Rotate(0, 0, Motion.Moves ? Time.deltaTime * 6 : 0, Space.Self); }

            // Shade only where words stand: the heroes stay in clear light.
            var ink = spec.Win ? new Color(0.03f, 0.02f, 0.05f) : new Color(0.02f, 0.03f, 0.06f);
            if (!spec.Win) Fade(full, new Color(0.05f, 0.09f, 0.17f), 0.32f * UiMotion.Smooth(t / 1.2f));
            Shade(new Rect(full.x, page.Names.Y - 60, full.width, full.yMax - page.Names.Y + 60), ink, 0.95f, false);
            Shade(new Rect(full.x, 0, full.width, page.Sub.YMax + 50), ink, 0.8f, true);

            DrawEndTitle(page, spec, t);
            DrawEndHeroes(page, spec, t);
            DrawEndRewards(page, spec, items, t);
            DrawEndButtons(page, spec, items.Count, s, tap, t);
            if (spec.Win && t < 0.3f) Fade(full, new Color(1f, 0.93f, 0.78f), Access.ReduceMotion ? 0 : 0.85f * (1 - t / 0.3f));

            EndSounds(items.Count, t);
            // A tap anywhere else: everything lands at once.
            if (t < done && Event.current.type == EventType.MouseDown) { _endT0 = Motion.Now - done - 1; Event.current.Use(); }
        }
        static Texture2D _endShade;
        // A soft shade from one edge of the screen: white with a smooth alpha ramp, tinted (one small texture for both edges).
        static void Shade(Rect r, Color c, float a, bool top)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_endShade == null)
            {
                _endShade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[64];
                for (int i = 0; i < 64; i++) px[i] = new Color(1, 1, 1, UiMotion.Smooth(1 - i / 63f));   // row 0 is the bottom: solid there
                _endShade.SetPixels(px); _endShade.Apply(false, true);
            }
            var keep = GUI.color; GUI.color = new Color(c.r, c.g, c.b, a); GUI.DrawTextureWithTexCoords(r, _endShade, top ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1)); GUI.color = keep;
        }
        static void Fade(Rect r, Color c, float a) { if (a <= 0.003f) return; var keep = GUI.color; GUI.color = new Color(c.r, c.g, c.b, a); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = keep; }

        void EndSounds(int rewards, float t)
        {
            if (Event.current.type != EventType.Repaint || !_end.Win || t > 90) return;
            while (_endHeard < rewards && t >= EndScene.RewardAt(_endHeard)) { Sound.I?.Play(_endHeard == 0 ? UiAudio.RewardS : UiAudio.RewardM, 0.7f); _endHeard++; }
            if (!_endLevels && t >= EndScene.XpAt(0) + EndScene.XpSecs * 0.6f) { _endLevels = true; if (_end.Ups != null && _end.Ups.Count > 0) Sound.I?.Play(UiAudio.LevelUp, 0.8f); }
        }

        void DrawEndTitle(EndScene.Page page, ResultsSpec spec, float t)
        {
            float k = (t - EndScene.TitleAt) / EndScene.TitleSecs; if (k <= 0) return;
            var r = Ui.ToRect(page.Title); var c = r.center; float tw = Mathf.Min(r.width, 460); r = new Rect(c.x - tw / 2, r.y, tw, r.height); var keepM = GUI.matrix; var keep = GUI.color;
            float grow = Access.ReduceMotion ? 1 : spec.Win ? EndScene.Land(t - EndScene.TitleAt) : 1.12f - 0.12f * UiMotion.EaseOut((t - EndScene.TitleAt) / 1.4f);
            float a = UiMotion.Clamp01(spec.Win ? k * 2 : (t - EndScene.TitleAt) / 0.9f);
            if (spec.Win) Motion.Shine(c, 560, t, new Color(1f, 0.72f, 0.3f), 0.7f * a * (1 - UiMotion.Clamp01((k - 0.6f) / 2.5f)));   // flares as it lands, then leaves the faces clear
            GUI.matrix = Motion.Scaled(c, grow, grow);
            GUI.color = new Color(1, 1, 1, a);
            Ui.FitText(new Rect(r.x + 2, r.y + 3, r.width, r.height), _endTitle, 52, new Color(0, 0, 0, 0.75f));
            Ui.FitText(r, _endTitle, 52, spec.Win ? Palette.Hex("#ffe2a0") : Cold);
            GUI.matrix = keepM;
            // Two lines of light run out from the middle under the title.
            float run = UiMotion.EaseOut((t - EndScene.TitleAt - 0.2f) / 0.5f) * 210; var line = spec.Win ? Palette.Gold : Cold;
            if (run > 1) { var y = r.yMax - 3; GUI.color = new Color(line.r, line.g, line.b, 0.85f * a); Motion.Beam(new Rect(c.x - run, y, run * 2, 2)); }
            GUI.color = new Color(1, 1, 1, a);
            string best = NewBest ? "  ·  New best!" : "", first = spec.First && spec.Win ? "  ·  " + spec.FirstText : "";
            Ui.Text(Ui.ToRect(page.Sub), $"{spec.Where}  ·  {TimeLine()}{Ui.ColorTag(best + first, Palette.Gold)}", 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (spec.Headline != null) Ui.FitText(new Rect(r.x, page.Sub.YMax + 6, r.width, 40), spec.Headline, 30, Palette.Text);
            GUI.color = keep;
        }

        // Each hero's name under their feet, a thin level bar that fills, a crown for the best.
        void DrawEndHeroes(EndScene.Page page, ResultsSpec spec, float t)
        {
            var line = _endLine.Count > 0 ? _endLine.Select(x => x.u).ToList() : spec.Win || IsTitan ? _b.Allies.ToList() : new List<Unit>();
            var names = Ui.ToRect(page.Names);
            if (spec.LoseText != null && !spec.Win)
            {
                var keep0 = GUI.color; GUI.color = new Color(1, 1, 1, UiMotion.Smooth((t - 0.9f) / 0.6f));
                float w0 = Mathf.Min(names.width - 40, 620);
                Ui.Text(new Rect(names.center.x - w0 / 2, page.Rewards.Y - 12, w0, page.Rewards.H + 12), spec.LoseText, 15, spec.LoseColor ?? Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter, true);
                GUI.color = keep0;
            }
            if (line.Count == 0 || !spec.Win) return;
            float pw = EndScene.PlateW(names.width, line.Count); var cam = App.Arena.Cam;
            // Where the shot comes to rest decides the places, so the names do not swim while the camera settles.
            var centres = new List<float>();
            for (int i = 0; i < line.Count; i++)
            {
                float x = names.x + names.width * (i + 0.5f) / line.Count;
                if (i < _endLine.Count && _endLine[i].v != null) { var q = cam.WorldToScreenPoint(_endLine[i].v.transform.position); if (q.z > 0) x = q.x / Ui.Scale - Ui.Offset; }
                centres.Add(x);
            }
            var xs = EndScene.Plates(centres, pw, names.x + 4, names.xMax - 4);
            var mvp = spec.Mvp ? _b.Allies.OrderByDescending(u => u.DmgDealt).FirstOrDefault() : null;
            for (int i = 0; i < line.Count; i++)
            {
                float at = t - EndScene.NameAt(i); if (at <= 0) continue;
                var u = line[i]; var hs = G.HeroByUid(u.HeroUid); var keep = GUI.color; float a = UiMotion.EaseOut(at / 0.25f), up = Motion.Moves ? 10 * (1 - a) : 0;
                var r = new Rect(xs[i] - pw / 2, names.y + up, pw, names.height); GUI.color = new Color(1, 1, 1, a);
                bool capped = hs != null && hs.level >= MaxLevelFor(hs.stars); long gain = hs != null && spec.Reward != null ? XpGained(u, spec.Reward.Xp) : 0;
                var lv = spec.Ups?.FirstOrDefault(l => l.uid == u.HeroUid); bool levelled = lv.HasValue && lv.Value.uid != 0;
                double after = hs == null ? u.Level : hs.level + (capped ? 0 : hs.xp / (double)Mathf.Max(1, XpToNext(hs.level)));
                double before = levelled ? u.Level : hs == null ? after : System.Math.Max(hs.level, after - gain / (double)Mathf.Max(1, XpToNext(hs.level)));
                double now = EndScene.Level(before, after, t - EndScene.XpAt(i)); int shown = (int)now;
                string name = u.Template.ShortName; float nw = (float)Ui.MeasureText(name, 16);
                if (u == mvp) Icons.Draw(new Rect(r.center.x - nw / 2 - 22, r.y + 2, 16, 16), Icon.Crown, Palette.Gold);
                Ui.Text(new Rect(r.x, r.y, r.width, 20), name, 16, u == mvp ? Palette.Hex("#ffe2a0") : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                if (_endLine.Count == 0)   // the Titan stands there instead of the team: faces, and what each hero did to it
                {
                    var face = new Rect(r.center.x - 24, r.y - 54, 48, 48); var rar = Palette.Rarity(u.Template.Rarity);
                    if (!Portraits.Thumb(face, u.Template.Id, rar)) Ui.ElementBadge(face, u.El, rar);
                    Ui.Text(new Rect(r.x, r.y + 21, r.width, 18), $"{Ui.Fmt(EndScene.Count(u.DmgDealt, t - EndScene.XpAt(i)))} damage", 13, Palette.Hex("#ffcf8a"), FontStyle.Bold, TextAnchor.MiddleCenter);
                    GUI.color = keep; continue;
                }
                if (!capped && gain == 0 && !levelled) { Ui.Text(new Rect(r.x, r.y + 21, r.width, 16), $"Lv {shown}", 12, Palette.Hex("#d8cbb0"), FontStyle.Bold, TextAnchor.MiddleCenter); GUI.color = keep; continue; }
                float bw = Mathf.Min(116, pw - 12); var bar = new Rect(r.center.x - bw / 2, r.y + 23, bw, 4);
                bool flash = levelled && shown >= lv.Value.level;
                Ui.Bar(bar, capped ? 1 : (float)(now - shown), capped ? Palette.Gold : flash ? Palette.Good : Palette.Blue);
                if (flash) Motion.Shine(bar.center, 120, t, Palette.Good, 0.5f * (1 - UiMotion.Clamp01((t - EndScene.XpAt(i) - EndScene.XpSecs) / 1.2f)));
                string text = flash ? Ui.ColorTag($"Level up! Lv {lv.Value.level}", Palette.Good) : capped ? $"Lv {hs.level} · {Ui.ColorTag("Max level", Palette.Gold)}"
                    : gain > 0 ? $"Lv {shown} · {Ui.ColorTag($"+{Ui.Fmt(gain)} XP", Palette.Blue)}" : $"Lv {shown}";
                Ui.Text(new Rect(r.x, r.y + 28, r.width, 16), text, 12, Palette.Hex("#d8cbb0"), FontStyle.Bold, TextAnchor.MiddleCenter);
                GUI.color = keep;
            }
        }

        // The rewards themselves, no box: each drops in with a glow and its number counts up.
        void DrawEndRewards(EndScene.Page page, ResultsSpec spec, List<(Icon icon, int cur, Color c, long n, string what)> items, float t)
        {
            var row = Ui.ToRect(page.Rewards);
            if (items.Count == 0)
            {
                if (spec.Win && spec.Reward == null && spec.LoseText != null && spec.Headline != null) Ui.Text(row, spec.LoseText, 14, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
                return;
            }
            if (!spec.Win && spec.Headline == null) return;
            if (spec.Note != null && spec.Buttons.Count > 1) row.width -= 230;   // the note stands at the right
            float s = row.height - 4, room = row.width - 24;
            List<float> Widths(bool names) => items.Select(it => s + 8 + Mathf.Max(it.n > 0 ? (float)Ui.MeasureText(Ui.Fmt(it.n), 17) : 0, names || it.n == 0 ? (float)Ui.MeasureText(it.what, 12) : 0) + 10).ToList();
            var ws = Widths(true); bool named = ws.Sum() <= room; if (!named) ws = Widths(false);   // a big haul: the pictures speak for the currencies
            if (ws.Sum() > room) { float k = room / ws.Sum(); ws = ws.Select(x1 => x1 * k).ToList(); }
            float gap = Mathf.Min(26, items.Count > 1 ? (room - ws.Sum()) / (items.Count - 1) : 0), x = row.center.x - (ws.Sum() + gap * (items.Count - 1)) / 2;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i]; float at = t - EndScene.RewardAt(i), w = ws[i], x0 = x; x += w + gap; if (at <= 0) continue;
                float a = UiMotion.Clamp01(at / 0.12f), grow = Access.ReduceMotion ? 1 : EndScene.Land(at, 0.3f), sz = s * grow; var keep = GUI.color; GUI.color = new Color(1, 1, 1, a);
                var c = new Vector2(x0 + s / 2, row.center.y);
                Motion.Shine(c, s * 2.6f, t, it.c, 0.35f + 0.6f * (1 - UiMotion.Clamp01(at / 0.6f)));
                var ir = new Rect(c.x - sz / 2, c.y - sz / 2, sz, sz);
                if (it.cur >= 0) Icons.Currency(ir, (Icons.Cur)it.cur); else Icons.Draw(ir, it.icon, it.c);
                var tr = new Rect(x0 + s + 8, row.y, w - s - 8, row.height);
                if (it.n > 0) { Ui.Text(new Rect(tr.x, tr.y + (named ? 1 : 9), tr.width, 21), Ui.Fmt(EndScene.Count(it.n, at)), 17, Palette.Hex("#fff3d2"), FontStyle.Bold); if (named) Ui.Text(new Rect(tr.x, tr.y + 21, tr.width, 16), it.what, 12, Palette.Hex("#c9bda6")); }
                else Ui.Text(tr, it.what, 13, it.c, FontStyle.Bold);
                GUI.color = keep;
            }
        }

        void DrawEndButtons(EndScene.Page page, ResultsSpec spec, int rewards, Rect s, float tap, float t)
        {
            float a = UiMotion.Smooth((t - EndScene.ButtonsAt(spec.Win ? rewards : 0)) / EndScene.ButtonsSecs); if (a <= 0) return;   // nothing invisible can be tapped: the last taps of the fight must not press Next
            GUI.color = new Color(1, 1, 1, a); var row = Ui.ToRect(page.Buttons);
            var keep = Color.white;
            // Replay and Climb at the top left, Stats at the top right: the same round buttons as in the fight.
            float bx = s.x + 6, by = s.y + 6;
            if (CanClimb)
            {
                if (_spec.Mode == BattleMode.Stage) { if (RoundButton(new Rect(bx, by, tap, tap), Icon.Loop, Words.Replay, G.S.settings.autoReplay)) ToggleAutoReplay(); bx += tap + 10; }
                if (RoundButton(new Rect(bx, by, tap, tap), Icon.Climb, Words.Climb, Climbing)) ToggleClimb();
            }
            if (RoundButton(new Rect(s.xMax - tap - 6, by, tap, tap), Icon.Trophy, "Stats", false)) _endTable = true;
            if (_climbPending) { ClimbBar(row); GUI.color = keep; return; }
            // The way on is the one lit thing at the right; the other ways are plain lettering.
            int n = spec.Buttons.Count; if (n == 0) { GUI.color = keep; return; }
            int main = spec.Buttons.FindLastIndex(b => b.role != UiRole.Secondary); if (main < 0) main = n - 1;
            float mw = Mathf.Min(220, row.width * 0.3f), x = row.x, w = n > 1 ? Mathf.Min(170, (row.width - mw - 16) / (n - 1)) : 0; int hit = -1;
            var mr = new Rect(row.xMax - mw, row.y, mw, row.height);
            // The note (runs left, the Replay so far): beside a lone button, else over the way on.
            if (spec.Note != null) Ui.Text(n == 1 ? new Rect(row.x, row.y, row.width - mw - 20, row.height) : new Rect(mr.x - 20, mr.y - 24, mr.width + 20, 18), spec.Note, n == 1 ? 14 : 12, Palette.Text, FontStyle.Normal, n == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            if (spec.Win && spec.Buttons[main].role == UiRole.Primary) Motion.Shine(mr.center, mw * 1.7f, t, Palette.Gold, 0.45f + 0.15f * Mathf.Sin(t * 2.4f));
            if (Ui.Button(mr, spec.Buttons[main].label, Ui.Of(spec.Buttons[main].role), 19)) hit = main;
            for (int i = 0; i < n; i++)
            {
                if (i == main) continue;
                var r = new Rect(x, row.y, w, row.height); x += w;
                bool held = Ui.Held(r);
                Ui.Text(r, spec.Buttons[i].label, 16, held ? Palette.Gold : Palette.Hex("#e9dcc0"), FontStyle.Bold, TextAnchor.MiddleCenter, false, true);
                GUI.color = new Color(Palette.Gold.r, Palette.Gold.g, Palette.Gold.b, a * (held ? 0.9f : 0.4f)); Motion.Beam(new Rect(r.x + 14, r.yMax - 12, r.width - 28, 1.5f)); GUI.color = new Color(1, 1, 1, a);
                if (Ui.Button(r, "", Ui.Kind.Ghost)) hit = i;
            }
            GUI.color = keep;
            if (hit >= 0) spec.Buttons[hit].go();
        }

        void ShowEndStats() { if (_end != null) _endTable = true; }   // also called by name from tools/look
        // Stats: the table every mode had, over the scene, without its buttons; the cross or a tap outside goes back.
        void DrawEndTable(Rect s, float tap)
        {
            Fade(Ui.Screen01, Color.black, 0.62f);
            float w = UiLayout.ModalWidth(s.width, UiLayout.ResultsMaxW(Ui.FullW, tap, true)), h = Mathf.Min(Ui.H - 24, 372);
            var box = new Rect(s.center.x - w / 2, (Ui.H - h) / 2, w, h);
            Ui.Card(box, true); Ui.Heading(new Rect(box.x, box.y + 14, box.width, 34), _endTitle, 24, TextAnchor.MiddleCenter);
            var x = new Rect(box.xMax - tap - 4, box.y + 4, tap, tap);
            if (Ui.Button(x, "", Ui.Kind.Ghost)) { _endTable = false; return; }
            Icons.Draw(new Rect(x.center.x - 9, x.center.y - 9, 18, 18), Icon.Close, Palette.Text);
            DrawResults(new Rect(box.x + 16, box.y + 56, box.width - 32, box.height - 72), _end);
            if (Event.current.type == EventType.MouseDown && !box.Contains(Event.current.mousePosition)) { _endTable = false; Event.current.Use(); }
        }
    }
}
