// What the game's sounds cost in the APK, estimated from the source files (PERF_BUDGETS.md 2c, L194). Unity re-encodes every
// Assets/Resources/Audio/*.ogg at its import quality (Editor/Audio/AudioImportRules: ambience 0.35, music 0.45, the rest 0.5),
// so the source file's own size says little. Each file's length and channel count do: bytes = seconds x channels x the
// per-channel bitrate of its quality x one scale factor, calibrated on a real APK (build 848: 207 clips, 7,385,600 bytes of
// .resource streams). Unity-free so ModelPackTests' "apk budget" line can count audio changes (it used a fixed 50 MB "rest").
using System;
using System.Collections.Generic;
using System.IO;

namespace Sigilbound.Core
{
    public static class AudioSize
    {
        // Build 848's audio streams, measured in the APK; the scale factor is fitted so the model gives this for that build's files.
        public const long MeasuredBuild848 = 7_385_600;
        // The approved growth since build 848: the remaining AAA audio's 4.0 MB allowance (perf-devices, PR #136 PerfBudgets.ApkPlan
        // stage 3, agreed with the audio director 2026-12-05). The calibration check allows the estimate to grow by this much.
        public const long AudioAllowance = 4_000_000;

        // The import quality per file name: the same pure function AudioImportRules applies (Core/AudioQuality, owner decision
        // audio-quality 2026-12-05), so the estimate can't drift from the import rules.
        public static float Quality(string file) => AudioQuality.For(file);

        // Vorbis at a 0..1 import quality: about 32 + 64 x q kbps per channel (0.5 -> 64 kbps a channel), before calibration.
        public static double KbpsPerChannel(float q) => 32 + 64 * q;

        // Seconds and channels of an Ogg Vorbis file: the identification header gives channels and rate, the last page's granule
        // position the sample count. null when it is not a Vorbis stream.
        public static (double seconds, int channels)? Probe(byte[] b)
        {
            int channels = 0; long rate = 0, last = -1;
            for (int i = 0; i + 27 <= b.Length;)
            {
                if (b[i] != 'O' || b[i + 1] != 'g' || b[i + 2] != 'g' || b[i + 3] != 'S') return null;
                long granule = BitConverter.ToInt64(b, i + 6);
                int segs = b[i + 26], body = 0;
                if (i + 27 + segs > b.Length) return null;
                for (int s = 0; s < segs; s++) body += b[i + 27 + s];
                int data = i + 27 + segs;
                if (rate == 0 && data + 16 <= b.Length && b[data] == 1 && b[data + 1] == 'v' && b[data + 2] == 'o')
                { channels = b[data + 11]; rate = BitConverter.ToUInt32(b, data + 12); }
                if (granule >= 0) last = granule;
                i = data + body;
            }
            if (rate <= 0 || channels <= 0 || last <= 0) return null;
            return (last / (double)rate, channels);
        }

        // Ambience beds import at 24 kHz (AudioImportRules' sample-rate override since the scene audio pass, #122); build 848's
        // calibration had them at their 32 kHz source rate. Measured with libvorbis at quality 0.35 on the shipped beds (2026-12-05,
        // audio director): a 24 kHz encode is 0.75x the size of the 32 kHz one.
        public const double AmbRateFactor = 0.75;
        // The uncalibrated model for one file (bytes).
        public static double RawBytes(string file, double seconds, int channels) =>
            seconds * channels * KbpsPerChannel(Quality(file)) * 1000 / 8 * (file.StartsWith("amb_", StringComparison.Ordinal) ? AmbRateFactor : 1.0);

        // Every clip in a folder: (file, seconds, channels, raw model bytes); files that are not Vorbis are skipped.
        public static List<(string file, double seconds, int channels, double raw)> Scan(string dir)
        {
            var list = new List<(string, double, int, double)>();
            if (!Directory.Exists(dir)) return list;
            foreach (var f in Directory.GetFiles(dir, "*.ogg"))
            {
                var p = Probe(File.ReadAllBytes(f));
                if (p == null) continue;
                var name = Path.GetFileName(f);
                list.Add((name, p.Value.seconds, p.Value.channels, RawBytes(name, p.Value.seconds, p.Value.channels)));
            }
            return list;
        }

        // Fitted on build 848's 207 clips: raw model 13,103,708 bytes (942 s) against 7,385,600 measured. Unity's Vorbis at these
        // qualities runs at about 0.56x the nominal bitrate. Refit from the next real APK after an import-rule change (L080).
        public const double Scale = 0.5636;

        // The calibrated APK estimate for a folder of clips (bytes).
        public static long Estimate(string dir) { double t = 0; foreach (var c in Scan(dir)) t += c.raw; return (long)Math.Round(t * Scale); }
    }
}
