// Sharper hero art as a download after install (owner decision 2026-12-04; plan: 2048 px albedo and normal maps for
// Legendary and Mythical heroes, 1024 stays in the APK as the fallback). This is the part with no Unity in it, so the
// tests run it: the manifest format, the checks a downloaded file must pass, and the rule for when to download.
//
// Manifest (hd2048.txt on the public "hero-hd-2048" release, one line per file, '#' comments):
//   v1
//   <file name> <bytes> <sha256 hex>
// File names: SB_Hero_<heroId>_HD2048_albedo.ktx2 and SB_Hero_<heroId>_HD2048_normal.ktx2 (KTX2, Basis Universal).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;

namespace Sigilbound.Core
{
    public sealed class Hd2048File
    {
        public string File, Hero, Map, Sha256;   // Map: "albedo" or "normal"
        public long Bytes;
    }

    public enum Hd2048Mode { WifiOnly = 0, Always = 1, Off = 2 }

    public static class Hd2048
    {
        public const string Version = "v1";
        public const long MaxFileBytes = 12L * 1024 * 1024;   // a 2048 UASTC map with mips is about 5.6 MB; anything far over is not ours
        const string Prefix = "SB_Hero_", Mid = "_HD2048_", Ext = ".ktx2";

        public static string FileName(string hero, string map) => Prefix + hero + Mid + map + Ext;

        // Parses the manifest. A wrong version, or any malformed line, rejects the whole manifest (errors says why):
        // a half-read list must never drive downloads.
        public static List<Hd2048File> Parse(string text, List<string> errors = null)
        {
            var list = new List<Hd2048File>();
            if (string.IsNullOrEmpty(text)) { errors?.Add("empty manifest"); return list; }
            bool versionSeen = false; int n = 0; var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in text.Split('\n'))
            {
                n++;
                int hash = raw.IndexOf('#');
                var line = (hash >= 0 ? raw.Substring(0, hash) : raw).Trim();
                if (line.Length == 0) continue;
                if (!versionSeen)
                {
                    if (line != Version) { errors?.Add($"line {n}: version \"{line}\" is not {Version}"); return new List<Hd2048File>(); }
                    versionSeen = true; continue;
                }
                var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                Hd2048File f = p.Length == 3 ? FromName(p[0]) : null;
                if (f == null || !long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out f.Bytes) || f.Bytes <= 80 || f.Bytes > MaxFileBytes
                    || !IsSha(p[2]) || !seen.Add(p[0]))
                { errors?.Add($"line {n}: not \"<SB_Hero_id_HD2048_map.ktx2> <bytes> <sha256>\""); return new List<Hd2048File>(); }
                f.Sha256 = p[2].ToLowerInvariant();
                list.Add(f);
            }
            if (!versionSeen) errors?.Add("no version line");
            return list;
        }

        // A file name is only ever one of ours: no path parts, a plain hero id, a known map.
        static Hd2048File FromName(string name)
        {
            if (!name.StartsWith(Prefix, StringComparison.Ordinal) || !name.EndsWith(Ext, StringComparison.Ordinal)) return null;
            var core = name.Substring(Prefix.Length, name.Length - Prefix.Length - Ext.Length);
            int mid = core.IndexOf(Mid, StringComparison.Ordinal);
            if (mid <= 0) return null;
            string hero = core.Substring(0, mid), map = core.Substring(mid + Mid.Length);
            if (map != "albedo" && map != "normal") return null;
            foreach (char c in hero) if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return null;
            return new Hd2048File { File = name, Hero = hero, Map = map };
        }

        static bool IsSha(string s)
        {
            if (s.Length != 64) return false;
            foreach (char c in s) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        static readonly byte[] Ktx2Id = { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A };

        // A downloaded file is used only if it is exactly the listed one: size, KTX2 header, a 2048 px short side, sha256.
        public static bool Verify(byte[] bytes, Hd2048File f, out string why)
        {
            why = null;
            if (bytes == null || f == null) { why = "no data"; return false; }
            if (bytes.Length < 80) { why = "too short"; return false; }
            if (bytes.LongLength != f.Bytes) { why = $"size {bytes.LongLength} is not {f.Bytes}"; return false; }
            for (int i = 0; i < Ktx2Id.Length; i++) if (bytes[i] != Ktx2Id[i]) { why = "not a KTX2 file"; return false; }
            uint w = BitConverter.ToUInt32(bytes, 20), h = BitConverter.ToUInt32(bytes, 24);
            // The short side is 2048; an atlas with an accessory strip is wider (3072 or 4096), as its 1024 map is 1536 or 2048 wide.
            if (Math.Min(w, h) != 2048 || Math.Max(w, h) > 4096) { why = $"{w} x {h} is not a 2048 px map"; return false; }
            string sha;
            using (var s = SHA256.Create()) sha = BitConverter.ToString(s.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            if (sha != f.Sha256) { why = "sha256 does not match the manifest"; return false; }
            return true;
        }

        // When the game may download: never on Low (it would not use the maps), never during a battle or a model load,
        // only on Wi-Fi unless the player chose Always.
        public static bool MayDownload(Hd2048Mode mode, bool wifi, bool online, int tier, bool busy) =>
            mode != Hd2048Mode.Off && online && (wifi || mode == Hd2048Mode.Always) && tier >= 2 && !busy;

        // Where the maps are shown: High and Ultra only, and only with the setting on.
        public static bool MayUse(Hd2048Mode mode, int tier) => mode != Hd2048Mode.Off && tier >= 2;
    }
}
