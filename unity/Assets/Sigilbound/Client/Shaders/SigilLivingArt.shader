// The paintings on the Battle page's cards, moving (Client/LivingArt.cs, Core/LivingArtRules.cs). Each pass redraws one painting into
// that card's own small texture, which the page then draws like any other picture. One quad, no lights, no keywords.
//   0 Campaign, 1 Hard Campaign, 2 Dungeons, 3 Arena, 4 Titan, 5 any hero's portrait (Events), 6 Low quality: any of the first
//   five with only its lights moving (two texture reads)
// Nothing is laid on top of the painting as a sticker: clouds and smoke are the painting's own pixels carried along (Carried), and
// light only brightens what is painted. _Mask says where (Tools~/skin/living_masks.py):
//             R               G            B (what glows)           A
//   Campaign  sky             ground mist  lantern, windows         -
//   Hard      sky             ground mist  lantern, windows, road   where the lightning is
//   Dungeons  light in door   coins        light on doors and steps ground mist
//   Arena     shaft of light  banners      sand                     blade
//   Titan     smoke           -            lava                     behind the Titan (embers)
// p is a place in the painting: 0-1, y down. Colours are linear. The maths between LIVING ART BEGIN and END is plain enough to run
// as GLSL too: Tools~/skin/living_preview.mjs draws it offline.
Shader "Sigilbound/LivingArt"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "black" {}
        _Mask ("Where things move", 2D) = "black" {}
        _Sky ("What lies behind the keep or the Titan", 2D) = "black" {}
        _Crop ("Part of the painting shown (x, y up, w, h)", Vector) = (0, 0, 1, 1)
        _T ("Seconds", Float) = 0
        _Flash ("Lightning strength (Settings, Flash effects)", Float) = 1
        _Tint ("Mote colour", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Plane" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
        TEXTURE2D(_Sky); SAMPLER(sampler_Sky);
        CBUFFER_START(UnityPerMaterial)
            float4 _Crop;
            float4 _Tint;
            float _T;
            float _Flash;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct V2F { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
        V2F Vert(Attributes v)
        {
            V2F o; o.pos = TransformObjectToHClip(v.positionOS.xyz);
            float2 uv = _Crop.xy + v.uv * _Crop.zw; o.p = float2(uv.x, 1 - uv.y);
            return o;
        }
        #define TEX(t, p, dx, dy) SAMPLE_TEXTURE2D_GRAD(t, sampler##t, float2((p).x, 1 - (p).y), dx, dy).rgb
        #define MASK(p) SAMPLE_TEXTURE2D(_Mask, sampler_Mask, float2((p).x, 1 - (p).y))
        // LIVING ART BEGIN
        float ArtHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float ArtNoise(float2 p)
        {
            float2 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(ArtHash(i), ArtHash(i + float2(1, 0)), f.x), lerp(ArtHash(i + float2(0, 1)), ArtHash(i + float2(1, 1)), f.x), f.y);
        }
        float Blob(float2 p, float2 c, float2 r) { float2 d = (p - c) / r; return exp(-dot(d, d)); }
        // A slow look from side to side: what is near (low in the picture) slides a little against what is far.
        float2 Look(float2 p, float t, float amount) { return float2(p.x + (sin(t * 0.37) + 0.5 * sin(t * 0.23 + 1.0)) * amount * smoothstep(0.42, 1.0, p.y), p.y); }
        // Carried: the painting's own pixels moved along flow for ever. Two copies half a cycle apart, each unseen while it jumps back;
        // the cycle starts at a different moment in every part, so the whole never pulses. Returns the part; a and b are the two places.
        float Carried(float2 p, float2 flow, float t, float secs, out float2 a, out float2 b)
        {
            float k = t / secs + ArtNoise(p * 5.0), u = frac(k), w = frac(k + 0.5);
            a = p - flow * (u - 0.5); b = p - flow * (w - 0.5);
            return abs(2.0 * u - 1.0);
        }
        // Sky or smoke comes from _Sky, which has no keep, Titan or lightning in it to drag along.
        float3 Behind(float2 a, float2 b, float part, float sky, float2 dx, float2 dy)
        {
            return lerp(lerp(TEX(_MainTex, a, dx, dy), TEX(_MainTex, b, dx, dy), part), lerp(TEX(_Sky, a, dx, dy), TEX(_Sky, b, dx, dy), part), smoothstep(0.02, 0.30, sky));
        }
        // Specks of light: one in some squares of a grid whose columns climb at their own speeds. y up is negative speed.
        float Motes(float2 p, float t, float cells, float speed, float size, float share)
        {
            float2 q = p * cells; q.x += 0.35 * sin(t * 0.31 + p.y * 7.0);
            float col = floor(q.x); q.y -= t * speed * cells * (0.6 + 0.8 * ArtHash(float2(col, 7.0)));
            float2 id = float2(col, floor(q.y)), f = frac(q) - 0.5;
            float h = ArtHash(id + 3.0), g = ArtHash(id + 41.0);
            f -= (float2(h, g) - 0.5) * 0.56;
            float d = length(f) / (size * (0.6 + 0.8 * g));
            return step(1.0 - share, ArtHash(id + 17.0)) * saturate(1.0 - d) * saturate(1.0 - d) * (0.55 + 0.45 * sin(t * (1.2 + 2.0 * h) + h * 40.0));
        }
        float Flicker(float t) { return 0.6 * ArtNoise(float2(t * 3.1, 0.5)) + 0.4 * ArtNoise(float2(t * 8.3, 4.5)) - 0.5; }

        float3 Campaign(float2 p, float2 dx, float2 dy)
        {
            float t = _T; p = Look(p, t, 0.006);
            float4 m = MASK(p); float2 a, b;
            float part = Carried(p, float2(0.10 * m.r + 0.075 * m.g, -0.012 * m.r), t, 15.0, a, b);
            float3 c = Behind(a, b, part, m.r, dx, dy);
            // Sun behind the keep: its light swells slowly and the rays turn.
            float2 s = p - float2(0.5, 0.43); float r = length(s), an = atan2(s.x, -s.y);
            float ray = ArtNoise(float2(an * 5.0 + t * 0.10, 2.0)) * ArtNoise(float2(an * 9.0 - t * 0.07, 9.0));
            c += m.r * float3(1.0, 0.56, 0.22) * (smoothstep(0.12, 0.6, ray) * 0.15 * exp(-r * 3.4) + 0.05 * (1.0 + sin(t * 0.5)) * exp(-r * r * 26.0));
            c += m.g * float3(0.20, 0.19, 0.25) * (ArtNoise(p * float2(7.0, 16.0) - float2(t * 0.16, 0.0)) - 0.4) * 0.5;
            float fl = Flicker(t), lamp = Blob(p, float2(0.405, 0.638), float2(0.085, 0.085));
            c *= 1.0 + m.b * (0.25 + 1.1 * fl);
            c += lamp * float3(1.0, 0.50, 0.14) * (0.07 + 0.13 * fl);
            return c + float3(1.0, 0.62, 0.25) * Motes(p, t, 15.0, -0.012, 0.075, 0.30) * smoothstep(0.52, 0.66, p.y) * 0.55;   // fireflies
        }

        // Lightning: a strike and its echo, then dark for some seconds. With the far lightning, at most
        // three short pulses in a second, and the card as a whole never brightens by a tenth of full white.
        float Strike(float t) { return t < 0.0 ? 0.0 : saturate(t * 16.0) * exp(-t * 4.5); }
        float3 Hard(float2 p, float2 dx, float2 dy)
        {
            float t = _T; p = Look(p, t, 0.006);
            float4 m = MASK(p); float2 a, b;
            // The storm turns about its eye, slower further out, and runs into a plain drift at the sides.
            float2 d = (p - float2(0.600, 0.195)) * float2(1.0, 2.3); float r = length(d);
            float2 turn = float2(-d.y, d.x / 2.3) * 1.15 * exp(-r * 2.2);
            float part = Carried(p, m.r * (turn + float2(0.05, 0.0) * smoothstep(0.25, 0.6, r)) + float2(0.075 * m.g, 0.0), t, 11.0, a, b);
            float3 c = Behind(a, b, part, m.r, dx, dy), sky = c;
            float n = floor(t / 6.5), s = t - n * 6.5 - 1.0 - 2.5 * ArtHash(float2(n, 5.0));
            float hit = (Strike(s) + 0.7 * Strike(s - 0.30)) * _Flash;
            float3 bolt = max(TEX(_MainTex, p, dx, dy) - TEX(_Sky, p, dx, dy), 0.0) * m.a;
            c += bolt * lerp(0.85, 0.02 + 1.6 * hit, saturate(_Flash * 4.0));
            float cloud = dot(sky, float3(0.3, 0.5, 0.2)) * 3.0 + 0.04;
            c += m.r * cloud * float3(0.62, 0.34, 1.0) * hit * Blob(p, float2(0.59, 0.22), float2(0.24, 0.16)) * 0.9;
            // Far lightning inside the clouds, somewhere else each time.
            float k = floor(t / 4.3), fs = t - k * 4.3 - 2.0 * ArtHash(float2(k, 11.0));
            c += m.r * cloud * float3(0.50, 0.34, 0.95) * Strike(fs) * _Flash * 0.7 * Blob(p, float2(0.33 + 0.36 * ArtHash(float2(k, 2.0)), 0.10 + 0.22 * ArtHash(float2(k, 3.0))), float2(0.14, 0.07));
            c += (1.0 - m.r) * c * hit * 0.35 * smoothstep(0.75, 0.2, p.y);
            c += m.g * float3(0.17, 0.13, 0.25) * (ArtNoise(p * float2(7.0, 16.0) - float2(t * 0.2, 0.0)) - 0.4) * 0.5;
            float fl = Flicker(t + 31.0), road = smoothstep(0.74, 0.8, p.y);
            c *= 1.0 + m.b * lerp(0.25 + 1.1 * fl, 0.7 + 1.3 * sin(t * 1.3 + p.y * 22.0), road);
            c += Blob(p, float2(0.405, 0.638), float2(0.085, 0.085)) * float3(0.55, 0.20, 1.0) * (0.06 + 0.12 * fl);
            return c;
        }

        float3 Dungeons(float2 p, float2 dx, float2 dy)
        {
            float t = _T; p = Look(p, t, 0.005);
            float4 m = MASK(p); float2 a, b;
            float part = Carried(p, float2(0.05 * m.a, 0.0), t, 9.0, a, b);
            float3 c = lerp(TEX(_MainTex, a, dx, dy), TEX(_MainTex, b, dx, dy), part), gold = float3(1.0, 0.60, 0.20);
            float swell = 0.5 + 0.5 * sin(t * 0.7) * sin(t * 0.31 + 1.0), haze = ArtNoise(p * float2(16.0, 9.0) + float2(t * 0.15, t * 0.42)) * 0.6 + ArtNoise(p * float2(34.0, 18.0) + float2(-t * 0.2, t * 0.7)) * 0.4;
            c += m.r * gold * max(haze - 0.35, -0.05) * 0.55;
            // The light that falls out over the doors and steps moves as if a fire were behind them.
            float fall = ArtNoise(float2((p.x - 0.53) / (0.25 + p.y) * 13.0 + t * 0.28, p.y * 3.0 - t * 0.22));
            c *= 1.0 + m.b * (0.15 + 0.35 * swell + 0.9 * (fall - 0.45) + 0.25 * Flicker(t));
            c += Blob(p, float2(0.535, 0.52), float2(0.10, 0.22)) * gold * (0.03 + 0.07 * swell);
            float2 g = floor(p * 150.0); float tw = ArtHash(g);   // coins catching the light
            c += m.g * step(0.80, tw) * pow(saturate(sin(t * (0.9 + tw) + ArtHash(g + 9.0) * 40.0)), 14.0) * float3(1.0, 0.82, 0.45) * 1.3 * saturate(1.0 - 2.0 * length(frac(p * 150.0) - 0.5));
            float around = Blob(p, float2(0.54, 0.60), float2(0.17, 0.24));
            return c + gold * around * (Motes(p, t, 24.0, -0.020, 0.10, 0.45) + 0.8 * Motes(p + 0.37, t, 38.0, -0.013, 0.11, 0.45)) * 0.9;
        }

        float3 Arena(float2 p, float2 dx, float2 dy)
        {
            float t = _T; p = Look(p, t, 0.005);
            float4 m = MASK(p);
            float2 q = p; q.x += m.g * (0.0055 * sin(t * 1.15 - p.y * 17.0) + 0.003 * sin(t * 1.9 - p.y * 29.0 + p.x * 20.0));
            float3 c = TEX(_MainTex, q, dx, dy), cold = float3(0.42, 0.62, 0.86);
            c *= 1.0 + m.g * 0.45 * sin(t * 1.15 - p.y * 17.0 + 1.2);
            // The shaft: soft bars inside it wander as cloud passes the moon.
            float an = (p.x - 0.355) / (p.y + 0.10);
            float bar = ArtNoise(float2(an * 26.0 + t * 0.20, 1.0)) * 0.6 + ArtNoise(float2(an * 47.0 - t * 0.27, 6.0)) * 0.4, moon = 0.5 + 0.5 * sin(t * 0.45);
            c = c * (1.0 - 0.5 * m.r * saturate(0.42 - bar)) + m.r * cold * (max(bar - 0.42, 0.0) * 0.26 + 0.025 * moon);
            c *= 1.0 + m.b * (0.22 * moon + 0.30 * (ArtNoise(float2(p.x * 9.0 + t * 0.22, p.y * 14.0)) - 0.5));
            float low = Blob(p, float2(0.5, 0.655), float2(0.27, 0.055));
            c += low * float3(0.52, 0.47, 0.38) * max(ArtNoise(p * float2(8.0, 22.0) - float2(t * 0.24, 0.0)) - 0.42, 0.0) * 0.34;
            // A glint runs up the blade, then rests.
            float g = frac(t / 6.0) * 6.0, at = 0.70 - 0.30 * g, on = smoothstep(0.0, 0.15, g) * smoothstep(1.15, 0.9, g), band = (p.y + (p.x - 0.5) * 0.7 - at) * 34.0;
            c += m.a * float3(0.85, 0.93, 1.0) * (exp(-band * band) * on * 1.1 + 0.05 * moon);
            float star = smoothstep(0.75, 0.95, g) * smoothstep(1.6, 1.05, g); float2 e = abs(p - float2(0.4995, 0.392)) * 1024.0;
            c += float3(0.8, 0.9, 1.0) * star * (exp(-e.x * 0.9 - e.y * 0.10) + exp(-e.y * 0.9 - e.x * 0.10)) * 0.9;
            return c + (cold + 0.2) * (m.r * 0.9 + 0.35 * low) * (Motes(p, t, 26.0, 0.012, 0.085, 0.5) + Motes(p + 0.41, t, 41.0, 0.008, 0.10, 0.5)) * 0.8;
        }

        float3 TitanLives(float2 p, float2 dx, float2 dy)
        {
            float t = _T; float2 heart = float2(0.503, 0.475), q = p;
            // Breath: chest and shoulders fill and sink. The swell fades out before the fists, which stay on the ground.
            float br = sin(t * 1.25) + 0.18 * sin(t * 2.5 + 0.6);
            q += (float2(0.5, 0.56) - p) * 0.017 * br * Blob(p, float2(0.5, 0.38), float2(0.30, 0.25));
            q.y += 0.0035 * br * Blob(p, float2(0.5, 0.27), float2(0.17, 0.15));
            float4 m = MASK(q); float2 a, b;
            float core = Blob(q, heart, float2(0.050, 0.055));
            float2 churn = float2(ArtNoise(q * 26.0 + float2(0.0, t * 1.1)), ArtNoise(q * 26.0 + float2(9.0, t * 1.3))) - 0.5;
            q += churn * core * 0.016;
            float part = Carried(q, m.r * float2(0.018, -0.085), t, 10.0, a, b);
            float3 c = Behind(a, b, part, m.r, dx, dy);
            // Each beat of the heart runs out along the cracks.
            float reach = length((q - heart) * float2(1.0, 0.8)), beat = 0.5 + 0.5 * sin(t * 2.1 - reach * 11.0);
            float heat = ArtNoise(q * 15.0 + float2(t * 0.25, -t * 0.5));
            c *= 1.0 + m.b * (1.25 * beat * beat * beat + 0.8 * (heat - 0.5) - 0.28);
            c += float3(1.0, 0.20, 0.03) * (0.055 * beat * beat * Blob(q, heart, float2(0.17, 0.17)));
            c += m.r * c * (ArtNoise(p * 7.0 + float2(0.0, t * 0.35)) - 0.5) * 0.9;
            float fire = Motes(p, t, 17.0, -0.055, 0.075, 0.42) + Motes(p + 0.31, t, 29.0, -0.085, 0.085, 0.36);
            return c + float3(1.0, 0.33, 0.06) * fire * (m.a + 0.18) * smoothstep(0.04, 0.35, p.y) * 1.5;
        }

        // Works for any portrait: the figure (middle) leans against what is behind it, wind-blown motes pass, and light sweeps over.
        float3 Portrait(float2 p, float2 dx, float2 dy)
        {
            float t = _T; float mid = Blob(p, float2(0.5, 0.45), float2(0.36, 0.55)), br = sin(t * 1.2);
            float2 q = 0.5 + (p - 0.5) * 0.965;
            q.x += (0.010 * sin(t * 0.43) + 0.005 * sin(t * 0.29 + 2.0)) * (1.4 * mid - 0.6);
            q.y += 0.0045 * br * Blob(p, float2(0.5, 0.80), float2(0.40, 0.30)) + 0.004 * sin(t * 0.33 + 1.0) * (1.4 * mid - 0.6);
            float3 c = TEX(_MainTex, q, dx, dy);
            float s = frac(t / 8.0) * 2.6 - 0.8, band = (p.x + p.y * 0.38 - s) * 5.5;
            c *= 1.0 + 0.38 * exp(-band * band);
            float2 w = float2(p.y * 0.75 + p.x * 0.16, p.x);   // the wind blows across, a little downhill
            float gust = 0.5 + 0.5 * sin(t * 0.6 + p.y * 3.0), rim = 1.0 - 0.75 * Blob(p, float2(0.5, 0.40), float2(0.20, 0.17));
            float line1 = ArtNoise(float2(w.x * 60.0, p.x * 1.6 - t * 0.85)), line2 = ArtNoise(float2(w.x * 95.0 + 7.0, p.x * 2.1 - t * 1.25));
            c += _Tint.rgb * rim * (smoothstep(0.80, 1.0, line1) + smoothstep(0.84, 1.0, line2)) * gust * 0.16;
            return c + (_Tint.rgb * 0.8 + 0.2) * rim * (Motes(w, t, 11.0, 0.075, 0.060, 0.40) + Motes(w + 0.27, t, 19.0, 0.115, 0.065, 0.35)) * 0.75;
        }
        float3 Calm(float2 p, float2 dx, float2 dy)
        {
            return TEX(_MainTex, p, dx, dy) * (1.0 + MASK(p).b * (0.12 + 0.45 * Flicker(_T * 0.7) + 0.22 * sin(_T * 1.1 - p.y * 9.0)));
        }
        // LIVING ART END
        #define LIVES(name) float4 Frag(V2F i) : SV_Target { float2 dx = ddx(i.p), dy = ddy(i.p); return float4(max(name(i.p, dx, dy), 0.0), 1.0); }
        ENDHLSL

        Pass { Name "Campaign" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(Campaign)
            ENDHLSL }
        Pass { Name "Hard" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(Hard)
            ENDHLSL }
        Pass { Name "Dungeons" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(Dungeons)
            ENDHLSL }
        Pass { Name "Arena" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(Arena)
            ENDHLSL }
        Pass { Name "Titan" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(TitanLives)
            ENDHLSL }
        Pass { Name "Portrait" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(Portrait)
            ENDHLSL }
        Pass { Name "Calm" HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            LIVES(Calm)
            ENDHLSL }
    }
    FallBack Off
}
