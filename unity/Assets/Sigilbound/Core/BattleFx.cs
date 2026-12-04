// Battle effect tunables that the art review set limits on (art review M2/M3, PMO P2-9/P2-10), kept as plain
// numbers so the limits are tested outside Unity (Tests~/BattleVisualsTests.cs). Client/SkillFx.cs, Vfx.cs and
// HollowLook.cs read them. Tiers: 0 Low, 1 Medium, 2 High, 3 Ultra.
using System;

namespace Sigilbound.Core
{
    public static class BattleFx
    {
        // ---------- pillars, walls, crowns and domes (SigilFxPillar.shader) ----------
        // The brightest a pillar's edge gets (0-1 of its colour), never opaque: 40-60% as the review asks, a little
        // less on Low (no bloom there to soften it). Flash effects (Access) can only lower it further.
        public static double PillarOpacity(int tier) => new[] { 0.42, 0.48, 0.55, 0.55 }[Clamp(tier)];
        // Where the surface faces the camera (in front of the unit) only this fraction of the edge shows.
        public const double PillarCore = 0.12;
        public const double PillarFresnel = 2.0;
        // A pillar on a unit lasts at most this long (seconds): it marks the hit, then gets out of the way.
        public const double MaxLifeOnTarget = 0.75;
        public static double LifeOnTarget(double asked) => Math.Min(asked, MaxLifeOnTarget);
        // Its top fades over this fraction of its height (uv), its foot feathers over FadeBottom.
        public const double FadeTop = 0.6, FadeBottom = 0.12;

        // ---------- cast circles ----------
        // A caster's circle matches its element floor disc (CharacterView.Aura: 1.1 m x its scale x its line-up
        // width) instead of a 2.6 m stamp over its neighbours; the disc hides while the circle shows.
        public const double AuraDiameter = 1.1;
        public static double Footprint(double viewScale, double width) => AuraDiameter * Math.Max(0.5, viewScale) * Math.Max(1, width);
        public const double CircleRune = 1.05, CircleGlow = 1.3;   // rune and glow quads, x the footprint
        public const double CircleTime = 0.95;                     // how long the circle (and the hidden disc) lasts

        // ---------- Hollow enemies (HollowLook, SigilHollowOutline.shader) ----------
        // One continuous red outline round the WHOLE silhouette (owner review 2026-12-02, stage C: a stencil mask keeps the
        // inverted hull outside the body, so pieces no longer outline each other), in pixels at 1080 p, by tier (Low keeps
        // it: two unlit position-only draws per piece). Scaled with the screen's height.
        public static double OutlinePx(int tier) => new[] { 2.0, 2.4, 2.8, 3.0 }[Clamp(tier)];
        public static double OutlineWidth(int tier, double screenH) => OutlinePx(tier) * Math.Max(0.5, screenH / 1080.0);
        // The outline's red (linear): a deep crimson line, just over the bloom threshold on High and Ultra (a soft edge, not
        // the old 1.6x hot-pink glow that read as a wireframe), plain on Low and Medium.
        public static readonly double[] HollowRed = { 0.92, 0.07, 0.12 };
        public static double OutlineGain(int tier) => tier >= 2 ? 1.12 : 1.0;
        // The pre-stage-C values, for the tour's matched "before" frames (FxLook.Before) only.
        public static readonly double[] HollowRedBefore = { 1.0, 0.13, 0.2 };
        public static double OutlineGainBefore(int tier) => tier >= 2 ? 1.6 : 1.0;
        // Glowing eyes: two soft dots on the face, sized by the head (the head bone to the head top). Stage C: readable at
        // 70 px tall (ART_DIRECTION pillar 2), where a 1.85 m figure gives ~38 px a metre: each dot is ~0.1 m (4 px of hot
        // core inside a soft halo) instead of 0.05 m (2 px, invisible on the phone).
        public const double EyeUp = 0.38, EyeForward = 0.55, EyeApart = 0.21; // x the head's span
        public const double EyeSizeBefore = 0.22;
        // Owner choice 2026-12-04 ("bigger glowing eyes first"; build 47267153080 still showed a faint dot, none on a head
        // turned three-quarter): each eye is a hot core quad and a soft halo quad (Shaders/SigilHollowEye), pulled
        // EyePull metres toward the camera so the head's own surface never hides it, and faded out only for a head turned
        // away (EyeFade). Sizes are x the head's span.
        public const double EyeSize = 0.62, EyeHalo = 2.4;   // core quad; halo quad = core x EyeHalo
        public const double EyePull = 0.14;                  // metres on a 1.85 m figure, scaled with it
        public static readonly double[] EyeCore = { 1.0, 0.2, 0.12 };     // a red that whitens a little at the centre
        public static readonly double[] EyeHaloRed = { 0.95, 0.05, 0.08 };
        // HDR gain: over the bloom threshold on High and Ultra (the bloom adds a glow); capped to the tier's range with the
        // hue kept (KeepHue), so Low shows a red dot, not a salmon one.
        public static double EyeGain(int tier) => tier >= 2 ? 4.5 : 2.6;
        public const double EyeHaloGain = 0.75;
        public static double[] EyeCoreColour(int tier) => KeepHue(EyeCore[0], EyeCore[1], EyeCore[2], EyeGain(tier), tier);
        public static double[] EyeHaloColour(int tier) => KeepHue(EyeHaloRed[0], EyeHaloRed[1], EyeHaloRed[2], EyeHaloGain, tier);
        // facing: the face's forward against the direction to the camera, on the ground plane (1 facing, 0.7 three-quarter,
        // 0 profile, -1 away). Full from three-quarter round to the front, gone by the time the head faces away.
        public static double EyeFade(double facing) { double x = Math.Min(1, Math.Max(0, (facing + 0.35) / 0.45)); return x * x * (3 - 2 * x); }
        // The eye's core and halo quads in pixels at a given figure height on screen (span 0.24 m on a 1.85 m figure).
        public static double EyePx(double figurePx) => EyeSize * 0.24 * figurePx / 1.85;
        public static double EyeHaloPx(double figurePx) => EyePx(figurePx) * EyeHalo;
        // Death fade (owner review: dead Hollows stayed on the floor as glowing scribbles): the death clip lands, the outline
        // and eyes go out, then the body crumbles away in violet-red embers and is hidden. Seconds.
        public const double FadeAfter = 1.0, FadeTime = 0.9;

