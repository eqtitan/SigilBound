// Layout of the Lantern Market screen (RETENTION.md section 6.5; UI_STANDARD.md), pure arithmetic so Tests~ checks it at every
// shape in DisplayShapes.Matrix. Wide is the landscape page; Screen is the 390-unit column of a tall PC window, scrolling: header, the refresh row
// (next board countdown and the free / gold refresh button), then the 6 offers as 2 x 3 cards, each with its item, price and
// Buy button inside the painted card frame.
using System;

namespace Sigilbound.Core
{
    public sealed class MarketBoxes
    {
        public Box Header, Timer, Refresh, Note; public Box[] Cards = new Box[Market.Slots]; public float ContentH;
    }

    public static class MarketLayout
    {
        public const float Gap = 8, CardH = 176, CardMinW = 150, NoteH = 76;
        public const int Cols = 2;

        public static MarketBoxes Screen(Box area, float tap, float pad = 12)
        {
            var b = new MarketBoxes();
            float t = Math.Max(48, tap), x = area.X + pad, w = area.W - pad * 2, y = area.Y + 8;
            b.Header = new Box(x, y, w, t); y += t + 8;
            float rw = Math.Min(150, w * 0.42f); // narrower so the countdown fits inside its plate (final build: "New offers at 16:00 UTC" was cut)
            b.Timer = new Box(x, y, w - rw - Gap, t); b.Refresh = new Box(x + w - rw, y, rw, t); y += t + 10;
            float cw = (w - Gap * (Cols - 1)) / Cols;
            for (int i = 0; i < Market.Slots; i++) b.Cards[i] = new Box(x + (i % Cols) * (cw + Gap), y + (i / Cols) * (CardH + Gap), cw, CardH);
            int rows = (Market.Slots + Cols - 1) / Cols;
            y += rows * CardH + (rows - 1) * Gap + 10;
            b.Note = new Box(x, y, w, NoteH); y += NoteH + 12;
            b.ContentH = y - area.Y;
            return b;
        }

        // Landscape: the timer and the refresh button on the header row, the six offers in one row (two rows of three when a card
        // would get under CardMinW), the story line under them.
        public static MarketBoxes Wide(Box area, float tap)
        {
            var b = new MarketBoxes();
            float t = Math.Max(48, tap), w = Math.Min(area.W - 2 * MenuLayout.Pad, 1120), x = area.X + (area.W - w) / 2, y = area.Y + 8;
            float rw = w < 700 ? 132 : 160, tw = w < 700 ? 200 : 236;
            b.Refresh = new Box(x + w - rw, y, rw, t); b.Timer = new Box(b.Refresh.X - Gap - tw, y, tw, t);
            b.Header = new Box(x, y, b.Timer.X - Gap - x, t); y += t + 10;
            int cols = (w - Gap * (Market.Slots - 1)) / Market.Slots >= CardMinW ? Market.Slots : 3, rows = (Market.Slots + cols - 1) / cols;
            float cw = (w - Gap * (cols - 1)) / cols, note = w < 800 ? NoteH : 50;
            float ch = rows > 1 ? CardH : Math.Max(CardH, Math.Min(260, area.YMax - y - 10 - note - 8));
            for (int i = 0; i < Market.Slots; i++) b.Cards[i] = new Box(x + i % cols * (cw + Gap), y + i / cols * (ch + Gap), cw, ch);
            y += rows * ch + (rows - 1) * Gap + 10;
            b.Note = new Box(x, y, w, note); y += note + 8;
            b.ContentH = y - area.Y;
            return b;
        }

        // Inside a card's frame (inner = the painted card's content box): item art and name at the top, the price, and the Buy
        // button along the bottom.
        public static (Box icon, Box name, Box price, Box buy) Card(Box inner, float tap)
        {
            float t = Math.Max(48, tap), icon = inner.H > 180 ? 60 : 36;   // the tall landscape cards show the item big
            var buy = new Box(inner.X, inner.YMax - t, inner.W, t);
            var price = new Box(inner.X, buy.Y - 24, inner.W, 22);
            var iconB = new Box(inner.CenterX - icon / 2, inner.Y, icon, icon);
            var name = new Box(inner.X, inner.Y + icon + 2, inner.W, Math.Max(0, price.Y - (inner.Y + icon + 2) - 2));
            return (iconB, name, price, buy);
        }
    }
}
