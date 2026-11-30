// The motion of a companion baked into a hero's GLB (Client/Companion.cs; Gloam's Wisp): plain C# so the tests and the
// offline previews use the same numbers.
using System;

namespace Sigilbound.Core
{
    public static class CompanionMotion
    {
        public const string Node = "wisp";          // the companion's bone, under the rig's root
        public const float FollowShare = 0.85f;     // how much of the hips' ground offset it follows
        public const float FollowLag = 0.25f;       // seconds (exponential)
        public const float BobHeight = 0.03f, BobPeriod = 1.7f;

        // one step of the follow: the offset moves toward FollowShare x the hips' ground offset (y ignored)
        public static SVec Follow(SVec off, SVec hipsGroundOffset, float dt)
        {
            if (dt <= 0f) return off;
            var target = new SVec(hipsGroundOffset.X, 0f, hipsGroundOffset.Z) * FollowShare;
            float k = 1f - (float)Math.Exp(-dt / FollowLag);
            return off + (target - off) * k;
        }

        public static float Bob(float t) => BobHeight * (float)Math.Sin(2 * Math.PI * t / BobPeriod);
    }
}
