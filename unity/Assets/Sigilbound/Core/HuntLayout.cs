// Layout of the Hunt screen (RETENTION.md section 6.3; UI_STANDARD.md), pure arithmetic so Tests~ checks it at every shape in
// DisplayShapes.Matrix. Wide is the landscape page; Screen is the column of a tall PC window and scrolls: header, the featured hero's
// banner, the three dates in plain words, the action row, the 7-cell Muster strip, the Trail points bar, the 12 track steps,
// the 7 objectives with today's points against their caps, and the late-player rules.
using System;

namespace Sigilbound.Core
{
    public sealed class HuntBoxes
    {
        public Box Header, Banner, Portrait, Dates, Action, MusterLabel, MusterLine, TrailLabel, TrailLine, Bar, ObjLabel, Rules;
        public Box[] Muster = new Box[Hunts.LoginsNeeded];
        public Box[] Track = new Box[Hunts.Track.Length];
        public Box[] Objectives = new Box[Hunts.Objectives.Length];
        public float ContentH, LeftH;
    }

    public static class HuntLayout
    {
        public const float Gap = 6, BannerH = 128, DatesH = 44, LabelH = 24, CellMinW = 72, CellH = 84, BarH = 28, TrackH = 58, ObjH = 58, RulesH = 104, LineH = 34;
        public const int MusterCols = 4;
        public const float FrameGutter = 14; // extra inset for the big painted frames (Ui.Card), whose ornaments reach past the box
        public const float PlateInset = 12; // text inside the dark plates behind text rows (client App.Plate)

        // area: the screen's content rect in layout units (the menu column); tap: Ui.Tap (48 dp).
        public static HuntBoxes Screen(Box area, float tap, float pad = 12)
        {
            var b = new HuntBoxes();
            float t = Math.Max(48, tap), x = area.X + pad, w = area.W - pad * 2, y = area.Y + 8;
            b.Header = new Box(x, y, w, t); y += t + 10;
            Fill(b, t, ref x, ref w, ref y, null);
            b.ContentH = y - area.Y;
            return b;
        }

        // Landscape: the hero, dates and Muster in the left pane, the Trail in the right one. Boxes are in each pane's own scroll
        // view; LeftH and ContentH are the two content heights.
        public static HuntBoxes Wide(float leftW, float rightW, float tap)
        {
            var b = new HuntBoxes(); float x = MenuLayout.PaneInset, w = leftW - 2 * x, y = 6;
            Fill(b, Math.Max(48, tap), ref x, ref w, ref y, rightW - 2 * x);
            b.ContentH = y;
            return b;
        }

        // The blocks top to bottom; with trailW the Trail starts again at the top of its own pane.
        static void Fill(HuntBoxes b, float t, ref float x, ref float w, ref float y, float? trailW)
        {
            // A narrow pane (4:3 tablet) needs another line for the same words, and three Muster cells a row.
            bool slim = w < 340; float datesH = slim ? 74 : DatesH; int cols = slim ? 3 : MusterCols;
            float g = trailW.HasValue ? 0 : FrameGutter;   // the landscape pane uses the slim frame
            b.Banner = new Box(x + g, y, w - 2 * g, BannerH); // the painted frame's corner ornaments reach past its box (reviewer: cut at the screen edge in portrait)
            float ph = BannerH - 16;
            b.Portrait = new Box(b.Banner.X + 8, y + 8, ph * 0.75f, ph); y += BannerH + Gap;
            b.Dates = new Box(x, y, w, datesH); y += datesH + Gap;
            b.Action = new Box(x, y, w, t); y += t + 12;
            b.MusterLabel = new Box(x, y, w, LabelH); y += LabelH + 2;
            b.MusterLine = new Box(x, y, w, slim ? LineH + 16 : LineH); y = b.MusterLine.YMax + 4; // the phase's story line (two lines at 12)
            // Two rows (4 + 3): each cell is a painted card whose frame takes about 9 units a side (UI_STYLE_GUIDE batch 1),
            // so seven in one row left too little room for 12-unit text (access-l10n review, PR #143).
            float cw = (w - Gap * (cols - 1)) / cols;
            for (int i = 0; i < Hunts.LoginsNeeded; i++) b.Muster[i] = new Box(x + (i % cols) * (cw + Gap), y + (i / cols) * (CellH + Gap), cw, CellH);
            int rows = (Hunts.LoginsNeeded + cols - 1) / cols;
            y += rows * CellH + (rows - 1) * Gap + 14;
            if (trailW.HasValue) { b.LeftH = y; w = trailW.Value; y = 6; slim = w < 340; }
            b.TrailLabel = new Box(x, y, w, LabelH); y += LabelH + 2;
            b.TrailLine = new Box(x, y, w, slim ? LineH + 16 : LineH); y = b.TrailLine.YMax + 4;
            b.Bar = new Box(x, y, w, BarH); y += BarH + 8;
            for (int i = 0; i < b.Track.Length; i++) { b.Track[i] = new Box(x, y, w, TrackH); y += TrackH + 4; }
            y += 10;
            b.ObjLabel = new Box(x, y, w, LabelH); y += LabelH + 4;
            for (int i = 0; i < b.Objectives.Length; i++) { b.Objectives[i] = new Box(x, y, w, ObjH); y += ObjH + 4; }
            y += 10;
            b.Rules = new Box(x, y, w, slim ? RulesH + 32 : RulesH); y = b.Rules.YMax + 12;
        }

        // A track row, laid out inside the row's painted frame (inner = Ui.CardInner): the points on the left, the reward in
        // the middle, the state ("Earned" / "Locked") on the right.
        public static (Box pts, Box reward, Box state) TrackRow(Box inner)
        {
            float pw = 56, sw = 80;
            return (new Box(inner.X + 6, inner.Y, pw, inner.H), new Box(inner.X + 6 + pw, inner.Y, inner.W - 12 - pw - sw, inner.H), new Box(inner.XMax - 6 - sw, inner.Y, sw, inner.H));
        }
        // An objective row: the text on the left (two lines at most), "12 / 40 today" on the right.
        public static (Box text, Box count) ObjectiveRow(Box inner)
        {
            float cw = 96;
            return (new Box(inner.X + 6, inner.Y, inner.W - 18 - cw, inner.H), new Box(inner.XMax - 6 - cw, inner.Y, cw, inner.H));
        }
        // The painted small-card frame's inner box (Ui.CardInner): its border at UiLayout.CardFrameK, as the client draws it.
        public static Box Inner(Box r, UiLayout.Border9 frame) => UiLayout.FrameInner(r, frame, UiLayout.CardFrameK);
    }
}
