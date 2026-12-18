// Import settings for the generated sounds in Assets/Resources/Audio (Tools~/audio/make_real.py):
// Vorbis quality per file: Core/AudioQuality (0.35; the most-heard short sounds 0.5, the Home theme 0.45).
//   amb_*.ogg   ambience beds: streamed from disk (never decoded whole into memory), at 24 kHz;
//               amb_pt_*.ogg (8 s positional loops, Sound.Scene.cs) stay compressed in memory instead
//   sfx_*.ogg   one-shots: decompressed on load if short (instant start, no decode cost mid-battle),
//               in the background (loadInBackground) so start-up doesn't wait for it;
//               the long Titan / cinematic / boss-lair ones stay compressed in memory.
//   music_*.ogg  music loops: streamed from disk like the beds; the short
//               victory sting (played as a one-shot over the music) stays compressed in memory.
// forceToMono stays off: the short one-shots (hits, armour, crits, swings, casts, statuses, deaths, UI) are mono
// files since the 2026-12-04 combat pass (Tools~/audio/sfx_fix.py; the code pans them), the beds, music, stings
// and the ultimate signatures (sfx_ult_*, compressed in memory like the Titan cues) keep their stereo.
using System;
using UnityEditor;
using UnityEngine;

namespace Sigilbound.EditorTools
{
    public sealed class AudioImportRules : AssetPostprocessor
    {
        const string Dir = "Assets/Resources/Audio/";
        public override uint GetVersion() => 7;   // bump to reimport with new rules (7: big_kill and sfx_summon_* back to 0.5; 5: amb_pt_* positional loops in memory; 6: Core/AudioQuality)

        void OnPreprocessAudio()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(Dir, StringComparison.Ordinal)) return;
            var file = path.Substring(Dir.Length);
            bool amb = file.StartsWith("amb_", StringComparison.Ordinal), sfx = file.StartsWith("sfx_", StringComparison.Ordinal);
            bool music = file.StartsWith("music_", StringComparison.Ordinal);
            bool sting = file.StartsWith("music_victory", StringComparison.Ordinal);
            if (!amb && !sfx && !music) return;
            var ai = assetImporter as AudioImporter;
            if (ai == null) return;
            bool longOne = file.StartsWith("sfx_titan_", StringComparison.Ordinal) || file.StartsWith("sfx_earthsplit", StringComparison.Ordinal) || file.StartsWith("sfx_meteor", StringComparison.Ordinal)
                || file.StartsWith("sfx_lair_", StringComparison.Ordinal)   // lair set-pieces: long rings and halls
                || file.StartsWith("sfx_ult_", StringComparison.Ordinal);   // ultimate signatures: 2.4-3.4 s stereo
            ai.forceToMono = false;
            // Every clip loads in the background (performance review #4): the short one-shots are decoded to PCM
            // on load, which used to stall the main thread for the whole set at start-up (Sound.Warm).
            ai.loadInBackground = true;
            var s = ai.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            bool point = file.StartsWith("amb_pt_", StringComparison.Ordinal);   // short positional loops, up to 3 at once: no extra streams
            s.loadType = sting || point ? AudioClipLoadType.CompressedInMemory : amb || music ? AudioClipLoadType.Streaming
                : longOne ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.quality = Sigilbound.Core.AudioQuality.For(file);   // owner decision audio-quality (2026-12-05): 0.35 except the most-heard short sounds
            // Beds play at 24 kHz (12 kHz bandwidth): nothing a bed needs lives above that, the fizz up there read as harsh,
            // and it keeps the 23 beds about 1.2 MB smaller in the APK (scene audio pass, 2026-12-04). Others keep their rate.
            s.sampleRateSetting = amb ? AudioSampleRateSetting.OverrideSampleRate : AudioSampleRateSetting.PreserveSampleRate;
            if (amb) s.sampleRateOverride = 24000;
            ai.defaultSampleSettings = s;
        }
    }
}
