// The sky as a light (owner's 22-point review 2026-12-31: HDRI lighting and global illumination). The arena's ambient was one
// flat colour from every side, mixed from the biome's own fog, so shade was the same hue as the ground it fell on and each
// stage read as one colour. A studio lights a scene from a picture of its sky; ours is painted at run time, so its light is
// worked out from the same colours the sky is painted with:
//   - from above: the zenith's colour (cool, so shade leans away from the warm key), stronger than the old flat light;
//   - from below: the ground's own colour thrown back up (one bounce of global illumination), weaker;
//   - from the side the sun or moon stands on: a little of the horizon's glow.
// Three numbers per colour channel in Unity's ambient probe (Client/SkyAmbient.cs), read by every lit shader through SampleSH as
// before: no texture, pass, draw or shader variant. A wall or a hero seen from the front (normal level) gets the old light's
// strength, so faces keep their exposure (L241: the ambient must not flatten the key). Plain numbers, linear light.
using System;

namespace Sigilbound.Core
{
    public static class SkyLight
    {
        // Strength over the old flat light for a surface facing up and one facing down; level = their mean (Level).
        public const double UpK = 1.35, DownK = 0.67;
        public static double Level => (UpK + DownK) / 2;
        // How far each side's hue moves from the old ambient's to the sky's and the ground's.
        public const double SkyMix = 0.65, GroundMix = 0.6;
        // The zenith's hue: the painted sky's, half way to a plain clear sky, so a purple or green land still has a sky's shade.
        public static readonly double[] ClearSky = { 0.62, 0.92, 1.55 };
        public const double ClearMix = 0.5, HueMax = 1.7, HueMin = 0.45;
        // The horizon's glow from the sun's side, a share of the level light.
        public const double SideK = 0.16;
        public static bool On(int tier) => tier >= 1;   // Low keeps the flat light (it has no tone curve to hold the brighter tops)

        public static double Luma(double[] c) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
        // A colour's hue at luma 1, its channels held in a band so no deep paint colour turns the light to neon.
        public static double[] Hue(double[] c)
        {
            double l = Luma(c); if (l < 1e-5) return new double[] { 1, 1, 1 };
            var h = new double[3];
            for (int i = 0; i < 3; i++) h[i] = Math.Min(HueMax, Math.Max(HueMin, c[i] / l));
            double k = Luma(h); for (int i = 0; i < 3; i++) h[i] /= k;
            return h;
        }
        static double[] Mix(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };
        public static double[] SkyHue(double[] zenith) => Hue(Mix(Hue(zenith), Hue(ClearSky), ClearMix));

        // The light on a surface facing up, facing down, and the extra on one facing the sun's side.
        public static (double[] up, double[] down, double[] side) Of(double[] ambient, double[] zenith, double[] horizon, double[] ground)
        {
            double l = Luma(ambient); var own = Hue(ambient);
            var u = Hue(Mix(own, SkyHue(zenith), SkyMix)); var d = Hue(Mix(own, Hue(ground), GroundMix)); var s = Hue(horizon);
            double[] K(double[] h, double k) => new[] { h[0] * l * k, h[1] * l * k, h[2] * l * k };
            return (K(u, UpK), K(d, DownK), K(s, SideK));
        }
    }
}
