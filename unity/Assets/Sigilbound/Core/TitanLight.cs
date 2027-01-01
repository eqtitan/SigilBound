// The Titan's caldera light. It kept the fixed light it was first built with, so it missed every later lift the other arenas got
// (battle light, heroes' front fill, dark-hero lift, sky light, daylight): measured 2027-01-01 at 25 of 255 on average, day and
// night, against 41 for the darkest campaign battle and 60 to 110 for most (owner: "the titan looks dark"). Still a red volcano
// at every hour (the real sky never reaches it), but lit like a stage: a red sky that is not black, lava light from below, and
// a soft front light from the camera's side on the heroes' backs and the Titan's front. Numbers only, read by Client/Arena and
// Client/PostFx: no light, draw, pass or texture is added.
namespace Sigilbound.Core
{
    public static class TitanLight
    {
        // The painted sky: smoke red overhead (it was #1a0a0a, near black) down to the fire on the horizon (unchanged).
        public const string SkyTop = "#6c2a1e", SkyLow = "#c0401a", Ground = "#24100c";
        // Low has no colour grade to deepen the red, so the same sky came out a washed pink there: it gets a darker one.
        public const string SkyTopLow = "#3a120e";
        // What the ground throws back up: the lava's own colour (Core/SkyLight's bounce), not the black crust's.
        public const string Bounce = "#ff7a32";
        // The key and the ambient over the arena's base light (Core/SceneGen: 1.15 and 0.55).
        public const double KeyK = 1.45, AmbientK = 1.3;
        // The front fill, linear: nearly white, so a hero keeps its own colours in the red.
        public static readonly double[] Fill = { 1.0, 0.86, 0.78 };
        public const double FillK = 0.36;
        public const float FillPitch = 16f, FillYaw = -12f;   // from behind the worm's-eye camera, a little to one side
        // The edge light on the lit side of a silhouette (BattleLight.Edge: 0.35 by day, 0.8 at dusk), and the grade's exposure in stops.
        public const double Edge = 0.35, Exposure = 0.6;
    }
}
