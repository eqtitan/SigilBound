// A hero's bearing at rest (owner review of the hero page sheet, 2026-12-05: "Maelis needs a stance of confidence": chest up,
// shoulders back, weight set, weapon held with intent, head level; not slouched or timid). The shared idle clips are generic,
// so a hero with a stance gets a posture layer on top of its idle (Client/StanceLayer.cs), on the hero page, in battle and on
// Home: the upper spine pitched back (Chest degrees), the shoulders drawn back (Shoulders), the head levelled to within HeadLean
// degrees of upright, and the held weapon stood upright beside the body (WeaponRest), the hand raised so its butt rests on the
// ground (a sentinel's planted spear). Faded out
// while the hero does anything but idle (strikes, casts, hits play as authored). Directions are the hero's own.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public sealed class HeroStance
    {
        public double Chest, Shoulders, HeadLean, ChinUp; public bool Weapon;
        // the strike clip whose weapon is aimed at the hero's facing around its impact (Maelis: the mirrored Spear_Thrust_L moves her
        // hand right but her mid-shaft trident sits along another axis than the shared spear's, so it jabbed out to her left side;
        // lead review of build 4a6b6e76). Null: no aim.
        public string Thrust;
        // the aim's weight over the clip (normalized time): rises from ThrustFrom to full by the impact, holds, falls by ThrustTo
        public const double ThrustFrom = 0.12, ThrustHold = 0.62, ThrustTo = 0.85, ThrustDip = 6;   // ThrustDip: degrees below level
        public static double ThrustWeight(double t, double impact)
        {
            if (t <= ThrustFrom || t >= ThrustTo) return 0;
            if (t < impact) return Smooth((t - ThrustFrom) / Math.Max(1e-6, impact - ThrustFrom));
            if (t <= ThrustHold) return 1;
            return 1 - Smooth((t - ThrustHold) / Math.Max(1e-6, ThrustTo - ThrustHold));
        }
        static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
        // the weapon hand rises so the upright weapon's butt rests on the ground (two-joint arm reach), out and forward of the shoulder
        public const double GripOut = 0.2, GripForward = 0.16, MaxGripRise = 0.3;
        public const double MaxChest = 15, MaxShoulders = 15, MaxHeadTurn = 20, MaxChinUp = 10, Fade = 0.25;

        public static readonly Dictionary<string, HeroStance> Table = new Dictionary<string, HeroStance>
        {
            // Maelis Deepcurrent (owner, 2026-12-05): a sentinel with the trident planted. Her battle idle was Sword_Idle, a deep
            // fighting crouch with the head pushed 15 degrees forward; she now idles standing (HeroAnim.HdOverrides) with this layer.
            // Shoulders stay as the clip has them: turning the clavicles back stretched her shell pauldrons (71 triangles past 30%
            // offline); the chest pitch already draws them back. Her grip rises about 17 cm so the trident stands planted.
            // Reviewer (build e4aaaf1f): chin read tucked; the head now only straightens a forward lean and the chin lifts 6 degrees.
            ["maelis"] = new HeroStance { Chest = 8, Shoulders = 0, HeadLean = 3, ChinUp = 6, Weapon = true, Thrust = "Spear_Thrust_L" },
        };

        public static bool TryGet(string heroId, out HeroStance s) => Table.TryGetValue(heroId ?? "", out s);
    }
}
