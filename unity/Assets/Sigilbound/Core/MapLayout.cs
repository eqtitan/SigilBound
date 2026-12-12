// The campaign world map's medallions and chapter labels (PLAN step 138, UI_LAYOUT.md rule 6: obstacle-aware labels).
// On a 20:9 phone the painting is letterboxed to about 265 units tall, but the medallions stayed 50 units and every label
// hung 10 units under its medallion, so "Ashgrave Pass" sat on "Saltmarsh Reaches" and "Hollo…" / "The Glass Wa…" were
// cut by their neighbours (the owner's S26+ shot of build 299). Here the medallion size follows the painting's height,
// and each label takes the first free spot round its medallion (below, above, right, left, then the corners), clear of
// every medallion, every label already placed, the title ribbon and the stage counter, and inside the map.
// Plain math (layout units, y down) so Tests~ checks it at every display shape; Client/WorldMap.cs draws it.
using System;
using System.Collections.Generic;
using System.Linq;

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
        // The map is drawn at the painting's own shape (owner decision 2026-12-11, "map-true-shape"). The texture import rounds
        // the files to 2048x1024, so the texture's own width / height (2:1) drew it about 18% taller than painted.
        public static float Aspect(bool act2) => act2 ? Act2Aspect : Act1Aspect;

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

        public struct Placed { public Box Label; public bool Clear; public bool TwoLines; }

        // centres: the medallions' centres; widths: each label's width (its text + the pill's padding); keepOut: the title
        // ribbon, the counter and anything else drawn on the map; bounds: where labels may go (the map rect).
        // Greedy in chapter order; if some label found no clear spot, again with the stuck ones placed first (they are the
        // most hemmed in), a few times, keeping the try with the fewest stuck labels.
        // outward: on the tablet's shorter map a medallion left of the middle tries its left side before its right, so its name
        // doesn't take the only room a neighbour further in has.
        public static Placed[] Labels(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds, bool outward = false, IList<float> widths2 = null)
        {
            int n = centres.Count;
            var order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            var medals = new Box[n];
            for (int i = 0; i < n; i++) medals[i] = MedalBox(centres[i].x, centres[i].y, medal);
            Placed[] best = null; int bestStuck = int.MaxValue; double bestWorst = double.MinValue;
            var orders = new List<List<int>> { order };
            var rev = new List<int>(order); rev.Reverse(); orders.Add(rev);
            for (int attempt = 0; attempt < orders.Count && attempt < 12; attempt++)
            {
                var res = Place(centres, medal, widths, widths2, keepOut, bounds, orders[attempt], outward);
                int stuck = 0; double worst = double.MaxValue;
                for (int i = 0; i < n; i++) { if (!res[i].Clear || !Reads(Words(res[i].Label, outward), i, medals)) stuck++; worst = Math.Min(worst, Own(Words(res[i].Label, outward), i, medals)); }
                if (stuck < bestStuck || (stuck == bestStuck && worst > bestWorst)) { bestStuck = stuck; bestWorst = worst; best = res; }
                // Next: the stuck labels and the one that reads least clearly first (they are the most hemmed in).
                int weakest = 0; double weak = double.MaxValue;
                for (int i = 0; i < n; i++) { double o = Own(Words(res[i].Label, outward), i, medals) - (Reads(Words(res[i].Label, outward), i, medals) ? 0 : 100); if (o < weak) { weak = o; weakest = i; } }
                var first = new List<int>(); var rest = new List<int>();
                foreach (int i in orders[attempt]) (!res[i].Clear || i == weakest ? first : rest).Add(i);
                first.AddRange(rest);
                if (!orders.Exists(o => o.SequenceEqual(first))) orders.Add(first);
            }
            Repair(best, centres, medals, widths, widths2, keepOut, bounds, outward);
            return best;
        }

        // Last: a name that still doesn't read as its own medallion's (Reads) takes the nearest clear spot where it does, on one
        // line or two, searched on a 2-unit grid over the map. The candidate rows above can miss a spot by a unit.
        static void Repair(Placed[] res, IList<(float x, float y)> centres, Box[] medals, IList<float> widths, IList<float> widths2, IList<Box> keepOut, Box bounds, bool outward)
        {
            for (int i = 0; i < res.Length; i++)
            {
                if (res[i].Clear && Reads(Words(res[i].Label, outward), i, medals)) continue;
                Box best = default; double bestD = double.MaxValue; bool two = false;
                foreach (bool tl in new[] { false, true })
                {
                    if (tl && (widths2 == null || widths2[i] <= 0)) continue;
                    float w = Math.Min(tl ? widths2[i] : widths[i], bounds.W - 8), h = tl ? TwoLineH : LabelH;
                    for (float y = bounds.Y + 4; y + h <= bounds.YMax - 4; y += 2)
                        for (float x = bounds.X + 4; x + w <= bounds.XMax - 4; x += 2)
                        {
                            var c = new Box(x, y, w, h);
                            double d = Math.Abs(c.CenterX - centres[i].x) + Math.Abs(c.CenterY - centres[i].y);
                            if (d >= bestD || d > 160) continue;
                            if (!Reads(Words(c, outward), i, medals) || Hits(c, i)) continue;
                            best = c; bestD = d; two = tl;
                        }
                }
                if (bestD < double.MaxValue) res[i] = new Placed { Label = best, Clear = true, TwoLines = two };
            }
            bool Hits(Box c, int i)
            {
                foreach (var m in medals) if (Area(c, m) > 0) return true;
                for (int j = 0; j < res.Length; j++) if (j != i && Area(c, res[j].Label) > 0) return true;
                if (keepOut != null) foreach (var k in keepOut) if (Area(c, k) > 0) return true;
                return false;
            }
        }

        // The tablet's shorter map: its pills are trimmed closer to the words (LabelPad 12, not 24), and a label that had to hang
        // off to one side takes the clear place under or over its medallion that is nearest its centre. Hung off to the side,
        // "The Glass Wastes" (6) ended level with medallion 7 and read as its name (run 48820786975).
        public const float LabelPad = 24, LabelPadShort = 12;
        public static void Settle(Placed[] placed, IList<(float x, float y)> centres, float medal, IList<Box> keepOut, Box bounds)
        {
            var medals = new Box[centres.Count];
            for (int k = 0; k < medals.Length; k++) medals[k] = MedalBox(centres[k].x, centres[k].y, medal);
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
                        bool was = Reads(Words(l, true), i, medals);   // never trades a name that reads as its own for one that doesn't
                        bool okA = Free(a, i) && Own(Words(a, true), i, medals) >= Own(Words(l, true), i, medals) && (Reads(Words(a, true), i, medals) || !was),
                             okB = Free(b, i) && Own(Words(b, true), i, medals) >= Own(Words(l, true), i, medals) && (Reads(Words(b, true), i, medals) || !was);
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

        // Each label takes the clear spot that reads most clearly as its own medallion's name: nearest its medallion and
        // furthest from every other one (Own). The first clear spot in a fixed order hung "The Glass Wastes" level with
        // medallion 8 and "Saltmarsh Reaches" over medallion 2 once the map was drawn at its painted shape.
        // A long name with no spot that reads plainly as its own (score under TwoLineBelow) may break onto two lines at the space
        // nearest its middle (Split): "Saltmarsh Reaches" fits under its medallion, between 2 and 6, only that way.
        public const float TwoLineH = 2 * LabelH - 4, TwoLineBelow = 6, UnderBias = 3;
        static Box Words(Box pill, bool shortPad) { float k = (shortPad ? LabelPadShort : LabelPad) / 2; return new Box(pill.X + k, pill.Y, pill.W - 2 * k, pill.H); }
        public static (string a, string b) Split(string name)
        {
            int best = -1;
            for (int k = 0; k < name.Length; k++) if (name[k] == ' ' && (best < 0 || Math.Abs(k - name.Length / 2) < Math.Abs(best - name.Length / 2))) best = k;
            return best < 0 ? (name, null) : (name.Substring(0, best), name.Substring(best + 1));
        }

        static Placed[] Place(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<float> widths2, IList<Box> keepOut, Box bounds, List<int> order, bool outward)
        {
            int n = centres.Count;
            var medals = new Box[n];
            for (int i = 0; i < n; i++) medals[i] = MedalBox(centres[i].x, centres[i].y, medal);
            var res = new Placed[n];
            var placed = new List<Box>(n);
            foreach (int i in order)
            {
                var (cx, cy) = centres[i];
                var m = medals[i];
                var one = Best(i, Math.Min(widths[i], bounds.W - 8), LabelH);
                if (widths2 != null && widths2[i] > 0 && (!one.clear || one.score < TwoLineBelow))
                {
                    var two = Best(i, Math.Min(widths2[i], bounds.W - 8), TwoLineH);
                    if (two.clear && (!one.clear || two.score > one.score + 2)) { placed.Add(two.box); res[i] = new Placed { Label = two.box, Clear = true, TwoLines = true }; continue; }
                }
                placed.Add(one.box);
                res[i] = new Placed { Label = one.box, Clear = one.clear };

                (Box box, bool clear, double score) Best(int i0, float w, float h)
                {
                    var cands = new List<Box>();
                    // Under the pips and over the medallion, slid sideways as far as the words still cover the medallion's centre;
                    // a row further out; beside it, level or nudged up or down.
                    float slide = Math.Max(0, w / 2 - 8);
                    foreach (float y in new[] { m.YMax + LabelGap, m.YMax + 1, m.Y - LabelGap - h, m.Y - LabelGap - h - 4, m.Y - LabelGap - h - 8, m.YMax + LabelGap + h + 2, m.Y - LabelGap - 2 * h - 2 })
                        for (float d = 0; d <= slide; d += 2) { cands.Add(new Box(cx - w / 2 + d, y, w, h)); if (d > 0) cands.Add(new Box(cx - w / 2 - d, y, w, h)); }
                    foreach (float dy in new[] { 0f, -6f, 6f, -12f, 12f })
                    {
                        var r = new Box(m.XMax + LabelGap, cy - h / 2 + dy, w, h); var l = new Box(m.X - LabelGap - w, cy - h / 2 + dy, w, h);
                        bool leftFirst = outward && cx < bounds.CenterX;
                        cands.Add(leftFirst ? l : r); cands.Add(leftFirst ? r : l);
                    }
                    Box best = cands[0]; double bestHit = double.MaxValue, bestScore = double.MinValue; bool clear = false;
                    foreach (var c0 in cands)
                    {
                        var c = Inside(c0, bounds);
                        double hit = 0;
                        for (int j = 0; j < n; j++) hit += Area(c, medals[j]);
                        foreach (var o in placed) hit += Area(c, o);
                        if (keepOut != null) foreach (var o in keepOut) hit += Area(c, o);
                        if (hit <= 0)
                        {
                            float inset = (outward ? LabelPadShort : LabelPad) / 2;   // judged by the words, not the pill round them
                            double sc = Own(new Box(c.X + inset, c.Y, c.W - 2 * inset, c.H), i0, medals) - 0.02 * Math.Abs(c.CenterX - cx);
                            if (Reads(new Box(c.X + inset, c.Y, c.W - 2 * inset, c.H), i0, medals)) sc += 100;   // the test's own rules first
                            if (c.Y >= m.YMax) sc += UnderBias;   // names under their medallions where that reads as well: one rule, not a mix
                            if (!clear || sc > bestScore + 1e-6) { best = c; bestScore = sc; clear = true; }
                        }
                        else if (!clear && hit < bestHit) { bestHit = hit; best = c; }
                    }
                    return (best, clear, bestScore);
                }
            }
            return res;
        }

        // Edges alone missed a wide name slid along under its medallion until its middle sat over a neighbour ("Saltmarsh
        // Reaches" over 6, run 48927962900): readers pair a name with the medallion its middle is nearest, so that counts too.
        public static double Own(Box c, int i, IList<Box> medals)
        {
            double own = Gap(c, medals[i]), other = 40, ownC = Centre(c, medals[i]), otherC = 120;
            for (int j = 0; j < medals.Count; j++) if (j != i) { other = Math.Min(other, Gap(c, medals[j])); otherC = Math.Min(otherC, Centre(c, medals[j])); }
            bool level = c.Y < medals[i].YMax && c.YMax > medals[i].Y;   // beside it: read by what it touches, not by its middle
            double sc = level ? other - own : Math.Min(other - own, 0.5 * (otherC - ownC));
            // A name at another medallion's height, just to its side, reads as that one's whatever the gaps say ("Saltmarsh Reaches"
            // beside 2 and "The Drowned Mill" beside 1 on the tablet, run 48934372537).
            double side = Beside(c, i, medals);
            return side < BesideGap ? Math.Min(sc, side - BesideGap) : sc;
        }
        public const float BesideGap = 28;
        // Whether a name (its words) reads as its own medallion's, by the rules the layout test holds every label to: no other
        // medallion nearer; within 8 more only when it sits under or over its own, covering its centre; under or over, its
        // middle nearer its own centre than any other's (by 4); and never level with another medallion just to its side.
        public static bool Reads(Box c, int i, IList<Box> medals)
        {
            var mi = medals[i];
            double own = Gap(c, mi), near = double.MaxValue;
            for (int j = 0; j < medals.Count; j++) if (j != i) near = Math.Min(near, Gap(c, medals[j]));
            bool level = c.Y < mi.YMax && c.YMax > mi.Y;
            bool covers = !level && c.X <= mi.CenterX && c.XMax >= mi.CenterX;
            if (near < own + 5 || (near < own + 8 && !covers)) return false;   // 4 for the test, 1 to spare ("Hollow Deep" over 8 sat 2 from 5's pips)
            if (!level)
            {
                double Mid(Box m) { double dx = c.CenterX - m.CenterX, dy = c.Y + c.H / 2 - (m.Y + (m.H - 10) / 2); return Math.Sqrt(dx * dx + dy * dy); }
                double mine = Mid(mi);
                for (int j = 0; j < medals.Count; j++) if (j != i && Mid(medals[j]) < mine + 5) return false;
            }
            return Beside(c, i, medals) >= BesideGap + 1;   // a unit to spare over the test's line
        }
        // How far the words sit to the side of the nearest other medallion they are level with (a large number when none).
        public static double Beside(Box c, int i, IList<Box> medals)
        {
            double best = 1e9;
            for (int j = 0; j < medals.Count; j++)
            {
                if (j == i) continue;
                var m = medals[j];
                double ov = Math.Min(c.YMax, m.YMax - 10) - Math.Max(c.Y, m.Y);
                if (ov < c.H * 0.4) continue;
                best = Math.Min(best, Math.Max(0, Math.Max(m.X - c.XMax, c.X - m.XMax)));
            }
            return best;
        }
        static double Centre(Box a, Box b) { double dx = a.CenterX - b.CenterX, dy = (a.Y + a.H / 2) - (b.Y + (b.H - 10) / 2); return Math.Sqrt(dx * dx + dy * dy); }
        static double Gap(Box a, Box b)
        {
            double dx = Math.Max(0, Math.Max(b.X - a.XMax, a.X - b.XMax)), dy = Math.Max(0, Math.Max(b.Y - a.YMax, a.Y - b.YMax));
            return Math.Sqrt(dx * dx + dy * dy);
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
            // More than a sliver cropped trims the painting's own gilt frame (desktop 16:9 lost 8%: the top border went and the
            // stage counter sat on its corner): show it whole instead.
            bool trims = map.W < cover.W * (1 - MaxCrop) || map.H < cover.H * (1 - MaxCrop);
            foreach (var pt in trims ? Array.Empty<(float x, float y)>() : pts)
            {
                float px = cover.X + pt.x * cover.W, py = cover.Y + pt.y * cover.H;
                if (px < map.X + margin || px > map.XMax - margin || py < map.Y + margin || py > map.YMax - margin - 30)
                {
                    float f = Math.Min(map.W / aspect, map.H);
                    return new Box(map.CenterX - f * aspect / 2, map.CenterY - f / 2, f * aspect, f);
                }
            }
            if (trims)
            {
                float f = Math.Min(map.W / aspect, map.H);
                return new Box(map.CenterX - f * aspect / 2, map.CenterY - f / 2, f * aspect, f);
            }
            return cover;
        }
        public const float MaxCrop = 0.03f;

        // The whole campaign screen's landscape layout, in one place for the client, the tests and the layout model (owner
        // decision map-true-shape: the owner judges the whole screen; review of run 48934372537).
        // - The Ember Orchard card and the stage counter keep off the painting: where the painting leaves room beside it (every
        //   phone and desktop), they take a column at its left, card at the bottom and counter at the top, and the painting sits
        //   in the rest. On main the card covered the painting's bottom-left corner and the counter its top-right frame.
        // - The 4:3 tablet in landscape has no room beside the painting. Its switches and card have their own row above the
        //   map, the counter sits inside the painting's frame at the top left, and the title banner is a size smaller. Its
        //   paddings and reward track are trimmed (8 and 14 units) so the painting fills the map's width (241 -> 263 tall):
        //   at 241 "Saltmarsh Reaches" and "The Drowned Mill" had no spot that read as their own medallion's.
        // - Labels stay inside the painting's gilt frame (LabelBounds).
        public struct CampaignRects { public Box Row, Map, Img, Banner, Counter, Card, Track, LabelBounds; public float BannerFont; public bool CounterLeft, CardBeside; }
        public const float ColumnGap = 8, NarrowCol = 136, CounterH = 24, TabletTrackH = 44, TrackH = 58;
        public static CampaignRects Campaign(Box area, bool switchRow, bool hard, bool orchard, bool act2, IList<(float x, float y)> pts, float tap)
        {
            var r = new CampaignRects();
            float pad = switchRow ? 4 : 8, trackH = hard ? 0 : switchRow ? TabletTrackH : TrackH;
            float switchH = switchRow ? Math.Max(44, tap) + SwitchRowPad : 0;
            if (switchRow) r.Row = new Box(area.X + 10, area.Y + 4, area.W - 20, switchH - SwitchRowPad);
            r.Map = new Box(area.X + 10, area.Y + pad + switchH, area.W - 20, area.H - 2 * pad - trackH - switchH);
            if (trackH > 0) r.Track = new Box(area.X + 10, r.Map.YMax + 6, area.W - 20, trackH - 8);
            r.Img = ImageRect(r.Map, Aspect(act2), pts);
            bool card = orchard && !hard;
            float room = r.Map.W - r.Img.W;
            float counterW = 118;
            // Short of room for the column (desktop 16:9: 82 units), the painting gives up to 10% of its height for it.
            if (!switchRow && room < 2 * ColumnGap + NarrowCol && r.Img.H >= r.Map.H - 1)
            {
                float w = r.Map.W - 2 * ColumnGap - NarrowCol, h = w / Aspect(act2);
                if (h >= r.Map.H * 0.9f) { r.Img = new Box(r.Map.X, r.Map.CenterY - h / 2, w, h); room = r.Map.W - w; }
            }
            if (!switchRow && room >= 2 * ColumnGap + NarrowCol)
            {
                // A column at the painting's left: as wide as the card wants, or what the room allows.
                float col = Math.Min(OrchardW, room - 2 * ColumnGap);
                if (!card) col = Math.Min(col, Math.Max(counterW, (room - 2 * ColumnGap) / 2));
                float x0 = r.Map.X + ColumnGap + col + ColumnGap;
                r.Img = new Box(x0 + (r.Map.XMax - x0 - r.Img.W) / 2, r.Img.Y, r.Img.W, r.Img.H);
                r.Counter = new Box(r.Map.X + ColumnGap + 4, r.Map.Y + 12, col - 8, CounterH);
                r.CounterLeft = true;
                if (card)
                {
                    float h = col >= 230 ? Math.Max(48, tap) + 14 : 112;   // a narrow column: the card's title and line wrap
                    r.Card = new Box(r.Map.X + ColumnGap, r.Map.YMax - ColumnGap - h, col, h);
                    r.CardBeside = true;
                }
                r.BannerFont = 18;
                r.Banner = new Box(r.Img.CenterX - 170, r.Map.Y + 8, 340, 30);
            }
            else
            {
                // Inside the painting: the counter at the top left, clear of the corner ornament and the gilt frame (13% of the width, 7% down).
                r.BannerFont = switchRow ? 15 : 18;
                float bw = switchRow ? 290 : 340, bh = switchRow ? 25 : 30;
                r.Banner = new Box(r.Img.CenterX - bw / 2, Math.Max(r.Map.Y, r.Img.Y) + (switchRow ? 4 : 8), bw, bh);
                float cx = r.Img.X + r.Img.W * 0.13f;
                r.Counter = new Box(cx, Math.Max(r.Map.Y, r.Img.Y) + r.Img.H * 0.07f, Math.Max(60, r.Banner.X - 6 - cx), CounterH);
                r.CounterLeft = true;
                if (card && switchRow) r.Card = SwitchRow(r.Row, true).card;
                else if (card) r.Card = OrchardCard(r.Map, tap);
            }
            // Labels: inside the painting's gilt frame (about 2.5% of its width at the sides, 4.5% of its height top and bottom).
            var inner = new Box(r.Img.X + r.Img.W * 0.025f, r.Img.Y + r.Img.H * 0.045f, r.Img.W * 0.95f, r.Img.H * 0.91f);
            float lx = Math.Max(inner.X, r.Map.X), ly = Math.Max(inner.Y, r.Map.Y);
            r.LabelBounds = new Box(lx, ly, Math.Min(inner.XMax, r.Map.XMax) - lx, Math.Min(inner.YMax, r.Map.YMax) - ly);
            return r;
        }
        // What the labels keep off: the banner (to 2 under its ribbon) and the counter; the card too when it is on the map.
        public static List<Box> CampaignKeepOut(CampaignRects r, bool cardShown)
        {
            var k = new List<Box> { new Box(r.Banner.X, r.Banner.Y - 5, r.Banner.W, r.Banner.H + 7), r.Counter };
            if (cardShown && !r.CardBeside && r.Card.W > 0 && r.Card.Y >= r.Map.Y) k.Add(r.Card);
            return k;
        }
    }
}
