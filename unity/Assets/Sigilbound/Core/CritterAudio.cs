// What the arena creatures sound like (#118 arena life; audio, 2026-12-05). Plain data so Tests~/LifeAudioTests.cs checks it.
// Each creature kind with a voice calls now and then from where it is on screen (Sound.Scene, on the ambience bus), never on
// a loop: a gull every 6-14 s, a far hawk every 18-35 s. Insects, bats and lizards stay silent. Files: Tools~/audio/make_life.py.
namespace Sigilbound.Core
{
    public static class CritterAudio
    {
        public readonly struct Voice
        {
            public readonly string Cue; public readonly float Gain, GapMin, GapMax;
            public Voice(string cue, float gain, float min, float max) { Cue = cue; Gain = gain; GapMin = min; GapMax = max; }
        }
        // Gain is relative to the ambience bus (the bed plays at 1).
        public static Voice? Of(CritterKind k) => k switch
        {
            CritterKind.Gull => new Voice("life_gull", 0.9f, 6f, 14f),
            CritterKind.Hawk => new Voice("life_hawk", 0.8f, 18f, 35f),
            CritterKind.Crab => new Voice("life_crab", 0.7f, 9f, 20f),
            CritterKind.Frog => new Voice("life_frog", 0.9f, 5f, 12f),
            CritterKind.Salamander => new Voice("life_salamander", 0.8f, 10f, 22f),
            CritterKind.Crow => new Voice("life_crow", 0.8f, 9f, 20f),
            CritterKind.Songbird => new Voice("life_bird", 0.8f, 5f, 12f),
            _ => null,   // butterflies, moths, dragonflies, bats and lizards: no voice
        };
        // At least this long between any two creature calls, whatever their kinds: a lively arena is not a noisy one.
        public const float AnyGap = 2.5f;
    }
}
