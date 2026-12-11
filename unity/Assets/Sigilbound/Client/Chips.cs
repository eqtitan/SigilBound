// Battle-bar chips drawn in one call each (Core/ChipRaster; L288). A chip's picture is made the first time it shows and kept.
using System;
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Chips
    {
        const int N = 64;   // a chip is 12-20 units, up to about 60 px on the sharpest phone
        static readonly Dictionary<(int glyph, int size, Color32Key fill, Color32Key rim, Color32Key tint, int radius), Texture2D> _tex = new Dictionary<(int, int, Color32Key, Color32Key, Color32Key, int), Texture2D>();
        readonly struct Color32Key : IEquatable<Color32Key>
        {
            readonly int _v;
            public Color32Key(Color c) { Color32 k = c; _v = k.r << 24 | k.g << 16 | k.b << 8 | k.a; }
            public bool Equals(Color32Key o) => _v == o._v;
            public override bool Equals(object o) => o is Color32Key k && Equals(k);
            public override int GetHashCode() => _v;
        }

        // A vector icon on a chip. size: the chip's resting size in units (r may be larger while it pops); the glyph fills
        // `share` of it.
        public static void Draw(Rect r, float size, Color fill, Color rim, int radius, Icon icon, float share, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var key = (-1 - (int)icon, Mathf.RoundToInt(size * 8), new Color32Key(fill), new Color32Key(rim), new Color32Key(tint), radius);
            if (!_tex.TryGetValue(key, out var t) || t == null)
                _tex[key] = t = MakeIcon(size, fill, rim, radius, icon, share, tint);
            GUI.DrawTexture(r, t);
        }

        // A painted status icon on a chip. An icon that can't be read on the processor (StatusIconImportRules makes them
        // readable) is drawn over its box as before, in two calls.
        public static void Draw(Rect r, float size, Color fill, Color rim, int radius, Texture2D icon, float share)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (icon == null || !icon.isReadable)
            {
                Ui.Round(r, fill, rim, radius);
                float p = r.width * (1 - share) / 2;
                if (icon != null) GUI.DrawTexture(new Rect(r.x + p, r.y + p, r.width - p * 2, r.height - p * 2), icon, ScaleMode.ScaleToFit);
                return;
            }
            var key = (icon.GetInstanceID(), Mathf.RoundToInt(size * 8), new Color32Key(fill), new Color32Key(rim), default(Color32Key), radius);
            if (!_tex.TryGetValue(key, out var t) || t == null)
                _tex[key] = t = Make(size, fill, rim, radius, share, icon.GetPixelBilinear, "chip_" + icon.name);
            GUI.DrawTexture(r, t);
        }

        // Its own method: the lambda's closure would otherwise be allocated on every Draw, not only when a chip is made.
        static Texture2D MakeIcon(float size, Color fill, Color rim, int radius, Icon icon, float share, Color tint) =>
            Make(size, fill, rim, radius, share, (u, v) => { var c = tint; c.a *= Icons.Cover(icon, u, v); return c; }, "chip_" + icon);

        // glyph(u, v): its colour at 0..1 across the glyph's own square, v up.
        static Texture2D Make(float size, Color fill, Color rim, int radius, float share, Func<float, float, Color> glyph, string name)
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = name };
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var px = new Color[N * N];
            float lo = (1 - share) / 2;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    var c = ChipRaster.Box(u * size, v * size, size, radius, (fill.r, fill.g, fill.b, fill.a), (rim.r, rim.g, rim.b, rim.a));
                    float gu = (u - lo) / share, gv = (v - lo) / share;
                    if (gu >= 0 && gu <= 1 && gv >= 0 && gv <= 1)
                    {
                        var g = glyph(gu, gv);
                        c = ChipRaster.Over((g.r, g.g, g.b, g.a), c, linear);
                    }
                    px[y * N + x] = new Color(c.r, c.g, c.b, c.a);
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }
    }
}
