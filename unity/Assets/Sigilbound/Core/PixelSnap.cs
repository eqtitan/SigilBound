// Moving a painted frame's 9-slice edges onto whole screen pixels (Client/Skin.cs; stage 13 gate, lesson L202).
// screen = a + b * x is the forward transform from GUI-local units to screen pixels where the frame is drawn (inside a
// group or scroll view a holds their offsets, b the GUI scale). Only the forward transform is used, so an edge moves by
// at most half a screen pixel whatever the offsets are; round 2 of the gate showed that going back through Unity's
// ScreenToGUIPoint inside groups and scroll views moved frames 10-60 px.
using System;

namespace Sigilbound.Core
{
    public static class PixelSnap
    {
        public const float MaxDriftPx = 1f;   // drawn bounds further than this from the rect are a bug (SBFRAME BROKEN)

        public static float Snap(float x, float a, float b)
        {
            if (!(b > 0.01f) || float.IsNaN(a) || float.IsInfinity(a)) return x;
            return ((float)Math.Round(a + b * x) - a) / b;
        }
        // How far (screen pixels) snapping moved x.
        public static float DriftPx(float x, float snapped, float b) => Math.Abs(snapped - x) * Math.Abs(b);
    }
}
