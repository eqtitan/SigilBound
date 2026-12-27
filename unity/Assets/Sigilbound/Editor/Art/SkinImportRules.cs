// Import rule for the owner's painted backdrops, battle mode cards and icons (Resources/Skin/bg_*.jpg, mode_*.jpg, icons/):
// UI textures. Backdrops cap at 2048 px with ASTC 6x6 on Android (~0.8 MB each); icons cap at 128 px; neither is mip-mapped.
// Mode cards cap at 1024 px and are mip-mapped: a card can be a quarter of the painting's size, and a plain downscale drops detail.
// What makes the cards move (mode_*_live.png, where things move; mode_*_sky.jpg, what lies behind) is small: 256 and 512 px. The
// _live masks are numbers, not colours, so they are read as they are (no sRGB).
using UnityEditor;

namespace Sigilbound.EditorTools
{
    public sealed class SkinImportRules : AssetPostprocessor
    {
        const int Version = 2;
        public override uint GetVersion() => Version;

        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            bool bg = p.Contains("/Resources/Skin/bg_"), icon = p.Contains("/Resources/Skin/icons/"), mode = p.Contains("/Resources/Skin/mode_");
            if (!bg && !icon && !mode) return;
            bool live = mode && p.EndsWith("_live.png"), sky = mode && p.EndsWith("_sky.jpg");
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !live;
            if (live) ti.alphaIsTransparency = false;
            ti.mipmapEnabled = mode && !live;
            int max = bg ? 2048 : live ? 256 : sky ? 512 : mode ? 1024 : 128;
            ti.maxTextureSize = max;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6 });
        }
    }
}
