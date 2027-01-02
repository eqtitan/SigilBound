// The baked backdrop (Resources/Backdrops, Tools~/backdrops): real clouds and wooded ranges instead of the painted noise, for the
// lands that have sheets. Other lands, and a build without the shader, keep SceneryPaint's sky and ridges.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class BackdropKit
    {
        static Shader _shader; static bool _asked;
        static readonly int Kind = Shader.PropertyToID("_Kind"), Top = Shader.PropertyToID("_Top"), Horizon = Shader.PropertyToID("_Horizon"), Lit = Shader.PropertyToID("_Lit"),
                            Shade = Shader.PropertyToID("_Shade"), Shade2 = Shader.PropertyToID("_Shade2"), Shape = Shader.PropertyToID("_Shape"), Accent = Shader.PropertyToID("_Accent"), Accent2 = Shader.PropertyToID("_Accent2");
        static Rgb R(Color c) => new Rgb(c.r, c.g, c.b);
        static Color C(Rgb c) => new Color(Mathf.Clamp01((float)c.R), Mathf.Clamp01((float)c.G), Mathf.Clamp01((float)c.B), 1);
        static Texture2D Sheet(string name) => Resources.Load<Texture2D>("Backdrops/" + name);

        // The four materials, sky first and then the ranges far to near, or null when this land has no sheets.
        public static Material[] Build(Biome th, Color top, Color horizon, Color haze)
        {
            if (th.Backdrop == null) return null;
            if (!_asked) { _asked = true; _shader = Shader.Find("Sigilbound/Backdrop"); }
            if (_shader == null || !_shader.isSupported) return null;
            var clouds = Sheet("clouds"); if (clouds == null) return null;
            var m = new Material[4];
            var (lit, shade) = BackdropLook.Clouds(R(horizon), R(top));
            m[0] = new Material(_shader) { name = "BackdropSky", mainTexture = clouds };
            m[0].SetColor(Top, top); m[0].SetColor(Horizon, horizon); m[0].SetColor(Lit, C(lit)); m[0].SetColor(Shade, C(shade));
            m[0].SetVector(Shape, new Vector4(0.95f, Access.ReduceMotion ? 0 : (float)BackdropLook.Drift, (float)BackdropLook.CloudTurn(th.Name), 0));
            m[0].renderQueue = SkyDisc.Queue - 3;
            Rgb ground = R(Palette.Hex(th.BackGround ?? th.Grass2)), dark = R(Palette.Hex(th.Sil)), accent = R(Palette.Hex(th.BackAccent ?? th.Rock));
            Rgb second = th.BackSecond != null ? R(Palette.Hex(th.BackSecond)) : Rgb.Lerp(R(Palette.Hex(th.Leaves != null ? th.Leaves[0] : th.Hill)), ground, 0.45);
            // a material that shines by itself keeps its light at night; any other is lit by the hour
            Color Of(Rgb paint, bool glow, double k, double glowK) => C(glow ? paint.Times(glowK) : BackdropLook.Land(paint, R(horizon), k));
            for (int i = 0; i < 3; i++)
            {
                var t = Sheet(th.Backdrop + i); if (t == null) return null;
                var r = m[i + 1] = new Material(_shader) { name = "BackdropRange" + i, mainTexture = t };
                r.SetFloat(Kind, 1); r.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back); r.renderQueue = 2997 + i; r.SetColor(Horizon, haze);
                r.SetColor(Lit, C(BackdropLook.Land(ground, R(horizon), 1.3))); r.SetColor(Top, Of(second, th.SecondGlow, 1.15, 0.9));
                r.SetColor(Shade, C(BackdropLook.Land(Rgb.Lerp(ground, dark, 0.6), R(horizon), 0.6))); r.SetColor(Shade2, Of(Rgb.Lerp(second, dark, th.SecondGlow ? 0.35 : 0.6), th.SecondGlow, 0.45, 0.55));
                r.SetColor(Accent, Of(accent, th.AccentGlow, 1.2, 1)); r.SetColor(Accent2, Of(Rgb.Lerp(accent, dark, th.AccentGlow ? 0.15 : 0.5), th.AccentGlow, 0.6, 0.8));
                r.SetVector(Shape, new Vector4(Mathf.Max(1, Mathf.Round(RingLength(i) / ((float)BackdropLook.Span[i] * th.BackTall))), (float)BackdropLook.Haze[i] * th.BackHaze, (float)BackdropLook.Foot[i] * th.BackHaze, 0));
            }
            return m;
        }

        // The three ranges, far to near: half width, front and back (m), height. Closed rings where the painted arcs were open behind the
        // camera: the attack close-ups look back and sideways. Drawn from inside only, so one can never stand before a camera outside it.
        static readonly (float w, float z, float back, float h)[] Rings = { (42, 38, -44, 10.5f), (36, 33, -39, 6.4f), (30, 28, -34, 4.3f) };
        const float Chamfer = 8f, Foot = -1.5f;
        static Vector2[] Path(int i)
        {
            var (w, z, b, _) = Rings[i]; float c = Chamfer;
            return new[] { new Vector2(-w, b + c), new Vector2(-w, z - c), new Vector2(-w + c, z), new Vector2(w - c, z), new Vector2(w, z - c), new Vector2(w, b + c), new Vector2(w - c, b), new Vector2(-w + c, b), new Vector2(-w, b + c) };
        }
        static float RingLength(int i) { var p = Path(i); float l = 0; for (int k = 1; k < p.Length; k++) l += Vector2.Distance(p[k - 1], p[k]); return l; }
        public static Mesh Ring(int i, float tall)
        {
            var p = Path(i); float len = RingLength(i), at = 0;
            var v = new Vector3[p.Length * 2]; var uv = new Vector2[v.Length]; var tri = new int[(p.Length - 1) * 6];
            for (int k = 0; k < p.Length; k++)
            {
                if (k > 0) at += Vector2.Distance(p[k - 1], p[k]);
                v[k * 2] = new Vector3(p[k].x, Foot, p[k].y); v[k * 2 + 1] = new Vector3(p[k].x, Foot + Rings[i].h * tall, p[k].y);
                uv[k * 2] = new Vector2(at / len, 0); uv[k * 2 + 1] = new Vector2(at / len, 1);
                if (k == p.Length - 1) break;
                int b = k * 2, t = k * 6;   // clockwise seen from inside
                tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 3; tri[t + 3] = b; tri[t + 4] = b + 3; tri[t + 5] = b + 2;
            }
            var m = new Mesh { name = "BackdropRing" + i, vertices = v, uv = uv, triangles = tri };
            m.RecalculateBounds(); m.RecalculateNormals(); return m;
        }
    }
}
