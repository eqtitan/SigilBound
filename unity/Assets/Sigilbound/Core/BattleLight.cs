// Battle light and hero readability in every light (owner-approved screenshot review, stages D and F; owner direction
// 2026-12-04 "heroes that amaze players"). Plain numbers so Tests~/BattleLightTests.cs checks the limits outside Unity;
// Client/Arena.cs (BrightenBattle, Build) and the two character shaders read them.
//
// The owner's reference battle: a bright warm key light, a lighter floor and real shadows. Before this, the battle light
// was the arena's own sun x1.5 plus ambient x1.7: the ambient flattened every shadow and the floor stayed the biome's
// mid-dark ground. Now the key is warm and stronger, the ambient lifts less (so the key's shadows read), the floor's
// albedo is raised in battle only, and the shadow distance reaches the far enemies at #87's camera.
//
// Dark heroes (Ulfgar, Morwenna, Vex): light multiplies albedo, so no light makes a near-black outfit read (L104). Two
// separations that work in every light, not only at night:
//   - a key-side edge light (_SigilEdge): the sun's colour along the lit edge of the silhouette, added (not multiplied by
//     the albedo), so it shows on black cloth; strongest at dusk and in the dark (indoor) lairs, faint by day;
//   - a midtone lift (_SigilLift) inside the shaders: only albedo darker than DarkBelow is raised toward it, hue kept, so
//     bright heroes are untouched and black cloth becomes a readable charcoal with its folds.
// Night keeps its owner-approved element edge glow (NightLights.EdgeShipped); the edge light is off at night.
using System;

namespace Sigilbound.Core
{
    public static class BattleLight
    {
        // Smoke-tour A/B only (ShotsMode NightTour): true restores the pre-change battle light and no edge light or lift,
        // so one build shoots matched before/after frames. Never set in play.
        public static bool Before;
        // Smoke-tour cost split only (ShotsMode NightTour, L374): with Before false, 0 = the shipped light (play), 1 = its light
        // only (key, ambient, floor, shadow distance; no edge light or lift), 2 = its shader terms only (edge light and lift under
        // the old light). The tour times each half against "before" so a frame-cost overrun names its cause. Never set in play.
        public static int TourPart;
        public static bool LightOn => !Before && TourPart != 2;
        public static bool ShaderOn => !Before && TourPart != 1;

        // ---------- the key light ----------
        // The key's colour: a warm white blended over the arena's (band) sun colour.
        public static readonly double[] KeyWarm = { 1.0, 0.88, 0.70 };
        public const double KeyWarmMix = 0.55;
        // Its strength: the arena's sun x KeyK, at least KeyMin, at most KeyMax (a bright noon must not burn the heroes white).
        public const double KeyK = 1.65, KeyMin = 1.45, KeyMax = 2.1;
        public static double Key(double sun) => Math.Min(KeyMax, Math.Max(KeyMin, sun * KeyK));
        // The pre-change values (Arena.BattleSunK/BattleSunMin), for Before.
        public const double KeyKBefore = 1.5, KeyMinBefore = 1.15;
        public static double KeyBefore(double sun) => Math.Max(KeyMinBefore, sun * KeyKBefore);
        // From the upper left of the battle camera (unchanged), a little lower so shadows have length on the floor.
        public const float KeyPitch = 44f, KeyYaw = 35f;

        // ---------- ambient ----------
        // ambient' = min(1, ambient x AmbientK + AmbientAdd). Lower than before (1.7, 0.06): the key/ambient ratio is what
        // makes a shadow visible.
        public const double AmbientK = 1.35, AmbientAdd = 0.05;
        public const double AmbientKBefore = 1.7, AmbientAddBefore = 0.06;
        public static double Ambient(double a, bool before = false) => Math.Min(1, before ? a * AmbientKBefore + AmbientAddBefore : a * AmbientK + AmbientAdd);
        // Key over ambient (luma) at a typical day arena: at least this, so a hero's shadow side and its cast shadow read.
        public static double Contrast(double sun, double ambient, bool before = false) =>
            (before ? KeyBefore(sun) : Key(sun)) / Math.Max(1e-3, Ambient(ambient, before));

