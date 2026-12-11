// A flat ring worn behind the head (Aurex's sun halo) when its hero lies down: fixed to the upper back it tilted half under the
// floor in Death01 (run 48807273335). The ring keeps its place until its rim would touch the floor; then it tilts only as steeply
// as its height allows, and never sinks, so a fallen hero lies on a ring that is flat on the ground. No blend and no state: the
// same pose always gives the same ring, and it starts exactly where the rim touches.
using System;

namespace Sigilbound.Core
{
    public static class FloorRing
    {
        public const string Bone = "acc_floor_ring", Rim = "acc_floor_ring_rim";   // Tools~/models/floor_ring.mjs; the rim node sits at the ring's radius
        public const float Pad = 0.03f;                                             // half its thickness and a little air

        // centre c and unit normal n in the hero's space (floor at y 0), outer radius r
        public static (SVec c, SVec n) Place(SVec c, SVec n, float r)
        {
            float y = Math.Max(c.Y, Pad), flat = (float)Math.Sqrt(Math.Max(0f, 1f - n.Y * n.Y));   // flat: the sine of the ring's tilt, 1 when it stands
            float most = r > 1e-4f ? Math.Min(1f, (y - Pad * 0.5f) / r) : 1f;
            var at = new SVec(c.X, y, c.Z);
            if (flat <= most) return (at, n);
            float k = most / flat, up = (float)Math.Sqrt(Math.Max(0f, 1f - most * most));
            return (at, new SVec(n.X * k, n.Y < 0 ? -up : up, n.Z * k));
        }
    }
}
