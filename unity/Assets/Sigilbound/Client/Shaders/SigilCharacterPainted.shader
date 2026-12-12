// Sigilbound character shading for textured hero art (docs/sigilbound/art/ART_BIBLE.md, section 5):
// the same light model as Sigilbound/Character (wrap diffuse, painterly three-band ramp, cloth sheen,
// element-coloured rim) but reading a hand-painted albedo from UV0 instead of a flat colour, with
//   _MaskMap  R metallic, G ambient occlusion, B glow mask (eyes, runes, gems, trim), A smoothness
//   _BumpMap  tangent-space normal map (optional; the default "bump" texture is flat)
//   _OcclusionMap  baked ambient occlusion in R (optional, bake-maps.mjs; multiplies the mask's G; default white)
//   _GlowColor the glow-mask colour: the hero's glow colour, or red on Hollow enemies (HeroRig)
//   _RidgeColor the glow on mask R: the Titan's crystal ridges when it attacks (TitanBody); black elsewhere
//   _Tint     multiplies the albedo (Hollow enemies are tinted dark violet)
//   _Hollow   1 for Hollow enemy copies of high-detail heroes: the albedo half desaturated and pulled halfway
//             toward deep violet (#2e1f33), in sRGB as the old CPU tint did (HeroModels.HdMaterial)
//   _Cutoff   alpha clip for hair cards, feathers and fringes (0 = opaque)
// No keywords: every map is always sampled, so one variant serves every hero (cheap to warm up).
// Materials are made by Editor/Art/HeroImportPipeline. Falls back to URP Lit.
Shader "Sigilbound/CharacterPainted"
{
    Properties
    {
        _BaseMap ("Albedo (hand-painted)", 2D) = "white" {}
        _BaseColor ("Base colour", Color) = (1, 1, 1, 1)
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _MaskMap ("Mask (R metal, G AO, B glow, A smooth)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _OcclusionMap ("AO map (R)", 2D) = "white" {}
        _BumpScale ("Normal strength", Range(0, 2)) = 1
        _Metallic ("Metallic scale", Range(0, 1)) = 1
        _Smoothness ("Smoothness scale", Range(0, 1)) = 0.5
        _OcclusionStrength ("AO strength", Range(0, 1)) = 1
        // --- metal reflection (character TD 2026-11-28): a procedural studio environment seen in the reflection,
        // weighted by mask R (metal) and A (smoothness); 0 = off (Titan, Low quality). ---
        _EnvStrength ("Metal reflection strength", Range(0, 2)) = 0
        _EnvSky ("Metal reflection sky", Color) = (1.0, 0.97, 0.9, 1)
        _EnvGround ("Metal reflection ground", Color) = (0.16, 0.13, 0.12, 1)
        // --- end metal reflection ---
        _Wrap ("Wrap lighting", Range(0, 1)) = 0.3
        _Ramp ("Painterly ramp", Range(0, 1)) = 0.35
        [HDR] _RimColor ("Rim colour (element)", Color) = (0.62, 0.7, 1, 1)
        _Rim ("Rim strength", Range(0, 2)) = 0.7
        _Sheen ("Cloth sheen", Range(0, 1)) = 0.15
        [HDR] _GlowColor ("Glow mask colour", Color) = (0, 0, 0, 1)
        [HDR] _RidgeColor ("Ridge glow (mask R, the Titan's crystals)", Color) = (0, 0, 0, 1)
        _Cutoff ("Alpha clip", Range(0, 1)) = 0
        _Hollow ("Hollow tint", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _Tint;
            float4 _MaskMap_ST;
            float4 _BumpMap_ST;
            float _BumpScale;
            float _Metallic;
            float _Smoothness;
            float _EnvStrength; float4 _EnvSky; float4 _EnvGround; // metal reflection
            float _OcclusionStrength;
            float _Wrap;
            float _Ramp;
            float4 _RimColor;
            float _Rim;
            float _Sheen;
            float4 _GlowColor;
            float4 _RidgeColor;
            float _Cutoff;
            float _Cull;
            float _Hollow;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            // Step 151 night lights: per-pixel URP additional lights (torches, braziers, the lighthouse beam). One keyword;
            // the loop only adds light when _SigilExtraLights > 0 (night lighting option B/C), so day battles look the same.
            #pragma multi_compile _ _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
            // The real sky's front fill (Client/Arena: from behind the camera; black under authored light, so no change).
            float4 _SigilFillDir; float4 _SigilFillColor;
            // Night lights (Client/NightLights, step 151): 0 = heroes ignore additional lights (as before), 1 = full.
            float _SigilExtraLights;
            // Night edge glow (Client/NightLights, step 151): extra element-colour rim all round the silhouette at night.
            // 0 by day, so day battles look the same.
            float _SigilNightRim;
            // Dark heroes in every light (Core/BattleLight, Client/Arena): a key-side edge light by mood (0 at night and on the
            // Titan) and a lift of the darkest albedo toward a readable charcoal, hue kept (0 = off, as before).
            float _SigilEdge; float _SigilLift;
            // Night metal (owner must-fix 2026-12-02: Ulfgar's blade turned white at night): 1 on night stops (Client/NightLights),
            // 0 by day and when never set. The metal terms below are a fixed warm studio light; at night they become a faint
            // moonlit blue, or steel glares white against a dark scene.
            float _SigilEnvNight;
            // Smoke-tour A/B only (ShotsMode MapsTour): 1 draws the pre-step-154 look (the mesh's constant tangent, no AO map)
            // so one build shoots matched before/after frames. 0 in play: Shader.SetGlobalFloat is never called outside the tour.
            float _SigilPre154;
            // Smoke-tour debug view only (ShotsMode DebugViews, Morwenna's arm notch, L328): set per renderer by a
            // MaterialPropertyBlock for a few shots and put back to 0 after them; never set in play. 0 = normal look,
            // 1 = albedo only (before the dark lift), 2 = N.L only, 3 = final minus the rim, night-rim and edge terms,
            // 4 = flat magenta (which pixels this material draws at all). A uniform branch: no per-pixel divergence.
            float _SigilDebugView;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Ramp(float d)
            {
                return 0.05 + 0.45 * smoothstep(0.03, 0.17, d) + 0.42 * smoothstep(0.42, 0.6, d) + 0.08 * smoothstep(0.86, 0.98, d);
            }

            half4 Frag(Varyings i, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                float4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(base.a - _Cutoff);
                float4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                // Two-sided heroes (Client/TwoSided.cs sets Cull Off for single-layer shells: capes, hems, half-shell legs):
                // a back face is lit as the inside of the cloth, so its normal is flipped. With the default Cull Back every
                // pixel is a front face and this changes nothing. The UV-derivative frame below follows n0, so the normal
                // map flips with it.
                float3 n0 = normalize(i.normalWS) * (frontFace ? 1.0 : -1.0);
                // Tangent frame from the UV derivatives ("cotangent frame", PLAN step 154). The hero GLBs carry no
                // TANGENT and glTFast makes none without a glTF material, so the mesh tangent was a constant: every
                // normal map was applied turned by its UV island's angle. +X = +U, +Y = +V (the OpenGL convention
                // Blender bakes in and bake-maps.mjs derives in); mirrored islands come out right by themselves.
                float3 dp1 = ddx(i.positionWS), dp2 = ddy(i.positionWS);
                float2 duv1 = ddx(i.uv), duv2 = ddy(i.uv);
                float3 dp2perp = cross(dp2, n0), dp1perp = cross(n0, dp1);
                float3 t = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 b = dp2perp * duv1.y + dp1perp * duv2.y;
                float invmax = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-30));
                t *= invmax; b *= invmax;
                float3 tOld = normalize(i.tangentWS.xyz - n0 * dot(i.tangentWS.xyz, n0));
                t = lerp(t, tOld, _SigilPre154); b = lerp(b, cross(n0, tOld) * i.tangentWS.w, _SigilPre154);
                float3 n = normalize(nTS.x * t + nTS.y * b + nTS.z * n0);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                if (_Hollow > 0.5)
                {
                    float3 s = pow(max(base.rgb, 0.0), 1.0 / 2.2); // to gamma (close to sRGB) and back
                    float g = dot(s, float3(0.3, 0.6, 0.1));
                    base.rgb = pow(((s + g) * 0.5 + float3(0.180, 0.122, 0.2)) * 0.5, 2.2);
                }
                float3 albedo = base.rgb * _Tint.rgb;
                float3 albedoRaw = albedo;   // debug view 1
                if (_Hollow < 0.5)
                {   // midtone lift: only albedo darker than 0.25 luma rises (BattleLight.Lifted)
                    float lum = max(dot(albedo, float3(0.2126, 0.7152, 0.0722)), 1e-4);
                    float lt = lum + _SigilLift * saturate(1.0 - lum / 0.25) * 0.25;
                    float ls = min(lt / lum, 3.0);
                    albedo = albedo * ls + (lt - lum * ls);
                }
                float metal = mask.r * _Metallic;
                float smooth = mask.a * _Smoothness;
                float ao = lerp(1.0, mask.g * lerp(SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).r, 1.0, _SigilPre154), _OcclusionStrength);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(n, light.direction);
                float wrapped = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                float diffuse = lerp(wrapped, Ramp(wrapped), _Ramp);
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                float3 diffuseCol = albedo * (1.0 - metal * 0.85);
                float3 col = diffuseCol * light.color * diffuse * atten;
                col += diffuseCol * SampleSH(n) * ao;
                col += diffuseCol * _SigilFillColor.rgb * saturate((dot(n, _SigilFillDir.xyz) + _Wrap) / (1.0 + _Wrap)) * ao;
            #if defined(_ADDITIONAL_LIGHTS)
                // Additional lights (step 151): wrap diffuse only, no shadows or specular, to stay cheap on phones.
                uint extraCount = _SigilExtraLights > 0 ? GetAdditionalLightsCount() : 0u;
                for (uint li = 0u; li < extraCount; ++li)
                {
                    Light al = GetAdditionalLight(li, i.positionWS);
                    float aw = saturate((dot(n, al.direction) + _Wrap) / (1.0 + _Wrap));
                    col += diffuseCol * al.color * (aw * al.distanceAttenuation * _SigilExtraLights) * ao;
                }
            #endif

                float3 h = normalize(light.direction + v);
                float specPow = exp2(2.0 + smooth * 9.0);
                float spec = pow(saturate(dot(n, h)), specPow) * smooth * (specPow + 8.0) / 64.0;
                float3 specCol = lerp(float3(0.04, 0.04, 0.04), albedo, metal);
                col += specCol * light.color * spec * atten * saturate(ndl * 4.0);
                float3 envNight = lerp(float3(1.0, 1.0, 1.0), float3(0.16, 0.19, 0.27), _SigilEnvNight);
                col += albedo * metal * lerp(float3(0.29, 0.23, 0.19), float3(0.81, 0.88, 1.0), n.y * 0.5 + 0.5) * 0.25 * ao * envNight;
                // --- metal reflection: a studio environment in the reflected direction (bright sky, a hot horizon
                // band, dark ground), tinted by the metal's own colour; cloth and skin (mask R 0) get nothing. ---
                {
                    float3 r = reflect(-v, n);
                    float up = r.y * 0.5 + 0.5;
                    float3 env = lerp(_EnvGround.rgb, _EnvSky.rgb, smoothstep(0.35, 0.75, up));
                    env += _EnvSky.rgb * 1.2 * pow(saturate(1.0 - abs(r.y - 0.12) * 4.0), 4.0);
                    env *= envNight;
                    float fres = 0.6 + 0.4 * pow(1.0 - saturate(dot(n, v)), 3.0);
                    col += lerp(float3(0.04, 0.04, 0.04), albedo, metal) * env * fres * metal * (0.3 + 0.7 * smooth) * _EnvStrength * ao;
                }
                // --- end metal reflection ---

                float nv = saturate(dot(n, v));
                col += albedo * _Sheen * (1.0 - metal) * pow(1.0 - nv, 3.0) * 0.6 * light.color;
                float rim = smoothstep(0.5, 0.95, 1.0 - nv) * (0.45 + 0.55 * saturate(n.y + 0.4));
                float3 rimTerms = _RimColor.rgb * _Rim * rim;
                rimTerms += _RimColor.rgb * (_SigilNightRim * smoothstep(0.3, 0.9, 1.0 - nv));
                // key-side edge light: the sun's colour on the lit edge of the silhouette, added so it shows on black cloth
                rimTerms += light.color * (_SigilEdge * 0.6 * smoothstep(0.45, 0.95, 1.0 - nv) * saturate(dot(n, light.direction) + 0.35));
                col += rimTerms;

                col += _GlowColor.rgb * mask.b;
                col += _RidgeColor.rgb * mask.r;   // the Titan's crystal ridges (black on every other hero: their mask R is 0)
                if (_SigilDebugView > 0.5)   // smoke-tour debug views (see _SigilDebugView above), unlit and unfogged
                {
                    if (_SigilDebugView < 1.5) return half4(albedoRaw, 1.0);
                    if (_SigilDebugView < 2.5) return half4(saturate(ndl).xxx, 1.0);
                    if (_SigilDebugView < 3.5) return half4(col - rimTerms, 1.0);
                    return half4(1.0, 0.0, 1.0, 1.0);
                }
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;

            struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct ShadowVaryings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }
            half4 ShadowFrag(ShadowVaryings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthAttributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct DepthVaryings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            DepthVaryings DepthVert(DepthAttributes input) { DepthVaryings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); o.uv = TRANSFORM_TEX(input.uv, _BaseMap); return o; }
            half4 DepthFrag(DepthVaryings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
