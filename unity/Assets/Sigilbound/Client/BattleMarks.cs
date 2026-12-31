// What heavy blows leave on the ground: cracked, sooty patches that stay for a few turns (Core/HitFeel: how many, how long, how
// big). All of them are quads in one mesh with one material, on the arena's own root, so they go when the arena goes. Drawn with
// the opaque scene, after the ground and the units and before the sky, so an effect or a cast circle always lies on top.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class BattleMarks : MonoBehaviour
    {
        struct Mark { public Vector3 P; public float R, Turn, At; public Color C; }
        const float Lift = 0.022f;
        static Texture2D _tex; static Material _mat; static BattleMarks _i;
        readonly Mark[] _marks = new Mark[HitFeel.MarksMax]; int _next, _n;
        Mesh _mesh; MeshRenderer _r; readonly Vector3[] _v = new Vector3[HitFeel.MarksMax * 4]; readonly Color[] _c = new Color[HitFeel.MarksMax * 4];

        public static void Add(Transform arena, Vector3 at, Element el, bool ult)
        {
            int tier = Quality.I != null ? Quality.I.Tier : 2;
            if (arena == null || HitFeel.Marks(tier) == 0) return;
            if (_i == null) { var go = new GameObject("BattleMarks"); go.transform.SetParent(arena, false); _i = go.AddComponent<BattleMarks>(); }
            _i.Put(at, el, ult);
        }

        void Awake()
        {
            if (_tex == null)
            {
                const int n = 128; var crack = FxTextures.Crack(n); var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) * 2 - 1, w = y / (n - 1f) * 2 - 1, d = Mathf.Sqrt(u * u + w * w);
                    float soot = 0.42f * Mathf.Pow(Mathf.Clamp01(1 - d * 1.05f), 0.8f) * (0.55f + 0.9f * Mathf.PerlinNoise(u * 4 + 9, w * 4 + 5));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(Mathf.Max(soot, crack[(y * n + x) * 4 + 3] * 0.95f))));
                }
                _tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "BattleMark", wrapMode = TextureWrapMode.Clamp };
                _tex.SetPixels32(px); _tex.Apply(true, true);
            }
            if (_mat == null) _mat = new Material(Shader.Find("Sprites/Default")) { name = "BattleMark", mainTexture = _tex, renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry + 60 };
            int k = HitFeel.MarksMax; var uv = new Vector2[k * 4]; var t = new int[k * 6];
            for (int i = 0; i < k; i++)
            {
                int o = i * 4, q = i * 6; uv[o] = Vector2.zero; uv[o + 1] = Vector2.up; uv[o + 2] = Vector2.one; uv[o + 3] = Vector2.right;
                t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o; t[q + 4] = o + 2; t[q + 5] = o + 3;
            }
            _mesh = new Mesh { name = "BattleMarks", vertices = _v, uv = uv, triangles = t }; _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _r = gameObject.AddComponent<MeshRenderer>(); _r.sharedMaterial = _mat; _r.receiveShadows = false; _r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_i == this) _i = null; }

        void Put(Vector3 at, Element el, bool ult)
        {
            float r = (float)(ult ? HitFeel.MarkSizeUlt : HitFeel.MarkSize);
            int slot = -1;   // a blow on an old mark renews it: foes stand still, and eight layers would be one black blot
            for (int i = 0; i < _n; i++) if ((_marks[i].P - at).sqrMagnitude < HitFeel.MarkNear * HitFeel.MarkNear) { slot = i; r = Mathf.Max(r, _marks[i].R); }
            if (slot < 0) { slot = _next; _next = (_next + 1) % _marks.Length; _n = Mathf.Min(_n + 1, _marks.Length); }
            var tint = SkillFx.Of(el).Main; tint /= Mathf.Max(0.01f, tint.maxColorComponent);
            var c = Color.Lerp(new Color(0.035f, 0.03f, 0.03f), tint * 0.16f, 0.5f); c.a = 0.85f;
            _marks[slot] = new Mark { P = new Vector3(at.x, Lift, at.z), R = r, Turn = Random.value * Mathf.PI * 2, At = Time.time, C = c };
        }

        void LateUpdate()
        {
            bool any = false;
            for (int i = 0; i < _n; i++)
            {
                var m = _marks[i]; float a = (float)HitFeel.MarkAlpha(Time.time - m.At); any |= a > 0;
                float s = Mathf.Sin(m.Turn) * m.R, k = Mathf.Cos(m.Turn) * m.R; int o = i * 4; var c = m.C; c.a *= a;
                _v[o] = m.P + new Vector3(-k + s, 0, -s - k); _v[o + 1] = m.P + new Vector3(-k - s, 0, -s + k);
                _v[o + 2] = m.P + new Vector3(k - s, 0, s + k); _v[o + 3] = m.P + new Vector3(k + s, 0, s - k);
                _c[o] = _c[o + 1] = _c[o + 2] = _c[o + 3] = c;
            }
            _r.enabled = any;
            if (!any) return;
            _mesh.vertices = _v; _mesh.colors = _c; _mesh.bounds = new Bounds(Vector3.zero, new Vector3(40, 1, 40));
        }
    }
}
