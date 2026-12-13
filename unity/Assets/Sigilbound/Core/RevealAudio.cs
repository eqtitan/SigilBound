// Summon reveal audio by rarity (audio plan item 1, 2026-12-05; docs/sigilbound/audio/AUDIO_PLAN.md section 5).
// Plain data so Tests~/SummonAudioTests.cs checks it outside Unity. Each rarity has its own fanfare (sfx_reveal_<rarity>,
// made by Tools~/audio/make_summon.py), growing in length, width and layers; the bigger ones hold the music down while
// they ring, through the shared mixer's held duck (Sound.Duck, docs/sigilbound/audio/MIXER.md). The summon screen
// shows its result on the tap's frame, so every reveal lands on its first beat (no charge before it yet).
namespace Sigilbound.Core
{
    public static class RevealAudio
    {
        // Sound name in Client/Sound.Files for each rarity (index = (int)Rarity).
        public static readonly string[] Keys = { "reveal_common", "reveal_rare", "reveal_epic", "reveal_legendary", "reveal_mythical" };
        // Music duck (dB) and how long it holds (s). Legendary and Mythical take the sting depth (SceneAudioRules.DuckStingDb).
        // Tools~/audio/summon_clips.py renders the owner's clips with the same numbers (SummonAudioTests compares them).
        public static readonly float[] DuckDb = { 0f, -3f, -6f, -10f, -10f };
        public static readonly float[] HoldS = { 0f, 1.0f, 1.8f, 2.8f, 3.8f };

        public static string Key(Rarity r) => Keys[Clamp(r)];
        public static float Duck(Rarity r) => DuckDb[Clamp(r)];
        public static float Hold(Rarity r) => HoldS[Clamp(r)];
        static int Clamp(Rarity r) => (int)r < 0 ? 0 : (int)r >= Keys.Length ? Keys.Length - 1 : (int)r;
    }
}
