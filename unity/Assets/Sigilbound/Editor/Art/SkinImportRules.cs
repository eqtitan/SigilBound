// Import rule for the owner's painted backdrops, battle mode cards and icons (Resources/Skin/bg_*.jpg, mode_*.jpg, icons/):
// UI textures. Backdrops cap at 2048 px with ASTC 6x6 on Android (~0.8 MB each); icons cap at 128 px; neither is mip-mapped.
// Mode cards cap at 1024 px and are mip-mapped: a card can be a quarter of the painting's size, and a plain downscale drops detail.
using UnityEditor;

namespace Sigilbound.EditorTools
{
    public sealed class SkinImportRules : AssetPostprocessor
    {
        const int Version = 1;
        public override uint GetVersion() => Version;

        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            bool bg = p.Contains("/Resources/Skin/bg_"), icon = p.Contains("/Resources/Skin/icons/"), mode = p.Contains("/Resources/Skin/mode_");
            if (!bg && !icon && !mode) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = mode;
            int max = bg ? 2048 : mode ? 1024 : 128;
            ti.maxTextureSize = max;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6 });
        }
    }
}