        // Relative luminance of a linear colour (Rec. 709): the outline must contrast with every biome's ground.
        public static double Luma(double r, double g, double b) => 0.2126 * r + 0.7152 * g + 0.0722 * b;
        // Readable when its hue stands out from the ground: the red channel leads the ground's by a margin, or it
        // is clearly brighter or darker (a dark violet body inside a bright red line reads on pale ground too).
        public static bool RedReads(double[] ground)
        {
            double gr = ground[0], gg = ground[1], gb = ground[2];
            double redLead = HollowRed[0] - Math.Max(gg, gb) * 0.5 - gr * 0.5; // how much redder the line is
            double contrast = Math.Abs(Luma(HollowRed[0], HollowRed[1], HollowRed[2]) - Luma(gr, gg, gb));
            return redLead > 0.35 || contrast > 0.3;
        }

        // ---------- effect colours (SkillFx.Hdr) ----------
        // The element palettes are HDR (vfx.mjs: cores up to 4.2). ACES tone mapping (Medium and up) turns a saturated colour
        // that bright toward white, and Low (no post) clips each channel at 1, so Shadow's violet core (2.6, 1.1, 4.0) showed
        // as white or grey (the owner's "grey lightning", stage F). Each effect colour now keeps its hue: scaled so its
        // brightest channel is at most FxCap(tier). Low 1 (no channel clips), Medium 1.6, High and Ultra 2.2 (still over
        // the bloom threshold 0.88, so cores glow).
        public static double FxCap(int tier) => new[] { 1.0, 1.6, 2.2, 2.2 }[Clamp(tier)];
        // A colour (r, g, b) x k with its brightest channel held at the tier's cap (hue and saturation kept).
        public static double[] KeepHue(double r, double g, double b, double k, int tier)
        {
            double m = Math.Max(r, Math.Max(g, b)) * k, cap = FxCap(tier), s = m > cap ? cap / m : 1;
            return new[] { r * k * s, g * k * s, b * k * s };
        }
        // Particles smaller than this (metres) are a pixel or two at phone size; sparks and motes are drawn at least this big.
        public const double MinSpark = 0.075;

        // ---------- ultimates (SkillFx.UltHit) ----------
        // Every ultimate lands with a burst in its element colour on each unit it reaches, on the contact frame: a ground
        // ring, a column and an upright flash sized in metres so it reads at phone size (owner review: Dawnbreak, Crown of
        // Ruin, Avalanche and Drown in Dark showed nothing visible). Ring and column fade within MaxLifeOnTarget.
        public const double UltRing = 3.0, UltFlash = 3.2, UltColumn = 2.6;
        public const double UltLife = 0.7;
        // The area ultimate's ground layer sits on the targets' own centre, not between the teams (the old spot was
        // 30% of the way from the middle to the first target: a big circle on empty floor).
        public static (double x, double z) AreaCentre(System.Collections.Generic.IList<(double x, double z)> targets)
        {
            if (targets == null || targets.Count == 0) return (0, 0);
            double sx = 0, sz = 0; foreach (var t in targets) { sx += t.x; sz += t.z; }
            return (sx / targets.Count, sz / targets.Count);
        }

        static int Clamp(int tier) => Math.Max(0, Math.Min(3, tier));
    }
}
