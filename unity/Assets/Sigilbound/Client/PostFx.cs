// URP post-processing built in code: ACES tone mapping (as the web), bloom on bright glows
// (post.mjs threshold 0.88), and a per-arena colour grade translated from postfx2.mjs LUT_PRESETS
// (temperature/tint, saturation, contrast, split toning). Quality tiers: Low has no post-processing,
// Medium grades without bloom, High and Ultra grade with bloom (as post.mjs).
using UnityEngine;
#if SB_URP
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace Sigilbound.Client
{
    public static class PostFx
    {
        // postfx2.mjs LUT_PRESETS (temperature, tint, saturation, contrast, shadowHue, shadowAmount,
        // highlightHue, highlightAmount, splitBalance), by scenery theme.
        sealed class Grade { public float Temp, Tint, Sat = 1, Contrast, ShHue = 220, ShAmt, HiHue = 40, HiAmt, Balance, Day = 0.25f; }
        static readonly Grade[] Themes =
        {
            new Grade { Temp = 0.12f, ShHue = 235, ShAmt = 0.10f, HiHue = 32, HiAmt = 0.10f, Contrast = 0.10f, Sat = 1.03f, Day = 0.4f },  // dusk forest
            new Grade { Temp = -0.06f, ShHue = 195, ShAmt = 0.12f, HiHue = 35, HiAmt = 0.07f, Contrast = 0.08f, Day = 0.4f },              // teal shore
            new Grade { Temp = 0.10f, ShHue = 215, ShAmt = 0.09f, HiHue = 30, HiAmt = 0.10f, Contrast = 0.12f, Sat = 0.98f, Day = 0.55f },  // red badlands
            new Grade { Tint = -0.06f, ShHue = 165, ShAmt = 0.12f, HiHue = 58, HiAmt = 0.06f, Contrast = 0.06f, Sat = 0.94f }, // green marsh
            new Grade { Temp = 0.10f, ShHue = 260, ShAmt = 0.09f, HiHue = 45, HiAmt = 0.14f, Contrast = 0.10f },               // gold ruins
            new Grade { ShHue = 275, ShAmt = 0.09f, HiHue = 335, HiAmt = 0.06f, Contrast = 0.05f, Sat = 1.03f },               // blossom forest
            new Grade { Temp = -0.20f, ShHue = 225, ShAmt = 0.16f, HiHue = 200, HiAmt = 0.05f, Contrast = 0.09f, Sat = 0.88f },// moonlit shore
            new Grade { ShHue = 268, ShAmt = 0.14f, HiHue = 340, HiAmt = 0.07f, Contrast = 0.11f, Day = 0.4f },                            // amethyst badlands
            new Grade { ShHue = 182, ShAmt = 0.15f, HiHue = 175, HiAmt = 0.05f, Contrast = 0.09f, Sat = 0.96f, Day = 0.45f },               // glow marsh
            new Grade { Temp = 0.18f, ShHue = 200, ShAmt = 0.07f, HiHue = 26, HiAmt = 0.16f, Contrast = 0.15f, Day = 0.5f },               // burning ruins
            // act 2
            new Grade { Temp = 0.08f, ShHue = 210, ShAmt = 0.12f, HiHue = 36, HiAmt = 0.12f, Contrast = 0.1f, Day = 0.4f },                // saltreach harbor
            new Grade { Tint = -0.08f, ShHue = 150, ShAmt = 0.16f, HiHue = 80, HiAmt = 0.05f, Contrast = 0.12f, Sat = 0.85f, Day = 0.85f },  // black fens
            new Grade { Temp = -0.1f, ShHue = 230, ShAmt = 0.12f, HiHue = 210, HiAmt = 0.06f, Contrast = 0.08f, Sat = 0.8f, Day = 0.4f },   // wraithmoor barrows
            new Grade { Temp = 0.22f, ShHue = 350, ShAmt = 0.1f, HiHue = 24, HiAmt = 0.18f, Contrast = 0.16f, Sat = 1.05f, Day = 0.6f },   // ember groves
            new Grade { Temp = -0.18f, ShHue = 215, ShAmt = 0.16f, HiHue = 200, HiAmt = 0.08f, Contrast = 0.14f, Sat = 0.82f, Day = 0.75f }, // storm coast
            new Grade { Temp = 0.04f, ShHue = 205, ShAmt = 0.08f, HiHue = 45, HiAmt = 0.08f, Contrast = 0.06f, Sat = 0.9f },   // glass desert (theme 15)
            new Grade { Temp = -0.16f, ShHue = 222, ShAmt = 0.15f, HiHue = 205, HiAmt = 0.06f, Contrast = 0.12f, Sat = 0.84f }, // stormcrown crag (theme 16)
        };
        static readonly Grade Titan = new Grade { Temp = 0.14f, ShHue = 350, ShAmt = 0.12f, HiHue = 28, HiAmt = 0.13f, Contrast = 0.17f, Sat = 1.02f, Day = (float)Sigilbound.Core.TitanLight.Exposure };
        static readonly Grade Neutral = new Grade { Day = 0f };

        // the tier last set (the test-build debug view restores it, App.DebugViews)
#if SB_URP
        public static int Tier => _tier;
#else
        public static int Tier => 0;
#endif

#if SB_URP
        static Volume _volume; static Tonemapping _tone; static Bloom _bloom; static ColorAdjustments _color; static WhiteBalance _wb; static SplitToning _split;
        static DepthOfField _dof;
        static Camera _cam; static int _tier = 2;

        static void Ensure()
        {
            if (_volume != null) return;
            var go = new GameObject("PostFx"); Object.DontDestroyOnLoad(go);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true; _volume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.sharedProfile = profile;
            _tone = profile.Add<Tonemapping>(true); _tone.mode.Override(TonemappingMode.ACES);
            _bloom = profile.Add<Bloom>(true);
            _bloom.threshold.Override(0.88f); _bloom.scatter.Override(0.65f); _bloom.intensity.Override(0.8f); _bloom.highQualityFiltering.Override(false);
            _color = profile.Add<ColorAdjustments>(true);
            _wb = profile.Add<WhiteBalance>(true);
            _split = profile.Add<SplitToning>(true);
            // Hero page close-up only (SetHeroFocus): Gaussian (the cheap mode, half resolution), background only.
            _dof = profile.Add<DepthOfField>(true);
            _dof.mode.Override(DepthOfFieldMode.Gaussian); _dof.highQualitySampling.Override(false); _dof.active = false;
        }
#endif

        public static void Init(Camera cam)
        {
#if SB_URP
            _cam = cam; Ensure(); SetTier(_tier);
#endif
        }

        // Tiers 0 Low .. 3 Ultra: Low no post at all, Medium grade only, High/Ultra grade + bloom.
        public static void SetTier(int tier)
        {
#if SB_URP
            _tier = tier;
            Shader.SetGlobalFloat("_SigilGraded", tier >= 1 ? 1f : 0f);   // the hero shader sizes its light on black armour for the tone curve (L323)
            if (_cam != null) { var data = _cam.GetUniversalAdditionalCameraData(); if (data != null) { data.renderPostProcessing = tier >= 1 && !_covered; data.dithering = tier >= 1; } }   // dithering: no rings in soft dark gradients (hero page halo)
            if (_bloom != null) { _bloom.active = tier >= 2; BloomFor(); _bloom.highQualityFiltering.Override(tier >= 3); }
#endif
        }

#if SB_URP
        // The town's picture has its own glow painted in, so only the brightest live light blooms over it, and less.
        static void BloomFor() { _bloom.intensity.Override(_town ? 0.3f : _tier >= 3 ? 0.9f : 0.8f); _bloom.threshold.Override(_town ? 1.0f : 0.88f); }
#endif
        // Hero page close-up (owner, #107 sheet): the backdrop and forest behind the hero go soft, like a portrait lens, so
        // the face and armour stand out. focus = metres from the camera to the hero; null = off. High and Ultra only
        // (Medium has no budget for it; Low has no post-processing at all).
        const float FocusBehind = 1.8f, BlurFull = 5.5f, BlurRadius = 1.6f;   // metres past the hero: blur starts (past a reaching sword or a spread cape), full at; radius
        public static void SetHeroFocus(float? focus, bool battle = false)
        {
#if SB_URP
            if (_dof == null) return;
            bool on = Sigilbound.Core.PerfBudgets.DofAllowed(_tier, focus.HasValue, battle);   // hero page close-up, High and up, never in battle
            if (_dof.active != on) _dof.active = on;
            if (!on) return;
            _dof.gaussianStart.Override(focus.Value + FocusBehind); _dof.gaussianEnd.Override(focus.Value + BlurFull);
            _dof.gaussianMaxRadius.Override(BlurRadius);
#endif
        }

        // A full-screen menu covers the arena (Arena.SetCovered): no post pass for a scene nobody sees.
        static bool _covered;
        public static void SetCovered(bool covered)
        {
            if (_covered == covered) return;
            _covered = covered;
#if SB_URP
            SetTier(_tier);
#endif
        }

        // Battle arena grade (postfx2 lutPresetForChapter: chapter % 10 themes, the Titan caldera).
        // night: Hard mode and the routes' night stops: a cooler, slightly less saturated grade.
        static (int, bool, bool, bool) _last; static bool _town;
        // The home town is painted with its own night and is already tone mapped: a neutral grade while it stands, then the arena's again (TownView).
        public static void Town(bool on)
        {
            if (_town == on) return;
            var l = _last; _town = on;
#if SB_URP
            Ensure(); _tone.mode.Override(on ? TonemappingMode.None : TonemappingMode.ACES); BloomFor();
#endif
            if (on) { SetArena(0, false, false); _last = l; } else SetArena(l.Item1, l.Item2, l.Item3, l.Item4);
        }
        public static void SetArena(int chapter, bool titan, bool battle, bool night = false)
        {
            _last = (chapter, titan, battle, night);
#if SB_URP
            Ensure();
            var g = !battle ? Neutral : titan ? Titan : Themes[Mathf.Clamp(Sigilbound.Core.GameData.ThemeOf(chapter), 0, Themes.Length - 1)];
            float temp = g.Temp - (night ? 0.06f : 0), sat = g.Sat * (night ? 0.94f : 1), contrast = g.Contrast + (night ? 0.04f : 0);
            _wb.temperature.Override(temp * 60f); _wb.tint.Override(g.Tint * 60f);
            _sat = (sat - 1) * 100f; _con = contrast * 100f; _color.saturation.Override(_sat); _color.contrast.Override(_con);
            // An eye used to the dark: the dark biomes (chapter 15's black shore) stayed near-black under any night light.
            // By day the same dark lands got nothing, so noon was darker than midnight (measured 2026-12-31: chapter 15 mean 43 of 255
            // at noon, 53 at night; chapter 3 75 and 93): each theme has its own daylight (Grade.Day, stops).
            _color.postExposure.Override(night ? NightExposure : g.Day);
            _split.shadows.Override(night ? Toned(228, g.ShAmt) : Toned(g.ShHue, g.ShAmt)); _split.highlights.Override(Toned(g.HiHue, g.HiAmt)); _split.balance.Override(g.Balance * 100f);
#endif
        }
        // The impact frame (Core/HitFeel): the grade is drained and hardened for a few frames as a heavy blow lands. Settings > Flash
        // effects scales it, and nothing happens on Low (no grade) or behind a full-screen menu.
        static float _impactAt = -9f, _impactReal = -9f; static bool _impactOn; static float _sat, _con;
        public static void ImpactFrame()
        {
            if (Access.FlashScale <= 0f || Time.unscaledTime - _impactReal < (float)Sigilbound.Core.HitFeel.FrameGap) return;
            _impactAt = Time.time; _impactReal = Time.unscaledTime; _impactOn = true;
        }
        // Once a frame (Arena.LateUpdate).
        public static void Tick()
        {
            if (!_impactOn) return;
            float k = (float)Sigilbound.Core.HitFeel.Frame(Time.time - _impactAt) * Access.FlashScale;
            if (k <= 0f) _impactOn = false;
#if SB_URP
            if (_color == null) return;
            _color.saturation.Override(Mathf.Lerp(_sat, Mathf.Min(_sat, -(float)Sigilbound.Core.HitFeel.FrameDrain), k)); _color.contrast.Override(_con + (float)Sigilbound.Core.HitFeel.FrameContrast * k);
#endif
        }
        const float SplitK = 0.9f;
        const float NightExposure = 0.55f;   // stops
        // SplitToning colours: grey is neutral; push toward the hue by the preset's amount.
        static Color Toned(float hue, float amount) => Color.Lerp(Color.grey, Color.HSVToRGB(hue / 360f, 1f, 1f), Mathf.Clamp01(amount * SplitK));
    }
}
