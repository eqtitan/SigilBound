// Face rig (PLAN step 154 tool 2): Tools~/models/face-rig.mjs adds Blink, JawOpen, Smile and Frown blend shapes to a hero's
// GLB; Core.FaceExpressions times them and Client/FaceRig.cs applies them. These checks cover the timing the animation
// standard asks for (blinks every 3-6 s, pain on a hit, cheer on victory, eyes shut on death), the wiring, and that the
// shapes survive prepare-models (snap, weld, pack) for every hero listed in face_rig.json.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class FaceRigTests
{
    public static void Run(Action<bool, string> check)
    {
        // ---- timing ----
        var f = new FaceExpressions(7); var w = new float[4];
        float dt = 1f / 60f, lastStart = -1f, minGap = 99f, maxGap = 0f, maxShut = 0f; int blinks = 0; bool wasClosing = false;
        float shutFor = 0f;
        for (int i = 0; i < 60 * 600; i++)
        {
            f.Step(dt, w);
            bool closing = w[0] > 0.01f;
            if (closing && !wasClosing) { if (lastStart >= 0) { float g = f.Time - lastStart; minGap = Math.Min(minGap, g); maxGap = Math.Max(maxGap, g); } lastStart = f.Time; blinks++; shutFor = 0f; }
            if (closing) { shutFor += dt; maxShut = Math.Max(maxShut, shutFor); }
            wasClosing = closing;
        }
        check(blinks > 90 && minGap >= 3f && maxGap <= 6.3f && maxShut < 0.25f,
            $"face rig: idle blinks every 3-6 s ({blinks} in 10 min, gaps {minGap:0.0}-{maxGap:0.0} s), each under 0.25 s ({maxShut:0.00} s)");
        f = new FaceExpressions(3);
        f.Set(FaceExpression.Pain, FaceExpressions.PainSeconds); f.Step(0.2f, w);
        bool pained = w[3] > 0.8f && w[1] > 0.2f;
        f.Step(0.4f, w); f.Step(0.2f, w);
        check(pained && f.Current == FaceExpression.Neutral && w[3] < 0.01f, "face rig: a hit frowns with the jaw a little open, and the face is neutral again after 0.45 s");
        f.Set(FaceExpression.Cheer); for (int i = 0; i < 600; i++) f.Step(dt, w);
        check(f.Current == FaceExpression.Cheer && w[2] > 0.99f && w[1] > 0.4f, "face rig: victory smiles with the jaw open, held");
        f.Set(FaceExpression.Dead, 0.5f); bool open = false; for (int i = 0; i < 60 * 30; i++) { f.Step(dt, w); if (i > 10 && w[0] < 0.99f) open = true; }
        check(f.Current == FaceExpression.Dead && !open, "face rig: death closes the eyes and keeps them shut (no blinks, never timed out)");

        // ---- wiring (sources) ----
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "face rig: sources not found here (skipped)"); return; }
        var cv = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "CharacterView.cs"));
        var hm = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "HeroModels.cs"));
        var weld = File.ReadAllText(Path.Combine(root, "Tools~", "models", "weld-hd.mjs"));
        var fr = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "FaceRig.cs"));
        check(fr.Contains("_w[i] * _full[r][i]") && !fr.Contains("* 100f"), "face rig: weights scale to each shape's own full weight (glTFast frames are at 1, not 100: 100 threw the face a metre out)");
        check(cv.Contains("_face = FaceRig.Attach(built.Root)") && cv.Contains("_face.Set(FaceExpression.Pain") && cv.Contains("_face.Set(FaceExpression.Cheer)") && cv.Contains("_face.Set(FaceExpression.Dead)"),
            "face rig: the battle view attaches the face rig and sets Pain on a hit, Cheer on victory, Dead on death");
        check(hm.Contains("CopyBlendShapes(full, m, lod.Keep)") && weld.Contains("prim.listTargets().flatMap"),
            "face rig: the LOD mesh keeps the blend shapes, and the image-to-3D weld carries morph targets (no hero loses its face on LOD1 or its smooth shading)");

        // ---- every rigged hero keeps its shapes through prepare-models ----
        var table = Path.Combine(root, "Tools~", "models", "face_rig.json");
        var hdOut = Path.Combine(root, "Assets", "StreamingAssets", "Models", "heroes_hd");
        if (!File.Exists(table)) { check(false, "face rig: Tools~/models/face_rig.json missing"); return; }
        var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(table)).RootElement;
        var rigged = doc.EnumerateObject().Where(p => !p.Name.StartsWith("_") && !p.Value.TryGetProperty("none", out _)).Select(p => p.Name).ToList();
        var none = doc.EnumerateObject().Where(p => !p.Name.StartsWith("_") && p.Value.TryGetProperty("none", out _)).Select(p => p.Name).ToList();
        if (!File.Exists(Path.Combine(hdOut, "index.txt")))
        {
            bool ci = Environment.GetEnvironmentVariable("CI") == "true";
            check(!ci, "face rig: heroes_hd not prepared" + (ci ? "" : " here (skipped)")); return;
        }
        var missing = rigged.Where(id =>
        {
            var p = Path.Combine(hdOut, $"SB_Hero_{id}_HD.glbz"); if (!File.Exists(p)) return true;
            var b = ModelPack.Unpack(Gunzip(File.ReadAllBytes(p))); int len = BitConverter.ToInt32(b, 12);
            var json = Encoding.UTF8.GetString(b, 20, len);
            return !FaceExpressions.Shapes.All(s => json.Contains("\"" + s + "\"")) || !json.Contains("\"targets\"");
        }).ToList();
        check(rigged.Count > 0 && missing.Count == 0, $"face rig: {rigged.Count} heroes ship the four face shapes ({string.Join(", ", rigged)}); {none.Count} have none on record ({string.Join(", ", none)})"
            + (missing.Count > 0 ? " — lost: " + string.Join(", ", missing) : ""));
    }

    static byte[] Gunzip(byte[] b)
    {
        using var i = new GZipStream(new MemoryStream(b), CompressionMode.Decompress); using var o = new MemoryStream(); i.CopyTo(o); return o.ToArray();
    }
}
