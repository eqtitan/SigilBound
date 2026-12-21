// Soft face shadow (SigilCharacterPainted _SoftShadeRect/_SoftShade, HeroModels.SoftShadeOf, L493): inside one UV rect of a hero's
// texture the shadow term becomes lerp(atten, 1, _SoftShade). Bastian's face shaded itself in dark streaks under a high sun.
//   1. at the shader defaults (rect (2,2,2,2) off the texture, share 0) atten is bit for bit what it was, for any uv and any shadow,
//      so every hero without a SoftShadeOf row shades as before; a share of 0 inside a rect, or a rect missed, does too;
//   2. Bastian's row softens the shadow and does not remove it, and only in his rect: v is tested as 1 - uv.y, never mirrored;
//   3. the shader, its defaults and the HeroModels row are what this replays (text pins);
//   5. the second rect (_SoftShadeRect2/_SoftShade2, HeroModels.SoftShade2Of) is the same test with its own share: off by default bit for
//      bit, Ysabeau's sails take no cast shadow, and in her model the rect holds her sails' vertices and nothing else;
//   4. in his model the rect holds only head and neck skin, and no triangle crosses its edge.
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

    public static void Run(Action<bool, string> check)
    {
        float[] off = { 2f, 2f, 2f, 2f }, bas = { 0f, 0.755f, 0.165f, 0.97f }; const float lift = 0.7f;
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
        float dark = Soft(0.1f, 1f - 0.8f, 0f, bas, lift);
        check(Math.Abs(dark - lift) < 1e-6f && dark < 0.8f && Soft(0.1f, 1f - 0.8f, 1f, bas, lift) == 1f && Soft(0.1f, 0.8f, 0f, bas, lift) == 0f,
            $"soft shade: Ysabeau's rect lifts full shadow to {dark:0.00} of the light (still shade), and the mirrored place keeps its full shadow");

        string root = Root();
        if (root == null) { check(true, "soft shade: client sources not found here (skipped)"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader"));
        check(sh.Contains("_SoftShadeRect (\"Soft shadow UV rect (glTF u0 v0 u1 v1)\", Vector) = (2, 2, 2, 2)") && sh.Contains("_SoftShade (\"Soft shadow share lifted\", Range(0, 1)) = 0")
              && sh.Contains("float4 _SoftShadeRect; float _SoftShade;")
              && sh.Contains("float inSoft = step(_SoftShadeRect.x, i.uv.x) * step(i.uv.x, _SoftShadeRect.z) * step(_SoftShadeRect.y, 1.0 - i.uv.y) * step(1.0 - i.uv.y, _SoftShadeRect.w);")
              && sh.Contains("atten = lerp(atten, 1.0, _SoftShade * inSoft);") && Regex.Matches(sh, @"\binSoft\b").Count == 2,
            "soft shade: the painted shader declares the rect off the texture and share 0, and uses them on the shadow term alone");
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        var row = Regex.Match(models, @"SoftShadeOf = new Dictionary<string, \(Vector4, float\)> \{(.*?)\};");
        var ids = row.Success ? Regex.Matches(row.Groups[1].Value, "\\[\"(\\w+)\"\\]").Cast<Match>().Select(m => m.Groups[1].Value).ToList() : null;
        check(ids != null && ids.Count == 1 && ids[0] == "ysabeau" && row.Groups[1].Value.Contains("(new Vector4(0f, 0.755f, 0.165f, 0.97f), 0.7f)")
              && models.Contains("SoftShadeOf.TryGetValue(id, out var soft) && mat.HasProperty(\"_SoftShadeRect\")) { mat.SetVector(\"_SoftShadeRect\", soft.rect); mat.SetFloat(\"_SoftShade\", soft.lift); }"),
            $"soft shade: HeroModels.SoftShadeOf holds only ysabeau with the replayed rect and share (rows: {(ids == null ? "not found" : string.Join(", ", ids))})");
        // textures are stored bottom row first, so the shader's v runs up and the rect's v is 1 - uv.y
        string ktx = Path.Combine(root, "Tools~", "models", "ktx-worker.mjs");
        if (File.Exists(ktx)) check(File.ReadAllText(ktx).Contains("isYFlip: true"), "soft shade: hero textures are stored bottom row first, which the rect's 1 - uv.y relies on");

        string glb = Path.Combine(root, "Tools~", "models", "heroes_hd", "SB_Hero_ysabeau_HD.glb");
        if (!File.Exists(glb)) { check(true, "soft shade: Ysabeau's source model not found here (skipped)"); return; }
        var (uv, idx, head) = Read(File.ReadAllBytes(glb));
        int nv = uv.Length / 2, nIn = 0, other = 0, cross = 0; var inside = new bool[nv];
        for (int i = 0; i < nv; i++)
        {
            inside[i] = uv[i * 2] >= bas[0] && uv[i * 2] <= bas[2] && uv[i * 2 + 1] >= bas[1] && uv[i * 2 + 1] <= bas[3];
            if (inside[i]) { nIn++; if (head[i] < 0.05f) other++; }
        }
        for (int t = 0; t < idx.Length; t += 3) { int c = (inside[idx[t]] ? 1 : 0) + (inside[idx[t + 1]] ? 1 : 0) + (inside[idx[t + 2]] ? 1 : 0); if (c == 1 || c == 2) cross++; }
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
        var wing = Wing(File.ReadAllBytes(glb)); int sIn = 0, bodyIn = 0, rodIn = 0, cross2 = 0; var in2 = new bool[nv];
        for (int i = 0; i < nv; i++)
        {
            in2[i] = uv[i * 2] >= sail[0] && uv[i * 2] <= sail[2] && uv[i * 2 + 1] >= sail[1] && uv[i * 2 + 1] <= sail[3];
            if (in2[i]) { if (wing[i]) sIn++; else bodyIn++; } else if (wing[i]) rodIn++;
        }
        for (int t = 0; t < idx.Length; t += 3) { int c = (in2[idx[t]] ? 1 : 0) + (in2[idx[t + 1]] ? 1 : 0) + (in2[idx[t + 2]] ? 1 : 0); if (c == 1 || c == 2) cross2++; }
        check(sIn == 88 && rodIn == 264 && bodyIn == 0 && cross2 == 0, $"soft shade: Ysabeau's sail rect holds her sails ({sIn} vertices), no body vertex ({bodyIn}) and no triangle crosses its edge ({cross2}); her {rodIn} rib vertices lie outside and keep their shadow");
        check(nIn >= 700 && other <= 20 && cross == 0, $"soft shade: Ysabeau's rect holds her face skin ({nIn} vertices, {other} of them not on the head or neck bone) and no triangle crosses its edge ({cross})");
    }

    static string Root()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Assets", "Sigilbound", "Client")) && Directory.Exists(Path.Combine(dir, "Tools~"))) return dir;
        return null;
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

    // UV0, indices and each vertex's weight on the head and neck bones, from the source GLB
    static (float[] uv, int[] idx, float[] head) Read(byte[] b)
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
        return (uv, idx, head);
    }
}
