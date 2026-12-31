// Soft face shadow (SigilCharacterPainted _SoftShadeRect/_SoftShade, HeroModels.SoftShadeOf, L493): inside one UV rect of a hero's
// texture the shadow term becomes lerp(atten, 1, _SoftShade). Bastian's face shaded itself in dark streaks under a high sun.
//   1. at the shader defaults (rect (2,2,2,2) off the texture, share 0) atten is bit for bit what it was, for any uv and any shadow,
//      so every hero without a SoftShadeOf row shades as before; a share of 0 inside a rect, or a rect missed, does too;
//   2. a row softens the shadow and does not remove it, and only in its rect (Bastian's is the sample): v is tested as 1 - uv.y, never mirrored;
//   3. the shader, its defaults and the HeroModels row are what this replays (text pins);
//   4. in every listed model the rect holds only the head and neck, and no triangle crosses its edge;
//   5. every listed model carries the vertex colour whose alpha fades the lift at the rect's rim (soft_fade.py), and where it fades
//      the rim is 0 and the middle of the face 1. Ysabeau's is white throughout (soft_fade.py radius 0): full lift;
//   6. the second rect (_SoftShadeRect2/_SoftShade2, HeroModels.SoftShade2Of) is the same test with its own share: off by default bit
//      for bit, Ysabeau's sails take no cast shadow, and in her model the rect holds her sails' vertices and nothing else.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class SoftShadeTests
{
    static float Step(float a, float x) => x >= a ? 1f : 0f;
    static float Lerp(float a, float b, float t) => a + (b - a) * t;
    // the shader's line, term for term; u, v as the shader gets them (v runs up)
    static float Soft(float u, float v, float atten, float[] r, float lift)
        => Lerp(atten, 1f, lift * (Step(r[0], u) * Step(u, r[2]) * Step(r[1], 1f - v) * Step(1f - v, r[3])));

    // Another hero needs a yes, a row here and a rect of its own (Dorian: owner GO 2026-12-21; Ambrose, Ysolde and Bastian: owner GO 2026-12-22).
    static readonly (string id, string lit, float[] r, int least)[] Rows =
    {
        ("morwenna", "0.7988f, 0.75f, 1f, 1f", new[] { 0.7988f, 0.75f, 1f, 1f }, 380),
        ("ysabeau", "0f, 0.755f, 0.165f, 0.97f", new[] { 0f, 0.755f, 0.165f, 0.97f }, 700),
        ("dorian", "0.667f, 0.502f, 1f, 1f", new[] { 0.667f, 0.502f, 1f, 1f }, 350),
        ("ambrose", "0f, 0.802f, 0.7f, 1f", new[] { 0f, 0.802f, 0.7f, 1f }, 400),
        ("ysolde", "0.67f, 0f, 1f, 1f", new[] { 0.67f, 0f, 1f, 1f }, 1000),
        ("bastian", "0f, 0.57f, 1f, 1f", new[] { 0f, 0.57f, 1f, 1f }, 1000),
        ("ansel", "0.667f, 0.51f, 1f, 1f", new[] { 0.667f, 0.51f, 1f, 1f }, 380),
    };

    public static void Run(Action<bool, string> check)
    {
        float[] off = { 2f, 2f, 2f, 2f }, bas = { 0f, 0.57f, 1f, 1f }; const float lift = 0.7f;
        int n = 0, bad = 0;
        for (int iu = 0; iu <= 128; iu++)
            for (int iv = 0; iv <= 128; iv++)
                for (int k = 0; k <= 20; k++)
                {
                    float a = k / 20f, u = iu / 128f, v = iv / 128f; int bits = BitConverter.SingleToInt32Bits(a); n++;
                    if (BitConverter.SingleToInt32Bits(Soft(u, v, a, off, 0f)) != bits) bad++;
                    if (BitConverter.SingleToInt32Bits(Soft(u, v, a, bas, 0f)) != bits) bad++;
                    if (1f - v < bas[1] && BitConverter.SingleToInt32Bits(Soft(u, v, a, bas, lift)) != bits) bad++;
                }
        check(bad == 0, $"soft shade: at the shader defaults the shadow is bit for bit as before ({n} samples, {bad} differ), so heroes without a SoftShadeOf row are unchanged");
        float dark = Soft(0.1f, 1f - 0.7f, 0f, bas, lift);
        check(Math.Abs(dark - lift) < 1e-6f && dark < 0.8f && Soft(0.1f, 1f - 0.7f, 1f, bas, lift) == 1f && Soft(0.1f, 0.7f, 0f, bas, lift) == 0f,
            $"soft shade: a rect lifts full shadow to {dark:0.00} of the light (still shade), and the mirrored place keeps its full shadow");

        string root = Root();
        if (root == null) { check(true, "soft shade: client sources not found here (skipped)"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader"));
        check(sh.Contains("_SoftShadeRect (\"Soft shadow UV rect (glTF u0 v0 u1 v1)\", Vector) = (2, 2, 2, 2)") && sh.Contains("_SoftShade (\"Soft shadow share lifted\", Range(0, 1)) = 0")
              && sh.Contains("float4 _SoftShadeRect; float _SoftShade;")
              && sh.Contains("float inSoft = step(_SoftShadeRect.x, i.uv.x) * step(i.uv.x, _SoftShadeRect.z) * step(_SoftShadeRect.y, 1.0 - i.uv.y) * step(1.0 - i.uv.y, _SoftShadeRect.w);")
              && sh.Contains("atten = lerp(atten, 1.0, _SoftShade * inSoft * i.color.a);") && Regex.Matches(sh, @"\binSoft\b").Count == 2,
            "soft shade: the painted shader declares the rect off the texture and share 0, and uses them on the shadow term alone");
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        // A model loaded for two bones a point and later drawn with four bursts into shards on the phone (L545), so nothing may change the count
        var bones = Directory.GetFiles(client, "*.cs", SearchOption.AllDirectories).SelectMany(f => Regex.Matches(Regex.Replace(File.ReadAllText(f), "//[^\n]*", ""), @"(skinWeights\s*=[^;]*|SkinWeights\.\w+|SkinQuality\.\w+|SetQualityLevel\s*\()").Cast<Match>().Select(m => m.Value)).Distinct().ToList();
        check(bones.Count == 1 && bones[0] == "skinWeights = SkinWeights.FourBones",
            $"skinning: four bones a point on every quality level, set in one place and never changed while the game runs (L545; found: {string.Join(" | ", bones)})");
        // Dark cloth (L487): 1 at the default, so no other hero changes; only marked cloth of the listed heroes keeps less of the two lifts
        check(sh.Contains("Range(0, 1)) = 1\n        // Soft face shadow, per hero".Replace("\n", sh.Contains("\r\n") ? "\r\n" : "\n")) && sh.Contains("            float _ClothLift;") && Regex.Matches(sh, @"float cloth = lerp\(_ClothLift, 1\.0, i\.color\.g\);").Count == 2
              && Regex.Matches(sh, @"cloth \* _SigilLift \* saturate").Count == 2 && sh.Contains("float darkness = cloth * (1.0 - smoothstep(kDarkLo, kDarkHi, lumG));")
              && models.Contains("ClothLiftOf = new Dictionary<string, float> { [\"ambrose\"] = 0.15f, [\"bastian\"] = 0.15f, [\"clemence\"] = 0.15f, [\"ysolde\"] = 0.15f, [\"ansel\"] = 0.15f, [\"augustin\"] = 0.35f };") && models.Contains("mat.SetFloat(\"_ClothLift\", clothLift);"),
            "dark cloth: only Ambrose, Bastian, Clemence, Ysolde, Ansel and Augustin (his cape) take less of the lift for dark paint, on marked cloth alone; share 1 for everyone else (L496)");
        check(sh.Contains("_CalmMark (\"Calm cloth from the mesh colour\", Range(0, 1)) = 0") && sh.Contains("inCalm = max(inCalm, _CalmMark * (1.0 - i.color.b));")
              && models.Contains("CalmMarkOf = new Dictionary<string, float> { [\"bastian\"] = 0.15f, [\"clemence\"] = 0.25f, [\"vorgrim\"] = 0f, [\"ansel\"] = 0.15f, [\"augustin\"] = 0.15f };") && models.Contains("mat.SetFloat(\"_CalmMark\", 1f); mat.SetFloat(\"_CalmEdge\", calmMark);"),
            "calm mark: only Bastian's and Augustin's marked capes, Clemence's marked hair and Vorgrim's marked leg and collar plates and Ansel's marked skirt keep less of the edge lights (L505); _CalmMark 0 leaves every other hero as before");
        foreach (var id in new[] { "ambrose", "bastian", "ysolde", "ansel" })
        {
            string glb = Path.Combine(root, "Tools~", "models", "heroes_hd", $"SB_Hero_{id}_HD.glb"); if (!File.Exists(glb)) { check(true, $"dark cloth: {id}'s source model not found here (skipped)"); continue; }
            var (_, _, head, _, green) = Read(File.ReadAllBytes(glb)); int marked = green.Count(g => g == 0f), skin = Enumerable.Range(0, green.Length).Count(i => green[i] < 0.5f && head[i] > 0.9f);
            check(marked >= 500 && marked < green.Length * 0.9 && skin < marked * 0.12, $"dark cloth: {id}'s model marks its cloth ({marked} of {green.Length} points; {skin} of them ride the head or neck: collar and cowl)");
        }
        var row = Regex.Match(models, @"SoftShadeOf = new Dictionary<string, \(Vector4, float\)> \{(.*?)\};");
        var ids = row.Success ? Regex.Matches(row.Groups[1].Value, "\\[\"(\\w+)\"\\]").Cast<Match>().Select(m => m.Groups[1].Value).ToList() : null;
        check(ids != null && ids.SequenceEqual(Rows.Select(x => x.id)) && Rows.All(x => row.Groups[1].Value.Contains($"[\"{x.id}\"] = (new Vector4({x.lit}), 0.7f)"))
              && models.Contains("SoftShadeOf.TryGetValue(id, out var soft) && mat.HasProperty(\"_SoftShadeRect\")) { mat.SetVector(\"_SoftShadeRect\", soft.rect); mat.SetFloat(\"_SoftShade\", soft.lift); }"),
            $"soft shade: HeroModels.SoftShadeOf holds only the approved heroes, each with the tested rect and share 0.7 (rows: {(ids == null ? "not found" : string.Join(", ", ids))})");
        // textures are stored bottom row first, so the shader's v runs up and the rect's v is 1 - uv.y
        string ktx = Path.Combine(root, "Tools~", "models", "ktx-worker.mjs");
        if (File.Exists(ktx)) check(File.ReadAllText(ktx).Contains("isYFlip: true"), "soft shade: hero textures are stored bottom row first, which the rect's 1 - uv.y relies on");

        foreach (var (id, _, r, least) in Rows)
        {
            string glb = Path.Combine(root, "Tools~", "models", "heroes_hd", $"SB_Hero_{id}_HD.glb");
            if (!File.Exists(glb)) { check(true, $"soft shade: {id}'s source model not found here (skipped)"); continue; }
            var (uv, idx, head, fade, _) = Read(File.ReadAllBytes(glb));
            int nv = uv.Length / 2, nIn = 0, other = 0, cross = 0; var inside = new bool[nv];
            for (int i = 0; i < nv; i++)
            {
                inside[i] = uv[i * 2] >= r[0] && uv[i * 2] <= r[2] && uv[i * 2 + 1] >= r[1] && uv[i * 2 + 1] <= r[3];
                if (inside[i]) { nIn++; if (head[i] < 0.05f) other++; }
            }
            for (int t = 0; t < idx.Length; t += 3) { int c = (inside[idx[t]] ? 1 : 0) + (inside[idx[t + 1]] ? 1 : 0) + (inside[idx[t + 2]] ? 1 : 0); if (c == 1 || c == 2) cross++; }
            check(nIn >= least && other <= 20 && cross == 0, $"soft shade: {id}'s rect holds only the head and neck ({nIn} vertices, {other} of them not on the head or neck bone) and no triangle crosses its edge ({cross})");
            if (id == "ysabeau") Sails(check, sh, models, uv, idx, File.ReadAllBytes(glb));
            bool fades = id != "bastian" && id != "ysolde" && id != "ysabeau"; int zero = fade == null ? 0 : Enumerable.Range(0, nv).Count(i => inside[i] && fade[i] == 0f), full = fade == null ? 0 : Enumerable.Range(0, nv).Count(i => inside[i] && fade[i] == 1f);
            check(fade != null && Enumerable.Range(0, nv).All(i => inside[i] || fade[i] == 1f) && (fades ? zero >= 50 && full >= 100 : full == nIn),
                $"soft shade: {id}'s model {(fades ? "fades the lift out at the rim" : "keeps the full lift up to the rim")} ({zero} points at 0, {full} at 1 of {nIn})");
        }
    }

    static void Sails(Action<bool, string> check, string sh, string models, float[] uv, int[] idx, byte[] glb)
    {
        float[] bas = { 0f, 0.755f, 0.165f, 0.97f }, off = { 2f, 2f, 2f, 2f }; const float lift = 0.7f; int nv = uv.Length / 2;
        // the second rect: both rects applied in the shader's order
        float[] sail = { 0.2642f, 0.6401f, 0.3179f, 0.7407f }; int n2 = 0, bad2 = 0;
        for (int iu = 0; iu <= 128; iu++)
            for (int iv = 0; iv <= 128; iv++)
                for (int k = 0; k <= 20; k++)
                {
                    float a = k / 20f, u = iu / 128f, v = iv / 128f, one = Soft(u, v, a, bas, lift); n2++;
                    if (BitConverter.SingleToInt32Bits(Soft(u, v, one, off, 0f)) != BitConverter.SingleToInt32Bits(one)) bad2++;
                    if (BitConverter.SingleToInt32Bits(Soft(u, v, one, sail, 0f)) != BitConverter.SingleToInt32Bits(one)) bad2++;
                    bool inSail = u >= sail[0] && u <= sail[2] && 1f - v >= sail[1] && 1f - v <= sail[3];
                    if (!inSail && BitConverter.SingleToInt32Bits(Soft(u, v, one, sail, 1f)) != BitConverter.SingleToInt32Bits(one)) bad2++;
                    if (inSail && Soft(u, v, one, sail, 1f) != 1f) bad2++;
                }
        check(bad2 == 0, $"soft shade: the second rect at its defaults leaves the shadow bit for bit as the first rect left it, and Ysabeau's sail rect lifts all of it inside and none outside ({n2} samples, {bad2} differ)");
        check(sh.Contains("_SoftShadeRect2 (\"Soft shadow UV rect 2 (glTF u0 v0 u1 v1)\", Vector) = (2, 2, 2, 2)") && sh.Contains("_SoftShade2 (\"Soft shadow share lifted in rect 2\", Range(0, 1)) = 0")
              && sh.Contains("float4 _SoftShadeRect2; float _SoftShade2;") && Regex.Matches(sh, @"float4 _SoftShadeRect2;").Count == 1 && sh.IndexOf("float4 _SoftShadeRect2;") < sh.IndexOf("CBUFFER_END") && Regex.Matches(sh, "CBUFFER_START").Count == 1
              && sh.Contains("float inSoft2 = step(_SoftShadeRect2.x, i.uv.x) * step(i.uv.x, _SoftShadeRect2.z) * step(_SoftShadeRect2.y, 1.0 - i.uv.y) * step(1.0 - i.uv.y, _SoftShadeRect2.w);")
              && sh.Contains("atten = lerp(atten, 1.0, _SoftShade2 * inSoft2);") && Regex.Matches(sh, @"\binSoft2\b").Count == 2,
            "soft shade: the painted shader declares the second rect off the texture and share 0, once, in the one buffer every pass shares, and uses it on the shadow term alone");
        var row2 = Regex.Match(models, @"SoftShade2Of = new Dictionary<string, \(Vector4, float\)> \{(.*?)\};");
        var ids2 = row2.Success ? Regex.Matches(row2.Groups[1].Value, "\\[\"(\\w+)\"\\]").Cast<Match>().Select(m => m.Groups[1].Value).ToList() : null;
        check(ids2 != null && ids2.Count == 1 && ids2[0] == "ysabeau" && row2.Groups[1].Value.Contains("(new Vector4(0.2642f, 0.6401f, 0.3179f, 0.7407f), 1f)")
              && models.Contains("SoftShade2Of.TryGetValue(id, out var soft2) && mat.HasProperty(\"_SoftShadeRect2\")) { mat.SetVector(\"_SoftShadeRect2\", soft2.rect); mat.SetFloat(\"_SoftShade2\", soft2.lift); }"),
            $"soft shade: HeroModels.SoftShade2Of holds only ysabeau with the replayed sail rect and share 1 (rows: {(ids2 == null ? "not found" : string.Join(", ", ids2))})");
        var wing = Wing(glb); int sIn = 0, bodyIn = 0, rodIn = 0, cross2 = 0; var in2 = new bool[nv];
        for (int i = 0; i < nv; i++)
        {
            in2[i] = uv[i * 2] >= sail[0] && uv[i * 2] <= sail[2] && uv[i * 2 + 1] >= sail[1] && uv[i * 2 + 1] <= sail[3];
            if (in2[i]) { if (wing[i]) sIn++; else bodyIn++; } else if (wing[i]) rodIn++;
        }
        for (int t = 0; t < idx.Length; t += 3) { int c = (in2[idx[t]] ? 1 : 0) + (in2[idx[t + 1]] ? 1 : 0) + (in2[idx[t + 2]] ? 1 : 0); if (c == 1 || c == 2) cross2++; }
        check(sIn == 88 && rodIn == 264 && bodyIn == 0 && cross2 == 0, $"soft shade: Ysabeau's sail rect holds her sails ({sIn} vertices), no body vertex ({bodyIn}) and no triangle crosses its edge ({cross2}); her {rodIn} rib vertices lie outside and keep their shadow");
    }

    // which vertices ride the wings' rib bones (sb_35..38, sb_70..73)
    static bool[] Wing(byte[] b)
    {
        int jl = BitConverter.ToInt32(b, 12), bin = 20 + jl + 8;
        var r = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, jl)).RootElement;
        var at = r.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes");
        static int Size(int t) => t == 5126 || t == 5125 ? 4 : t == 5123 || t == 5122 ? 2 : 1;
        (int off, int count, int stride, int type) Acc(int ai, int comps)
        {
            var a = r.GetProperty("accessors")[ai]; var bv = r.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()]; int type = a.GetProperty("componentType").GetInt32();
            int off = bin + (bv.TryGetProperty("byteOffset", out var o1) ? o1.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var o2) ? o2.GetInt32() : 0);
            return (off, a.GetProperty("count").GetInt32(), bv.TryGetProperty("byteStride", out var st) ? st.GetInt32() : comps * Size(type), type);
        }
        float Num(int t, int p) => t == 5126 ? BitConverter.ToSingle(b, p) : t == 5123 ? BitConverter.ToUInt16(b, p) / 65535f : b[p] / 255f;
        int Int(int t, int p) => t == 5125 ? (int)BitConverter.ToUInt32(b, p) : t == 5123 ? BitConverter.ToUInt16(b, p) : b[p];
        var J = Acc(at.GetProperty("JOINTS_0").GetInt32(), 4); var W = Acc(at.GetProperty("WEIGHTS_0").GetInt32(), 4);
        var joints = r.GetProperty("skins")[0].GetProperty("joints"); var nodes = r.GetProperty("nodes");
        var isRib = Enumerable.Range(0, joints.GetArrayLength()).Select(k => nodes[joints[k].GetInt32()].TryGetProperty("name", out var nm) && Regex.IsMatch(nm.GetString() ?? "", @"^sb_(3[5-8]|7[0-3])_")).ToArray();
        var wing = new bool[J.count];
        for (int i = 0; i < J.count; i++) for (int k = 0; k < 4; k++) if (isRib[Int(J.type, J.off + i * J.stride + k * Size(J.type))] && Num(W.type, W.off + i * W.stride + k * Size(W.type)) > 0f) wing[i] = true;
        return wing;
    }

    static string Root()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Assets", "Sigilbound", "Client")) && Directory.Exists(Path.Combine(dir, "Tools~"))) return dir;
        return null;
    }

    // UV0, indices and each vertex's weight on the head and neck bones, from the source GLB
    static (float[] uv, int[] idx, float[] head, float[] fade, float[] green) Read(byte[] b)
    {
        int jl = BitConverter.ToInt32(b, 12), bin = 20 + jl + 8;
        var r = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, jl)).RootElement;
        var prim = r.GetProperty("meshes")[0].GetProperty("primitives")[0]; var at = prim.GetProperty("attributes");
        static int Size(int t) => t == 5126 || t == 5125 ? 4 : t == 5123 || t == 5122 ? 2 : 1;
        (int off, int count, int stride, int type) Acc(int ai, int comps)
        {
            var a = r.GetProperty("accessors")[ai]; var bv = r.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()]; int type = a.GetProperty("componentType").GetInt32();
            int off = bin + (bv.TryGetProperty("byteOffset", out var o1) ? o1.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var o2) ? o2.GetInt32() : 0);
            return (off, a.GetProperty("count").GetInt32(), bv.TryGetProperty("byteStride", out var st) ? st.GetInt32() : comps * Size(type), type);
        }
        float Num(int t, int p) => t == 5126 ? BitConverter.ToSingle(b, p) : t == 5123 ? BitConverter.ToUInt16(b, p) / 65535f : b[p] / 255f;
        int Int(int t, int p) => t == 5125 ? (int)BitConverter.ToUInt32(b, p) : t == 5123 ? BitConverter.ToUInt16(b, p) : b[p];
        var U = Acc(at.GetProperty("TEXCOORD_0").GetInt32(), 2); var I = Acc(prim.GetProperty("indices").GetInt32(), 1);
        var J = Acc(at.GetProperty("JOINTS_0").GetInt32(), 4); var W = Acc(at.GetProperty("WEIGHTS_0").GetInt32(), 4);
        var uv = new float[U.count * 2]; var idx = new int[I.count]; var head = new float[J.count];
        for (int i = 0; i < U.count; i++) { uv[i * 2] = Num(U.type, U.off + i * U.stride); uv[i * 2 + 1] = Num(U.type, U.off + i * U.stride + Size(U.type)); }
        for (int i = 0; i < I.count; i++) idx[i] = Int(I.type, I.off + i * I.stride);
        var joints = r.GetProperty("skins")[0].GetProperty("joints"); var nodes = r.GetProperty("nodes");
        var isHead = Enumerable.Range(0, joints.GetArrayLength()).Select(k => nodes[joints[k].GetInt32()].TryGetProperty("name", out var nm) && nm.GetString() is "neck_01" or "Head").ToArray();
        for (int i = 0; i < J.count; i++) for (int k = 0; k < 4; k++) if (isHead[Int(J.type, J.off + i * J.stride + k * Size(J.type))]) head[i] += Num(W.type, W.off + i * W.stride + k * Size(W.type));
        float[] fade = null, green = null;
        if (at.TryGetProperty("COLOR_0", out var ca)) { var K = Acc(ca.GetInt32(), 4); fade = new float[K.count]; green = new float[K.count]; for (int i = 0; i < K.count; i++) { fade[i] = Num(K.type, K.off + i * K.stride + 3 * Size(K.type)); green[i] = Num(K.type, K.off + i * K.stride + Size(K.type)); } }
        return (uv, idx, head, fade, green);
    }
}
