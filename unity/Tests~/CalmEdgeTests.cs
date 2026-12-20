// Calm cloth (SigilCharacterPainted _CalmRect/_CalmEdge, HeroModels.CalmEdgeOf, L411): inside one UV rect of a hero's texture
// every edge term (sheen, element rim and its dark-paint boost, the black-paint rim, the studio kicker, the night rim, the key
// edge) is multiplied by calm = lerp(1, _CalmEdge, inRect * edgeOn). Leofric's dark cape caught the boosted rim as broad white
// bands from the side (build 50561319344). This replays calm in C# (HLSL step/lerp/smoothstep) and checks:
//   1. at the shader defaults (rect (2,2,2,2) off the texture, _CalmEdge 1) calm is exactly 1.0 everywhere, so every edge term
//      of every hero without a CalmEdgeOf row is bit-identical to before (x * 1.0 == x in IEEE floats);
//   2. Leofric's row calms only edge-on texels inside his cape's rect (at v or 1 - v), never facing cloth or other texels;
//   3. the shader, its defaults and the HeroModels row are what this replays (text pins);
//   4. in his model only the cape (and its collar rows) lies in the rect or its mirror, and no triangle crosses the rect's edge.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class CalmEdgeTests
{
    static float Saturate(float x) => Math.Max(0f, Math.Min(1f, x));
    static float Smoothstep(float a, float b, float x) { float t = Saturate((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    static float Step(float a, float x) => x >= a ? 1f : 0f;
    static float Lerp(float a, float b, float t) => a + (b - a) * t;
    // the shader's calm, term for term
    static float Calm(float u, float v, float nv0, float[] r, float keep)
    {
        float inCalm = Step(r[0], u) * Step(u, r[2]) * Math.Max(Step(r[1], v) * Step(v, r[3]), Step(r[1], 1f - v) * Step(1f - v, r[3]));
        return Lerp(1f, keep, inCalm * Smoothstep(0.2f, 0.6f, 1f - Saturate(nv0)));
    }

    public static void Run(Action<bool, string> check)
    {
        float[] off = { 2f, 2f, 2f, 2f };
        float[] leo = { 0.1875f, 0.42969f, 0.21094f, 0.45312f };
        // 1. defaults: exactly 1.0 for any uv, any facing
        int n = 0, bad = 0;
        for (int iu = 0; iu <= 256; iu++)
            for (int iv = 0; iv <= 256; iv++)
                for (int k = 0; k <= 20; k++)
                {
                    float c = Calm(iu / 256f, iv / 256f, k / 20f, off, 1f); n++;
                    if (BitConverter.SingleToInt32Bits(c) != BitConverter.SingleToInt32Bits(1f)) bad++;
                }
        // even inside a rect, a share of 1 keeps every term
        for (int k = 0; k <= 20; k++) if (Calm(0.2f, 0.44f, k / 20f, leo, 1f) != 1f) bad++;
        check(bad == 0, $"calm edge: at the shader defaults calm is exactly 1.0 ({n} samples, {bad} differ), so heroes without a CalmEdgeOf row keep every edge term bit for bit");

        // 2. Leofric: edge-on texels in the rect keep 0.15, at v and 1 - v; facing texels and texels outside keep all
        bool ok = Math.Abs(Calm(0.2f, 0.44f, 0.05f, leo, 0.15f) - 0.15f) < 1e-6f
               && Math.Abs(Calm(0.2f, 1f - 0.44f, 0.05f, leo, 0.15f) - 0.15f) < 1e-6f
               && Calm(0.2f, 0.44f, 0.85f, leo, 0.15f) == 1f         // facing (1 - n.v = 0.15 < 0.2): untouched, the colour stays
               && Calm(0.15f, 0.44f, 0.05f, leo, 0.15f) == 1f        // left of the rect
               && Calm(0.2f, 0.30f, 0.05f, leo, 0.15f) == 1f         // below it (and its mirror)
               && Calm(0.06f, 0.824f, 0.05f, leo, 0.15f) == 1f;      // the cape's old shared patch: other parts, untouched
        check(ok, "calm edge: Leofric's row keeps 0.15 of the edge light on edge-on texels of his cape's rect (at v and 1 - v) and nothing changes for facing cloth or outside it");

        // 3. text pins
        string root = Root();
        if (root == null) { check(true, "calm edge: client sources not found here (skipped)"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader"));
        int calmTerms = Regex.Matches(sh, @"\* calm\b").Count;
        check(sh.Contains("_CalmRect (\"Calm edge UV rect (u0 v0 u1 v1)\", Vector) = (2, 2, 2, 2)") && sh.Contains("_CalmEdge (\"Calm edge share kept\", Range(0, 1)) = 1")
              && sh.Contains("float4 _CalmRect; float _CalmEdge;")
              && sh.Contains("float inCalm = step(_CalmRect.x, cuv.x) * step(cuv.x, _CalmRect.z)")
              && sh.Contains("* max(step(_CalmRect.y, cuv.y) * step(cuv.y, _CalmRect.w), step(_CalmRect.y, 1.0 - cuv.y) * step(1.0 - cuv.y, _CalmRect.w));")
              && sh.Contains("float calm = lerp(1.0, _CalmEdge, inCalm * smoothstep(0.2, 0.6, 1.0 - saturate(dot(n0, v))));")
              && calmTerms == 6,
            $"calm edge: the painted shader declares _CalmRect (2,2,2,2) and _CalmEdge 1 and multiplies its 6 edge terms by calm ({calmTerms} found)");
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        var row = Regex.Match(models, @"CalmEdgeOf = new Dictionary<string, \(Vector4, float\)> \{(.*?)\};");
        var ids = row.Success ? Regex.Matches(row.Groups[1].Value, "\\[\"(\\w+)\"\\]").Cast<Match>().Select(m => m.Groups[1].Value).ToList() : null;
        check(ids != null && ids.Count == 1 && ids[0] == "leofric" && row.Groups[1].Value.Contains("new Vector4(0.1875f, 0.42969f, 0.21094f, 0.45312f), 0.15f")
              && models.Contains("CalmEdgeOf.TryGetValue(id, out var calm) && mat.HasProperty(\"_CalmRect\")) { mat.SetVector(\"_CalmRect\", calm.rect); mat.SetFloat(\"_CalmEdge\", calm.keep); }"),
            $"calm edge: HeroModels.CalmEdgeOf holds only leofric with the replayed rect and share (rows: {(ids == null ? "not found" : string.Join(", ", ids))})");

        // 4. the rect holds only the cape in Leofric's model
        string glbPath = Path.Combine(root, "Tools~", "models", "heroes_hd", "SB_Hero_leofric_HD.glb");
        if (!File.Exists(glbPath)) { check(true, "calm edge: Leofric's source model not found here (skipped)"); return; }
        var (uv, idx, chainShare) = Read(File.ReadAllBytes(glbPath));
        int nv = uv.Length / 2; var inside = new bool[nv]; int nIn = 0, offCape = 0;
        for (int i = 0; i < nv; i++)
        {
            float u = uv[i * 2], v = uv[i * 2 + 1];
            bool a = u >= leo[0] && u <= leo[2] && ((v >= leo[1] && v <= leo[3]) || (1f - v >= leo[1] && 1f - v <= leo[3]));
            inside[i] = a; if (a) { nIn++; if (chainShare[i] <= 0.5f) offCape++; }
        }
        int cross = 0;
        for (int t = 0; t < idx.Length; t += 3)
        {
            int c = (inside[idx[t]] ? 1 : 0) + (inside[idx[t + 1]] ? 1 : 0) + (inside[idx[t + 2]] ? 1 : 0);
            if (c == 1 || c == 2) cross++;
        }
        check(nIn >= 4218 && cross == 0 && offCape <= 400,
            $"calm edge: Leofric's calm rect (and its mirror) holds his cape ({nIn} vertices, {offCape} of them its collar rows) and no triangle crosses its edge ({cross})");
    }

    static string Root()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Assets", "Sigilbound", "Client")) && Directory.Exists(Path.Combine(dir, "Tools~"))) return dir;
        return null;
    }

    // Just enough of a GLB reader for the source model: UV0 (float or normalized ushort), indices, and each vertex's weight on
    // the sb_2x cape chains.
    static (float[] uv, int[] idx, float[] chainShare) Read(byte[] b)
    {
        int jl = BitConverter.ToInt32(b, 12), bin = 20 + jl + 8;
        var r = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, jl)).RootElement;
        var prim = r.GetProperty("meshes")[0].GetProperty("primitives")[0]; var at = prim.GetProperty("attributes");
        (int off, int count, int stride, int type) Acc(int ai, int size)
        {
            var a = r.GetProperty("accessors")[ai]; var bv = r.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            int stride = bv.TryGetProperty("byteStride", out var st) ? st.GetInt32() : size;
            int off = bin + (bv.TryGetProperty("byteOffset", out var o1) ? o1.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var o2) ? o2.GetInt32() : 0);
            return (off, a.GetProperty("count").GetInt32(), stride, a.GetProperty("componentType").GetInt32());
        }
        static int Size(int t) => t == 5126 || t == 5125 ? 4 : t == 5123 || t == 5122 ? 2 : 1;
        float Comp(int t, int p) => t == 5126 ? BitConverter.ToSingle(b, p) : t == 5123 ? BitConverter.ToUInt16(b, p) / 65535f : b[p] / 255f;
        int ti = r.GetProperty("accessors")[at.GetProperty("TEXCOORD_0").GetInt32()].GetProperty("componentType").GetInt32();
        var (uo, un, us, _) = Acc(at.GetProperty("TEXCOORD_0").GetInt32(), 2 * Size(ti));
        var uv = new float[un * 2];
        for (int i = 0; i < un; i++) { uv[i * 2] = Comp(ti, uo + i * us); uv[i * 2 + 1] = Comp(ti, uo + i * us + Size(ti)); }
        int ii = prim.GetProperty("indices").GetInt32(); int it = r.GetProperty("accessors")[ii].GetProperty("componentType").GetInt32();
        var (io, ic, _, _) = Acc(ii, Size(it)); var idx = new int[ic];
        for (int i = 0; i < ic; i++) idx[i] = it == 5125 ? (int)BitConverter.ToUInt32(b, io + i * 4) : it == 5123 ? BitConverter.ToUInt16(b, io + i * 2) : b[io + i];
        var skin = r.GetProperty("skins")[0].GetProperty("joints"); var nodes = r.GetProperty("nodes");
        var isChain = Enumerable.Range(0, skin.GetArrayLength()).Select(k => nodes[skin[k].GetInt32()].TryGetProperty("name", out var nm) && Regex.IsMatch(nm.GetString() ?? "", @"^sb_2\d_\d+$")).ToArray();
        int jt = r.GetProperty("accessors")[at.GetProperty("JOINTS_0").GetInt32()].GetProperty("componentType").GetInt32();
        int wt = r.GetProperty("accessors")[at.GetProperty("WEIGHTS_0").GetInt32()].GetProperty("componentType").GetInt32();
        var (jo, jn, js, _) = Acc(at.GetProperty("JOINTS_0").GetInt32(), 4 * Size(jt));
        var (wo, _, ws, _) = Acc(at.GetProperty("WEIGHTS_0").GetInt32(), 4 * Size(wt));
        var share = new float[jn];
        for (int i = 0; i < jn; i++)
            for (int k = 0; k < 4; k++)
            {
                int j = jt == 5121 ? b[jo + i * js + k] : BitConverter.ToUInt16(b, jo + i * js + k * 2);
                if (j < isChain.Length && isChain[j]) share[i] += Comp(wt, wo + i * ws + k * Size(wt));
            }
        return (uv, idx, share);
    }
}
