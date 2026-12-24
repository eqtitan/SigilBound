// Import rules for drawn effect textures (Resources/Fx, made by Tools~/artgen/ashmira_fx): colour with straight alpha, clamped,
// no mips (a flipbook's small mips bleed one frame into the next). Android: ASTC 6x6, about 0.45 MB for a 1024 sheet.
using UnityEditor;
using UnityEngine;

namespace Sigilbound.EditorTools
{
    public sealed class FxImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Fx/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 1024;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.RGBA32 });
        }
    }
}
