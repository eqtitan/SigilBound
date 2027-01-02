// Import rules for the backdrop sheets (Resources/Backdrops, made by Tools~/backdrops): light and coverage, not colour. They repeat
// sideways and clamp upward. Android: ASTC 6x6, about 1.2 MB for the clouds (4096 px round the whole sky) and 0.6 MB a range.
using UnityEditor;
using UnityEngine;

namespace Sigilbound.EditorTools
{
    public sealed class BackdropImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            if (!p.Contains("/Resources/Backdrops/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.anisoLevel = 1;
            ti.maxTextureSize = 4096;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.ASTC_6x6 });
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.RGBA32 });
        }
    }
}
