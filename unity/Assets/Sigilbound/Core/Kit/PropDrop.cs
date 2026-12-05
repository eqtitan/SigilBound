// Long props laid down when a hero goes down (lead request 2026-12-05, Lune first): a staff, spear or polearm is part of the
// hero's mesh, skinned to the hand, so in Death01 and Defeat_Slump it followed the hand through the floor. For the heroes listed
// here, Client/PropDropLayer.cs turns the prop hand while a death or defeat clip plays so the prop lies flat beside the body, its
// tip resting on the ground. The prop's direction is measured from the model itself (no table to regenerate after a remodel):
// the vertices skinned to the hand or its fingers, farther than MinFar from the hand joint; their main axis, pointed at the
// prop's head (the farthest end, or for a prop held mid-shaft the wider end).
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class PropDrop
    {
        // Opt-in by hero (only heroes whose held prop is long enough to cut the floor when they fall). Add a hero here when its
        // death frames show the prop through the ground.
        public static readonly HashSet<string> Heroes = new HashSet<string> { "lune", "maelis" };   // maelis: regenerated model, the trident stood through her in Defeat_Slump and lay across her head in Death01 (review 2026-12-05)

        public const double MinFar = 0.22, MinReach = 0.5, Fade = 0.35, FloorClear = 0.03;
        public const int MinVerts = 40;
        public const double HeadShaft = 0.5, HeadWider = 1.25;   // a mid-shaft grip: the butt runs past half the head side and the head spreads 1.25x wider

        public static bool On(string heroId) => heroId != null && Heroes.Contains(heroId);

        public struct Prop { public V3 Axis; public double Reach, Back; public int Verts; }

        // The prop's main axis from its vertices' offsets from the hand joint (any frame: mesh space at bind). False when there is
        // no long piece (fewer than MinVerts past MinFar, or shorter than MinReach).
        public static bool Measure(IList<V3> offsets, out Prop prop)
        {
            prop = default;
            var pts = new List<V3>(); V3 far = new V3(0, 0, 0); double farL = 0;
            foreach (var d in offsets) { double L = d.Length; if (L < MinFar) continue; pts.Add(d); if (L > farL) { farL = L; far = d; } }
            if (pts.Count < MinVerts || farL < MinReach) return false;
            // main axis through the grip: power iteration on the second-moment matrix
            double[] C = new double[9];
            foreach (var d in pts) { var v = new[] { d.X, d.Y, d.Z }; for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) C[a * 3 + b] += v[a] * v[b]; }
            var e = far * (1.0 / farL);
            for (int it = 0; it < 60; it++)
            {
                var n = new V3(C[0] * e.X + C[1] * e.Y + C[2] * e.Z, C[3] * e.X + C[4] * e.Y + C[5] * e.Z, C[6] * e.X + C[7] * e.Y + C[8] * e.Z);
                double l = n.Length; if (l < 1e-12) break; e = n * (1.0 / l);
            }
            if (e.Dot(far) < 0) e = e * -1;
            double fwd = 0, back = 0; foreach (var d in pts) { double t = d.Dot(e); fwd = Math.Max(fwd, t); back = Math.Max(back, -t); }
            if (back > HeadShaft * fwd && Spread(pts, e * -1, back) > HeadWider * Spread(pts, e, fwd)) { e = e * -1; (fwd, back) = (back, fwd); }
            prop = new Prop { Axis = e, Reach = fwd, Back = back, Verts = pts.Count };
            return true;
        }

        // How wide the prop is across its axis in the outer quarter of one end.
        static double Spread(List<V3> pts, V3 dir, double len)
        {
            double m = 0;
            foreach (var d in pts) { double t = d.Dot(dir); if (t < len * 0.75) continue; m = Math.Max(m, (d - dir * t).Length); }
            return m;
        }

        // Where the prop's head should point while lying down: along the ground in its current heading (or the given side when it
        // points straight up or down), tilted down just enough that a head handY above the floor reaches it. Unit vector.
        public static V3 Lay(V3 current, V3 side, double handY, double reach)
        {
            var h = new V3(current.X, 0, current.Z);
            h = h.Length < 0.3 ? new V3(side.X, 0, side.Z).Normalized : h.Normalized;
            double s = reach > 1e-6 ? Math.Max(0, Math.Min(1, (handY - FloorClear) / reach)) : 0;
            return (h * Math.Sqrt(1 - s * s) + new V3(0, -s, 0)).Normalized;
        }
    }
}