        // ---------- shadows ----------
        // The sun's shadow strength in battle (Unity default 1; the arena keeps its own outside battles).
        public const double ShadowStrength = 0.82;
        // Shadows are cut at the tier's shadow distance. #87's camera sits ~20 m from the centre, so Medium's 16 m dropped
        // the far enemies' shadows: in battle the distance covers the camera's distance plus the line's depth.
        public static readonly float[] TierShadowDistance = { 0f, 16f, 22f, 28f };
        public const float ShadowReach = 9f;
        public static float ShadowDistance(int tier, float camToCentre) =>
            tier <= 0 ? 0f : Math.Max(TierShadowDistance[Math.Min(3, tier)], camToCentre + ShadowReach);

        // ---------- the floor ----------
        // The ground material's base colour x FloorLift in battle (a lighter floor the heroes stand out on). The base colour
        // multiplies the painted ground texture (white on the painted field), so it may go over 1; capped per channel.
        public const double FloorLift = 1.28, FloorCap = 1.6;
        public static double Floor(double c) => Math.Min(FloorCap, c * FloorLift);

        // ---------- night (battle-scenes review A3) ----------
        // By night (story night stops, Hard mode, the real moon) the floor went near-black navy and heroes read as dim shapes:
        // the world tint (0.7) and the cool, dark ambient leave the lit floor around sRGB 0.19. Two lifts that keep the sky
        // and the far field dark, so it still reads as night:
        //   - the floor's base colour is raised more than by day (same material set-and-restore as the day lift, L374);
        //   - a soft moonlit pool under the fight: cool quads in NightLights' existing pool mesh (no new material or light;
        //     zero extra draws where the stop already has night pools). Low gets the wide pool only, Medium+ a core too.
        // Expected floor under the heroes: about sRGB 0.30, the middle of the pool 0.37, the field beyond the pool ~0.21.
        // Night by look: a night stop, or a biome whose sky is night-dark at every hour (Biome.DarkSky: chapter 8's amethyst
        // badlands, proof 50247432442: 08-1 and 08-3 stayed violet-dark with dim heroes).
        public static bool NightLook(bool night, bool darkSky) => night || darkSky;
        public const double NightFloorLift = 1.6, NightFloorCap = 2.0;
        public static double Floor(double c, bool night) => night ? Math.Min(NightFloorCap, c * NightFloorLift) : Floor(c);
        // The pool's colour (linear, blended over the floor) and peak alpha per quad; sizes are x the battle rim's half-axes
        // (BattleLayout.Rx/Rz), centred on BattleLayout.Centre. The shared radial texture falls off as (1 - d)^2.2.
        public static readonly double[] MoonPoolColor = { 0.25, 0.30, 0.42 };
        public const double MoonPoolWide = 1.9, MoonPoolWideAlpha = 0.22, MoonPoolWideAlphaLow = 0.26;
        public const double MoonPoolCore = 1.05, MoonPoolCoreAlpha = 0.12;
        public static int MoonPoolQuads(int tier) => tier <= 0 ? 1 : 2;
        // The pool's alpha at distance d (0 centre, 1 edge) of one quad, as the shared radial texture draws it.
        public static double PoolAlpha(double peak, double d) => d >= 1 ? 0 : peak * Math.Pow(1 - Math.Max(0, d), 2.2);
        // A floor of linear value f under the pool at d (the wide quad's d; the core quad's is d x Wide/Core).
        public static double UnderPool(double f, double d, int tier)
        {
            double c = 0.2126 * MoonPoolColor[0] + 0.7152 * MoonPoolColor[1] + 0.0722 * MoonPoolColor[2];
            double a = PoolAlpha(tier <= 0 ? MoonPoolWideAlphaLow : MoonPoolWideAlpha, d);
            f = f * (1 - a) + c * a;
            if (MoonPoolQuads(tier) > 1) { a = PoolAlpha(MoonPoolCoreAlpha, d * MoonPoolWide / MoonPoolCore); f = f * (1 - a) + c * a; }
            return f;
        }
        // The lair reveal by night was almost black: the landmark stands past the night fog's start (fog x0.8) in the dark
        // navy fog colour, lit only by its rim light. While the reveal plays at night the fog is pushed back and the lair's
        // existing rim light (Arena.LairRim, one point light on every tier) is raised; both are put back when it ends.
        public const double RevealFogK = 1.6, RevealRimK = 2.2, RevealRimRangeK = 1.4;
        // The fog push and rim boost alone moved the night reveal only 15 -> 21 (0-255, proof 50247432442): the rim light is one
        // point light that the per-object light limit may drop on a big landmark, and the painted sky behind the title is
        // unlit. So the reveal by night also raises the key and the ambient (every lit surface on every tier: the lair, the
        // foes, the ground) and the painted sky and ridges' base colour (unlit, so a multiply keeps their night blue, no grey
        // wash), all put back when the reveal ends. Ambient capped per channel; the sky multiply is linear.
        public const double RevealKeyK = 1.6, RevealAmbK = 3.4, RevealAmbCap = 0.8, RevealSkyK = 4.2;
        public static double RevealAmb(double a) => Math.Min(RevealAmbCap, Math.Max(a, a * RevealAmbK));
        // sRGB -> linear and back (Rec. 709 curve), for the expectations below.
        public static double ToLinear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        public static double ToSrgb(double l) => l <= 0.0031308 ? l * 12.92 : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;
        // The reveal frame's lit region (lair, foes, ground) under the raised key and ambient: lit linear value v from a key
        // share k (the rest ambient), as a factor. A typical night landmark face takes about half its light from each.
        public static double RevealLitK(double keyShare = 0.5) => keyShare * RevealKeyK + (1 - keyShare) * RevealAmbK;
        // Expected reveal region mean (0-255) from the proof's 21: the lit half scaled by RevealLitK, the sky half by RevealSkyK.
        public static double RevealExpect(double now255, double litShare = 0.6)
        {
            double l = ToLinear(now255 / 255.0);
            return 255 * ToSrgb(l * (litShare * RevealLitK() + (1 - litShare) * RevealSkyK));
        }

