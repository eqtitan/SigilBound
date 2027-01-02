// APK size (performance review #6, QA #9): the packed model containers (Core/ModelPack.cs, Core/MeshCodec.cs) are lossless,
// what prepare-models.mjs ships decodes to valid GLBs within the snapping tolerance, and the prepared
// StreamingAssets fit the APK budget. On CI the budget check must run: a missing prepared folder fails.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class ModelPackTests
{
    // The owner's ceiling for the tester APK (2026-12-05: "stay under our max apk size of 220mb; send the big updates after
    // the initial download"). CI fails the APK above this. The store build is an AAB whose models ship in a Play asset pack
    // (#140). Play's limits (support.google.com answer 9859372, checked 2026-12-05) apply to that AAB, not to this file:
    // base module 500 MB, each asset pack 1.5 GB; over 200 MB Play only shows a non-blocking mobile-data note at install.
    public const long ApkBudget = 220_000_000;
    // Everything in the APK besides StreamingAssets/Models and the landmarks (IL2CPP, engine, Resources, dex, the
    // KTX for Unity native plugin). Recalibrated from build 2618 (main a1261d85), where the build 1894 number (51.8 MB) read 6.8 MB
    // low: the menu and battle paintings and the effects since then are in Resources, which nothing here counts. Real APK 215,851,796
    // minus its StreamingAssets/Models 142,558,315, landmarks 6,141,418, battlefield surfaces 6,889,168 and the audio estimate
    // 9,063,740, plus build 848's measured audio 7,385,600 (ApkBaselineNoAudio takes it off again) = 58,584,755.
    // Recalibrate it from the next real APK after any engine, plugin or format change, or when the digest flags it (L080).
    // The android job checks the real APK and warns above ApkWarn.
    const long ApkBaseline = 58_584_755;
    // Audio moves with the clips (Core/AudioSize, L194): the rest without audio is ApkBaseline minus build 848's 7,385,600 bytes
    // of audio streams, and the audio is estimated from Resources/Audio's lengths at the import qualities.
    const long ApkBaselineNoAudio = ApkBaseline - AudioSize.MeasuredBuild848;
    // Warning line, 10 MB under the ceiling (stages plan to a 215 MB ship line). Not a failure: the tests print WARN.
    public const long ApkWarn = 210_000_000;

    static bool OnCi => Environment.GetEnvironmentVariable("CI") == "true";

    public static void Run(Action<bool, string> check)
    {
        // Synthetic GLB: two interleaved vertex views and an index view.
        var glb = MakeGlb(out _);
        var packed = ModelPack.Pack(glb);
        check(ModelPack.IsPacked(packed) && ModelPack.Regions(glb).Count == 2 && ModelPack.Unpack(packed).SequenceEqual(glb), "model pack: a packed GLB unpacks to the exact same bytes");
        check(ReferenceEquals(ModelPack.Unpack(glb), glb), "model pack: a plain GLB passes through untouched");
        check(ModelPack.Open(packed).SequenceEqual(glb) && ReferenceEquals(ModelPack.Open(glb), glb) && MeshCodec.Crc32(Encoding.ASCII.GetBytes("123456789")) == 0xCBF43926u, "model pack: Open takes a packed and a plain file, and the checksum is the standard CRC-32");
        bool threw = false;
        var broken = (byte[])packed.Clone(); BitConverter.GetBytes(int.MaxValue).CopyTo(broken, 12);
        try { ModelPack.Unpack(broken); } catch (FormatException) { threw = true; }
        check(threw, "model pack: a damaged region table is an error, not a garbled model");

        string root = FindUp("Tools~");
        string hdSrc = root == null ? null : Path.Combine(root, "Tools~", "models", "heroes_hd");
        if (hdSrc != null && Directory.Exists(hdSrc))
        {
            var files = Directory.GetFiles(hdSrc, "*_HD.glb").OrderBy(f => f).ToList();
            files.Add(Path.Combine(root, "Tools~", "models", "ubc_anims.glb"));
            // prepare-models.mjs ships whichever is smaller per file, packed or plain (image-to-3D meshes gzip better
            // plain). The check compares what ships (each file's chosen form) with all-plain, over every fourth file
            // so it mixes kit-built and image-to-3D heroes: the chosen form is never larger than plain, packing is
            // chosen for some files, and it still pays overall. It used to require the sampled total under 97% of
            // plain, which a batch of image-to-3D heroes (96.x% at the time) could trip without anything being wrong.
            int exact = 0, idx = 0, packedWins = 0, worse = 0; long gzPlain = 0, gzChosen = 0;
            foreach (var f in files.Where(File.Exists))
            {
                var raw = File.ReadAllBytes(f);
                var p = ModelPack.Pack(raw);
                if (ModelPack.Unpack(p).SequenceEqual(raw)) exact++;
                if (idx++ % 4 == 0 && gzPlain < 6_000_000)
                {
                    long g = Gz(raw), gp = Gz(p), chosen = Math.Min(g, gp);
                    gzPlain += g; gzChosen += chosen;
                    if (gp < g) packedWins++;
                    if (chosen > g) worse++;
                }
            }
            check(exact == files.Count(File.Exists), $"model pack: all {exact} shipped hero/clip GLBs round-trip exactly");
            check(worse == 0 && packedWins > 0 && gzChosen < gzPlain, $"model pack: the shipped form (packed where it gzips smaller: {packedWins} of the sampled files) is {100.0 * gzChosen / Math.Max(1, gzPlain):0.0}% of all-plain gzip, never larger per file");
        }

        // What prepare-models.mjs wrote (CI prepares it before these checks).
        string sa = root == null ? null : Path.Combine(root, "Assets", "StreamingAssets", "Models");
        string hdOut = sa == null ? null : Path.Combine(sa, "heroes_hd");
        if (hdOut == null || !Directory.Exists(hdOut) || !Directory.GetFiles(hdOut, "*.glbz").Any())
        {
            check(!OnCi, "apk budget: StreamingAssets/Models not prepared" + (OnCi ? " (run prepare-models.mjs before the tests on CI)" : " here (skipped)"));
            return;
        }
        // Image-to-3D heroes (flat-shaded triangle soups) are welded with smooth normals (weld-hd.mjs, PLAN step 133):
        // fewer vertices, the same triangles. They are compared corner by corner (each triangle's three corners keep
        // their position and weights), and must have shrunk to under 40% of the source's vertices.
        // Band-trimmed heroes (rarity_bands.json "decimate", band-decimate.mjs, MODEL_STANDARD 5a) ship fewer vertices and
        // triangles: every shipped vertex must be one of the source's (position within the snap, weights within the
        // rounding), with fewer triangles than the source.
        var trimmed = BandTrimmed(root);
        var zeroBad = new List<string>(); var storedBad = new List<string>();
        int ok = 0, n = 0, welded = 0, trimmedOk = 0; double worstPos = 0, worstW = 0; long weldBefore = 0, weldAfter = 0, trimBefore = 0, trimAfter = 0; var bad = new List<string>();
        foreach (var z in Directory.GetFiles(hdOut, "*_HD.glbz").OrderBy(f => f))
        {
            n++;
            var name = Path.GetFileName(z);
            var src = Path.Combine(hdSrc ?? "", name.Substring(0, name.Length - 1));
            try
            {
                var plain = ModelPack.Open(File.ReadAllBytes(z));
                bool header = Encoding.ASCII.GetString(plain, 0, 4) == "glTF" && BitConverter.ToInt32(plain, 8) == plain.Length;
                var (pos, w, idx) = Attributes(plain);
                bool same = true;
                if (File.Exists(src))
                {
                    var (p0, w0, i0) = Attributes(File.ReadAllBytes(src));
                    var (sDeg, sCan) = ZeroNormals(p0, i0);   // committed source: neither kind
                    if (sDeg + sCan > 0) zeroBad.Add($"{name.Substring(0, name.Length - 1)} {sDeg}+{sCan}");
                    float ext = p0.Max(Math.Abs);
                    string hid = name.Substring(8, name.Length - 8 - "_HD.glbz".Length);
                    if (trimmed.Contains(hid))
                    {
                        same = idx.Length < i0.Length && w.Length / 4 == pos.Length / 3 && SubsetOf(pos, w, p0, w0, ext, ref worstPos, ref worstW);
                        if (same) { trimmedOk++; trimBefore += i0.Length / 3; trimAfter += idx.Length / 3; }
                    }
                    else if (p0.Length == pos.Length)
                    {
                        same = w0.Length == w.Length;
                        if (same)
                        {
                            for (int i = 0; i < pos.Length; i++) worstPos = Math.Max(worstPos, Math.Abs(pos[i] - p0[i]) / ext);
                            for (int i = 0; i < w.Length; i++) worstW = Math.Max(worstW, Math.Abs(w[i] - w0[i]));
                        }
                    }
                    else
                    {
                        same = idx.Length == i0.Length && pos.Length * 10 < p0.Length * 4 && w.Length / 4 == pos.Length / 3;
                        for (int c = 0; same && c < idx.Length; c++)
                        {
                            for (int k = 0; k < 3; k++) worstPos = Math.Max(worstPos, Math.Abs(pos[idx[c] * 3 + k] - p0[i0[c] * 3 + k]) / ext);
                            for (int k = 0; k < 4; k++) worstW = Math.Max(worstW, Math.Abs(w[idx[c] * 4 + k] - w0[i0[c] * 4 + k]));
                        }
                        if (same) { welded++; weldBefore += p0.Length / 3; weldAfter += pos.Length / 3; }
                    }
                }
                var (_, zCan) = ZeroNormals(pos, idx);   // shipped: faces that cancel (prepare's snap may collapse tiny triangles to zero
                if (zCan > 0) zeroBad.Add($"{name} {zCan} cancelling");   // area; those draw no pixel, so only cancelling vertices are checked here)
                int zStored = StoredZeroNormals(plain);   // the normals the file itself carries, the ones the game draws with
                if (zStored > 0) storedBad.Add($"{name} {zStored}");
                bool sums = true;
                for (int i = 0; i + 3 < w.Length; i += 4) { float s = w[i] + w[i + 1] + w[i + 2] + w[i + 3]; if (s > 0.5f && Math.Abs(s - 1) > 1e-6) sums = false; }
                if (header && same && sums) ok++; else bad.Add(name);
            }
            catch (Exception e) { bad.Add(name + " " + e.GetType().Name); }
        }
        check(n > 0 && ok == n, $"model pack: all {n} prepared heroes unpack to valid GLBs with the same vertices and weights summing to 1 (the largest weight takes the others' rounding)" + (bad.Count > 0 ? " — not: " + string.Join(", ", bad.Take(4)) : ""));
        // Rebuilt normals (L357, zero-normals.mjs): no shipped vertex may get a zero normal when the game rebuilds normals
        // (Mesh.RecalculateNormals): one that sits only on zero-area triangles, or whose faces point opposite ways and cancel,
        // shades black or NaN and bloom blows the frame white (Morwenna's arm patch, build 49185980444).
        check(zeroBad.Count == 0, $"model pack: no hero source has vertices whose rebuilt normal is zero (only on zero-area triangles, or opposite windings on one vertex) and no prepared hero has cancelling ones (fix: node zero-normals.mjs --fix)" + (zeroBad.Count > 0 ? " — not: " + string.Join(", ", zeroBad.Take(8)) : ""));
        // Stored normals: the check above rebuilds them from the faces, so it passed Gloam with twelve zero normals written by his
        // builder on the thin front edge of his teeth, and the real build flashed white there (run 53177867129).
        check(storedBad.Count == 0, "model pack: no prepared hero carries a zero normal on a drawn vertex" + (storedBad.Count > 0 ? " — not: " + string.Join(", ", storedBad.Take(8)) : ""));
        if (trimmed.Count > 0) check(trimmedOk == trimmed.Count, $"model pack: {trimmedOk} of {trimmed.Count} band-trimmed heroes ship only source vertices (positions and weights kept), {trimBefore} -> {trimAfter} triangles");
        check(welded >= 30 && weldAfter * 10 < weldBefore * 4, $"model pack: {welded} image-to-3D heroes ship welded with smooth normals, {weldBefore} -> {weldAfter} vertices ({100.0 * weldAfter / Math.Max(1, weldBefore):0}%), every triangle corner keeping its position and weights");
        check(worstPos < 1.0 / 16384 && worstW <= 2.0 / 256 + 1e-6, $"model pack: snapping moves vertices at most {worstPos * 16384:0.00}/16384 of the model and weights at most {worstW * 256:0.00}/256");

        // What ships: each .glbz no larger than its content gzipped plain (prepare-models picked the smaller form).
        {
            int bigger = 0, seen = 0;
            foreach (var z in Directory.GetFiles(hdOut, "*_HD.glbz").OrderBy(f => f).Where((f, i) => i % 8 == 0))
            {
                var zb = File.ReadAllBytes(z); var plain = ModelPack.Open(zb); seen++;
                if (zb.Length > Gz(plain) * 1.02) bigger++; // .NET's and zlib's level 9 differ by a little
            }
            check(seen > 0 && bigger == 0, $"model pack: each shipped .glbz is the smaller of packed and plain ({seen} sampled, {bigger} larger than plain gzip)");
        }

        // The tighter packing (Core/MeshCodec.cs, Tools~/models/mesh-codec.mjs): used for nearly every hero, well under gzip, and a
        // damaged or cut file is an error, never a garbled model. That each one opens to the exact GLB is its CRC-32 (checked in Open).
        {
            var hd = Directory.GetFiles(hdOut, "*_HD.glbz").OrderBy(f => f).ToList(); var lods = Directory.GetFiles(hdOut, "*.sbl").OrderBy(f => f).ToList();
            int mesh = hd.Count(f => MeshCodec.IsPacked(File.ReadAllBytes(f))), lod = lods.Count(f => MeshCodec.IsPacked(File.ReadAllBytes(f)));
            check(mesh * 20 >= hd.Count * 19 && lod == lods.Count, $"mesh codec: {mesh} of {hd.Count} hero models and {lod} of {lods.Count} LOD files ship in the tighter packing");
            long now = 0, gz = 0; int caught = 0, tried = 0; double ms = 0, worst = 0; string slow = "";
            foreach (var f in hd.Where((f, i) => i % 8 == 0).Concat(lods.Where((f, i) => i % 40 == 0)).Concat(Directory.GetFiles(hdOut, "*_CU.glbz")))
            {
                var b = File.ReadAllBytes(f); if (!MeshCodec.IsPacked(b)) continue;
                var sw = System.Diagnostics.Stopwatch.StartNew(); var plain = ModelPack.Open(b); double t = sw.Elapsed.TotalMilliseconds; ms += t; if (t > worst) { worst = t; slow = Path.GetFileName(f); }
                now += b.Length; gz += Math.Min(Gz(plain), Gz(ModelPack.Pack(plain)));
                var flipped = (byte[])b.Clone(); flipped[b.Length - b.Length / 5] ^= 0x10;
                foreach (var bad2 in new[] { flipped, b.Take(b.Length * 2 / 3).ToArray(), b.Take(40).ToArray() }) { tried++; try { ModelPack.Open(bad2); } catch (FormatException) { caught++; } }
            }
            check(now * 100 < gz * 75, $"mesh codec: the sampled files are {100.0 * now / Math.Max(1, gz):0}% of their gzip form (unpacked in {ms:0} ms here, slowest {slow} {worst:0} ms)");
            check(tried > 0 && caught == tried, $"mesh codec: every damaged or cut file is refused ({caught} of {tried})");
        }

        long models = Directory.GetFiles(sa, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")).Sum(f => new FileInfo(f).Length);
        // the image-to-3D scenery landmarks came after build 169 (Resources/Scenery/Landmarks, counted raw: Unity compresses Resources)
        string lmDir = Path.Combine(root, "Assets", "Resources", "Scenery", "Landmarks");
        long landmarks = Directory.Exists(lmDir) ? Directory.GetFiles(lmDir, "*.bytes").Sum(f => new FileInfo(f).Length) : 0;
        long audio = AudioSize.Estimate(Path.Combine(root, "Assets", "Resources", "Audio"));
        // the battlefield surfaces came after that build too: as Android gets them (SurfaceImportRules: ASTC 6x6, at most 1024, with
        // mips), counted raw, because ASTC hardly deflates
        long surfaces = SurfaceBytes(Path.Combine(root, "Assets", "Resources", "Surfaces"));
        check(AstcBytes(1024, 1024, 6) == 626_288 && AstcBytes(6, 6, 6) == 48, "apk budget: the ASTC size sum is right for a full mip chain");
        long estimate = models + ApkBaselineNoAudio + audio + landmarks + surfaces;
        long Sum(string ext) => Directory.GetFiles(sa, "*" + ext, SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        string parts = $"glbz {Sum(".glbz") / 1e6:0.0}, KTX2 {Sum(".ktx2") / 1e6:0.0}, LOD1 {Sum(".sbl") / 1e6:0.0} MB";
        check(estimate <= ApkBudget, $"apk budget: estimated APK {estimate / 1e6:0.0} MB (StreamingAssets/Models {models / 1e6:0.0} MB as shipped: {parts}; + {ApkBaselineNoAudio / 1e6:0.0} MB measured rest + audio {audio / 1e6:0.00} MB (lengths x import quality) + landmarks {landmarks / 1e6:0.0} MB + battlefield surfaces {surfaces / 1e6:0.0} MB) within {ApkBudget / 1e6:0} MB");
        if (estimate > ApkWarn)
            Console.WriteLine($"WARN apk budget: estimated APK {estimate / 1e6:0.0} MB is over the {ApkWarn / 1e6:0} MB warning line ({(ApkBudget - estimate) / 1e6:0.0} MB left under the gate, about {(ApkBudget - estimate) / 800_000} more heroes at ~0.8 MB each). Owner decision pending: Play Asset Delivery (ROADMAP).");
    }

    // A texture in ASTC with square blocks: 16 bytes a block, every mip down to 1 x 1.
    static long AstcBytes(int w, int h, int block)
    {
        long sum = 0;
        for (; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2)) { sum += 16L * ((w + block - 1) / block) * ((h + block - 1) / block); if (w == 1 && h == 1) return sum; }
    }

    static long SurfaceBytes(string dir)
    {
        if (!Directory.Exists(dir)) return 0;
        long sum = 0;
        foreach (var f in Directory.GetFiles(dir, "*.png"))
        {
            var b = new byte[24]; using (var s = File.OpenRead(f)) s.ReadExactly(b, 0, 24);
            int w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19], h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
            while (Math.Max(w, h) > 1024) { w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); }
            sum += AstcBytes(w, h, 6);
        }
        return sum;
    }

    static string FindUp(string child)
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, child)) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }

    static long Gz(byte[] b)
    {
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, true)) gz.Write(b, 0, b.Length);
        return ms.Length;
    }

    // POSITION and WEIGHTS_0 of the first primitive as floats, and its indices.
    static HashSet<string> BandTrimmed(string root)
    {
        var f = root == null ? null : Path.Combine(root, "Tools~", "models", "rarity_bands.json");
        if (f == null || !File.Exists(f)) return new HashSet<string>();
        using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllText(f));
        return d.RootElement.TryGetProperty("decimate", out var a) ? new HashSet<string>(a.EnumerateArray().Select(e => e.GetString())) : new HashSet<string>();
    }

    // Every vertex of (pos, w) matches a vertex of (p0, w0): position within the snap step, weights within 2/256.
    // A grid of the source positions (cells of 4 snap steps) keeps it linear.
    static bool SubsetOf(float[] pos, float[] w, float[] p0, float[] w0, float ext, ref double worstPos, ref double worstW)
    {
        double tol = ext / 16384.0 * 1.01, cell = ext / 4096.0;
        var grid = new Dictionary<(long, long, long), List<int>>();
        (long, long, long) Key(float[] a, int v, int dx = 0, int dy = 0, int dz = 0) => ((long)Math.Floor(a[v * 3] / cell) + dx, (long)Math.Floor(a[v * 3 + 1] / cell) + dy, (long)Math.Floor(a[v * 3 + 2] / cell) + dz);
        for (int v = 0; v < p0.Length / 3; v++) { var k = Key(p0, v); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(v); }
        for (int v = 0; v < pos.Length / 3; v++)
        {
            double bestP = double.MaxValue, bestW = 0; // the closest source vertex with matching weights (seam twins share a position)
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++)
                if (grid.TryGetValue(Key(pos, v, dx, dy, dz), out var l))
                    foreach (int s in l)
                    {
                        double dp = 0, dw = 0;
                        for (int k = 0; k < 3; k++) dp = Math.Max(dp, Math.Abs(pos[v * 3 + k] - p0[s * 3 + k]));
                        if (dp > tol || dp >= bestP) continue;
                        for (int k = 0; k < 4; k++) dw = Math.Max(dw, Math.Abs(w[v * 4 + k] - w0[s * 4 + k]));
                        if (dw > 2.0 / 256 + 1e-6) continue;
                        bestP = dp; bestW = dw;
                    }
            if (bestP == double.MaxValue) return false;
            worstPos = Math.Max(worstPos, bestP / ext); worstW = Math.Max(worstW, bestW);
        }
        return true;
    }

    // zero-normals.mjs scan, same thresholds: referenced vertices only on zero-area triangles, and vertices whose unit face
    // normals sum to under 1e-3 per face
    static (int degenerate, int cancelling) ZeroNormals(float[] pos, int[] idx)
    {
        int nv = pos.Length / 3; var s = new double[nv * 3]; var cnt = new int[nv]; var live = new int[nv];
        for (int f = 0; f + 2 < idx.Length; f += 3)
        {
            int a = idx[f] * 3, b = idx[f + 1] * 3, c = idx[f + 2] * 3;
            double ux = pos[b] - pos[a], uy = pos[b + 1] - pos[a + 1], uz = pos[b + 2] - pos[a + 2], vx = pos[c] - pos[a], vy = pos[c + 1] - pos[a + 1], vz = pos[c + 2] - pos[a + 2];
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx, l = Math.Sqrt(x * x + y * y + z * z);
            for (int k = 0; k < 3; k++)
            {
                int v = idx[f + k]; cnt[v]++;
                if (l >= 1e-12) { live[v]++; s[3 * v] += x / l; s[3 * v + 1] += y / l; s[3 * v + 2] += z / l; }
            }
        }
        int deg = 0, can = 0;
        for (int v = 0; v < nv; v++)
        {
            if (cnt[v] == 0) continue;
            if (live[v] == 0) { deg++; continue; }
            if (Math.Sqrt(s[3 * v] * s[3 * v] + s[3 * v + 1] * s[3 * v + 1] + s[3 * v + 2] * s[3 * v + 2]) / live[v] < 1e-3) can++;
        }
        return (deg, can);
    }

    // drawn vertices whose stored NORMAL is shorter than half a unit (float, or normalized short or byte)
    static int StoredZeroNormals(byte[] glb)
    {
        int jsonLen = BitConverter.ToInt32(glb, 12), bin = 20 + jsonLen + 8;
        using var doc = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, jsonLen));
        var r = doc.RootElement;
        if (!r.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes").TryGetProperty("NORMAL", out var ni)) return 0;
        var a = r.GetProperty("accessors")[ni.GetInt32()]; var v = r.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
        int t = a.GetProperty("componentType").GetInt32(), size = t == 5126 ? 4 : t == 5122 ? 2 : 1;
        int stride = v.TryGetProperty("byteStride", out var st) ? st.GetInt32() : 3 * size;
        int off = bin + (v.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
        double At(int i, int k) { int o = off + i * stride + k * size; return size == 4 ? BitConverter.ToSingle(glb, o) : size == 2 ? BitConverter.ToInt16(glb, o) / 32767.0 : (sbyte)glb[o] / 127.0; }
        int bad = 0;
        foreach (int i in Attributes(glb).idx.Distinct()) { double x = At(i, 0), y = At(i, 1), z = At(i, 2); if (!(x * x + y * y + z * z > 0.25)) bad++; }
        return bad;
    }

    static (float[] pos, float[] w, int[] idx) Attributes(byte[] glb)
    {
        int jsonLen = BitConverter.ToInt32(glb, 12), bin = 20 + jsonLen + 8;
        using var doc = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, jsonLen));
        var r = doc.RootElement; var accs = r.GetProperty("accessors"); var views = r.GetProperty("bufferViews");
        var attrs = r.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes");
        float[] Read(string name, int comps)
        {
            if (!attrs.TryGetProperty(name, out var ai)) return new float[0];
            var a = accs[ai.GetInt32()]; var v = views[a.GetProperty("bufferView").GetInt32()];
            int count = a.GetProperty("count").GetInt32();
            int stride = v.TryGetProperty("byteStride", out var st) ? st.GetInt32() : comps * 4;
            int off = bin + (v.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
            var outp = new float[count * comps];
            for (int i = 0; i < count; i++) for (int k = 0; k < comps; k++) outp[i * comps + k] = BitConverter.ToSingle(glb, off + i * stride + k * 4);
            return outp;
        }
        int[] Indices()
        {
            var prim = r.GetProperty("meshes")[0].GetProperty("primitives")[0];
            if (!prim.TryGetProperty("indices", out var ii)) return new int[0];
            var a = accs[ii.GetInt32()]; var v = views[a.GetProperty("bufferView").GetInt32()];
            int count = a.GetProperty("count").GetInt32(), t = a.GetProperty("componentType").GetInt32(), size = t == 5125 ? 4 : t == 5123 ? 2 : 1;
            int off = bin + (v.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
            var o = new int[count];
            for (int i = 0; i < count; i++) o[i] = size == 4 ? (int)BitConverter.ToUInt32(glb, off + i * 4) : size == 2 ? BitConverter.ToUInt16(glb, off + i * 2) : glb[off + i];
            return o;
        }
        return (Read("POSITION", 3), Read("WEIGHTS_0", 4), Indices());
    }

    // A small valid GLB: 40 vertices interleaved (position + weights, stride 28), 60 uint16 indices.
    static byte[] MakeGlb(out int vertices)
    {
        vertices = 40;
        var bin = new MemoryStream(); var bw = new BinaryWriter(bin);
        for (int i = 0; i < vertices; i++) { bw.Write(i * 0.01f); bw.Write(1f); bw.Write(-i * 0.02f); bw.Write(0.75f); bw.Write(0.25f); bw.Write(0f); bw.Write(0f); }
        for (int i = 0; i < 60; i++) bw.Write((ushort)(i % vertices));
        while (bin.Length % 4 != 0) bw.Write((byte)0);
        var binBytes = bin.ToArray();
        string json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binBytes.Length + "}]," +
            "\"bufferViews\":[{\"buffer\":0,\"byteOffset\":0,\"byteLength\":" + vertices * 28 + ",\"byteStride\":28},{\"buffer\":0,\"byteOffset\":" + vertices * 28 + ",\"byteLength\":120}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":40,\"type\":\"VEC3\"},{\"bufferView\":0,\"byteOffset\":12,\"componentType\":5126,\"count\":40,\"type\":\"VEC4\"},{\"bufferView\":1,\"componentType\":5123,\"count\":60,\"type\":\"SCALAR\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0,\"WEIGHTS_0\":1},\"indices\":2}]}]}";
        while (json.Length % 4 != 0) json += " ";
        var jb = Encoding.UTF8.GetBytes(json);
        var outp = new MemoryStream(); var w = new BinaryWriter(outp);
        w.Write(0x46546C67); w.Write(2); w.Write(12 + 8 + jb.Length + 8 + binBytes.Length);
        w.Write(jb.Length); w.Write(0x4E4F534A); w.Write(jb);
        w.Write(binBytes.Length); w.Write(0x004E4942); w.Write(binBytes);
        return outp.ToArray();
    }
}
