// Menu motion: the clock, the pressed button, the page slide, the dialog's way in and the summon reveal. The timings and curves
// are Core/UiMotion.cs. Offsets and fades are applied on Repaint only: every other event (a tap, a text box, layout) sees the
// page where it ends up, so a tap during a slide works. A page slide costs two extra matrices and a colour, no allocations.
// Settings > Accessibility > Reduce motion leaves the fades only. Screenshot tours show the end state at once; filmed clips
// (Time.captureFramerate) move.
using System;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static partial class Motion
    {
        public static float Now { get; private set; }
        public static bool On => !App.InShots || Time.captureFramerate > 0;
        public static bool Moves => On && !Access.ReduceMotion;
        public static void Tick()
        {
            Now += UiMotion.Step(Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Time.unscaledDeltaTime);
            // The finger is up. Said here, not by the button: its page may be gone, and it would still look pressed on the way back.
            if (_any && _up < 0 && !PretendTouch.HasValue && !Input.GetMouseButton(0)) { _from = Amount; _up = Now; }
        }

        // ---------- the pressed button ----------
        // One finger, one button: it is known by where its middle is on the screen.
        static bool _any, _tapped; static Vector2 _key; static float _down, _up = -1, _from;
        public static Vector2? PretendTouch;   // a filmed menu (ShotsMode.Video): where the pretend finger is, in screen pixels, y down
        public static bool PretendIn(Rect r)
        {
            if (!PretendTouch.HasValue) return false;
            Vector2 a = GUIUtility.GUIToScreenPoint(r.min), b = GUIUtility.GUIToScreenPoint(r.max), p = PretendTouch.Value;
            return p.x >= a.x && p.x <= b.x && p.y >= a.y && p.y <= b.y;
        }
        // What is moving right now (a page by Shift, a dialog by Grow about About, screen pixels) is taken back out, so a button
        // held during a slide stays the same button.
        public static Vector2 Shift, About; public static float Grow = 1;
        public static void Settled() { Shift = About = Vector2.zero; Grow = 1; }
        static Vector2 Middle(Rect r) => (GUIUtility.GUIToScreenPoint(r.center) - Shift - About) / Grow + About;
        static bool Mine(Rect r) => _any && (Middle(r) - _key).sqrMagnitude < 4;
        static float Amount => _up < 0 ? UiMotion.Press(Now - _down + UiMotion.PressSecs / 3) : UiMotion.Release(Now - _up, _from);

        // How far the button at r is pressed in (1 down, a little under 0 as it springs back), and its light. Ui.Button calls it on
        // Repaint; nearly every button returns on the first line.
        public static float Press(Rect r, bool held, out float glow, out float ring)
        {
            glow = ring = 0;
            if (!held && !_any) return 0;
            if (!On) { glow = held ? 1 : 0; return glow; }
            bool mine = Mine(r);
            if (held)
            {
                if (!mine || _up >= 0) { _any = true; _tapped = PretendTouch.HasValue; _key = Middle(r); _down = Now; _up = -1; }
                glow = Amount;
                return Moves ? glow : 0;
            }
            if (!mine) return 0;
            if (_up < 0) { _from = Amount; _up = Now; }
            float k = (Now - _up) / UiMotion.ReleaseSecs;
            if (k >= 1) { _any = false; return 0; }
            glow = _from * (1 - k); ring = _tapped && Moves ? Mathf.Max(0.001f, k) : 0;
            return Moves ? Amount : 0;
        }
        // A tap went through: it springs back even when it was too quick for a frame to show it held.
        public static void Tapped(Rect r)
        {
            if (!On) return;
            if (!Mine(r)) { _any = true; _key = Middle(r); _up = Now; _from = 1; }
            _tapped = true;
        }
        // The pretend finger, so a film shows where the taps are.
        public static void DrawTouch()
        {
            if (!PretendTouch.HasValue || Event.current.type != EventType.Repaint) return;
            Warm(); float s = 84 * Ui.Scale; var p = PretendTouch.Value;
            Tinted(new Rect(p.x - s / 2, p.y - s / 2, s, s), _glow, new Color(1, 1, 1, 0.5f));
        }
        // A card whose own button is drawn over it later (hero and mode cards): it sinks with the press.
        public static Rect Sink(Rect r, float share = 0.025f)
        {
            if (!_any || !Moves || !Mine(r)) return r;
            float a = Amount * share, dx = r.width * a, dy = r.height * a;
            return new Rect(r.x + dx, r.y + dy, r.width - 2 * dx, r.height - 2 * dy);
        }

        // ---------- drawing ----------
        // Everything drawn until the matrix is put back grows about c (layout units) by sx, sy. Never inside a scroll view.
        public static Matrix4x4 Scaled(Vector2 c, float sx, float sy)
        {
            var m = GUI.matrix; var p = m.MultiplyPoint3x4(c);
            return Matrix4x4.TRS(p, Quaternion.identity, new Vector3(sx, sy, 1)) * Matrix4x4.Translate(-p) * m;
        }
        internal static void Turned(Texture2D t, Vector2 c, float size, float degrees, Color col)
        {
            var keep = GUI.matrix; var p = keep.MultiplyPoint3x4(c);
            GUI.matrix = Matrix4x4.TRS(p, Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.Translate(-p) * keep;
            Tinted(new Rect(c.x - size / 2, c.y - size / 2, size, size), t, col);
            GUI.matrix = keep;
        }
        static void Tinted(Rect r, Texture2D t, Color col)
        {
            if (col.a <= 0.003f) return;
            var keep = GUI.color; GUI.color = keep * col; GUI.DrawTexture(r, t); GUI.color = keep;
        }
        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        // A rounded outline in one colour, faded with GUI.color (Ui.Round keeps a texture per colour, so a fade must not go through it).
        public static void Ring(Rect r, Color c, float alpha, int radius)
        {
            var keep = GUI.color; GUI.color = A(keep, keep.a * alpha); Ui.Round(r, new Color(c.r, c.g, c.b, 0), c, radius); GUI.color = keep;
        }

        static Texture2D _glow, _rays, _seal, _sheen, _wave, _beam, _star;
        static System.Threading.Tasks.Task<Color32[][]> _shapes;
        const int GlowN = 64, RaysN = 128, SealN = 256, SheenN = 64, WaveN = 256, BeamN = 64, StarN = 64;
        static Color32[] Shape(int n, Func<float, float, float> alpha)
        {
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1))));
            return px;
        }
        static Texture2D Tex(int n, Color32[] px)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
        static float Line(float d, float half) => Mathf.Clamp01(1.5f - Mathf.Abs(d) / half);
        // The reveal's soft shapes, worked out on another thread at start-up (27 ms on the main thread of a CI machine) and
        // uploaded when the Summon page first opens, so the first tap never waits for them.
        public static void Prepare() => _shapes ??= System.Threading.Tasks.Task.Run(() => new[]
        {
            Shape(GlowN, (x, y) => { float d = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)); return d * d * (3 - 2 * d); }),
            Shape(RaysN, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x), w = 0.5f + 0.5f * Mathf.Cos(a * 9 + Mathf.Sin(a * 3) * 1.3f), f = Mathf.Clamp01(1 - d);
                return w * w * w * f * f * Mathf.Clamp01(d * 5) * 1.6f;
            }),
            // The seal: two rings, a star of two squares between them, and marks around the edge.
            Shape(SealN, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x) * Mathf.Rad2Deg, v = Mathf.Max(Line(d - 0.95f, 0.012f), Line(d - 0.78f, 0.009f));
                float mark = Mathf.Abs(Mathf.Repeat(a, 15f) - 7.5f) * Mathf.Deg2Rad * d;
                if (d > 0.82f && d < 0.91f) v = Mathf.Max(v, Line(mark, 0.01f));
                float q = 0.78f * 0.7071f, s1 = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)), s2 = (Mathf.Abs(x) + Mathf.Abs(y)) * 0.7071f;
                return Mathf.Max(v, 0.75f * Mathf.Max(Line(s1 - q, 0.008f), Line(s2 - q, 0.008f)));
            }),
            Shape(SheenN, (x, y) => { float d = (x + y * 0.35f) / 0.32f; return Mathf.Exp(-d * d) * Mathf.Clamp01((1 - Mathf.Abs(x)) * 4); }),
            // The shock wave: a thin bright front with a soft trail inside it.
            Shape(WaveN, (x, y) => { float d = Mathf.Sqrt(x * x + y * y), f = (d - 0.9f) / 0.045f; return Mathf.Max(Mathf.Exp(-f * f), d < 0.9f ? 0.45f * Mathf.Pow(d / 0.9f, 7) : 0) * Mathf.Clamp01((1 - d) * 25); }),
            // A shaft of light: it starts at the left edge, widens and dies away to the right.
            Shape(BeamN, (x, y) => { float k = (x + 1) / 2, w = 0.16f + 0.75f * k, f = y / w; return Mathf.Exp(-3.2f * f * f) * (1 - k) * (1 - k) * Mathf.Clamp01(k * 9) * Mathf.Clamp01((1 - Mathf.Abs(y)) * 6); }),
            // The glint of a facet: four thin points and a bright heart.
            Shape(StarN, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y), f = Mathf.Clamp01(1 - d);
                return f * f * (0.022f / (Mathf.Abs(x) + 0.018f) + 0.022f / (Mathf.Abs(y) + 0.018f)) * 0.8f + Mathf.Exp(-d * d * 60);
            }),
        });
        static void Warm()
        {
            if (_glow != null) return;
            float t0 = Time.realtimeSinceStartup;
            Prepare(); var px = _shapes.Result;
            _glow = Tex(GlowN, px[0]); _rays = Tex(RaysN, px[1]); _seal = Tex(SealN, px[2]); _sheen = Tex(SheenN, px[3]); _wave = Tex(WaveN, px[4]); _beam = Tex(BeamN, px[5]); _star = Tex(StarN, px[6]);
            _shapes = null;
            Debug.Log($"SBPERF summon shapes {(Time.realtimeSinceStartup - t0) * 1000:0.0} ms");
        }
        public static Texture2D GlowTex { get { Warm(); return _glow; } }
        public static Texture2D RaysTex { get { Warm(); return _rays; } }
        // A soft light with slowly turning rays round a point (the end of a fight: the title, a reward, the way on).
        public static void Shine(Vector2 c, float size, float t, Color col, float a)
        {
            if (Event.current.type != EventType.Repaint || a <= 0) return;
            Warm(); Tinted(Around(c, size), _glow, A(col, 0.55f * a));
            if (size > 60) Turned(_rays, c, size * 1.15f, Access.ReduceMotion ? 0 : t % 360 * 8, A(col, 0.5f * a));
        }
        // A soft round light in one colour, without rays.
        public static void Glow(Vector2 c, float size, Color col, float a)
        {
            if (Event.current.type != EventType.Repaint || a <= 0) return;
            Warm(); Tinted(Around(c, size), _glow, A(col, a));
        }
        // A thin line that fades out to both ends, in GUI.color.
        public static void Beam(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            Warm(); GUI.DrawTextureWithTexCoords(r, _glow, new Rect(0, 0.5f, 1, 0.01f));
        }
        public static void Ready() { if (!Moves) return; Warm(); Sheets(); }

        // Light behind the best card once it has turned: it dies away, and stays, slowly turning, behind a Legendary or better.
        public static void Halo(Rect card, float t, Rarity rarity)
        {
            if (Event.current.type != EventType.Repaint || t < 0 || rarity < Rarity.Epic || !Moves) return;
            float a = UiMotion.EaseOut(t / 0.25f), stay = rarity >= Rarity.Legendary ? 0.55f : 0; a *= stay + (1 - stay) * (1 - UiMotion.Smooth((t - 0.4f) / 1.2f));
            if (a <= 0) return;
            Warm(); var c = Palette.Rarity(rarity); float size = card.height * 1.5f;
            Tinted(Around(card.center, size * 1.05f), _glow, A(c, 0.5f * a)); Turned(_rays, card.center, size * 1.35f, t * 9, A(c, 0.9f * a));
        }
        // A band of light across a card that has just turned over (Epic and better), and its rim flaring once.
        public static void Sheen(Rect r, float t, Rarity rarity)
        {
            if (Event.current.type != EventType.Repaint || t < 0) return;
            var c = Palette.Rarity(rarity); float k = t / 0.4f;
            if (k < 1) { float g = 2 + (rarity >= Rarity.Epic ? 12 : 6) * UiMotion.EaseOut(k); Ring(new Rect(r.x - g, r.y - g, r.width + 2 * g, r.height + 2 * g), c, 1 - k, 12); }
            float s = (t - 0.08f) / UiMotion.SheenSecs;
            if (rarity < Rarity.Epic || s <= 0 || s >= 1) return;
            Warm();
            var keep = GUI.color; GUI.color = keep * new Color(1f, 0.95f, 0.8f, rarity >= Rarity.Legendary ? 0.75f : 0.45f);
            GUI.DrawTextureWithTexCoords(r, _sheen, new Rect(1 - 2 * UiMotion.Smooth(s), 0, 1, 1)); GUI.color = keep;
        }
        static Rect Around(Vector2 c, float size) => new Rect(c.x - size / 2, c.y - size / 2, size, size);
    }

    public sealed partial class App
    {
        // ---------- pages ----------
        ScreenId _shown; bool _shownSet, _pageBack, _pagePushed; int _pageDir; float _pageT0 = -10; string _pageFrom; Matrix4x4 _pageMatrix;
        bool PageMoving => Motion.On && Motion.Now - _pageT0 < UiMotion.PageSecs;
        // The bottom tab a page belongs to: lit in the bar, and which way pages slide.
        bool NavOn(ScreenId tab, ScreenId s) => s == tab || (tab == ScreenId.Home && (s == ScreenId.Market || s == ScreenId.Achievements || s == ScreenId.Quests || s == ScreenId.Calendar)) || (tab == ScreenId.Modes && (s == ScreenId.Hunt || s == ScreenId.Events || s == ScreenId.Campaign || s == ScreenId.Prep || s == ScreenId.Orchard)) || (tab == ScreenId.Heroes && (s == ScreenId.Hero || s == ScreenId.Equip))
            || ((s == ScreenId.Titan || s == ScreenId.Dungeon || s == ScreenId.ArenaPvp) && tab == CameFrom(s, ScreenId.Trials)) // the tab it was opened from
            || (tab == ScreenId.Friends && FriendsScreen(s));
        int NavTab(ScreenId s) { for (int i = 0; i < NavItems.Length; i++) if (NavOn(NavItems[i].id, s)) return i; return -1; }

        // Notices a new page however it was opened, before anything of it is drawn.
        void PageCheck()
        {
            if (_shownSet && Screen == _shown) return;
            if (_shownSet)
            {
                bool cut = Screen == ScreenId.Battle || _shown == ScreenId.Battle || Screen == ScreenId.Intro || _shown == ScreenId.Intro;   // in and out of a fight: a fade
                bool back = _pageBack || (_shown == ScreenId.Equip && Screen == ScreenId.Hero);
                _pageDir = cut ? 0 : UiMotion.PageDir(NavTab(_shown), NavTab(Screen), TabRoot(_shown), TabRoot(Screen), back);
                _pageFrom = cut ? null : BackdropOf(_shown); _pageT0 = Motion.Now;
                if (Screen == ScreenId.Summon) Motion.Ready(); else if (_shown == ScreenId.Summon) Motion.DropSheets();
            }
            _shown = Screen; _shownSet = true; _pageBack = false;
        }
        void PageIn()
        {
            if (!PageMoving || Event.current.type != EventType.Repaint) return;
            float t = Motion.Now - _pageT0;
            _pagePushed = true; _pageMatrix = GUI.matrix;
            Motion.Shift = new Vector2(UiMotion.PageX(t, _pageDir, Access.ReduceMotion) * Ui.Scale, 0);
            GUI.matrix = Matrix4x4.Translate(Motion.Shift) * _pageMatrix;
            GUI.color = new Color(1, 1, 1, UiMotion.PageAlpha(t));
        }
        void PageOut() { if (_pagePushed) { _pagePushed = false; Motion.Settled(); GUI.matrix = _pageMatrix; GUI.color = Color.white; } }

        // The gold mark in the bottom bar glides to the tab just opened, whose picture swells once. Returns its place in tabs
        // (-1: none lit) and how far the move is.
        float _navFrom = -1, _navT0 = -10; int _navTo = -1;
        (float at, float k) NavMark(int on)
        {
            float k = Motion.Moves ? UiMotion.Clamp01((Motion.Now - _navT0) / UiMotion.NavSecs) : 1;
            if (on != _navTo)
            {
                _navFrom = _navTo < 0 || on < 0 ? on : Mathf.Lerp(_navFrom, _navTo, UiMotion.EaseOut(k));
                _navTo = on; _navT0 = Motion.Now; k = Motion.Moves ? 0 : 1;
            }
            return (on < 0 ? -1 : Mathf.Lerp(_navFrom, _navTo, UiMotion.EaseOut(k)), k);
        }

        // ---------- dialogs ----------
        float _modalT0 = -10; bool _modalPushed; Matrix4x4 _modalMatrix;
        // Grows and fades the dialog in; what is drawn until ModalSettled moves with it.
        void ModalIn(Rect box)
        {
            float t = Motion.Now - (_reveal != null && Motion.Moves ? _reveal.T0 + _reveal.Open : _modalT0);
            if (!Motion.On || t >= UiMotion.ModalSecs || Event.current.type != EventType.Repaint) return;
            _modalPushed = true; _modalMatrix = GUI.matrix;
            float s = UiMotion.ModalScale(t, Access.ReduceMotion);
            Motion.About = _modalMatrix.MultiplyPoint3x4(box.center); Motion.Grow = s;
            GUI.matrix = Motion.Scaled(box.center, s, s);
            GUI.color = new Color(1, 1, 1, UiMotion.ModalAlpha(t));
        }
        void ModalSettled() { if (_modalPushed) { _modalPushed = false; Motion.Settled(); GUI.matrix = _modalMatrix; GUI.color = Color.white; } }

        // ---------- the summon reveal ----------
        sealed class SummonShow
        {
            public float T0, Open; public int N, Best, Steps; public bool Burst, Skipped; public bool Landed; public Action Land; public string Title; public Icons.Cur Shard; public Color Own, Colour;
            public float T => Motion.Now - T0;
            public bool Charging => T < Open;
        }
        SummonShow _reveal;
        // Starts when DoSummon has opened its dialog. land: the fanfare and the burst, as the best card turns. title: once its face shows.
        void StartReveal(int n, int best, Icons.Cur shard, Color own, Rarity rarity, string title, Action land)
        {
            int steps = StoneOpening.Steps(rarity);
            _reveal = new SummonShow { N = n, Best = best, Shard = shard, Own = own, Colour = Palette.Rarity(rarity), Title = title, Land = land, Steps = steps, Open = StoneOpening.OpenAt(steps),
                T0 = Motion.Now - (Motion.Moves ? 0 : 1000), Skipped = !Motion.Moves };
            if (Motion.Moves) Sound.I?.Opening(rarity);
            RevealTick();
        }
        void RevealTick()
        {
            if (_reveal == null) return;
            if (!ModalOpen) { Sound.I?.StopOpening(); _reveal = null; return; }
            if (!_reveal.Burst && _reveal.T >= StoneOpening.BurstAt(_reveal.Steps)) { _reveal.Burst = true; if (!_reveal.Skipped) Sound.I?.StoneBurst(_reveal.Steps); }
            if (!_reveal.Landed && _reveal.T >= UiMotion.LandAt(_reveal.N, _reveal.Open)) { _reveal.Landed = true; _reveal.Land(); }
            if (_reveal.T >= UiMotion.NameAt(_reveal.N, _reveal.Open)) _modalTitle = _reveal.Title;
        }
        // A tap (or Back) before every card is up goes straight there. True when it was the reveal's, so nothing else may take it.
        bool SkipReveal()
        {
            if (_reveal == null || !UiMotion.TapIsForReveal(_reveal.T, _reveal.N, _reveal.Open)) return false;
            if (UiMotion.TapSkips(_reveal.T, _reveal.N, _reveal.Open))
            {
                if (_reveal.Charging) { _reveal.Skipped = true; Sound.I?.StopOpening(); }   // nothing of a burst that wasn't seen
                _reveal.T0 = Motion.Now - UiMotion.RevealSecs(_reveal.N, _reveal.Open); RevealTick();
            }
            return true;
        }
        // The stone breaking open, instead of the dialog. False once the dialog should be drawn; its last pieces fly on behind it.
        bool DrawReveal(Rect safe)
        {
            if (_reveal == null) return false;
            if (Event.current.type == EventType.MouseDown && SkipReveal()) { Event.current.Use(); return true; }   // the tap that skips never lands on a button
            if (!_reveal.Skipped) Motion.Opening(Ui.Screen01, safe.center, _reveal.T, _reveal.Steps, _reveal.N, _reveal.Shard, _reveal.Own);
            if (!_reveal.Charging) return false;
            if (!ShotNoHints && _reveal.T > 0.3f) Ui.Text(new Rect(safe.x, safe.yMax - 34, safe.width, 20), Loc.T("summon.skip", "Tap to skip"), 12, Palette.Hex("#c4b89f"), FontStyle.Normal, TextAnchor.MiddleCenter);
            return true;
        }
        void BestHalo(Rect card, Rarity rarity) { if (_reveal != null) Motion.Halo(card, _reveal.T - UiMotion.LandAt(_reveal.N, _reveal.Open) - UiMotion.FlipSecs / 2, rarity); }
        // Card i of the summon: its back until it turns, then face. The face's own light follows.
        void TurnCard(Rect r, int i, Rarity rarity, Action<Rect> face)
        {
            float t = _reveal == null ? 1000 : _reveal.T - UiMotion.FlipAt(i, _reveal.N, _reveal.Best, _reveal.Open);
            if (t >= UiMotion.FlipSecs) { face(r); Motion.Sheen(r, t - UiMotion.FlipSecs, rarity); return; }
            var (w, on) = t <= 0 ? (1f, false) : UiMotion.Flip(t);
            bool paint = Event.current.type == EventType.Repaint; var keep = GUI.matrix;
            if (paint) GUI.matrix = Motion.Scaled(r.center, Mathf.Max(0.02f, w), 1);
            if (on) face(r);
            else if (paint)
            {
                Ui.Row(r, new Color(0.09f, 0.07f, 0.13f, 1f), _reveal.Own);
                float s = Mathf.Min(r.width, r.height) * 0.42f;
                Icons.Currency(new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s), _reveal.Shard);
            }
            if (paint) GUI.matrix = keep;
        }
        // The words under a card come up once it has turned.
        float RevealWords => _reveal == null ? 1 : UiMotion.EaseOut((_reveal.T - UiMotion.RevealSecs(_reveal.N, _reveal.Open)) / 0.2f);
    }
}
