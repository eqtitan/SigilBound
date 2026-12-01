// The battle unit frame (owner-approved design, 2026-12-01: "Build as shown"; PLAN step 138, UI_LAYOUT.md rule 6). One
// compact box per unit, anchored just above its head:
//   - top row: status icons, buffs from the left (gold rim), debuffs from the right (red rim), turns left as a small number,
//     "+N" in the last slot when more than fit (5 on the landscape box);
//   - bottom row: the element-coloured level badge on the left, the health bar (green ally, red enemy; a shield is a pale
//     band on the end of it), a thin break meter when it fills, and a thin turn-meter bar under the health bar;
//   - no name by default (names stay in the turn strip, the Status panel and on tap); bosses, the Titan and the "Show
//     names" setting add a name row on top;
//   - the enemy's target or ULT/Zz chip hangs on the box's top-right edge, the WEAK/RESIST badge on its top-left edge.
// The icons are inside the box, so Core PlateLayout treats the whole frame (with its chip) as one obstacle; floating
// numbers rise in a lane just above it. Plain arithmetic (layout units, y down) for the client and Tests~.
using System;

namespace Sigilbound.Core
{
    public static class UnitFrame
    {
        public const float H = 44, NameH = 15, Pad = 5, IconSize = 16, IconGap = 3;
        public const float BadgeW = 20, BadgeH = 16, HpH = 7, TmH = 3, BreakH = 2;
        public const float ChipH = 22, BadgeChipW = 66;   // the target / ULT / Zz chip; the WEAK / RESIST badge

        // Landscape boxes are 104 wide (five icon slots); portrait and narrow landscape (4:3, under 900 units) 86 (four); bosses and
        // the Titan get a wider box for their name.
        public static float Width(bool narrow, bool boss) => narrow ? 86 : boss ? 168 : 104;   // narrow: four frames and their gaps share 390 units, a boss too
        public static float Height(bool name) => H + (name ? NameH : 0);
        public static int Slots(float w) => Math.Max(1, (int)Math.Floor((w - 2 * Pad + IconGap) / (IconSize + IconGap)));

        public struct Rects
        {
            public Box Frame, Name, Icons, Badge, Hp, Break, Tm;
            public int Slots;
            public Box Icon(int slot) => new Box(Icons.X + slot * (IconSize + IconGap), Icons.Y, IconSize, IconSize);
            public Box IconFromRight(int k) => new Box(Icons.XMax - (k + 1) * IconSize - k * IconGap, Icons.Y, IconSize, IconSize);
        }

        // The frame whose top-left is (x, y).
        public static Rects At(float x, float y, float w, bool name)
        {
            var r = new Rects();
            float h = Height(name), top = y + (name ? NameH : 0);
            r.Frame = new Box(x, y, w, h);
            r.Name = name ? new Box(x + Pad, y + 1, w - 2 * Pad, NameH) : new Box(x, y, 0, 0);
            float iw = w - 2 * Pad;
            r.Slots = Slots(w);
            r.Icons = new Box(x + Pad, top + 4, iw, IconSize);
            r.Badge = new Box(x + Pad, top + 24, BadgeW, BadgeH);
            float bx = x + Pad + BadgeW + 4, bw = w - (bx - x) - Pad;
            r.Hp = new Box(bx, top + 27, bw, HpH);
            r.Break = new Box(bx, top + 27 + HpH + 0.5f, bw, BreakH);
            r.Tm = new Box(bx, top + 36, bw, TmH);
            return r;
        }

        // Which icons show in `slots` slots: all when they fit; else slots-1 icons and a "+N" slot. The kept icons are
        // shared fairly between buffs (left) and debuffs (right).
        public static (int buffs, int debuffs, int more) Fit(int buffs, int debuffs, int slots)
        {
            int total = buffs + debuffs;
            if (total <= slots) return (buffs, debuffs, 0);
            int show = Math.Max(0, slots - 1);
            int nb = Math.Min(buffs, Math.Max(show - debuffs, (show + 1) / 2));
            int nd = Math.Min(debuffs, show - nb);
            nb = Math.Min(buffs, show - nd);
            return (nb, nd, total - nb - nd);
        }

        // The chip on the top-right edge (half above the frame), right-aligned to it; lifted over the WEAK/RESIST badge
        // when both are shown and would touch.
        public static Box Chip(Rects r, float chipW, bool badge)
        {
            float x = r.Frame.XMax - chipW + 4, y = r.Frame.Y - ChipH / 2 - 2;
            if (r.Name.W > 0) y = r.Frame.Y - ChipH - 1;   // a name row: the chip sits above the frame, not on the name
            if (badge && x < r.Frame.X - 4 + BadgeChipW + 4) y -= ChipH + 2;
            return new Box(x, y, chipW, ChipH);
        }
        // The WEAK / RESIST badge on the top-left edge.
        public static Box MatchBadge(Rects r) => new Box(r.Frame.X - 4, r.Frame.Y - ChipH / 2 - 2, BadgeChipW, ChipH);

        // Everything drawn for this unit, as one obstacle for PlateLayout.
        public static PlateBox Footprint(Rects r, float chipW, bool badge)
        {
            float x0 = r.Frame.X, y0 = r.Frame.Y, x1 = r.Frame.XMax, y1 = r.Frame.YMax;
            if (chipW > 0) { var c = Chip(r, chipW, badge); x0 = Math.Min(x0, c.X); y0 = Math.Min(y0, c.Y); x1 = Math.Max(x1, c.XMax); }
            if (badge) { var b = MatchBadge(r); x0 = Math.Min(x0, b.X); y0 = Math.Min(y0, b.Y); x1 = Math.Max(x1, b.XMax); }
            return new PlateBox(x0, y0, x1 - x0, y1 - y0);
        }
    }
}
