// Layout of the login calendar and Renown screens (RETENTION.md section 6.2 and 6.4, UI_LAYOUT.md, UI_STANDARD.md),
// pure arithmetic so Tests~ checks it at every shape in DisplayShapes.Matrix. Landscape: the 30-cell page as 6 x 5
// with the next milestone hero and the Claim button in a panel beside it; portrait: 5 x 6 with the panel below.
// Cells never go under MinCellW x MinCellH; when the screen is too short the page scrolls (ContentH > the area).
// The Renown strip is one row of reward cards, scrolled sideways to the next reward.
using System;
using System.Collections.Generic;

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
        // PanelMinW 180: the 4:3 tablet in landscape (640 units) gave the panel 160, a 74-unit text column that cut the
        // hero's name, the rarity line and "Then Seraphine on day 60" (L375); at 180 the column is 94 and day cells 65.
        public const float MinCellW = 56, MinCellH = 52, Gap = 6, PanelGap = 16, PanelMinW = 180, PanelH = 120, PanelHPortrait = 92;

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

        // ---------- the milestone hero panel's lines (CalendarScreens.CalendarPanel draws exactly this; L368, L373, L375) ----------
        // Every line is decided before anything is drawn: the required lines (the "Day N hero" head, the name, the rarity line
        // and, on a tall panel, "Then <next hero> on day N") each fit their width at the floor size or wrap onto rows of their
        // own; the portrait takes the height left (never more than it had before, never under PortraitMin); the rule ("not a
        // streak") and then the Ultimate are added only while the portrait keeps PortraitMin (drawn in the usual order). A
        // required row that still has no room is counted in Dropped (the matrix tour logs SBCALPANEL and fails on it).
        public const float PortraitMin = 48, PanelRowH = 18, PanelTallH = 140;
        public enum PanelLine { Head, Name, Rarity, Ultimate, Rule, Then }
        public struct PanelRow { public string Text; public int Size; public bool Bold; public PanelLine Kind; public float Advance; }
        public sealed class PanelContent
        {
            public int Day; public string When, Name, ShortName, Ultimate, AfterName; public int AfterDay;
            public string[] Rarity;   // rarity, element, role
        }
        public sealed class PanelPlan
        {
            public bool Tall; public float TextW, Portrait; public int Dropped;
            public List<PanelRow> Rows = new List<PanelRow>();
        }
        public static readonly string[] RuleWordings = { "Days logged in count, not a streak.", "Days logged in, not a streak.", "Logins, not a streak.", "Not a streak." };

        // innerW x innerH: the panel's content rect (Ui.CardContent of the card inside its frame reach). measure(text, size, bold):
        // one line's width at the size the fit rule may shrink it to (Ui.FloorWidth; Tests~ uses ApproxWidth + 15%).
        public static PanelPlan Panel(float innerW, float innerH, PanelContent c, Func<string, int, bool, double> measure)
        {
            var p = new PanelPlan { Tall = innerH >= PanelTallH };
            float ph = p.Tall ? Math.Max(72, Math.Min(150, innerH - 190)) : Math.Min(64, innerH - 8);
            if (p.Tall && ph * 0.75f > innerW - 16) ph = (innerW - 16) / 0.75f;
            p.TextW = p.Tall ? innerW - 8 : innerW - ph * 0.75f - 18;
            float tw = p.TextW;
            bool Fits(string t, int px, bool bold) => measure(t, px, bold) <= tw + 0.5;
            PanelRow Row(string t, int px, bool bold, PanelLine k, float adv = 19) => new PanelRow { Text = t, Size = px, Bold = bold, Kind = k, Advance = adv };
            string First(int px, params string[] o) { foreach (var x in o) if (Fits(x, px, false)) return x; return null; }
            // Rows of text broken at its separators (" · " for the rarity line, spaces otherwise), never inside a word.
            List<string> Wrap(string[] parts, string sep, int px, bool bold)
            {
                var rows = new List<string>(); string cur = "";
                foreach (var w in parts)
                {
                    string next = cur.Length == 0 ? w : cur + sep + w;
                    if (cur.Length > 0 && !Fits(next, px, bold)) { rows.Add(cur); cur = w; } else cur = next;
                }
                if (cur.Length > 0) rows.Add(cur);
                return rows;
            }

            var head = new List<PanelRow>();
            string one = $"Day {c.Day} hero · {c.When}";
            if (Fits(one, 12, true)) head.Add(Row(one, 12, true, PanelLine.Head));
            else { head.Add(Row($"Day {c.Day} hero", 12, true, PanelLine.Head, 17)); head.Add(Row(c.When, 12, true, PanelLine.Head)); }
            var name = new List<PanelRow> { Row(Fits(c.Name, 14, true) ? c.Name : c.ShortName, 14, true, PanelLine.Name) };
            var rarity = new List<PanelRow>();
            foreach (var r in Wrap(c.Rarity, " · ", 12, false)) rarity.Add(Row(r, 12, false, PanelLine.Rarity));
            var ult = new List<PanelRow>();
            if (p.Tall && !string.IsNullOrEmpty(c.Ultimate) && Fits(c.Ultimate, 12, false)) ult.Add(Row(First(12, $"Ultimate: {c.Ultimate}", c.Ultimate), 12, false, PanelLine.Ultimate));
            var rule = new List<PanelRow>();
            string ruleText = First(12, RuleWordings);
            if (ruleText != null) rule.Add(Row(ruleText, 12, false, PanelLine.Rule, 20));
            else { foreach (var r in Wrap(RuleWordings[RuleWordings.Length - 1].Split(' '), " ", 12, false)) rule.Add(Row(r, 12, false, PanelLine.Rule)); rule[rule.Count - 1] = Row(rule[rule.Count - 1].Text, 12, false, PanelLine.Rule, 20); }
            var then = new List<PanelRow>();
            if (p.Tall && c.AfterName != null)
            {
                string t = First(12, $"Then {c.AfterName} on day {c.AfterDay}", $"Then {c.AfterName}, day {c.AfterDay}", $"Day {c.AfterDay}: {c.AfterName}");
                if (t != null) then.Add(Row(t, 12, false, PanelLine.Then));
                else foreach (var r in Wrap($"Then {c.AfterName} on day {c.AfterDay}".Split(' '), " ", 12, false)) then.Add(Row(r, 12, false, PanelLine.Then));
            }

            // The rows' height: every advance but the last, then one row box.
            float Need(List<PanelRow> rows) { float h = 0; for (int i = 0; i < rows.Count - 1; i++) h += rows[i].Advance; return rows.Count > 0 ? h + PanelRowH : 0; }
            List<PanelRow> Join(bool withUlt, bool withRule)
            {
                var all = new List<PanelRow>(head); all.AddRange(name); all.AddRange(rarity);
                if (withUlt) all.AddRange(ult); if (withRule) all.AddRange(rule); all.AddRange(then);
                return all;
            }
            // A tall panel: the portrait sits 4 under the top and the text 6 under it. A short one: the text starts 2 under the top.
            float room = p.Tall ? innerH + 0.5f - 10 : innerH + 0.5f - 2, minPic = Math.Min(PortraitMin, ph);
            float Pic(List<PanelRow> rows) => p.Tall ? Math.Min(ph, room - Need(rows)) : (Need(rows) <= room ? ph : -1);
            var plan = Join(false, false);
            bool withUlt = false, withRule = false;
            if (rule.Count > 0 && Pic(Join(false, true)) >= minPic) withRule = true;
            if (ult.Count > 0 && Pic(Join(true, withRule)) >= minPic) withUlt = true;
            plan = Join(withUlt, withRule);
            p.Portrait = p.Tall ? Math.Max(minPic, Pic(plan)) : ph;
            float textRoom = p.Tall ? room - p.Portrait : room;
            while (plan.Count > 0 && Need(plan) > textRoom) { plan.RemoveAt(plan.Count - 1); p.Dropped++; }
            p.Rows = plan;
            return p;
        }

        // A day cell's painted small-card frame (skin card_small) at a thin scale, drawn inside the cell (around = false,
        // L172), and the three bands inside it: the day number (and a milestone's state mark), the reward or the
        // milestone hero's portrait, and the foot (Claimed / Today / the hero's name).
        public const float CellFrameK = 0.07f, CellLine = 13; // about a 4.5-unit frame: room for three bands in a 52-unit cell
        public struct CellBands { public Box Inner, Top, Mid, Foot; }
        public static CellBands Cell(Box cell, UiLayout.Border9 frame)
        {
            var c = new CellBands { Inner = UiLayout.FrameInner(cell, frame, CellFrameK) };
            var i = c.Inner; float line = Math.Min(CellLine, Math.Max(11, (i.H - 18) / 2)); // the middle band keeps 14
            c.Top = new Box(i.X + 1, i.Y, i.W - 2, line);
            c.Foot = new Box(i.X + 1, i.YMax - line - 2, i.W - 2, line); // 2 clear of the bottom border (QA r2 S4-1)
            c.Mid = new Box(i.X, c.Top.YMax + 1, i.W, Math.Max(0, c.Foot.Y - c.Top.YMax - 2));
            return c;
        }
        // Reward parts (icon + amount) on one line when they fit, else one part a row; widths from measure.
        // A tight fallback before stacking: 11-unit icons, 2 between parts (the shortest portrait cells).
        public const float TightIcon = 11, TightGap = 2;
        public static Box[] RewardRows(Box mid, int parts, float[] textW, ref float icon, ref float gap, out bool twoRows)
        {
            float wide = 0; for (int i = 0; i < parts; i++) wide += icon + 2 + textW[i] + (i > 0 ? gap : 0);
            if (wide > mid.W && !(parts > 1 && mid.H >= parts * Math.Min(icon, 12))) { icon = Math.Min(icon, TightIcon); gap = Math.Min(gap, TightGap); }
            float one = 0; for (int i = 0; i < parts; i++) one += icon + 2 + textW[i] + (i > 0 ? gap : 0);
            twoRows = one > mid.W && parts > 1 && mid.H >= parts * Math.Min(icon, 12);
            var boxes = new Box[parts];
            if (!twoRows)
            {
                float x = mid.X + (mid.W - one) / 2;
                for (int i = 0; i < parts; i++) { boxes[i] = new Box(x, mid.Y, icon + 2 + textW[i], mid.H); x += boxes[i].W + gap; }
            }
            else
            {
                float rh = mid.H / parts;
                for (int i = 0; i < parts; i++) { float w = icon + 2 + textW[i]; boxes[i] = new Box(mid.X + (mid.W - w) / 2, mid.Y + i * rh, w, rh); }
            }
            return boxes;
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
