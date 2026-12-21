// Soft face shadow (SigilCharacterPainted _SoftShadeRect/_SoftShade, HeroModels.SoftShadeOf, L493): inside one UV rect of a hero's
// texture the shadow term becomes lerp(atten, 1, _SoftShade). Bastian's face shaded itself in dark streaks under a high sun.
//   1. at the shader defaults (rect (2,2,2,2) off the texture, share 0) atten is bit for bit what it was, for any uv and any shadow,
//      so every hero without a SoftShadeOf row shades as before; a share of 0 inside a rect, or a rect missed, does too;
//   2. a row softens the shadow and does not remove it, and only in its rect (Bastian's is the sample): v is tested as 1 - uv.y, never mirrored;
//   3. the shader, its defaults and the HeroModels row are what this replays (text pins);
//   4. in every listed model the rect holds only the head and neck, and no triangle crosses its edge;
//   5. every listed model carries the vertex colour whose alpha fades the lift at the rect's rim (soft_fade.py), and where it fades
//      the rim is 0 and the middle of the face 1.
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

    // Another hero needs a yes, a row here and a rect of its own (claude/bastian-clips carries five more).
    static readonly (string id, string lit, float[] r, int least)[] Rows =
    {
        ("morwenna", "0.7988f, 0.75f, 1f, 1f", new[] { 0.7988f, 0.75f, 1f, 1f }, 380),
        ("faelan", "0f, 0f, 1f, 1f", new[] { 0f, 0f, 1f, 1f }, 380),   // his face lies in scraps all over the texture: the whole of it, and the alpha alone marks the face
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
            var (uv, idx, head, fade) = Read(File.ReadAllBytes(glb));
            int nv = uv.Length / 2, nIn = 0, other = 0, cross = 0; var inside = new bool[nv];
            bool whole = r[0] == 0f && r[1] == 0f && r[2] == 1f && r[3] == 1f;
            if (whole)
            {
                int lit = 0, off2 = 0, none = 0;
                for (int i = 0; fade != null && i < nv; i++) { if (fade[i] == 0f) none++; else { lit++; if (head[i] < 0.05f) off2++; } }
                check(fade != null && lit >= least && off2 == 0 && none > nv / 2, $"soft shade: {id}'s rect is the whole texture, and the vertex alpha lifts the shadow on the head and neck only ({lit} vertices, {off2} of them elsewhere, {none} of {nv} at 0)");
                continue;
            }
            for (int i = 0; i < nv; i++)
            {
                inside[i] = uv[i * 2] >= r[0] && uv[i * 2] <= r[2] && uv[i * 2 + 1] >= r[1] && uv[i * 2 + 1] <= r[3];
                if (inside[i]) { nIn++; if (head[i] < 0.05f) other++; }
            }
            for (int t = 0; t < idx.Length; t += 3) { int c = (inside[idx[t]] ? 1 : 0) + (inside[idx[t + 1]] ? 1 : 0) + (inside[idx[t + 2]] ? 1 : 0); if (c == 1 || c == 2) cross++; }
            check(nIn >= least && other <= 20 && cross == 0, $"soft shade: {id}'s rect holds only the head and neck ({nIn} vertices, {other} of them not on the head or neck bone) and no triangle crosses its edge ({cross})");
            bool fades = id != "bastian" && id != "ysolde"; int zero = fade == null ? 0 : Enumerable.Range(0, nv).Count(i => inside[i] && fade[i] == 0f), full = fade == null ? 0 : Enumerable.Range(0, nv).Count(i => inside[i] && fade[i] == 1f);
            check(fade != null && Enumerable.Range(0, nv).All(i => inside[i] || fade[i] == 1f) && (fades ? zero >= 50 && full >= 100 : full == nIn),
                $"soft shade: {id}'s model {(fades ? "fades the lift out at the rim" : "keeps the full lift up to the rim")} ({zero} points at 0, {full} at 1 of {nIn})");
        }
    }

    static string Root()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Assets", "Sigilbound", "Client")) && Directory.Exists(Path.Combine(dir, "Tools~"))) return dir;
        return null;
    }

    // UV0, indices and each vertex's weight on the head and neck bones, from the source GLB
    static (float[] uv, int[] idx, float[] head, float[] fade) Read(byte[] b)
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
        float[] fade = null;
        if (at.TryGetProperty("COLOR_0", out var ca)) { var K = Acc(ca.GetInt32(), 4); fade = new float[K.count]; for (int i = 0; i < K.count; i++) fade[i] = Num(K.type, K.off + i * K.stride + 3 * Size(K.type)); }
        return (uv, idx, head, fade);
    }
}
