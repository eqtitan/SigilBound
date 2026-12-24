// Ashmira's own spell effects (owner, 2026-12-24: "better audio fx, visual fx, vfx ... only ashmira for now"). One story for her two forms:
// the Orchard Warden works in gold light, leaves and pomegranate blossom; the Ember Queen burns the same orchard. Fire is a
// simulated flipbook (Resources/Fx/Ashmira, Tools~/artgen/ashmira_fx) drawn twice, once solid and once as light, so it has a body
// and a glow; everything else reuses SkillFx's pools, so the Low tier's caps and particle scale (N, FxBudget) hold here too.
// The three calls follow the blow: AshWind (the wind-up, from the hand), AshFlight (what travels), AshLand (the contact frame).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        public const string AshId = "ashmira";
        static readonly Pal ASH_GOLD = new Pal { Core = L(4.0f, 3.0f, 1.3f), Main = L(3.2f, 1.7f, 0.42f), Deep = L(1.2f, 0.5f, 0.1f) };
        static readonly Pal ASH_ROSE = new Pal { Core = L(4.0f, 1.9f, 1.1f), Main = L(3.2f, 0.62f, 0.3f), Deep = L(1.3f, 0.14f, 0.12f) };
        static readonly Pal ASH_FIRE = new Pal { Core = L(4.2f, 2.1f, 0.6f), Main = L(3.4f, 0.8f, 0.12f), Deep = L(1.5f, 0.2f, 0.04f) };
        readonly Dictionary<string, Texture2D> _ashTex = new Dictionary<string, Texture2D>();
        ParticleSystem _ashBurst, _ashBurstGlow, _ashBig, _ashBigGlow, _ashFire, _ashFireGlow, _ashPetal, _ashLeaf, _ashSeed;
        bool _ashReady; int _ashRun; Renderer _ashDim; float _ashDimWant, _ashDimK; Light _ashLight; float _ashLightT, _ashLightLife, _ashLightPeak;
        Material _ashTrailMat; Vector3 _ashTreeAt; float _ashTreeBurn = -1, _ashTreeUntil;

        Texture2D AshTex(string name)
        {
            if (!_ashTex.TryGetValue(name, out var t)) { t = Resources.Load<Texture2D>("Fx/Ashmira/" + name); _ashTex[name] = t != null ? t : _dot; }
            return _ashTex[name];
        }
        ParticleSystem AshFlip(string name, string tex, bool glow, int grid, int max, float gravity, bool loop, float fudge)
        {
            var ps = MakeSystem(name, glow ? _add : _alpha, AshTex(tex), max, gravity, 0.02f);
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = grid; ts.numTilesY = grid;
            ts.animation = ParticleSystemAnimationType.WholeSheet; ts.cycleCount = 1; ts.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, loop ? 0.45f : 0.99f));
            if (loop) ts.startFrame = new ParticleSystem.MinMaxCurve(0, 0.5f);
            Size(ps, new Keyframe(0, loop ? 0.75f : 0.85f), new Keyframe(0.25f, 1), new Keyframe(1, 1.12f));
            Fade(ps, loop ? 0.12f : 0.011f, 1, 0.7f, 0.95f, Color.white);
            ps.GetComponent<ParticleSystemRenderer>().sortingFudge = fudge;
            return ps;
        }
        public void AshPrepare()
        {
            if (_ashReady) return; _ashReady = true;
            _ashBurst = AshFlip("AshBurst", "burst", false, 8, 24, 0, false, 1); _ashBurstGlow = AshFlip("AshBurstGlow", "burst", true, 8, 24, 0, false, -1);
            _ashBig = AshFlip("AshBig", "burst2", false, 8, 12, 0, false, 1); _ashBigGlow = AshFlip("AshBigGlow", "burst2", true, 8, 12, 0, false, -1);
            _ashFire = AshFlip("AshFire", "flame", false, 8, 90, 0, true, 0.5f); _ashFireGlow = AshFlip("AshFireGlow", "flame", true, 8, 90, 0, true, -1);
            _ashPetal = MakeSystem("AshPetal", _alpha, AshTex("petal"), 160, 0.16f, 0.09f);
            var ts = _ashPetal.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 2; ts.frameOverTime = new ParticleSystem.MinMaxCurve(0, 0.999f);
            _ashLeaf = MakeSystem("AshLeaf", _alpha, AshTex("leaf"), 70, 0.1f, 0.09f);
            foreach (var ps in new[] { _ashPetal, _ashLeaf })
            {
                Size(ps, new Keyframe(0, 0.5f), new Keyframe(0.12f, 1), new Keyframe(0.75f, 0.9f), new Keyframe(1, 0)); Fade(ps, 0.05f, 1, 0.8f, 1, Color.white);
                var nz = ps.noise; nz.enabled = true; nz.strength = 0.9f; nz.frequency = 0.7f; nz.scrollSpeed = 0.5f; nz.quality = ParticleSystemNoiseQuality.Low;
            }
            _ashSeed = MakeSystem("AshSeed", _alpha, AshTex("seed"), 40, 0, 0); Size(_ashSeed, new Keyframe(0, 1), new Keyframe(1, 1)); Fade(_ashSeed, 0.011f, 1, 0.9f, 1, Color.white);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "AshDim"; Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(_cam.transform, false); q.transform.localPosition = new Vector3(0, 0, _cam.nearClipPlane + 0.06f); q.transform.localScale = new Vector3(4, 4, 1);
            _ashDim = q.GetComponent<Renderer>(); _ashDim.sharedMaterial = new Material(_alpha) { mainTexture = Texture2D.whiteTexture }; _ashDim.sortingOrder = -20; _ashDim.enabled = false;
            _ashDim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            StartCoroutine(AshTick());
        }
        // The scene steps back behind an ultimate (drawn under every effect), and one short-lived light throws the blast on the ground. Neither on Low.
        IEnumerator AshTick()
        {
            var mpb = new MaterialPropertyBlock();
            while (true)
            {
                _ashDimK = Mathf.MoveTowards(_ashDimK, Tier > 0 ? _ashDimWant : 0, Time.deltaTime * (_ashDimWant > _ashDimK ? 2.6f : 1.1f));
                bool on = _ashDimK > 0.005f; if (_ashDim != null) { _ashDim.enabled = on; if (on) { mpb.SetColor("_Color", new Color(0.02f, 0.005f, 0.03f, _ashDimK)); _ashDim.SetPropertyBlock(mpb); } }
                if (_ashLight != null && _ashLight.enabled)
                {
                    _ashLightT += Time.deltaTime; float u = _ashLightT / _ashLightLife; if (u >= 1) _ashLight.enabled = false;
                    else _ashLight.intensity = _ashLightPeak * Mathf.Clamp01(u / 0.08f) * (1 - u) * (1 - u) * (0.88f + 0.12f * Mathf.Sin(Time.time * 47));
                }
                yield return null;
            }
        }
        void AshLight(Vector3 at, Color c, float peak, float range, float life)
        {
            if (Tier == 0) return;
            if (_ashLight == null) { var go = new GameObject("AshLight"); go.transform.SetParent(transform, false); _ashLight = go.AddComponent<Light>(); _ashLight.type = LightType.Point; _ashLight.shadows = LightShadows.None; }
            _ashLight.transform.position = at; _ashLight.color = c; _ashLight.range = range; _ashLightPeak = peak * Mathf.Max(0.35f, Access.FlashScale); _ashLightT = 0; _ashLightLife = life; _ashLight.enabled = true;
        }
        // One flipbook particle, drawn solid and as light with the same random numbers so the two stay on one frame.
        void AshPair(ParticleSystem body, ParticleSystem glow, Vector3 p, Vector3 v, float size, float life, float light = 0.55f, float rot = 0)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, rotation = rot, startColor = new Color(1, 0.94f, 0.84f), randomSeed = (uint)Random.Range(1, int.MaxValue), applyShapeToPosition = false };
            body.Emit(e, 1); if (Tier == 0) return;
            e.startColor = new Color(1, 0.7f, 0.45f, light * 0.85f * Mathf.Max(0.4f, Access.FlashScale)); glow.Emit(e, 1);
        }
        void AshBurst(Vector3 p, float size, float life = 0.8f, float light = 0.5f) => AshPair(_ashBurst, _ashBurstGlow, p, Vector3.up * 0.25f, size, life, light, Random.Range(-40f, 40f));
        void AshBlast(Vector3 p, float size, float life = 1f, float light = 0.4f) => AshPair(_ashBig, _ashBigGlow, p, Vector3.up * 0.3f, size, life, light, Random.Range(-25f, 25f));
        // feet: where the flame stands; the sheet's fire starts 0.4 of a frame under its middle
        void AshFlame(Vector3 feet, float size, float life, float rise = 0.3f, float light = 0.5f) => AshPair(_ashFire, _ashFireGlow, feet + Vector3.up * size * 0.36f, Vector3.up * rise, size, life, light, Random.Range(-9f, 9f));
        void AshPetals(Vector3 p, int n, float r, Vector3 push, float spd, float life = 1.6f, float size = 0.17f)
        { for (int i = 0; i < N(n); i++) Emit(_ashPetal, p + Random.insideUnitSphere * r, push + Random.insideUnitSphere * spd, Color.white * Random.Range(0.8f, 1f) + new Color(0, 0, 0, 1), size * Random.Range(0.7f, 1.3f), life * Random.Range(0.7f, 1.2f), Random.Range(0, 360f), Random.Range(-260f, 260f)); }
        void AshLeaves(Vector3 p, int n, float r, Vector3 push, float spd, float life = 1.4f)
        { for (int i = 0; i < N(n); i++) Emit(_ashLeaf, p + Random.insideUnitSphere * r, push + Random.insideUnitSphere * spd, Color.white, 0.17f * Random.Range(0.7f, 1.3f), life * Random.Range(0.7f, 1.2f), Random.Range(0, 360f), Random.Range(-240f, 240f)); }
        void AshEmbers(Vector3 p, int n, float spd, float up, float life = 0.9f, Pal P = null)
        {
            P ??= ASH_FIRE;
            for (int i = 0; i < N(n); i++) { var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y); Streak(p + d * 0.15f, d * spd * Random.Range(0.3f, 1f) + Vector3.up * up * Random.Range(0.4f, 1f), Hdr(i % 3 == 0 ? P.Core : P.Main, 1.5f), Random.Range(0.035f, 0.075f), life * Random.Range(0.5f, 1.1f)); }
        }
        static Color AshAdd(Color c, float k) { var o = c * k * 0.5f; o.a = 0.5f; return o; }

        delegate (Vector3 p, Quaternion r, Vector2 s, Color c, float frame) AshLook(float u, float t);
        // A drawn quad: grid x grid frames (1 = a still), its place, turn, size and light asked for every frame.
        IEnumerator AshQuad(string tex, bool solid, int grid, float life, AshLook look, float delay = 0, FxBudget.Kind kind = FxBudget.Kind.Extra, float fudgeOrder = 0)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var d = solid ? Take(_adecals, PrimitiveType.Quad, "DecalA", _alpha, kind) : Take(_decals, PrimitiveType.Quad, "Decal", _add, kind);
            d.Flat = false; d.B.SetTexture("_MainTex", AshTex(tex));
            // Sprites/Default takes no tiling (the whole sheet showed), so the solid layer gets its frame from the quad's own UVs
            var mf = solid && grid > 1 ? d.T.GetComponent<MeshFilter>() : null; var whole = mf != null ? mf.sharedMesh : null; int order = d.R.sortingOrder; d.R.sortingOrder = (int)fudgeOrder;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                var (p, r, s, c, f) = look(t / life, t);
                int k = Mathf.Clamp((int)f, 0, grid * grid - 1);
                d.T.SetPositionAndRotation(p, r); d.T.localScale = new Vector3(s.x, s.y, 1);
                if (mf != null) mf.sharedMesh = AshCell(grid, k);
                else d.B.SetVector("_MainTex_ST", new Vector4(1f / grid, 1f / grid, (k % grid) / (float)grid, (grid - 1 - k / grid) / (float)grid));
                d.B.SetVector("_TintColor", c); d.B.SetVector("_Color", c); d.R.SetPropertyBlock(d.B);
                yield return null;
            }
            if (mf != null) mf.sharedMesh = whole;
            d.B.SetVector("_MainTex_ST", new Vector4(1, 1, 0, 0)); d.R.sortingOrder = order; Release(d);
        }
        readonly Dictionary<int, Mesh> _ashCells = new Dictionary<int, Mesh>();
        Mesh AshCell(int grid, int k)
        {
            if (_ashCells.TryGetValue(grid * 1000 + k, out var m)) return m;
            float g = 1f / grid, x = (k % grid) * g, y = (grid - 1 - k / grid) * g;
            m = new Mesh { name = "AshCell", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) }, uv = new[] { new Vector2(x, y), new Vector2(x + g, y), new Vector2(x, y + g), new Vector2(x + g, y + g) }, triangles = new[] { 0, 3, 1, 3, 0, 2 } };
            return _ashCells[grid * 1000 + k] = m;
        }
        // A trail of light with a soft edge. Gradient keys are clamped to 1, so an HDR palette colour turns pale yellow there: squash it first.
        TrailRenderer AshTrail(Vector3 at, float time, float width, Pal P)
        {
            if (_ashTrailMat == null)
            {
                var t = new Texture2D(4, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++) { float v = (y + 0.5f) / 16f - 1, a = Mathf.Exp(-v * v * 5f) * (1 - v * v); for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1, 1, 1, a)); }
                t.Apply(false, true); _ashTrailMat = new Material(_add) { mainTexture = t };
            }
            var tr = TakeTrail(at, time, width * 2f, Grad(Ldr(Color.Lerp(P.Main, P.Core, 0.35f)), Ldr(P.Deep, 1, 0.55f))); tr.sharedMaterial = _ashTrailMat; return tr;
        }
        static float AshIn(float u, float a, float b) => Mathf.Clamp01(u / a) * Mathf.Clamp01((1 - u) / b);
        // The orchard's seal on the ground: gold filigree round a pomegranate blossom, opening as it turns.
        void AshSeal(Vector3 at, float size, float life, Pal P, float k = 1f, float delay = 0)
        {
            var g = Ground(at, 0.05f); float a0 = Random.Range(0, 360f);
            StartCoroutine(AshQuad("sigil", false, 1, life, (u, t) => { float o = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 0.45f), 3), s = size * Mathf.Lerp(0.25f, 1, o); return (g, Quaternion.Euler(90, a0 + (1 - o) * 120 + t * 14, 0), new Vector2(s, s), AshAdd(P.Main, 0.34f * k * AshIn(u, 0.1f, 0.35f)), 0); }, delay, FxBudget.Kind.Ring));
        }
        void AshRing(Vector3 at, float s0, float s1, Pal P, float life, float k = 1f, float delay = 0)
        {
            var g = Ground(at, 0.06f); float a0 = Random.Range(0, 360f);
            StartCoroutine(AshQuad("ring", false, 1, life, (u, t) => { float s = Mathf.Lerp(s0, s1, 1 - Mathf.Pow(1 - u, 3)); return (g, Quaternion.Euler(90, a0, 0), new Vector2(s, s), AshAdd(P.Main, 0.45f * k * AshIn(u, 0.05f, 0.8f)), 0); }, delay, FxBudget.Kind.Ring));
        }
        // Burnt ground: a soft black mark with cracks that glow, then cool.
        void AshScorch(Vector3 at, float size, float life)
        {
            var g = Ground(at, 0.035f); var r = Quaternion.Euler(90, Random.Range(0, 360f), 0);
            StartCoroutine(AshQuad("scorch", true, 1, life, (u, t) => (g, r, new Vector2(size, size), new Color(1, 1, 1, 0.75f * AshIn(u, 0.06f, 0.5f)), 0)));
            StartCoroutine(AshQuad("cracks", false, 1, life * 0.85f, (u, t) => (g + Vector3.up * 0.01f, r, new Vector2(size, size), AshAdd(ASH_FIRE.Main, 0.75f * AshIn(u, 0.04f, 0.8f) * (0.85f + 0.15f * Mathf.Sin(t * 23))), 0)));
        }
        void AshShaft(Vector3 feet, float width, float height, float life, float delay)
        {
            StartCoroutine(AshQuad("shaft", false, 1, life, (u, t) =>
            {
                var f = _cam.transform.forward; f.y = 0; f.Normalize(); float w = width * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(t / 0.25f));
                return (feet + f * 0.35f + Vector3.up * height * 0.46f, Quaternion.LookRotation(f), new Vector2(w, height), AshAdd(ASH_GOLD.Main, 0.42f * AshIn(u, 0.12f, 0.6f)), 0);
            }, delay));
        }
        void AshRays(Vector3 at, float size, float life, Pal P, float k = 1f)
        {
            float a0 = Random.Range(0, 360f), fl = Mathf.Max(0.3f, Access.FlashScale);
            StartCoroutine(AshQuad("rays", false, 1, life, (u, t) => { float s = size * (0.5f + 0.5f * Mathf.Sqrt(u)); return (at, _cam.transform.rotation * Quaternion.Euler(0, 0, a0 + t * 25), new Vector2(s, s), AshAdd(P.Main, 0.7f * k * fl * AshIn(u, 0.08f, 0.8f)), 0); }));
        }
        // The seed-blade's cut: a crescent of fire that sweeps on, then burns away from its tail.
        void AshCrescent(Vector3 at, float size, float roll, float life, bool flip = false, float k = 1f)
        {
            Quaternion R() => _cam.transform.rotation * Quaternion.Euler(28, flip ? 180 : 0, roll);
            var off = -_cam.transform.forward * 0.6f;
            StartCoroutine(AshQuad("slash", true, 4, life, (u, t) => (at + off, R(), new Vector2(size, size), Color.white, u * 16), 0, FxBudget.Kind.Path, 1));
            StartCoroutine(AshQuad("slash", false, 4, life, (u, t) => (at + off, R(), new Vector2(size, size), AshAdd(new Color(1.9f, 1.25f, 0.8f), 0.8f * k), u * 16), 0, FxBudget.Kind.Extra, 1));
        }
        // Light climbing round a body in a helix (blessings in gold, the ignition in fire).
        void AshHelix(Vector3 feet, float r, float h, float dur, Pal P, int arms, float width = 0.1f)
        { for (int i = 0; i < arms; i++) StartCoroutine(AshHelixArm(feet, r, h, dur, P, i * Mathf.PI * 2 / arms, width)); }
        IEnumerator AshHelixArm(Vector3 feet, float r, float h, float dur, Pal P, float a0, float width)
        {
            Vector3 At(float u) { float a = a0 + u * Mathf.PI * 3f, q = r * (1f - 0.45f * u); return feet + new Vector3(Mathf.Cos(a) * q, 0.08f + h * u * u * 0.6f + h * u * 0.4f, Mathf.Sin(a) * q); }
            var tr = AshTrail(At(0), dur * 0.42f, width, P);
            for (float t = 0; t < dur; t += Time.deltaTime) { var p = At(t / dur); tr.transform.position = p; Spark(_over, p, Vector3.zero, Hdr(P.Core, 1f), width * 2.2f, Hold); yield return null; }
            yield return ReleaseTrail(tr);
        }

        // ---------- the wind-up ----------
        // k: 0 Seed Toss, 1 Pomegranate Grace, 2 Ripen, 3 Seed-Blade, 4 Orchard Blaze, 5 Heart of the Pyre
        public void AshWind(int k, Transform body, Transform hand, List<Vector3> feet, float contactIn)
        {
            AshPrepare(); int run = ++_ashRun;
            var mid = Vector3.zero; foreach (var f in feet) mid += f; mid /= Mathf.Max(1, feet.Count);
            StartCoroutine(AshGather(k, run, body, hand));
            if (k == 1) AshSeal(mid, 5.2f, 2.3f, ASH_GOLD);
            if (k == 2) { AshSeal(body.position, 3.4f, 2.6f, ASH_GOLD); StartCoroutine(AshTree(body, Mathf.Max(0.5f, contactIn))); _ashDimWant = 0.42f; }
            if (k == 4) _ashDimWant = 0.3f;
            if (k == 5) _ashDimWant = 0.55f;
        }
        IEnumerator AshGather(int k, int run, Transform body, Transform hand)
        {
            var P = k < 3 ? (k == 0 ? ASH_ROSE : ASH_GOLD) : ASH_FIRE; float acc = 0, acc2 = 0, max = 2.2f;
            for (float t = 0; t < max && run == _ashRun && body != null; t += Time.deltaTime)
            {
                var at = hand != null ? hand.position : body.position + Vector3.up * 1.2f; float grow = Mathf.Clamp01(t / 0.35f);
                Spark(_over, at, Vector3.zero, Hdr(P.Main, 0.55f), (k >= 4 ? 0.5f : 0.36f) * grow, Hold); Spark(_over, at, Vector3.zero, Hdr(P.Core, 0.9f), 0.14f * grow, Hold);
                if (k == 0 || k == 4)
                    for (int i = 0; i < 3; i++)
                    { float a = t * 9 + i * 2.094f; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a * 0.5f + i) * 0.35f, Mathf.Sin(a)) * 0.24f * grow; Emit(_ashSeed, at + o, Vector3.zero, Color.white, 0.12f * grow + 0.01f, Hold, a * 57); Spark(_over, at + o, Vector3.zero, Hdr(ASH_ROSE.Main, 0.5f), 0.2f, Hold); }
                for (int i = Rate(ref acc, k >= 4 ? 80 : 46); i > 0; i--) { var from = at + Random.onUnitSphere * Random.Range(0.5f, k == 5 ? 1.5f : 0.9f); Streak(from, (at - from) * 3f, Hdr(P.Core, 1.1f), 0.045f, 0.3f); }
                if (k == 1 || k == 2) for (int i = Rate(ref acc2, 16); i > 0; i--) { float a = Random.Range(0, 6.28f); var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Vector3 v = Vector3.Cross(Vector3.up, o) * 1.7f + Vector3.up * 1.1f; Emit(i % 2 == 0 ? _ashLeaf : _ashPetal, body.position + o * 0.75f + Vector3.up * 0.2f, v, Color.white, 0.14f, 1.1f, Random.Range(0, 360f), 200); }
                if (k >= 3) for (int i = Rate(ref acc2, k == 5 ? 26 : 14); i > 0; i--) AshFlame(at - Vector3.up * 0.12f + Random.insideUnitSphere * 0.06f, Random.Range(0.32f, 0.5f), 0.3f, 0.7f, 0.35f);
                yield return null;
            }
        }
        // Ripen: the orchard's tree grows in light behind her, blossoms, and burns when she becomes the Ember Queen.
        IEnumerator AshTree(Transform body, float growIn)
        {
            _ashTreeBurn = -1; _ashTreeUntil = Time.time + growIn + 2.2f;
            var back = _cam.transform.forward; back.y = 0; var at = body.position + back.normalized * 1.1f; _ashTreeAt = Ground(at, 0); const float H = 4.3f;
            float t0 = Time.time;
            yield return AshQuad("tree", false, 4, growIn + 2.2f, (u, t) =>
            {
                float burn = _ashTreeBurn < 0 ? 0 : Mathf.Clamp01((Time.time - _ashTreeBurn) / 0.9f);
                var c = Color.Lerp(new Color(1.35f, 1.1f, 0.85f), new Color(2.4f, 0.75f, 0.2f), Mathf.Clamp01(burn * 3)) * (Mathf.Clamp01(t / 0.12f) * (1 - Mathf.Pow(burn, 1.5f)) * (_ashTreeBurn < 0 ? Mathf.Clamp01((_ashTreeUntil - Time.time) / 0.5f) : 1));
                var f = _cam.transform.forward; f.y = 0;
                return (_ashTreeAt + Vector3.up * H * 0.49f, Quaternion.LookRotation(f), new Vector2(H, H), AshAdd(c, 0.95f), Mathf.Min(15, t / growIn * 11.5f));
            });
            _ashTreeBurn = -1;
        }

        // ---------- what travels ----------
        public IEnumerator AshFlight(int k, Vector3 from, List<Vector3> to)
        {
            _ashRun++;
            if (k == 0 && to.Count > 0)
            {   // three seeds thrown one after another on their own curves, all home on the same beat
                for (int i = 0; i < 2; i++) StartCoroutine(AshSeedFly(from, to[0], i, 0.44f - i * 0.05f, i * 0.05f));
                yield return AshSeedFly(from, to[0], 2, 0.34f, 0.1f);
            }
            else if (k == 4)
            {   // seeds skip out across the ground and a line of fire follows them to every foe
                foreach (var b in to) StartCoroutine(AshFuse(Ground(from, 0), Ground(b, 0), 0.4f));
                yield return new WaitForSeconds(0.4f);
            }
        }
        IEnumerator AshSeedFly(Vector3 a, Vector3 b, int i, float dur, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var side = Vector3.Cross(Vector3.up, (b - a).normalized) * (i == 0 ? 1.1f : i == 1 ? -0.9f : 0.15f); float lift = i == 2 ? 1.5f : 0.7f;
            var tr = AshTrail(a, 0.28f, 0.3f, ASH_FIRE); float acc = 0; var prev = a;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float u = t / dur; u = u * u * (1.6f - 0.6f * u); float s = Mathf.Sin(u * Mathf.PI);
                var p = Vector3.Lerp(a, b, u) + side * s + Vector3.up * lift * s; tr.transform.position = p;
                Emit(_ashSeed, p, Vector3.zero, Color.white, 0.2f, Hold, t * 900); Spark(_over, p, Vector3.zero, Hdr(ASH_FIRE.Main, 0.8f), 0.6f, Hold); Spark(_over, p, Vector3.zero, Hdr(ASH_FIRE.Core, 1f), 0.24f, Hold);
                for (int n = Rate(ref acc, 42); n > 0; n--) { AshPair(_ashFire, _ashFireGlow, Vector3.Lerp(prev, p, Random.value), Vector3.up * 0.5f, Random.Range(0.35f, 0.55f), 0.28f, 0.4f, Random.Range(-60f, 60f)); Streak(p, Random.insideUnitSphere * 1.4f, Hdr(ASH_FIRE.Core, 1.3f), 0.04f, 0.4f); }
                prev = p; yield return null;
            }
            StartCoroutine(ReleaseTrail(tr)); AshEmbers(b, 10, 3f, 1.2f, 0.5f);
            if (i < 2) AshBurst(b + Random.insideUnitSphere * 0.2f, 0.9f, 0.45f, 0.4f);
        }
        IEnumerator AshFuse(Vector3 a, Vector3 b, float dur)
        {
            var side = Vector3.Cross(Vector3.up, (b - a).normalized); float bend = Random.Range(-0.7f, 0.7f), last = 0;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / dur); 
                for (; last < u; last += 0.055f / Mathf.Max(0.5f, _mult))
                {
                    var p = Vector3.Lerp(a, b, last) + side * bend * Mathf.Sin(last * Mathf.PI); AshFlame(p + Random.insideUnitSphere * 0.07f, Mathf.Lerp(0.5f, 1.15f, last) * Random.Range(0.8f, 1.2f), Random.Range(0.45f, 0.65f), 0.25f, 0.4f);
                    if (Random.value < 0.5f) Streak(p + Vector3.up * 0.1f, Random.insideUnitSphere + Vector3.up * 1.8f, Hdr(ASH_FIRE.Core, 1.4f), 0.05f, 0.5f);
                }
                var h = Vector3.Lerp(a, b, u) + side * bend * Mathf.Sin(u * Mathf.PI) + Vector3.up * (0.2f + 0.3f * Mathf.Abs(Mathf.Sin(u * 9))); Emit(_ashSeed, h, Vector3.zero, Color.white, 0.2f, Hold, t * 800); Spark(_over, h, Vector3.zero, Hdr(ASH_FIRE.Main, 0.9f), 0.7f, Hold);
                yield return null;
            }
        }

        // ---------- the blow ----------
        // chests and feet of every unit reached, on the contact frame
        public void AshLand(int k, Vector3 self, List<(Vector3 chest, Vector3 feet)> on)
        {
            AshPrepare(); _ashRun++;
            var mid = Vector3.zero; foreach (var o in on) mid += o.feet; mid /= Mathf.Max(1, on.Count); var behind = _cam.transform.forward; behind.y = 0; behind = behind.normalized;
            switch (k)
            {
                case 0:
                    foreach (var o in on) { AshBurst(o.chest + behind * 0.2f, 2.3f, 0.75f); AshRays(o.chest, 2.4f, 0.22f, ASH_FIRE, 0.7f); AshRing(o.feet, 0.5f, 2.3f, ASH_FIRE, 0.4f); AshScorch(o.feet, 1.9f, 1.5f); AshEmbers(o.chest, 26, 5f, 1.8f); AshPetals(o.chest, 8, 0.2f, Vector3.up * 1.4f, 2f, 1.2f); AshLight(o.chest, new Color(1, 0.45f, 0.15f), 7, 6, 0.6f); }
                    break;
                case 1: case 2:
                    AshRing(mid, 0.8f, k == 2 ? 8.5f : 6.5f, ASH_GOLD, 0.8f, 0.8f); AshLight(mid + Vector3.up * 1.6f, new Color(1, 0.75f, 0.35f), 5, 9, 1.4f);
                    foreach (var o in on)
                    {
                        AshHelix(o.feet, 0.8f, 2.3f, 0.8f, ASH_GOLD, 3, 0.13f); AshRays(o.chest + behind * 0.5f, 2.8f, 0.7f, ASH_GOLD, 0.6f); Wall(o.feet, 0.5f, 0.62f, 0.5f, 2.3f, ASH_GOLD.Main, 0.55f, (float)BattleFx.LifeOnTarget(0.75));
                        AshLeaves(o.feet + Vector3.up * 0.4f, 7, 0.4f, Vector3.up * 1.7f, 0.9f); AshPetals(o.feet + Vector3.up * 0.5f, 9, 0.45f, Vector3.up * 1.6f, 0.9f);
                        for (int i = 0; i < N(30); i++) { var d = Random.insideUnitCircle * 0.7f; Spark(_over, o.feet + new Vector3(d.x, Random.Range(0.1f, 1f), d.y), Vector3.up * Random.Range(0.7f, 2f), Hdr(i % 3 == 0 ? HEAL.Core : ASH_GOLD.Core, 0.9f), Random.Range(0.08f, 0.22f), Random.Range(0.7f, 1.3f)); }
                    }
                    if (k == 2) StartCoroutine(AshRain(_ashTreeAt + Vector3.up * 3.2f, mid, 1.0f, false));
                    else
                    {   // light falls on each ally in turn, and the blossom comes down with it
                        int s = 0; foreach (var o in on) AshShaft(o.feet, 1.5f, 4.2f, 1.25f, 0.07f * s++);
                        AshSeal(mid, 2.6f, 1.2f, ASH_ROSE, 0.9f); StartCoroutine(AshRain(mid + Vector3.up * 3f, mid, 0.7f, false));
                    }
                    break;
                case 3:
                    foreach (var o in on)
                    {
                        AshCrescent(o.chest, 3.3f, 24, 0.5f); AshBurst(o.chest + behind * 0.25f, 1.7f, 0.6f, 0.4f); AshRing(o.feet, 0.4f, 1.9f, ASH_FIRE, 0.35f, 0.8f); AshEmbers(o.chest, 30, 6f, 1.6f, 0.7f); AshPetals(o.chest, 5, 0.2f, Vector3.up, 2.2f, 1f);
                        AshScorch(o.feet, 1.5f, 1.2f); AshLight(o.chest, new Color(1, 0.45f, 0.15f), 6, 5, 0.45f); for (int i = 0; i < N(3); i++) AshFlame(o.feet + new Vector3(Random.Range(-0.5f, 0.5f), 0, Random.Range(-0.2f, 0.5f)), Random.Range(0.6f, 0.9f), 0.7f);
                    }
                    break;
                case 4:
                    AshLight(mid + Vector3.up * 1.4f, new Color(1, 0.42f, 0.12f), 11, 10, 1.1f); AshSeal(mid, 6.4f, 1.7f, ASH_FIRE, 0.85f);
                    int j = 0; foreach (var o in on) StartCoroutine(AshBloom(o.chest, o.feet, behind, 0.05f * j++));
                    AshPetals(mid + Vector3.up * 1.2f, 24, 1.4f, Vector3.up * 1.4f, 2.2f, 1.7f); StartCoroutine(AshCalm(0.9f));
                    break;
                case 5:
                    foreach (var o in on) StartCoroutine(AshPyre(o.chest, o.feet, behind));
                    StartCoroutine(AshCalm(0.8f));
                    break;
            }
        }
        IEnumerator AshCalm(float after) { yield return new WaitForSeconds(after); _ashDimWant = 0; }
        // Orchard Blaze on one foe: a flower of fire opens round it, its petals leaning out, then a second pulse for the second hit.
        IEnumerator AshBloom(Vector3 chest, Vector3 feet, Vector3 behind, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            AshScorch(feet, 2.7f, 2f); AshRing(feet, 0.4f, 3f, ASH_FIRE, 0.5f); AshBurst(chest + behind * 0.45f, 2.7f, 0.8f, 0.45f); AshEmbers(chest, 20, 4.5f, 2.6f, 1f);
            for (int w = 0; w < 2; w++)
            {
                int n = Mathf.Max(4, N(7));
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f * w) / n * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); bool front = Vector3.Dot(d, behind) < -0.25f;
                    AshPair(_ashFire, _ashFireGlow, feet + d * (0.75f + 0.25f * w) + Vector3.up * (front ? 0.28f : 0.6f), d * 0.9f + Vector3.up * 0.5f, (front ? 0.85f : 1.75f) * Random.Range(0.85f, 1.15f), Random.Range(0.55f, 0.8f), 0.45f, -d.x * 24f);
                }
                yield return new WaitForSeconds(0.17f);
            }
            AshBurst(chest + behind * 0.4f + Vector3.up * 0.3f, 2.2f, 0.7f, 0.35f);
        }
        // Heart of the Pyre: the cut, one held breath of light, then the seed inside the foe goes up as a pillar of fire.
        IEnumerator AshPyre(Vector3 chest, Vector3 feet, Vector3 behind)
        {
            AshCrescent(chest, 4.8f, 18, 0.55f, false, 1.2f); AshRays(chest, 5.2f, 0.34f, ASH_FIRE, 1.2f); AshEmbers(chest, 26, 7f, 1.5f, 0.6f); AshRing(feet, 0.4f, 3f, ASH_GOLD, 0.35f);
            for (float t = 0; t < 0.13f; t += Time.deltaTime) { Emit(_ashSeed, chest, Vector3.zero, Color.white, 0.55f + t, Hold); Spark(_over, chest, Vector3.zero, Hdr(ASH_FIRE.Core, 1.2f), 1.1f - 4f * t, Hold); yield return null; }
            Vfx.I?.Shake(0.4f); AshLight(chest + Vector3.up * 0.6f, new Color(1, 0.42f, 0.12f), 18, 13, 1.7f);
            AshBlast(feet + behind * 0.6f + Vector3.up * 2.15f, 5f, 1.05f, 0.35f); AshScorch(feet, 5f, 2.8f); AshRing(feet, 0.6f, 8f, ASH_FIRE, 0.7f, 1.2f); AshRing(feet, 0.4f, 5.4f, ASH_GOLD, 0.6f, 0.8f, 0.08f); AshSeal(feet, 5.6f, 1.8f, ASH_FIRE, 1f);
            AshEmbers(chest, 70, 8.5f, 4.5f, 1.4f); AshPetals(chest, 34, 0.4f, Vector3.up * 3f, 4.2f, 2.3f, 0.2f); AshHelix(feet, 1.5f, 4.4f, 0.8f, ASH_FIRE, 3, 0.2f);
            // the pillar: tall tongues behind and beside, low ones in front, so the foe is still read inside it
            for (float t = 0, next = 0; t < 0.9f; t += Time.deltaTime)
            {
                if (t >= next)
                {
                    next += 0.075f / Mathf.Max(0.5f, _mult); float k = 1 - t * 0.5f;
                    AshFlame(feet + behind * 0.7f + _cam.transform.right * Random.Range(-0.5f, 0.5f), 4.2f * k * Random.Range(0.85f, 1.1f), 0.5f, 1.4f, 0.4f);
                    float a = Random.Range(0, 6.28f); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); bool front = Vector3.Dot(d, behind) < 0; AshFlame(feet + d * Random.Range(1f, 1.7f), (front ? 0.9f : 1.9f) * k, 0.55f, 0.6f, 0.4f);
                    Streak(feet + d * 0.9f, Vector3.up * Random.Range(3f, 7f) + d, Hdr(ASH_FIRE.Core, 1.5f), 0.07f, 0.8f);
                }
                yield return null;
            }
            for (int i = 0; i < N(5); i++) { float a = i * 1.257f + 0.4f; AshFlame(feet + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(0.9f, 1.5f), Random.Range(0.5f, 0.8f), 1.1f, 0.05f, 0.35f); }
        }
        IEnumerator AshRain(Vector3 crown, Vector3 team, float dur, bool burning)
        {
            float acc = 0;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                for (int i = Rate(ref acc, 52); i > 0; i--)
                {
                    var p = crown + new Vector3(Random.Range(-1.7f, 1.7f), Random.Range(-0.6f, 0.9f), Random.Range(-0.4f, 0.4f)); var v = (Ground(team, 0) - p) * 0.35f; v.y = -0.35f;
                    Emit(_ashPetal, p, v + Random.insideUnitSphere * 0.5f, Color.white, Random.Range(0.12f, 0.22f), Random.Range(1.4f, 2.2f), Random.Range(0, 360f), Random.Range(-200f, 200f));
                    if (burning && i % 2 == 0) AshFlame(p - Vector3.up * 0.3f, Random.Range(0.6f, 1.2f), 0.5f, 0.6f, 0.4f);
                }
                yield return null;
            }
        }
        // Becoming the Ember Queen: the tree catches, the fire comes down round her and she stands in it. Going back: petals fall and it goes out.
        public void AshForm(Vector3 feet, int form)
        {
            AshPrepare();
            if (form != 2) { AshLeaves(feet + Vector3.up, 12, 0.5f, Vector3.up * 1.2f, 1.2f); AshPetals(feet + Vector3.up, 12, 0.5f, Vector3.up * 1.2f, 1.2f); AshSeal(feet, 2.6f, 1.3f, ASH_GOLD, 0.8f); AshHelix(feet, 0.7f, 2f, 0.7f, ASH_GOLD, 2); return; }
            StartCoroutine(AshIgnite(feet));
        }
        IEnumerator AshIgnite(Vector3 feet)
        {
            var behind = _cam.transform.forward; behind.y = 0; behind = behind.normalized; _ashDimWant = 0.5f; _ashTreeBurn = Time.time; _ashTreeUntil = Time.time + 1.2f;
            StartCoroutine(AshRain(_ashTreeAt + Vector3.up * 3f, feet, 0.5f, true)); AshHelix(feet, 1.5f, 3f, 0.55f, ASH_FIRE, 3, 0.18f); AshSeal(feet, 4.2f, 1.9f, ASH_FIRE, 1.1f);
            for (float t = 0, next = 0; t < 0.4f; t += Time.deltaTime)   // the ring of fire closes in
            {
                if (t >= next) { next += 0.05f; float r = Mathf.Lerp(1.9f, 0.7f, t / 0.4f); int n = Mathf.Max(3, N(5)); for (int i = 0; i < n; i++) { float a = i / (float)n * 6.283f + t * 9; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); AshFlame(feet + d * r, Vector3.Dot(d, behind) < 0 ? 0.6f : 1.1f, 0.4f, 0.5f, 0.4f); } }
                yield return null;
            }
            Vfx.I?.Shake(0.22f); AshLight(feet + Vector3.up * 1.3f, new Color(1, 0.42f, 0.12f), 14, 11, 1.4f); AshRays(feet + Vector3.up * 1.4f + behind * 0.4f, 5f, 0.4f, ASH_FIRE, 1f);
            AshBlast(feet + behind * 0.7f + Vector3.up * 1.85f, 4.3f, 0.95f, 0.35f); AshRing(feet, 0.5f, 6.5f, ASH_FIRE, 0.65f, 1.1f); AshScorch(feet, 3.4f, 2.4f); AshEmbers(feet + Vector3.up, 50, 6f, 3.8f, 1.3f); AshPetals(feet + Vector3.up * 1.4f, 20, 0.4f, Vector3.up * 2f, 3.4f, 1.9f);
            for (int w = 0; w < 5; w++) { AshFlame(feet + behind * 0.55f + _cam.transform.right * Random.Range(-0.6f, 0.6f), Random.Range(2.2f, 3f), 0.5f, 1f, 0.35f); yield return new WaitForSeconds(0.09f); }
            yield return new WaitForSeconds(0.35f); _ashDimWant = 0;
        }
        public void AshHit(Vector3 chest, bool crit) { AshEmbers(chest, crit ? 16 : 8, crit ? 5.5f : 3.6f, 1f, 0.45f); if (crit) AshRays(chest, 2.6f, 0.2f, ASH_FIRE, 0.8f); }
    }
}
