// The key-side edge light (SigilCharacterPainted, Core/BattleLight _SigilEdge) starts at the hero's rim start: 0.45 +
// max(0, _RimFrom - 0.5). Only heroes with a HeroModels.RimOf row (Ilsabet, 0.72) change; every other hero keeps
// _RimFrom 0.5, where the start is exactly main's 0.45. This replays the shader term in C# (HLSL smoothstep/saturate)
// over a dense sweep and checks the new expression equals the old one bit for bit at 0.5 (the Aveline / Aldric case:
// default-rim heroes), and that Ilsabet's edge starts later. The shader line itself is pinned as text.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class RimFromEdgeTests
{
    const string OldExpr = "_SigilEdge * 0.6 * smoothstep(0.45, 0.95, 1.0 - nv) * saturate(dot(n, light.direction) + 0.35)";
    const string NewExpr = "_SigilEdge * 0.6 * smoothstep(0.45 + max(0.0, _RimFrom - 0.5), 0.95, 1.0 - nv) * saturate(dot(n, light.direction) + 0.35)";

    static float Saturate(float x) => Math.Max(0f, Math.Min(1f, x));
    static float Smoothstep(float a, float b, float x) { float t = Saturate((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    static float OldEdge(float edge, float nv, float ndl) => edge * 0.6f * Smoothstep(0.45f, 0.95f, 1.0f - nv) * Saturate(ndl + 0.35f);
    static float NewEdge(float edge, float nv, float ndl, float rimFrom) => edge * 0.6f * Smoothstep(0.45f + Math.Max(0.0f, rimFrom - 0.5f), 0.95f, 1.0f - nv) * Saturate(ndl + 0.35f);

    public static void Run(Action<bool, string> check)
    {
        // 1. default-rim heroes: identical output over n.v, n.l and the edge strength
        int n = 0, diff = 0; float worst = 0f;
        float[] edges = { 0f, 0.25f, 0.5f, 0.85f, 1f, 1.6f };
        for (int i = 0; i <= 20000; i++)
        {
            float nv = i / 20000f;
            for (int j = 0; j <= 40; j++)
            {
                float ndl = -1f + j / 20f;
                foreach (var e in edges)
                {
                    float a = OldEdge(e, nv, ndl), b = NewEdge(e, nv, ndl, 0.5f); n++;
                    if (BitConverter.SingleToInt32Bits(a) != BitConverter.SingleToInt32Bits(b)) { diff++; worst = Math.Max(worst, Math.Abs(a - b)); }
                }
            }
        }
        check(diff == 0, $"rim-from edge: at the default _RimFrom 0.5 (Aveline, Aldric and every hero without a RimOf row) the edge light is bit-identical to main's ({n} samples, {diff} differ, worst {worst:g3})");

        // 2. Ilsabet (RimOf 0.72): her edge starts at 0.67 instead of 0.45
        bool later = true;
        for (int i = 0; i <= 1000; i++)
        {
            float x = i / 1000f, nv = 1f - x;   // x = 1 - n.v
            float a = OldEdge(1f, nv, 1f), b = NewEdge(1f, nv, 1f, 0.72f);
            if (x <= 0.67f && b != 0f) later = false;
            if (x > 0.46f && x < 0.95f && !(b < a)) later = false;
        }
        check(later && OldEdge(1f, 1f - 0.6f, 1f) > 0f && NewEdge(1f, 1f - 0.6f, 1f, 0.72f) == 0f,
            "rim-from edge: Ilsabet's edge light (RimOf 0.72) starts at 0.67, later and weaker than the default's 0.45");

        // 3. the shader and the RimOf table are what this replays
        string dir = AppContext.BaseDirectory, root = null;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Assets", "Sigilbound", "Client"))) { root = dir; break; }
        if (root == null) { check(true, "rim-from edge: client sources not found here (skipped)"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader"));
        check(sh.Contains(NewExpr) && !sh.Contains(OldExpr) && sh.Contains("_RimFrom (\"Rim starts at (1 - facing)\", Range(0, 0.9)) = 0.5"),
            "rim-from edge: the painted shader's edge light starts at 0.45 + max(0, _RimFrom - 0.5), _RimFrom defaults to 0.5");
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        var row = Regex.Match(models, @"RimOf = new Dictionary<string, \(float, float\)> \{(.*?)\};");
        var ids = row.Success ? Regex.Matches(row.Groups[1].Value, "\\[\"(\\w+)\"\\]").Cast<Match>().Select(m => m.Groups[1].Value).ToList() : null;
        check(ids != null && ids.Contains("ilsabet") && !ids.Contains("aveline") && !ids.Contains("aldric"),
            $"rim-from edge: HeroModels.RimOf lists ilsabet and not aveline or aldric (rows: {(ids == null ? "not found" : string.Join(", ", ids))})");
    }
}
