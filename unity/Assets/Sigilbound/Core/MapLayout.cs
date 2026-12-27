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
        // The pip bar (cx-21 to cx+22.5) is wider than a small medallion: no name may come within PipClear of it (one beside 7
        // sat on its bar with no gap and read as one long bar: offline review).
        public const float PipClear = 3;
        public static Box PipBox(float cx, float cy, float s) => new Box(cx - 21 - PipClear, cy + s / 2 + 3 - PipClear, 43.5f + 2 * PipClear, 6 + 2 * PipClear);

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
            // Arrays once (identical values): the search below runs hundreds of thousands of checks, and interface calls and boxed
            // enumerators on IList cost several times the arithmetic under Mono (the player), L370.
            var cs = new (float x, float y)[n]; for (int i = 0; i < n; i++) cs[i] = centres[i];
            var ws = new float[widths.Count]; for (int i = 0; i < ws.Length; i++) ws[i] = widths[i];
            float[] ws2 = null; if (widths2 != null) { ws2 = new float[widths2.Count]; for (int i = 0; i < ws2.Length; i++) ws2[i] = widths2[i]; }
            Box[] ko = null; if (keepOut != null) { ko = new Box[keepOut.Count]; for (int i = 0; i < ko.Length; i++) ko[i] = keepOut[i]; }
            var order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            var medals = new Box[n];
            for (int i = 0; i < n; i++) medals[i] = MedalBox(centres[i].x, centres[i].y, medal);
            Placed[] best = null; int bestStuck = int.MaxValue; double bestWorst = double.MinValue;
            var orders = new List<List<int>> { order };
            var rev = new List<int>(order); rev.Reverse(); orders.Add(rev);
            var memo = new Memo();
            for (int attempt = 0; attempt < orders.Count && attempt < 12; attempt++)
            {
                var res = Place(cs, medal, ws, ws2, ko, bounds, orders[attempt], outward, memo);
                Repair(res, cs, medals, ws, ws2, ko, bounds, outward, memo);   // each try repaired, then judged
                int stuck = 0; double worst = double.MaxValue;
                for (int i = 0; i < n; i++) { if (!res[i].Clear || !ReadsAmong(res[i].Label, i, medals, res, outward)) stuck++; worst = Math.Min(worst, Own(Words(res[i].Label, outward), i, medals)); }
                if (stuck < bestStuck || (stuck == bestStuck && worst > bestWorst)) { bestStuck = stuck; bestWorst = worst; best = res; }
                // Next: the stuck labels and the one that reads least clearly first (they are the most hemmed in).
                int weakest = 0; double weak = double.MaxValue;
                for (int i = 0; i < n; i++) { double o = Own(Words(res[i].Label, outward), i, medals) - (ReadsAmong(res[i].Label, i, medals, res, outward) ? 0 : 100); if (o < weak) { weak = o; weakest = i; } }
                var first = new List<int>(); var rest = new List<int>();
                foreach (int i in orders[attempt]) (!res[i].Clear || i == weakest ? first : rest).Add(i);
                first.AddRange(rest);
                if (!orders.Exists(o => o.SequenceEqual(first))) orders.Add(first);
            }
            return best;
        }

        // Last: a name that still doesn't read as its own medallion's (Reads) takes the nearest clear spot where it does, on one
        // line or two, searched on a 2-unit grid over the map. The candidate rows above can miss a spot by a unit.
        static void Repair(Placed[] res, (float x, float y)[] centres, Box[] medals, float[] widths, float[] widths2, Box[] keepOut, Box bounds, bool outward, Memo memo)
        {
            for (int i = 0; i < res.Length; i++)
            {
                if (res[i].Clear && ReadsAmong(res[i].Label, i, medals, res, outward)) continue;
                if (Move(i)) continue;
                // No spot of its own: move a neighbour out of the way (nearest first), then place it again; kept only if both then
                // read as their own ("Bellspire Ruins" beside 5 over "Hollow Deep" on wide phones: neither had a spot alone).
                var near = new List<int>();
                for (int j = 0; j < res.Length; j++) if (j != i) near.Add(j);
                near.Sort((a, b) => Dist(a, i).CompareTo(Dist(b, i)));
                for (int k = 0; k < near.Count && k < 6; k++)
                {
                    int j = near[k]; var keepJ = res[j]; var keepI = res[i];
                    if (Move(j, i) && (ReadsAmong(res[i].Label, i, medals, res, outward) || Move(i))
                        && ReadsAmong(res[j].Label, j, medals, res, outward) && ReadsAmong(res[i].Label, i, medals, res, outward)) break;
                    res[j] = keepJ; res[i] = keepI;
                }
            }
            double Dist(int a, int b) => Math.Abs(centres[a].x - centres[b].x) + Math.Abs(centres[a].y - centres[b].y);
            // The nearest spot (Manhattan distance d from its medallion's centre, up to 160) on the 2-unit grid that is clear and reads
            // as its own, one line before two, ties to the first in grid order: what scanning the grid with "d < best so far" finds.
            bool Move(int i, int avoid = -1)   // avoid: a name it may not stack with
            {
                if (!memo.Grid.TryGetValue(i, out var grid)) memo.Grid[i] = grid = Grid(i);
                Box best = default; double bestD = double.MaxValue; bool two = false; int found = -1;
                foreach (var (c, d, tl) in grid)
                {
                    if (found >= 0 && (int)d > found) break;   // later spots are farther
                    if (d >= bestD) continue;
                    if (LabelHit(c, i) || (avoid >= 0 && Stacked(c, res[avoid].Label)) || !NotStacked(c, i, medals, res, outward)) continue;
                    best = c; bestD = d; two = tl; found = (int)d;
                }
                if (found < 0) return false;
                res[i] = new Placed { Label = best, Clear = true, TwoLines = two };
                return true;
            }
            // Label i's grid spots that no try can make valid or invalid: clear of every medallion, pip bar and obstacle, and reading
            // as its own (Reads); in order of whole distance (floor d), grid order (one line, then two; rows, then columns) inside each.
            (Box c, double d, bool tl)[] Grid(int i)
            {
                var cand = new List<(Box c, double d, bool tl)>();
                foreach (bool tl in new[] { false, true })
                {
                    if (tl && (widths2 == null || widths2[i] <= 0)) continue;
                    float w = Math.Min(tl ? widths2[i] : widths[i], bounds.W - 8), h = tl ? TwoLineH : LabelH;
                    for (float y = bounds.Y + 4; y + h <= bounds.YMax - 4; y += 2)
                        for (float x = bounds.X + 4; x + w <= bounds.XMax - 4; x += 2)
                        {
                            var c = new Box(x, y, w, h);
                            double d = Math.Abs(c.CenterX - centres[i].x) + Math.Abs(c.CenterY - centres[i].y);
                            if (d > 160 || FixedHit(c) || !Reads(Words(c, outward), i, medals)) continue;
                            cand.Add((c, d, tl));
                        }
                }
                var start = new int[162];
                foreach (var k in cand) start[(int)k.d + 1]++;
                for (int b = 1; b < start.Length; b++) start[b] += start[b - 1];
                var outp = new (Box c, double d, bool tl)[cand.Count];
                foreach (var k in cand) outp[start[(int)k.d]++] = k;   // stable: grid order kept inside each bucket
                return outp;
            }
            bool FixedHit(Box c)
            {
                foreach (var m in medals) if (Area(c, m) > 0 || Area(c, PipBox(m.CenterX, m.Y + m.W / 2, m.W)) > 0) return true;
                if (keepOut != null) foreach (var k in keepOut) if (Area(c, k) > 0) return true;
                return false;
            }
            bool LabelHit(Box c, int i)
            {
                for (int j = 0; j < res.Length; j++) if (j != i && Area(Grow(c, LabelSpace), res[j].Label) > 0) return true;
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
                foreach (var p in centres) if (Area(c, MedalBox(p.x, p.y, medal)) > 0 || Area(c, PipBox(p.x, p.y, medal)) > 0) return false;
                for (int j = 0; j < placed.Length; j++) if (j != i && Area(Grow(c, LabelSpace), placed[j].Label) > 0) return false;
                foreach (var k in keepOut) if (Area(c, k) > 0) return false;
                return true;
            }
        }

        // The campaign map's labels, laid out once per set of inputs. Labels (+ Settle) is pure, but one call costs 14-28 ms on a
        // desktop CPU for Act I on phone shapes (230 on the tablet), several times that on a phone, and allocates 1.7-4.4 MB;
        // IMGUI draws the map at least twice a frame (Layout, Repaint, every input event), so laying out on every pass made the
        // map lag from build 1800 (#231) on (L370). The key is every input, compared bit for bit, so a hit returns exactly what a
        // fresh call would. The returned array is shared: read it, don't change it.
        public sealed class LabelCache
        {
            float[] _key = new float[0], _scratch = new float[128];
            int _keyN = -1, _n;
            Placed[] _val;
            public int Misses { get; private set; }
            public int Hits { get; private set; }
            public void Clear() { _keyN = -1; _val = null; }

            public Placed[] Get(IList<(float x, float y)> centres, float medal, IList<float> widths, IList<Box> keepOut, Box bounds, bool outward, IList<float> widths2, bool settle)
            {
                _n = 0;
                Put(centres.Count); Put(medal); Put(bounds.X); Put(bounds.Y); Put(bounds.W); Put(bounds.H); Put(outward ? 1 : 0); Put(settle ? 1 : 0);
                for (int i = 0; i < centres.Count; i++) { Put(centres[i].x); Put(centres[i].y); }
                Put(widths.Count); for (int i = 0; i < widths.Count; i++) Put(widths[i]);
                Put(widths2 == null ? -1 : widths2.Count); if (widths2 != null) for (int i = 0; i < widths2.Count; i++) Put(widths2[i]);
                Put(keepOut == null ? -1 : keepOut.Count);
                if (keepOut != null) for (int i = 0; i < keepOut.Count; i++) { var k = keepOut[i]; Put(k.X); Put(k.Y); Put(k.W); Put(k.H); }
                if (_val != null && _n == _keyN && Same()) { Hits++; return _val; }
                Misses++;
                var res = Labels(centres, medal, widths, keepOut, bounds, outward, widths2);
                if (settle) Settle(res, centres, medal, keepOut, bounds);
                if (_key.Length < _n) _key = new float[_scratch.Length];
                Array.Copy(_scratch, _key, _n); _keyN = _n; _val = res;
                return res;
            }
            void Put(float v)
            {
                if (_n == _scratch.Length) Array.Resize(ref _scratch, _scratch.Length * 2);
                _scratch[_n++] = v;
            }
            bool Same()
            {
                for (int i = 0; i < _n; i++) if (BitConverter.SingleToInt32Bits(_scratch[i]) != BitConverter.SingleToInt32Bits(_key[i])) return false;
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

        // What a label's candidate spots cost and score depends only on the label, the medallions, the obstacles and the bounds,
        // which one Labels call never changes; only the labels placed before it change between tries. So each label's candidates
        // (with their medallion and obstacle overlaps and their score) and each label's Repair grid (spots clear of medallions
        // and obstacles that read as its own, nearest first) are worked out once per call and reused by every try (L370).
        // The sums are added in the same order as before, so every comparison, and every label, is what it was.
        sealed class PCand { public Box C; public double HitM; public double[] Ko; public double Score; }
        sealed class Memo
        {
            public readonly Dictionary<int, (Box first, PCand[] cands)> Place = new Dictionary<int, (Box, PCand[])>();
            public readonly Dictionary<int, (Box c, double d, bool tl)[]> Grid = new Dictionary<int, (Box, double, bool)[]>();
        }

        static Placed[] Place((float x, float y)[] centres, float medal, float[] widths, float[] widths2, Box[] keepOut, Box bounds, List<int> order, bool outward, Memo memo)
        {
            int n = centres.Length;
            var medals = new Box[n];
            for (int i = 0; i < n; i++) medals[i] = MedalBox(centres[i].x, centres[i].y, medal);
            var res = new Placed[n];
            var placed = new List<Box>(n);
            foreach (int i in order)
            {
                var (cx, cy) = centres[i];
                var m = medals[i];
                var one = Best(i, Math.Min(widths[i], bounds.W - 8), LabelH, false);
                if (widths2 != null && widths2[i] > 0 && (!one.clear || one.score < TwoLineBelow))
                {
                    var two = Best(i, Math.Min(widths2[i], bounds.W - 8), TwoLineH, true);
                    if (two.clear && (!one.clear || two.score > one.score + 2)) { placed.Add(two.box); res[i] = new Placed { Label = two.box, Clear = true, TwoLines = true }; continue; }
                }
                placed.Add(one.box);
                res[i] = new Placed { Label = one.box, Clear = one.clear };

                (Box box, bool clear, double score) Best(int i0, float w, float h, bool tl)
                {
                    if (!memo.Place.TryGetValue(i0 * 2 + (tl ? 1 : 0), out var pc)) memo.Place[i0 * 2 + (tl ? 1 : 0)] = pc = Cands(i0, w, h);
                    Box best = pc.first; double bestHit = double.MaxValue, bestScore = double.MinValue; bool clear = false;
                    foreach (var k in pc.cands)
                    {
                        var c = k.C;
                        double hit = k.HitM;
                        foreach (var o in placed) hit += Area(Grow(c, LabelSpace), o);   // pills a few units apart, never one bar
                        if (k.Ko != null) foreach (var a in k.Ko) hit += a;
                        if (hit <= 0)
                        {
                            double sc = k.Score;
                            if (!clear || sc > bestScore + 1e-6) { best = c; bestScore = sc; clear = true; }
                        }
                        else if (!clear && hit < bestHit) { bestHit = hit; best = c; }
                    }
                    return (best, clear, bestScore);
                }
                (Box first, PCand[] cands) Cands(int i0, float w, float h)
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
                    var outp = new PCand[cands.Count];
                    for (int q = 0; q < cands.Count; q++)
                    {
                        var c = Inside(cands[q], bounds);
                        double hit = 0;
                        for (int j = 0; j < n; j++) hit += Area(c, medals[j]) + Area(c, PipBox(centres[j].x, centres[j].y, medal));
                        double[] ko = null;
                        if (keepOut != null) { ko = new double[keepOut.Length]; for (int k = 0; k < ko.Length; k++) ko[k] = Area(c, keepOut[k]); }
                        float inset = (outward ? LabelPadShort : LabelPad) / 2;   // judged by the words, not the pill round them
                        double sc = Own(new Box(c.X + inset, c.Y, c.W - 2 * inset, c.H), i0, medals) - 0.02 * Math.Abs(c.CenterX - cx);
                        if (Reads(new Box(c.X + inset, c.Y, c.W - 2 * inset, c.H), i0, medals)) sc += 100;   // the test's own rules first
                        if (c.Y >= m.YMax) sc += UnderBias;   // names under their medallions where that reads as well: one rule, not a mix
                        outp[q] = new PCand { C = c, HitM = hit, Ko = ko, Score = sc };
                    }
                    return (cands[0], outp);
                }
            }
            return res;
        }

        // Edges alone missed a wide name slid along under its medallion until its middle sat over a neighbour ("Saltmarsh
        // Reaches" over 6, run 48927962900): readers pair a name with the medallion its middle is nearest, so that counts too.
        public static double Own(Box c, int i, Box[] medals)
        {
            double own = Gap(c, medals[i]), other = 40, ownC = Centre(c, medals[i]), otherC = 120;
            for (int j = 0; j < medals.Length; j++) if (j != i) { other = Math.Min(other, Gap(c, medals[j])); otherC = Math.Min(otherC, Centre(c, medals[j])); }
            bool level = c.Y < medals[i].YMax && c.YMax > medals[i].Y;   // beside it: read by what it touches, not by its middle
            double sc = level ? other - own : Math.Min(other - own, 0.5 * (otherC - ownC));
            // A name at another medallion's height, just to its side, reads as that one's whatever the gaps say ("Saltmarsh Reaches"
            // beside 2 and "The Drowned Mill" beside 1 on the tablet, run 48934372537).
            double side = Beside(c, i, medals);
            bool snug = !level && own <= SnugGap - 1 && c.X <= medals[i].CenterX && c.XMax >= medals[i].CenterX;
            float far = level || snug ? BesideGap : BesideFar;
            return side < far ? Math.Min(sc, side - far) : sc;
        }
        public const float BesideGap = 28, BesideFar = 58, SnugGap = 8;   // level with another: 28 beside its own medallion, 58 over or under it
        public const float TightBeside = 17;   // the words' gap: the pill (12 padding a side on phones) then nearly touches the circle
        // Whether a name (its words) reads as its own medallion's, by the rules the layout test holds every label to: no other
        // medallion nearer; within 8 more only when it sits under or over its own, covering its centre; under or over, its
        // middle nearer its own centre than any other's (by 4); and never level with another medallion just to its side.
        public static bool Reads(Box c, int i, Box[] medals)
        {
            var mi = medals[i];
            double own = Gap(c, mi), near = double.MaxValue;
            for (int j = 0; j < medals.Length; j++) if (j != i) near = Math.Min(near, Gap(c, medals[j]));
            bool level = c.Y < mi.YMax && c.YMax > mi.Y;
            bool covers = !level && c.X <= mi.CenterX && c.XMax >= mi.CenterX;
            bool tight = Tight(c, mi);
            if (near < own + 5 || (near < own + 8 && !covers && !tight)) return false;   // 4 for the test, 1 to spare ("Hollow Deep" over 8 sat 2 from 5's pips)
            // Under or over: its middle nearer its own centre than any other's. Beside it: the same, unless it is tight against its
            // own medallion's circle (TightBeside), which reads as its own whatever its length. Stacked with another name it
            // doesn't: "Stormcrown Heights" left of 7, under "The Glass Wastes", read as 6's (offline review; the test checks stacks).
            if (!tight && !MiddleOk(c, i, medals)) return false;
            // Over or under its own, it may not sit level with another medallion anywhere near: "Hollow Deep" over 8, level with 5
            // and 35 to its right, read as 5's; "The Drowned Mill" under 2, level with 6's pips, as 6's (review of run 49143386622).
            // Snug over or under it (words within SnugGap, covering its centre) it still reads as its own.
            if (!level && !(covers && own <= SnugGap - 1) && Beside(c, i, medals) < BesideFar + 2) return false;
            return Beside(c, i, medals) >= BesideGap + 1;   // a unit to spare over the test's line
        }
        // Reads, and a name beside its medallion is not stacked with another name: stacked, the pair reads as one medallion's
        // two names ("Bellspire Ruins" right of 5 over "Hollow Deep", 16 apart, read as 8's; "Stormcrown Heights" by 7 under
        // "The Glass Wastes" read as 6's second name: offline reviews).
        public const float StackGap = 23;   // the test checks 22
        static bool ReadsAmong(Box pill, int i, Box[] medals, Placed[] res, bool outward)
        {
            var w = Words(pill, outward);
            if (!Reads(w, i, medals)) return false;
            var mi = medals[i];
            if (!(w.Y < mi.YMax + 2 && w.YMax > mi.Y - 2)) return true;   // beside its medallion (2 to spare over the test): never stacked
            for (int j = 0; j < res.Length; j++) if (j != i && Stacked(pill, res[j].Label)) return false;
            return true;
        }
        // ReadsAmong without its Reads half (the Repair grid holds only spots that read as their own).
        static bool NotStacked(Box pill, int i, Box[] medals, Placed[] res, bool outward)
        {
            var w = Words(pill, outward);
            var mi = medals[i];
            if (!(w.Y < mi.YMax + 2 && w.YMax > mi.Y - 2)) return true;
            for (int j = 0; j < res.Length; j++) if (j != i && Stacked(pill, res[j].Label)) return false;
            return true;
        }
        // Its middle nearer its own centre than any other's: by 1 beside it; under or over it, the other's 20% farther (and 2 to
        // spare). By 5 alone, "Saltmarsh Reaches" under 4 and slid right (64 from 4, 71 from 6) read as 6's (review of run 49143386622).
        public const float MiddleRatio = 1.2f;
        static bool MiddleOk(Box c, int i, Box[] medals)
        {
            var mi = medals[i]; bool level = c.Y < mi.YMax && c.YMax > mi.Y;
            double Mid(Box m) { double dx = c.CenterX - m.CenterX, dy = c.Y + c.H / 2 - (m.Y + (m.H - 10) / 2); return Math.Sqrt(dx * dx + dy * dy); }
            double mine = Mid(mi);
            for (int j = 0; j < medals.Length; j++) if (j != i && Mid(medals[j]) < (level ? mine + 1 : mine * MiddleRatio + 2)) return false;
            return true;
        }
        public static bool Tight(Box c, Box mi, float within = TightBeside) =>
            c.Y < mi.YMax && c.YMax > mi.Y && Gap(c, mi) <= within && Math.Min(c.YMax, mi.YMax - 10) - Math.Max(c.Y, mi.Y) >= c.H * 0.6;
        public static bool Stacked(Box a, Box b) =>
            Math.Max(b.Y - a.YMax, a.Y - b.YMax) < StackGap && Math.Min(a.XMax, b.XMax) - Math.Max(a.X, b.X) >= 0.3 * Math.Min(a.W, b.W);
        // How far the words sit to the side of the nearest other medallion they are level with (a large number when none).
        public static double Beside(Box c, int i, Box[] medals)
        {
            double best = 1e9;
            for (int j = 0; j < medals.Length; j++)
            {
                if (j == i) continue;
                var m = medals[j];
                double ov = Math.Min(c.YMax, m.YMax) - Math.Max(c.Y, m.Y);   // its pips too: "The Drowned Mill" level with 6's pips read as 6's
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
        public const float LabelSpace = 7;   // two pills 1, then 5, units apart read as one bar (offline reviews); a 0.25 sliver is ignored, so at least 6.75
        static Box Grow(Box b, float d) => new Box(b.X - d, b.Y - d, b.W + 2 * d, b.H + 2 * d);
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
        //   map, the counter at the right end of the reward row under it, and the title banner is a size smaller. Its
        //   paddings and reward track are trimmed (8 and 14 units) so the painting fills the map's width (241 -> 259 tall):
        //   at 241 "Saltmarsh Reaches" and "The Drowned Mill" had no spot that read as their own medallion's.
        // - Labels stay inside the painting's gilt frame (LabelBounds).
        // Phones and desktop: the painting has the page's height and its own gilt border is the frame (owner, 2026-12-27: "campaign
        // maps screen are not fitting to the frame": it stood as a small picture inside a larger gold frame). Everything else is in
        // one panel beside it, as tall as the painting: the stage counter, the boss rewards, the Orchard's card.
        public struct CampaignRects { public Box Row, Map, Img, Banner, Counter, Card, Track, Column, LabelBounds; public float BannerFont; public bool CounterLeft, CardBeside, CounterInTrack, TrackInColumn; }
        // An open chapter: the map has moved in on it, and its stages stand along a road over a plate about the one picked.
        public struct RoadRects { public Box Title, Prev, Next, Close, Story, Road, Plate, Label, Enemies, Drops, Go; public float Stop, BossStop; }
        public const float RoadLabelH = 32;
        public static RoadRects Road(Box a, float tap)
        {
            var r = new RoadRects(); const float m = 12;
            float tw = Math.Min(330, a.W - 2 * m - 4 * tap - 16);
            r.Title = new Box(a.CenterX - tw / 2, a.Y + 7, tw, 30);
            r.Prev = new Box(r.Title.X - tap - 6, a.Y + 2, tap, tap); r.Next = new Box(r.Title.XMax + 6, a.Y + 2, tap, tap);
            r.Close = new Box(a.XMax - tap - 2, a.Y + 2, tap, tap);
            r.Story = new Box(a.X + a.W * 0.16f, a.Y + tap, a.W * 0.68f, 32);
            float ph = Math.Min(104, Math.Max(tap + 30, a.H * 0.31f));
            r.Plate = new Box(a.X + m, a.YMax - 10 - ph, a.W - 2 * m, ph);
            float top = r.Story.YMax - 4;   // the boss's crown stands beside the story, not under it
            r.Road = new Box(a.X + m, top, a.W - 2 * m, r.Plate.Y - 6 - top);
            var p = new Box(r.Plate.X + 12, r.Plate.Y + 6, r.Plate.W - 24, ph - 12);
            float lw = Math.Min(170, p.W * 0.22f), gw = Math.Min(150, p.W * 0.22f), dw = Math.Min(124, p.W * 0.19f);
            r.Label = new Box(p.X, p.Y, lw, p.H);
            r.Go = new Box(p.XMax - gw, p.Y + (p.H - tap) / 2, gw, tap);
            r.Drops = new Box(r.Go.X - 10 - dw, p.Y, dw, p.H);
            r.Enemies = new Box(r.Label.XMax + 8, p.Y, r.Drops.X - 8 - r.Label.XMax - 8, p.H);
            float room = r.Road.H - RoadLabelH;
            r.Stop = Math.Max(40, Math.Min(66, Math.Min(room * 0.62f, r.Road.W / 6 * 0.56f))); r.BossStop = Math.Min(room - 4, r.Stop * 1.28f);
            return r;
        }
        // Where the stops stand, from left to right, rising and falling; the last one is the boss's.
        static readonly float[] RoadWave = { 0.92f, 0.3f, 0.78f, 0.1f, 0.85f, 0.35f };
        public static Box RoadStop(RoadRects r, int i, int n)
        {
            float s = i == n - 1 ? r.BossStop : r.Stop, step = r.Road.W / n, room = r.Road.H - RoadLabelH - s;
            float y = r.Road.Y + room * RoadWave[i % RoadWave.Length];
            return new Box(r.Road.X + step * (i + 0.5f) - s / 2, i == n - 1 ? y : Math.Max(y, r.Story.YMax + 1), s, s);
        }
        // The piece of the painting shown behind it: round the chapter's own spot, in the shape of the frame, never past the gilt border.
        public static Box RoadView(float px, float py, float aspect, float boxAspect, float zoom)
        {
            const float edge = 0.045f; float w = 1 / zoom, h = w * aspect / boxAspect, most = 1 - 2 * edge;
            if (h > most) { w *= most / h; h = most; }
            return new Box(Math.Max(edge, Math.Min(1 - edge - w, px - w / 2)), Math.Max(edge, Math.Min(1 - edge - h, py - h / 2)), w, h);
        }

        // The boss rewards in the side panel: slot centres in rows as wide as the panel allows, under a heading line.
        public const float RewardHead = 20, RewardPitch = 31;
        public static List<(float x, float y)> RewardCells(Box track, int n)
        {
            int cols = 1, most = Math.Max(1, (int)((track.W - 8) / RewardPitch)); var c = new List<(float, float)>(n);   // slots are 28 wide
            while (cols < most && (track.H - RewardHead) / ((n + cols - 1) / cols) < 36) cols++;   // as few to a row as the height allows
            int rows = (n + cols - 1) / cols;
            float w = Math.Min(72, (track.W - 8) / cols), h = Math.Min(56, (track.H - RewardHead) / rows), x0 = track.CenterX - w * cols / 2;
            for (int i = 0; i < n; i++) c.Add((x0 + w * (i % cols + 0.5f), track.Y + RewardHead + h * (i / cols + 0.5f)));
            return c;
        }
        public const float ColumnGap = 8, NarrowCol = 136, TrackCounterW = 116, CounterH = 24, TabletTrackH = 44, TrackH = 58;
        public static CampaignRects Campaign(Box area, bool switchRow, bool hard, bool orchard, bool act2, IList<(float x, float y)> pts, float tap)
        {
            var r = new CampaignRects();
            float pad = switchRow ? 4 : 8, trackH = switchRow ? TabletTrackH : hard ? 0 : TrackH;   // the tablet's row holds its counter in Hard too
            float switchH = switchRow ? Math.Max(44, tap) + SwitchRowPad : 0;
            if (switchRow) r.Row = new Box(area.X + 10, area.Y + 4, area.W - 20, switchH - SwitchRowPad);
            r.Map = new Box(area.X + 10, area.Y + pad + switchH, area.W - 20, area.H - 2 * pad - trackH - switchH);
            if (trackH > 0) r.Track = new Box(area.X + 10, r.Map.YMax + 6, area.W - 20, trackH - 8);
            r.Img = ImageRect(r.Map, Aspect(act2), pts);
            bool card = orchard && !hard;
            if (!switchRow)
            {
                float full = area.H - 2 * pad, fit = (r.Map.W - ColumnGap - NarrowCol) / Aspect(act2);
                float h = Math.Min(full, fit), w = h * Aspect(act2);
                r.TrackInColumn = true;
                r.Map = new Box(r.Map.X, area.Y + pad + (full - h) / 2, r.Map.W, h);
                r.Img = new Box(r.Map.XMax - w, r.Map.Y, w, h);
                r.Column = new Box(r.Map.X, r.Map.Y, r.Map.W - w - ColumnGap, h);
                r.Counter = new Box(r.Column.X + 6, r.Column.Y + 6, r.Column.W - 12, CounterH);
                r.CounterLeft = true;
                float foot = r.Column.YMax - 6;
                if (card)
                {
                    float ch = r.Column.W >= 236 ? Math.Max(48, tap) + 14 : 112;   // a narrow panel: the card's title and line wrap
                    r.Card = new Box(r.Column.X + 4, r.Column.YMax - 4 - ch, r.Column.W - 8, ch);
                    r.CardBeside = true; foot = r.Card.Y - 2;
                }
                r.Track = new Box(r.Column.X, r.Counter.YMax + 10, r.Column.W, foot - r.Counter.YMax - 10);
                r.BannerFont = 18;
                r.Banner = new Box(r.Img.CenterX - 170, Math.Max(r.Map.Y, r.Img.Y) + 3, 340, 30);   // on the frame's top edge (at 8, "Bellspire Ruins" had no room over 5)
            }
            else
            {
                // No room beside the painting (the tablet): the counter at the right end of the reward row under it, where it reads as
                // the screen's count, not a place (inside the painting it read as a name: offline review before the next build).
                r.BannerFont = switchRow ? 15 : 18;
                float bw = switchRow ? 290 : 340, bh = switchRow ? 25 : 30;
                r.Banner = new Box(r.Img.CenterX - bw / 2, Math.Max(r.Map.Y, r.Img.Y) + (switchRow ? 4 : 8), bw, bh);
                if (r.Track.H > 0) { r.Counter = new Box(r.Track.XMax - TrackCounterW, r.Track.Y, TrackCounterW - 10, r.Track.H); r.CounterInTrack = true; }
                else r.Counter = new Box(r.Map.XMax - 190, r.Map.Y + 12, 176, 26);
                r.CounterLeft = !r.CounterInTrack;
                if (card && switchRow) r.Card = SwitchRow(r.Row, true).card;
                else if (card) r.Card = OrchardCard(r.Map, tap);
            }
            // Labels: inside the painting's gilt frame (about 2.5% of its width at the sides, 4.5% of its height top and bottom).
            var inner = new Box(r.Img.X + r.Img.W * 0.025f, r.Img.Y + r.Img.H * 0.045f, r.Img.W * 0.95f, r.Img.H * 0.91f);
            float lx = Math.Max(inner.X, r.Map.X), ly = Math.Max(inner.Y, r.Map.Y);
            r.LabelBounds = new Box(lx, ly, Math.Min(inner.XMax, r.Map.XMax) - lx, Math.Min(inner.YMax, r.Map.YMax) - ly);
            return r;
        }
        // What the labels keep off: the banner (to 4 under its ribbon: at 2 a name looked crammed under it) and the counter;
        // the card too when it is on the map.
        public static List<Box> CampaignKeepOut(CampaignRects r, bool cardShown)
        {
            var k = new List<Box> { new Box(r.Banner.X, r.Banner.Y - 5, r.Banner.W, r.Banner.H + 9) };
            if (!r.CounterInTrack) k.Add(r.Counter);
            if (cardShown && !r.CardBeside && r.Card.W > 0 && r.Card.Y >= r.Map.Y) k.Add(r.Card);
            // The gilt scrollwork rising from the frame's bottom edge (both paintings): the centre ornament and the two corners.
            // "Stormcrown Heights" sat on the centre one (offline review); a full-width inset left 7 no spot of its own.
            var g = r.Img;
            k.Add(new Box(g.X + g.W * 0.465f, g.Y + g.H * 0.865f, g.W * 0.07f, g.H * 0.135f));   // its jewel
            k.Add(new Box(g.X + g.W * 0.39f, g.Y + g.H * 0.91f, g.W * 0.22f, g.H * 0.09f));      // its curls
            k.Add(new Box(g.X, g.Y + g.H * 0.80f, g.W * 0.17f, g.H * 0.20f));
            k.Add(new Box(g.X + g.W * 0.83f, g.Y + g.H * 0.80f, g.W * 0.17f, g.H * 0.20f));
            return k;
        }
    }
}
