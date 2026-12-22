// Calm cloth (SigilCharacterPainted _CalmRect/_CalmEdge, HeroModels.CalmEdgeOf, L454): inside one UV rect of a hero's texture
// every edge term (sheen, element rim and its dark-paint boost, the black-paint rim, the studio kicker, the night rim, the key
// edge) is multiplied by calm = lerp(1, _CalmEdge, inRect * edgeOn). Leofric's dark cape caught the boosted rim as broad white
// bands from the side (build 50561319344). This replays calm in C# (HLSL step/lerp/smoothstep) and checks:
//   1. at the shader defaults (rect (2,2,2,2) off the texture, _CalmEdge 1) calm is exactly 1.0 everywhere, so every edge term
//      of every hero without a CalmEdgeOf row is bit-identical to before (x * 1.0 == x in IEEE floats);
//   2. Leofric's row calms only edge-on texels inside his cape's rect (at v or 1 - v), never facing cloth or other texels;
//   3. the shader, its defaults and the HeroModels row are what this replays (text pins);
//   5. the painterly ramp share (_CalmRamp, round 10): at the default 1 the diffuse is exactly the ramp mix as before for any
//      light, in or out of a rect; Leofric's row (0) gives his cape rect the smooth wrapped diffuse and nothing else changes;
//   6. the fold light (_CalmFold): 0 by default, only inside the rect, off on the hero page and where the sun lights the cloth (pins);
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
    static float Calm(float u, float v, float nv0, float[] r, float keep, float mirror = 1f)
    {
        float inCalm = Step(r[0], u) * Step(u, r[2]) * Math.Max(Step(r[1], v) * Step(v, r[3]) * mirror, Step(r[1], 1f - v) * Step(1f - v, r[3]));
        return Lerp(1f, keep, inCalm * Smoothstep(0.2f, 0.6f, 1f - Saturate(nv0)));
    }

    // the shader's diffuse with the calm ramp share
    static float Ramp(float d) => 0.05f + 0.45f * Smoothstep(0.03f, 0.17f, d) + 0.42f * Smoothstep(0.42f, 0.6f, d) + 0.08f * Smoothstep(0.86f, 0.98f, d);
    static float Diffuse(float u, float v, float wrapped, float baseRamp, float[] r, float rampKeep)
    {
        float inCalm = Step(r[0], u) * Step(u, r[2]) * Math.Max(Step(r[1], v) * Step(v, r[3]), Step(r[1], 1f - v) * Step(1f - v, r[3]));
        return Lerp(wrapped, Ramp(wrapped), baseRamp * Lerp(1f, rampKeep, inCalm));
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

        // 5. the ramp share: at the default 1 the diffuse is bit for bit the old lerp(wrapped, Ramp(wrapped), _Ramp)
        int nd = 0, badD = 0;
        foreach (float br in new[] { 0f, 0.35f, 0.42f })
            for (int iu = 0; iu <= 64; iu++)
                for (int iv = 0; iv <= 64; iv++)
                    for (int k = 0; k <= 40; k++)
                    {
                        float w = k / 40f, d = Diffuse(iu / 64f, iv / 64f, w, br, off, 1f), old = Lerp(w, Ramp(w), br); nd++;
                        if (BitConverter.SingleToInt32Bits(d) != BitConverter.SingleToInt32Bits(old)) badD++;
                        float dIn = Diffuse(0.2f, 0.44f, w, br, leo, 1f);   // inside a rect with share 1: as before too
                        if (BitConverter.SingleToInt32Bits(dIn) != BitConverter.SingleToInt32Bits(old)) badD++;
                    }
        bool rampOk = badD == 0 && Diffuse(0.2f, 0.44f, 0.5f, 0.35f, leo, 0f) == 0.5f && Diffuse(0.2f, 1f - 0.44f, 0.5f, 0.35f, leo, 0f) == 0.5f
                      && Diffuse(0.15f, 0.44f, 0.5f, 0.35f, leo, 0f) == Lerp(0.5f, Ramp(0.5f), 0.35f);
        check(rampOk, $"calm edge: the ramp share at its default 1 leaves the diffuse bit for bit as before ({nd} samples, {badD} differ); Leofric's row 0 gives only his cape rect the smooth wrapped diffuse");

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
              && sh.Contains("float4 _CalmRect; float _CalmEdge; float _CalmRamp; float _CalmMirror; float _CalmFold;")
              && sh.Contains("_CalmFold (\"Calm rect fold light on unlit cloth\", Range(0, 0.2)) = 0") && sh.Contains("if (_CalmFold > 0.0)")
              && sh.Contains("float unlit = 1.0 - saturate(diffuse * atten * aoDirect * 2.0);") && sh.Contains("(_CalmFold * inCalm * (1.0 - studio) * unlit * ")
              && sh.Contains("_CalmRamp (\"Calm rect painterly ramp share kept\", Range(0, 1)) = 1")
              && sh.Contains("float diffuse = lerp(wrapped, Ramp(wrapped), _Ramp * lerp(1.0, _CalmRamp, inCalm));")
              && sh.Contains("return 0.05 + 0.45 * smoothstep(0.03, 0.17, d) + 0.42 * smoothstep(0.42, 0.6, d) + 0.08 * smoothstep(0.86, 0.98, d);")
              && sh.Contains("float inCalm = step(_CalmRect.x, cuv.x) * step(cuv.x, _CalmRect.z)")
              && sh.Contains("* max(step(_CalmRect.y, cuv.y) * step(cuv.y, _CalmRect.w) * _CalmMirror, step(_CalmRect.y, 1.0 - cuv.y) * step(1.0 - cuv.y, _CalmRect.w));")
              && sh.Contains("_CalmMirror (\"Calm rect also tested at the unflipped v\", Range(0, 1)) = 1")
              && sh.Contains("float calm = lerp(1.0, _CalmEdge, inCalm * smoothstep(0.2, 0.6, 1.0 - saturate(dot(n0, v))));")
              && calmTerms == 6,
            $"calm edge: the painted shader declares _CalmRect (2,2,2,2) and _CalmEdge 1 and multiplies its 6 edge terms by calm ({calmTerms} found)");
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        var row = Regex.Match(models, @"CalmEdgeOf = new Dictionary<string, CalmEdge>\s*\{(.*?)\n\s*\};", RegexOptions.Singleline);
        var rows = row.Success ? Regex.Matches(row.Groups[1].Value, "\\[\"(\\w+)\"\\] = new CalmEdge \\{ (.*?) \\},").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value) : new System.Collections.Generic.Dictionary<string, string>();
        bool Row(string id, string want) => rows.TryGetValue(id, out var got) && got == want;
        check(rows.Count == 7
              && Row("leofric", "rect = new Vector4(0.1875f, 0.42969f, 0.21094f, 0.45312f)")
              && Row("pyrrhus", "rect = new Vector4(0.07812f, 0.34375f, 0.10156f, 0.36719f), fold = 0.08f")
              && Row("nyssa", "rect = new Vector4(0.247f, 0.803f, 1f, 1f), mirror = 0f")
              && Row("stormbearer", "rect = new Vector4(0.66667f, 0.00781f, 0.68229f, 0.03125f), fold = 0.08f")
              && Row("ulfgar", "rect = new Vector4(0.21875f, 0.17188f, 0.23438f, 0.18750f), fold = 0.08f")
              && Row("ysabeau", "rect = new Vector4(0f, 0.25f, 0.40430f, 0.75f), keep = 0f, ramp = 1f")
              && Row("vorgrim", "rect = new Vector4(0.66667f, 0.5f, 0.83333f, 0.75f), keep = 0f, mirror = 0f")
              && models.Contains("internal sealed class CalmEdge { public Vector4 rect; public float keep = 0.15f, ramp = 0f, fold = 0f, mirror = 1f; }"),
            $"calm edge: HeroModels.CalmEdgeOf holds only leofric, pyrrhus, nyssa, stormbearer, ulfgar, ysabeau and vorgrim, each naming only what differs from keep 0.15, ramp 0, fold 0, mirror 1 (rows: {string.Join(", ", rows.Keys)})");
        check(models.Contains("CalmEdgeOf.TryGetValue(id, out var calm) && mat.HasProperty(\"_CalmRect\")) { mat.SetVector(\"_CalmRect\", calm.rect); mat.SetFloat(\"_CalmEdge\", calm.keep); mat.SetFloat(\"_CalmRamp\", calm.ramp); mat.SetFloat(\"_CalmMirror\", calm.mirror); mat.SetFloat(\"_CalmFold\", calm.fold); }"),
            "calm edge: every named value of a hero's row reaches its own shader setting");

        // 6. Nyssa's rect (mirror 0: only the flipped v, as glTFast stores it) holds her cloak and nothing else, and nothing in the mirror is calmed
        float[] nys = { 0.247f, 0.803f, 1f, 1f };
        check(Math.Abs(Calm(0.6f, 1f - 0.9f, 0f, nys, 0.15f, 0f) - 0.15f) < 1e-5f && Calm(0.6f, 0.9f, 0f, nys, 0.15f, 0f) == 1f && Calm(0.6f, 1f - 0.9f, 1f, nys, 0.15f, 0f) == 1f && Calm(0.1f, 1f - 0.9f, 0f, nys, 0.15f, 0f) == 1f,
            "calm edge: Nyssa's row calms only edge-on texels of her cloak's own rect, not its mirror");
        string nyGlb = Path.Combine(root, "Tools~", "models", "heroes_hd", "SB_Hero_nyssa_HD.glb");
        if (File.Exists(nyGlb))
        {
            var (nuv, nidx, nshare) = Read(File.ReadAllBytes(nyGlb));
            int nc = nuv.Length / 2, nIns = 0, capeOut = 0, ncross = 0; var ins = new bool[nc];
            for (int i = 0; i < nc; i++) { ins[i] = nuv[i * 2] >= nys[0] && nuv[i * 2 + 1] >= nys[1]; if (ins[i]) nIns++; else if (nshare[i] > 0.5f) capeOut++; }
            int first = Array.IndexOf(ins, true), tail = 0; for (int i = Math.Max(0, first); i < nc; i++) if (!ins[i]) tail++;
            for (int t = 0; t < nidx.Length; t += 3) { int c = (ins[nidx[t]] ? 1 : 0) + (ins[nidx[t + 1]] ? 1 : 0) + (ins[nidx[t + 2]] ? 1 : 0); if (c == 1 || c == 2) ncross++; }
            check(nIns > 1000 && capeOut == 0 && ncross == 0 && tail == 0, $"calm edge: Nyssa's calm rect holds her whole cloak ({nIns} vertices from vertex {first}, {tail} others after it, {capeOut} cape vertices outside) and no triangle crosses its edge ({ncross})");
        }

        // 7. Ysabeau's rect (and its mirror) holds her leggings', hair's, collar's, neckband's and shoulder caps' vertices, her wings' 352 (264 ribs, 88 sails) and, since body pass 12, her bodice with its waist cloth, her sleeves and her neck with the plain skin under her jaw, and since body pass 14 the two hair pieces mirrored to her left ear (876): 11341, and nothing else (L367, ysabeau_legcalm.py, ysabeau_haircalm.py, ysabeau_cardfit.py, ysabeau_wingbuild.py, ysabeau_bodicecalm.py, ysabeau_collartrim.py, ysabeau_neckcalm.py, ysabeau_sailcalm.py)
        string ysPath = Path.Combine(root, "Tools~", "models", "heroes_hd", "SB_Hero_ysabeau_HD.glb");
        if (File.Exists(ysPath))
        {
            var (yuv, yidx, _) = Read(File.ReadAllBytes(ysPath)); float[] ys = { 0f, 0.25f, 0.40430f, 0.75f };
            int ynv = yuv.Length / 2, yIn = 0, yCross = 0; var yin = new bool[ynv];
            for (int i = 0; i < ynv; i++)
            {
                float u = yuv[i * 2], v = yuv[i * 2 + 1];
                yin[i] = u >= ys[0] && u <= ys[2] && ((v >= ys[1] && v <= ys[3]) || (1f - v >= ys[1] && 1f - v <= ys[3]));
                if (yin[i]) yIn++;
            }
            for (int t = 0; t < yidx.Length; t += 3)
            {
                int c = (yin[yidx[t]] ? 1 : 0) + (yin[yidx[t + 1]] ? 1 : 0) + (yin[yidx[t + 2]] ? 1 : 0);
                if (c == 1 || c == 2) yCross++;
            }
            check(yIn == 11341 && yCross == 0, $"calm edge: Ysabeau's calm rect (and its mirror) holds exactly the 11341 vertices of her leggings, hair, collar, neckband, shoulder caps, wings, bodice, waist cloth, sleeves and neck ({yIn}) and no triangle crosses its edge ({yCross})");
        }
        // 4. each rect holds only the cape in its hero's model (Pyrrhus: the same sheet cape as Leofric, cape_patch's own square; both thinned by cape_lighten.py, L464)
        // maxOff: cape rows not on the chains: the collar rows, and Stormbearer's 798 yoke vertices up to his cord and Ulfgar's 324 up to his neck (cape_yoke.py); his sheet is lighter so he stays in his triangle band untrimmed (L476)
        foreach (var (hero, rc, minV, maxOff) in new[] { ("leofric", leo, 414, 400), ("pyrrhus", new[] { 0.07812f, 0.34375f, 0.10156f, 0.36719f }, 432, 400), ("stormbearer", new[] { 0.66667f, 0.00781f, 0.68229f, 0.03125f }, 2000, 1150), ("ulfgar", new[] { 0.21875f, 0.17188f, 0.23438f, 0.18750f }, 1242, 1100) })
        {
        string glbPath = Path.Combine(root, "Tools~", "models", "heroes_hd", $"SB_Hero_{hero}_HD.glb");
        if (!File.Exists(glbPath)) { check(true, $"calm edge: {hero}'s source model not found here (skipped)"); continue; }
        var (uv, idx, chainShare) = Read(File.ReadAllBytes(glbPath));
        int nv = uv.Length / 2; var inside = new bool[nv]; int nIn = 0, offCape = 0;
        for (int i = 0; i < nv; i++)
        {
            float u = uv[i * 2], v = uv[i * 2 + 1];
            bool a = u >= rc[0] && u <= rc[2] && ((v >= rc[1] && v <= rc[3]) || (1f - v >= rc[1] && 1f - v <= rc[3]));
            inside[i] = a; if (a) { nIn++; if (chainShare[i] <= 0.5f) offCape++; }
        }
        int cross = 0;
        for (int t = 0; t < idx.Length; t += 3)
        {
            int c = (inside[idx[t]] ? 1 : 0) + (inside[idx[t + 1]] ? 1 : 0) + (inside[idx[t + 2]] ? 1 : 0);
            if (c == 1 || c == 2) cross++;
        }
        check(nIn >= minV && cross == 0 && offCape <= maxOff,
            $"calm edge: {hero}'s calm rect (and its mirror) holds his cape ({nIn} vertices, {offCape} of them its collar and yoke rows) and no triangle crosses its edge ({cross})");
        }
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
    internal static (float[] uv, int[] idx, float[] chainShare) Read(byte[] b)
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
