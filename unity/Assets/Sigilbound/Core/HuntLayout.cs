// Layout of the Hunt screen (RETENTION.md section 6.3; UI_STANDARD.md), pure arithmetic so Tests~ checks it at every shape in
// DisplayShapes.Matrix. The screen is the 390-unit menu column in every orientation and scrolls: header, the featured hero's
// banner, the three dates in plain words, the action row, the 7-cell Muster strip, the Trail points bar, the 12 track steps,
// the 7 objectives with today's points against their caps, and the late-player rules.
using System;

namespace Sigilbound.Core
{
    public sealed class HuntBoxes
    {
        public Box Header, Banner, Portrait, Dates, Action, MusterLabel, TrailLabel, Bar, ObjLabel, Rules;
        public Box[] Muster = new Box[Hunts.LoginsNeeded];
        public Box[] Track = new Box[Hunts.Track.Length];
        public Box[] Objectives = new Box[Hunts.Objectives.Length];
        public float ContentH;
    }

    public static class HuntLayout
    {
        public const float Gap = 6, BannerH = 104, DatesH = 44, LabelH = 24, CellMinW = 44, CellH = 76, BarH = 28, TrackH = 48, ObjH = 44, RulesH = 96;

        // area: the screen's content rect in layout units (the menu column); tap: Ui.Tap (48 dp).
        public static HuntBoxes Screen(Box area, float tap, float pad = 12)
        {
            var b = new HuntBoxes();
            float t = Math.Max(48, tap), x = area.X + pad, w = area.W - pad * 2, y = area.Y + 8;
            b.Header = new Box(x, y, w, t); y += t + 10;
            b.Banner = new Box(x, y, w, BannerH);
            float ph = BannerH - 16;
            b.Portrait = new Box(x + 8, y + 8, ph * 0.75f, ph); y += BannerH + Gap;
            b.Dates = new Box(x, y, w, DatesH); y += DatesH + Gap;
            b.Action = new Box(x, y, w, t); y += t + 12;
            b.MusterLabel = new Box(x, y, w, LabelH); y += LabelH + 4;
            float cw = (w - Gap * (Hunts.LoginsNeeded - 1)) / Hunts.LoginsNeeded;
            for (int i = 0; i < Hunts.LoginsNeeded; i++) b.Muster[i] = new Box(x + i * (cw + Gap), y, cw, CellH);
            y += CellH + 14;
            b.TrailLabel = new Box(x, y, w, LabelH); y += LabelH + 4;
            b.Bar = new Box(x, y, w, BarH); y += BarH + 8;
            for (int i = 0; i < b.Track.Length; i++) { b.Track[i] = new Box(x, y, w, TrackH); y += TrackH + 4; }
            y += 10;
            b.ObjLabel = new Box(x, y, w, LabelH); y += LabelH + 4;
            for (int i = 0; i < b.Objectives.Length; i++) { b.Objectives[i] = new Box(x, y, w, ObjH); y += ObjH + 4; }
            y += 10;
            b.Rules = new Box(x, y, w, RulesH); y += RulesH + 12;
            b.ContentH = y - area.Y;
            return b;
        }

        // A track row: the points on the left, the reward in the middle, the state ("Earned" / "Locked") on the right.
        public static (Box pts, Box reward, Box state) TrackRow(Box r)
        {
            float pw = 64, sw = 84;
            return (new Box(r.X + 10, r.Y, pw, r.H), new Box(r.X + 10 + pw, r.Y, r.W - 20 - pw - sw, r.H), new Box(r.XMax - 10 - sw, r.Y, sw, r.H));
        }
        // An objective row: the text on the left (two lines at most), "12 / 40 today" on the right.
        public static (Box text, Box count) ObjectiveRow(Box r)
        {
            float cw = 104;
            return (new Box(r.X + 10, r.Y, r.W - 24 - cw, r.H), new Box(r.XMax - 10 - cw, r.Y, cw, r.H));
        }
    }
}
