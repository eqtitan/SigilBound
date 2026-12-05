// Held weapons at rest on Home (owner review of build 715, 2026-12-04): "weapons held upright or lowered at rest, never poking
// sideways into the UI". The weapon is part of the hero's mesh, skinned to the hand, so even a relaxed idle held Ulfgar's
// axe out sideways. WeaponRest.Generated.cs (unity/Tools~/models/weapon_rest.mjs) gives each hero's weapon axis in its
// hand's frame; Client/HomeLife.cs turns the wrist each frame so that axis points along Target():
//   - upright (polearms, staffs, long heavy weapons): straight up, a little out from the body and forward, the butt down;
//   - lowered (blades, daggers, short heavy weapons): tip down beside the leg, tilted forward far enough that the tip stays
//     off the ground (a long sword held low would otherwise reach below the floor).
// Directions are in the hero's own frame: x to its right, y up, z forward. Battle never uses this.
using System;

namespace Sigilbound.Core
{
    public static partial class WeaponRest
    {
        public const double MinReach = 0.4;          // shorter pieces (daggers, orbs, bells) stay as the clip holds them
        public const double UprightMinReach = 0.85;  // heavy weapons this long stand upright (Ulfgar's axe), shorter ones hang
        public const double UpOut = 8, UpForward = 6, UpMaxLean = 35, PlantDepth = 0.05, LowOut = 12, LowForward = 25, TipClear = 0.06;

        public static bool TryGet(string heroId, out Entry e) => Table.TryGetValue(heroId ?? "", out e) && e.Side != '-' && e.Reach >= MinReach;

        public static bool Upright(string heroId, double reach)
        {
            switch (Impact.FamilyOf(heroId))
            {
                case WeaponFamily.Polearm: case WeaponFamily.Caster: case WeaponFamily.Support: return true;
                case WeaponFamily.Heavy: case WeaponFamily.Shield: case WeaponFamily.Unarmed: return reach >= UprightMinReach;
                default: return false;   // blades, daggers, bows: held low
            }
        }

        // The direction the weapon's head (or tip) points at rest, in the hero's frame. handY: the grip's height over the
        // feet (metres, the hero's scale), reach: the weapon's length past the grip at that scale, back: its length behind the
        // grip (an upright weapon held mid-shaft, Maelis's trident, is planted: its butt may sink PlantDepth into the ground, and
        // it leans out only as far as needed beyond that).
        public static V3 Target(bool upright, bool rightHand, double reach, double handY, double back = 0)
        {
            double o = rightHand ? 1 : -1;
            if (upright)
            {
                double reachDown = Math.Max(0.05, handY + PlantDepth), tilt = back > reachDown ? Math.Acos(reachDown / back) : 0;
                double lean = Math.Max(UpOut * Math.PI / 180, Math.Min(tilt, UpMaxLean * Math.PI / 180));
                return new V3(o * Math.Sin(lean), Math.Cos(lean), Math.Sin(UpForward * Math.PI / 180)).Normalized;
            }
            // lowered: at least LowForward from straight down, more when the tip would touch the ground
            double clear = Math.Max(0.05, handY - TipClear), need = reach > clear ? Math.Acos(clear / reach) : 0;
            double a = Math.Max(LowForward * Math.PI / 180, Math.Min(need, 80 * Math.PI / 180));
            double side = Math.Sin(LowOut * Math.PI / 180);
            return new V3(o * side, -Math.Cos(a), Math.Sin(a)).Normalized;
        }
    }
}
