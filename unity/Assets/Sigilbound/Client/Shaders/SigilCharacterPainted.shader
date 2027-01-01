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
//   _HollowVein, _Dissolve   Hollow enemies: glowing veins on the living body (none on Low), and the crumbling of one that
//             falls or takes shape (HollowLook); the shadow and depth passes crumble with it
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
        _RimFrom ("Rim starts at (1 - facing)", Range(0, 0.9)) = 0.5
        _CalmRect ("Calm edge UV rect (u0 v0 u1 v1)", Vector) = (2, 2, 2, 2)
        _CalmEdge ("Calm edge share kept", Range(0, 1)) = 1
        // 1: cloth marked with the mesh colour's blue 0 is calm as well (HeroModels.CalmMarkOf, L505: a cape that lies flat on its back). 0 = as before
        _CalmMark ("Calm cloth from the mesh colour", Range(0, 1)) = 0
        _CalmRamp ("Calm rect painterly ramp share kept", Range(0, 1)) = 1
        _CalmMirror ("Calm rect also tested at the unflipped v", Range(0, 1)) = 1
        _CalmFold ("Calm rect fold light on unlit cloth", Range(0, 0.2)) = 0
        _Sheen ("Cloth sheen", Range(0, 1)) = 0.15
        [HDR] _GlowColor ("Glow mask colour", Color) = (0, 0, 0, 1)
        [HDR] _RidgeColor ("Ridge glow (mask R, the Titan's crystals)", Color) = (0, 0, 0, 1)
        _Cutoff ("Alpha clip", Range(0, 1)) = 0
        _Hollow ("Hollow tint", Range(0, 1)) = 0
        _HollowVein ("Hollow veins (0 = none)", Range(0, 2)) = 0
        _Dissolve ("Crumble (0 whole, 1 gone)", Range(0, 1)) = 0
        [HDR] _DissolveColor ("Crumble edge colour", Color) = (1.7, 0.15, 0.58, 1)
        // 1 on the Titan: the glow mask runs through the seam ramp (ember edge, element colour, white only in a flare core)
        _GlowRamp ("Seam glow ramp (Titan)", Range(0, 1)) = 0
        _CorePos ("Chest core (world xyz, w reach; 0 none)", Vector) = (0, 0, 0, 0)
        // 1 = guess gold from saturated yellow albedo (heroes whose metal map does not mark their gold); 0 for heroes listed
        // in Resources/GoldMapped.txt, whose metal map is the truth (Client/HeroModels.GoldMapped).
        _GoldGuess ("Gold guess from albedo", Range(0, 1)) = 1
        _DarkLift ("Dark paint lift, steel look and plate light (HeroModels.DarkLiftOf)", Range(0, 1)) = 1
        // Share of the battle midtone lift (_SigilLift, BattleLight.Lifted) this hero takes: 1 for every hero; 0 keeps black paint
        // black (HeroModels.MidLiftOf: Ilsabet's blackened plate read slate grey under it, art 3 build 49209217255, L394).
        _MidLift ("Battle midtone lift share (HeroModels.MidLiftOf)", Range(0, 1)) = 1
        // Dark cloth, per hero (HeroModels.ClothLiftOf, L487): the share of both dark paint lifts kept where the mesh colour's green is 0
        // (blenderforge/dark_cloth.py marks the cloth). 1 = every hero as before.
        _ClothLift ("Dark lift share on marked cloth (HeroModels.ClothLiftOf)", Range(0, 1)) = 1
        // Soft face shadow, per hero (HeroModels.SoftShadeOf): the share of the sun's shadow lifted inside one UV rect. 0 = every hero as before.
        _SoftShadeRect ("Soft shadow UV rect (glTF u0 v0 u1 v1)", Vector) = (2, 2, 2, 2)
        _SoftShade ("Soft shadow share lifted", Range(0, 1)) = 0
        // A second rect with its own share (HeroModels.SoftShade2Of): Ysabeau's sails, which take no cast shadow. Off the texture and 0 = every hero as before.
        _SoftShadeRect2 ("Soft shadow UV rect 2 (glTF u0 v0 u1 v1)", Vector) = (2, 2, 2, 2)
        _SoftShade2 ("Soft shadow share lifted in rect 2", Range(0, 1)) = 0
        // Real surfaces, per hero (HeroModels.SurfaceOf): roughness that shows on leather, skin, eyes and fruit, a mirrored sky on them, strand
        // light on hair, skin that glows past the shadow line, leather grain. 0 = every hero as before; off on Low (with _EnvStrength).
        _Surface ("Real surfaces (HeroModels.SurfaceOf)", Range(0, 1)) = 0
        _StrandRect ("Hair strands UV rect, strands along v (glTF u0 v0 u1 v1)", Vector) = (2, 2, 2, 2)
        _Grain ("Leather grain strength", Range(0, 1)) = 0
        _SmoothGain ("Smoothness map gain on a listed hero", Range(0, 2)) = 1
        // Flames on a hero's horns (HeroModels.HornFireOf), inside _HornRect. 0 = every hero as before; off on Low.
        _HornFire ("Burning horns (HeroModels.HornFireOf)", Range(0, 2)) = 0
        _HornRect ("Horn UV rect", Vector) = (2, 2, 2, 2)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        // Fine hair fade (SigilHairFade.hlsl): set per hero by Client/HairFade.cs; 0 = the hair layer keeps its painted albedo.
        _HairFade ("Fine hair fade", Range(0, 1)) = 0
        _HairTint ("Fine hair colour", Color) = (0.2, 0.16, 0.13, 1)
        _HairAo ("Fine hair layer AO (-1 = the map's)", Range(-1, 1)) = -1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseMap_TexelSize;   // set by Unity: (1/w, 1/h, w, h), for the normal-detail fade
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
            float _RimFrom; // per hero (Client/HeroModels RimOf); 0.5 = every hero as before
            float4 _CalmRect; float _CalmEdge; float _CalmRamp; float _CalmMirror; float _CalmFold; float _CalmMark; // per hero (Client/HeroModels CalmEdgeOf); rect off the texture, 1 = every hero as before
            float _Sheen;
            float4 _GlowColor;
            float4 _RidgeColor;
            float _Cutoff;
            float _Cull;
            float _Hollow;
            float _HollowVein;
            float _Dissolve;
            float4 _DissolveColor;
            float _GlowRamp;
            float4 _CorePos;
            float _GoldGuess;
            float _DarkLift;
            float _MidLift;
            float _ClothLift;
            float4 _SoftShadeRect; float _SoftShade;
            float4 _SoftShadeRect2; float _SoftShade2;
            float _HornFire; float4 _HornRect; float _Surface; float4 _StrandRect; float _Grain; float _SmoothGain; // per hero (Client/HeroModels SurfaceOf); 0 = every hero as before
            float _HairFade; float4 _HairTint; float _HairAo; // fine hair fade (SigilHairFade.hlsl)
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        // Hollow enemies only (Client/HollowLook): value noise over the UVs, for the crumbling body and its veins.
        float HHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
        float HNoise(float2 x)
        {
            float2 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(HHash(i), HHash(i + float2(1, 0)), f.x), lerp(HHash(i + float2(0, 1)), HHash(i + float2(1, 1)), f.x), f.y);
        }
        // How long this spot lasts (0..1): flakes of about 1/40 of the atlas. _Dissolve 0 (everyone who stands) costs one test.
        float CrumbleLeft(float2 uv) { return HNoise(uv * 40.0) * 0.7 + HNoise(uv * 92.0 + 7.1) * 0.3 - _Dissolve * 1.05; }
        void Crumble(float2 uv) { if (_Dissolve > 0.0) clip(CrumbleLeft(uv)); }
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
            #include "SigilHairFade.hlsl"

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
            float _SigilGraded;       // 1 = PostFx tone maps and grades the frame (Medium and up), 0 = Low (PostFx.SetTier)
            // Night metal (owner must-fix 2026-12-02: Ulfgar's blade turned white at night): 1 on night stops (Client/NightLights),
            // 0 by day and when never set. The metal terms below are a fixed warm studio light; at night they become a faint
            // moonlit blue, or steel glares white against a dark scene.
            float _SigilEnvNight;
            // The scene's sky and ground hue at luma 1 (Client/SkyAmbient), a = how far the mirrored studio turns to them; 0 = off.
            float4 _SigilSkyHue, _SigilGroundHue;
            float3 SceneEnv(float3 env, float up, float share)
            {
                float4 h = lerp(_SigilGroundHue, _SigilSkyHue, smoothstep(0.35, 0.75, up));
                return env * lerp(float3(1.0, 1.0, 1.0), h.rgb, h.a * share);
            }
            // Smoke-tour A/B only (ShotsMode MapsTour): 1 draws the pre-step-154 look (the mesh's constant tangent, no AO map)
            // so one build shoots matched before/after frames. 0 in play: Shader.SetGlobalFloat is never called outside the tour.
            float _SigilPre154;
            // Test-build debug view (ShotsMode.DebugViews, L423; never set in play or in SB_STORE builds, so always 0 there):
            // 1 albedo, 2 normal-mapped normal, 3 vertex normal, 4 raw normal-map texel, 5 AO, 6 rim (R new rim, G black-paint
            // rim, B kicker), 7 shadow attenuation, 8 vertex colour (bone or face id, filled by the pass), 9 the full light on grey
            // paint. Every channel but albedo leaves the frame as its exact value (0.5 -> byte 128) in the linear colour space.
            float _SigilDebugView;
            float3 DbgOut(float3 c) { c = saturate(c); return lerp(c / 12.92, pow((c + 0.055) / 1.055, 2.4), step(0.04045, c)); }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;   // alpha fades the soft face shadow at its rim (soft_fade.py), green 0 marks dark cloth (dark_cloth.py); debug view 8 shows rgb
                float2 uvHair : TEXCOORD1;   // fine hair fade: tiled hair UV
                float2 hairFade : TEXCOORD2; // fine hair fade: x = 0 off the layer, 0.25-1 the local fade on it; a mesh without it reads 0
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
                float4 color : TEXCOORD5;
                float4 hair : TEXCOORD6;     // fine hair fade: xy tiled UV, z fade, w layer flag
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
                o.color = input.color;
                o.hair = SigilHairVert(input.uvHair, input.hairFade.x);
                return o;
            }

            float Ramp(float d)
            {
                return 0.05 + 0.45 * smoothstep(0.03, 0.17, d) + 0.42 * smoothstep(0.42, 0.6, d) + 0.08 * smoothstep(0.86, 0.98, d);
            }

            // ================= Shading upgrade (technical artist, 2026-12-04; owner goal "amazed at the quality") =================
            // Target: URP forward, Android phones at 60 fps, every tier (Low only loses the metal reflection and normal maps, as
            // before). No new textures, no keywords: about 45 extra ALU ops per hero pixel, one branch on a uniform (coherent).
            // What it adds over the old look (docs/sigilbound/art/HERO_SHADING.md has the audit and the before/after sheet):
            //   1. Material reads from the maps we have: mask R metal gets a crisp painted highlight; saturated yellow albedo
            //      (gold trim, the kit heroes have no metal map) gets a gold shine; skin-toned albedo gets a warm subsurface
            //      terminator and a softer normal map; the rest keeps the old soft dielectric highlight.
            //   2. Painted shadows: the shadow side keeps its colour (a touch more saturated) instead of going grey.
            //   3. AO also darkens direct light and highlights a little, so crevices read under the key light too.
            //   4. Rim from the surface's own normal (one smooth band, no normal-map speckle), lit side brighter, never in AO.
            //   5. Normal detail eases off when a texel is smaller than a pixel (battle distance), so it stops sparkling.
            //   6. A studio key and back kicker for the hero page (_SigilStudio, set by App.HeroCamera), independent of the sky.
            // Shader globals (all 0 / black unless a C# owner sets them, so nothing changes where nobody sets them):
            float _SigilPreShade;                   // ShotsMode ShadeTour only: 1 draws the look before this upgrade (A/B frames)
            float _SigilStudio;                     // 0..1 hero page studio light (App.HeroCamera eases it in and out)
            float4 _SigilKeyDir, _SigilKeyColor;    // studio key: direction TO the light (world), colour x intensity
            float4 _SigilKickDir, _SigilKickColor;  // back kicker rim: direction TO the light (world), colour x intensity
            float _SigilClose;                      // 0..1 hero page close-up (App.HeroCamera): a faint front light on dark paint

            // Named constants of the upgrade (tuned on the before/after sheet).
            static const float kAoDirect = 0.5;        // share of the AO applied to direct light
            static const float kShadeSat = 1.25;       // saturation of the shadow-side albedo (1 = as painted)
            static const float kRimNormalDetail = 0.35;// how much of the normal map the rim sees (0 = geometry normal only)
            static const float kDetailFar = 0.4;       // normal-map strength left at battle distance
            static const float3 kSkinScatter = float3(0.55, 0.13, 0.06); // warm light bleeding past the skin's terminator
            static const float kGoldShine = 0.3;       // how metallic a gold-guess pixel reads (mask metal wins where painted); 0.8 and 0.5 made yellow cloth glossy (Aurelia's cape: her metal map marks neither trim nor cape, so the guess cannot tell them apart)
            static const float kRimCapsule = 0.45;     // share of the smooth body-capsule direction in the rim normal
            static const float kRimAAFade = 3.0;       // how fast the rim fades where it changes a lot within one pixel
            static const float kRimGain = 1.15;        // the narrower band, kept out of crevices, needs a little more to read as before
            // The Titan's seams (battle scenes review E4; the same numbers as Core BattleFx.TitanSeam, BattleVisualsTests): the glow
            // mask m runs ember (edge) -> element colour -> white (only the hottest middle, only in a flare), soft-capped so the
            // hue's other channels stay under 1 instead of every channel clipping to flat white.
            static const float kSeamCap = 1.4, kSeamKnee = 0.45, kSeamEmber = 0.22, kSeamWhite = 0.25, kSeamBlurBias = 2.5;
            static const float kSeamCoreBias = 5.5, kSeamFall = 0.35;
            // mc: the mask blurred much further (kSeamCoreBias), so inside a wide glow area (the chest) it rises toward the middle.
            // There the brightness falls from the middle to kSeamFall at the area's edge, and the paler hot centre follows it
            // (round 3: the chest was one flat orange blob clipped to red). Thin cracks (mb low) are untouched.
            float3 TitanSeam(float3 g, float m, float mb, float mc)
            {
                float peak = max(max(g.r, g.g), max(g.b, 1e-4));
                float3 hue = g / peak;
                float wide = smoothstep(0.85, 1.0, mb), fall = lerp(1.0, kSeamFall + (1.0 - kSeamFall) * mc, wide);
                float toHue = smoothstep(0.08, 0.6, m), hot = smoothstep(0.9, 1.0, mb) * smoothstep(0.6, 1.0, mc) * saturate((peak - 1.0) / 2.0) * kSeamWhite;
                float3 c = hue * hue * kSeamEmber + (hue - hue * hue * kSeamEmber) * toHue;
                c += (1.0 - c) * hot;
                return c * (kSeamCap * peak / (peak + kSeamKnee) * saturate(m * 2.5) * fall);
            }
            // mb: the glow mask a few mips down (blurred), high only in the middle of a wide glow area: the hot centre reads it,
            // so a nearly binary mask (the Titan's) still gets a colour body and only a small paler middle.
            // Round 5 (phone portrait: the chest a flat pale blob with a hard edge; the mask blur cannot know the blob's size): the
            // wide glow area's centre value comes from the distance to the chest core (TitanBody sets _CorePos: its world position
            // and reach), measured across the view, so the chest fades radially from a hot middle; elsewhere (eyes) the blurred
            // mask as before (Core BattleFx.CoreCentre, the same blend).
            float CoreCentre(float mc, float3 posWS)
            {
                if (_CorePos.w <= 0.0) return mc;
                float3 d = posWS - _CorePos.xyz, v = normalize(_WorldSpaceCameraPos - posWS);
                float dist = length(d - dot(d, v) * v) / _CorePos.w;
                return lerp(saturate(1.0 - dist), mc, saturate(dist - 1.0));
            }
            float3 GlowOf(float m, float2 uv, float3 posWS)
            {
                if (_GlowRamp < 0.5) return _GlowColor.rgb * m;
                float mb = SAMPLE_TEXTURE2D_BIAS(_MaskMap, sampler_MaskMap, uv, kSeamBlurBias).b;
                float mc = SAMPLE_TEXTURE2D_BIAS(_MaskMap, sampler_MaskMap, uv, kSeamCoreBias).b;
                mb = min(m, mb);
                return TitanSeam(_GlowColor.rgb, m, mb, min(mb, CoreCentre(mc, posWS)));
            }
            // Hollow enemies (review E1; Core BattleFx.HollowKnee/HollowBend): pale albedo knees down before the violet pull.
            static const float kHollowKnee = 0.3, kHollowBend = 11.2;
            // ...and on the lit result (round 3: on the snow biome the sun and sky lifted a pale dress well above the robed foe
            // beside it). Luminance above kHollowLitKnee (linear, about where a lit dark robe sits) bends down, hue kept.
            // Round 7 (smoke 122, 146, 174: pale dresses near-black, folds lost under 0.035 / 45.5): a gentler bend keeps the lit
            // range (slope about a quarter at a snow-lit dress), and a faint floor in the paint's own hue, lit by the wrap, so
            // the folds read in dim scenes too.
            // The night edge glow lifts dark heroes off a dark field. A Hollow has its red outline and eyes for that, and its glow is
            // red: at full strength the whole body read as flat pink (15-6). This share is left (BattleFx.HollowNight).
            static const float kHollowNight = 0.15, kHollowNightEdge = 0.4;   // the ordinary rim and key edge keep more: they draw the shape
            float HollowAtNight(float keep) { return 1.0 - _Hollow * (1.0 - keep) * step(0.001, _SigilNightRim); }
            static const float kHollowLitKnee = 0.045, kHollowLitBend = 12.5, kHollowFloor = 0.008;
            float3 HollowLit(float3 c)
            {
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                float over = max(l - kHollowLitKnee, 0.0);
                float l2 = min(l, kHollowLitKnee) + over / (1.0 + over * kHollowLitBend);
                return c * (l2 / max(l, 1e-5));
            }
            static const float kMetalSpec = 2.0;       // strength of the painted metal highlight
            static const float kMetalLift = 0.6;       // how far the metal highlight colour is lifted toward sqrt(albedo)
            // Dark paint (owner, #107 sheet: "can't really see Vex"): near-black albedo is raised toward a floor by a pure gain,
            // so hue and saturation stay (a purple robe stays purple, only lighter), and dark pixels get a stronger rim and kicker.
            static const float kDarkFloor = 0.026;     // linear luminance a near-black pixel is lifted toward (about sRGB 0.2)
            static const float kDarkGainMax = 1.9;
            // Battle only (no studio light: dark ground, small figures): near-black paint is lifted further, still a pure gain, so
            // a dark-clad hero's body reads and not only their glowing props (reviewer, run 47577343143: Vex from the front in
            // battle looked the same as the old look; edge light cannot help a body that faces the camera).
            static const float kDarkFloorBattle = 0.05, kDarkGainBattle = 2.8;     // the most a pixel is brightened (pure black stays black: a gain, not an add)
            static const float kDarkLo = 0.012, kDarkHi = 0.07;   // luminance band where "dark" fades out (linear)
            // Hero page only: the studio key pushed white cloth past what the screen can show, so its folds vanished (run 48719632335:
            // 98% of Seraphine's skirt pixels at 250+ red, 56% in the old look). Bright paint is eased by a pure gain; battle is untouched.
            static const float kWhiteEase = 0.3, kWhiteLo = 0.5, kWhiteHi = 0.8;   // share removed on full white; linear luminance band
            // Compressed textures (ETC1S) store one coarse colour per 4x4 block, worst on dark paint. The lift and the gold guess turned
            // those steps into visible squares (reviewer, run 48789716151: Wendel's yellow pack, Ashmira's cape, Vex's coat). So the
            // hue, the lift and the material guesses come from a blurred albedo (one more fetch) and only the brightness from the
            // sharp one; where the blur holds another material (a seam, a small atlas island) the sharp colour stays.
            static const float kEvenLod = 2.0;
            // Black paint (Aldric's and Ulfgar's armour: half of it under 0.01 linear; a gain cannot raise black). Three things, only there:
            // its hue is mostly compression noise, so it goes to neutral steel; the edge light it had before this upgrade stays; and
            // a faint light from the camera's side shows the plates on the page and in battle (reviewer, run 48789716151: black shapes).
            static const float kBlackLo = 0.004, kBlackHi = 0.014;   // linear luminance band where "black" fades out
            static const float kNoHueLo = 0.0015, kNoHueHi = 0.005, kNoHue = 0.75;   // band and share of the hue removed
            static const float kOldRim = 0.85;         // share of the old edge light kept on black paint
            // The plate light is sized for what PostFx does after this shader: ACES takes 0.03 linear to about 0.007, the arena's contrast
            // and blue shadows then take that to black (run 48826748110: 0.03 showed nothing). Low quality has no post-processing
            // (_SigilGraded 0), so it gets the small amount as is.
            static const float kFormPage = 0.12, kFormBattle = 0.12, kFormPlain = 0.022;
            static const float kDarkRim = 1.2;         // extra element rim on fully dark pixels (x(1 + kDarkRim)): the battle silhouette
            static const float kDarkKick = 0.6;        // extra studio kicker on fully dark pixels (less: more chalked Vex's back)
            static const float kKickBright = 0.85;     // the kicker eases off on bright paint by up to this share (white shirts, crowns, Aurelia's yellow cape: it is for the dark heroes)
            static const float kEnvLift = 0.2;         // share of the lifted highlight colour in the metal reflection (1 = all: pale dark metal)
            static const float kBattleDarkRim = 1.0;   // battle only (no studio light): extra element rim on dark paint at true edges, so a
                                                       // dark-clad hero's body separates from dark ground (owner: "can't really see vex")
            static const float kCavityLo = 0.15, kCavityHi = 0.5;   // baked AO range over which the night rim fades out in crevices
            static const float kEdgeBright = 0.7;      // share of the rim and sheen removed on fully bright paint (brightEase)
            static const float kEdgeTrue = 0.8;        // a camera-facing surface counts as at least this "facing" for every edge term
            static const float kKickBody = 3.0;        // the kicker lights the surface in its own colour: hue x (albedo luminance x this), ...
            static const float kKickFloor = 0.05;      // ... at least this (so black cloth still gets a tinted edge), at most kKickCap
            static const float kKickCap = 0.45;
            static const float kCloseForm = 0.035;     // close-up: front light added on near-black paint so helmets show their planes
            static const float kKickTint = 0.65;       // share of the surface's own hue in the kicker (a white kicker chalked lit edges)
            static const float kRimFacing = 0.3;       // rim left on surfaces that face the camera (the capsule share floods props and cloaks held off the body axis)
            // Thin parts (wire loops, plate lips, straps under a pixel wide): the surface normal turns by this much across one pixel
            // (length of fwidth of the mesh normal). There the edge bands and highlights are narrower than a pixel and come out as
            // broken dashes (reviewer, run 48939339101: Aurelia's pauldron wires; L325). They fade to kThinKeep, as they were before the
            // upgrade (dark); broad plates, faces and silhouettes turn far less per pixel and keep all of it.
            static const float kThinLo = 0.35, kThinHi = 0.9, kThinKeep = 0.25;
            // A flat face seen edge-on is thin on screen whatever its size (its width shrinks with its facing): a ribbon (Aurelia's wire
            // loops are flat strips) lies wholly inside the rim band, under a pixel wide. Flat = the facing does not change across the
            // pixel (edgeAA), unlike a rounded lip or a body's silhouette, which keep their edge light.
            static const float kEdgeOnLo = 0.8, kEdgeOnHi = 0.95, kFlatLo = 0.02, kFlatHi = 0.08;

            // Hue (0..1), saturation, value of a gamma-space colour (branchless, Sam Hocevar's form).
            float3 Hsv(float3 c)
            {
                float4 k = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(c.bg, k.wz), float4(c.gb, k.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-5)), d / (q.x + 1e-5), q.x);
            }

            // --- real surfaces (_Surface, HeroModels.SurfaceOf) ---
            // The highlight above uses the smoothness at half strength on a 4% surface: on leather, skin and eyes it came to under 1% of
            // white, so a roughness map changed nothing anyone could see (Ashmira, 2027-01-01). This is URP's own GGX lobe and a
            // mirrored sky for everything that is not metal, read from the same map at full strength.
            static const float kSkinSmooth = 0.42, kSkinTight = 0.6, kSkinGlow = 0.45, kSkyMirror = 0.45, kStrandSpec = 0.5;
            // Cloth is rough (her cape 0.34 in the map), leather is not (0.5): grain and the mirrored sky belong to leather. On the cape they made gray scratches.
            static const float kClothSmooth = 0.36, kLeatherSmooth = 0.46;
            float Polish(float smoothness, float skin) { return max(smoothstep(kClothSmooth, kLeatherSmooth, smoothness), skin); }
            float InRect(float4 r, float2 uv) { return step(r.x, uv.x) * step(uv.x, r.z) * step(r.y, 1.0 - uv.y) * step(1.0 - uv.y, r.w); }
            float Ggx(float nh, float lh, float smoothness)
            {
                float rough = max((1.0 - smoothness) * (1.0 - smoothness), 0.03), r2 = rough * rough;
                float d = nh * nh * (r2 - 1.0) + 1.00001;
                return min(r2 / (d * d * max(0.1, lh * lh) * (rough * 4.0 + 2.0)), 40.0);
            }
            // Horn flames: tongues of noise that rise over the horns in world space, like one fire, thicker toward the tips (along = 1).
            // Returns colour and cover; the gaps keep the painted horn.
            float4 HornFlame(float3 posOS, float along)
            {
                float t = _Time.y; float2 p = float2((posOS.x + posOS.z * 0.6) * 36.0, posOS.y * 15.0);
                p.x += (HNoise(float2(p.x * 0.5, p.y * 0.9 - t * 1.7)) - 0.5) * 2.2;
                float f = HNoise(float2(p.x, p.y - t * 3.1)) * 0.65 + HNoise(float2(p.x * 2.3 + 5.0, p.y * 2.0 - t * 5.2)) * 0.35;
                float heat = f - lerp(0.92, 0.30, along);
                float3 c = lerp(float3(1.15, 0.07, 0.01), float3(1.9, 0.42, 0.03), smoothstep(0.05, 0.28, heat));
                c = lerp(c, float3(2.1, 1.05, 0.20), smoothstep(0.30, 0.55, heat));
                return float4(c, smoothstep(-0.04, 0.20, heat));
            }
            // Kajiya-Kay: light slides along a strand (t), not round it.
            float Strand(float3 t, float3 h, float power) { float th = dot(t, h); return smoothstep(-1.0, 0.0, th) * pow(saturate(1.0 - th * th), power * 0.5); }
            float3 RealSurface(float2 uv, float3 albedo, float smoothness, float skin, float metal, float hair, float3 n, float3 b, float3 v, float3 L, float3 Lc,
                               float ndl, float atten, float ao, float aoDirect, float thin, float studio, float night)
            {
                float3 h = normalize(L + v);
                float nh = saturate(dot(n, h)), lh = saturate(dot(L, h)), nv = saturate(dot(n, v)), nl = saturate(ndl);
                float body = (1.0 - metal) * (1.0 - hair);
                float3 key = Lc * (atten * aoDirect);
                // skin: a broad oily lobe with a tighter one on top; everything else: its own roughness
                float gg = lerp(Ggx(nh, lh, smoothness), Ggx(nh, lh, kSkinSmooth) * 0.7 + Ggx(nh, lh, kSkinTight) * 0.3, skin);
                float3 c = key * (0.04 * gg * nl * body * thin * lerp(0.35, 1.0, Polish(smoothness, skin)));
                // the sky, mirrored: little when faced, more at a grazing angle, blurred away by roughness
                float s = lerp(smoothness, kSkinSmooth, skin);
                float3 r = reflect(-v, n); float up = r.y * 0.5 + 0.5;
                float3 env = lerp(_EnvGround.rgb, _EnvSky.rgb, smoothstep(0.5 - 0.5 * (1.0 - s * 0.6), 0.5 + 0.5 * (1.0 - s * 0.6), up));
                env = SceneEnv(env, up, 1.0 - studio) * lerp(float3(1.0, 1.0, 1.0), float3(0.16, 0.19, 0.27), night * (1.0 - studio));
                float fres = pow(1.0 - nv, 4.0);
                c += env * (kSkyMirror * lerp(0.04, 0.04 + 0.5 * s * s, fres) * body * ao * thin * (1.0 + s) * lerp(0.1, 1.0, Polish(smoothness, skin)));
                // skin: red light comes back out past the shadow line, green and blue hardly do
                float3 wrap = saturate((ndl + float3(0.6, 0.22, 0.12)) / (1.0 + float3(0.6, 0.22, 0.12))) - nl;
                c += albedo * Lc * max(wrap, 0.0) * (skin * kSkinGlow * lerp(0.4, 1.0, atten) * ao);
                // hair: a pale band near the light and a wider one in the hair's own colour, broken up strand by strand
                if (hair > 0.0)
                {
                    float shift = HNoise(float2(uv.x * 900.0, uv.y * 14.0)) - 0.5;
                    float3 t1 = normalize(b + n * (0.06 + shift * 0.35)), t2 = normalize(b + n * (-0.14 + shift * 0.35));
                    float3 hue = albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3);
                    c += Lc * (hair * kStrandSpec * atten * ao * saturate(ndl * 0.7 + 0.3)) * (Strand(t1, h, 90.0) * 0.22 * lerp(hue, 1.0, 0.3) + Strand(t2, h, 22.0) * 0.28 * hue);
                }
                return c;
            }

            float3 ShadeHero(Varyings i, float4 base, float4 mask, float4 nRaw, float3 n0, float3 t, float3 b, float3 v,
                             float3 albedo, float3 blur, float metal, float smooth, float ao, float texelsPerPixel, float edgeAA, float thinPx, Light light, float2 ddxUv, float2 ddyUv)
            {
                // --- dark paint lift: a gain toward kDarkFloor, strongest on near-black, gone by kDarkHi ---
                float lum0 = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                float lumB = dot(blur, float3(0.2126, 0.7152, 0.0722));
                float3 even = blur * (lum0 / max(lumB, 1e-4));   // the blurred hue at this texel's own brightness
                float3 off = abs(albedo - even), top = max(albedo, even);
                float apart = max(off.r, max(off.g, off.b)) / max(max(top.r, max(top.g, top.b)), 1e-4);
                float ratio = max(lumB / max(lum0, 1e-4), lum0 / max(lumB, 1e-4));
                float same = (1.0 - smoothstep(0.35, 0.6, apart)) * (1.0 - smoothstep(3.0, 6.0, ratio));
                even = lerp(albedo, even, same);
                float lumG = lerp(lum0, clamp(lumB, lum0 / 1.5, lum0 * 2.5), same);   // what the lift looks at: folds keep their contrast
                albedo = lerp(albedo, even, 1.0 - smoothstep(kDarkLo, kDarkHi, lum0));
                // _DarkLift (per hero, HeroModels.DarkLiftOf): 0 leaves dark paint as it was before this upgrade. Some heroes' dark cloth
                // is painted in uneven patches that black hid; lifted, they read as blotches (reviewer, runs 48842637376 and 48860429318).
                float cloth = lerp(_ClothLift, 1.0, i.color.g);   // marked dark cloth keeps this share (HeroModels.ClothLiftOf); 1 = as before
                float noHue = kNoHue * _DarkLift * cloth * (1.0 - smoothstep(kNoHueLo, kNoHueHi, lumG));
                albedo = lerp(albedo, lum0 * float3(1.0, 1.0, 1.0), noHue);
                float black = _DarkLift * cloth * (1.0 - smoothstep(kBlackLo, kBlackHi, lumG));
                float darkness = cloth * (1.0 - smoothstep(kDarkLo, kDarkHi, lumG));
                float battle = 1.0 - saturate(_SigilStudio);
                float floorL = lerp(kDarkFloor, kDarkFloorBattle, battle), gainMax = lerp(kDarkGainMax, kDarkGainBattle, battle);
                float lift = lerp(1.0, clamp(floorL / max(lumG, 1e-4), 1.0, gainMax), darkness * _DarkLift);
                lift *= 1.0 - kWhiteEase * smoothstep(kWhiteLo, kWhiteHi, lum0) * (1.0 - battle);
                albedo *= lift;
                // --- material guesses from the painted albedo (gamma space, as an artist would judge the colour) ---
                float3 hsv = Hsv(sqrt(saturate(even * lift)));
                float hueRed = min(hsv.x, 1.0 - hsv.x);  // distance from red on the hue wheel (0..0.5)
                // Skin: red-orange hues (to about 30 deg), moderate saturation, not dark (dark brown leather stays out).
                float skin = (1.0 - smoothstep(0.06, 0.10, hueRed)) * smoothstep(0.18, 0.28, hsv.y) * (1.0 - smoothstep(0.62, 0.75, hsv.y)) * smoothstep(0.38, 0.5, hsv.z);
                // Gold: saturated, bright yellow (about 45-58 deg; a gradual edge, above cloth yellow: Wendel's 36-41 deg sat on the old steep one). Only where the hero's own metal map says nothing.
                float gold = smoothstep(0.108, 0.135, hsv.x) * (1.0 - smoothstep(0.155, 0.175, hsv.x)) * smoothstep(0.5, 0.65, hsv.y) * smoothstep(0.5, 0.65, hsv.z) * _GoldGuess;
                if (_Surface > 0.0) gold *= 1.0 - InRect(_StrandRect, i.uv);   // golden hair is not metal
                float shine = max(metal, gold * kGoldShine * (1.0 - step(0.02, metal)));
                skin *= 1.0 - shine;

                // --- normal: detail eases off when a texel is under a pixel (battle distance), and is softer on skin ---
                float detail = lerp(kDetailFar, 1.0, saturate(1.75 - 0.75 * texelsPerPixel)) * (1.0 - 0.5 * skin);
                float3 nTS = UnpackNormalScale(nRaw, _BumpScale * detail);
                float3 n = normalize(nTS.x * t + nTS.y * b + nTS.z * n0);
                float surface = _EnvStrength > 0.0 ? _Surface : 0.0;   // off on Low
                float hairCard = surface > 0.0 ? InRect(_StrandRect, i.uv) : 0.0;
                if (surface > 0.0 && _Grain > 0.0)
                {   // leather grain: two sizes of fine bumps, gone where a bump is smaller than a pixel, none on skin, hair and metal
                    float2 g = i.uv * 260.0; float e = 0.35;
                    float px = max(length(ddxUv), length(ddyUv)) * 260.0;
                    float g0 = HNoise(g) + 0.5 * HNoise(g * 2.3), gx = HNoise(g + float2(e, 0)) + 0.5 * HNoise((g + float2(e, 0)) * 2.3), gy = HNoise(g + float2(0, e)) + 0.5 * HNoise((g + float2(0, e)) * 2.3);
                    n = normalize(n - (t * (gx - g0) + b * (gy - g0)) * (_Grain * surface * saturate(1.5 - px * 1.5) * (1.0 - skin) * (1.0 - hairCard) * (1.0 - shine) * Polish(saturate(mask.a * _SmoothGain), 0.0)));
                }
                // Rim normal: mostly the surface's own normal, pulled toward a smooth "body capsule" direction (out from the
                // hero's vertical axis) so single hard facets on kit plates and low-density robes stop flickering in and out
                // of the rim band (must-fix audit 2026-12-04: Ulfgar, Morwenna, Vex speckled at Medium/Low, L081 mechanism).
                float3 axisWS = GetObjectToWorldMatrix()._m03_m13_m23;
                float3 capsule = float3(i.positionWS.x - axisWS.x, 0.0, i.positionWS.z - axisWS.z);
                capsule = dot(capsule, capsule) > 1e-6 ? normalize(capsule) : n0;
                float3 nRim = normalize(lerp(lerp(n0, n, kRimNormalDetail), capsule, kRimCapsule));
                // Rim AA: widen the band by how fast it changes across one pixel and fade it where it is unstable
                // (0.6 render scale, no MSAA on Low), so an edge is one soft line instead of a run of dots.
                float rimSoft = 1.0 / (1.0 + edgeAA * kRimAAFade);

                // --- the light: the scene's sun, or the hero page's studio key ---
                float3 L = light.direction, Lc = light.color;
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                // Soft face shadow (HeroModels.SoftShadeOf, L493): a face that shades itself under a high sun drew dark streaks under the
                // eyes and on the neck (Bastian). The rect is in glTF UV, so v is 1 - uv.y. At the default 0, atten is unchanged (SoftShadeTests).
                // The vertex colour's alpha fades it out before the rect's rim, or it ends in an angular edge at the temple (L508).
                float inSoft = step(_SoftShadeRect.x, i.uv.x) * step(i.uv.x, _SoftShadeRect.z) * step(_SoftShadeRect.y, 1.0 - i.uv.y) * step(1.0 - i.uv.y, _SoftShadeRect.w);
                atten = lerp(atten, 1.0, _SoftShade * inSoft * i.color.a);
                // The second rect (HeroModels.SoftShade2Of, L367 pass 24): a thin sail sheet whose two faces share a sky normal falls in its own
                // shadow map, a staircase line across every panel and a comb along the ribs (real build 50820975778). Same test, own share.
                float inSoft2 = step(_SoftShadeRect2.x, i.uv.x) * step(i.uv.x, _SoftShadeRect2.z) * step(_SoftShadeRect2.y, 1.0 - i.uv.y) * step(1.0 - i.uv.y, _SoftShadeRect2.w);
                atten = lerp(atten, 1.0, _SoftShade2 * inSoft2);
                float studio = saturate(_SigilStudio);
                // Terms that are exactly zero in battle (studio 0: the hero page's studio light, fill, kicker and close-up light;
                // no night rim by day; no key edge at night) sit behind branches on those uniforms, so a battle pixel skips
                // their maths (L374: the same picture for less work on every tier). Every derivative is taken in Frag (L317).
                if (studio > 0.0)
                {
                    L = normalize(lerp(L, _SigilKeyDir.xyz, studio)); Lc = lerp(Lc, _SigilKeyColor.rgb, studio); atten = lerp(atten, 1.0, studio);
                }

                float aoDirect = lerp(1.0, ao, kAoDirect);
                float ndl = dot(n, L);
                float wrapped = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                // Calm cloth (HeroModels.CalmEdgeOf, L454): one UV rect of the hero's texture, tested at v and 1 - v so the loader's
                // V flip cannot miss it. Default rect lies off the texture: inCalm is 0 and every hero shades as before (CalmEdgeTests).
                // _CalmMirror 0 tests only 1 - v (glTFast stores 1 - the glTF v): Nyssa's body has paint in her cloak rect's mirror.
                float2 cuv = i.uv;
                float inCalm = step(_CalmRect.x, cuv.x) * step(cuv.x, _CalmRect.z)
                    * max(step(_CalmRect.y, cuv.y) * step(cuv.y, _CalmRect.w) * _CalmMirror, step(_CalmRect.y, 1.0 - cuv.y) * step(1.0 - cuv.y, _CalmRect.w));
                inCalm = max(inCalm, _CalmMark * (1.0 - i.color.b));   // marked cloth (dark_cloth.py --calm); _CalmMark 0 for every other hero
                // Inside it the painterly ramp keeps only _CalmRamp: the ramp's 0.42 step between light 0.42 and 0.6 drew the sun-lit side
                // of each fold of Leofric's cape as a hard pale stripe (builds 50575381514 and 50584132819; the edge terms were ruled out
                // when halving them left the stripe, and the stripe's added colour is the sun's warm one). Default 1: the ramp as before.
                float diffuse = lerp(wrapped, Ramp(wrapped), _Ramp * lerp(1.0, _CalmRamp, inCalm));
                float metalD = max(metal, gold * 0.45 * (1.0 - step(0.02, metal)));   // gold guess darkens the diffuse less than painted metal
                float3 diffuseCol = albedo * (1.0 - metalD * 0.85);
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                float3 shadeCol = max(lerp(lum.xxx, albedo, kShadeSat), 0.0) * (1.0 - metalD * 0.85);   // painted shadow colour
                float3 col = diffuseCol * Lc * diffuse * atten * aoDirect;
                // Skin: light bleeds a little past the terminator, warm red (cheap wrap-difference subsurface).
                float skinWrap = saturate((ndl + 0.5) / 1.5);
                col += skin * diffuseCol * Lc * kSkinScatter * saturate(skinWrap - saturate(ndl)) * 3.0 * atten;
                col += shadeCol * SampleSH(n) * ao;
                col += shadeCol * _SigilFillColor.rgb * saturate((dot(n, _SigilFillDir.xyz) + _Wrap) / (1.0 + _Wrap)) * ao * (1.0 - studio);
                // Studio fill (hero page): soft, cool, from the camera's other side.
                if (studio > 0.0)
                {
                    float3 fillDir = normalize(float3(-_SigilKeyDir.x, 0.25, _SigilKeyDir.z));
                    col += shadeCol * float3(0.38, 0.42, 0.52) * saturate((dot(n, fillDir) + 0.5) / 1.5) * ao * studio;
                }
            #if defined(_ADDITIONAL_LIGHTS)
                uint extraCount = _SigilExtraLights > 0 ? GetAdditionalLightsCount() : 0u;
                for (uint li = 0u; li < extraCount; ++li)
                {
                    Light al = GetAdditionalLight(li, i.positionWS);
                    float aw = saturate((dot(n, al.direction) + _Wrap) / (1.0 + _Wrap));
                    col += diffuseCol * al.color * (aw * al.distanceAttenuation * _SigilExtraLights) * ao;
                }
            #endif

                // --- highlights: soft dielectric (skin a little broader and brighter), crisp painted metal and gold ---
                float3 h = normalize(L + v);
                float nh = saturate(dot(n, h));
                float sm = max(smooth, skin * 0.32);
                float specPow = exp2(2.0 + sm * 9.0);
                float spec = pow(nh, specPow) * sm * (specPow + 8.0) / 64.0;
                // No baked AO on the highlights and edge terms (as before this upgrade): on kit heroes the AO atlas is hundreds of tiny
                // islands at 256 px, and small parts get dark or black AO in the open (Aurelia's pauldrons and wire loops: flat black,
                // reviewer, runs 48871020695 and 48928387090; L324). Ambient, fill, direct share and metal reflection keep it.
                float edgeOn = smoothstep(kEdgeOnLo, kEdgeOnHi, 1.0 - abs(dot(n0, v))) * (1.0 - smoothstep(kFlatLo, kFlatHi, edgeAA));
                float thin = lerp(1.0, kThinKeep, max(smoothstep(kThinLo, kThinHi, thinPx), edgeOn));   // sub-pixel parts: highlights and edges fade
                float lit = saturate(ndl * 4.0) * atten * thin;
                col += float3(0.04, 0.04, 0.04) * (1.0 - shine) * Lc * spec * lit;
                if (surface > 0.0)
                    col += surface * RealSurface(i.uv, albedo, saturate(mask.a * _SmoothGain), skin * (1.0 - hairCard), shine, hairCard, n, b, v, L, Lc, ndl, atten, ao, aoDirect, thin, studio, _SigilEnvNight);
                // Metal and gold: a broad, hard-edged painted highlight; its colour keeps some brightness on dark metal
                // (sqrt lifts a near-black steel to a visible grey) so black armour still shows where the light catches it.
                float smM = max(smooth, 0.55);
                float specM = smoothstep(0.3, 0.55, pow(nh, exp2(2.0 + smM * 5.0)));
                float3 metalTint = lerp(albedo, sqrt(saturate(albedo)), kMetalLift);
                col += metalTint * shine * Lc * specM * kMetalSpec * lit;
                // Night metal (main's fix for Ulfgar's blade, _SigilEnvNight): the fixed studio light in the two metal terms becomes a
                // faint moonlit blue on night stops; the hero page has its own light at any hour.
                float3 envNight = lerp(float3(1.0, 1.0, 1.0), float3(0.16, 0.19, 0.27), _SigilEnvNight * (1.0 - studio));
                col += albedo * shine * lerp(float3(0.29, 0.23, 0.19), float3(0.81, 0.88, 1.0), n.y * 0.5 + 0.5) * 0.25 * ao * envNight;
                {
                    float3 r = reflect(-v, n);
                    float up = r.y * 0.5 + 0.5;
                    float3 env = lerp(_EnvGround.rgb, _EnvSky.rgb, smoothstep(0.35, 0.75, up));
                    env += _EnvSky.rgb * 1.2 * pow(saturate(1.0 - abs(r.y - 0.12) * 4.0), 4.0);
                    env = SceneEnv(env, up, 1.0 - studio);
                    float fres = 0.6 + 0.4 * pow(1.0 - saturate(dot(n, v)), 3.0);
                    // The reflection keeps the metal's own (dark) colour: with the lifted highlight colour a near-black metal part
                    // mirrored the pale sky all over (reviewer, run 47514578421: Odo's club head went pale mint-white).
                    float3 envTint = lerp(lerp(float3(0.04, 0.04, 0.04), albedo, shine), metalTint, kEnvLift);
                    col += envTint * env * envNight * fres * shine * (0.3 + 0.7 * max(smooth, gold * 0.6)) * _EnvStrength * ao;
                }

                if (_Hollow > 0.5) col = HollowLit(col) + albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3) * (kHollowFloor * wrapped);   // before the edge light, so the Hollow silhouette keeps its rim
                // --- edges: cloth sheen, element rim (smooth band, lit side brighter), studio kicker, night edge glow ---
                float nv = saturate(dot(nRim, v));
                // An edge only where the surface's own normal grazes the view as well: the capsule share of nRim lies sideways
                // on any part held off the body axis (a club, a cloak train), which made the whole part an "edge" for the rim,
                // the studio kicker and the night glow (run 47520955732: Odo's club head pale mint-white from behind; he has
                // no metal map, so it was never the reflection). Facing surfaces get nv >= kEdgeTrue, under every edge band.
                nv = max(nv, saturate(dot(n0, v)) * kEdgeTrue);
                // Edge light is there to separate dark paint from the background; on bright, saturated paint every edge term eases
                // off, or the fold ridges of a bright cloth read as satin (Aurelia's yellow cape, runs 47552467938-47569479368: not
                // clipped, not the gold guess, not the kicker alone).
                float brightEase = 1.0 - kEdgeBright * saturate(lum0 * 1.5);
                // Calm cloth (HeroModels.CalmEdgeOf, L454): inside one UV rect of the hero's texture (tested at v and 1 - v, so the
                // loader's V flip cannot miss it) every edge term keeps only _CalmEdge where the surface itself turns edge-on.
                // Leofric's dark cape caught the boosted dark-paint rim as broad white bands along its folds from the side (build
                // 50561319344). Facing cloth keeps all of it, so the colour does not darken. Round 9 (build 50575381514: still a pale
                // stripe on fold sides half turned away) starts the calm with the rim's own facing ramp (0.2-0.6, not 0.45-0.85). The default rect lies off the texture
                // and _CalmEdge is 1, so calm is exactly 1.0 for every other hero (CalmEdgeTests).
                float calm = lerp(1.0, _CalmEdge, inCalm * smoothstep(0.2, 0.6, 1.0 - saturate(dot(n0, v))));
                calm *= SigilHairCalm(i.hair.z);   // cropped hair is matt; exactly 1 off the hair layer
                col += albedo * _Sheen * (1.0 - shine) * pow(1.0 - nv, 3.0) * 0.6 * Lc * calm * brightEase * thin;
                float rimLit = 0.55 + 0.45 * saturate(dot(nRim, L) * 0.5 + 0.5);
                // Ilsabet's narrower rim (HeroModels.RimOf, L391): rf = max(0, _RimFrom - 0.5) moves the band's start and end out;
                // at the default _RimFrom 0.5 rf is 0 and every edge band here is exactly the upgrade's own.
                float rf = max(0.0, _RimFrom - 0.5);
                float rim = smoothstep(0.55 + rf - edgeAA, 0.93 + rf * 0.14 + edgeAA, 1.0 - nv) * rimSoft * (0.4 + 0.6 * saturate(nRim.y + 0.4)) * rimLit * thin;
                // The dark-paint boost only at true silhouette edges (the surface's own normal grazing the view): the rim normal
                // leans on the body-capsule direction, which lies sideways across a wide cloak train, so the boost lit Vex's
                // whole back chalk-white (run 47499256358).
                float edgeOnly = smoothstep(0.45, 0.85, 1.0 - saturate(dot(n0, v)));
                // The same for the plain rim: where the surface itself faces the camera only a share of it is left (reviewer, run
                // 47508595181: Odo's club and Brega's armour went pale all over, the rim covering whole parts).
                rim *= lerp(kRimFacing, 1.0, smoothstep(0.2, 0.6, 1.0 - saturate(dot(n0, v))));
                float darkEdge = darkness * edgeOnly;
                col += _RimColor.rgb * _Rim * HollowAtNight(kHollowNightEdge) * rim * kRimGain * (1.0 + (kDarkRim + kBattleDarkRim * (1.0 - studio)) * darkEdge) * brightEase * calm;
                // Black paint keeps the edge light it had before (the wider band on the detailed normal), where it was the stronger one.
                float rimOld = smoothstep(0.5 + rf, 0.95 + rf * 0.14, 1.0 - saturate(dot(n, v))) * (0.45 + 0.55 * saturate(n.y + 0.4)) * rimSoft * thin;
                float rimNow = rim * kRimGain * (1.0 + (kDarkRim + kBattleDarkRim * (1.0 - studio)) * darkEdge) * brightEase;
                col += _RimColor.rgb * _Rim * HollowAtNight(kHollowNightEdge) * max(rimOld * kOldRim - rimNow, 0.0) * black * calm;
                // The studio kicker: App.HeroCamera scales its colour by the studio share and sets it black at 0, so it is off in battle.
                if (studio > 0.0)
                {
                    float kick = pow(saturate(dot(nRim, _SigilKickDir.xyz)), 1.5) * smoothstep(0.3, 0.85, 1.0 - nv) * thin;
                    if (abs(_SigilDebugView - 6.0) < 0.5) return DbgOut(float3(rimNow, rimOld * kOldRim * black, kick));
                    float3 hue = albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3);   // the surface's colour at full value
                    // The kicker multiplies the surface's colour (reviewer, run 47545360463: as an added near-white it replaced the
                    // colour of a dark prop: Odo's club head from behind read as a white stone, not mossy wood).
                    float lumNow = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                    float3 kickBody = lerp(float3(1.0, 1.0, 1.0), hue, kKickTint) * clamp(lumNow * kKickBody, kKickFloor, kKickCap);
                    col += _SigilKickColor.rgb * kickBody * kick * (1.0 + kDarkKick * darkEdge) * (1.0 - kKickBright * saturate(lum0 * 1.5)) * calm;
                }
                // Close-up form light: near-black paint (a black helmet) gets a faint light from the camera's side, in its own
                // hue, so its planes show; mid and bright paint is untouched (Aldric and Ulfgar were black blobs in close-up).
                // Half the paint's hue; paint at exactly zero has none, so it counts as white (else those texels got half the light: black patches).
                float3 formHue = lerp(float3(1.0, 1.0, 1.0), (albedo + 0.002) / (max(albedo.r, max(albedo.g, albedo.b)) + 0.002), 0.5);
                float3 frontDir = normalize(float3(_SigilKeyDir.x * 0.3, 0.35, _SigilKeyDir.z));
                if (studio > 0.0) col += formHue * (kCloseForm * _SigilClose * studio * darkness * _DarkLift * saturate(dot(n, frontDir) * 0.7 + 0.3));
                // Fold light on dark calm cloth (HeroModels.CalmEdgeOf fold, L454): a cape turned away from the sun gets no direct light, and
                // dark brown paint is too bright for the plate light below, so Pyrrhus's cape was a black hole beside his plate (0,0,0 to
                // 15,1,7 in builds 50686886618 and 50692417402). Mostly the cloth's own hue, stronger on folds facing up and the camera;
                // gone where the sun lights the cloth, on the hero page, and at the default 0 (every hero without a fold value).
                if (_CalmFold > 0.0)
                {
                    float3 foldHue = lerp(float3(1.0, 1.0, 1.0), albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3), 0.75);
                    float foldFace = saturate(dot(n, normalize(float3(v.x, v.y + 0.6, v.z))));
                    float unlit = 1.0 - saturate(diffuse * atten * aoDirect * 2.0);
                    col += foldHue * (_CalmFold * inCalm * (1.0 - studio) * unlit * (0.25 + 0.75 * foldFace * foldFace) * aoDirect * (1.0 - 0.45 * _SigilEnvNight));
                }
                // The plate light on black paint: falls off fast, so each plate turns from light to dark instead of going flat grey.
                // In battle it comes from above the camera's side (the sun's side on the ground plane).
                float3 plateDir = normalize(lerp(float3(v.x, v.y + 0.6, v.z) + light.direction * 0.5, frontDir, studio));
                float plate = saturate(dot(n, plateDir));
                float plateGain = lerp(kFormBattle * (1.0 - 0.45 * _SigilEnvNight), kFormPage * (1.0 - 0.4 * _SigilClose), studio);   // less at night and on top of the close-up light
                plateGain = lerp(kFormPlain, plateGain, saturate(_SigilGraded));
                col += formHue * (plateGain * black * plate * plate * thin);
                // No night rim deep inside a crevice (a collar under a helm, a neck inside a shell): no light reaches it, and it read
                // as a flat pale patch (a collar inside a helm, run 47982472676). Only deep cavities: the outer silhouette keeps all of it.
                if (_SigilNightRim > 0.0)
                {
                    float cavity = smoothstep(kCavityLo, kCavityHi, ao);
                    col += _RimColor.rgb * (_SigilNightRim * HollowAtNight(kHollowNight) * (1.0 - studio) * smoothstep(0.3 + rf - edgeAA, 0.9 + edgeAA, 1.0 - nv) * calm * rimSoft * cavity * thin);
                }
                // key-side edge light (Core/BattleLight _SigilEdge, main): the sun's colour on the lit edge of the silhouette, on the
                // detailed normal as in the look before this upgrade; it starts at the hero's rim start (RimFromEdgeTests).
                if (_SigilEdge > 0.0)
                {
                    float nvKey = saturate(dot(n, v));
                    col += light.color * (_SigilEdge * 0.6 * smoothstep(0.45 + rf, 0.95, 1.0 - nvKey) * saturate(dot(n, light.direction) + 0.35) * calm) * HollowAtNight(kHollowNightEdge);
                }

                if (_HornFire > 0.0 && surface > 0.0 && InRect(_HornRect, i.uv) > 0.0)
                {
                    float4 fire = HornFlame(i.positionWS - axisWS, lerp(0.60, 0.80, (1.0 - i.uv.y - _HornRect.y) / max(_HornRect.w - _HornRect.y, 1e-4)));
                    col = lerp(col * 0.8 + float3(0.16, 0.035, 0.0) * _HornFire, fire.rgb * _HornFire, fire.a * 0.9);   // the horn between the flames glows a little
                }
                col += GlowOf(mask.b, i.uv, i.positionWS);   // the Titan: its seam ramp (TitanSeam)
                col += _RidgeColor.rgb * mask.r;
                return col;
            }

            // Hollow enemy copies: half desaturated, pulled halfway to a dark purple.
            float3 HollowTint(float3 c)
            {
                float3 s = pow(max(c, 0.0), 1.0 / 2.2); // to gamma (close to sRGB) and back
                // White and pale dresses read as a light pink wash (review E1): above the knee the albedo bends down toward the
                // robed foes' dark range (white ends near 0.38), below it nothing changes, so every Hollow reads dark violet.
                float3 over = max(s - kHollowKnee, 0.0);
                s = min(s, kHollowKnee) + over / (1.0 + over * kHollowBend);
                float g = dot(s, float3(0.3, 0.6, 0.1));
                return pow(((s + g) * 0.5 + float3(0.180, 0.122, 0.2)) * 0.5, 2.2);
            }

            // What glows on a Hollow: veins of corruption in broken patches, a slow pulse climbing the body (never a flash), and the
            // hot edge of a crumbling one. The veins are the same size on every piece: cells per UV follow how many metres the piece's
            // UVs span here (a skirt's small island and a face's big one alike), in steps of two so they never slide.
            float3 HollowGlow(float2 uv, float3 posWS, float3 dp1, float3 dp2, float2 duv1, float2 duv2)
            {
                float3 c = 0;
                if (_HollowVein > 0.0)
                {
                    float metres = sqrt(length(cross(dp1, dp2)) / max(abs(duv1.x * duv2.y - duv1.y * duv2.x), 1e-12));   // per UV unit
                    float cells = exp2(round(log2(clamp(metres * 6.0, 2.0, 512.0))));
                    float2 p = uv * cells;
                    p += (HNoise(p * 0.7 + 3.7) - 0.5) * 1.6;
                    float px = max(length(duv1), length(duv2)) * cells;         // cells across one pixel: a vein is never thinner than a pixel
                    float fine = saturate(1.7 - px * 3.0);                       // far away the veins would crowd into specks: they fade out instead
                    float vein = 1.0 - smoothstep(0.004, 0.02 + px * 0.8, abs(HNoise(p) - 0.5));
                    float area = smoothstep(0.42, 0.62, HNoise(uv * cells * 0.33 + 19.0));   // under half of the body
                    float pulse = 0.65 + 0.35 * sin(_Time.y * 1.5 - posWS.y * 2.6 + posWS.x * 0.8);
                    c += float3(1.35, 0.09, 0.09) * (vein * area * pulse * fine * _HollowVein);
                }
                if (_Dissolve > 0.0) c += _DissolveColor.rgb * (1.0 - saturate(CrumbleLeft(uv) / 0.08));
                return c;
            }

            half4 Frag(Varyings i, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                float4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(base.a - _Cutoff);
                Crumble(i.uv);
                float4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                float4 nRaw = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv);
                float3 nTS = UnpackNormalScale(nRaw, _BumpScale);
                // Two-sided heroes (Client/TwoSided.cs sets Cull Off for single-layer shells: capes, hems, half-shell legs):
                // a back face is lit as the inside of the cloth, so its normal is flipped. With the default Cull Back every
                // pixel is a front face and this changes nothing. The UV-derivative frame below follows n0, so the normal
                // map flips with it.
                // A back face whose own normal already faces the camera is cloth turned inside out by the skinning (two
                // spring chains crossing fold the strip between them: Ilsabet's hip cloth, L392). Flipping that normal
                // pointed it away, so the element rim lit the whole strip at full strength (flat salmon). Such a face
                // keeps its normal. Front faces, and every pixel of a single-sided (Cull Back) hero, are unchanged.
                float3 nG = normalize(i.normalWS);
                float3 n0 = (frontFace || dot(nG, GetWorldSpaceNormalizeViewDir(i.positionWS)) > 0.0) ? nG : -nG;
                if (_Surface > 0.0 && frontFace)
                {   // A face that is seen but whose normal points away (Ashmira's capelet: cloth folded over itself on her shoulders) took the full
                    // rim and showed as pale pink stripes and patches. Its normal is mirrored to the viewer's side.
                    float away = dot(n0, GetWorldSpaceNormalizeViewDir(i.positionWS));
                    if (away < 0.0) n0 = normalize(n0 - 2.0 * away * GetWorldSpaceNormalizeViewDir(i.positionWS));
                }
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

                if (_Hollow > 0.5) base.rgb = HollowTint(base.rgb);
                float hairBody;
                float3 albedo = SigilHairFade(i.hair, base.rgb * _Tint.rgb, hairBody);   // other pixels: unchanged
                i.hair.z = hairBody;   // ShadeHero reads the hair share from here
                float cloth = lerp(_ClothLift, 1.0, i.color.g);   // 1 for every hero without a ClothLiftOf row
                if (_Hollow < 0.5)
                {   // midtone lift: only albedo darker than 0.25 luma rises (BattleLight.Lifted)
                    float lum = max(dot(albedo, float3(0.2126, 0.7152, 0.0722)), 1e-4);
                    float lt = lum + cloth * _SigilLift * saturate(1.0 - lum / 0.25) * 0.25 * _MidLift;
                    float ls = min(lt / lum, 3.0);
                    albedo = albedo * ls + (lt - lum * ls);
                }
                float metal = mask.r * _Metallic;
                float smooth = mask.a * _Smoothness;
                float ao = lerp(1.0, mask.g * lerp(SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).r, 1.0, _SigilPre154), _OcclusionStrength);
                ao = SigilHairAo(hairBody, ao);   // the fine hair layer: the hair shell's occlusion, not the covered scalp's

                // Texels of the albedo under one pixel (derivatives outside the branch below): 1 at the hero page, 3-8 in battle.
                float2 tx1 = duv1 * _BaseMap_TexelSize.zw, tx2 = duv2 * _BaseMap_TexelSize.zw;
                float texelsPerPixel = sqrt(max(dot(tx1, tx1), dot(tx2, tx2)));
                float edgeAA = min(fwidth(dot(n0, v)), 0.5);   // how much the facing changes across one pixel (rim AA)
                float thinPx = length(fwidth(n0));               // how much the surface turns across one pixel (thin parts, ShadeHero)
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                if (_SigilDebugView > 0.5)
                {
                    float dv = round(_SigilDebugView);
                    if (dv == 1.0) return half4(albedo, 1.0);
                    if (dv == 2.0) return half4(DbgOut(n * 0.5 + 0.5), 1.0);
                    if (dv == 3.0) return half4(DbgOut(n0 * 0.5 + 0.5), 1.0);
                    if (dv == 4.0) return half4(DbgOut(nRaw.rgb), 1.0);
                    if (dv == 5.0) return half4(DbgOut(ao.xxx), 1.0);
                    if (dv == 7.0) return half4(DbgOut(light.shadowAttenuation.xxx), 1.0);
                    if (dv == 8.0) return half4(DbgOut(i.color.rgb), 1.0);
                    if (dv == 9.0) { albedo = float3(0.18, 0.18, 0.18); base.rgb = albedo; }
                }
                if (_SigilPreShade < 0.5)
                {
                    float3 blur = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, max(kEvenLod, log2(max(texelsPerPixel, 1.0)))).rgb * _BaseColor.rgb;
                    if (_Hollow > 0.5) blur = HollowTint(blur);
                    blur = SigilHairEven(hairBody, blur * _Tint.rgb);   // on the hair layer: the hair's mean colour, not the scalp's
                    if (_Hollow < 0.5)
                    {   // the same midtone lift on the blurred albedo, so ShadeHero compares like with like
                        float lumB = max(dot(blur, float3(0.2126, 0.7152, 0.0722)), 1e-4);
                        float ltB = lumB + cloth * _SigilLift * saturate(1.0 - lumB / 0.25) * 0.25 * _MidLift;
                        float lsB = min(ltB / lumB, 3.0);
                        blur = blur * lsB + (ltB - lumB * lsB);
                    }
                    if (abs(_SigilDebugView - 9.0) < 0.5) blur = albedo;
                    float3 shaded = ShadeHero(i, base, mask, nRaw, n0, t, b, v, albedo, blur, metal, smooth, ao, texelsPerPixel, edgeAA, thinPx, light, duv1, duv2);
                    if (_Hollow > 0.5) shaded += HollowGlow(i.uv, i.positionWS, dp1, dp2, duv1, duv2);
                    return half4(abs(_SigilDebugView - 6.0) < 0.5 ? shaded : MixFog(shaded, i.fogFactor), 1.0);
                }
                // ---- before the 2026-12-04 shading upgrade (kept for the tour's A/B frames) ----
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
                    env = SceneEnv(env, up, 1.0);
                    env *= envNight;
                    float fres = 0.6 + 0.4 * pow(1.0 - saturate(dot(n, v)), 3.0);
                    col += lerp(float3(0.04, 0.04, 0.04), albedo, metal) * env * fres * metal * (0.3 + 0.7 * smooth) * _EnvStrength * ao;
                }
                // --- end metal reflection ---
                if (_Hollow > 0.5) col = HollowLit(col) + albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3) * (kHollowFloor * wrapped);   // as in the full path

                float nv = saturate(dot(n, v));
                col += albedo * _Sheen * (1.0 - metal) * pow(1.0 - nv, 3.0) * 0.6 * light.color;
                float rim = smoothstep(_RimFrom, 0.95 + max(0.0, _RimFrom - 0.5) * 0.14, 1.0 - nv) * (0.45 + 0.55 * saturate(n.y + 0.4));
                col += _RimColor.rgb * _Rim * HollowAtNight(kHollowNightEdge) * rim;
                col += _RimColor.rgb * (_SigilNightRim * HollowAtNight(kHollowNight) * smoothstep(_RimFrom - 0.2, 0.9, 1.0 - nv));
                // key-side edge light: the sun's colour on the lit edge of the silhouette, added so it shows on black cloth.
                // It starts later on a hero with a narrower rim (HeroModels.RimOf, L391: Ilsabet's black plate); at the default
                // _RimFrom 0.5 the start is exactly 0.45, as before, for every other hero (Tests~/RimFromEdgeTests).
                col += light.color * (_SigilEdge * 0.6 * smoothstep(0.45 + max(0.0, _RimFrom - 0.5), 0.95, 1.0 - nv) * saturate(dot(n, light.direction) + 0.35)) * HollowAtNight(kHollowNightEdge);

                col += GlowOf(mask.b, i.uv, i.positionWS);
                col += _RidgeColor.rgb * mask.r;   // the Titan's crystal ridges (black on every other hero: their mask R is 0)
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
                Crumble(i.uv);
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
                Crumble(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
