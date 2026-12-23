// Hollow enemies' red outline (art review M2, PMO P2-9; owner review 2026-12-02 stage C). Client/HollowLook.cs adds TWO
// materials of this shader to every renderer of the enemy, so Unity draws each mesh twice more:
//   1. the MASK (queue AlphaTest+15, ColorMask 0, Cull Off, no width): wherever the enemy's own surface is the front-most
//      thing, it sets stencil bit 64. Every piece does it (body, kit, props), before any outline is drawn.
//   2. the OUTLINE (queue AlphaTest+20): an inverted hull (Cull Front: back faces only) pushed out along the normals by a
//      constant number of PIXELS (_Width, Core BattleFx.OutlineWidth), unlit, drawn only where bit 64 is NOT set.
// So the line shows only OUTSIDE the whole silhouette: one outline round the body, not one hull per piece. Before stage C
// each piece's hull drew over the pieces in front of it (arms over the chest, kit over the body, every facet edge of the
// flat-shaded image-to-3D meshes), and the enemies read as pink wireframe scribbles (owner screenshots 3, 4 and 6).
// Works on skinned meshes (it runs after skinning). No textures, no lighting, no keywords: Low keeps it.
Shader "Sigilbound/HollowOutline"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline colour", Color) = (1, 0.13, 0.2, 1)
        _Width ("Width (pixels)", Float) = 2.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Front = inverted hull, Off = mask)", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil test (NotEqual = outline, Always = mask)", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil pass (Keep = outline, Replace = mask)", Float) = 0
        _StencilRef ("Stencil number of this enemy (16 to 112 in steps of 16)", Float) = 16
        _ColorMask ("Colour mask (15 = outline, 0 = mask)", Float) = 15
        _OffsetF ("Depth offset factor (mask -1)", Float) = 0
        _OffsetU ("Depth offset units (mask -1)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]
        ZWrite On
        ZTest LEqual
        ColorMask [_ColorMask]
        Offset [_OffsetF], [_OffsetU]
        Stencil
        {
            Ref [_StencilRef]     // this enemy's own number (HollowLook), in bits 16, 32 and 64
            ReadMask 112
            WriteMask 112
            Comp [_StencilComp]
            Pass [_StencilPass]
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _OutlineColor;
            float _Width;
            float _Cull;
            float _StencilComp;
            float _StencilPass;
            float _StencilRef;
            float _ColorMask;
            float _OffsetF;
            float _OffsetU;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "HollowOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                // The same transform as the character shaders (object -> world -> clip), so the mask's depth matches the
                // body's to the bit (the mask also pulls itself 1 step toward the camera with Offset).
                float4 cs = TransformWorldToHClip(TransformObjectToWorld(input.positionOS.xyz));
                float3 nWS = TransformObjectToWorldNormal(input.normalOS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float len = length(nCS);
                // Push out in screen space by _Width pixels whatever the distance (x w undoes the perspective divide).
                float2 dir = len > 1e-5 ? nCS / len : float2(0, 0);
                float2 px = 2.0 / max(_ScreenParams.xy, float2(1, 1));
                cs.xy += dir * px * _Width * cs.w;
                o.positionCS = cs;
                o.fogFactor = ComputeFogFactor(cs.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 col = MixFog(_OutlineColor.rgb, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
