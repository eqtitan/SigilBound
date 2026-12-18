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
        public bool Overlaps(NumBox o, double padX, double padY) =>
            Math.Abs(X - o.X) * 2 < W + o.W + padX * 2 && Math.Abs(Y - o.Y) * 2 < H + o.H + padY * 2;
    }

    public static class NumberLayout
    {
        public const double AboveTag = 1.15;   // start this many of its own heights above the tag point (clears the name, bars and icons)
        public const double Spread = 0.9;      // random sideways spread: up to this many heights each way
        public const double GapX = 0.5;       // sideways gap between two numbers on one row (heights): "385" and "336" printed nearly
                                              // edge to edge read as "385336" (stage 5 gates, build 500: AoE numbers now land on one frame)
        public const double Pad = 0.12;        // gap between stacked numbers (heights)
        public const double Rise = 1.1;        // how far it floats up over its life (heights); 0 with Reduce motion
        public const double Margin = 8;        // pixels kept clear of the screen's left, right and bottom edges
        public const int MaxUpRows = 8, MaxDownRows = 6;   // how far a number stacks from its start: up (the usual way), down (top full)

        // Width of a number in pixels for its text at line height h (bold digits are ~0.62 of the height; the
        // second line, a WEAK!/RESIST tag, is narrower than most numbers so the first line decides).
        // Per character, with a 15% margin: words are wider than digits (step 138's real build: "Turn Meter +35%" measured
        // 0.70 of its height per character, not 0.62, so three of them overlapped and one ran off the screen).
        public static double Width(string text, double h)
        {
            if (string.IsNullOrEmpty(text)) return h;
            string first = text.Split('\n')[0];
            double w = 0;
            foreach (char c in first)
                w += c == ' ' ? 0.3 : char.IsDigit(c) || c == '%' || c == '+' || c == '-' ? 0.62 : c == ',' || c == '.' || c == '!' || c == '\'' ? 0.32 : char.IsUpper(c) ? 0.74 : c == 'i' || c == 'l' ? 0.3 : c == 'm' || c == 'w' ? 0.9 : 0.6;
            return Math.Max(h, w * h * 1.15);
        }

        // Places a number of size (w, h) for the tag point (ax, ay). live: the numbers on screen now (their current
        // boxes). rnd: -1..1, the random sideways pick. top: pixels reserved at the top (header, turn bar).
        // rise: how far it will float (pixels). Returns the start box.
        public static NumBox Place(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                   double top, double rise, double rnd) => Place(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, null);

        // avoid: boxes a number must not start on (the units' name plates, in the same pixels). They block like live
        // numbers do, so the number stacks up past them, or down or sideways when the top of the screen is in the way.
        public static NumBox Place(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                   double top, double rise, double rnd, IList<NumBox> avoid) => Place(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, avoid, false);

        // near: the battle layout's rule (owner-approved mockup, 2026-12-03): a number stays with the unit it belongs to.
        // It stacks at most NearUp rows up and NearDown down, and its box stays within NearX of its own heights of the
        // anchor sideways, so Orphan below can never be true of a number placed this way (BattleLineTests).
        public const int NearUp = 3, NearDown = 3;
        public const double NearX = 2.0;
        public static NumBox Place(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                   double top, double rise, double rnd, IList<NumBox> avoid, bool near)
        {
            int maxUp = near ? NearUp : MaxUpRows, maxDown = near ? NearDown : MaxDownRows;
            var b = new NumBox(ax + Math.Max(-1, Math.Min(1, rnd)) * Spread * h, ay + AboveTag * h, w, h);
            Clamp(ref b, screenW, screenH, top, rise);
            bool Free(NumBox c) => FreeOf(c, live, h) && FreeOf(c, avoid, 0);
            double startY = ay + AboveTag * h, stepY = h + Pad * h;
            // Near its anchor both ways: sideways within NearX heights, and never more than NearDown rows under its unclamped
            // start (a start clamped under the HUD counted as the start and the number then stacked down past the rule).
            bool Close(NumBox c) => !near || (Math.Abs(c.X - ax) - c.W / 2 <= NearX * h && c.Y - startY >= -NearDown * stepY);
            if (Free(b) && Close(b)) return b;
            // Stack: rows of its own height upward from the start (the usual case), then downward when the top of the
            // screen is in the way, then side by side; the first free spot wins.
            double step = h + Pad * h;
            foreach (int dir in new[] { 1, -1 })
                for (int k = 1; k <= (dir > 0 ? maxUp : maxDown); k++)
                {
                    var c = b; c.Y = b.Y + dir * k * step;
                    if (c.Y + h / 2 + rise > screenH - top || c.Y - h / 2 < Margin) break;   // off screen: this way is full
                    if (Free(c) && Close(c)) return c;
                }
            // Then the nearest free spot of a grid round the start: sideways steps (only as far as MaxDrift: a number far
            // from every unit reads as nobody's, "649 RESIST" floated off to the right edge on the owner's 11-1 shot, step
            // 138) combined with the rows above and below, cheapest first (up is cheaper than down).
            double drift = MaxDrift(w, h), sx = w * 0.5 + Pad * h;
            int ks = (int)Math.Floor(drift / sx);
            NumBox? found = null; double bestCost = double.MaxValue;
            for (int k = -ks; k <= ks; k++)
                for (int r = -maxDown; r <= maxUp; r++)
                {
                    if (k == 0) continue;   // straight up and down were tried above
                    var c = b; c.X = b.X + k * sx; c.Y = b.Y + r * step;
                    Clamp(ref c, screenW, screenH, top, rise);
                    if (Math.Abs(c.X - b.X) > drift + 0.5 || Math.Abs(c.Y - (b.Y + r * step)) > 0.5) continue;   // clamped off its row: off screen
                    double cost = Math.Abs(c.X - b.X) + (r >= 0 ? r : -1.3 * r) * step;
                    if (cost < bestCost && Free(c) && Close(c)) { bestCost = cost; found = c; }
                }
            if (found.HasValue) return found.Value;
            // Nowhere free of both: at least keep off the plates (numbers may then touch each other).
            if (avoid != null && avoid.Count > 0)
                foreach (int dir in new[] { 1, -1 })
                    for (int k = 1; k <= (dir > 0 ? maxUp : maxDown); k++)
                    {
                        var c = b; c.Y = b.Y + dir * k * (h + Pad * h);
                        if (c.Y + h / 2 + rise > screenH - top || c.Y - h / 2 < Margin) break;
                        if (FreeOf(c, avoid, 0) && Close(c)) return c;
                    }
            if (near && avoid != null && avoid.Count > 0)
            {
                // Still nowhere: the nearest spot of the grid off every plate, near the anchor (it may touch another number).
                found = null; bestCost = double.MaxValue;
                for (int k = -ks; k <= ks; k++)
                    for (int r = -maxDown; r <= maxUp; r++)
                    {
                        var c = b; c.X = b.X + k * sx; c.Y = b.Y + r * step;
                        Clamp(ref c, screenW, screenH, top, rise);
                        double cost = Math.Abs(c.X - b.X) + (r >= 0 ? r : -1.3 * r) * step;
                        if (cost < bestCost && FreeOf(c, avoid, 0) && Close(c)) { bestCost = cost; found = c; }
                    }
                if (found.HasValue) return found.Value;
            }
            if (near && !Close(b)) b.X = ax;   // clamped away from its anchor at the screen edge: back over it
            return b;
        }

        // The battle's number placement (Vfx.Number): near its unit (Place near), off every bar for its whole rise (each bar
        // blocks the band under it that a rising number would cross); where no such spot is near, a number that does not
        // rise (it fades in place) off the bars themselves. bars: the bars in pixels, y up. riseUsed: the rise to animate.
        public static NumBox PlaceBattle(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                         double top, double rise, double rnd, IList<NumBox> bars, out double riseUsed)
            => PlaceBattle(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, bars, out riseUsed, out _);
        // scale: when no spot near the unit is clear of the bars at full size, the number is drawn smaller (ShrinkSteps) so it
        // still fits between them (candidate 3: a number landed on a bar at 21:9, where the units and the gaps are small).
        public static readonly double[] ShrinkSteps = { 1.0, 0.8, 0.65 };
        public static NumBox PlaceBattle(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                         double top, double rise, double rnd, IList<NumBox> bars, out double riseUsed, out double scale)
            => PlaceBattle(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, bars, out riseUsed, out scale, out _);

        // show: false when the number has no spot off the bars anywhere near its unit; the caller then does not draw it.
        // Bars (and the intent chips inside them) are hard obstacles: the returned box, with its whole rise, is never on one
        // (stage 15 layout gate, run 47433832882: the shrink fallback still let a number touch a bar at 21:9 and 4:3 in one
        // build and not the next, because when every shrunk spot was taken it returned the full-size spot ON the bar).
        // Tried in order, the first clear spot wins: each size near the unit off the bars and the other numbers; each size off
        // the bars only (numbers may touch: a number on a number is still readable, one on a bar hides the bar); the smallest
        // size just above the bar row over its unit, if that is still the unit's (not an Orphan); otherwise none.
        public static NumBox PlaceBattle(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                         double top, double rise, double rnd, IList<NumBox> bars, out double riseUsed, out double scale, out bool show)
            => Settle(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, bars, ShrinkSteps, out riseUsed, out scale, out show);

        // bodies: the units' bodies on screen (battle scenes review E6: in busy moments "CRIT 1,410" landed on the hero who was
        // hit, 07-6, 11-6, 12-6). Soft obstacles: the number first looks for its usual spot near its unit, at full size, clear of
        // the bars AND the bodies for its whole rise (the nearest clear spot, usually above the heads); only when there is none
        // does it fall back to the bars-only placement above (a number on a body still beats none, or one on a bar).
        public static NumBox PlaceBattle(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                                         double top, double rise, double rnd, IList<NumBox> bars, IList<NumBox> bodies,
                                         out double riseUsed, out double scale, out bool show)
        {
            if (bodies != null && bodies.Count > 0)
            {
                var both = new List<NumBox>((bars?.Count ?? 0) + bodies.Count);
                if (bars != null) both.AddRange(bars);
                both.AddRange(bodies);
                // Round 4/5 (09-fx-numbers-busy-staged: "CRIT 1,636 WEAK" across two bodies; 12-6: "944" on the bear): the
                // slot just above the bars and heads in its column first, then stacked rows above it (a busy moment fills the
                // first), each at full size and then smaller; then the nearest clear spot near the unit; then the bars-only
                // placement, the only one that may touch a body (the last resort). The box is the whole line, number and tag.
                var up0 = AboveRow(ax, ay, w, h, screenW, screenH, top, both);
                if (up0.HasValue)
                    foreach (var k in ShrinkSteps)
                    {
                        var up = k == 1 ? up0 : AboveRow(ax, ay, w * k, h * k, screenW, screenH, top, both);
                        if (!up.HasValue) continue;
                        for (int row = 0; row < AboveRows; row++)
                        {
                            var c = new NumBox(up.Value.X, up.Value.Y + row * h * k * (1 + Pad), w * k, h * k);
                            if (!ClearAbove(c, rise * k, ax, ay, live, both, screenW, screenH, top)) continue;
                            riseUsed = rise * k; scale = k; show = true; LastSlot = (row == 0 ? "above" : "stack" + row) + (k < 1 ? "-small" : "");
                            return c;
                        }
                    }
                var b = PlaceOne(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, both, out riseUsed, out bool clear);
                if (clear && FreeOf(b, live, h)) { scale = 1; show = true; LastSlot = "near"; return b; }
                LastSlot = "on-body";
            }
            else LastSlot = "plain";
            return Settle(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, bars, ShrinkSteps, out riseUsed, out scale, out show);
        }

        // The above-the-bars slot (bodies placement): up to AboveRows rows stacked over it are tried before any spot beside a body.
        public const int AboveRows = 4;
        // Which slot the last bodies placement took (above, stackN, -small, near, on-body, plain): the real build logs it (SBNUM).
        [ThreadStatic] public static string LastSlot;
        static bool ClearAbove(NumBox c, double rise, double ax, double ay, IList<NumBox> live, IList<NumBox> both, double screenW, double screenH, double top)
        {
            if (c.Y + rise + c.H / 2 > screenH - top || c.X - c.W / 2 < Margin || c.X + c.W / 2 > screenW - Margin) return false;
            var sw = Swept(c, rise);
            return FreeOf(sw, both, 0) && FreeOf(sw, live, c.H) && !Orphan(c, ax, ay, c.H, PlacingUnitPx) && !Orphan(new NumBox(c.X, c.Y + rise, c.W, c.H), ax, ay, c.H, PlacingUnitPx);
        }
        static readonly double[] FullSize = { 1.0 };
        static NumBox Settle(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                             double top, double rise, double rnd, IList<NumBox> bars, double[] steps, out double riseUsed, out double scale, out bool show)
        {
            show = true;
            foreach (var pass in new[] { live, null })
            {
                if (pass == null && (live == null || live.Count == 0)) break;   // the same as the first pass
                foreach (var k in steps)
                {
                    var b = PlaceOne(ax, ay, w * k, h * k, pass, screenW, screenH, top, rise * k, rnd, bars, out riseUsed, out bool clear);
                    if (clear) { scale = k; return b; }
                }
            }
            double s = steps[steps.Length - 1];
            scale = s; riseUsed = 0;
            var above = AboveRow(ax, ay, w * s, h * s, screenW, screenH, top, bars);
            if (above.HasValue && FreeOf(above.Value, bars, 0) && !Orphan(above.Value, ax, ay, h * s, PlacingUnitPx)) return above.Value;
            show = false;
            return new NumBox(ax, ay + AboveTag * h * s, w * s, h * s);
        }

        // Just above the highest bar over the number's column (its width round the anchor), clamped on screen; null when the
        // clamp pushes it back down (no room under the HUD).
        static NumBox? AboveRow(double ax, double ay, double w, double h, double screenW, double screenH, double top, IList<NumBox> bars)
        {
            double y = ay + AboveTag * h;
            if (bars != null)
                foreach (var p in bars)
                    if (Math.Abs(p.X - ax) * 2 < p.W + w + GapX * h * 2 && p.Y + p.H / 2 + h / 2 + Pad * h > y && p.Y - p.H / 2 < y + h / 2)
                        y = p.Y + p.H / 2 + h / 2 + Pad * h;
            // A bar stacked on the one just cleared: keep climbing until the column is clear.
            for (int guard = 0; guard < 8 && bars != null; guard++)
            {
                bool moved = false;
                foreach (var p in bars)
                    if (Math.Abs(p.X - ax) * 2 < p.W + w + GapX * h * 2 && Math.Abs(p.Y - y) * 2 < p.H + h + Pad * h)
                    { y = p.Y + p.H / 2 + h / 2 + Pad * h; moved = true; }
                if (!moved) break;
            }
            var b = new NumBox(ax, y, w, h);
            Clamp(ref b, screenW, screenH, top, 0);
            return Math.Abs(b.Y - y) > 0.5 ? (NumBox?)null : b;
        }

        // A number already on screen whose bar has moved under it (the camera backs off at a battle's start, a bar finds new
        // room when a model loads, so the gate's count depended on timing): placed again near its (re-projected) anchor at its
        // drawn size, for what is left of its rise. box/rise: its start box and total rise (drawn at box.Y + rise * k);
        // k: its age, 0..1. Returns false when no spot is left and it should go.
        public static bool Reflow(ref NumBox box, ref double rise, double k, double ax, double ay, IList<NumBox> live,
                                  double screenW, double screenH, double top, IList<NumBox> bars)
        {
            k = Math.Max(0, Math.Min(1, k));
            double left = rise * (1 - k);
            var now = new NumBox(box.X, box.Y + rise * k, box.W, box.H);
            if (FreeOf(new NumBox(now.X, now.Y + left / 2, now.W, now.H + left), bars, 0)) return true;
            var b = Settle(ax, ay, box.W, box.H, live, screenW, screenH, top, left, 0, bars, FullSize, out double r, out _, out bool show);
            if (!show) return false;
            rise = k < 1 ? r / (1 - k) : 0;
            box = new NumBox(b.X, b.Y - rise * k, b.W, b.H);
            return true;
        }
        // Whether a number now at `now` with `left` still to rise touches a bar (Vfx: the per-frame check before Reflow).
        public static bool OnBars(NumBox now, double left, IList<NumBox> bars) =>
            !FreeOf(new NumBox(now.X, now.Y + left / 2, now.W, now.H + left), bars, 0);
        static NumBox PlaceOne(double ax, double ay, double w, double h, IList<NumBox> live, double screenW, double screenH,
                               double top, double rise, double rnd, IList<NumBox> bars, out double riseUsed, out bool clear)
        {
            var swept = new List<NumBox>(bars?.Count ?? 0);
            if (bars != null) foreach (var p in bars) swept.Add(new NumBox(p.X, p.Y - rise / 2, p.W, p.H + rise));
            var b = Place(ax, ay, w, h, live, screenW, screenH, top, rise, rnd, swept, true);
            riseUsed = rise; clear = true;
            if (FreeOf(b, swept, 0) && !Orphan(b, ax, ay, h, PlacingUnitPx)) return b;
            var still = Place(ax, ay, w, h, live, screenW, screenH, top, 0, rnd, bars, true);
            if (FreeOf(still, bars, 0) && !Orphan(still, ax, ay, h, PlacingUnitPx)) { riseUsed = 0; return still; }
            clear = false;
            return b;
        }

        // A number far from the unit it belongs to ("Turn Meter -15%" over nobody, owner's 2 Dec screenshots): its box
        // (now, while rising: Y includes the rise so far) is more than NearX heights sideways from the anchor, or above the
        // band from its start to NearUp rows plus its rise, or more than NearDown rows below its start. Pixels, y up.
        // unitPx: the unit's height on screen (0 = unknown). A number more than UnitUp unit heights above its anchor is an
        // orphan whatever its size, so one much bigger than its unit (portrait, small units) can't climb into the scenery and
        // still count as near (stage 16 QA: "475" and "CRIT 1,002" floated above the foe group at 20:9 portrait, orphans=0).
        public static bool Orphan(NumBox now, double ax, double ay, double h, double unitPx = 0)
        {
            double step = h * (1 + Pad), slack = 0.5 * h;
            double dx = Math.Abs(now.X - ax) - now.W / 2, dy = now.Y - (ay + AboveTag * h);
            if (unitPx > 0 && now.Y - ay > UnitUp * unitPx) return true;   // more than UnitUp unit heights above its anchor
            return dx > NearX * h + slack || dy > NearUp * step + Rise * h + slack || dy < -NearDown * step - slack;
        }
        // A number's text is at most UnitShare of its unit's screen height (landscape already draws about 0.25). Placed near
        // at that size, its third row with its whole rise ends 1.97 unit heights above its anchor, so UnitUp (2.05) never
        // flags a number placed by the rules; the oversized portrait numbers reached 2.1 and more.
        public const double UnitShare = 0.27, UnitUp = 2.05;
        // The screen height of the unit whose number is being placed (Vfx sets it around each PlaceBattle / Reflow; 0 = unknown).
        // The placer's own orphan checks use it, so the fallback just above the bar row can't put a number where the count then
        // finds an orphan (stage 16 candidate 47550278111: orphans=1 at 1080x1920 and 1080x2400, bars stacked high in portrait).
        [ThreadStatic] public static double PlacingUnitPx;

        // Status words get their own slot WordRows rows above the numbers' start (owner, build 715 review: "2 debuffs cleansed"
        // sat across "+3,612" and "+2,676"), and each kind keeps off the other's whole remaining rise (Swept).
        public const int WordRows = 2;
        public static double WordLift(double h) => WordRows * h * (1 + Pad);
        // A box with "left" still to rise, as the band it will sweep.
        public static NumBox Swept(NumBox now, double left) => new NumBox(now.X, now.Y + left / 2, now.W, now.H + left);

        // Status words ("Turn Meter +25%", "Stun") as opposed to numbers: the same word on several units in one instant is
        // drawn once, over the group (Vfx.Number). Damage, heals and CRIT lines are never merged.
        public const double MergeWindow = 0.3;   // seconds
        public static bool IsWord(string text, string tag)
        {
            if (!string.IsNullOrEmpty(tag) || string.IsNullOrEmpty(text) || text.StartsWith("CRIT") || text.StartsWith("+")) return false;
            int letters = 0; foreach (char ch in text) if (char.IsLetter(ch)) letters++;
            return letters >= 3;
        }
        // Heal numbers are drawn at this fraction of a damage number's size (owner, mockup round 4).
        public const double HealSize = 0.65;
        // The farthest a number moves sideways from its start: about its own width plus two of its heights.
        public static double MaxDrift(double w, double h) => w + 2 * h;

        static bool FreeOf(NumBox b, IList<NumBox> boxes, double h)
        {
            if (boxes == null) return true;
            foreach (var o in boxes) if (b.Overlaps(o, GapX * h, Pad * h * 0.5)) return false;   // a full GapX of clear space sideways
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
    // Step 138 (owner's S26+ shots of build 299, UI_LAYOUT.md rule 6): a plate's box is its whole FOOTPRINT, the intent
    // chip above it, the name and bars, and the status-icon row under it (Footprint below), so one plate's icons can no
    // longer land on the next plate's level badge or name ("M1wenna", Azura's "40"). And a plate takes the NEAREST free
    // spot (sideways is cheaper than up, up cheaper than down), at most MaxUp rows from its unit: the old rule tried
    // eight rows straight up before anything else, which carried Azura's plate up among the enemy plates.
    public static class PlateLayout
    {
        public const float Step = 14, Side = 8;
        public const int MaxUp = 7, MaxSide = 30, MaxDown = 6;   // in Steps / Sides: 98 units up, 240 sideways, 84 down
        public const float UpCost = 1.6f, DownCost = 1.8f;       // per unit moved, against 1 per unit sideways

        // The footprint of a plate whose name-and-bars block is (x, y, w, h): the intent chip (chipW x chipH, hung from
        // the plate's left edge; 0 for allies) above, the status row (iconH, 0 without effects; iconW wide, centred when
        // centreIcons) under it.
        public static PlateBox Footprint(float x, float y, float w, float h, float chipW, float chipH, float iconW, float iconH, bool centreIcons, float iconGap = 5)
        {
            float x0 = x, x1 = Math.Max(x + w, x + chipW);
            if (iconH > 0)
            {
                float ix = centreIcons ? x + w / 2 - iconW / 2 : x;
                x0 = Math.Min(x0, ix); x1 = Math.Max(x1, ix + iconW);
            }
            float top = y - chipH, bottom = y + h + (iconH > 0 ? iconGap + iconH : 0);
            return new PlateBox(x0, top, x1 - x0, bottom - top);
        }

        // Width of a status-icon row (Client/StatusIcons.Row): icons of `size` with a gap for the turns badge, plus
        // room for "x3" on each stacked one.
        public static float IconRowWidth(int icons, int stacked, float size)
        {
            if (icons <= 0) return 0;
            float bsz = Math.Max(12, size * 0.62f), gap = 2 + bsz * 0.35f;
            return icons * size + (icons - 1) * gap + stacked * size * 1.3f;
        }

        // plates: in drawing order; each is moved in place. floor: the smallest Y a plate may have; maxY: the largest
        // bottom (the banner and skill bar).
        // gap: the least space between two frames (UI_STANDARD.md 3: 8 dp between touch targets; the client passes Ui.Dp(8)).
        public static void Resolve(List<PlateBox> plates, float floor, float minX, float maxX, float maxY = float.MaxValue, float gap = 0)
        {
            var order = new List<int>(plates.Count);
            for (int i = 0; i < plates.Count; i++) order.Add(i);
            // Highest on screen first: the far row, pinned under the HUD with the least room, keeps its spot; the near row has
            // room below and moves down or sideways toward its own bodies. Lowest-first sent a blocked near-row plate UP into
            // the far row (Azura among the enemy plates, step 138).
            order.Sort((a, b) => plates[a].Y != plates[b].Y ? plates[a].Y.CompareTo(plates[b].Y) : a.CompareTo(b));
            var placed = new List<PlateBox>(plates.Count);
            foreach (int i in order)
            {
                var p = plates[i];
                p.Y = Math.Max(floor, Math.Min(p.Y, maxY - p.H));
                p.X = Math.Max(minX, Math.Min(maxX - p.W, p.X));   // on screen first
                var best = Find(p, placed, floor, minX, maxX, maxY, gap);
                placed.Add(best); plates[i] = best;
            }
        }

        // Every (dx, dy) move in Steps/Sides, cheapest first: the first free one wins (usually the first, no move).
        static readonly (int dx, int dy)[] Moves = BuildMoves();
        static (int, int)[] BuildMoves()
        {
            var m = new List<(int dx, int dy, double cost)>();
            for (int dy = -MaxUp; dy <= MaxDown; dy++)
                for (int dx = -MaxSide; dx <= MaxSide; dx++)
                    m.Add((dx, dy, Math.Abs(dx) * Side + (dy < 0 ? -dy * Step * UpCost : dy * Step * DownCost)));
            m.Sort((a, b) => a.cost != b.cost ? a.cost.CompareTo(b.cost) : a.dy != b.dy ? a.dy.CompareTo(b.dy) : a.dx.CompareTo(b.dx));
            var r = new (int, int)[m.Count];
            for (int i = 0; i < m.Count; i++) r[i] = (m[i].dx, m[i].dy);
            return r;
        }

        static PlateBox Find(PlateBox p, List<PlateBox> placed, float floor, float minX, float maxX, float maxY, float gap)
        {
            PlateBox best = p; double bestOverlap = double.MaxValue;
            foreach (var (dx, dy) in Moves)
            {
                var c = p; c.Y = p.Y + dy * Step; c.X = p.X + dx * Side;
                // A step past the screen edge lands ON the edge (so a plate can sit flush against it), once per direction.
                if (c.X < minX && dx < 0 && p.X + (dx + 1) * Side > minX) c.X = minX;
                if (c.X + c.W > maxX && dx > 0 && p.X + (dx - 1) * Side + c.W < maxX) c.X = maxX - c.W;
                if (c.Y < floor - 0.01f || c.Y + c.H > maxY + 0.01f || c.X < minX - 0.01f || c.X + c.W > maxX + 0.01f) continue;
                var cg = new PlateBox(c.X - gap, c.Y - gap, c.W + 2 * gap, c.H + 2 * gap);   // clear of every neighbour by gap
                double ov = 0; foreach (var o in placed) ov += OverlapArea(cg, o);
                if (ov <= 0) return c;
                // Nowhere free: the spot with the least overlap (the nearest such spot, as moves come cheapest first).
                if (ov < bestOverlap - 0.5) { bestOverlap = ov; best = c; }
            }
            return best;
        }

        public static double OverlapArea(PlateBox a, PlateBox b)
        {
            double w = Math.Min(a.X + a.W, b.X + b.W) - Math.Max(a.X, b.X), h = Math.Min(a.Y + a.H, b.Y + b.H) - Math.Max(a.Y, b.Y);
            return w > 0 && h > 0 ? w * h : 0;
        }

        // The smallest gap between any two boxes (negative when two overlap): the spacing check.
        public static float MinGap(IList<PlateBox> plates)
        {
            float g = float.MaxValue;
            for (int i = 0; i < plates.Count; i++)
                for (int j = i + 1; j < plates.Count; j++)
                {
                    var a = plates[i]; var b = plates[j];
                    float dx = Math.Max(b.X - (a.X + a.W), a.X - (b.X + b.W)), dy = Math.Max(b.Y - (a.Y + a.H), a.Y - (b.Y + b.H));
                    g = Math.Min(g, Math.Max(dx, dy));
                }
            return g;
        }
        public static int Overlapping(IList<PlateBox> plates)
        {
            int n = 0;
            for (int i = 0; i < plates.Count; i++) for (int j = i + 1; j < plates.Count; j++) if (plates[i].Overlaps(plates[j])) n++;
            return n;
        }
    }
}
