// Import rules for the backdrop sheets (Resources/Backdrops, made by Tools~/backdrops): light and coverage, not colour. They repeat
// sideways and clamp upward. Android: the clouds (4096 px round the whole sky) and the
// hazy far ranges ASTC 6x6, the two nearer ranges 8x8: about 0.8 MB a land.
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
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = p.EndsWith("1.png") || p.EndsWith("2.png") ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6 });
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.RGBA32 });
        }
    }
}
