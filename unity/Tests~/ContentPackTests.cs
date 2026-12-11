// Post-install content packs (Core/ContentPack.cs, step 1 of the delivery plan): the manifest reads back what it wrote, a
// pack serves a file only for its own build, listed, at the listed size, and a downloaded file is kept only on an exact
// hash match. Also checks the hd manifest prepare-models writes next to the models (empty until something moves out).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class ContentPackTests
{
    public static void Run(Action<bool, string> check)
    {
        var bytes = Encoding.UTF8.GetBytes("pack test file");
        var m = new PackManifest { Build = 412 };
        m.Files["heroes_hd/SB_Hero_azura_HD_albedo.ktx2"] = new PackFile { Path = "heroes_hd/SB_Hero_azura_HD_albedo.ktx2", Size = bytes.Length, Sha256 = ContentPack.Sha256Hex(bytes) };
        var back = PackManifest.Parse(m.ToJson());
        check(back.Pack == "hd" && back.Build == 412 && back.Files.Count == 1 && back.TotalBytes == bytes.Length
              && back.Files.Values.First().Sha256 == m.Files.Values.First().Sha256, "content pack: the manifest reads back what it wrote");
        check(ContentPack.Sha256Hex(Encoding.UTF8.GetBytes("abc")) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
              "content pack: SHA-256 hex matches the standard test vector");

        var disk = new Dictionary<string, long> { ["heroes_hd/SB_Hero_azura_HD_albedo.ktx2"] = bytes.Length };
        Func<string, long> size = p => disk.TryGetValue(p, out var n) ? n : -1;
        const string file = "heroes_hd/SB_Hero_azura_HD_albedo.ktx2";
        check(ContentPack.Serves(back, 412, file, size), "content pack: serves a listed file of its own build at the listed size");
        check(ContentPack.Serves(back, 412, "heroes_hd\\SB_Hero_azura_HD_albedo.ktx2", size), "content pack: a Windows-style path finds the same entry");
        check(!ContentPack.Serves(back, 413, file, size) && !ContentPack.Serves(back, 0, file, size),
              "content pack: a pack made for another build (or an unknown build) is ignored, so a stale download never shows");
        check(!ContentPack.Serves(back, 412, "heroes_hd/SB_Hero_wick_HD_albedo.ktx2", size), "content pack: a file the manifest does not list comes from the APK");
        disk[file] = bytes.Length - 3;
        check(!ContentPack.Serves(back, 412, file, size), "content pack: a partly downloaded file (wrong size) is not served");
        disk.Remove(file);
        check(!ContentPack.Serves(back, 412, file, size) && !ContentPack.Serves(null, 412, file, size), "content pack: a missing file or no manifest falls back to the APK");

        var f = back.Files[file];
        var bad = (byte[])bytes.Clone(); bad[0] ^= 1;
        check(ContentPack.Verify(f, bytes) && !ContentPack.Verify(f, bad) && !ContentPack.Verify(f, bytes.Take(bytes.Length - 1).ToArray()),
              "content pack: a download is kept only on an exact size and hash match");

        bool threw(string json) { try { PackManifest.Parse(json); return false; } catch (FormatException) { return true; } }
        check(threw("{\"pack\":\"hd\",\"build\":1,\"files\":[{\"path\":\"../../save.json\",\"size\":1,\"sha256\":\"x\"}]}")
              && threw("{\"pack\":\"hd\",\"build\":1,\"files\":[{\"path\":\"C:/x\",\"size\":1,\"sha256\":\"x\"}]}")
              && threw("{\"build\":1}") && threw("[]"),
              "content pack: a manifest path cannot leave the pack folder, and a manifest needs a pack name");

        // The hd manifest prepare-models writes beside the models (Tools~/models/pack.json lists what moves; empty in step 1).
        var dir = FindModels();
        if (dir == null) { check(!OnCi, "content pack: StreamingAssets/Models not prepared" + (OnCi ? " (run prepare-models.mjs first)" : " here (skipped)")); return; }
        var mf = Path.Combine(dir, "..", "..", "..", "Pack~", ContentPack.Hd, ContentPack.ManifestName);
        check(File.Exists(mf), "content pack: prepare-models writes unity/Pack~/hd/manifest.json");
        if (!File.Exists(mf)) return;
        var hd = PackManifest.Parse(File.ReadAllText(mf));
        var packDir = Path.GetDirectoryName(mf);
        bool allThere = hd.Files.Values.All(x => File.Exists(Path.Combine(packDir, x.Path)) && new FileInfo(Path.Combine(packDir, x.Path)).Length == x.Size);
        bool noneInApk = hd.Files.Values.All(x => !File.Exists(Path.Combine(dir, x.Path)));
        check(hd.Pack == ContentPack.Hd && allThere && noneInApk,
              $"content pack: the hd pack lists {hd.Files.Count} file(s), {hd.TotalBytes / 1e6:0.0} MB; each is in the pack folder at its listed size and none also ships in the APK");
    }

    static bool OnCi => Environment.GetEnvironmentVariable("CI") == "true";

    static string FindModels()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "unity", "Assets", "StreamingAssets", "Models");
            if (Directory.Exists(Path.Combine(p, "heroes_hd"))) return p;
            p = Path.Combine(d.FullName, "Assets", "StreamingAssets", "Models");
            if (Directory.Exists(Path.Combine(p, "heroes_hd"))) return p;
        }
        return null;
    }
}
