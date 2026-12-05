// Sharper hero art download (Core/Hd2048.cs, Client/HdMaps2048.cs): the manifest parser rejects anything that is not
// exactly ours, a downloaded file is used only when it matches the manifest, the download and use rules hold, the 2048
// files never ship inside the APK or the store base module, and the committed manifest matches the committed files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Sigilbound.Core;

static class Hd2048Tests
{
    public static void Run(Action<bool, string> check)
    {
        string sha = new string('a', 64);
        var errs = new List<string>();
        var ok = Hd2048.Parse($"# comment\nv1\r\nSB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}\nSB_Hero_aldric_HD2048_normal.ktx2 900000 {sha.ToUpperInvariant()}  # x\n", errs);
        check(ok.Count == 2 && errs.Count == 0 && ok[0].Hero == "aldric" && ok[0].Map == "albedo" && ok[0].Bytes == 2000000 && ok[1].Map == "normal" && ok[1].Sha256 == sha,
            "hd2048: the manifest parses version, file, bytes and sha256 (comments and CRLF allowed)");
        string[] bad =
        {
            $"v2\nSB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}",                    // wrong version
            $"SB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}",                          // no version line
            $"v1\n../SB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}",                  // a path
            $"v1\nSB_Hero_al/dric_HD2048_albedo.ktx2 2000000 {sha}",                    // a path inside the id
            $"v1\nSB_Hero_aldric_HD2048_glow.ktx2 2000000 {sha}",                       // unknown map
            $"v1\nSB_Hero_aldric_HD2048_albedo.exe 2000000 {sha}",                      // not a KTX2 name
            $"v1\nSB_Hero_aldric_HD2048_albedo.ktx2 99999999999 {sha}",                 // far too big
            $"v1\nSB_Hero_aldric_HD2048_albedo.ktx2 -5 {sha}",                          // not a size
            $"v1\nSB_Hero_aldric_HD2048_albedo.ktx2 2000000 abc",                       // not a sha256
            $"v1\nSB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}\nSB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}", // twice
            $"v1\nSB_Hero_aldric_HD2048_albedo.ktx2 2000000 {sha}\ngarbage",            // one bad line rejects all
            "",
        };
        var kept = bad.Where(b => { var e = new List<string>(); return Hd2048.Parse(b, e).Count > 0 || e.Count == 0; }).ToList();
        check(kept.Count == 0, $"hd2048: a manifest with a wrong version, a path, an unknown map, a bad size or sha, a repeat or any bad line is rejected whole ({kept.Count} of {bad.Length} slipped through)");

        // a made-up KTX2 file: identifier, then pixelWidth at 20 and pixelHeight at 24
        byte[] Ktx(uint w, uint h, int size)
        {
            var b = new byte[size];
            new byte[] { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(b, 0);
            BitConverter.GetBytes(w).CopyTo(b, 20); BitConverter.GetBytes(h).CopyTo(b, 24);
            for (int i = 80; i < size; i++) b[i] = (byte)(i * 7);
            return b;
        }
        string Sha(byte[] b) { using var s = SHA256.Create(); return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
        var good = Ktx(2048, 2048, 4096);
        var entry = new Hd2048File { File = "SB_Hero_aldric_HD2048_albedo.ktx2", Hero = "aldric", Map = "albedo", Bytes = good.Length, Sha256 = Sha(good) };
        var flipped = (byte[])good.Clone(); flipped[2000] ^= 1;
        var notKtx = (byte[])good.Clone(); notKtx[0] = 0;
        var small = Ktx(1024, 1024, 4096);
        var smallEntry = new Hd2048File { File = entry.File, Hero = "aldric", Map = "albedo", Bytes = small.Length, Sha256 = Sha(small) };
        var wide = Ktx(3072, 2048, 4096);
        var wideEntry = new Hd2048File { File = entry.File, Hero = "aldric", Map = "albedo", Bytes = wide.Length, Sha256 = Sha(wide) };
        check(Hd2048.Verify(good, entry, out _) && !Hd2048.Verify(flipped, entry, out _) && !Hd2048.Verify(notKtx, entry, out _)
              && !Hd2048.Verify(good.Take(4000).ToArray(), entry, out _) && !Hd2048.Verify(small, smallEntry, out _) && !Hd2048.Verify(null, entry, out _)
              && Hd2048.Verify(wide, wideEntry, out _),
            "hd2048: a file is accepted only with the listed size and sha256, a KTX2 header and a 2048 px short side (one flipped bit, a cut file, a 1024 map are refused)");

        check(Hd2048.MayDownload(Hd2048Mode.WifiOnly, true, true, 2, false) && !Hd2048.MayDownload(Hd2048Mode.WifiOnly, false, true, 2, false)
              && Hd2048.MayDownload(Hd2048Mode.Always, false, true, 3, false) && !Hd2048.MayDownload(Hd2048Mode.Off, true, true, 3, false)
              && !Hd2048.MayDownload(Hd2048Mode.Always, true, true, 1, false) && !Hd2048.MayDownload(Hd2048Mode.Always, true, true, 0, false)
              && !Hd2048.MayDownload(Hd2048Mode.Always, true, true, 3, true) && !Hd2048.MayDownload(Hd2048Mode.Always, true, false, 3, false)
              && Hd2048.MayUse(Hd2048Mode.WifiOnly, 2) && !Hd2048.MayUse(Hd2048Mode.Off, 3) && !Hd2048.MayUse(Hd2048Mode.Always, 1),
            "hd2048: downloads need the setting, a connection (Wi-Fi unless Always), High or Ultra, and no battle or model load; Low and Medium never use the maps");

        string root = FindUp();
        if (root == null) { check(false, "hd2048: unity folder not found"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string dl = File.ReadAllText(Path.Combine(client, "HdMaps2048.cs"));
        check(dl.Contains("#if !SB_STORE") && dl.Contains("releases/download/hero-hd-2048/") && !dl.Contains("api.github.com") && !dl.Contains("Authorization") && !dl.Contains("token")
              && dl.Contains("Hd2048.Verify(data, f, out why)") && dl.Contains("if (Busy) yield break;") && dl.Contains("Hd2048.MayUse(Mode, Tier)"),
            "hd2048: the downloader is anonymous (public release assets, no key), left out of store builds, checks every file, stops when a battle or load starts");
        // The 2048 files never ship inside the app: not in StreamingAssets, not in Resources (the store base module).
        var inApp = new[] { "StreamingAssets", "Resources" }.Select(d => Path.Combine(root, "Assets", d)).Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "*HD2048*", SearchOption.AllDirectories)).ToList();
        check(inApp.Count == 0, $"hd2048: no 2048 map ships inside the APK or the store base module ({string.Join(", ", inApp.Select(Path.GetFileName))})");

        // CI publishes with the workflow's own token, on main only, after the checks; the script uploads the files before the
        // manifest that lists them and does nothing when the release already holds this manifest.
        string repo = Path.GetDirectoryName(root);
        string wf = File.ReadAllText(Path.Combine(repo, ".github", "workflows", "sigilbound-unity.yml")), pub = File.ReadAllText(Path.Combine(repo, "tools", "ci", "publish-hd2048.sh"));
        int j = wf.IndexOf("  publish-hd2048:", StringComparison.Ordinal), jEnd = j < 0 ? -1 : wf.IndexOf("  publish-android:", j, StringComparison.Ordinal);
        string job = j >= 0 && jEnd > j ? wf.Substring(j, jEnd - j) : "";
        check(job.Contains("needs: checks") && job.Contains("github.ref == 'refs/heads/main' && github.event_name == 'push'") && job.Contains("GH_TOKEN: ${{ github.token }}") && !job.Contains("secrets."),
            "hd2048: the publish job runs on main pushes only, after the checks, with the workflow token and no repo secret");
        int up = pub.IndexOf("gh release upload \"$TAG\" \"$DIR/$f\"", StringComparison.Ordinal), man = pub.IndexOf("gh release upload \"$TAG\" \"$DIR/$MAN\"", StringComparison.Ordinal), del = pub.IndexOf("gh release delete-asset", StringComparison.Ordinal);
        check(up > 0 && man > up && del > man && pub.Contains("cmp -s") && pub.Contains("TAG=\"hero-hd-2048\""),
            "hd2048: the publish script uploads the maps, then the manifest, then removes stale files, and skips an unchanged manifest");

        string dir = Path.Combine(root, "Tools~", "models", "hd2048"), manifest = Path.Combine(dir, "hd2048.txt");
        check(File.Exists(manifest), "hd2048: Tools~/models/hd2048/hd2048.txt exists");
        if (!File.Exists(manifest)) return;
        var e2 = new List<string>(); var files = Hd2048.Parse(File.ReadAllText(manifest), e2);
        var onDisk = Directory.GetFiles(dir, "*.ktx2").Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var wrong = files.Where(f => { var p = Path.Combine(dir, f.File); return !File.Exists(p) || !Hd2048.Verify(File.ReadAllBytes(p), f, out _); }).Select(f => f.File).ToList();
        check(e2.Count == 0 && wrong.Count == 0 && onDisk.SequenceEqual(files.Select(f => f.File).OrderBy(x => x, StringComparer.Ordinal)),
            $"hd2048: the committed manifest lists exactly the committed 2048 files and each passes the game's own check ({files.Count} file(s); wrong: {string.Join(", ", e2.Concat(wrong))})");
        var ids = Sigilbound.Core.GameData.Heroes.Select(h => h.Id).ToHashSet();
        check(files.All(f => ids.Contains(f.Hero)), "hd2048: every 2048 file belongs to a real hero");
    }

    static string FindUp()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }
}
