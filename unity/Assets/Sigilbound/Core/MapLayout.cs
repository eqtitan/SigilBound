// The campaign world map's medallions and chapter labels (PLAN step 138, UI_LAYOUT.md rule 6: obstacle-aware labels).
// On a 20:9 phone the painting is letterboxed to about 265 units tall, but the medallions stayed 50 units and every label
// hung 10 units under its medallion, so "Ashgrave Pass" sat on "Saltmarsh Reaches" and "Hollo…" / "The Glass Wa…" were
// cut by their neighbours (the owner's S26+ shot of build 299). Here the medallion size follows the painting's height,
// and each label takes the first free spot round its medallion (below, above, right, left, then the corners), clear of
// every medallion, every label already placed, the title ribbon and the stage counter, and inside the map.
// Plain math (layout units, y down) so Tests~ checks it at every display shape; Client/WorldMap.cs draws it.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class MapLayout
    {
        // Act I on the owner's painted map (skin "bg_campaign"), as fractions of the painting; Act II (skin
        // "bg_campaign2"). Moved here from Client/WorldMap.cs so the label tests use the real points.
        public static readonly (float x, float y)[] Act1Painted =
        {
            (0.245f, 0.585f), (0.36f, 0.47f), (0.32f, 0.27f), (0.44f, 0.32f), (0.56f, 0.27f),
            (0.53f, 0.60f), (0.62f, 0.78f), (0.68f, 0.45f), (0.71f, 0.64f), (0.80f, 0.48f),
        };
        public static readonly (float x, float y)[] Act2Painted =
        {
            (0.11f, 0.47f), (0.37f, 0.50f), (0.53f, 0.52f), (0.67f, 0.36f), (0.87f, 0.26f),
        };
        public const float Act1Aspect = 2048f / 868f, Act2Aspect = 2048f / 868f;   // the paintings' width / height (2048x868)
        // What the game draws: the texture import rounds the files to 2048x1024, so the map is 2:1 on screen (measured on run
        // 48809219965). The phone label test still uses the file's aspect; at 2:1 "Saltmarsh Reaches" has no clear spot there.
        public const float DrawnAspect = 2f;

        // The Ember Orchard's card: in the map's lower left corner, where the labels keep off it like the title and the counter.
        // When the switches have their own row above the map (a 4:3 tablet in landscape) the card sits in that row instead,
        // left of the switches: the shorter map has no room for ten labels and a card.
        public const float OrchardW = 250, OrchardMargin = 6, SwitchRowPad = 4;
        public static Box OrchardCard(Box map, float tap)
        {
            float h = Math.Max(48, tap) + 14;
            return new Box(map.X + 12, map.YMax - OrchardMargin - h, OrchardW, h);
        }
        public static (Box card, Box switches) SwitchRow(Box row, bool orchard)
        {
            float w = orchard ? OrchardW + 12 : 0;
            return (new Box(row.X, row.Y, orchard ? OrchardW : 0, row.H), new Box(row.X + w, row.Y, row.W - w, row.H));
        }

        public const float MedalMax = 50, MedalMin = 30, LabelH = 17, LabelGap = 3;
        // The medallion's side for a painting drawn h units tall: 50 on a tall map, down to 32 on a short phone one.
        public static float MedalSize(float imgH) => Math.Max(MedalMin, Math.Min(MedalMax, imgH * 0.13f));
        // The medallion with its six pips under it (pips 3 units below, 6 tall).
        public static Box MedalBox(float cx, float cy, float s) => new Box(cx - s / 2, cy - s / 2, s, s + 10);

        public struct Placed { public Box Label; public bool Clear; }

        // centres: the medallions' centres; widths: each label's width (its text + the pill's padding); keepOut: the title
        // ribbon, the counter and anything else drawn on the map; bounds: where labels may go (the map rect).
        // Greedy in chapter order; if some label found no clear spot, again with the stuck ones placed first (they are the
        // most hemmed in), a few times, keeping the try with the fewest stuck labels.
        // outward: on the tablet's shorter map a medallion left of the middle tries its left side before its right, so its name
        // doesn't take the only room a neighbour further in has.
        public static Placed[] Labels(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds, bool outward = false)
        {
            int n = centres.Count;
            var order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            Placed[] best = null; int bestStuck = int.MaxValue;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var res = Place(centres, medal, widths, keepOut, bounds, order, outward);
                int stuck = 0; foreach (var p in res) if (!p.Clear) stuck++;
                if (stuck < bestStuck) { bestStuck = stuck; best = res; }
                if (stuck == 0) break;
                var first = new List<int>(); var rest = new List<int>();
                foreach (int i in order) (res[i].Clear ? rest : first).Add(i);
                first.AddRange(rest); order = first;
            }
            return best;
        }

        // The tablet's shorter map: its pills are trimmed closer to the words (LabelPad 12, not 24), and a label that had to hang
        // off to one side takes the clear place under or over its medallion that is nearest its centre. Hung off to the side,
        // "The Glass Wastes" (6) ended level with medallion 7 and read as its name (run 48820786975).
        public const float LabelPad = 24, LabelPadShort = 12;
        public static void Settle(Placed[] placed, IList<(float x, float y)> centres, float medal, IList<Box> keepOut, Box bounds)
        {
            for (int i = 0; i < placed.Length; i++)
            {
                var l = placed[i].Label; var m = MedalBox(centres[i].x, centres[i].y, medal);
                if (!placed[i].Clear || (l.Y < m.YMax && l.YMax > m.Y)) continue;   // beside its medallion: already its own
                float left = centres[i].x - l.W / 2, off = Math.Abs(centres[i].x - l.CenterX);
                var best = l;
                foreach (float y in new[] { m.YMax + LabelGap, m.Y - LabelGap - l.H })
                    for (float d = 0; d < off; d++)
                    {
                        var a = new Box(left + d, y, l.W, l.H); var b = new Box(left - d, y, l.W, l.H);
                        bool okA = Free(a, i), okB = Free(b, i);
                        if (okA || okB) { best = okA ? a : b; off = d; }
                    }
                placed[i].Label = best;
            }
            bool Free(Box c, int i)
            {
                if (c.X < bounds.X + 4 || c.XMax > bounds.XMax - 4 || c.Y < bounds.Y + 4 || c.YMax > bounds.YMax - 4) return false;
                foreach (var p in centres) if (Area(c, MedalBox(p.x, p.y, medal)) > 0) return false;
                for (int j = 0; j < placed.Length; j++) if (j != i && Area(c, placed[j].Label) > 0) return false;
                foreach (var k in keepOut) if (Area(c, k) > 0) return false;
                return true;
            }
        }

        static Placed[] Place(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds, List<int> order, bool outward)
        {
            int n = centres.Count;
            var medals = new Box[n];
            for (int i = 0; i < n; i++) medals[i] = MedalBox(centres[i].x, centres[i].y, medal);
            var res = new Placed[n];
            var placed = new List<Box>(n);
            foreach (int i in order)
            {
                var (cx, cy) = centres[i];
                float w = Math.Min(widths[i], bounds.W - 8), h = LabelH, s = medal;
                var m = medals[i];
                // Candidates, nearest first: under the pips, over the medallion, beside it, then the four corners.
                var cands = new[]
                {
                    new Box(cx - w / 2, m.YMax + LabelGap, w, h),
                    new Box(cx - w / 2, m.Y - LabelGap - h, w, h),
                    new Box(m.XMax + LabelGap, cy - h / 2, w, h),
                    new Box(m.X - LabelGap - w, cy - h / 2, w, h),
                    new Box(m.XMax - s * 0.25f, m.YMax + LabelGap, w, h),
                    new Box(m.X + s * 0.25f - w, m.YMax + LabelGap, w, h),
                    new Box(m.XMax - s * 0.25f, m.Y - LabelGap - h, w, h),
                    new Box(m.X + s * 0.25f - w, m.Y - LabelGap - h, w, h),
                    // A little further out, still reading as this medallion's (a leader-free second ring).
                    new Box(m.XMax + LabelGap, m.YMax - h, w, h),
                    new Box(m.X - LabelGap - w, m.YMax - h, w, h),
                    new Box(m.XMax + LabelGap, m.Y, w, h),
                    new Box(m.X - LabelGap - w, m.Y, w, h),
                    new Box(cx - w / 2, m.YMax + LabelGap + h + 2, w, h),
                    new Box(cx - w / 2, m.Y - LabelGap - 2 * h - 2, w, h),
                };
                if (outward && cx < bounds.CenterX) (cands[2], cands[3]) = (cands[3], cands[2]);
                Box best = cands[0]; double bestHit = double.MaxValue; bool clear = false;
                foreach (var c0 in cands)
                {
                    var c = Inside(c0, bounds);
                    double hit = 0;
                    for (int j = 0; j < n; j++) hit += Area(c, medals[j]);
                    foreach (var o in placed) hit += Area(c, o);
                    if (keepOut != null) foreach (var o in keepOut) hit += Area(c, o);
                    if (hit <= 0) { best = c; clear = true; break; }
                    if (hit < bestHit) { bestHit = hit; best = c; }
                }
                placed.Add(best);
                res[i] = new Placed { Label = best, Clear = clear };
            }
            return res;
        }

        // Moved inside the bounds (inset 4), keeping its size.
        static Box Inside(Box b, Box r)
        {
            float x = Math.Max(r.X + 4, Math.Min(r.XMax - 4 - b.W, b.X)), y = Math.Max(r.Y + 4, Math.Min(r.YMax - 4 - b.H, b.Y));
            return new Box(x, y, b.W, b.H);
        }
        static double Area(Box a, Box b)
        {
            double w = Math.Min(a.XMax, b.XMax) - Math.Max(a.X, b.X), h = Math.Min(a.YMax, b.YMax) - Math.Max(a.Y, b.Y);
            return w > 0.25 && h > 0.25 ? w * h : 0;
        }

        // Where a painting of the given aspect is drawn for the map rect (Client/WorldMap.MapImageRect): scaled to cover
        // it (cropped), unless the crop would put a chapter within 34 units of the edge; then fitted inside (letterboxed).
        public static Box ImageRect(Box map, float aspect, IList<(float x, float y)> pts)
        {
            float k = Math.Max(map.W / aspect, map.H);
            var cover = new Box(map.CenterX - k * aspect / 2, map.CenterY - k / 2, k * aspect, k);
            const float margin = 34;
            foreach (var pt in pts)
            {
                float px = cover.X + pt.x * cover.W, py = cover.Y + pt.y * cover.H;
                if (px < map.X + margin || px > map.XMax - margin || py < map.Y + margin || py > map.YMax - margin - 30)
                {
                    float f = Math.Min(map.W / aspect, map.H);
                    return new Box(map.CenterX - f * aspect / 2, map.CenterY - f / 2, f * aspect, f);
                }
            }
            return cover;
        }
    }
}
