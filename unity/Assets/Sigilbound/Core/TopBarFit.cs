// The top bar's chips (Client/App.DrawTopBar): the Renown level and every currency on one row at every display shape
// (owner decision "Fit all", stage 13 gate). Plain math over a measure function, so Tests~ checks it at the whole
// matrix with Accessibility.ApproxWidth and the client draws exactly what was measured.
//   Level 0: the roomy chips (12-unit text, full amounts, 16-unit icon, 5 between chips).
//   Level 1: the same 12-unit text with short amounts (5,000 -> 5k), a 14-unit icon and tighter padding.
//   Level 2: as level 1 with a 12-unit icon, the least padding and 2 between chips.
// The text never goes under 12 units (UI_STANDARD.md 2). Fits is false only past level 2 (amounts no real save reaches).
using System;

namespace Sigilbound.Core
{
    public sealed class TopBarLayout
    {
        public int Level; public bool Fits;
        public string[] Texts;     // what each chip shows
        public float[] Widths;     // each chip's width
        public float Gap, Icon, PadL, PadR;
        public float Total;        // the row's width, gaps included
    }

    public static class TopBarFit
    {
        public const int TextPx = 12;
        public const float RoomyGap = 5;   // between a chip's picture and its amount, level 0: the coin sat on "5,000", a shard's spark on "262"

        // 1,234 -> "1.2k", 12,345 -> "12k", 1,234,567 -> "1.2M": never more than the player holds (rounded down).
        public static string Compact(long n)
        {
            if (n < 0) return "-" + Compact(-n);
            if (n < 1000) return n.ToString();
            if (n < 10_000) return Dec(n, 1000) + "k";
            if (n < 1_000_000) return (n / 1000) + "k";
            if (n < 10_000_000) return Dec(n, 1_000_000) + "M";
            return (n / 1_000_000) + "M";
        }
        static string Dec(long n, long unit)
        {
            long tenths = n * 10 / unit; long whole = tenths / 10, frac = tenths % 10;
            return frac == 0 ? whole.ToString() : whole + "." + frac;
        }

        // full / compact: the chips' texts (index 0 is the level chip, "Lv 5", which keeps its text and drops its icon
        // when condensed). measure(text, px) is the text's width in units.
        public static TopBarLayout Layout(float avail, string[] full, string[] compact, Func<string, int, double> measure, bool firstIsLevel = true)
        {
            TopBarLayout last = null;
            for (int level = 0; level <= 2; level++)
            {
                var l = new TopBarLayout { Level = level, Texts = new string[full.Length], Widths = new float[full.Length] };
                l.Gap = level == 0 ? 5 : level == 1 ? 3 : 2;
                l.Icon = level == 0 ? 16 : level == 1 ? 14 : 12;
                l.PadL = level == 0 ? 7 : level == 1 ? 4 : 3;
                l.PadR = level == 0 ? 6 : level == 1 ? 5 : 3;
                float total = 0;
                for (int i = 0; i < full.Length; i++)
                {
                    string t = level == 0 ? full[i] : compact[i];
                    float tw = (float)measure(t, TextPx);
                    float w;
                    bool lv = firstIsLevel && i == 0;
                    if (level == 0) w = lv ? Math.Max(56, t.Length * 7.4f + 30) : Math.Max(52, Math.Max(t.Length * 7.4f + 30, l.PadL + l.Icon + RoomyGap + tw + l.PadR + 2));
                    else if (lv) w = tw + 2 * (l.PadL + 2);                                                          // "Lv 5", no crown
                    else w = l.PadL + l.Icon + 2 + tw + l.PadR;
                    l.Texts[i] = t; l.Widths[i] = (float)Math.Ceiling(w);
                    total += l.Widths[i] + (i > 0 ? l.Gap : 0);
                }
                l.Total = total; l.Fits = total <= avail;
                if (l.Fits) return l;
                last = l;
            }
            return last;
        }
    }
}
