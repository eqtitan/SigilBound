// The arenas' small creatures and their ground shadows (Client/ArenaLifeView): one mesh for all of them, one draw.
//   colour = vertex colour; its alpha says what the vertex is: 1 a body in the light, 0.5 a body that glows (salamanders, moths),
//   under 0.4 a soft shadow on the ground (the alpha is the shadow's strength).
// Premultiplied blending with depth writes, so solid bodies and see-through shadows share the draw. Two sided: wings are one
// sheet. No textures, no shadow reads, no lights but the sun: cheaper than any prop. Medium and up (Low has no creatures).
Shader "Sigilbound/ArenaLife"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+20" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ArenaLife"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; half fog : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz), n = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                Light sun = GetMainLight();
                // half-wrapped sun and the sky: small shapes keep their form without a shadow side going black
                float3 lit = sun.color * (saturate(dot(n, sun.direction)) * 0.75 + 0.05) + max(SampleSH(n), 0.04);
                lit *= 0.62;   // as bright as the painted props, whose colours are bent down the same way
                float3 body = v.color.rgb * (v.color.a > 0.75 ? lit : 1.6);
                o.color = v.color.a < 0.4 ? half4(0, 0, 0, v.color.a) : half4(body, 1);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                return half4(MixFog(i.color.rgb, i.fog) * i.color.a, i.color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
