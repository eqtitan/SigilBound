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
        // Effects round 9 (walls read as glass boxes round the heroes, 15-6H, 03-3, 08-3): the silhouette fades out where the
        // surface turns edge-on (facing under PillarRimSoft), the vertical fade is eased, and a wall is drawn at WallVeil of
        // its asked strength.
        public const double PillarRimSoft = 0.3, WallVeil = 0.6;

        // ---------- cast circles ----------
        // A caster's circle matches its element floor disc (CharacterView.Aura: 1.1 m x its scale x its line-up
        // width) instead of a 2.6 m stamp over its neighbours; the disc hides while the circle shows.
        public const double AuraDiameter = 1.1;
        public static double Footprint(double viewScale, double width) => AuraDiameter * Math.Max(0.5, viewScale) * Math.Max(1, width);
        public const double CircleRune = 1.05, CircleGlow = 1.3;   // rune and glow quads, x the footprint
        public const double CircleTime = 0.95;                     // how long the circle (and the hidden disc) lasts

        // ---------- Hollow enemies (HollowLook, SigilHollowOutline.shader) ----------
        // One red outline round the WHOLE silhouette (a stencil mask keeps the inverted hull outside the body, so pieces no
        // longer outline each other), in pixels at 1080 p, by tier (Low keeps it: two unlit position-only draws per piece).
        // Scaled with the screen's height.
        public static double OutlinePx(int tier) => new[] { 2.0, 2.4, 2.8, 3.0 }[Clamp(tier)];
        public static double OutlineWidth(int tier, double screenH) => OutlinePx(tier) * Math.Max(0.5, screenH / 1080.0);
        // The outline's red (linear), HDR on High and Ultra so bloom catches it, plain on Low and Medium. Thinner and dimmer (2.2 px,
        // 1.12x a deep crimson) let dark enemies fade into dark ground (11-1, 10-6; review of proof 51221312043).
        public static readonly double[] HollowRed = { 1.0, 0.035, 0.03 };
        public static double OutlineGain(int tier) => tier >= 2 ? 1.5 : 1.0;
        // Each enemy has its own stencil number, so where two overlap the front one's line still shows on the one behind.
        // Three bits (16, 32, 64): seven numbers, 0 = nobody. A line-up has at most five.
        public const int StencilIds = 7, StencilStep = 16, StencilBits = 112;
        // The slot for a view: the one it has, else a free one, else the next in turn. taken: per slot, 0 free, 1 another's, 2 its own.
        public static int StencilSlot(int[] taken, int next)
        {
            int own = Array.IndexOf(taken, 2); if (own >= 0) return own;
            int free = Array.IndexOf(taken, 0); return free >= 0 ? free : next % taken.Length;
        }
        // Glowing eyes: two soft dots on the face, sized by the head (the head bone to the head top).
        // Glowing eyes (owner choice 2026-12-04, "bigger glowing eyes first"; first built in #91): per eye a hot core quad and a
        // soft halo quad (Shaders/SigilHollowEye), pulled EyePull metres toward the camera so the brow and hair never hide
        // them, and faded out only for a head turned away (EyeFade). Sizes are x the head's span.
        public const double EyeUp = 0.38, EyeForward = 0.55, EyeApart = 0.24, EyeSize = 0.46, EyeHalo = 2.1;
        public const double EyePull = 0.14;   // metres on a 1.85 m figure, scaled with it
        public static readonly double[] EyeCore = { 1.0, 0.2, 0.12 }, EyeHaloRed = { 0.95, 0.05, 0.08 };
        // Over the bloom threshold on High and Ultra; on Low nothing blooms and a channel over 1 clips, so the core stops at 1.
        public static double EyeGain(int tier) => new[] { 1.0, 1.6, 2.2, 2.2 }[Clamp(tier)];
        public const double EyeHaloGain = 0.5;
        // facing: the face's forward against the way to the camera, on the ground plane (1 facing, 0 profile, -1 away).
        public static double EyeFade(double facing) { double x = Math.Min(1, Math.Max(0, (facing + 0.35) / 0.45)); return x * x * (3 - 2 * x); }
        // The core quad in pixels on a figure this many pixels tall (a head span of 0.24 m on 1.85 m).
        public static double EyePx(double figurePx) => EyeSize * 0.24 * figurePx / 1.85;

        // A Hollow crumbles away (owner review 2026-12-02 stage C, first built in #91): the fall lands, the outline and eyes go
        // out, then the body breaks up in embers and is gone. At the start of a wave it takes shape the same way, backwards.
        // Seconds of game time. ArriveStagger: the most one enemy waits after another.
        public const double FadeAfter = 1.0, FadeTime = 0.9, ArriveTime = 0.6, ArriveStagger = 0.18, HollowEmberCount = 40;
        public const double DissolveSpan = 1.05;   // _Dissolve x this passes the noise's whole range, so 1 = nothing left
        // Corruption veins on the living body (SigilCharacterPainted HollowVeins), by tier: none on Low.
        public static double HollowVein(int tier) => new[] { 0.0, 1.6, 2.0, 2.0 }[Clamp(tier)];   // the shader's range ends at 2
        // Black glass (HollowLook.Body): what the violet paint is multiplied by, how much of the normal map and the reflection it
        // keeps, and its rim. HollowRed carries no blue: with 0.135 of it the line bloomed hot pink.
        public static readonly double[] HollowGlass = { 0.46, 0.38, 0.42 };
        public const double HollowBump = 0.7, HollowShine = 1.6, HollowRim = 0.9, HollowRimFrom = 0.56;
        public const string HollowRimHex = "#d01018";
        // The body (SigilCharacterPainted HollowTint, the same numbers): half desaturated and pulled halfway to a dark violet,
        // after pale albedo is bent down (battle scenes review E1: white and pale dresses, 10-1, 06-6, 13-3, came out at about
        // 0.6 in gamma, a light pink wash under the red rim). Gamma values below HollowKnee are unchanged (the robed foes, the
        // approved look); white ends at about 0.38 (0.45 in the first proof: still a touch light), so the brightest Hollow body
        // sits with the robed foes.
        public const double HollowKnee = 0.3, HollowBend = 11.2;
        public static readonly double[] HollowViolet = { 0.180, 0.122, 0.2 };
        // ...and the lit result (round 3: on the snow biome sun and sky lifted a pale dress well above the robed foe beside it):
        // linear luminance above HollowLitKnee (about a lit dark robe) bends down by HollowLitBend, hue kept (HollowLit in the shader).
        // Round 7: 0.035 / 45.5 crushed the lit range (pale dresses near-black, folds lost); now 0.045 / 12.5 keeps a slope of
        // about a quarter at a snow-lit dress, plus HollowFloor x the paint's hue x the wrapped light so folds read in dim scenes.
        // At night a Hollow keeps this share of the night edge glow, and of its ordinary rim and key edge (kHollowNight and
        // kHollowNightEdge in the shader): all of it washed the body pink in night arenas.
        public const double HollowNight = 0.15, HollowNightEdge = 0.4;
        public const double HollowLitKnee = 0.045, HollowLitBend = 12.5, HollowFloor = 0.008;
        public static double HollowLit(double lum) => Math.Min(lum, HollowLitKnee) + Math.Max(lum - HollowLitKnee, 0) / (1 + Math.Max(lum - HollowLitKnee, 0) * HollowLitBend);
        public static double[] HollowTint(double r, double g, double b)   // gamma in, gamma out
        {
            double K(double s) => Math.Min(s, HollowKnee) + Math.Max(s - HollowKnee, 0) / (1 + Math.Max(s - HollowKnee, 0) * HollowBend);
            double[] s = { K(r), K(g), K(b) };
            double l = s[0] * 0.3 + s[1] * 0.6 + s[2] * 0.1;
            return new[] { ((s[0] + l) * 0.5 + HollowViolet[0]) * 0.5, ((s[1] + l) * 0.5 + HollowViolet[1]) * 0.5, ((s[2] + l) * 0.5 + HollowViolet[2]) * 0.5 };
        }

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

        // ---------- ground circles under units (battle scenes review E2; FxTextures.Pool) ----------
        // Area, heal, buff and death circles were solid plates (the soft dot and glow textures) whose additive centres burned
        // white over the heroes' feet and, on small heroes, their legs: they read as stickers. A pool is see-through in the
        // middle (PoolCentre of its band's strength), brightest in a soft band at PoolBand of its radius, and gone at its edge;
        // it grows outward over its life, so the band is the ring that spreads. Drawn in the element's main colour (not the
        // white-hot core colour) at most PoolGain.
        public const double PoolCentre = 0.14, PoolBand = 0.66, PoolBandWidth = 0.14, PoolGain = 0.55;
        public static double PoolAlpha(double d)
        {
            if (d >= 1) return 0;
            return PoolCentre * Smooth(0.95, 0.4, d) + (1 - PoolCentre) * Math.Max(0, 1 - Math.Abs(d - PoolBand) / PoolBandWidth);
        }

        // Every additive decal lying on the ground (round 4, proof 50260781660: the Sunfall disc, Starless Rain's plate, the
        // Ascend buff's cream discs under each foe) goes through this mask (SkillFx grounded copies, FxTextures.Grounded): a
        // see-through middle (GroundCentre, plus GroundRipple soft rings, never more than GroundCentreMax inside GroundInner of
        // its radius), rising to the texture's own strength from GroundRimFrom to GroundRimTo. A plate becomes rim + rings.
        public const double GroundCentre = 0.1, GroundRipple = 0.1, GroundRimFrom = 0.45, GroundRimTo = 0.8;
        public const double GroundCentreMax = 0.25, GroundInner = 0.3;
        // Round 5: the brightest a ground decal adds to the floor (displayed channel), so the floor shows through any circle.
        // L412 round 3: 0.5 stacked over a night floor passed the bloom threshold and hazed the whole area (staged Maelstrom 0.55).
        public const double GroundPeak = 0.24;
        // L412 round 4 (Thousand Winds and Ascend staged read faint on a night floor): a small ground ring (a hit, a buff, a
        // signature) may be brighter than a wide area layer; it covers little of the floor, so it keeps the floor readable
        // while its rim stands out. The cap rises from GroundPeak at PeakSize m across to PeakBoost x that for small rings.
        public const double PeakSize = 3.0, PeakBoost = 2.0;
        // L425 round 2 (owner: Eruption's rim brighter, obvious at phone size): its hot rim texture is a thin band at the edge
        // only (FxTextures.HotRim, clear inside 0.87 of the radius), so it may run brighter than the ground cap without
        // filling the floor round anyone's feet.
        // Eruption's fire ring (L425 round 5): no flame tongue within RimClear m of a unit's feet, and the arc nearest the camera
        // at RimFront of the height, so the fire frames the units on and inside the rim instead of covering their legs.
        public const double RimClear = 0.7, RimFront = 0.6;   // round 17: 0.45 left tongues in front of a rim ally's shins
        public const double HotRimPeak = 1.8;
        public static double GroundPeakAt(double size) => GroundPeak * Math.Max(1, Math.Min(PeakBoost, PeakSize / Math.Max(0.01, size)));
        // The layout tour's floor check (ShotsMode FloorStats, staged area shots): the floor within FloorProbe m of the circle's
        // centre must keep FloorKeep of its luminance spread and at most FloorClip of its pixels may clip; else SOLID (a gate).
        public const double FloorProbe = 1.5, FloorKeep = 0.6, FloorClip = 0.3;   // round 10: 0.35 passed a filled water plate (0.45)
        public static bool FloorSolid(double kept, double clipped) => kept < FloorKeep || clipped > FloorClip;
        // L412 (readability, the other side of FloorKeep): a staged ground effect's rim must stand out from the floor next
        // to it. Per ring drawn (its world centre and radius projected): at each of 48 angles the brightest displayed channel
        // in its rim band (RimBand of the radius, effect pixels only) minus the median of the floor just outside (RimOut); the
        // ring's rimDelta is the median over the angles, the effect's the best ring. Calibrated on proof 50412618322's frames
        // (the same measure on the saved shots): readable Ascend 0.27-0.28, Thousand Winds 0.38, Crack the Sigil 0.46,
        // Rake 0.46, Dawnbreak's area ring 0.24; b0ae7770's nearly invisible Thousand Winds ring 0.13. RimMin sits between.
        public const double RimBandFrom = 0.6, RimBandTo = 1.0, RimOutFrom = 1.08, RimOutTo = 1.3, RimMin = 0.18;
        // Logged (SBFX floor ... rimDelta=, FAINT? under RimMin), not yet a gate: the build's projected rings have not been
        // checked against the hand-placed ones the line comes from; the smoke check prints FAINT? lines.
        public const bool RimGate = false;
        public static bool RimFaint(double rimDelta) => rimDelta < RimMin;
        // Round 7 (the scene shots' check, ShotsMode SceneFloor): an additive disc keeps the floor's spread but lifts it flat
        // (a green disc over a dark floor), so there the floor kept is its relative contrast (spread / mean) with the effect
        // over that without it.
        public static double FloorKept(double meanWith, double spreadWith, double meanWithout, double spreadWithout)
            => spreadWithout <= 1e-4 || meanWithout <= 1e-4 || meanWith <= 1e-4 ? 1 : (spreadWith / meanWith) / (spreadWithout / meanWithout);
        // L412 (proof 50388629871: Thousand Winds' rings 0.53 and Starless Rain's swirl 0.54 by night): the centre and its soft
        // rings still lifted a night floor (display ~0.1) toward the unit's own brightness and washed the unit out. A ground
        // decal is now a rim only: nothing inside GroundRimInner of its radius, full from GroundRimFull (the texture's own
        // edge fades it out); swirls keep thin arms from GroundArmsInner (GroundArms).
        public const double GroundRimInner = 0.74, GroundRimFull = 0.88, GroundArmsInner = 0.12, GroundArmsFull = 0.3;
        // One ground set per unit per GroundRepeat s (a four-hit skill laid four pools in a second: concentric rings that
        // covered the floor round the target).
        public const double GroundRepeat = 0.6;
        public static double GroundMask(double d) => Smooth(GroundRimInner, GroundRimFull, d);
        public static double GroundArms(double d) => Smooth(GroundArmsInner, GroundArmsFull, d);

        // ---------- dark effect smoke (review E3; SkillFx.Murk) ----------
        // Dark puffs (shadow ink, the area blow's element smoke, smoke and wisp motifs) read as dirt or a black hole behind the
        // target ("Abyssal Spear's black smudge"). A dark effect now glows in its element's colour in the middle and keeps the
        // dark only as a thin, faint rim: the dark puff's opacity at most MurkDarkAlpha, and a glowing core MurkCore of the
        // dark puff's drawn size over it (so only the outer ring of the puff shows dark).
        public const double MurkDarkAlpha = 0.3, MurkCore = 0.62, MurkGlow = 0.55;
        // Round 8 (12-6: a Flame death's puffs in the deep colour stood as a maroon column behind the hero): the puff itself is the
        // element's main colour at MurkRim brightness (displayed), never its deep or dark colour.
        public const double MurkRim = 0.85;

        // ---------- the Titan's seams (review E4; SigilCharacterPainted _GlowRamp, mirrored here for the tests) ----------
        // The seams added the element colour x the glow gain on top of the lit body; in a flare every channel passed 1 and the
        // cracks clipped to flat white (worst in the phone-portrait intro). Now the glow mask m (0 at the crack's edge, 1 in its
        // middle) runs through a ramp: a dark ember at the edge, the element colour across the crack, white only in the hottest
        // middle and only while it flares. Brightness is soft-capped (SeamCap x peak / (peak + SeamKnee)) so the element hue
        // keeps its channels under 1 while the main channel can still feed bloom.
        // The proof (run 50239128089) showed the Titan's mask is nearly binary: every crack texel is m = 1, so "white in the
        // middle" turned whole cracks and the chest white. The hot centre now reads a blurred mask (mb: the mask sampled
        // SeamBlurBias mips down, high only in the middle of a wide glow area), tops out at SeamWhite (a pale element colour,
        // never flat white), and the brightness cap is lower.
        public const double SeamCap = 1.4, SeamKnee = 0.45, SeamEmber = 0.22, SeamWhite = 0.25, SeamBlurBias = 2.5;
        // Round 3 (proof 50248430642): the chest, one wide glow area, was still a flat orange blob clipped to red. A third read,
        // mc (the mask SeamCoreBias mips down), rises toward the middle of a wide area; there the brightness falls from the middle
        // to SeamFall at its edge and the hot centre follows mc. Thin cracks (mb low) are unchanged.
        public const double SeamCoreBias = 5.5, SeamFall = 0.35;
        // Round 5: on the chest the centre value is the distance to the chest core across the view (reach CoreReach of the Titan's
        // height): 1 at the core, 0 at the reach, back to the blurred mask by twice the reach (the shader's CoreCentre).
        public const double CoreReach = 0.16;
        public static double CoreCentre(double mc, double dist) => dist < 0 ? mc : (1 - Math.Min(1, Math.Max(0, dist - 1))) * Math.Max(0, 1 - dist) + Math.Min(1, Math.Max(0, dist - 1)) * mc;
        public static double[] TitanSeam(double r, double g, double b, double m) => TitanSeam(r, g, b, m, m, m);
        public static double[] TitanSeam(double r, double g, double b, double m, double mb) => TitanSeam(r, g, b, m, mb, mb);
        public static double[] TitanSeam(double r, double g, double b, double m, double mb, double mc)
        {
            double peak = Math.Max(Math.Max(r, g), Math.Max(b, 1e-4));
            double[] hue = { r / peak, g / peak, b / peak }, o = new double[3];
            double wide = Smooth(0.85, 1.0, mb), fall = 1 + (SeamFall + (1 - SeamFall) * mc - 1) * wide;
            double toHue = Smooth(0.08, 0.6, m), hot = Smooth(0.9, 1.0, mb) * Smooth(0.6, 1.0, mc) * Math.Max(0, Math.Min(1, (peak - 1.0) / 2.0)) * SeamWhite;
            double bright = SeamCap * peak / (peak + SeamKnee) * Math.Max(0, Math.Min(1, m * 2.5)) * fall;
            for (int i = 0; i < 3; i++)
            {
                double c = hue[i] * hue[i] * SeamEmber + (hue[i] - hue[i] * hue[i] * SeamEmber) * toHue;
                c += (1 - c) * hot;
                o[i] = c * bright;
            }
            return o;
        }
        // The chest core sprite (SkillFx.CoreGlow): an element-coloured halo whose brightest channel stays at CoreHalo, and a
        // small white centre CoreHot of its size, so the core does not burn the whole chest white.
        public const double CoreHalo = 0.55, CoreHot = 0.22;

        // ---------- the storm bolt (review E4; ArenaReactor.Lightning) ----------
        // One thin grey line before: its additive material's tint was never set (the legacy particle shader reads _TintColor,
        // not _Color), so it drew at the default half-grey. Now a glowing core with a soft halo across its width, BoltForks
        // forks off the main channel, and a flash where it lands (one pooled decal: at most +1 draw while it shows).
        // Round 4 (proof 50260781660): still a thin line far off, the flash hidden behind a knight. Three forks, a wider glow
        // (the halo is most of the width), and the flash drawn FlashNear m from the camera on its line to the strike, so it
        // reads over the heroes (scaled to keep its size on screen).
        // L453: how much of a spark colour's overflow above 1 turns toward white once it is scaled to fit Color32 (SkillFx.HueSafe):
        // 0 keeps the pure hue, 1 would be back to clipped white at an overflow of 2.
        public const double SparkHotWhite = 0.06;
        // L453 round 3: how bright (in HDR, x the hue) a spark asked for above 1 may still show on the streak material
        public const double SparkMaxGain = 2.0;
        // A spark colour that fits a particle's Color32 start colour with its hue kept (Client SkillFx.HueSafe).
        public static (double r, double g, double b) SparkColor(double r, double g, double b)
        {
            double m = Math.Max(r, Math.Max(g, b));
            if (m <= 1) return (r, g, b);
            double hot = Math.Min(1, Math.Max(0, (m - 1) * SparkHotWhite));
            return (r / m + (1 - r / m) * hot, g / m + (1 - g / m) * hot, b / m + (1 - b / m) * hot);
        }
        public const int BoltForks = 3;
        public const double BoltWidthTop = 2.4, BoltWidthEnd = 0.9, FlashNear = 6.0;
        // titan-bolt-read (2026-12-19, real-build capture of the Titan's bolt beat): the line drew for 0.22 s, about 4 frames at
        // 30 fps, so players barely saw it. Now it holds bright for BoltHold (steady for BoltSteady, then a short flicker of
        // BoltFlicker-long dips to BoltDip), then fades over BoltAfterglow from BoltGlow, while a scorch glows on the ground
        // where it landed for the whole BoltLife. The strike itself is unchanged: the line, the flash, the sky light and the
        // impact all start on the frame the bolt is called (age 0), as before. Settings > Flash effects: Reduced shows it
        // steady (no flicker dips), Off hides it (Accessibility.BoltFlicks).
        // Round 5 (fresh reviewer on proof 50575884348): solid for only 7 frames, then a 30 Hz on/off strobe read as flicker and
        // the afterglow was gone by frame 15. Now solid for BoltSteady, one restrike (a single BoltFlicker-long dip), solid
        // again to BoltHold, then a longer, brighter afterglow: about a second in all.
        public const double BoltHold = 0.60, BoltSteady = 0.44, BoltFlicker = 0.05, BoltDip = 0.45, BoltAfterglow = 0.40, BoltGlow = 0.55;
        // Round 6: the restrike dip at 0.2 drew the line almost black for that frame (a dropped-frame blink): 0.45 now.
        public const double BoltLife = BoltHold + BoltAfterglow;
        // The bolt's brightness (0-1, multiplies its tint and part of its width) at `age` seconds; flash: Settings > Flash
        // effects (0 Full, 1 Reduced, 2 Off).
        public static double BoltLevel(double age, int flash)
        {
            if (flash >= 2 || age < 0 || age >= BoltLife) return 0;
            if (age < BoltHold)
            {
                if (flash == 1 || age < BoltSteady) return 1;
                return age < BoltSteady + BoltFlicker ? BoltDip : 1;   // one restrike: a single dip, then bright again
            }
            double u = (age - BoltHold) / BoltAfterglow;
            return BoltGlow * (1 - u) * (1 - u);
        }
        // The ground scorch under a strike on the floor (storm arenas): its brightness over BoltLife (a hot flash that cools), and its radius in metres.
        public const double ScorchRadius = 1.8, ScorchPeak = 1.1;
        // Where a bolt answering the Titan fight lands (titan-bolt-read round 2): on the Titan itself, the shoulder on the side of
        // the team's middle gap (BattleLayout.IntroGapX), TitanShoulderUp of its head height, a little in front of its body
        // centre. Round 1 put it on the floor at the Titan's toes and widened the worm's-eye lens ~54 -> ~73 degrees to show
        // that floor: the Titan shrank to ~0.7x, a hero hid behind another, and the layout tour's titan-2 shot broke the
        // smallest-hero rule (15.8% vs 18%, run 50452189420). The worm's-eye view keeps its lens; the bolt lands where it looks.
        // titan: the Titan's feet (its live position, else BattleLayout.TitanSlot()).
        public const double TitanShoulderUp = 0.72, TitanShoulderOut = 2.0, TitanShoulderFront = 0.4;   // round 4: lower and further out, clear of its bar
        public static V3 TitanBoltSpot(V3 titan, System.Collections.Generic.IList<double> heroXs)
        {
            double side = heroXs != null && heroXs.Count > 0 && BattleLayout.IntroGapX(heroXs) < titan.X ? -1 : 1;
            return new V3(titan.X + side * TitanShoulderOut, BattleLayout.TitanHead * TitanShoulderUp, titan.Z - BattleLayout.TitanHalf * TitanShoulderFront);
        }
        // Shield domes (round 4: the bubble nearly hid the hero inside): a fresnel rim at DomeOpacity, DomeCore of it across
        // the middle; no solid dot over the body.
        public const double DomeOpacity = 0.3, DomeCore = 0.03;
        // Round 7: the most a flash in front of a body (hit glow, rings, crit burst and flare, shield ring) adds, displayed.
        public const double AirPeak = 0.6;
        // Round 9: a crit's starburst sits CritOffset m beside the body (toward the field's middle), at CritScale of its old size.
        public const double CritOffset = 0.7, CritScale = 0.7;
        // Falling arena rocks (round 4: black blobs in the Titan sky): base colour x RockLift and an ember glow of RockGlow.
        public const double RockLift = 1.5, RockGlow = 0.35, RockPale = 0.07;
        // How much of the ember glow a rock gets, from the arena's mote colour: all of it over fire (the Titan's caldera, the
        // burning lands), none where the motes are spray, snow or spores (a white mote made pale pink balls on Low, 15-6).
        public static double RockFire(double r, double g, double b)
        {
            double top = Math.Max(r, Math.Max(g, b)); if (top <= 0) return 0;
            return Math.Max(0, Math.Min(1, ((r - b) / top - 0.6) / 0.17));
        }
        // The glow itself: ember and mote in half over fire, else a faint lift in the mote's own colour.
        public static double[] RockGlowOf(double r, double g, double b)
        {
            double f = RockFire(r, g, b);
            double Mix(double mote, double ember) => mote * RockPale * (1 - f) + (mote + ember) * 0.5 * RockGlow * f;
            return new[] { Mix(r, 0.9), Mix(g, 0.25), Mix(b, 0.08) };
        }

        // The ultimate burst on each unit it reaches (SkillFx.UltHit; owner review 2026-12-02, stage F), in metres so it reads
        // at phone size: ground ring, upright flash, column; all gone within MaxLifeOnTarget.
        public const double UltRing = 3.0, UltFlash = 3.2, UltColumn = 2.6, UltLife = 0.7;
        // The flash on a struck body (MECHANICS.md 4.3): its rim jumps to the attacker's element colour, holds, then fades.
        public const double HitFlashHold = 0.06, HitFlashFade = 0.10, HitFlashRim = 1.6, HitFlashBig = 1.9;
        public static double HitFlash(double age) => age < 0 ? 0 : age <= HitFlashHold ? 1 : Math.Max(0, 1 - (age - HitFlashHold) / HitFlashFade);

        static double Smooth(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
        static int Clamp(int tier) => Math.Max(0, Math.Min(3, tier));
    }
}
