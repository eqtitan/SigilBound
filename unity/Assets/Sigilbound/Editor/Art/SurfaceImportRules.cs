// Import rules for the battlefield surfaces (Resources/Surfaces, made by Tools~/scenery/surfaces.py): data, not colour (the
// channels hold value, normal, height), tiling, with mips and a little anisotropy for the low battle camera. Android: ASTC 6x6,
// about 0.6 MB each with mips. The leaf atlas clamps and keeps its leaves' coverage in the small mips.
using UnityEditor;
using UnityEngine;

namespace Sigilbound.EditorTools
{
    public sealed class SurfaceImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            if (!p.Contains("/Resources/Surfaces/")) return;
            bool leaves = p.EndsWith("/leaves.png");
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = leaves;
            ti.alphaTestReferenceValue = 0.42f;
            ti.wrapMode = leaves ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = leaves ? 1 : 4;
            ti.maxTextureSize = 1024;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
        }
    }
}
