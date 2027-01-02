// The baked backdrop's sky and hills (Client/BackdropKit.cs), all the way round the arena: unlit, no fog (its haze is
// its own), no depth write, one texture read. The sheets hold light and coverage only (Tools~/backdrops); the colours come from the
// hour's sky, so one sheet serves day, sunset and night.
//   _Kind 0, the sky:   SceneryPaint.Dome's own gradient (its vertex colours, linear), with drifting clouds (R = light, A = coverage)
//                       read by the direction from the eye: as far away as real ones, never stretched, no seam.
//   _Kind 1, a range:   R = light, G = the land's second material (trees, water), B = its accent (stone, snow, glass, fire), A = silhouette; hazed by distance and at its foot.
Shader "Sigilbound/Backdrop"
{
    Properties
    {
        _MainTex ("Sheet", 2D) = "black" {}
        _BaseColor ("Lift (the lair reveal)", Color) = (1, 1, 1, 1)
        _Kind ("0 sky, 1 hills", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
        _Top ("Zenith, or trees lit", Color) = (0.2, 0.4, 0.7, 1)
        _Horizon ("Horizon and haze", Color) = (0.7, 0.8, 0.9, 1)
        _Lit ("Cloud lit, or ground lit", Color) = (1, 1, 1, 1)
        _Shade ("Cloud shade, or ground shade", Color) = (0.5, 0.55, 0.65, 1)
        _Shade2 ("Trees in shade", Color) = (0.1, 0.2, 0.2, 1)
        _Accent ("Accent lit", Color) = (1, 1, 1, 1)
        _Accent2 ("Accent in shade", Color) = (0.5, 0.5, 0.5, 1)
        _Shape ("Sky: cloud cover, drift, turn. Hills: repeats, distance haze, foot haze", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _BaseColor, _Top, _Horizon, _Lit, _Shade, _Shade2, _Accent, _Accent2, _Shape;
            float _Kind, _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Backdrop"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 sky : TEXCOORD2; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.uv = i.uv; o.sky = i.color.rgb;
                return o;
            }

            static const float kTopElevation = 0.9599;   // the cloud sheet's top: 55 degrees (Tools~/backdrops/clouds.py)

            half4 Frag(Varyings i) : SV_Target
            {
                float3 c; float a;
                if (_Kind < 0.5)
                {
                    c = i.sky;
                    float3 d = i.ws - _WorldSpaceCameraPos;
                    float el = atan2(d.y, length(d.xz)) / kTopElevation, az = atan2(d.x, d.z) * 0.15915494;
                    // the azimuth jumps where the circle closes: its own gradient would pick the smallest mip there
                    float2 uv = float2(az + _Shape.z + _Time.y * _Shape.y, saturate(el));
                    float2 gx = ddx(uv), gy = ddy(uv); gx.x -= round(gx.x); gy.x -= round(gy.x);
                    half4 s = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, gx, gy);
                    float3 cloud = lerp(_Shade.rgb, _Lit.rgb, s.r);
                    cloud = lerp(_Horizon.rgb, cloud, smoothstep(0.0, 0.2, el) * 0.45 + 0.55);          // low clouds stand in the haze
                    c = lerp(c, cloud, s.a * _Shape.x * (1.0 - smoothstep(0.82, 1.0, el)));
                    a = 1.0;
                }
                else
                {
                    float v = i.uv.y;
                    half4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(i.uv.x * _Shape.x, min(v, 0.998)));
                    c = lerp(lerp(_Shade.rgb, _Shade2.rgb, s.g), lerp(_Lit.rgb, _Top.rgb, s.g), s.r);
                    c = lerp(c, lerp(_Accent2.rgb, _Accent.rgb, s.r), s.b);
                    c = lerp(c, _Horizon.rgb, saturate(_Shape.y + _Shape.z * (1.0 - smoothstep(0.0, 0.5, v))));
                    a = s.a;
                }
                return half4(c * _BaseColor.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
