// The sea, the marsh and the harbour (owner's 22-point review 2026-12-31: Gerstner waves, caustics, reflections). The painted water
// (SceneryPaint.Water) stays its colour, from the shallows to the haze; this makes it move and answer the light:
//   - three Gerstner waves rolling to the shore, lower in the shallows, never under the ground;
//   - the sky mirrored in it, more the flatter it is seen (Fresnel), worked out from the painted sky's two colours. A planar
//     reflection would draw the whole scene a second time, more than a phone's fight can pay;
//   - the sun's or moon's glitter;
//   - caustics, the net of light on the bottom, in the shallows;
//   - foam that runs up the sand and back.
// One pass, no texture but the paint, no keyword of its own. Medium and up; Low keeps URP Lit and the painted foam.
// In UrpSetup's always-included list (found by name at run time). _SBWind 0 (Reduce motion) holds it still.
Shader "Sigilbound/Water"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painted colour", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Foam ("Foam", Color) = (0.9, 0.95, 0.95, 1)
        _SkyTop ("Sky overhead", Color) = (0.3, 0.5, 0.8, 1)
        _SkyLow ("Sky at the horizon", Color) = (0.7, 0.8, 0.9, 1)
        _SunDir ("Toward the sun or moon", Vector) = (0, 0.5, 1, 0)
        _SunColor ("Glitter", Color) = (1, 0.95, 0.85, 1)
        _Caustic ("Caustics", Range(0, 2)) = 1
        _Wave ("Wave height", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _Foam;
                float4 _SkyTop;
                float4 _SkyLow;
                float4 _SunDir;
                float4 _SunColor;
                float _Caustic;
                float _Wave;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float _SBWind;   // global (Client/SurfaceKit): 0 = still

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 shore : TEXCOORD1; };   // shore.x = metres past the waterline
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 positionWS : TEXCOORD1;   // w = fog
                float4 slope : TEXCOORD2;        // xz = the waves' slope, y = height 0..1, w = metres past the waterline
            };

            // One Gerstner wave: the water moves in circles, so crests are sharp and troughs wide.
            void Gerstner(float2 dir, float len, float amp, float speed, float2 p, float t, inout float3 off, inout float2 slope)
            {
                float k = 6.28318 / len, f = k * dot(dir, p) - t * speed * k;
                float s = sin(f), c = cos(f);
                off += float3(dir.x * amp * 1.6 * c, amp * s, dir.y * amp * 1.6 * c);
                slope += dir * (k * amp * c);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y * _SBWind, far1 = smoothstep(0.0, 6.0, v.shore.x), amp = lerp(0.22, 1.0, far1) * _Wave;
                float3 off = 0; float2 slope = 0;
                Gerstner(float2(0.196, -0.981), 6.4, 0.046, 1.5, ws.xz, t, off, slope);
                Gerstner(float2(-0.447, -0.894), 3.9, 0.026, 1.1, ws.xz, t, off, slope);
                Gerstner(float2(0.600, -0.800), 2.3, 0.013, 0.8, ws.xz, t, off, slope);
                ws += off * amp; ws.y += 0.06 * far1 * _Wave;   // the mean rises with the waves: a trough never cuts the ground
                o.positionCS = TransformWorldToHClip(ws);
                o.positionWS = float4(ws, ComputeFogFactor(o.positionCS.z));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.slope = float4(slope.x * amp, saturate(off.y / 0.085 * 0.5 + 0.5), slope.y * amp, v.shore.x);
                return o;
            }

            // The net of light: two folded sine fields sharpened where they meet.
            float Net(float2 p, float t)
            {
                float2 q = p; float c = 0;
                for (int k = 0; k < 3; k++)
                {
                    float a = t * (1.0 - 0.27 * k);
                    q = p + float2(cos(a - q.x) + sin(a + q.y), sin(a - q.y) + cos(a + q.x));
                    c += 1.0 / max(length(float2(p.x / (sin(q.x + a) * 200.0 + 1e-3), p.y / (cos(q.y + a) * 200.0 + 1e-3))), 1e-3);
                }
                return c;
            }
            float Hash(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            // Smooth noise and its slope in one go: x = value 0..1, yz = slope.
            float3 Noise(float2 p)
            {
                float2 c = floor(p), f = p - c, u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
                float a = Hash(c), b = Hash(c + float2(1, 0)), d = Hash(c + float2(0, 1)), e = Hash(c + float2(1, 1));
                float k = a - b - d + e;
                return float3(a + (b - a) * u.x + (d - a) * u.y + k * u.x * u.y, du * (float2(b - a, d - a) + k * u.yx));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 ws = i.positionWS.xyz; float t = _Time.y * _SBWind, edge = i.slope.w;
                float3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float3 v = GetWorldSpaceNormalizeViewDir(ws);
                // small ripples on the waves, gone where they would be finer than the picture
                float px = max(fwidth(ws.x), fwidth(ws.z)), fine = saturate(1.2 - px * 6.0);
                float2 p = ws.xz;
                float3 a1 = Noise(p * float2(1.1, 2.0) + float2(0.35, 0.60) * t), a2 = Noise(p.yx * float2(3.6, 2.3) + float2(-0.70, 0.45) * t);
                float2 slope = i.slope.xz + (a1.yz * float2(1.1, 2.0) * 0.045 + a2.zy * float2(2.3, 3.6) * 0.022) * fine;
                float3 n = normalize(float3(-slope.x, 1, -slope.y));

                Light sun = GetMainLight();
                float3 light = sun.color * saturate(dot(n, sun.direction)) + SampleSH(n);
                float shallow = smoothstep(3.6, 0.3, edge), crest = smoothstep(0.55, 1.0, i.slope.y) * smoothstep(1.5, 6.0, edge);
                float3 c = paint * light * (1.0 + 0.35 * crest);   // light through a crest
                // caustics on the bottom
                float net = saturate(pow(abs(1.17 - pow(abs(Net(fmod(p * 1.9 + slope * 1.5, 6.28318) - 250.0, t * 0.55 + 23.0) / 15.0), 1.4)), 8.0));
                c += (paint * 0.8 + 0.05) * light * (net * shallow * fine * _Caustic);

                // the sky in the water
                float3 r = reflect(-v, n); r.y = abs(r.y);
                float ndv = saturate(dot(n, v)), fres = 0.03 + 0.97 * pow(1.0 - ndv, 4.0);
                float3 sky = lerp(_SkyLow.rgb, _SkyTop.rgb, smoothstep(0.0, 0.6, r.y));
                c = lerp(c, sky, min(fres * 1.5, 0.5) * smoothstep(0.0, 1.2, edge));
                // glitter: a soft sheen under the sun or moon, and sparks where a small facet turns to it
                float toward = saturate(dot(r, normalize(_SunDir.xyz)));
                float spark = Noise(p * float2(7.0, 15.0) + float2(1.3, -0.9) * t).x * Noise(p * float2(11.0, 6.0) - float2(0.8, 1.7) * t).x;
                c += _SunColor.rgb * (pow(toward, 14.0) * 0.07 + pow(toward, 26.0) * smoothstep(0.5, 0.8, spark) * 0.4 * fine);

                // foam: a lace line that runs up the sand and back, a second one following, and flecks on the crests
                float lace = saturate(Noise(p * 2.3 + slope * 2.0 + t * 0.12).x * 0.65 + Noise(p * 6.1 - t * 0.2).x * 0.5);
                float run = 0.30 + 0.20 * sin(t * 0.8 + p.x * 0.31) + 0.08 * sin(t * 1.3 - p.x * 0.83), back = 1.35 + 0.35 * sin(t * 0.55 + p.x * 0.23 + 1.4);
                float foam = smoothstep(run + 0.22, run - 0.1, edge) * (0.45 + 0.55 * lace);
                foam = max(foam, smoothstep(0.32, 0.0, abs(edge - back)) * smoothstep(0.5, 0.8, lace) * 0.5);
                foam = max(foam, crest * smoothstep(0.7, 0.9, lace) * 0.3);
                c = lerp(c, _Foam.rgb * light, foam * _Foam.a);

                c = MixFog(c, i.positionWS.w);
                return half4(c, 1);
            }
            ENDHLSL
        }

        // Depth for the tiers whose camera asks for it: the same waves are not worth a second copy at 2 cm, the still surface does.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 DepthVert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 DepthFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
    // Off, not Lit: this shader is always included, and Unity then builds every variant of the fallback too (L537).
    FallBack Off
}