        // ---------- what the night tour should log (judge the build-apk run against these; L377) ----------
        // SBLIGHT floor= is the screen luma at the battle rim's centre (the moon pool's middle); "before" is BattleLight.Before
        // (no battle floor lift, no pool), "after" the shipped light. Ratios are after/before of the floor= value (sRGB), from
        // the offline floor model: light-night (10-6 by night) and light-deep (8-3, a DarkSky stop) get the night lift and pool;
        // day, dusk and forge only the day lift (unchanged by A3). Hero luma (the middle of each hero's box) after/before
        // >= HeroLumaMin in every case: the key is the same, the floor behind them only lighter.
        public static (double lo, double model, double hi) ExpectFloorRatio(bool nightLook)
        {
            const double f = 0.03;   // a dark night floor (linear) before the battle's lift
            double model = nightLook ? ToSrgb(UnderPool(f * NightFloorLift, 0, 2)) / ToSrgb(f) : ToSrgb(f * FloorLift) / ToSrgb(f);
            return (model * 0.8, model, model * 1.2);
        }
        public const double HeroLumaMin = 0.95;

        // ---------- dark heroes ----------
        // Midtone lift: albedo with luma l < DarkBelow is raised to l + Lift x (1 - l / DarkBelow) x DarkBelow (hue kept;
        // brighter albedo unchanged). A near-black 0.02 becomes ~0.06 (sRGB 0.15 -> 0.27, a charcoal), 0.3 stays 0.3.
        public const double Lift = 0.17, DarkBelow = 0.25;
        public static double Lifted(double l, double lift = Lift) => l >= DarkBelow ? l : l + lift * (1 - l / DarkBelow) * DarkBelow;
        // The edge light's strength per mood (Core/StoryScenes.Mood), and in dark lairs (WorldTint under DarkWorld: the
        // indoor-feeling stops such as the Hollow Deep and the Sunken Cathedral). Off at night (the night edge glow).
        public static double Edge(Mood mood, bool night, double worldTint)
        {
            if (night) return 0;
            double e = mood switch { Mood.Day => 0.35, Mood.Late => 0.45, Mood.Golden => 0.6, Mood.Dusk => 0.8, _ => 0.35 };
            return worldTint < DarkWorld ? Math.Max(e, 0.75) : e;
        }
        public const double DarkWorld = 0.8;
        // The Titan's arena keeps its own light and gets neither (its cinematics were lit for it).
    }
}
