// Import rules for the battlefield surfaces (Resources/Surfaces, made by Tools~/scenery/surfaces.py): data, not colour (the
// channels hold value, normal, height), tiling, with mips. Android: ASTC 6x6,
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
            ti.anisoLevel = 1;   // 4 doubled the ground's cost and tripled the props' (measured), for a camera that looks down
            ti.maxTextureSize = 1024;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
            // PC and the test tours: unpacked. The tours draw on the CPU, which unpacks every texel it reads: compressed, the ground
            // alone made a scene take 1.8 times as long and a display-matrix tour ran out of time (L538).
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.RGBA32 });
        }
    }
}
