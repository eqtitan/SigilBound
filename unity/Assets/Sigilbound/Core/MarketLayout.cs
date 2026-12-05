// Layout of the Lantern Market screen (RETENTION.md section 6.5; UI_STANDARD.md), pure arithmetic so Tests~ checks it at every
// shape in DisplayShapes.Matrix. The 390-unit menu column in every orientation, scrolling when short: header, the refresh row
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

        // Inside a card's frame (inner = the painted card's content box): item art and name at the top, the price, and the Buy
        // button along the bottom.
        public static (Box icon, Box name, Box price, Box buy) Card(Box inner, float tap)
        {
            float t = Math.Max(48, tap), icon = 36;
            var buy = new Box(inner.X, inner.YMax - t, inner.W, t);
            var price = new Box(inner.X, buy.Y - 24, inner.W, 22);
            var iconB = new Box(inner.CenterX - icon / 2, inner.Y, icon, icon);
            var name = new Box(inner.X, inner.Y + icon + 2, inner.W, Math.Max(0, price.Y - (inner.Y + icon + 2) - 2));
            return (iconB, name, price, buy);
        }
    }
}
