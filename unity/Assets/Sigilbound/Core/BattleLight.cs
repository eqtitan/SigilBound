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
        // Smoke-tour cost split only (ShotsMode NightTour, L371): with Before false, 0 = the shipped light (play), 1 = its light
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
