// Content delivered after install (owner 2026-12-05: "stay under our max apk size of 220mb; send the big updates after the
// initial download"; plan: docs/sigilbound/APK_SIZE.md and the post-install delivery plan). A pack is a folder of files that
// would otherwise sit under StreamingAssets/Models, plus manifest.json naming each file's path, size and SHA-256 and the build
// it belongs to. The model loader asks Serves() first and reads the pack's copy when it says yes; otherwise it reads the base
// copy in the APK as before, so a missing, partial or stale pack only ever means the base content.
// Step 1 (this file): the manifest and the lookup. Nothing moves out of the APK yet; the downloader (tester APK) and the
// Play fast-follow pack (store AAB) come next. Unity-free so Tests~ checks every rule.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Sigilbound.Core
{
    public sealed class PackFile
    {
        public string Path;   // relative to StreamingAssets/Models, forward slashes ("heroes_hd/SB_Hero_x_HD_albedo.ktx2")
        public long Size;
        public string Sha256; // lower-case hex
    }

    public sealed class PackManifest
    {
        public string Pack = ContentPack.Hd;
        public int Build;     // the build this pack was made for; a pack from any other build is ignored
        public readonly Dictionary<string, PackFile> Files = new Dictionary<string, PackFile>(StringComparer.Ordinal);

        public static PackManifest Parse(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object> ?? throw new FormatException("pack manifest: not an object");
            var m = new PackManifest
            {
                Pack = root.TryGetValue("pack", out var p) && p is string ps ? ps : throw new FormatException("pack manifest: no pack name"),
                Build = root.TryGetValue("build", out var b) && b is double bd ? (int)bd : 0,
            };
            if (root.TryGetValue("files", out var fl) && fl is List<object> list)
                foreach (var o in list)
                {
                    if (!(o is Dictionary<string, object> f) || !(f.TryGetValue("path", out var fp) && fp is string path)) throw new FormatException("pack manifest: a file has no path");
                    var key = ContentPack.Key(path);
                    if (!ContentPack.SafePath(key)) throw new FormatException("pack manifest: unsafe path " + path);
                    m.Files[key] = new PackFile
                    {
                        Path = key,
                        Size = f.TryGetValue("size", out var s) && s is double sd ? (long)sd : -1,
                        Sha256 = f.TryGetValue("sha256", out var h) && h is string hs ? hs.ToLowerInvariant() : "",
                    };
                }
            return m;
        }

        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"pack\":\"").Append(Pack).Append("\",\"build\":").Append(Build.ToString(CultureInfo.InvariantCulture)).Append(",\"files\":[");
            bool first = true;
            foreach (var f in Files.Values.OrderBy(x => x.Path, StringComparer.Ordinal))
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"path\":\"").Append(f.Path).Append("\",\"size\":").Append(f.Size.ToString(CultureInfo.InvariantCulture)).Append(",\"sha256\":\"").Append(f.Sha256).Append("\"}");
            }
            return sb.Append("]}").ToString();
        }

        public long TotalBytes => Files.Values.Sum(f => Math.Max(0, f.Size));
    }

    public static class ContentPack
    {
        public const string Hd = "hd";
        public const string ManifestName = "manifest.json";

        public static string Key(string path) => (path ?? "").Replace('\\', '/').TrimStart('/');

        // A manifest path may only point inside the pack folder: no "..", no absolute or drive paths.
        public static bool SafePath(string key) =>
            key.Length > 0 && !key.Contains(':') && !key.StartsWith("/", StringComparison.Ordinal) && key.Split('/').All(s => s.Length > 0 && s != "." && s != "..");

        // Does the pack serve this file? Only when the pack was made for this exact build, lists the file, and the copy on
        // disk has the listed size (sizeOnDisk returns -1 when the file is missing). The hash is checked when a file is
        // downloaded, not on every read, so a read costs one file-length call.
        public static bool Serves(PackManifest m, int build, string file, Func<string, long> sizeOnDisk)
        {
            if (m == null || build <= 0 || m.Build != build) return false;
            if (!m.Files.TryGetValue(Key(file), out var f) || f.Size < 0) return false;
            return sizeOnDisk(f.Path) == f.Size;
        }

        public static string Sha256Hex(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(bytes);
                var sb = new StringBuilder(h.Length * 2);
                foreach (var x in h) sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        // A downloaded file is kept only when it matches its manifest entry exactly.
        public static bool Verify(PackFile f, byte[] bytes) => f != null && bytes != null && bytes.LongLength == f.Size && Sha256Hex(bytes) == f.Sha256;
    }
}
