// Layout of the Events hub (live ops LO1; LIVE_OPS.md G4; UI_STANDARD.md), pure arithmetic so Tests~ checks it at every shape in
// DisplayShapes.Matrix. The 390-unit menu column, scrolling: header, the tester preview row (tester builds only; its box is
// empty in the store build), then one painted card per running event with its name, hook, dates and progress, and its button.
using System;

namespace Sigilbound.Core
{
    public sealed class EventsBoxes { public Box Header, Preview; public Box[] Cards; public float ContentH; }

    public static class EventsLayout
    {
        public const float Gap = 10, CardH = 184; // the hook keeps three lines; less empty space under it (reviewer)

        public static EventsBoxes Screen(Box area, float tap, int cards, bool preview = true, float pad = 12)
        {
            var b = new EventsBoxes { Cards = new Box[Math.Max(0, cards)] };
            float t = Math.Max(48, tap), x = area.X + pad, w = area.W - pad * 2, y = area.Y + 8;
            b.Header = new Box(x, y, w, t); y += t + 8;
            // The painted frame's corner ornaments reach past the box: inset like the Hunt banner (reviewer: cut at the screen edge).
            float g = HuntLayout.FrameGutter;
            for (int i = 0; i < b.Cards.Length; i++) { b.Cards[i] = new Box(x + g, y, w - 2 * g, CardH); y += CardH + Gap; }
            // Tester builds only: the preview row sits under the events, never on the header row (UI art director: it read as a
            // debug control). Its box is empty in the store build.
            b.Preview = preview ? new Box(x, y + 6, w, t) : new Box(x, y, w, 0); y += preview ? t + 16 : 0;
            b.ContentH = y + 8 - area.Y;
            return b;
        }

        // Inside a card's painted frame: the name, the hook (three lines at 12), the dates and progress, the button.
        public static (Box title, Box hook, Box info, Box go) Card(Box inner, float tap)
        {
            float t = Math.Max(48, tap);
            var go = new Box(inner.X, inner.YMax - t, inner.W, t);
            var info = new Box(inner.X, go.Y - 24, inner.W, 20);
            var title = new Box(inner.X, inner.Y, inner.W, 24);
            var hook = new Box(inner.X, title.YMax + 2, inner.W, Math.Max(0, info.Y - title.YMax - 6));
            return (title, hook, info, go);
        }
    }
}
