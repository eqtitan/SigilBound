// Everything that moves in the home town (docs/sigilbound/art/TOWN.md): flames, lamp light, the portal, lava, mist, snow, the
// trail of light to the next thing to do and the signs of a waiting reward. All of it is flat pieces of one small atlas
// (Tools~/scenery/town_fx.py) in two meshes, one that adds light and one that covers, so it costs two draw calls.
// Resources/Town/spots*.txt says where: the picture's renderer writes the flames and lamps its camera can see.
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class TownFx
    {
        sealed class Sheet
        {
            readonly Mesh _mesh; readonly Vector3[] _p; readonly Vector2[] _u; readonly Color32[] _c; readonly int _max; int _n;
            public Sheet(string name, int max, Transform root, Material m)
            {
                _max = max; _p = new Vector3[max * 4]; _u = new Vector2[max * 4]; _c = new Color32[max * 4]; var t = new int[max * 6];
                for (int i = 0; i < max; i++) { int v = i * 4, k = i * 6; t[k] = v; t[k + 1] = v + 1; t[k + 2] = v + 2; t[k + 3] = v; t[k + 4] = v + 2; t[k + 5] = v + 3; }
                _mesh = new Mesh { name = name }; _mesh.MarkDynamic(); _mesh.vertices = _p; _mesh.uv = _u; _mesh.colors32 = _c; _mesh.triangles = t; _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400);
                var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = _mesh; TownView.Plain(go.AddComponent<MeshRenderer>(), m);
            }
            public void Add(Vector3 at, Vector3 right, Vector3 up, Rect uv, Color c)
            {
                if (_n >= _max || c.a <= 0.003f) return;
                int v = _n++ * 4; Color32 q = c;
                _p[v] = at - right - up; _p[v + 1] = at - right + up; _p[v + 2] = at + right + up; _p[v + 3] = at + right - up;
                _u[v] = new Vector2(uv.xMin, uv.yMin); _u[v + 1] = new Vector2(uv.xMin, uv.yMax); _u[v + 2] = new Vector2(uv.xMax, uv.yMax); _u[v + 3] = new Vector2(uv.xMax, uv.yMin);
                _c[v] = _c[v + 1] = _c[v + 2] = _c[v + 3] = q;
            }
            int _was;
            public void Flush()
            {
                for (int v = _n * 4; v < _was * 4; v++) _p[v] = Vector3.zero;   // last frame's leftovers fold up
                _was = _n; _n = 0; _mesh.vertices = _p; _mesh.uv = _u; _mesh.colors32 = _c;
            }
            public void Dispose() => Object.Destroy(_mesh);
        }

        static Rect Cell(float x, float y, float w, float h) => new Rect(x / 1024f + 0.001f, 1f - (y + h) / 1024f + 0.001f, w / 1024f - 0.002f, h / 1024f - 0.002f);
        static readonly Rect Glow = Cell(0, 256, 128, 128), Spark = Cell(128, 256, 128, 128), Smoke = Cell(384, 256, 128, 128), Flake = Cell(768, 256, 128, 128), Ring = Cell(640, 256, 128, 128),
                             Beam = Cell(0, 384, 128, 128), Arrow = Cell(128, 384, 128, 128),
                             Swirl = Cell(0, 512, 512, 512), Mist = Cell(512, 512, 512, 512);
        static readonly Color Fire = new Color(1f, 0.46f, 0.14f), Gold = new Color(1f, 0.66f, 0.24f), Way = new Color(0.46f, 0.84f, 1f), Violet = new Color(0.62f, 0.34f, 1f), Cold = new Color(0.40f, 0.66f, 1f);

        struct Spot { public string Kind; public Vector3 At; public float Size, Yaw, Seed; }
        readonly List<Spot> _spots = new List<Spot>(); readonly Sheet _light, _cover; readonly Texture2D _atlas; readonly Material _add, _alpha; readonly bool _krampus;
        public int Tier = 2;
        // What Home wants to point at, set each frame by App.Town.cs.
        public string Goal = ""; public readonly List<Vector3> Chests = new List<Vector3>(); public int Heroes;

        public TownFx(Transform root, string spots, byte[] atlas, string season)
        {
            _krampus = season == "krampus"; var C = CultureInfo.InvariantCulture;
            foreach (var line in spots.Split('\n'))
            {
                var w = line.Trim().Split(' '); if (w.Length < 5) continue;
                float F(int i) => float.Parse(w[i], C);
                _spots.Add(new Spot { Kind = w[0], At = new Vector3(F(1), F(2), F(3)), Size = F(4), Yaw = w.Length > 5 ? F(5) : 0, Seed = _spots.Count * 1.713f % 7f });
            }
            _atlas = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "TownFx", wrapMode = TextureWrapMode.Clamp }; _atlas.LoadImage(atlas, true);
            _alpha = Materials.Unlit(Color.white); _alpha.mainTexture = _atlas; _alpha.name = "TownCover"; _alpha.renderQueue = 3010;
            var add = Shader.Find("Legacy Shaders/Particles/Additive"); Adds = add != null;
            _add = add != null ? new Material(add) : Materials.Unlit(Color.white); _add.mainTexture = _atlas; _add.name = "TownLight"; _add.renderQueue = 3020;
            if (_add.HasProperty("_TintColor")) _add.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            _cover = new Sheet("TownCover", 330, root, _alpha); _light = new Sheet("TownLight", 420, root, _add);
        }
        public bool Adds { get; }
        public void Dispose() { _light.Dispose(); _cover.Dispose(); Object.Destroy(_atlas); Object.Destroy(_add); Object.Destroy(_alpha); }

        static float Hash(float n) { float s = Mathf.Sin(n * 127.1f) * 43758.547f; return s - Mathf.Floor(s); }
        static float Flick(float t, float seed) => 0.62f + 0.38f * Mathf.PerlinNoise(t * 2.6f + seed * 9f, seed * 3.7f);
        static Color A(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        public void Tick()
        {
            bool still = Access.ReduceMotion; float t = still ? 2.4f : Time.time; var look = TownView.Look; Vector3 R = look * Vector3.right, U = look * Vector3.up, F = look * Vector3.forward;
            void Lit(Vector3 at, float size, Rect uv, Color c, float a) => _light.Add(at, R * size, U * size, uv, A(c, a));
            // the team stands on the stones, not over them
            for (int i = 0; i < Heroes; i++) { var (hx, hz) = Town.HeroSpot(i, Heroes); _cover.Add(new Vector3(hx + 0.25f, 0.04f, hz - 0.12f), Vector3.right * 1.05f, Vector3.forward * 0.62f, Glow, new Color(0.01f, 0.01f, 0.03f, 0.85f)); }
            // mist that drifts between the far houses and along the edges
            int banks = Tier == 0 ? 4 : 9;
            for (int i = 0; i < banks; i++)
            {
                float side = i % 3 - 1, h = Hash(i + 3), drift = Mathf.Repeat(t * (0.16f + 0.1f * h) + h * 60f, 60f) - 30f, fade = Mathf.Clamp01((30f - Mathf.Abs(drift)) / 9f);
                var at = side == 0 ? new Vector3(drift, 4.5f, 15f + 6f * h) : new Vector3(drift, 1.2f, side < 0 ? -10.5f - 2f * h : 12.5f + 2f * h);
                _cover.Add(at, R * (8.5f + 5f * h), U * (2.6f + 1.5f * h), Mist, new Color(0.13f, 0.18f, 0.34f, 0.24f * fade));
            }
            foreach (var s in _spots)
                switch (s.Kind)
                {
                    case "flame": case "coldflame":
                    {
                        bool cold = s.Kind == "coldflame"; int f = (int)(t * 13f + s.Seed * 5f) % 16; float k = Flick(t * 1.6f, s.Seed), z = s.Size * 1.05f;
                        var uv = Cell(f % 8 * 128, f / 8 * 128, 128, 128); var at = s.At + U * z * 0.52f - F * 0.5f;
                        _light.Add(at, R * z * 0.95f, U * z * (0.80f + 0.12f * k), uv, cold ? A(Cold, 0.95f) : A(_krampus ? new Color(1f, 0.72f, 0.6f) : Color.white, 0.95f));
                        Lit(at, z * 3.4f, Glow, cold ? Cold : Fire, 0.05f + 0.13f * k); break;
                    }
                    case "lamp": Lit(s.At - F * 0.4f, 0.75f, Glow, Fire, 0.10f + 0.30f * (Flick(t, s.Seed) - 0.62f) * 2.6f); break;
                    case "swirl":
                    {
                        var face = Quaternion.Euler(0, -s.Yaw, 0); float a = -t * 26f; float beat = 0.75f + 0.25f * Mathf.Sin(t * 1.3f);
                        void Disc(float deg, float size, float al, Color c) { var q = face * Quaternion.Euler(0, 0, deg); _light.Add(s.At - face * Vector3.forward * 0.08f, q * Vector3.right * size, q * Vector3.up * size, Swirl, A(c, al)); }
                        Disc(a, s.Size * 0.96f, 0.85f * beat, Color.white); Disc(a * 1.7f + 60f, s.Size * 0.62f, 0.6f, Color.white); Lit(s.At, s.Size * 2.5f, Glow, Violet, 0.08f + 0.09f * beat);
                        for (int i = 0; i < (Tier == 0 ? 8 : 20); i++)
                        {
                            float h = Hash(i + 20), p = Mathf.Repeat(t * (0.10f + 0.07f * h) + h * 5f, 1f), g = h * 40f + t * 0.35f;   // motes rise out of the pool
                            Lit(new Vector3(s.At.x + Mathf.Cos(g) * (2.9f - 1.4f * p), 0.6f + p * 5.2f, s.At.z + Mathf.Sin(g) * (2.6f - 1.4f * p)), 0.10f + 0.10f * h, Spark, Violet, Mathf.Sin(p * Mathf.PI));
                        }
                        break;
                    }
                    case "lava":
                        for (int i = 0; i < 6; i++) { float g = i * 1.05f + t * 0.11f; Lit(s.At + new Vector3(Mathf.Cos(g) * s.Size * 0.6f, 0.2f, -0.5f + Mathf.Sin(g * 1.3f) * s.Size * 0.45f), 1.5f, Glow, new Color(1f, 0.33f, 0.06f), 0.30f * Mathf.Max(0, Mathf.Sin(t * 0.9f + i * 2.1f))); }
                        for (int i = 0; i < (Tier == 0 ? 12 : 34); i++)
                        {
                            float h = Hash(i + 70), h2 = Hash(i + 170), p = Mathf.Repeat(t * (0.16f + 0.14f * h) + h2 * 7f, 1f);   // embers
                            Lit(s.At + new Vector3((h - 0.5f) * 5f + Mathf.Sin(t * 1.4f + i) * 0.5f * p, 0.3f + p * (4f + 4f * h2), (h2 - 0.5f) * 3.6f), 0.07f + 0.09f * h2, Spark, new Color(1f, 0.42f, 0.10f), (1 - p) * Mathf.Clamp01(p * 8f));
                        }
                        break;
                }
            Guide(t, still, Lit);
            if (_krampus && Tier > 0 && !still) Snow(t, R, U, F);
            _cover.Flush(); _light.Flush();
        }

        delegate void Light(Vector3 at, float size, Rect uv, Color c, float a);

        // The town points the way: arrows of cold light set in the stones march from the team to the next thing to do. Gold is
        // kept for rewards: a beam stands over every chest that waits (owner, 2026-12-31: the old gold trail looked like
        // "a misplaced light feature").
        void Guide(float t, bool still, Light Lit)
        {
            var g = Town.Find(Goal);
            if (g != null)
            {
                var path = Town.TrailTo(g); float len = 0; var (px, pz) = path[0];
                for (int i = 1; i <= 24; i++) { var (x, z) = Town.Along(path, i / 24f); len += Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)); (px, pz) = (x, z); }
                const float step = 1.2f; int n = Mathf.Max(3, Mathf.RoundToInt(len / step)); float walk = still ? 0 : Mathf.Repeat(t * 0.55f, 1f);
                for (int i = 0; i < n; i++)
                {
                    float s = (i + walk) / n; var (x, z) = Town.Along(path, s); var (ax, az) = Town.Along(path, Mathf.Min(1, s + 0.02f)); var (bx, bz) = Town.Along(path, Mathf.Max(0, s - 0.02f));
                    var on = new Vector3(ax - bx, 0, az - bz).normalized; var across = new Vector3(on.z, 0, -on.x); var at = new Vector3(x, 0.10f, z);
                    float ends = Mathf.Clamp01(s * n * 0.9f) * Mathf.Clamp01((1 - s) * n * 0.9f), wave = still ? 0.6f : 0.35f + 0.65f * Mathf.Pow(Mathf.Repeat(s - t * 0.45f, 1f), 3f);
                    _cover.Add(at - on * 0.06f, across * 0.80f, on * 0.76f, Arrow, new Color(0.01f, 0.03f, 0.07f, 0.9f * ends));   // cut into the stones, so it reads on bright ones too
                    _cover.Add(at, across * 0.64f, on * 0.60f, Arrow, A(Color.Lerp(Way * 0.62f, new Color(0.86f, 0.97f, 1f), wave), ends)); _light.Add(at, across * 1.5f, on * 1.3f, Glow, A(Way, ends * wave * 0.45f));
                }
                Halo(t, new Vector3(g.X, 0, g.Z - g.Foot * 0.4f), Mathf.Max(2f, g.HalfW), 14, Way, Lit);
            }
            foreach (var c in Chests)
            {
                float beat = still ? 0.8f : 0.8f + 0.2f * Mathf.Sin(t * 2.4f + c.x);
                _light.Add(c + Vector3.up * 3.6f, Vector3.right * 1.7f, Vector3.up * 4.0f, Beam, A(Gold, beat)); _light.Add(c + Vector3.up * 3.6f, Vector3.right * 1.1f, Vector3.up * 4.0f, Beam, A(Gold, beat)); _light.Add(c + Vector3.up * 3.2f, Vector3.right * 0.75f, Vector3.up * 3.6f, Beam, A(Color.white, 0.7f * beat));
                Lit(c + Vector3.up * 0.7f, 2.5f, Glow, Gold, 0.42f * beat); Halo(t, c, 1.0f, 10, Gold, Lit);
            }
        }
        static void Halo(float t, Vector3 at, float r, int n, Color c, Light Lit)
        {
            for (int i = 0; i < n; i++) { float h = Hash(i + r * 31f), p = Mathf.Repeat(t * (0.14f + 0.10f * h) + h * 3f, 1f), a = h * 44f + t * 0.3f; Lit(at + new Vector3(Mathf.Cos(a) * r * (0.7f + 0.4f * h), p * 4.4f, Mathf.Sin(a) * r * 0.7f), 0.10f + 0.10f * h, Spark, c, Mathf.Sin(p * Mathf.PI) * 0.9f); }
        }

        // Krampus month: slow flakes at every depth between the camera and the roofs.
        void Snow(float t, Vector3 R, Vector3 U, Vector3 F)
        {
            int n = Tier == 1 ? 130 : 260; var eye = TownView.Eye;
            for (int i = 0; i < n; i++)
            {
                float a = Hash(i + 0.5f), b = Hash(i + 400.5f), c = Hash(i + 900.5f), d = 14f + 34f * Mathf.Sqrt(a), h = d * Town.TanWide * 0.55f, w = d * Town.TanWide * 1.05f, v = 0.9f + 0.6f * c;
                float y = h - Mathf.Repeat(t * v + b * 97f, 2f * h), x = Mathf.Repeat(c * 211f + t * 0.35f + 0.5f * Mathf.Sin(t * 0.7f + i), 2f * w) - w;
                _cover.Add(eye + F * d + R * x + U * y, R * 0.075f, U * 0.075f, Flake, new Color(0.86f, 0.91f, 1f, 0.45f + 0.4f * b));
            }
        }
    }
}
