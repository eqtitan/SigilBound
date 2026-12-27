// Full-width menu pages in landscape: Heroes and Codex card grids, Summon, the Titan, the hero page and the two-column reward
// lists. They used to be the 390-unit portrait column in the middle of a wide screen. Plain arithmetic like UiLayout, checked at
// every display shape in Tests~/MenuLayoutTests.cs; the client (MenuPages.cs) converts Box to Rect and draws.
using System;

namespace Sigilbound.Core
{
    public static class MenuLayout
    {
        public const float Pad = 16, Gap = 10;

        // ---------- card grids ----------
        // As many cards of at least minW as fit, stretched to share the width. Height follows the 3:4 portrait art.
        public readonly struct Grid
        {
            public readonly int Cols; public readonly float X, CardW, CardH, Gap;
            public Grid(int cols, float x, float w, float h, float gap) { Cols = cols; X = x; CardW = w; CardH = h; Gap = gap; }
            public Box Cell(int i, float top) => new Box(X + i % Cols * (CardW + Gap), top + i / Cols * (CardH + Gap), CardW, CardH);
            public int Rows(int n) => (n + Cols - 1) / Cols;
            public float Height(int n) => Rows(n) * (CardH + Gap);
        }
        public const float HeroCardMinW = 104, PortraitAspect = 4f / 3f;
        public static Grid Cards(float width, float minW = HeroCardMinW, float aspect = PortraitAspect, float gap = 8)
        {
            float w = width - 2 * Pad; int cols = Math.Max(1, (int)((w + gap) / (minW + gap)));
            float cw = (w - (cols - 1) * gap) / cols;
            return new Grid(cols, Pad, cw, (float)Math.Round(cw * aspect), gap);
        }
        // Only rows on screen are drawn: a 150-hero roster costs no more than one page of it.
        public static bool Visible(Box cell, float scroll, float viewH) => cell.YMax >= scroll - 4 && cell.Y <= scroll + viewH + 4;

        // The Heroes toolbar above the grid: Heroes / Codex, three sort chips, Release and Rank Up All on one row, or on two when
        // the screen is narrow (4:3 tablets).
        public struct HeroTools { public Box Tabs, Release, RankUp; public Box[] Sorts; public float Height; }
        public static HeroTools Tools(float width, float tap)
        {
            float w = width - 2 * Pad; var t = new HeroTools { Sorts = new Box[3] };
            float h = Math.Max(48, tap);
            bool two = w < 900;
            float btn = 128, sort = two ? (w - 2 * 6) / 3 : 92, tabs = two ? w - 2 * (btn + 8) : Math.Min(300, w - 2 * (btn + 8) - 3 * (sort + 6) - 16);
            t.Tabs = new Box(Pad, 8, tabs, h);
            t.RankUp = new Box(Pad + w - btn, 8 + (h - tap) / 2, btn, tap);
            t.Release = new Box(t.RankUp.X - 8 - btn, t.RankUp.Y, btn, tap);
            float sx = two ? Pad : t.Tabs.XMax + 16, sy = two ? 8 + h + 6 : t.RankUp.Y;
            for (int i = 0; i < 3; i++) t.Sorts[i] = new Box(sx + i * (sort + 6), sy, sort, tap);
            t.Height = (two ? sy + tap : 8 + h) + 8;
            return t;
        }

