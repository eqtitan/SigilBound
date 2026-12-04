// Hollow enemies' glowing eyes (owner choice 2026-12-04, "bigger glowing eyes first"). Client/HollowLook.cs puts, per eye, a
// hot core quad and a larger soft halo quad on the face, both with this shader:
//   - additive and HDR: the core is over the bloom threshold on High and Ultra, so the bloom adds a second glow; the halo
//     quad is the glow on Low and Medium (no bloom there)
//   - pulled toward the camera by _Pull metres in the vertex shader, so the head's own surface (the brow, the hair, the
//     cheek of a head turned three-quarter) never hides the eye; the depth test still runs, so another unit or a pillar in
//     front hides it as it should
//   - _Fade (a MaterialPropertyBlock per eye, HollowLook.FaceCamera): 1 facing the camera or three-quarter, down to 0 for a
//     head turned away, so no eyes shine through the back of a head
// Steady: no flicker or pulse, so Settings > Flash effects has nothing to dim. No lighting, no fog, no keywords: Low keeps it.
// URP forward, mobile budget: one texture sample, no branches, half precision out; four small quads per Hollow.
Shader "Sigilbound/HollowEye"
{
    Properties
    {
        _MainTex ("Dot (alpha)", 2D) = "white" {}
        [HDR] _Color ("Colour", Color) = (3, 0.4, 0.3, 1)
        _Pull ("Pull toward the camera (m)", Float) = 0.14
        _Fade ("Fade (per eye)", Range(0, 1)) = 1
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
                float4 _MainTex_ST;
                float4 _Color;
                float _Pull;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                ws += normalize(_WorldSpaceCameraPos - ws) * _Pull;   // in front of the face it sits on
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * _Fade;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
