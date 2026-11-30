// Where a floating damage number appears on screen (art review M3, PMO P2-10). Plain math (screen pixels,
// Unity convention: x right, y UP from the bottom edge) so it is testable outside Unity; Client/Vfx.cs draws them.
//   - above the unit's head tag, never on its body: the anchor is the tag point, the number starts AboveTag of
//     its own height higher, with a small random sideways spread;
//   - several at once (multi-hits, AoE, a crit and its WEAK! tag) stack upward instead of piling on one spot;
//   - the whole float (start to the top of its rise) stays inside the screen and below the HUD band at the top;
//   - it never starts on a unit's name plate (avoid: the plates' boxes; PLAN step 137, review R06: "Regen", "61" and
//     "Enrage x3" landed on enemy plates in every battle shot).
// PlateLayout below places the plates themselves so none overlaps another, sideways when moving up is not enough.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    // A number's box on screen: centre (X, Y) and size (W, H), in pixels.
    public struct NumBox
    {
        public double X, Y, W, H;
        public NumBox(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
        public bool Overlaps(NumBox o, double pad = 0) =>
            Math.Abs(X - o.X) * 2 < W + o.W + pad * 2 && Math.Abs(Y - o.Y) * 2 < H + o.H + pad * 2;
    }

    public static class NumberLayout
    {
        public const double AboveTag = 1.15;   // start this many of its own heights above the tag point (clears the name, bars and icons)
        public const double Spread = 0.9;      // random sideways spread: up to this many heights each way
        public const double Pad = 0.12;        // gap between stacked numbers (heights)
        public const double Rise = 1.1;        // how far it floats up over its life (heights); 0 with Reduce motion
        public const double Margin = 8;        // pixels kept clear of the screen's left, right and bottom edges

        // Width of a number in pixels for its text at line height h (bold digits are ~0.62 of the height; the
        // second line, a WEAK!/RESIST tag, is narrower than most numbers so the first line decides).
        public static double Width(string text, double h)
        {
            if (string.IsNullOrEmpty(text)) return h;
            string first = text.Split('\n')[0];
            return Math.Max(h, first.Length * h * 0.62);
        }

        // Places a number of size (w, h) for the tag point (ax, ay). live: the numbers on screen now (their current
        // boxes). rnd: -1..1, the random sideways pick. top: pixels reserved at the top (header, turn bar).
        // rise: how far it will float (pixels). Returns the start box.
        public static NumBox Place(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                   double top, double rise, double rnd) => Place(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, null);

        // avoid: boxes a number must not start on (the units' name plates, in the same pixels). They block like live
        // numbers do, so the number stacks up past them, or down or sideways when the top of the screen is in the way.
        public static NumBox Place(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                   double top, double rise, double rnd, IList<NumBox> avoid)
        {
            var b = new NumBox(ax + Math.Max(-1, Math.Min(1, rnd)) * Spread * h, ay + AboveTag * h, w, h);
            Clamp(ref b, screenW, screenH, top, rise);
            bool Free(NumBox c) => FreeOf(c, live, h) && FreeOf(c, avoid, 0);
            if (Free(b)) return b;
            // Stack: rows of its own height upward from the start (the usual case), then downward when the top of the
            // screen is in the way, then side by side; the first free spot wins.
            double step = h + Pad * h;
            foreach (int dir in new[] { 1, -1 })
                for (int k = 1; k <= 48; k++)
                {
                    var c = b; c.Y = b.Y + dir * k * step;
                    if (c.Y + h / 2 + rise > screenH - top || c.Y - h / 2 < Margin) break;   // off screen: this way is full
                    if (Free(c)) return c;
                }
            for (int k = 1; k <= 48; k++)
                foreach (int dir in new[] { 1, -1 })
                {
                    var c = b; c.X = b.X + dir * k * (w * 0.5 + Pad * h);
                    Clamp(ref c, screenW, screenH, top, rise);
                    if (Free(c)) return c;
                }
            // Nowhere free of both: at least keep off the plates (numbers may then touch each other).
            if (avoid != null && avoid.Count > 0)
                foreach (int dir in new[] { 1, -1 })
                    for (int k = 1; k <= 48; k++)
                    {
                        var c = b; c.Y = b.Y + dir * k * (h + Pad * h);
                        if (c.Y + h / 2 + rise > screenH - top || c.Y - h / 2 < Margin) break;
                        if (FreeOf(c, avoid, 0)) return c;
                    }
            return b;
        }
        static bool FreeOf(NumBox b, IList<NumBox> boxes, double h)
        {
            if (boxes == null) return true;
            foreach (var o in boxes) if (b.Overlaps(o, Pad * h * 0.5)) return false;
            return true;
        }
        // How many of these boxes start on one of the plates (the smoke tour's SBPLATES line).
        public static int OnPlates(IList<NumBox> nums, IList<NumBox> plates)
        {
            int n = 0;
            if (nums == null || plates == null) return 0;
            foreach (var b in nums) foreach (var p in plates) if (b.Overlaps(p)) { n++; break; }
            return n;
        }

        // Keeps the box, and its whole rise, on screen: inside the side and bottom margins, under the top band.
        public static void Clamp(ref NumBox b, double screenW, double screenH, double top, double rise)
        {
            double minX = b.W / 2 + Margin, maxX = screenW - b.W / 2 - Margin;
            b.X = minX > maxX ? screenW / 2 : Math.Max(minX, Math.Min(maxX, b.X));
            double minY = b.H / 2 + Margin, maxY = screenH - top - b.H / 2 - rise;
            b.Y = minY > maxY ? minY : Math.Max(minY, Math.Min(maxY, b.Y));
        }

        // True when no two boxes overlap and each, with its rise, is inside the screen (tests).
        public static bool Clear(IList<NumBox> boxes, double screenW, double screenH, double top, double rise)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (b.X - b.W / 2 < 0 || b.X + b.W / 2 > screenW || b.Y - b.H / 2 < 0 || b.Y + b.H / 2 + rise > screenH - top + 1e-6) return false;
                for (int j = i + 1; j < boxes.Count; j++) if (b.Overlaps(boxes[j])) return false;
            }
            return true;
        }
    }

    // A unit's name plate in layout units: top-left (X, Y), y DOWN (the IMGUI convention the battle HUD draws in).
    public struct PlateBox
    {
        public float X, Y, W, H;
        public PlateBox(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public bool Overlaps(PlateBox o) => X < o.X + o.W && o.X < X + W && Y < o.Y + o.H && o.Y < Y + H;
    }

    // Places the battle's name plates so none overlaps another (PLAN step 137, L068, L083). The lowest plate on screen
    // keeps its spot; each one after it moves UP in Step rows until it clears (at most MaxUp rows, never above the
    // floor). If that runs out (the far row pinned under the HUD, worst at the phone's UI scale, where the floor sits at
    // 40% of the screen), it moves SIDEWAYS at each of those heights, nearest first, inside [minX, maxX]. The old rule
    // only moved up, then pinned the plate at the floor on top of its neighbour: two enemy plates touching in every
    // phone-scale battle (run 46507457102, phone-landscape combat-ui).
    public static class PlateLayout
    {
        public const float Step = 28, Side = 12;
        public const int MaxUp = 8, MaxSide = 24, MaxDown = 4;   // down: only when a row is too narrow for them all

        // plates: in drawing order; each is moved in place. floor: the smallest Y a plate may have.
        public static void Resolve(List<PlateBox> plates, float floor, float minX, float maxX, float maxY = float.MaxValue)
        {
            var order = new List<int>(plates.Count);
            for (int i = 0; i < plates.Count; i++) order.Add(i);
            order.Sort((a, b) => plates[b].Y.CompareTo(plates[a].Y));   // lowest on screen first
            var placed = new List<PlateBox>(plates.Count);
            foreach (int i in order)
            {
                var p = plates[i];
                p.Y = Math.Max(floor, p.Y);
                p.X = Math.Max(minX, Math.Min(maxX - p.W, p.X));   // on screen first (the HUD clamps its tags the same way)
                var best = Find(p, placed, floor, minX, maxX, maxY);
                placed.Add(best); plates[i] = best;
            }
        }

        static PlateBox Find(PlateBox p, List<PlateBox> placed, float floor, float minX, float maxX, float maxY)
        {
            bool Free(PlateBox c) { foreach (var o in placed) if (c.Overlaps(o)) return false; return true; }
            var heights = new List<float> { p.Y };
            for (int k = 1; k <= MaxUp && p.Y - k * Step >= floor; k++) heights.Add(p.Y - k * Step);
            foreach (var y in heights) { var c = p; c.Y = y; if (Free(c)) return c; }
            PlateBox? Sideways(float y)
            {
                for (int k = 1; k <= MaxSide; k++)
                    foreach (int dir in new[] { 1, -1 })
                    {
                        var c = p; c.Y = y; c.X = p.X + dir * k * Side;
                        if (c.X < minX || c.X + c.W > maxX) continue;
                        if (Free(c)) return c;
                    }
                return null;
            }
            foreach (var y in heights) { var s = Sideways(y); if (s.HasValue) return s.Value; }
            // A row too narrow for them all (portrait: 390 units for four plates): the last resort is DOWN, toward the
            // unit's head, a row at a time, rather than on top of a neighbour.
            for (int k = 1; k <= MaxDown; k++)
            {
                var c = p; c.Y = p.Y + k * Step;
                if (c.Y + c.H > maxY) break;   // not into the banner and skill bar at the bottom
                if (Free(c)) return c;
                var s = Sideways(c.Y); if (s.HasValue) return s.Value;
            }
            var last = p; last.Y = heights[heights.Count - 1];
            return last;   // a screen too full to separate them: as high as allowed
        }

        public static int Overlapping(IList<PlateBox> plates)
        {
            int n = 0;
            for (int i = 0; i < plates.Count; i++) for (int j = i + 1; j < plates.Count; j++) if (plates[i].Overlaps(plates[j])) n++;
            return n;
        }
    }
}
