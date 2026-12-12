// A battle-bar chip (a small rounded badge with a glyph on it) as one picture, so it costs one draw call, not two
// (L288: IMGUI makes a draw per texture, and seven bars with an element chip and three status icons were 48 draws).
// Pure maths, no Unity: Client/Chips.cs turns the result into a texture. Colours are (r, g, b, a) in 0..1.
using System;

namespace Sigilbound.Core
{
    public static class ChipRaster
    {
        // The rounded box of Ui.RoundTex/Ui.Round at point (x, y) of a size x size chip: the same rim rule and the same choice
        // between stretching the small texture (circles, small boxes) and 9-slicing it, so a chip looks as it did in two draws.
        public static (float r, float g, float b, float a) Box(float x, float y, float size, int radius, (float r, float g, float b, float a) fill, (float r, float g, float b, float a) rim)
        {
            float w = size;
            if (size <= radius * 2 + 6) { w = radius * 2 + 4; x *= w / size; y *= w / size; }
            float cx = Clamp(x, radius, w - radius), cy = Clamp(y, radius, w - radius);
            float d = (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            var c = d > radius - 1.6f ? rim : fill;
            c.a *= Clamp(radius - d + 0.5f, 0, 1);
            return c;
        }

        // `top` over `under`, as the GPU blends them: in linear light when the project is linear.
        public static (float r, float g, float b, float a) Over((float r, float g, float b, float a) top, (float r, float g, float b, float a) under, bool linear)
        {
            float a = top.a + under.a * (1 - top.a);
            if (a <= 0.0001f) return (under.r, under.g, under.b, 0);
            float Mix(float t, float u)
            {
                if (linear) { t = ToLinear(t); u = ToLinear(u); }
                float m = (t * top.a + u * under.a * (1 - top.a)) / a;
                return linear ? ToGamma(m) : m;
            }
            return (Mix(top.r, under.r), Mix(top.g, under.g), Mix(top.b, under.b), a);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055f) / 1.055f, 2.4f);
        static float ToGamma(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * (float)Math.Pow(c, 1 / 2.4f) - 0.055f;
    }
}
