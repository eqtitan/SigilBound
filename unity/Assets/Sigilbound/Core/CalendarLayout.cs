// Layout of the login calendar and Renown screens (RETENTION.md section 6.2 and 6.4, UI_LAYOUT.md, UI_STANDARD.md),
// pure arithmetic so Tests~ checks it at every shape in DisplayShapes.Matrix. Landscape: the 30-cell page as 6 x 5
// with the next milestone hero and the Claim button in a panel beside it; portrait: 5 x 6 with the panel below.
// Cells never go under MinCellW x MinCellH; when the screen is too short the page scrolls (ContentH > the area).
// The Renown strip is one row of reward cards, scrolled sideways to the next reward.
using System;

namespace Sigilbound.Core
{
    public sealed class CalendarBoxes
    {
        public Box Header, Grid, Panel, Claim; public Box[] Cells = new Box[Calendar.PageDays];
        public int Cols, Rows; public bool Side; public float ContentH;
    }

    public sealed class RenownBoxes
    {
        public Box Header, Badge, Bar, Strip; public float CardW, CardH, Gap; public float ContentH;
        public Box Card(int i, float scroll) => new Box(Strip.X + i * (CardW + Gap) - scroll, Strip.Y, CardW, CardH);
        // The page that shows card i in the middle (or as near as the ends allow), always starting on a whole card.
        public float ScrollFor(int i, int count) => Math.Max(0, Math.Min(count - (int)CalendarLayout.Visible, i - 1)) * (CardW + Gap);
    }

    public static class CalendarLayout
    {
        // PanelGap: the painted card frame of the hero panel reaches past its box (run 46810313185 shots: it covered the last row).
        public const float MinCellW = 56, MinCellH = 52, Gap = 6, PanelGap = 16, PanelMinW = 150, PanelH = 120, PanelHPortrait = 92;

        // area: the screen's content rect (below the top bar, above the nav), in layout units; tap: Ui.Tap (48 dp).
        public static CalendarBoxes Calendar(Box area, bool landscape, float tap, float pad = 12)
        {
            var b = new CalendarBoxes();
            float t = Math.Max(48, tap), x0 = area.X + pad, w = area.W - pad * 2, y = area.Y + 8;
            b.Header = new Box(x0, y, w, t); y += t + 8;
            float top = y, availH = area.YMax - 8 - top;
            if (landscape)
            {
                b.Side = true; b.Cols = 6; b.Rows = 5;
                float panelW = Math.Max(PanelMinW, Math.Min(260, w * 0.26f));
                float gridW = w - panelW - PanelGap;
                float cw = (gridW - Gap * (b.Cols - 1)) / b.Cols;
                float ch = Math.Max(MinCellH, Math.Min(cw * 0.95f, (availH - Gap * (b.Rows - 1)) / b.Rows));
                cw = Math.Max(MinCellW, Math.Min(cw, ch * 1.6f));
                float gw = cw * b.Cols + Gap * (b.Cols - 1), gh = ch * b.Rows + Gap * (b.Rows - 1);
                float gx = x0 + (w - panelW - PanelGap - gw) / 2;
                b.Grid = new Box(gx, top, gw, gh);
                float px = gx + gw + PanelGap, ph = Math.Max(PanelH + t + 12, gh);
                b.Panel = new Box(px, top, Math.Min(panelW, x0 + w - px), ph - t - 8);
                b.Claim = new Box(px, top + ph - t, b.Panel.W, t);
                b.ContentH = Math.Max(gh, ph) + (top - area.Y) + 8;
            }
            else
            {
                b.Cols = 5; b.Rows = 6;
                float cw = (w - Gap * (b.Cols - 1)) / b.Cols;
                float fixedH = PanelGap + PanelHPortrait + 8 + t + 8;
                float ch = Math.Max(MinCellH, Math.Min(cw * 0.95f, (availH - fixedH - Gap * (b.Rows - 1)) / b.Rows));
                float gh = ch * b.Rows + Gap * (b.Rows - 1);
                b.Grid = new Box(x0, top, w, gh);
                b.Panel = new Box(x0, top + gh + PanelGap, w, PanelHPortrait);
                b.Claim = new Box(x0, b.Panel.YMax + 8, w, t);
                b.ContentH = b.Claim.YMax + 8 - area.Y;
            }
            float cellW = (b.Grid.W - Gap * (b.Cols - 1)) / b.Cols, cellH = (b.Grid.H - Gap * (b.Rows - 1)) / b.Rows;
            for (int i = 0; i < b.Cells.Length; i++)
            {
                int c = i % b.Cols, r = i / b.Cols;
                b.Cells[i] = new Box(b.Grid.X + c * (cellW + Gap), b.Grid.Y + r * (cellH + Gap), cellW, cellH);
            }
            return b;
        }

        public const float CardMinW = 100, CardH = 132, Visible = 3;
        public static RenownBoxes Renown(Box area, float tap, float pad = 12)
        {
            var b = new RenownBoxes();
            float t = Math.Max(48, tap), x0 = area.X + pad, w = area.W - pad * 2, y = area.Y + 8;
            b.Header = new Box(x0, y, w, t); y += t + 10;
            b.Badge = new Box(x0, y, w, 44); y += 44 + 4;
            b.Bar = new Box(x0, y, w, 10); y += 10 + 16;
            b.Gap = 8;
            b.CardH = Math.Max(CardH, t + 84);
            // Exactly three whole cards across (no card cut at the strip's edges: run 46810313185 shots); paging moves by three.
            b.CardW = Math.Max(CardMinW, (w - b.Gap * (Visible - 1)) / Visible);
            b.Strip = new Box(x0, y, w, b.CardH);
            b.ContentH = b.Strip.YMax + 12 - area.Y;
            return b;
        }
    }
}
