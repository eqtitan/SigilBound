// A summon stone breaking open, drawn over the dimmed page: it rises spinning, burns brighter with a ring of colour for every step
// of rarity, cracks, holds its breath and bursts. When everything happens is Core/StoneOpening; the stone itself is a sheet of
// pictures (Tools~/skin/shard_stones.py --sheet), loaded when the Summon page opens and let go when it closes. All of it is plain
// blended quads: Low draws about half as many. The one flash, at the burst, follows Settings > Accessibility > Flash effects;
// Reduce motion never comes here (App.StartReveal shows the result at once).
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static partial class Motion
    {
        static readonly ResourceRequest[] _sheets = new ResourceRequest[6];   // two a stone: the pictures, the light over them
        static void Sheets()
        {
            if (!Skin.On) return;
            for (int i = 0; i < 6; i++) _sheets[i] ??= Resources.LoadAsync<Texture2D>("Skin/summon/shard_" + StoneNames[i / 2] + (i % 2 == 0 ? "_open" : "_flare"));
        }
        static readonly string[] StoneNames = { "worn", "mystic", "radiant" };
        static Texture2D Sheet(Icons.Cur shard, int part)
        {
            Sheets(); int i = (shard == Icons.Cur.MysticShard ? 1 : shard == Icons.Cur.RadiantShard ? 2 : 0) * 2 + part;
            return _sheets[i]?.asset as Texture2D;   // waits here if a very quick tap beat the loading
        }
        public static void DropSheets()
        {
            for (int i = 0; i < 6; i++) { if (_sheets[i] != null && _sheets[i].asset != null) Resources.UnloadAsset(_sheets[i].asset); _sheets[i] = null; }
        }

        // A turned quad of any shape: c is the point of it at (px, py) of its own width and height, and it turns about c.
        static void Quad(Texture2D t, Vector2 c, float w, float h, float px, float py, float degrees, Color col, Rect uv)
        {
            if (col.a <= 0.003f || w < 0.5f || h < 0.5f) return;
            var keep = GUI.matrix; var kc = GUI.color; var p = keep.MultiplyPoint3x4(c);
            if (degrees != 0) GUI.matrix = Matrix4x4.TRS(p, Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.Translate(-p) * keep;
            GUI.color = kc * col; GUI.DrawTextureWithTexCoords(new Rect(c.x - w * px, c.y - h * py, w, h), t, uv);
            GUI.color = kc; GUI.matrix = keep;
        }
        static readonly Rect Whole = new Rect(0, 0, 1, 1);
        static void Beam(Vector2 c, float length, float width, float degrees, Color col) => Quad(_beam, c, length, width, 0, 0.5f, degrees, col, Whole);
        static void Star(Vector2 c, float size, float degrees, Color col) => Quad(_star, c, size, size, 0.5f, 0.5f, degrees, col, Whole);
        static float Rnd(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f, 1);
        static Vector2 Way(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        static Rect Uv(int cell) => Ui.ToRect(StoneOpening.Cell(cell));

        // The stone at c, size across, showing cell at (a turn may stand between two); heat: how hard it burns, wave: where the light
        // running up through its veins is (0 foot, 1 top).
        static void Stone(Icons.Cur shard, Vector2 c, float size, float at, float heat, float wave, float alpha)
        {
            var pic = Sheet(shard, 0); var light = Sheet(shard, 1); var r = Around(c, size);
            if (pic == null) { var kc = GUI.color; GUI.color = A(kc, kc.a * alpha); Icons.Currency(Around(c, size * 0.8f), shard, heat); GUI.color = kc; return; }
            int a = Mathf.FloorToInt(at), b = a; float k = at - a;
            if (at < StoneOpening.SpinCells + 0.01f) { a %= StoneOpening.SpinCells; b = (a + 1) % StoneOpening.SpinCells; } else k = 0;
            float na = Mathf.Min(1, 2 * (1 - k)), nb = Mathf.Min(1, 2 * k);   // two steps of the turn melt together, never see-through
            Quad(pic, c, size, size, 0.5f, 0.5f, 0, new Color(1, 1, 1, alpha * na), Uv(a));
            if (nb > 0) Quad(pic, c, size, size, 0.5f, 0.5f, 0, new Color(1, 1, 1, alpha * nb), Uv(b));
            if (light == null) return;
            var uv = Uv(k < 0.5f ? a : b);
            if (wave < -1) { Quad(light, c, size, size, 0.5f, 0.5f, 0, new Color(1, 1, 1, alpha * heat), uv); return; }
            // The light over it in bands, so it can run up the stone. They meet on whole screen pixels, or a dark line shows between them.
            const int bands = 12; var keep = GUI.color; float px = Mathf.Max(0.01f, GUI.matrix.m11), oy = GUI.matrix.m13, top = r.y;
            for (int i = 0; i < bands; i++)
            {
                float next = i == bands - 1 ? r.yMax : (Mathf.Round((r.y + (i + 1f) * size / bands) * px + oy) - oy) / px;
                float y = 1 - (i + 0.5f) / bands, d = (y - wave) / 0.16f, h = Mathf.Clamp01(heat + 0.7f * Mathf.Exp(-d * d) * (1 - heat));
                GUI.color = A(keep, keep.a * alpha * h);
                GUI.DrawTextureWithTexCoords(new Rect(r.x, top, size, next - top), light, new Rect(uv.x, uv.y + uv.height * (r.yMax - next) / size, uv.width, uv.height * (next - top) / size));
                top = next;
            }
            GUI.color = keep;
        }

        // Everything at t seconds after the tap. n: how many are summoned (ten small stones fly into one). own: the stone's colour.
        public static void Opening(Rect all, Vector2 c, float t, int steps, int n, Icons.Cur shard, Color own)
        {
            float burst = StoneOpening.BurstAt(steps), u = t - burst;
            if (Event.current.type != EventType.Repaint || u > StoneOpening.BlastSecs) return;
            Warm();
            bool low = Quality.I != null && Quality.I.Tier == 0; float tall = Mathf.Min(all.height * 0.62f, 330);
            // The light starts paler than any rarity's, so gold is only ever a Legendary, a Radiant stone's too.
            own = Color.Lerp(shard == Icons.Cur.WornShard ? Palette.Hex("#ff8a4a") : own, Color.white, shard == Icons.Cur.RadiantShard ? 0.6f : 0.25f);
            var last = steps > 0 ? Palette.Rarity((Rarity)steps) : own;
            if (u >= 0) { Blast(all, c, u, steps, shard, last, tall, low); return; }

            float come = UiMotion.EaseOut(t / StoneOpening.RiseSecs), hush = StoneOpening.Hush(t, steps), heat = StoneOpening.Heat(t, steps), quiet = 1 - 0.85f * hush;
            int beats = StoneOpening.Beats(t, steps), crack = StoneOpening.CrackStep(t, steps);
            float since = beats > 0 ? t - StoneOpening.BeatAt(beats) : 9, thump = 1 - UiMotion.EaseOut(since / 0.3f);
            var col = beats == 0 ? own : Color.Lerp(beats == 1 ? own : Palette.Rarity((Rarity)(beats - 1)), Palette.Rarity((Rarity)beats), UiMotion.Smooth(since / 0.09f));
            var hot = Color.Lerp(col, Color.white, 0.6f);
            Tinted(all, Texture2D.whiteTexture, new Color(0.01f, 0.005f, 0.03f, 0.45f * come + 0.4f * hush));

            // The light around it.
            float reach = tall * (1.7f + 0.5f * heat + 0.35f * thump + 0.12f * beats);
            Tinted(Around(c, reach * 1.25f), _glow, A(col, come * quiet * (0.30f + 0.4f * heat)));
            Turned(_rays, c, reach * 1.7f, t * 26, A(col, come * quiet * (0.25f + 0.6f * heat))); Turned(_rays, c, reach * 1.25f, 40 - t * 41, A(hot, come * quiet * 0.45f * heat));
            Turned(_seal, c, tall * (1.55f - 0.15f * come + 0.1f * thump), -t * 50, A(col, come * quiet * (0.3f + 0.35f * heat)));
            if (steps >= 3 && beats >= 3) Turned(_seal, c, tall * 2.05f, t * 34, A(col, quiet * 0.45f * UiMotion.EaseOut(since / 0.3f)));   // a second seal for a Legendary

            // Embers drawn in from all sides; in the hush the last of them fall into the stone.
            int embers = low ? 14 : 30;
            for (int i = 0; i < embers; i++)
            {
                float k = Mathf.Repeat(t * (0.8f + 0.5f * Rnd(i, 1)) + Rnd(i, 2), 1), d = tall * (0.35f + 0.95f * (1 - k * k)) * (1 - 0.7f * hush), a = i * 2.39996f + t * (0.7f + Rnd(i, 3)), s = tall * (0.03f + 0.035f * Rnd(i, 4));
                Tinted(Around(c + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.8f), s), _glow, A(hot, come * (1 - hush) * Mathf.Sin(k * Mathf.PI)));
            }

            // The stone: up from below, a jump at every beat, a tremble as it cracks, drawn tight in the hush.
            float front = StoneOpening.CrackAt(steps), split = UiMotion.Clamp01((t - front) / StoneOpening.CrackSecs), tremble = tall * 0.016f * split * (1 - hush);
            float size = tall * (0.45f + 0.55f * come) * (1 + 0.10f * thump + 0.10f * split * split - 0.12f * hush);
            var p = c + new Vector2(Mathf.Sin(t * 71) * tremble, (1 - come) * tall * 0.75f + Mathf.Sin(t * 57 + 1) * tremble + Mathf.Sin(t * 2.4f) * tall * 0.015f * (1 - split));
            if (n > 1 && t < 0.75f)
                for (int i = 0; i < n; i++)   // ten stones circle in and become one
                {
                    float k = UiMotion.Clamp01((t - i * 0.018f) / 0.56f), a = i * 2 * Mathf.PI / n + 3.4f * k * k - 1.2f, d = tall * 1.15f * (1 - k * k);
                    if (k < 1) Stone(shard, p + new Vector2(Mathf.Cos(a) * d * 1.35f, Mathf.Sin(a) * d * 0.7f), tall * (0.34f - 0.14f * k), (i * 5 + t * 30) % StoneOpening.SpinCells, 0.35f + 0.5f * k, 0.5f, UiMotion.Smooth(t / 0.12f) * UiMotion.Smooth((1 - k) * 5));
                }
            float wave = Mathf.Repeat(t * 1.35f, 1) * 1.6f - 0.3f;
            Stone(shard, p, size, crack >= 0 ? StoneOpening.SpinCells + crack : Mathf.Repeat(StoneOpening.Turn(t, steps), StoneOpening.SpinCells), heat, crack >= 0 ? -9 : wave, UiMotion.Smooth(t / 0.2f));
            Tinted(Around(p, size * 0.95f), _glow, A(hot, 0.30f * thump + 0.35f * split * split * quiet));

            // Light breaking out through the cracks, a few shafts more with every step.
            for (int i = 0; crack >= 0 && i < (crack + 1) * (low ? 1 : 2); i++)
            {
                float born = front + StoneOpening.CrackStepAt(low ? i : i / 2), k = UiMotion.EaseOut((t - born) / 0.12f), a = i * 137.5f + 20 + (t - born) * (i % 2 == 0 ? 16 : -12);
                Beam(p + Way(a * Mathf.Deg2Rad) * size * 0.06f, size * (0.75f + 0.75f * Rnd(i, 5)) * k, size * (0.12f + 0.16f * Rnd(i, 6)), a, A(i % 3 == 0 ? hot : col, 0.85f * k * (1 - 0.9f * hush)));
            }
            // Facets catching fire one by one, quicker and quicker.
            int glints = 7 + 4 * steps;
            for (int i = 0; i < glints; i++)
            {
                float at = 0.42f + (front - 0.4f) * Mathf.Pow((i + 0.5f) / glints, 0.75f), k = (t - at) / 0.34f; if (k <= 0 || k >= 1) continue;
                float a = i * 2.39996f, d = size * 0.30f * Mathf.Sqrt(Rnd(i, 7)), v = Mathf.Sin(k * Mathf.PI);
                Star(p + new Vector2(Mathf.Cos(a) * d * 0.8f, Mathf.Sin(a) * d), size * (0.34f + 0.3f * Rnd(i, 8)) * (0.5f + 0.5f * v), 14 * k, A(Color.Lerp(hot, Color.white, 0.6f), v));
            }
            // A ring of the new colour at every beat.
            for (int k = 1; k <= beats; k++)
            {
                float v = (t - StoneOpening.BeatAt(k)) / 0.55f; if (v >= 1) continue;
                Tinted(Around(c, tall * (0.7f + 2.3f * UiMotion.EaseOut(v))), _wave, A(Palette.Rarity((Rarity)k), 0.9f * (1 - v) * (1 - v)));
            }
            // The held breath: one point of light left in the dark.
            if (hush > 0) { float x = 1 - UiMotion.Clamp01((burst - t) / 0.2f); Star(p, size * (0.5f + 0.7f * x), 0, A(Color.Lerp(last, Color.white, 0.75f), hush * (0.55f + 0.45f * x))); }
        }

        static void Blast(Rect all, Vector2 c, float u, int steps, Icons.Cur shard, Color col, float tall, bool low)
        {
            var hot = Color.Lerp(col, Color.white, 0.6f); float e = UiMotion.EaseOut(u / 0.7f), fade = 1 - UiMotion.Clamp01(u / 0.75f);
            Tinted(all, Texture2D.whiteTexture, new Color(0.01f, 0.005f, 0.03f, 0.55f * (1 - UiMotion.Smooth(u / 0.5f))));
            // A shaft to the sky for Epic and better.
            if (steps >= 2)
            {
                float k = UiMotion.EaseOut(u / 0.16f) * (1 - UiMotion.Smooth((u - 0.45f) / 0.6f)), w = tall * (0.45f + 0.22f * (steps - 2)) * (1.25f - 0.4f * UiMotion.EaseOut(u / 0.3f));
                Quad(_glow, c, w * 1.6f, all.height * 2.2f, 0.5f, 0.5f, 0, A(col, 0.85f * k), Whole); Quad(_glow, c, w * 0.7f, all.height * 2f, 0.5f, 0.5f, 0, A(hot, 0.8f * k), Whole);
            }
            Tinted(Around(c, tall * (2.2f + 2.4f * e)), _glow, A(col, 0.85f * fade)); Tinted(Around(c, tall * (1.1f + 0.9f * e)), _glow, A(Color.white, 0.95f * fade * fade));
            Turned(_rays, c, tall * (2.4f + 3.6f * e), 20 + 40 * u, A(col, 0.95f * fade)); Turned(_rays, c, tall * (1.8f + 2.2f * e), -30 * u, A(hot, 0.6f * fade));
            Turned(_seal, c, tall * (1.3f + 3.2f * e), -50 - 40 * u, A(col, 0.6f * fade));
            for (int i = 0; i < (low ? 7 : 14); i++)   // shafts thrown outward
            {
                float a = i * (low ? 51.4f : 25.7f) + 14 * Rnd(i, 11), k = UiMotion.EaseOut(u / 0.25f), f = 1 - UiMotion.Clamp01(u / (0.35f + 0.3f * Rnd(i, 12)));
                Beam(c + Way(a * Mathf.Deg2Rad) * tall * 0.7f * e, tall * (1.3f + 1.4f * Rnd(i, 13)) * k, tall * (0.10f + 0.16f * Rnd(i, 14)), a, A(i % 2 == 0 ? hot : col, 0.9f * f));
            }
            // The shock wave; a second one from Epic, a third for Legendary.
            for (int i = 0; i < Mathf.Max(1, steps); i++)
            {
                float k = (u - i * 0.13f) / 0.6f; if (k <= 0 || k >= 1) continue;
                Tinted(Around(c, tall * (0.4f + (4.6f - 0.7f * i) * UiMotion.EaseOut(k))), _wave, A(i == 0 ? hot : col, (1 - k) * (1 - k)));
            }
            // Pieces of the stone, some of them flung past us.
            var pic = Sheet(shard, 0); int pieces = pic == null ? 0 : StoneOpening.Pieces(steps, low);
            for (int i = 0; i < pieces; i++)
            {
                float a = (i + 0.7f * Rnd(i, 21)) * 2 * Mathf.PI / pieces, far = tall * (0.9f + 1.5f * Rnd(i, 22)), life = 0.8f + 0.9f * Rnd(i, 23), k = u / life; if (k >= 1) continue;
                bool near = i % 5 == 0; float d = far * StoneOpening.Flight(u) + tall * 0.12f, s = tall * (0.12f + 0.20f * Rnd(i, 24) * Rnd(i, 25)) * (near ? 1.3f + 1.6f * k : 1 - 0.25f * k);
                var at = c + Way(a) * d + new Vector2(0, tall * (0.75f * u * u - 0.22f * u));
                int cell = StoneOpening.SpinCells + StoneOpening.CrackCells + i % StoneOpening.ShardCells; float turn = 360 * Rnd(i, 26) + (Rnd(i, 27) - 0.5f) * 900 * StoneOpening.Flight(u * 0.6f), solid = 1 - UiMotion.Smooth((k - 0.6f) / 0.4f);
                Quad(pic, at, s * 1.6f, s * 1.6f, 0.5f, 0.5f, turn, new Color(1, 1, 1, solid), Uv(cell));
                var light = Sheet(shard, 1); if (light != null) Quad(light, at, s * 1.6f, s * 1.6f, 0.5f, 0.5f, turn, new Color(1, 1, 1, solid * (1 - 0.8f * k)), Uv(cell));
                if (!low && Rnd(i, 28) > 0.55f) Star(at, s * 1.8f, 0, A(hot, solid * Mathf.Pow(Mathf.Abs(Mathf.Sin(u * 5 + i)), 6)));   // a facet catches the light as it tumbles
            }
            // Sparks: streaks at first, then embers that drift down, longer for the rarer ones.
            int sparks = StoneOpening.Sparks(steps, low);
            for (int i = 0; i < sparks; i++)
            {
                float a = i * 2.39996f, life = 0.55f + (0.5f + 0.13f * steps) * Rnd(i, 31), k = u / life; if (k >= 1) continue;
                float d = tall * (0.5f + 2.1f * Rnd(i, 32)) * StoneOpening.Flight(u), run = tall * 0.55f * Mathf.Exp(-5 * u); var at = c + Way(a) * d + new Vector2(0, tall * 0.45f * u * u);
                var sc = A(i % 3 == 0 ? Color.white : i % 3 == 1 ? hot : col, 1 - k * k);
                if (run > 6) Quad(_glow, at, run, tall * 0.022f, 1, 0.5f, a * Mathf.Rad2Deg, sc, Whole);
                Tinted(Around(at, tall * (0.03f + 0.04f * Rnd(i, 33)) * (1 - 0.5f * k)), _glow, sc);
            }
            // The one flash. Gone in a quarter of a second, softer or off by the player's setting.
            float flash = 1 - UiMotion.Clamp01(u / 0.26f); Tinted(all, Texture2D.whiteTexture, A(Color.Lerp(col, Color.white, 0.7f), 0.8f * flash * flash * Access.FlashScale));
        }
    }
}
