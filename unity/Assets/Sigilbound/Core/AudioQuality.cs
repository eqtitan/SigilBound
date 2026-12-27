// The Vorbis import quality of every shipped sound (owner decision audio-quality, 2026-12-05 22:32 UTC: "OK, their
// recommendation (keep hits and UI as now)"). Plain data so Tests~ and the APK size model can read it; the editor's
// AudioImportRules applies it. To fit the approved audio under the tester size line, everything imports at 0.35 except
// the short sounds heard most often, which measured roughest at 0.35 (the hits' crack, 1.5-1.9 dB more spectral error in
// 2-12 kHz) and cost little to keep: hits, armour, crits, swings, casts, statuses, deaths, arrows, UI and the summon
// reveals (with the stone breaking open before them) stay at 0.5, and the Home theme (sparse mono, roughest below 2 kHz at 0.35) stays at 0.45. Saves about 0.70 MB.
using System;

namespace Sigilbound.Core
{
    public static class AudioQuality
    {
        public const float Low = 0.35f, Effects = 0.5f, MenuTheme = 0.45f;
        // File-name prefixes kept at Effects quality (the most-heard short sounds).
        public static readonly string[] KeepEffects =
        {
            "sfx_hit_", "sfx_armour_", "sfx_crit", "sfx_swing_", "sfx_cast_", "sfx_arrow", "sfx_buff", "sfx_debuff", "sfx_poison",
            "sfx_shield", "sfx_stun", "sfx_heal", "sfx_kill", "sfx_downed", "sfx_ui_", "sfx_tap", "sfx_confirm", "sfx_reward",
            "sfx_reveal_", "sfx_open_", "hurt", "coin", "level_up",
            // lead 2026-12-14 (#240, owner rule "keep hits and UI as now"): the kill sound and the summon rarity fanfares stay as testers have them
            "big_kill", "sfx_summon_",
        };
        // file: the name under Resources/Audio, with or without ".ogg".
        public static float For(string file)
        {
            if (string.IsNullOrEmpty(file)) return Low;
            if (file.StartsWith("music_menu", StringComparison.Ordinal)) return MenuTheme;
            foreach (var p in KeepEffects) if (file.StartsWith(p, StringComparison.Ordinal)) return Effects;
            return Low;   // music, ambience, Titan / lair / set-pieces, ultimates and transformations, creatures, the rest
        }
    }
}
