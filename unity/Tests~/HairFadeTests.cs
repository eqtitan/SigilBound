// Fine hair fade (owner-approved mock-up hair-batch-e/kasimir_fine_fade_mockup.png): the tint table parser, the shader and
// loader wiring (Shaders/SigilHairFade.hlsl, Client/HairFade.cs, HeroModels), and the shipped data when it is present
// (Resources/HairTint.txt lists real heroes; Resources/HairFadeTile.bytes is a 256 px PNG).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class HairFadeTests
{
    public static void Run(Action<bool, string> check)
    {
        var errs = new List<string>();
        var t = HairTint.Parse("# comment\nkasimir 3a2f28\r\n  corwin\t1A1410 0.6 # trailing\nbad line here extra\nkaito zz0000\nkasimir 000000\nlumen a0a0a0 1.5\n\n", errs);
        check(t.Count == 2 && Math.Abs(t["kasimir"].r - 0x3a / 255f) < 1e-6 && t["kasimir"].ao < 0f && Math.Abs(t["corwin"].g - 0x14 / 255f) < 1e-6 && Math.Abs(t["corwin"].ao - 0.6f) < 1e-6 && errs.Count == 4,
            $"hair fade: the tint table parses ids and hex colours, skips comments, and reports bad and repeated lines ({t.Count} tints, {errs.Count} errors)");

        string root = FindUp();
        if (root == null) { check(false, "hair fade: unity folder not found"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string sh = File.ReadAllText(Path.Combine(client, "Shaders", "SigilCharacterPainted.shader"));
        string inc = File.ReadAllText(Path.Combine(client, "Shaders", "SigilHairFade.hlsl"));
        string loader = File.ReadAllText(Path.Combine(client, "HairFade.cs"));
        string models = File.ReadAllText(Path.Combine(client, "HeroModels.cs"));
        check(sh.Contains("#include \"SigilHairFade.hlsl\"") && sh.Contains("float2 uvHair : TEXCOORD1;") && sh.Contains("float2 hairFade : TEXCOORD2;")
              && sh.Contains("float _HairFade; float4 _HairTint; float _HairAo;") && sh.Contains("SigilHairFade(i.hair,") && sh.Contains("ao = SigilHairAo(hairBody, ao);") && inc.Contains("return lerp(ao, _HairAo, body * step(0.0, _HairAo));"),
            "hair fade: the hero shader reads the hair UV and fade per vertex, keeps the switch and tint in the per-material buffer, and calls the include");
        int ddx = inc.IndexOf("ddx(uv)"), branch = inc.IndexOf("if (_HairFade");
        check(ddx >= 0 && branch > ddx && inc.Contains("SAMPLE_TEXTURE2D_GRAD(_SigilHairTile") && !inc.Contains("SAMPLE_TEXTURE2D(_SigilHairTile"),
            "hair fade: the tile's UV derivatives are taken before the branch and it is sampled with explicit gradients");
        check(inc.Contains("strand = lerp(strand, 0.6 * smoothstep(0.0, 1.0, hair.z), far);") && inc.Contains("kHairFarFrom") && sh.Contains("SigilHairFade(i.hair, base.rgb * _Tint.rgb, hairBody)"),
            "hair fade: from afar the hairline is a smooth band that follows the fade, not a cut along the fade contour (run 47490408646)");
        check(!System.Text.RegularExpressions.Regex.IsMatch(inc, @"\bclip\(") && inc.Contains("body = 0.0;") && inc.Contains("return scalp;"),
            "hair fade: hairs are blended over the layer's own scalp colour, never cut out (Lumen's temple hole, run 51989533354), and other pixels keep their albedo");
        check(sh.Contains("i.hair.z = hairBody;") && sh.Contains("calm *= SigilHairCalm(i.hair.z);") && inc.Contains("return lerp(1.0, kHairEdge, body);"),
            "hair fade: cropped hair keeps a quarter of the edge light (Corwin's white patch, run 51989533354) and every other pixel all of it");
        check(loader.Contains("HasVertexAttribute(VertexAttribute.TexCoord1)") && loader.Contains("HasVertexAttribute(VertexAttribute.TexCoord2)")
              && loader.Contains("new Texture2D(2, 2, TextureFormat.RGBA32, true, true)") && loader.Contains("static Texture2D _tile;") && loader.Contains("HideFlags.HideAndDontSave; _tile = tile;") && models.Contains("HairFade.Apply(e.Mat, id,"),
            "hair fade: a hero gets the fade only when its mesh has the hair UV and the fade; the tile loads linear; every HD hero material goes through HairFade.Apply");

        // CI's shader check compiles each pass from a temp file: the shader's folder must be an include path, or the relative
        // #include "SigilHairFade.hlsl" is not found (run 47488831229, L167).
        var sc = File.ReadAllText(Path.Combine(root, "Tools~", "shadercheck", "shadercheck.py"));
        check(sc.Contains("sdir = os.path.dirname(os.path.abspath(shader))") && sc.Contains("\"-I\", sdir"),
            "hair fade: the CI shader check passes the shader's own folder to DXC as an include path (relative #include)");

        string shots = File.ReadAllText(Path.Combine(client, "ShotsMode.cs"));
        check(shots.Contains("yield return HairFadeTour();") && shots.Contains("hairfade-{id}-side-near"),
            "hair fade: the smoke tour shoots the hairline from the side and from behind, close enough for single hairs");

        string res = Path.Combine(root, "Assets", "Resources");
        string tintPath = Path.Combine(res, "HairTint.txt"), tilePath = Path.Combine(res, "HairFadeTile.bytes");
        if (File.Exists(tintPath))
        {
            var e2 = new List<string>(); var tints = HairTint.Parse(File.ReadAllText(tintPath), e2);
            var ids = new HashSet<string>(Heroes.Select(h => h.Id));
            var unknown = tints.Keys.Where(k => !ids.Contains(k)).ToList();
            check(e2.Count == 0 && unknown.Count == 0 && tints.Count > 0, $"hair fade: HairTint.txt parses and lists only real heroes ({string.Join("; ", e2.Concat(unknown))})");
            check(File.Exists(tilePath), "hair fade: HairTint.txt ships with the shared tile Resources/HairFadeTile.bytes");
        }
        if (File.Exists(tilePath))
        {
            var b = File.ReadAllBytes(tilePath);
            bool png = b.Length > 24 && b[0] == 0x89 && b[1] == (byte)'P' && b[2] == (byte)'N' && b[3] == (byte)'G';
            int w = png ? (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19] : 0, h = png ? (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23] : 0;
            check(png && w == 256 && h == 256 && b.Length < 400_000, $"hair fade: the tile is a 256 x 256 PNG under 400 KB ({w} x {h}, {b.Length} bytes)");
        }
    }

    static string FindUp()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }
}
