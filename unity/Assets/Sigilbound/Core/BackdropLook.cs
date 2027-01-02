// What the painted backdrop's sheets are tinted with (Client/BackdropKit, Shaders/SigilBackdrop): colours from the hour's sky, so the
// clouds are white at noon, gold at sunset and dim blue by night. Unity-free, checked by Tests~/BackdropTests.cs.
using System;

namespace Sigilbound.Core
{
    public static class BackdropLook
    {
        static double Smooth(double a, double b, double v) { double t = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t); }
        static readonly Rgb White = new Rgb(1, 0.985, 0.955);

        // How bright the hour is, from its horizon: about 0.1 at night, 1 by day.
        public static double Daylight(Rgb horizon) => Math.Max(0.1, Math.Min(1, horizon.Luma * 1.35));
        public static (Rgb lit, Rgb shade) Clouds(Rgb horizon, Rgb zenith)
        {
            double day = Smooth(0.2, 0.62, horizon.Luma);
            // a strongly coloured horizon (sunset) colours the clouds too
            double hi = Math.Max(horizon.R, Math.Max(horizon.G, horizon.B)), lo = Math.Min(horizon.R, Math.Min(horizon.G, horizon.B)), sat = hi > 0 ? 1 - lo / hi : 0;
            var lit = Rgb.Lerp(horizon.Times(1.5), Rgb.Lerp(horizon, White, 0.86 - 0.8 * Math.Max(0, sat - 0.3)), day);
            var shade = Rgb.Lerp(Rgb.Lerp(zenith, horizon, 0.45).Times(0.95), Rgb.Lerp(zenith, horizon, 0.7).Times(0.9), day);
            return (lit, shade);
        }
        // A range's colours: the land's own, lit by the hour and leaning to its horizon.
        public static Rgb Land(Rgb paint, Rgb horizon, double k)
        {
            double d = Daylight(horizon), m = Math.Max(horizon.R, Math.Max(horizon.G, horizon.B));
            var tint = m > 0 ? Rgb.Lerp(new Rgb(1, 1, 1), horizon.Times(1 / m), 0.45) : new Rgb(1, 1, 1);
            return new Rgb(paint.R * tint.R * d * k, paint.G * tint.G * d * k, paint.B * tint.B * d * k);
        }
        // Distance haze of the three ranges, far to near, and the haze at their foot.
        public static readonly double[] Haze = { 0.66, 0.44, 0.2 }, Foot = { 0.3, 0.3, 0.34 };
        // Metres one sheet covers on each range: its own shape (Tools~/backdrops/hills.py SPAN to TALL) at the ring's height.
        public static readonly double[] Span = { 77, 58, 43 };
        // The stage palette's weight against a land's own daytime sky (Biome.DaySkyTop): all day sky from a low sun up, none after sunset.
        public static double DaySky(double sunEl) => Smooth(-1, 12, sunEl);
        // Where a land's clouds start round the sky (0-1 of a turn), so no two lands open on the same cloud.
        public static double CloudTurn(string land) { uint h = 2166136261; foreach (char c in land) h = (h ^ c) * 16777619; return (h >> 8) % 1000 / 1000.0; }
        public const double Drift = 0.00035;   // turns a second: a cloud crosses a close-up in about ten minutes
    }
}
