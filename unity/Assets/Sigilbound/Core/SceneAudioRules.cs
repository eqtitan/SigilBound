// Scene audio rules (owner feedback 2026-12-04: harsh audio, scene ambience and music; Client/Sound.Scene.cs plays them).
// Plain data so Tests~/SceneAudioTests.cs checks it outside Unity: which ambience bed each arena theme and Home use, the
// day/night choice, the scatter cues that break a bed's 24 s loop, the crossfade times and the ducking depths of the
// shared code mixer (docs/sigilbound/audio/MIXER.md).
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class SceneAudioRules
    {
        // The bed per arena theme (index = GameData.ThemeOf(chapter), the Biomes order). Every biome has a bed of its own
        // character; until 2026-12-04 six of the 17 borrowed a near one (ruins on the meadow bed, the harbor on the open
        // shore, the glass desert and the crystal badlands on plain wind, the crag on the rain-and-sea storm).
        public static readonly string[] ThemeBeds =
        {
            "forest", "shore", "canyon", "marsh", "ruins", "meadow", "shore", "crystal", "fen", "fire",   // act 1
            "harbor", "fen", "moor", "fire", "storm",                                                     // act 2
            "glass", "crag",                                                                              // glass desert, stormcrown crag
        };
        // Beds with a night variant (Hard mode and night stops are night by design, or the real sky is night).
        public static readonly Dictionary<string, string> NightOf = new Dictionary<string, string> { { "forest", "forest_night" }, { "meadow", "meadow_night" } };

        public static string BedFor(int theme, bool titan, bool night)
        {
            if (titan) return "caldera";
            var b = ThemeBeds[Math.Max(0, Math.Min(ThemeBeds.Length - 1, theme))];
            return night && NightOf.TryGetValue(b, out var n) ? n : b;
        }

        // Home follows the player's real time of day (owner 2026-12-04): a day camp, dusk, and a warm firelit night camp.
        // band: the real sky's band (SkyClock.Current) when Settings has the real sun on; else the device's local hour.
        public static string HomeBed(Mood? band, int localHour)
        {
            if (band.HasValue)
                return band.Value switch { Mood.Night => "home_night", Mood.Dusk or Mood.Golden => "home_dusk", _ => "home_day" };
            return localHour >= 6 && localHour < 17 ? "home_day" : localHour >= 17 && localHour < 20 ? "home_dusk" : "home_night";
        }

        // Scatter cues: a one-shot laid over a bed now and then (every MinGap..MaxGap s, random pan), so a 24 s loop never
        // plays the same way twice. Cue names are Sound.Files entries; volume is relative to the ambience bus.
        public readonly struct Scatter { public readonly string Cue; public readonly float Volume, RateMin, RateMax; public Scatter(string c, float v, float a, float b) { Cue = c; Volume = v; RateMin = a; RateMax = b; } }
        public const float ScatterMinGap = 7f, ScatterMaxGap = 16f;
        public static readonly Dictionary<string, Scatter> ScatterOf = new Dictionary<string, Scatter>
        {
            { "storm", new Scatter("lairThunder", 0.22f, 0.8f, 0.95f) }, { "crag", new Scatter("lairThunder", 0.18f, 0.7f, 0.85f) },
            { "marsh", new Scatter("lairDrip", 0.16f, 0.9f, 1.1f) }, { "fen", new Scatter("lairDrip", 0.18f, 0.8f, 1.0f) },
            { "crystal", new Scatter("lairChime", 0.10f, 1.2f, 1.4f) }, { "glass", new Scatter("lairChime", 0.08f, 0.85f, 1.0f) },
            { "ruins", new Scatter("lairBell", 0.06f, 0.55f, 0.65f) }, { "harbor", new Scatter("lairBell", 0.05f, 1.3f, 1.5f) },
            // far voices over the lands that had none (Tools~/audio/make_life.py); they play on every quality setting
            { "forest", new Scatter("life_crow", 0.5f, 0.92f, 1.05f) }, { "moor", new Scatter("life_crow", 0.55f, 0.85f, 0.98f) },
            { "meadow", new Scatter("life_bird", 0.45f, 0.92f, 1.06f) }, { "canyon", new Scatter("life_hawk", 0.55f, 0.92f, 1.04f) },
            { "shore", new Scatter("life_gull", 0.4f, 0.9f, 1.0f) }, { "forest_night", new Scatter("life_owl", 0.5f, 0.92f, 1.05f) },
            { "meadow_night", new Scatter("life_owl", 0.45f, 0.95f, 1.08f) },
        };

        // Crossfades (equal-power, seconds): incoming / outgoing per transition.
        public const float FadeScreenIn = 1.6f, FadeScreenOut = 1.6f;   // menu <-> map and other screens
        public const float FadeBattleIn = 0.9f, FadeBattleOut = 1.2f;   // into a battle: the theme arrives quickly
        public const float FadeBossIn = 0.6f, FadeBossOut = 0.6f;       // the boss theme after the lair reveal
        public const float FadeAfterOut = 0.6f, FadeAfterIn = 2.5f;     // a battle ends: out from under the sting, the menu returns after it
        public const float StingTail = 1.0f;                            // the menu theme starts this long before the sting ends
        public const float AmbFade = 2.0f;

        // The duck (dB on the music bus; the ambience bus takes AmbDuckShare of it). Combat: by the number of effect voices
        // sounding; ultimates, stings and set-pieces: a held duck. Attack fast, release slow, so it breathes, not pumps.
        public const float DuckCombatDb = -3f, DuckBusyDb = -5f, DuckUltDb = -8f, DuckStingDb = -10f, AmbDuckShare = 0.5f;
        public const float DuckAttackDbPerSec = 40f, DuckReleaseDbPerSec = 8f;
        public static float CombatDuckDb(int voices) => voices <= 1 ? 0f : voices >= 6 ? DuckBusyDb : DuckCombatDb + (DuckBusyDb - DuckCombatDb) * (voices - 2) / 4f;
        public static float Step(float current, float target, float dt) =>
            target < current ? Math.Max(target, current - DuckAttackDbPerSec * dt) : Math.Min(target, current + DuckReleaseDbPerSec * dt);

        // Positional scene loops (fire bowls, braziers, torches, lanterns, the shoreline): their gain and distance roll-off.
        public static float PointGain(string mesh) => mesh switch { "brazier" => 1f, "torch_post" => 0.6f, "lantern" => 0.35f, _ => 0f };
        public const float PointRef = 10f, PointMax = 30f; public const int PointVoices = 3;
        public static float Rolloff(float d) => d >= PointMax ? 0f : d <= PointRef ? 1f : PointRef / d * (1f - (d - PointRef) / (PointMax - PointRef) * 0.5f);

        // Equal-power crossfade curves (t 0..1).
        public static float FadeIn(float t) => (float)Math.Sin(Math.Max(0, Math.Min(1, t)) * Math.PI / 2);
        public static float FadeOut(float t) => (float)Math.Cos(Math.Max(0, Math.Min(1, t)) * Math.PI / 2);
    }
}
