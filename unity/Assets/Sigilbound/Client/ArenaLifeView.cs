// The arenas' small creatures in the game (Core/ArenaLife has who lives where). All of a stage's creatures and their ground
// shadows are ONE mesh, posed on the processor each frame (at most six creatures of about 150 corners) and drawn in one draw
// with one small shader (Shaders/SigilArenaLife). No textures, no rigs, no renderer per wing. Low builds none.
//   Perch: a bird hops and pecks at the lane's edge; a heavy blow (Vfx.Shake) sends it up and away, and it comes back.
//   Glide: gulls, hawks, crows and bats circle low over the far field; their shadow crosses the ground.
//   Flutter: butterflies, moths, dragonflies.   Crawl: crabs, frogs, lizards, salamanders.
// Lives under the scenery root: it stops when the scenery is hidden and goes with it.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class ArenaLifeView : MonoBehaviour
    {
        // What a corner belongs to, for the pose: the body, a wing's inner or outer half (sign of x = side), the tail of a crawler.
        enum Part : byte { Body, Inner, Outer, Tail, Leg }
        sealed class Shape
        {
            public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Color32> C = new List<Color32>();
            public readonly List<Part> K = new List<Part>(); public readonly List<int> T = new List<int>();
            public float WingRoot, Elbow, Shadow = 0.2f, Stand;   // where the wing starts and bends (x); the shadow's radius; the belly's height standing
        }
        sealed class Creature { public CritterSpot S; public Shape M; public int V0; public float Startled = -1000f; public Vector3 Now; }

        const int Rim = 8;   // a shadow: its middle and a ring of eight
        static ArenaLifeView _live;
        static Shader _shader; static Material _mat;

        SceneLayout _layout; readonly List<Creature> _all = new List<Creature>();
        Mesh _mesh; Vector3[] _v, _n; Color32[] _c;

        public static int Count => _live != null && _live.isActiveAndEnabled ? _live._all.Count : 0;
        // The creatures with their places, for their calls (null when there are none).
        public static IEnumerable<(CritterKind Kind, Vector3 At)> Now
        {
            get { if (Count > 0) foreach (var c in _live._all) yield return (c.S.Kind, _live.transform.TransformPoint(c.Now)); }
        }

        public static ArenaLifeView Build(Transform root, SceneLayout layout)
        {
            var spots = ArenaLife.Critters(layout);
            if (spots.Count == 0) return null;
            if (_shader == null) _shader = Shader.Find("Sigilbound/ArenaLife");
            if (_shader == null || !_shader.isSupported) return null;   // no creatures rather than magenta ones
            if (_mat == null) _mat = new Material(_shader) { name = "ArenaLife" };
            var go = new GameObject("ArenaLife"); go.transform.SetParent(root, false); go.AddComponent<SceneryMoves>();
            var v = go.AddComponent<ArenaLifeView>(); v._layout = layout; v.Make(spots);
            return _live = v;
        }

        // A blow shook the ground: the birds nearby go up, each a moment after the other.
        public static void Startle(float force)
        {
            if (force < 0.18f || Count == 0) return;
            foreach (var c in _live._all)
                if (c.S.Way == CritterWay.Perch && Time.time - c.Startled > (float)(ArenaLife.FlyOff + ArenaLife.StayAway + ArenaLife.FlyBack))
                    c.Startled = Time.time + Mathf.Repeat(c.S.Phase, 1f) * 0.3f;
        }

        void Make(List<CritterSpot> spots)
        {
            var tint = _layout.Biome != null ? Palette.Hex(_layout.Biome.MoteColor) : Color.white;
            int verts = 0, tris = 0;
            foreach (var s in spots) { var m = Model(s, tint); _all.Add(new Creature { S = s, M = m, V0 = verts }); verts += m.P.Count + Rim + 1; tris += m.T.Count + Rim * 3; }
            _v = new Vector3[verts]; _n = new Vector3[verts]; _c = new Color32[verts];
            var t = new List<int>(tris);
            foreach (var c in _all)   // shadows first, so a creature is drawn over its own
            {
                int m = c.V0 + c.M.P.Count;
                for (int i = 0; i < Rim; i++) { t.Add(m); t.Add(m + 1 + (i + 1) % Rim); t.Add(m + 1 + i); }
            }
            foreach (var c in _all) { foreach (int i in c.M.T) t.Add(c.V0 + i); for (int i = 0; i < c.M.C.Count; i++) _c[c.V0 + i] = c.M.C[i]; }
            for (int i = 0; i < verts; i++) _n[i] = Vector3.up;
            Pose(Time.time);
            _mesh = new Mesh { name = "ArenaLife" }; _mesh.MarkDynamic();
            _mesh.vertices = _v; _mesh.normals = _n; _mesh.colors32 = _c; _mesh.SetTriangles(t, 0, false);
            _mesh.bounds = new Bounds(new Vector3(0, 4, 4), new Vector3(60, 24, 60));
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_live == this) _live = null; }

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;   // paused
            Pose(Time.time);
            _mesh.vertices = _v; _mesh.normals = _n; _mesh.colors32 = _c;
        }

        // ---------- poses ----------
        static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x * 12.9898f) * 43758.547f, 1f);
        void Pose(float t)
        {
            foreach (var c in _all)
            {
                var s = c.S; float ph = s.Phase, inner = 0, outer = 0, fold = 0, wag = 0, legs = 1;
                Vector3 p = new Vector3(s.X, s.Y, s.Z), look = Vector3.forward; float bank = 0, pitch = 0, size = 1;
                switch (s.Way)
                {
                    case CritterWay.Glide:
                    {
                        bool bat = s.Kind == CritterKind.Bat; float speed = bat ? 2.6f : s.Kind == CritterKind.Hawk ? 1.7f : 2.0f, dir = ph % 2 < 1 ? 1 : -1, a = t * speed / s.Range * dir + ph;
                        p += new Vector3(Mathf.Cos(a) * s.Range * 1.35f, 0.3f * Mathf.Sin(t * 0.8f + ph) + (bat ? 0.18f * Mathf.Sin(t * 3.1f + ph) : 0), Mathf.Sin(a) * s.Range * 0.8f);
                        look = new Vector3(-Mathf.Sin(a) * 1.35f, 0, Mathf.Cos(a) * 0.8f) * dir; bank = 16f * dir;
                        // a few beats, then a long glide on spread wings
                        float beat = bat ? 1f : Mathf.Lerp(0.06f, 1f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.7f, Mathf.Sin(t * 0.7f + ph)))), w = bat ? 15f : 8.5f;
                        inner = 6f + 30f * beat * Mathf.Sin(t * w + ph); outer = -8f + 24f * beat * Mathf.Sin(t * w + ph - 0.9f); legs = 0;
                        break;
                    }
                    case CritterWay.Perch:
                    {
                        float away = (float)ArenaLife.Away(t - c.Startled, out bool rising);
                        var outward = new Vector3(s.X, 0, s.Z - 1f); if (outward.sqrMagnitude < 0.01f) outward = Vector3.right; outward.Normalize();
                        if (away > 0.001f)
                        {
                            if (away >= 0.999f) { size = 0; break; }
                            float e = away * away * 0.6f + away * 0.4f;
                            var side = Vector3.Cross(Vector3.up, outward) * Mathf.Sin(away * 3f + ph) * 1.2f;
                            p += outward * (10f * e) + Vector3.up * (6.5f * Mathf.Sqrt(away) * away + 0.6f * Mathf.Sin(Mathf.Clamp01(away * 4f) * Mathf.PI * 0.5f)) + side * away;
                            look = rising ? outward : -outward; pitch = rising ? -22f : 12f; legs = 0;
                            inner = 8f + 48f * Mathf.Sin(t * 26f + ph); outer = 34f * Mathf.Sin(t * 26f + ph - 0.8f);
                            break;
                        }
                        // hops from spot to spot, pecks in between
                        float beatLen = s.Kind == CritterKind.Songbird ? 1.5f : 2.6f, cyc = t / beatLen + ph; int k = Mathf.FloorToInt(cyc); float u = cyc - k, hop = Mathf.Clamp01(u / (s.Kind == CritterKind.Songbird ? 0.16f : 0.2f));
                        Vector3 At(int i) => new Vector3((Hash(i + ph) - 0.5f) * 2f, 0, (Hash(i * 1.7f + ph + 3f) - 0.5f) * 2f) * s.Range;
                        Vector3 from = At(k - 1), to = At(k); p += Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, hop)) + Vector3.up * Mathf.Sin(hop * Mathf.PI) * 0.09f;
                        look = to - from; if (look.sqrMagnitude < 1e-4f) look = Vector3.right;
                        bool pecks = Hash(k * 2.3f + ph) > 0.4f; float q = Mathf.InverseLerp(0.4f, 0.85f, u);
                        pitch = pecks && q > 0 && q < 1 ? 42f * Mathf.Abs(Mathf.Sin(q * Mathf.PI * 2f)) : -6f; fold = 1;
                        break;
                    }
                    case CritterWay.Flutter:
                    {
                        float dart = s.Kind == CritterKind.Dragonfly ? 1.9f : 1f, x = t * 0.9f * dart + ph, z = t * 0.7f * dart + ph * 1.3f;
                        p += new Vector3(Mathf.Sin(x) * s.Range, 0.16f * Mathf.Sin(t * 2.3f + ph) + 0.05f * Mathf.Sin(t * 7f + ph), Mathf.Cos(z) * s.Range);
                        look = new Vector3(Mathf.Cos(x) * 0.9f, 0, -Mathf.Sin(z) * 0.7f);
                        inner = s.Kind == CritterKind.Dragonfly ? 18f * Mathf.Sin(t * 70f) : 18f + 58f * Mathf.Sin(t * 17f + ph); pitch = -14f; legs = 0;
                        break;
                    }
                    default:
                    {
                        if (s.Kind == CritterKind.Crab)
                        {
                            // a dash sideways, a pause, a dash back
                            float u = Mathf.Repeat(t * 0.22f + ph, 1f), side = u < 0.18f ? Mathf.SmoothStep(0, 1, u / 0.18f) : u < 0.5f ? 1 : u < 0.68f ? 1 - Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.18f) : 0;
                            bool runs = u < 0.18f || (u >= 0.5f && u < 0.68f); var face = Quaternion.Euler(0, ph * 57f, 0);
                            p += face * Vector3.right * ((side - 0.5f) * s.Range * 2f) + Vector3.up * (runs ? 0.012f * Mathf.Abs(Mathf.Sin(t * 30f)) : 0); look = face * Vector3.forward; wag = runs ? 14f * Mathf.Sin(t * 34f) : 0;
                        }
                        else if (s.Kind == CritterKind.Frog)
                        {
                            float cyc = t / 2.9f + ph; int k = Mathf.FloorToInt(cyc); float u = cyc - k, h = u > 0.84f ? (u - 0.84f) / 0.16f : 0, a0 = k * 1.3f, a1 = a0 + 1.3f, a = Mathf.Lerp(a0, a1, h);
                            p += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * s.Range + Vector3.up * Mathf.Sin(h * Mathf.PI) * 0.24f;
                            look = new Vector3(-Mathf.Sin(a1 - 0.6f), 0, Mathf.Cos(a1 - 0.6f)); pitch = h > 0 ? -28f * Mathf.Cos(h * Mathf.PI) : -10f; size = 1f + 0.03f * Mathf.Sin(t * 5f);
                        }
                        else
                        {
                            // lizards and salamanders: a quick run, a long still wait
                            float cyc = t / 3.4f + ph; int k = Mathf.FloorToInt(cyc); float u = cyc - k, run = Mathf.SmoothStep(0, 1, Mathf.Clamp01(u / (s.Kind == CritterKind.Lizard ? 0.16f : 0.5f)));
                            Vector3 At(int i) => new Vector3((Hash(i + ph) - 0.5f) * 2f, 0, (Hash(i * 1.7f + ph + 3f) - 0.5f) * 2f) * s.Range;
                            Vector3 from = At(k - 1), to = At(k); p += Vector3.Lerp(from, to, run); look = to - from; if (look.sqrMagnitude < 1e-4f) look = Vector3.right;
                            wag = run > 0 && run < 1 ? 26f * Mathf.Sin(t * 24f) : 7f * Mathf.Sin(t * 1.5f);
                        }
                        break;
                    }
                }
                if (s.Way == CritterWay.Flutter) size *= 1.6f; else if (s.Kind == CritterKind.Lizard || s.Kind == CritterKind.Frog || s.Kind == CritterKind.Crab) size *= 1.25f;   // read on a phone
                c.Now = p;
                Write(c, p, look, bank, pitch, size, inner, outer, fold, wag, legs);
            }
        }

        void Write(Creature c, Vector3 p, Vector3 look, float bank, float pitch, float size, float inner, float outer, float fold, float wag, float legs)
        {
            var m = c.M; var rot = Quaternion.LookRotation(look.normalized) * Quaternion.Euler(pitch, 0, -bank);
            bool grounded = legs > 0;
            var body = p + Vector3.up * (grounded ? m.Stand : 0);
            // wings: up is positive on both sides; folded they lie back along the body
            float si = Mathf.Sin(inner * Mathf.Deg2Rad), ci = Mathf.Cos(inner * Mathf.Deg2Rad), so = Mathf.Sin((inner + outer) * Mathf.Deg2Rad), co = Mathf.Cos((inner + outer) * Mathf.Deg2Rad);
            float arm = m.Elbow - m.WingRoot;
            for (int i = 0; i < m.P.Count; i++)
            {
                Vector3 v = m.P[i], n = m.N[i]; var k = m.K[i];
                if (k == Part.Inner || k == Part.Outer)
                {
                    float side = v.x < 0 ? -1 : 1, x = Mathf.Abs(v.x) - m.WingRoot;
                    if (fold > 0) { v = new Vector3(side * (m.WingRoot + 0.012f + x * 0.06f), v.y + 0.01f - x * 0.05f, v.z * 0.55f - x * 0.5f); n = new Vector3(side * 0.7f, 0.7f, 0); }
                    else if (k == Part.Inner) { v = new Vector3(side * (m.WingRoot + x * ci), v.y + x * si, v.z); n = new Vector3(-side * si, ci, 0); }
                    else { float far = x - arm; v = new Vector3(side * (m.WingRoot + arm * ci + far * co), v.y + arm * si + far * so, v.z); n = new Vector3(-side * so, co, 0); }
                }
                else if (k == Part.Tail && v.z < 0) { float a = wag * Mathf.Deg2Rad * Mathf.Clamp01(-v.z * 5f); v = new Vector3(v.x + Mathf.Sin(a) * v.z, v.y, v.z * Mathf.Cos(a)); }
                else if (k == Part.Leg && !grounded) v = new Vector3(v.x, 0, 0);
                if (k == Part.Leg && grounded) { _v[c.V0 + i] = p + Quaternion.LookRotation(look.normalized) * v * size; _n[c.V0 + i] = Vector3.up; continue; }
                _v[c.V0 + i] = body + rot * (v * size); _n[c.V0 + i] = rot * n;
            }
            // the shadow, on the ground under it: wide and faint from high up, gone once the bird is
            int s0 = c.V0 + m.P.Count; float g = _layout.Height(p.x, p.z), high = Mathf.Max(0, p.y - g);
            float r = size <= 0 ? 0 : m.Shadow * (1f + high * 0.12f), dark = Mathf.Lerp(0.36f, 0.2f, Mathf.Clamp01(high / 3.5f)) * Mathf.Clamp01(3f - high * 0.5f);
            var flat = Quaternion.LookRotation(new Vector3(look.x, 0, look.z).normalized);
            _v[s0] = new Vector3(p.x, g + 0.025f, p.z); _c[s0] = new Color32(0, 0, 0, (byte)(dark * 255));
            float wide = grounded || m.Elbow <= 0 ? 0.8f : 1.5f;   // spread wings cast a wide shadow
            for (int i = 0; i < Rim; i++)
            {
                float a = i * Mathf.PI * 2f / Rim;
                _v[s0 + 1 + i] = new Vector3(p.x, g + 0.025f, p.z) + flat * new Vector3(Mathf.Cos(a) * r * wide, 0, Mathf.Sin(a) * r); _c[s0 + 1 + i] = new Color32(0, 0, 0, 0);
            }
        }

        // ---------- the creatures ----------
        static Color32 Lit(string hex) { var c = Palette.Hex(hex).linear; return new Color(c.r, c.g, c.b, 1f); }
        static Color32 Glows(Color c) { c = c.linear; return new Color(c.r, c.g, c.b, 0.5f); }

        static void Ball(Shape m, Vector3 at, Vector3 r, Color32 top, Color32 under, Part part = Part.Body, int around = 7, int rows = 4)
        {
            int b = m.P.Count;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x < around; x++)
                {
                    float v = y / (float)rows * Mathf.PI, u = x * Mathf.PI * 2f / around;
                    var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Sin(v) * Mathf.Sin(u), Mathf.Cos(v));   // poles along the body
                    m.P.Add(at + Vector3.Scale(d, r)); m.N.Add(new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized); m.C.Add(d.y < -0.25f ? under : top); m.K.Add(part);
                }
            for (int y = 0; y < rows; y++) for (int x = 0; x < around; x++)
            {
                int a = b + y * around + x, a1 = b + y * around + (x + 1) % around;
                m.T.Add(a); m.T.Add(a + around); m.T.Add(a1); m.T.Add(a1); m.T.Add(a + around); m.T.Add(a1 + around);
            }
        }
        static void Quad(Shape m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color32 near, Color32 far, Part part)
        {
            int i = m.P.Count;
            foreach (var p in new[] { a, b, c, d }) { m.P.Add(p); m.N.Add(n); m.K.Add(part); }
            m.C.Add(near); m.C.Add(far); m.C.Add(far); m.C.Add(near);
            m.T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        // Both wings: an inner and an outer panel each, the tip narrower and swept back.
        static void Wings(Shape m, float root, float elbow, float tip, float chord, float sweep, float y, float z, Color32 near, Color32 far)
        {
            m.WingRoot = root; m.Elbow = elbow;
            foreach (float s in new[] { 1f, -1f })
            {
                Quad(m, new Vector3(s * root, y, z + chord * 0.5f), new Vector3(s * elbow, y, z + chord * 0.62f), new Vector3(s * elbow, y, z - chord * 0.42f), new Vector3(s * root, y, z - chord * 0.5f), Vector3.up, near, near, Part.Inner);
                Quad(m, new Vector3(s * elbow, y, z + chord * 0.62f), new Vector3(s * tip, y, z + chord * 0.1f - sweep), new Vector3(s * tip * 0.96f, y, z - chord * 0.12f - sweep), new Vector3(s * elbow, y, z - chord * 0.42f), Vector3.up, near, far, Part.Outer);
            }
        }
        static void Legs(Shape m, float x, float height, Color32 c)
        {
            m.Stand = height;
            foreach (float s in new[] { 1f, -1f })
                Quad(m, new Vector3(s * x - 0.006f, 0, 0), new Vector3(s * x + 0.006f, 0, 0), new Vector3(s * x + 0.006f, height * 1.3f, 0), new Vector3(s * x - 0.006f, height * 1.3f, 0), Vector3.forward, c, c, Part.Leg);
        }
        static Shape Bird(float k, string back, string belly, string head, string wing, string tips, string beak, float span, float chord, float shadow)
        {
            var m = new Shape { Shadow = shadow };
            Ball(m, Vector3.zero, new Vector3(0.24f, 0.25f, 0.5f) * k, Lit(back), Lit(belly));
            Ball(m, new Vector3(0, 0.17f, 0.46f) * k, new Vector3(0.17f, 0.17f, 0.19f) * k, Lit(head), Lit(belly), Part.Body, 6, 3);
            Ball(m, new Vector3(0, 0.15f, 0.68f) * k, new Vector3(0.045f, 0.045f, 0.15f) * k, Lit(beak), Lit(beak), Part.Body, 4, 2);
            Quad(m, new Vector3(-0.09f, 0.06f, -0.38f) * k, new Vector3(-0.17f, 0.05f, -0.92f) * k, new Vector3(0.17f, 0.05f, -0.92f) * k, new Vector3(0.09f, 0.06f, -0.38f) * k, Vector3.up, Lit(back), Lit(tips), Part.Body);
            Wings(m, 0.16f * k, 0.16f * k + span * 0.45f, 0.16f * k + span, chord, chord * 0.35f, 0.1f * k, 0.05f * k, Lit(wing), Lit(tips));
            Legs(m, 0.09f * k, 0.3f * k, Lit(beak));
            return m;
        }

        static Shape Model(CritterSpot s, Color tint)
        {
            int pick = Mathf.FloorToInt(s.Phase) % 3; Shape m;
            switch (s.Kind)
            {
                case CritterKind.Songbird:
                    return pick == 0 ? Bird(0.3f, "#6b5138", "#d9772f", "#6b5138", "#59432f", "#3d2e22", "#3a3026", 0.34f, 0.19f, 0.19f)
                         : pick == 1 ? Bird(0.3f, "#4a7fb8", "#e8c39a", "#3f6fa6", "#3f6a9a", "#28405e", "#3a3026", 0.34f, 0.19f, 0.19f)
                                     : Bird(0.3f, "#8a7a3e", "#e9cf5a", "#a08c3c", "#6b6032", "#3c3622", "#3a3026", 0.34f, 0.19f, 0.19f);
                case CritterKind.Crow: return Bird(0.42f, "#3d4258", "#2a2c3a", "#474c66", "#454b63", "#23263a", "#8a8478", 0.64f, 0.33f, 0.3f);
                case CritterKind.Gull: return Bird(0.36f, "#e8e9e6", "#ffffff", "#ffffff", "#aeb6be", "#2f3338", "#e8a22c", 0.72f, 0.24f, 0.28f);
                case CritterKind.Hawk: return Bird(0.42f, "#7a5634", "#d8bd93", "#8f6a42", "#83603c", "#3a2a1c", "#d9a53a", 0.86f, 0.36f, 0.36f);
                case CritterKind.Bat:
                    m = new Shape { Shadow = 0.2f };
                    Ball(m, Vector3.zero, new Vector3(0.05f, 0.05f, 0.1f), Lit("#3a2c38"), Lit("#4c3a44"), Part.Body, 6, 3);
                    Wings(m, 0.03f, 0.2f, 0.42f, 0.22f, 0.02f, 0.02f, 0, Lit("#4a3644"), Lit("#2c2029"));
                    return m;
                case CritterKind.Butterfly:
                case CritterKind.Moth:
                {
                    bool moth = s.Kind == CritterKind.Moth; m = new Shape { Shadow = 0.09f };
                    var near = moth ? Glows(tint * 0.75f) : Lit(new[] { "#f0862a", "#5a9be8", "#f4ead0" }[pick]); var far = moth ? Glows(tint * 0.4f) : Lit(new[] { "#7a2f12", "#1f3f8a", "#d8a63a" }[pick]);
                    Ball(m, Vector3.zero, new Vector3(0.012f, 0.012f, 0.06f), Lit("#2a211c"), Lit("#2a211c"), Part.Body, 4, 2);
                    m.WingRoot = 0.008f; m.Elbow = 1f;
                    foreach (float d in new[] { 1f, -1f })
                    {
                        Quad(m, new Vector3(d * 0.008f, 0, 0.03f), new Vector3(d * 0.12f, 0, 0.11f), new Vector3(d * 0.13f, 0, 0.01f), new Vector3(d * 0.008f, 0, 0), Vector3.up, near, far, Part.Inner);
                        Quad(m, new Vector3(d * 0.008f, 0, 0), new Vector3(d * 0.1f, 0, -0.01f), new Vector3(d * 0.075f, 0, -0.09f), new Vector3(d * 0.008f, 0, -0.03f), Vector3.up, near, far, Part.Inner);
                    }
                    return m;
                }
                case CritterKind.Dragonfly:
                    m = new Shape { Shadow = 0.09f };
                    Ball(m, new Vector3(0, 0, 0.05f), new Vector3(0.022f, 0.022f, 0.04f), Lit("#2f9d8e"), Lit("#1f6d78"), Part.Body, 5, 3);
                    Ball(m, new Vector3(0, 0, -0.09f), new Vector3(0.01f, 0.01f, 0.12f), Lit("#2fb0a0"), Lit("#1f6d78"), Part.Body, 4, 3);
                    m.WingRoot = 0.012f; m.Elbow = 1f;
                    foreach (float d in new[] { 1f, -1f }) foreach (float z in new[] { 0.05f, 0.01f })
                        Quad(m, new Vector3(d * 0.012f, 0.012f, z + 0.012f), new Vector3(d * 0.17f, 0.012f, z + 0.03f), new Vector3(d * 0.17f, 0.012f, z), new Vector3(d * 0.012f, 0.012f, z - 0.012f), Vector3.up, Lit("#bfe6e2"), Lit("#e8fbf8"), Part.Inner);
                    return m;
                case CritterKind.Crab:
                    m = new Shape { Shadow = 0.17f, Stand = 0.07f };
                    Ball(m, Vector3.zero, new Vector3(0.14f, 0.055f, 0.1f), Lit("#c9562a"), Lit("#e8b98a"), Part.Body, 8, 4);
                    foreach (float d in new[] { 1f, -1f })
                    {
                        Ball(m, new Vector3(d * 0.14f, 0.01f, 0.1f), new Vector3(0.04f, 0.03f, 0.055f), Lit("#dc6a32"), Lit("#e8b98a"), Part.Body, 5, 3);
                        Ball(m, new Vector3(d * 0.035f, 0.06f, 0.075f), Vector3.one * 0.014f, Lit("#1c1512"), Lit("#1c1512"), Part.Body, 4, 2);
                        for (int i = 0; i < 3; i++) { float z = 0.045f - i * 0.05f; Quad(m, new Vector3(d * 0.11f, 0.01f, z + 0.01f), new Vector3(d * 0.22f, -0.065f, z + 0.008f - i * 0.012f), new Vector3(d * 0.22f, -0.065f, z - 0.008f - i * 0.012f), new Vector3(d * 0.11f, 0.01f, z - 0.01f), Vector3.up, Lit("#b84a24"), Lit("#8a3418"), Part.Body); }
                    }
                    return m;
                case CritterKind.Frog:
                    m = new Shape { Shadow = 0.13f, Stand = 0.055f };
                    Ball(m, Vector3.zero, new Vector3(0.08f, 0.055f, 0.11f), Lit("#5f9a32"), Lit("#d6d79a"), Part.Body, 7, 4);
                    foreach (float d in new[] { 1f, -1f })
                    {
                        Ball(m, new Vector3(d * 0.04f, 0.055f, 0.06f), Vector3.one * 0.022f, Lit("#e8c840"), Lit("#e8c840"), Part.Body, 5, 3);
                        Ball(m, new Vector3(d * 0.085f, -0.02f, -0.05f), new Vector3(0.03f, 0.03f, 0.065f), Lit("#4f8429"), Lit("#8fae5a"), Part.Body, 5, 3);
                    }
                    return m;
                default:
                {
                    bool ember = s.Kind == CritterKind.Salamander; m = new Shape { Shadow = 0.14f, Stand = 0.045f };
                    var top = ember ? Glows(new Color(1f, 0.42f, 0.1f)) : Lit(new[] { "#a8793f", "#5f8f7a", "#b0603a" }[pick]); var low = ember ? Glows(new Color(0.55f, 0.1f, 0.03f)) : Lit("#d9c08c");
                    Ball(m, Vector3.zero, new Vector3(0.05f, 0.036f, 0.12f), top, low, Part.Body, 6, 4);
                    Ball(m, new Vector3(0, 0.012f, 0.14f), new Vector3(0.036f, 0.028f, 0.05f), top, low, Part.Body, 6, 3);
                    Ball(m, new Vector3(0, -0.01f, -0.2f), new Vector3(0.022f, 0.02f, 0.16f), top, low, Part.Tail, 5, 5);
                    foreach (float d in new[] { 1f, -1f }) foreach (float z in new[] { 0.07f, -0.07f })
                        Quad(m, new Vector3(d * 0.035f, 0, z + 0.013f), new Vector3(d * 0.11f, -0.04f, z + 0.03f), new Vector3(d * 0.11f, -0.04f, z + 0.005f), new Vector3(d * 0.035f, 0, z - 0.013f), Vector3.up, top, low, Part.Body);
                    return m;
                }
            }
        }
    }
}
