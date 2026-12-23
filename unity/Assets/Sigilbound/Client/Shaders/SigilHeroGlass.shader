// Glass for one named part of a hero (Clemence's round lens shield, owner decision clemence-shield): the hero's own arm shows
// through a pale tint, with a bright edge and two still light streaks. Client/HeroGlass.cs puts it on the glTF material slot
// named "SB_Glass" (agreed with hero-solids); every other hero and slot keeps Sigilbound/CharacterPainted and draws as before.
//  - Queue Transparent-1 (2999): after every opaque (her body behind it shows), before battle effects (3000+, drawn over it).
//  - One sheet, both faces (Cull Off): the lens mesh must stay a single sheet, never a closed disc, or two layers double the tint.
//  - No ShadowCaster and no DepthOnly pass: it casts no shadow and stays out of the depth texture (DoF sees the arm behind).
//  - Streaks are fixed in UV (no time), so nothing shimmers at battle size; the glint is clamped below the bloom threshold.
//  - Follows the battle edge light (_SigilEdge) and the hero-page studio light like the painted shader; hollow enemies get a
//    dark smoked lens with their red rim. No keywords at all, so nothing can be stripped from the Android build
//    (it is Always Included via Editor/UrpSetup.RuntimeShaders).
Shader "Sigilbound/HeroGlass"
{
    Properties
    {
        _Tint ("Tint (alpha = base cover)", Color) = (0.86, 0.93, 0.97, 0.16)
        _EdgeColor ("Edge colour", Color) = (0.95, 0.98, 1.0, 1)
        _EdgeStrength ("Edge strength", Range(0, 2)) = 0.85
        _EdgePower ("Fresnel power", Range(1, 8)) = 3.5
        _RingInner ("Lens inner radius (UV, x2)", Range(0, 1)) = 0.48
        _StreakStrength ("Streak strength", Range(0, 1)) = 0.32
        _StreakAngle ("Streak angle (deg)", Range(0, 180)) = 38
        _GlintStrength ("Glint strength", Range(0, 2)) = 0.6
        _GlintMax ("Glint ceiling (below bloom)", Range(0, 1.5)) = 0.82
        // Set by the game on hero materials (HeroModels hollow copies, HeroRig variants, form glows): declared so copies and
        // property blocks find them; only _Hollow and _RimColor change the glass.
        _Hollow ("Hollow (enemy)", Float) = 0
        _RimColor ("Rim colour", Color) = (1, 0.2, 0.33, 1)
        _Rim ("Rim", Float) = 0
        _GlowColor ("Glow colour", Color) = (0, 0, 0, 1)
        _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _BaseMap ("Unused", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "HeroGlass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _EdgeColor, _RimColor, _GlowColor, _EmissionColor, _BaseMap_ST;
                float _EdgeStrength, _EdgePower, _RingInner, _StreakStrength, _StreakAngle, _GlintStrength, _GlintMax, _Hollow, _Rim;
            CBUFFER_END
            float _SigilEdge, _SigilLift, _SigilStudio, _SigilGraded;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float fogFactor : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                Light L = GetMainLight();
                float ndv = saturate(dot(N, V));
                float fres = pow(1.0 - ndv, _EdgePower);
                float lit = (0.45 + 0.55 * saturate(dot(N, L.direction))) * (1.0 + 0.4 * _SigilLift);
                float3 lightCol = max(L.color, 0.35.xxx);

                // UV layout (hero-solids): flat front view, centre (0.5, 0.5), outer edge at radius 0.5 -> r 0..1.
                float2 d = i.uv - 0.5;
                float r = length(d) * 2.0;
                float band = smoothstep(0.90, 0.985, r) + 0.6 * (1.0 - smoothstep(_RingInner, _RingInner + 0.07, r));
                float edge = saturate(band + fres) * _EdgeStrength * (1.0 + 0.5 * _SigilEdge + 0.3 * _SigilStudio);

                float a = radians(_StreakAngle);
                float s = dot(d, float2(cos(a), sin(a)));
                float streak = exp(-pow((s - 0.13) / 0.035, 2.0)) + 0.6 * exp(-pow((s + 0.04) / 0.016, 2.0));
                streak *= _StreakStrength * saturate(1.0 - pow(r, 6.0));

                float3 H = normalize(L.direction + V);
                float glint = min(pow(saturate(dot(N, H)), 80.0) * _GlintStrength, _GlintMax);

                float3 col = _Tint.rgb * lightCol * lit + _EdgeColor.rgb * edge + streak.xxx * lightCol + glint.xxx;
                float alpha = saturate(_Tint.a + 0.55 * edge + 0.4 * streak + glint);
                if (_Hollow > 0.5)
                {
                    col = lerp(col, float3(0.05, 0.04, 0.06), 0.75) + _RimColor.rgb * fres * 0.8;
                    alpha = saturate(alpha + 0.35);
                }
                col = min(col, _GlintMax.xxx + _Tint.rgb * 0.2);   // no texel above the bloom threshold
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
