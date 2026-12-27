using System.Collections.Generic;

namespace Sigilbound.Core
{
    // Heroes who fight with their body alone (owner, 2026-12-27: Gloam is all physical damage). The game has no physical damage
    // type, so their element, numbers and match-ups stay; their blows are drawn and heard as claws, dust and broken ground
    // (Client/SkillFx.Blow.cs) instead of their element's magic.
    public static class Blows
    {
        public static readonly HashSet<string> Physical = new HashSet<string> { "gloam" };
        public static bool Is(string heroId) => heroId != null && Physical.Contains(heroId);
        public const double RuptureSeconds = 0.22;   // the broken ground running from the fists to each foe: an ultimate's damage waits for it
        public const double SlamHold = 0.09;         // he holds still on the slam
        public const double CutBeforeSlam = 0.24;    // the camera leaves the close-up while the fists are still coming down
        public const double DoorsSlam = 17 / 30.0;   // Sig_Gloam_LockTheDoors: both fists on the ground (gloam_set.py, frame 17)
    }
}
