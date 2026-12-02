// Which mesh a high-detail figure draws (PLAN step 154 tool 3; MODEL_STANDARD section 9: LOD2 at 15-25% of LOD0 for
// crowded battles). Levels: 0 the full mesh, 1 LOD1 (~44% of the triangles), 2 LOD2 (~21%). LOD1 and LOD2 are both
// kept-vertex lists over the shipped mesh (Core/HdLod.cs, L074); a hero without the asked level draws the next finer one.
// "Crowded" = at least CrowdAt figures on the battlefield at once (the allies plus the largest wave, set by the battle).
//   tier         allies                 Hollow enemies (stand farther back)
//   Low (0)      LOD2 crowded, else LOD1  LOD2
//   Medium (1)   LOD1                     LOD2 crowded, else LOD1
//   High+ (2-3)  full mesh                LOD1 (as before)
// The Titan always draws its full mesh. Menus and the hero screen have no crowd (0).
namespace Sigilbound.Core
{
    public static class HdLodRule
    {
        public const int CrowdAt = 9;

        public static int Level(int tier, bool hollow, bool titan, int crowd)
        {
            if (titan) return 0;
            bool crowded = crowd >= CrowdAt;
            if (tier <= 0) return hollow || crowded ? 2 : 1;
            if (tier == 1) return hollow && crowded ? 2 : 1;
            return hollow ? 1 : 0;
        }

        // The level a hero really draws, given which LOD files it ships.
        public static int Available(int level, bool hasLod1, bool hasLod2)
        {
            if (level >= 2 && hasLod2) return 2;
            if (level >= 1 && hasLod1) return 1;
            return 0;
        }
    }
}
