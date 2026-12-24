// Close-up models (Tools~/models/heroes_cu, HeroModels.HasCloseUp, CloseUpRule): a hero's denser second model, shown only by the hero
// page's close-up. Checked here: who may load one, that prepare-models ships every file the game asks for, that the model stands on the
// same skeleton and has the same face shapes as the ordinary one (the swap keeps the pose), and that battles never ask for it.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using Sigilbound.Core;

static class CloseUpModelTests
{
    const long MaxPacked = 11_000_000;   // one close-up model as shipped, all files together
    const int MaxVerts = 260_000, MaxTris = 400_000;

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nClose-up models (hero page only):");
        check(!CloseUpRule.Allowed(0, 12000, 16384) && CloseUpRule.Allowed(1, 5500, 8192) && CloseUpRule.Allowed(2, 5500, 4096), "close-up: Medium and High load it, Low never does");
        check(!CloseUpRule.Allowed(2, 2800, 16384) && !CloseUpRule.Allowed(2, 8000, 2048), "close-up: a phone with 3 GB, or without 4096 textures, keeps the ordinary model");

        string dir = AppContext.BaseDirectory, unity = null;
        for (int i = 0; i < 8 && dir != null && unity == null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~", "models"))) unity = dir;
        bool ci = Environment.GetEnvironmentVariable("CI") == "true";
        if (unity == null) { check(!ci, "close-up: Tools~/models not found here (skipped)"); return; }

        string client = Path.Combine(unity, "Assets", "Sigilbound", "Client");
        var asks = Directory.GetFiles(client, "*.cs", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains(".ShowCloseUp(")).Select(Path.GetFileName).ToList();
        check(asks.SequenceEqual(new[] { "App.HeroCamera.cs" }), "close-up: only the hero page's camera asks for the model (" + string.Join(", ", asks) + ")");

        string src = Path.Combine(unity, "Tools~", "models", "heroes_cu"), hd = Path.Combine(unity, "Assets", "StreamingAssets", "Models", "heroes_hd");
        var sources = !Directory.Exists(src) ? new List<string>() : Directory.GetFiles(src, "SB_Hero_*_CU.glb.gz").Select(f => Path.GetFileName(f).Replace("SB_Hero_", "").Replace("_CU.glb.gz", "")).OrderBy(x => x, StringComparer.Ordinal).ToList();
        string index = Path.Combine(hd, "index_cu.txt");
        if (!File.Exists(index)) { check(!ci && sources.Count >= 0, "close-up: models not prepared here (run prepare-models.mjs)" + (ci ? "" : " (skipped)")); return; }
        var listed = File.ReadAllLines(index).Where(l => l.Trim().Length > 0).ToList();
        check(listed.SequenceEqual(sources), $"close-up: index_cu.txt lists the {sources.Count} models in Tools~/models/heroes_cu");
        foreach (var id in listed)
        {
            var files = new[] { ".glbz", "_albedo.ktx2", "_normal.ktx2", "_mask.ktx2", "_ao.ktx2" }.Select(x => Path.Combine(hd, $"SB_Hero_{id}_CU{x}")).ToList();
            var missing = files.Where(f => !File.Exists(f)).Select(Path.GetFileName).ToList();
            check(missing.Count == 0, $"close-up: {id} ships its model and all four maps" + (missing.Count > 0 ? " (missing " + string.Join(", ", missing) + ")" : ""));
            if (missing.Count > 0) continue;
            long size = files.Sum(f => new FileInfo(f).Length);
            check(size <= MaxPacked, $"close-up: {id} takes {size / 1e6:0.0} MB of the app (at most {MaxPacked / 1e6:0} MB)");
            var a = Shape(Unpack(files[0])); var b = Shape(Unpack(Path.Combine(hd, $"SB_Hero_{id}_HD.glbz")));
            check(a.Joints.SetEquals(b.Joints), $"close-up: {id} has the ordinary model's {b.Joints.Count} bones, so the swap keeps the pose");
            check(a.Faces.SequenceEqual(b.Faces) && a.Faces.Count >= 4, $"close-up: {id} has the ordinary model's face shapes ({string.Join(", ", a.Faces)})");
            check(a.Verts <= MaxVerts && a.Tris <= MaxTris && a.Tris > 2 * b.Tris, $"close-up: {id} has {a.Tris:N0} triangles and {a.Verts:N0} vertices, the ordinary model {b.Tris:N0} triangles");
        }
    }

    static byte[] Unpack(string f)
    {
        using var gz = new GZipStream(File.OpenRead(f), CompressionMode.Decompress); using var m = new MemoryStream(); gz.CopyTo(m);
        return ModelPack.Unpack(m.ToArray());
    }

    static (HashSet<string> Joints, List<string> Faces, int Verts, int Tris) Shape(byte[] glb)
    {
        using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, BitConverter.ToInt32(glb, 12)));
        var root = doc.RootElement; var nodes = root.GetProperty("nodes"); var acc = root.GetProperty("accessors");
        var joints = root.GetProperty("skins").EnumerateArray().SelectMany(s => s.GetProperty("joints").EnumerateArray()).Select(j => nodes[j.GetInt32()].GetProperty("name").GetString()).ToHashSet();
        var faces = new List<string>(); int verts = 0, tris = 0;
        foreach (var mesh in root.GetProperty("meshes").EnumerateArray())
        {
            if (faces.Count == 0 && mesh.TryGetProperty("extras", out var ex) && ex.TryGetProperty("targetNames", out var names)) faces = names.EnumerateArray().Select(n => n.GetString()).ToList();
            foreach (var prim in mesh.GetProperty("primitives").EnumerateArray())
            {
                verts += acc[prim.GetProperty("attributes").GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32();
                tris += acc[prim.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3;
            }
        }
        return (joints, faces, verts, tris);
    }
}