        // ---------- Summon ----------
        // The ribbon and its line on top, the three shard cards side by side, the essence exchange as one strip under them.
        public struct SummonRects { public Box Title, Note, Exchange; public Box[] Cards; public float ContentH; }
        public const float SummonCardMinH = 224, ExchangeH = 56;
        public static SummonRects Summon(float width, float height)
        {
            var s = new SummonRects { Cards = new Box[3] };
            float w = Math.Min(width - 2 * Pad, 1080), x = (width - w) / 2, gap = 12;
            s.Title = new Box(width / 2 - 130, 10, 260, 30);
            s.Note = new Box(x, 46, w, 20);
            float top = 72, cw = (w - 2 * gap) / 3, ch = Math.Max(SummonCardMinH, Math.Min(300, height - top - 8 - ExchangeH - 6));
            for (int i = 0; i < 3; i++) s.Cards[i] = new Box(x + i * (cw + gap), top, cw, ch);
            s.Exchange = new Box(x, top + ch + 8, w, ExchangeH);
            s.ContentH = s.Exchange.YMax + 6;
            return s;
        }
        // Inside a shard card: the big shard and its name, the rates, the pity line and the two buttons at the foot.
        public struct ShardRects { public Box Icon, Name, Owned, Rates, Pity, One, Ten; }
        public static ShardRects ShardCard(Box inner)
        {
            var s = new ShardRects(); float p = 12, w = inner.W - 2 * p, x = inner.X + p;
            s.Icon = new Box(x, inner.Y + 12, 52, 52);
            s.Name = new Box(s.Icon.XMax + 14, inner.Y + 14, x + w - s.Icon.XMax - 14, 26);
            s.Owned = new Box(s.Name.X, s.Name.YMax, s.Name.W, 20);
            float bh = 46, bw = (w - 8) / 2;
            s.One = new Box(x, inner.YMax - 6 - bh, bw, bh); s.Ten = new Box(x + bw + 8, s.One.Y, bw, bh);
            s.Rates = new Box(x, s.Icon.YMax + 8, w, 34);
            s.Pity = new Box(x, s.Rates.YMax, w, 18);
            return s;
        }

        // ---------- two panes under one header row (the Titan, the hero page) ----------
        public struct Panes { public Box Header, Left, Right; }
        // Room between a pane's edge and its cards.
        public const float PaneInset = 12;
        public static Panes Titan(Box area, float tap) => TwoPanes(area, tap, 0.44f);
        public static Panes TwoPanes(Box area, float tap, float share)
        {
            var p = new Panes { Header = new Box(area.X + Pad, area.Y + 8, area.W - 2 * Pad, tap) };
            float y = p.Header.YMax + 6, w = Math.Min(area.W, 1120), x = area.X + (area.W - w) / 2, lw = (float)Math.Round(w * share);
            p.Left = new Box(x, y, lw, area.YMax - y); p.Right = new Box(x + lw, y, w - lw, area.YMax - y);
            return p;
        }

        // Dungeons: the dungeon switch sits on the header row between the title and Power, or on its own row when the screen is
        // narrow; the dungeon's card on the left, its floors on the right.
        public struct DungeonRects { public Box Header, Power, Tabs, Left, Right; }
        public static DungeonRects Dungeon(Box area, float tap)
        {
            var p = TwoPanes(area, tap, 0.42f); var d = new DungeonRects { Left = p.Left, Right = p.Right };
            float th = Math.Max(48, tap), pw = 124; bool two = area.W < 800;
            float x = p.Header.X, w = p.Header.W;
            d.Power = new Box(x + w - pw, p.Header.Y + (tap - 24) / 2, pw, 24);
            d.Header = new Box(x, p.Header.Y, two ? w - pw - 8 : 262, tap);
            d.Tabs = two ? new Box(x, p.Header.YMax + 4, w, th) : new Box(d.Header.XMax + 10, p.Header.Y + (tap - th) / 2, d.Power.X - 10 - d.Header.XMax - 10, th);
            if (two) { d.Left = new Box(p.Left.X, d.Tabs.YMax + 6, p.Left.W, area.YMax - d.Tabs.YMax - 6); d.Right = new Box(p.Right.X, d.Left.Y, p.Right.W, d.Left.H); }
            return d;
        }

        // The hero page: the hero stands in the middle with growth and gear on the left and skills on the right; narrow screens put
        // the hero on the left and everything else in one column beside them.
        public struct HeroRects { public bool OneColumn; public Box Header, Left, Stage, Right, Buttons, Line; }
        public static HeroRects Hero(Box area, float tap)
        {
            var h = new HeroRects { OneColumn = area.W < UiLayout.NarrowW };
            float y = area.Y + 8 + tap + 4, bh = area.YMax - y;
            if (h.OneColumn)
            {
                float rw = Math.Min(360, area.W * 0.515f);
                h.Right = new Box(area.XMax - rw, area.Y, rw, area.H);
                h.Left = new Box(area.X, y, 0, 0);
                h.Stage = new Box(area.X, y, area.W - rw, bh);
                h.Header = new Box(area.X + Pad, area.Y + 8, area.W - rw - Pad - 4, tap);
            }
            else
            {
                float cw = Math.Min(370, Math.Max(310, area.W * 0.31f));
                h.Left = new Box(area.X, y, cw, bh);
                h.Right = new Box(area.XMax - cw, area.Y, cw, area.H);
                h.Stage = new Box(h.Left.XMax, area.Y, h.Right.X - h.Left.XMax, area.H);
                h.Header = new Box(area.X + Pad, area.Y + 8, h.Left.W - Pad, tap);
            }
            float bw = Math.Min(h.Stage.W - 12, 380);
            h.Buttons = new Box(h.Stage.CenterX - bw / 2, h.Stage.YMax - 6 - tap, bw, tap);
            h.Line = new Box(h.Stage.X + 6, h.Stage.Y + (h.OneColumn ? 0 : 10), h.Stage.W - 12, 22);
            return h;
        }

