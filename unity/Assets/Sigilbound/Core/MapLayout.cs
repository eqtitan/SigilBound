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

        public const float MedalMax = 50, MedalMin = 30, LabelH = 17, LabelGap = 3;
        // The medallion's side for a painting drawn h units tall: 50 on a tall map, down to 32 on a short phone one.
        public static float MedalSize(float imgH) => Math.Max(MedalMin, Math.Min(MedalMax, imgH * 0.13f));
        // The medallion with its six pips under it (pips 3 units below, 6 tall).
        public static Box MedalBox(float cx, float cy, float s) => new Box(cx - s / 2, cy - s / 2, s, s + 10);

        // The Ember Orchard's card in the map's lower left corner (Client/WorldMap.cs): an obstacle for the labels like the
        // title and the counter ("Thornwick Road" and "The Glass Wastes" were drawn over it). Low and close to the corner,
        // so on the shortest map (a 4:3 tablet with the switch row above) it still stays under chapter 1's pips.
        public const float OrchardW = 250, OrchardMargin = 6, SwitchRowPad = 4;
        public static Box OrchardCard(Box map, float tap)
        {
            float h = Math.Max(48, tap) + 14;
            return new Box(map.X + 12, map.YMax - OrchardMargin - h, OrchardW, h);
        }

        public struct Placed { public Box Label; public bool Clear; }

        // centres: the medallions' centres; widths: each label's width (its text + the pill's padding); keepOut: the title
        // ribbon, the counter and anything else drawn on the map; bounds: where labels may go (the map rect).
        // Greedy in chapter order; if some label found no clear spot, again with the stuck ones placed first (they are the
        // most hemmed in), a few times, keeping the try with the fewest stuck labels.
        public static Placed[] Labels(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds)
        {
            int n = centres.Count;
            // The map asks every GUI event with the same numbers: the last answer is kept.
            int key = Key(centres, medal, widths, keepOut, bounds);
            if (_last != null && key == _lastKey && _last.Length == n) return _last;
            var order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            Placed[] best = null; int bestStuck = int.MaxValue; uint seed = 217;
            for (int attempt = 0; attempt < MaxTries; attempt++)
            {
                var res = Place(centres, medal, widths, keepOut, bounds, order);
                int stuck = 0; foreach (var p in res) if (!p.Clear) stuck++;
                if (stuck < bestStuck) { bestStuck = stuck; best = res; }
                if (stuck == 0) break;
                // "Stuck ones first" can go round in a circle on the shortest map (the 4:3 tablet with the Orchard card):
                // after four tries, shuffled orders from a fixed seed, so the same map always gets the same labels.
                if (attempt >= 3)
                {
                    for (int i = n - 1; i > 0; i--) { seed = seed * 1664525u + 1013904223u; int j = (int)((seed >> 16) % (uint)(i + 1)); (order[i], order[j]) = (order[j], order[i]); }
                    continue;
                }
                var first = new List<int>(); var rest = new List<int>();
                foreach (int i in order) (res[i].Clear ? rest : first).Add(i);
                first.AddRange(rest); order = first;
            }
            _lastKey = key; _last = best;
            return best;
        }
        public const int MaxTries = 64;
        static int _lastKey; static Placed[] _last;
        static int Key(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds)
        {
            unchecked
            {
                int h = 17;
                void F(float v) => h = h * 31 + v.GetHashCode();
                void B(Box b) { F(b.X); F(b.Y); F(b.W); F(b.H); }
                F(medal); B(bounds);
                foreach (var c in centres) { F(c.x); F(c.y); }
                foreach (var w in widths) F(w);
                if (keepOut != null) foreach (var b in keepOut) B(b);
                return h;
            }
        }

        static Placed[] Place(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds, List<int> order)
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
                    // Last, for the shortest maps: under or over the medallion slid to one side, and beside it half a line off.
                    new Box(cx - w * 0.25f, m.YMax + LabelGap, w, h),
                    new Box(cx - w * 0.75f, m.YMax + LabelGap, w, h),
                    new Box(cx - w * 0.25f, m.Y - LabelGap - h, w, h),
                    new Box(cx - w * 0.75f, m.Y - LabelGap - h, w, h),
                    new Box(m.XMax + LabelGap, m.YMax - h / 2, w, h),
                    new Box(m.X - LabelGap - w, m.YMax - h / 2, w, h),
                    new Box(m.XMax + LabelGap, m.Y - h / 2, w, h),
                    new Box(m.X - LabelGap - w, m.Y - h / 2, w, h),
                };
                Box best = cands[0]; double bestHit = double.MaxValue; bool clear = false;
                foreach (var c0 in cands)
                {
                    var c = Inside(c0, bounds);
                    double hit = 0;
                    for (int j = 0; j < n; j++) hit += Area(c, medals[j]);
                    foreach (var o in placed) hit += Area(c, o);
                    if (keepOut != null) foreach (var o in keepOut) hit += 4 * Area(c, o);   // with nowhere free (larger text), rather another label than the title or a card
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
