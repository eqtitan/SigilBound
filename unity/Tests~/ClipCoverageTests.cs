// All-hero clip coverage (PLAN step 148, review R43): RigLibraryTests checks the clips the battle asks for only for the
// RigProfiles.Table heroes. This loops over every hero: each clip AnimStyle.Hd and HeroUlts can ask for (idle, ready,
// strikes, casts, hits, deaths, win, defeat, block, walk, run, fidgets, the ultimate) is one of AnimStyle.HdClips, and
// when the models are prepared, HdClips is exactly the clip list of the shipped ubc_anims.glbz.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class ClipCoverageTests
{
    public static IEnumerable<string> Asks(string id)
    {
        var st = AnimStyle.Hd(id);
        var alias = AnimStyle.HdAliasesFor(id);
        string A(string n) => n != null && alias.TryGetValue(n, out var t) ? t : n;
        return new[] { st.Idle, st.Cast, st.Support, st.Ult, st.Win, st.Defeat, st.Ready, st.Block, "Walk_Loop", A("Run"), A("Run_Back"), HeroUlts.ClipFor(id) }
            .Concat(st.Strike ?? new string[0]).Concat(st.Hit ?? new string[0]).Concat(st.BigHit ?? new string[0])
            .Concat(st.Death ?? new string[0]).Concat(st.Fidget ?? new string[0])
            .Where(n => n != null).Select(A).Distinct();
    }

    public static void Run(Action<bool, string> check)
    {
        var have = new HashSet<string>(AnimStyle.HdClips);
        var missing = new List<string>(); int asked = 0;
        foreach (var h in Heroes)
            foreach (var c in Asks(h.Id)) { asked++; if (!have.Contains(c)) missing.Add($"{h.Id}:{c}"); }
        check(Heroes.Length > 150 && missing.Count == 0, $"clip coverage: every clip the battle asks of all {Heroes.Length} heroes is in the high-detail clip set ({asked} asks)" +
              (missing.Count > 0 ? $"; missing {string.Join(", ", missing.Take(8))}" : ""));
        check(have.Count == AnimStyle.HdClips.Length, "clip coverage: the high-detail clip list has no duplicates");

        // The shipped clip file holds exactly that list (gzip, then the SBZ1 container, then the GLB's JSON chunk).
        string unity = FindUnity();
        var path = unity == null ? null : Path.Combine(unity, "Assets", "StreamingAssets", "Models", "ubc_anims.glbz");
        if (path == null || !File.Exists(path)) { check(Environment.GetEnvironmentVariable("CI") != "true", "clip coverage: ubc_anims.glbz not prepared here (shipped clip list skipped)"); return; }
        byte[] glb;
        using (var gz = new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) using (var ms = new MemoryStream()) { gz.CopyTo(ms); glb = ModelPack.Unpack(ms.ToArray()); }
        int jsonLen = BitConverter.ToInt32(glb, 12);
        var json = Encoding.UTF8.GetString(glb, 20, jsonLen);
        int at = json.IndexOf("\"animations\"", StringComparison.Ordinal);
        int end = at < 0 ? -1 : json.IndexOf("\"asset\"", at, StringComparison.Ordinal);
        var section = at < 0 ? "" : end > at ? json.Substring(at, end - at) : json.Substring(at);
        // Animation names: the "name" keys that sit directly after a channels/samplers block of each animation.
        var shipped = new HashSet<string>(Regex.Matches(section, "\"name\"\\s*:\\s*\"([^\"]+)\"").Select(m => m.Groups[1].Value).Where(have.Contains));
        var absent = AnimStyle.HdClips.Where(c => !shipped.Contains(c)).ToList();
        check(absent.Count == 0, $"clip coverage: the shipped ubc_anims.glbz has all {AnimStyle.HdClips.Length} high-detail clips" + (absent.Count > 0 ? $" (absent: {string.Join(", ", absent.Take(8))})" : ""));
    }

    static string FindUnity()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tests~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }
}