        // ---------- reward lists (Quests, Achievements) ----------
        // Two columns when each keeps a readable row, else one.
        public const float RewardRowMinW = 300;
        public static Box[] Columns(float width, float maxW = 1080, float gap = 12)
        {
            float w = Math.Min(width - 2 * Pad, maxW), x = (width - w) / 2;
            if ((w - gap) / 2 < RewardRowMinW) return new[] { new Box(x, 0, w, 0) };
            float cw = (w - gap) / 2;
            return new[] { new Box(x, 0, cw, 0), new Box(x + cw + gap, 0, cw, 0) };
        }

        // ---------- News ----------
        // One gold frame around two columns: release notes (the wider one) and what is coming next, a thin rule between them.
        // Portrait stacks them, notes below. Frame is the page's card; Split fills its content rect (UiLayout.FrameContent).
        public const float NewsEdge = 12, NewsGap = 36, NewsNotesMinW = 290, NewsNextMinW = 210;
        public static Box NewsFrame(Box area)
        {
            float w = Math.Min(area.W - 2 * (Pad + 4), 1120);
            return new Box(area.X + (area.W - w) / 2, area.Y + NewsEdge, w, area.H - 2 * NewsEdge);
        }
        public static (Box Notes, Box Next) NewsSplit(Box c)
        {
            if (c.W < c.H) { float nh = (float)Math.Round((c.H - NewsGap) * 0.42f); return (new Box(c.X, c.Y + nh + NewsGap, c.W, c.H - nh - NewsGap), new Box(c.X, c.Y, c.W, nh)); }
            float left = (float)Math.Round((c.W - NewsGap) * 0.58f);
            return (new Box(c.X, c.Y, left, c.H), new Box(c.X + left + NewsGap, c.Y, c.W - NewsGap - left, c.H));
        }

        // ---------- Trials ----------
        // Three picture cards under the ribbon and the footer line.
        public struct TrialsRects { public Box Title, Foot; public Box[] Cards; }
        public static TrialsRects Trials(Box area)
        {
            var t = new TrialsRects { Cards = new Box[3] };
            float w = Math.Min(area.W - 2 * Pad, 960), x = area.X + (area.W - w) / 2, gap = 14, cw = (w - 2 * gap) / 3;
            t.Title = new Box(area.CenterX - 130, area.Y + 10, 260, 30);
            t.Foot = new Box(x, area.YMax - 32, w, 26);
            float top = area.Y + 50;
            for (int i = 0; i < 3; i++) t.Cards[i] = new Box(x + i * (cw + gap), top, cw, t.Foot.Y - 8 - top);
            return t;
        }

        // ---------- picture cropping ----------
        // The part of a picture (in 0-1 texture coordinates, v up) that fills a rect of the given shape without stretching: `share`
        // of the picture's height (or less, when the rect is too wide for that), centred on (cx, cy from the top), kept inside it.
        public static Box Crop(float rectW, float rectH, float texW, float texH, float cx, float cy, float share = 1)
        {
            if (rectW <= 0 || rectH <= 0 || texW <= 0 || texH <= 0) return new Box(0, 0, 1, 1);
            float h = Math.Min(1, share), w = h * texH * rectW / rectH / texW;
            if (w > 1) { h /= w; w = 1; }
            float x = Math.Max(0, Math.Min(1 - w, cx - w / 2)), top = Math.Max(0, Math.Min(1 - h, cy - h / 2));
            return new Box(x, 1 - top - h, w, h);
        }
    }
}
