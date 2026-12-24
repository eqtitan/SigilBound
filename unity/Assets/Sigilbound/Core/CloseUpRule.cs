// When the hero page's close-up may show a hero's close-up model (Client/HeroModels.HasCloseUp; files SB_Hero_<id>_CU.*).
// That model is several ordinary ones in size, so Low tier and small phones keep the ordinary model.
namespace Sigilbound.Core
{
    public static class CloseUpRule
    {
        public const int MinMemoryMb = 3500;    // a "4 GB" phone reports about 3,600-3,800 MB
        public const int MaxTexture = 4096;     // the widest sheet a close-up model ships

        public static bool Allowed(int tier, int memoryMb, int maxTextureSize) => tier >= 1 && memoryMb >= MinMemoryMb && maxTextureSize >= MaxTexture;
    }
}
