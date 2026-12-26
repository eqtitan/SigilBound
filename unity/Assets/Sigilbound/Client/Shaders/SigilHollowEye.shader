// Hollow enemies' glowing eyes (owner choice 2026-12-04, "bigger glowing eyes first"). Client/HollowLook.cs puts one
// mesh on the face with a quad per eye, each a hot core inside a larger soft halo: one draw per Hollow.
//   - additive and HDR: the core is over the bloom threshold on High and Ultra, so the bloom adds a second glow; the halo
//     is the glow on Low and Medium (no bloom there)
//   - turned to the camera and pulled toward it by _Pull (in eye distances, so it scales with the figure) in the vertex shader, so the head's own surface (the brow, the hair, the
//     cheek of a head turned three-quarter) never hides the eye; the depth test still runs, so another unit or a pillar in
//     front hides it as it should
//   - _Fade (a MaterialPropertyBlock per Hollow, HollowLook.EyeFade): 1 facing the camera or three-quarter, down to 0 for a
//     head turned away, so no eyes shine through the back of a head
// Steady: no flicker or pulse, so Settings > Flash effects has nothing to dim. No lighting, no fog, no keywords: Low keeps it.
// URP forward, mobile budget: one texture sample, no branches, half precision out; two small quads per Hollow.
Shader "Sigilbound/HollowEye"
{
    Properties
    {
        _MainTex ("Halo (red), core (green)", 2D) = "white" {}
        [HDR] _Color ("Core", Color) = (3, 0.4, 0.3, 1)
        [HDR] _Halo ("Halo", Color) = (0.5, 0.02, 0.04, 1)
        _Size ("Halo size (eye distances)", Float) = 4
        _Pull ("Pull toward the camera (eye distances)", Float) = 2.4
        _Fade ("Fade (per Hollow)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "HollowEye"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _Halo;
                float _Size;
                float _Pull;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                float unit = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));   // an eye distance, in metres
                float2 corner = (input.uv - 0.5) * _Size * unit;
                ws += UNITY_MATRIX_I_V._m00_m10_m20 * corner.x + UNITY_MATRIX_I_V._m01_m11_m21 * corner.y;
                ws += normalize(_WorldSpaceCameraPos - ws) * _Pull * unit;   // in front of the face it sits on
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half2 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rg * _Fade;
                return half4(_Halo.rgb * a.r + _Color.rgb * a.g, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
