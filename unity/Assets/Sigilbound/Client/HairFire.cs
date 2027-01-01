// Flames in a hero's hair (Ashmira, owner 2027-01-01: golden blonde tips "and visual effects of flames"). Two halves:
// the painted shader burns on the hair itself (_HairFire, HeroModels.HairFireOf), and this component lets small flames and sparks
// rise off the hair's ends, from her hair chains' last joints, wherever she is drawn (battle, hero page, Home).
// Not on Low, not on Hollow copies, out when she falls. The Ember Queen burns higher.
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class HairFire : MonoBehaviour
    {
        const int MaxFlames = 48, MaxSparks = 24;
        const float FlamesPerSecond = 40f, SparksPerSecond = 7f, QueenHeat = 1.5f;
        static Material _flameMat, _sparkMat;
        readonly List<Transform> _ends = new List<Transform>();   // pairs: a chain's fourth and last joint
        Vector3 _was; ParticleSystem _flames, _sparks; Renderer _body; Transform _holder, _queen; float _oweFlame, _oweSpark; bool _out;

        public void Init(Transform holder)
        {
            _holder = holder; _body = holder.GetComponentInChildren<SkinnedMeshRenderer>(true); _queen = BodyShaper.Find(holder, HeroForms.Form2Bone);
            for (int c = 40; c <= 45; c++)
            {
                var a = BodyShaper.Find(holder, $"sb_{c}_3"); var b = BodyShaper.Find(holder, $"sb_{c}_4");
                if (a != null && b != null) { _ends.Add(a); _ends.Add(b); }
            }
            if (_ends.Count == 0) { enabled = false; return; }
            if (_flameMat == null) _flameMat = new Material(Shader.Find("Sprites/Default")) { name = "HairFlame", mainTexture = Tongues() };
            if (_sparkMat == null) _sparkMat = new Material(Shader.Find("Sprites/Default")) { name = "HairSpark", mainTexture = Dot() };
            _flames = Make("HairFlames", _flameMat, MaxFlames); _sparks = Make("HairSparks", _sparkMat, MaxSparks);
            var ts = _flames.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = 4; ts.numTilesY = 4;
            ts.animation = ParticleSystemAnimationType.WholeSheet; ts.cycleCount = 1; ts.startFrame = new ParticleSystem.MinMaxCurve(0, 0.999f);
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 0.6f));
            var nz = _sparks.noise; nz.enabled = true; nz.strength = 0.25f; nz.frequency = 1.5f; nz.quality = ParticleSystemNoiseQuality.Low;
        }

        // One licking tongue of fire, sixteen frames that loop: her spell fire (Fx/Ashmira/flame) stands on a flat bed of embers, which hung in the air as little discs.
        static Texture2D Tongues()
        {
            const int g = 4, n = 48; var px = new Color32[g * n * g * n];
            for (int f = 0; f < g * g; f++)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float ph = f * Mathf.PI * 2 / (g * g), v = (y + 0.5f) / n, u = (x + 0.5f) / n * 2 - 1;
                        float mid = v * (0.30f * Mathf.Sin(v * 5.2f - ph) + 0.10f * Mathf.Sin(v * 11f - ph * 2));
                        float half = 0.46f * Mathf.Pow(Mathf.Clamp01(v * 5f), 0.6f) * Mathf.Pow(Mathf.Clamp01(1 - v / 0.97f), 0.85f) * (1 + 0.22f * Mathf.Sin(v * 13f - ph * 2 + Mathf.Sign(u - mid)));
                        float d = half > 1e-3f ? Mathf.Clamp01(1 - Mathf.Abs(u - mid) / half) : 0, heat = Mathf.Clamp01(d * (1.35f - v));
                        var c = Color.Lerp(Color.Lerp(new Color(0.86f, 0.16f, 0.03f), new Color(1f, 0.52f, 0.08f), Mathf.Clamp01(heat * 2.4f)), new Color(1f, 0.88f, 0.48f), Mathf.Clamp01(heat * 2.2f - 0.8f));
                        c.a = Mathf.SmoothStep(0, 1, d * 2.2f) * 0.92f;
                        px[((g - 1 - f / g) * n + y) * g * n + f % g * n + x] = c;
                    }
            var t = new Texture2D(g * n, g * n, TextureFormat.RGBA32, true) { name = "HairTongues", wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(true, true);
            return t;
        }
        static Texture2D Dot()
        {
            const int n = 32; var a = FxTextures.Dot(n); var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a[i * 4 + 3]) * 255));
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "HairSparkDot", wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
        ParticleSystem Make(string name, Material mat, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.layer = _body != null ? _body.gameObject.layer : gameObject.layer;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Shape;   // sizes are in world metres, whatever the model's scale
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, 0.55f, 0.3f), 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.3f, 1), new Keyframe(1, 0.45f)));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // She has fallen (CharacterView): the flames already in the air burn out by themselves.
        public void Out() => _out = true;

        void LateUpdate()
        {
            if (_out || _flames == null || _body == null || !_body.enabled || _body.forceRenderingOff || (Quality.I != null && Quality.I.Tier == 0)) return;
            float heat = _queen != null && _queen.localScale.x > 0.5f ? QueenHeat : 1f, s = _holder.lossyScale.y, dt = Mathf.Min(Time.deltaTime, 0.1f);
            // moved in one step (a cut to a close-up): the flames left behind would hang there alone
            if ((_holder.position - _was).sqrMagnitude > 0.5f) { _flames.Clear(); _sparks.Clear(); }
            _was = _holder.position;
            _oweFlame += dt * FlamesPerSecond * heat; _oweSpark += dt * SparksPerSecond * heat;
            for (; _oweFlame >= 1; _oweFlame--)
            {
                float size = Random.Range(0.12f, 0.25f) * heat * s;
                // the flame's foot is the bottom of its picture: lift the centre so that it stands on the hair
                Emit(_flames, Spot(s) + Vector3.up * size * 0.35f, Vector3.up * Random.Range(0.10f, 0.28f) * s, size, Random.Range(0.35f, 0.65f), new Color(1, 0.93f, 0.8f), Random.Range(-14f, 14f));
            }
            for (; _oweSpark >= 1; _oweSpark--)
                Emit(_sparks, Spot(s), new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.25f, 0.55f), Random.Range(-0.1f, 0.1f)) * s, Random.Range(0.010f, 0.022f) * s, Random.Range(0.6f, 1.2f), new Color(1, 0.62f, 0.2f), 0);
        }

        // A point on the last third of one lock group, a little out from her middle, so that flames sit on the hair and not inside it.
        Vector3 Spot(float s)
        {
            int i = Random.Range(0, _ends.Count / 2) * 2; var a = _ends[i].position; var b = _ends[i + 1].position;
            var p = Vector3.LerpUnclamped(a, b, Random.Range(-0.5f, 1.1f)); var mid = _holder.position; var o = new Vector3(p.x - mid.x, 0, p.z - mid.z);
            o = o.sqrMagnitude > 1e-6f ? o.normalized : Vector3.zero;
            return p + o * (0.05f * s) + Vector3.Cross(Vector3.up, o) * (Random.Range(-0.055f, 0.055f) * s);
        }
        static void Emit(ParticleSystem ps, Vector3 at, Vector3 v, float size, float life, Color c, float rot)
            => ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = rot }, 1);
    }
}
