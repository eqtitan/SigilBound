// The battlefield's surfaces (docs/sigilbound/art/SCENERY.md section 9; Client/SurfaceKit sets it up, Core/Surfaces has the data).
// The painted textures stay the colour of everything: _BaseMap is the painted ground or the props' colour ramp, lit by URP's
// own PBR exactly as URP Lit drew it. This adds what the paint cannot hold, from tiling surfaces authored at 2K:
//   ground (_SB_GROUND): two surfaces over world x, z, the base and the worn road and ring, mixed by the painted ground's
//          alpha and by their own heights (grass creeps between stones), broken up at a second scale so no tile repeats;
//   props:  one of rock, stone, bark or wood by the ramp's alpha (class / 4), read from three sides, so no prop needs UVs;
//   glow   (_EMISSION): props with a landmark's glow map on top (a shard, fire, a lit window);
//   leaves (_SB_LEAF): the same material with cut-out leaf cards (TEXCOORD1: atlas u, v, sway, leaf), lit through from behind
//          and moving in the wind (_SBWind: 0 = still, Reduce motion).
// A packed surface texture: R value (0.5 = the paint unchanged), G normal y, B height, A normal x. One read per layer.
// Medium and up; Low keeps URP Lit. In UrpSetup's always-included list (found by name at run time).
Shader "Sigilbound/Scenery"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painted colour", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        [HDR] _EmissionColor ("Glow (landmarks)", Color) = (0, 0, 0, 0)
        _EmissionMap ("Glow map (landmarks)", 2D) = "black" {}
        _Surf0 ("Ground base / rock", 2D) = "grey" {}
        _Surf1 ("Ground worn / stone", 2D) = "grey" {}
        _Surf2 ("Bark", 2D) = "grey" {}
        _Surf3 ("Wood", 2D) = "grey" {}
        _LeafMap ("Leaf atlas", 2D) = "white" {}
        _Tiles ("Metres per tile (four surfaces)", Vector) = (3, 3, 1, 1)
        _Relief ("Normal strength", Float) = 1
        _Wet ("Water in the hollows", Range(0, 1)) = 0
        _LeafShift ("Atlas shift (blossom)", Float) = 0
        _ClassOn ("Props: alpha is the surface class", Float) = 1
        _LeafGain ("Leaf brightness over the paint", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _Tiles;
            float _Smoothness;
            float _Relief;
            float _Wet;
            float _LeafShift;
            float _ClassOn;
            float _LeafGain;
            float _Cull;
        CBUFFER_END

        TEXTURE2D(_LeafMap); SAMPLER(sampler_LeafMap);
        float _SBWind;   // global (Client/SurfaceKit): 1 = the wind blows, 0 = still
        float _SBCloud;  // global (Client/SurfaceKit): how much light a cloud's shadow takes, 0 = no clouds

        // Clouds' shadows, 8 to 20 m across, drifting with the wind at about a metre a second. Sines only: no texture, no branch.
        float CloudLight(float2 p)
        {
            float2 q = p * 0.16 - _Time.y * float2(0.15, 0.09);
            q += float2(sin(q.y * 1.31 + 1.7), sin(q.x * 1.13 + 0.4)) * 0.9;
            float c = sin(q.x * 1.27) * sin(q.y * 1.09 + 0.8) + 0.35 * sin(q.x * 2.9 + q.y * 1.7);
            return 1.0 - _SBCloud * smoothstep(-0.05, 0.75, c);
        }

        // The wind: a slow lean that rolls across the field and a quick flutter, both growing with the card's own sway (0 at a root).
        float3 Wind(float3 ws, float sway)
        {
            float t = _Time.y;
            float gust = sin(t * 0.9 + ws.x * 0.22 + ws.z * 0.31) * 0.6 + sin(t * 1.7 + ws.x * 0.51 - ws.z * 0.17) * 0.4;
            float quick = sin(t * 5.3 + dot(ws, float3(3.1, 2.3, 2.7)));
            return ws + float3(0.075 * gust + 0.014 * quick, 0.012 * quick, 0.045 * gust - 0.012 * quick) * (sway * _SBWind);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _SB_GROUND _SB_LEAF _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);   // read with _BaseMap's sampler
            TEXTURE2D(_Surf0); SAMPLER(sampler_Surf0);
            TEXTURE2D(_Surf1); TEXTURE2D(_Surf2); TEXTURE2D(_Surf3);   // all four read with _Surf0's sampler

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 card : TEXCOORD1;   // atlas u, v, sway, leaf (all 0 on props without leaves)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 posT : TEXCOORD3;    // where the props' surface is read (own space, in metres); w = fog
                float3 normalT : TEXCOORD4;
                float3 card : TEXCOORD5;    // atlas u, v, leaf
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            #if defined(_SB_LEAF)
                ws = Wind(ws, v.card.z);
            #endif
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                // props read their surface in their own space, so a swaying or falling piece carries it along
                float3 scale = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                o.posT = float4(v.positionOS.xyz * scale, ComputeFogFactor(o.positionCS.z));
                o.normalT = v.normalOS;
                o.card = float3(v.card.x + _LeafShift * step(v.card.y, 0.5), v.card.y, v.card.w);
                return o;
            }

            // A packed read's bend, as an offset on a plane's two axes.
            float2 Bend(half4 s) { return (s.ag * 2.0 - 1.0) * _Relief; }

            half4 Pick(int k, float2 uv, float2 dx, float2 dy)
            {
                if (k == 1) return SAMPLE_TEXTURE2D_GRAD(_Surf0, sampler_Surf0, uv, dx, dy);
                if (k == 2) return SAMPLE_TEXTURE2D_GRAD(_Surf1, sampler_Surf0, uv, dx, dy);
                if (k == 3) return SAMPLE_TEXTURE2D_GRAD(_Surf2, sampler_Surf0, uv, dx, dy);
                return SAMPLE_TEXTURE2D_GRAD(_Surf3, sampler_Surf0, uv, dx, dy);
            }

            // value (1 = the paint unchanged), height, and the bent normal
            void Ground(float3 ws, float worn, inout float3 n, out float value, out float height)
            {
                float2 p = ws.xz;
                float2 far2 = float2(p.x * 0.819 - p.y * 0.574, p.x * 0.574 + p.y * 0.819);   // a second look at the base, turned 35 degrees and 3.7 times larger
                half4 a = SAMPLE_TEXTURE2D(_Surf0, sampler_Surf0, p / _Tiles.x);
                half4 m = SAMPLE_TEXTURE2D(_Surf0, sampler_Surf0, far2 / (_Tiles.x * 3.7) + 0.31);
                half4 b = SAMPLE_TEXTURE2D(_Surf1, sampler_Surf0, p / _Tiles.y + 0.17);
                // the higher surface wins along the border: pebbles poke out of the grass, grass fills the cracks
                float w = saturate((worn * 2.0 - 1.0 + (b.b - a.b) * 0.7 + (m.r - 0.5) * 0.5) * 2.2 + 0.5);
                half4 s = lerp(a, b, w);
                value = s.r * 2.0 * lerp(0.78, 1.22, m.r);
                height = s.b;
                float2 d = Bend(s) + Bend(m) * 0.35;
                n = SafeNormalize(n + float3(d.x, 0, d.y));
            }

            // Never call this inside a branch on the class. Where two neighbouring pixels wear different classes (a landmark's painted
            // stone meets its plain paint), a read that only one of them makes can come back as not-a-number, and bloom turns the
            // screen white (L538). Passing the derivatives in is not enough: the compiler moves them back into the branch.
            void Prop(float3 p, float3 dpx, float3 dpy, float3 nT, int k, inout float3 n, out float value, out float height)
            {
                float tile = k == 1 ? _Tiles.x : k == 2 ? _Tiles.y : k == 3 ? _Tiles.z : _Tiles.w; tile = max(tile, 1e-3);
                p /= tile;
                float3 w = pow(abs(nT), 4.0); w /= max(w.x + w.y + w.z, 1e-4);
                float3 dx = dpx / tile, dy = dpy / tile;
                // a side that hardly shows is not read: most of a prop's pixels then cost one or two reads, not three
                w = max(w - 0.06, 0); w /= max(w.x + w.y + w.z, 1e-4);
                half4 flat4 = half4(0.5, 0.5, 0.5, 0.5), x = flat4, y = flat4, z = flat4;
                if (w.x > 0) x = Pick(k, p.zy, dx.zy, dy.zy);
                if (w.y > 0) y = Pick(k, p.xz, dx.xz, dy.xz);
                if (w.z > 0) z = Pick(k, p.xy, dx.xy, dy.xy);
                x = saturate(x); y = saturate(y); z = saturate(z);
                half4 s = x * w.x + y * w.y + z * w.z;
                value = s.r * 2.0; height = s.b;
                float2 bx = Bend(x) * w.x, by = Bend(y) * w.y, bz = Bend(z) * w.z;
                float3 d = float3(by.x + bz.x, bx.y + bz.y, bx.x + by.y);
                n = SafeNormalize(n + TransformObjectToWorldDir(d, false) * (1.0 / max(length(unity_ObjectToWorld._m00_m10_m20), 1e-4)));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 albedo = paint.rgb * _BaseColor.rgb;
                float3 n = SafeNormalize(i.normalWS);   // two opposed corners can meet in a zero normal
                float3 dpx = ddx(i.posT.xyz), dpy = ddy(i.posT.xyz);
                float value = 1, height = 0.5, cover = 1, through = 0, gloss = _Smoothness, occ = 1;
            #if defined(_SB_LEAF)
                bool leaf = i.card.z > 0.5;
                if (leaf)
                {
                    half4 l = SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, i.card.xy);
                    cover = saturate((l.a - 0.42) / max(fwidth(l.a), 1e-3) + 0.5);
                    clip(cover - 0.3);
                    value = (0.35 + 1.45 * l.r) * _LeafGain;
                    through = l.g;
                }
                else
            #endif
                {
            #if defined(_SB_GROUND)
                    Ground(i.positionWS, paint.a, n, value, height);
                    // the hollows of wet ground hold water: dark, flat and glossy
                    float pool = smoothstep(0.42, 0.22, height) * _Wet;
                    albedo *= 1.0 - 0.3 * pool; gloss = lerp(_Smoothness + 0.12 * _Wet, 0.72, pool); n = normalize(lerp(n, float3(0, 1, 0), pool * 0.8));
                    occ = lerp(0.72, 1.0, smoothstep(0.05, 0.5, height));
            #else
                    int k = (int)round(paint.a * 4.0 * _ClassOn);
                    float on = k > 0 ? 1 : 0, v; float3 bent = n;   // plain paint (class 0) reads too and throws it away: no branch here
                    Prop(i.posT.xyz, dpx, dpy, SafeNormalize(i.normalT), k, bent, v, height);
                    n = lerp(n, bent, on); value = lerp(1.0, v, on);
                    occ = lerp(1.0, lerp(0.65, 1.0, smoothstep(0.05, 0.5, height)), on); gloss = _Smoothness + 0.12 * height * on;
            #if defined(_EMISSION)
                    gloss = lerp(gloss, 0.72, smoothstep(0.05, 0.09, paint.a) * (1.0 - on));   // a landmark's crystal (SceneryPaint.GlassAlpha)
            #endif
            #endif
                }
                albedo *= value * CloudLight(i.positionWS.xz);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.normalWS = n;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.posT.w;
                input.bakedGI = SampleSH(n);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(albedo);
                s.smoothness = gloss;
                s.occlusion = occ;
                s.alpha = 1;
                half4 c = UniversalFragmentPBR(input, s);
            #if defined(_SB_LEAF)
                if (leaf)
                {
                    // light through the leaf: from behind the crown, strongest looking toward the sun
                    Light sun = GetMainLight(input.shadowCoord);
                    float back = saturate(dot(-n, sun.direction)) * 0.45 + pow(saturate(dot(-input.viewDirectionWS, sun.direction)), 4.0) * 0.55;
                    c.rgb += albedo * sun.color * (back * through * lerp(0.35, 1.0, sun.shadowAttenuation) * 0.6);
                }
            #endif
            #if defined(_EMISSION)
                c.rgb += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).rgb * _EmissionColor.rgb;
            #endif
                c.rgb = MixFog(c.rgb, input.fogCoord);
                return half4(c.rgb, cover);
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
            #pragma multi_compile_local _ _SB_LEAF
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection; // set by URP for the directional light being rendered

            struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 card : TEXCOORD1; };
            struct ShadowVaryings { float4 positionCS : SV_POSITION; float3 card : TEXCOORD0; };

            ShadowVaryings ShadowVert(ShadowAttributes v)
            {
                ShadowVaryings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            #if defined(_SB_LEAF)
                ws = Wind(ws, v.card.z);
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(v.normalOS), _LightDirection));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                o.card = float3(v.card.x + _LeafShift * step(v.card.y, 0.5), v.card.y, v.card.w);
                return o;
            }
            half4 ShadowFrag(ShadowVaryings i) : SV_Target
            {
            #if defined(_SB_LEAF)
                if (i.card.z > 0.5) clip(SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, i.card.xy).a - 0.42);
            #endif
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
            #pragma multi_compile_local _ _SB_LEAF

            struct DepthAttributes { float4 positionOS : POSITION; float4 card : TEXCOORD1; };
            struct DepthVaryings { float4 positionCS : SV_POSITION; float3 card : TEXCOORD0; };
            DepthVaryings DepthVert(DepthAttributes v)
            {
                DepthVaryings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            #if defined(_SB_LEAF)
                ws = Wind(ws, v.card.z);
            #endif
                o.positionCS = TransformWorldToHClip(ws);
                o.card = float3(v.card.x + _LeafShift * step(v.card.y, 0.5), v.card.y, v.card.w);
                return o;
            }
            half4 DepthFrag(DepthVaryings i) : SV_Target
            {
            #if defined(_SB_LEAF)
                if (i.card.z > 0.5) clip(SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, i.card.xy).a - 0.42);
            #endif
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    // Off, not Lit: this shader is always included, and Unity then builds every variant of the fallback too (589,824; L537).
    FallBack Off
}
