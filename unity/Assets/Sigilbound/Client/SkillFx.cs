// Skill VFX in the spirit of game3d/vfx.mjs: element palettes (linear HDR, same values), pooled
// effects and no downloaded assets (every texture is drawn in code, see FxTextures).
//   over    - world-space ParticleSystem, additive (glows, motes)
//   flame   - additive flipbook of licking fire tongues (FxTextures.FlameSheet)
//   smoke   - alpha flipbook of billowing puffs (smoke, dust, ink, heat haze)
//   streaks - additive stretched-billboard sparks that arc under light gravity (embers, impact sparks)
//   debris  - alpha rock chunks under full gravity, bouncing on the arena floor plane
//   leaves  - alpha leaves fluttering on a little noise (gale)
//   under / fall - alpha soft dots and additive falling drops (mud, petals, droplets)
//   decals  - pooled ground/billboard quads, additive and alpha (rune circles, shock rings, lava, crust)
//   walls / domes - pooled open tubes (pillars, splash crowns) and spheres (shields), drawn with the FxPillar
//                   shader: translucent light with a fresnel falloff, so the unit inside always shows (art review M3)
//   trails / lines - pooled TrailRenderers (projectiles, wind ribbons) and LineRenderers (beams, bolts)
// Every effect is time-based (same look at 30, 60 or 120 fps) and scales its particle counts by tier.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx : MonoBehaviour
    {
        public static SkillFx I;
        public sealed class Pal { public Color Core, Main, Deep, Dark; }

        // vfx.mjs PAL (linear HDR).
        static Color L(float r, float g, float b) => new Color(r, g, b, 1);
        public static readonly Dictionary<string, Pal> Palettes = new Dictionary<string, Pal>
        {
            ["flame"] = new Pal { Core = L(4.2f, 2.3f, 0.8f), Main = L(3.4f, 0.85f, 0.16f), Deep = L(1.5f, 0.22f, 0.04f), Dark = L(0.09f, 0.035f, 0.02f) },
            ["gale"] = new Pal { Core = L(1.9f, 3.6f, 2.2f), Main = L(0.45f, 2.6f, 1.1f), Deep = L(0.12f, 0.8f, 0.32f), Dark = L(0.04f, 0.12f, 0.05f) },
            ["tide"] = new Pal { Core = L(1.9f, 3.0f, 4.0f), Main = L(0.3f, 1.3f, 3.6f), Deep = L(0.06f, 0.35f, 1.3f), Dark = L(0.02f, 0.06f, 0.14f) },
            ["light"] = new Pal { Core = L(4.2f, 3.8f, 2.6f), Main = L(3.6f, 2.5f, 0.65f), Deep = L(1.4f, 0.8f, 0.14f), Dark = L(0.12f, 0.09f, 0.03f) },
            ["shadow"] = new Pal { Core = L(2.6f, 1.1f, 4.0f), Main = L(1.4f, 0.35f, 3.0f), Deep = L(0.4f, 0.06f, 0.9f), Dark = L(0.018f, 0.004f, 0.035f) },
            ["physical"] = new Pal { Core = L(3.4f, 3.2f, 2.9f), Main = L(2.4f, 2.1f, 1.75f), Deep = L(0.8f, 0.65f, 0.5f), Dark = L(0.06f, 0.05f, 0.045f) },
        };
        static readonly Pal HEAL = new Pal { Core = L(2.2f, 4.0f, 2.0f), Main = L(0.55f, 3.0f, 0.8f), Deep = L(0.15f, 1.0f, 0.25f) };
        static readonly Pal GOLD = new Pal { Core = L(4.0f, 3.4f, 1.8f), Main = L(3.4f, 2.2f, 0.5f), Deep = L(1.2f, 0.6f, 0.1f) };
        static readonly Pal CURSE = new Pal { Core = L(2.6f, 1.2f, 4.0f), Main = L(1.5f, 0.4f, 3.0f), Deep = L(0.4f, 0.08f, 0.9f) };
        static readonly Pal AQUA = new Pal { Core = L(1.8f, 3.4f, 4.2f), Main = L(0.5f, 1.9f, 3.8f), Deep = L(0.1f, 0.5f, 1.4f) };
        static readonly Color DUST = new Color(0.46f, 0.4f, 0.33f, 1), STONE = new Color(0.62f, 0.56f, 0.5f, 1);
        public static Pal Of(Element e) => Palettes[e == Blow ? "physical" : e.ToString().ToLowerInvariant()];

        readonly List<(Vector3 p, float t)> _buffGround = new List<(Vector3 p, float t)>(), _hitGround = new List<(Vector3 p, float t)>();
        // L412 round 3: while an area flood lies on the ground (AreaGround: its centre, reach and end), a unit inside it gets
        // no ground set of its own (the hit's pool and shock and the signature's rings stacked on the flood under every target).
        readonly List<(Vector3 c, float r, float until)> _areaGround = new List<(Vector3 c, float r, float until)>();
        void AreaGround(Vector3 c, float r, float life) { _areaGround.RemoveAll(x => Time.time >= x.until); _areaGround.Add((c, r, Time.time + life)); }
        bool FreshGround(List<(Vector3 p, float t)> seen, Vector3 at)
        {
            foreach (var (c, r, until) in _areaGround) if (Time.time < until && new Vector2(at.x - c.x, at.z - c.z).sqrMagnitude < r * r) return false;
            float rep = (float)BattleFx.GroundRepeat;
            foreach (var (bp, bt) in seen) if (Time.time - bt < rep && (bp - at).sqrMagnitude < 0.09f) return false;
            seen.RemoveAll(x => Time.time - x.t >= rep); seen.Add((at, Time.time));
            return true;
        }
        readonly Dictionary<Texture2D, Texture2D> _grounded = new Dictionary<Texture2D, Texture2D>();
        Camera _cam; Material _add, _alpha, _pillar; bool _pillarShader; Mesh _tube;
        ParticleSystem _over, _under, _fall, _flame, _rimFlame, _smoke, _streaks, _debris, _leaves;
        Texture2D _wisps;
        Texture2D _dot, _pool, _buffRing, _hotRim, _swirl, _ring, _rune, _streak, _hex, _burst, _crack, _glow, _shock, _rays, _flare, _caustic, _foam, _lava, _crust;
        float _mult = 1f; // particle count scale by quality tier (Low 0.35 .. Ultra 1.2)
        public int Tier { get; private set; } = 2;   // Low 0 .. Ultra 3 (SetTier)
        Renderer _flash; float _flashT = -1, _flashDur;

        sealed class Decal { public Transform T; public Renderer R; public MaterialPropertyBlock B; public bool Busy, Flat; }
        // The shots tour's floor check (round 7): flat ground decals hidden for one capture, then shown again.
        public void HideFlat(bool hide)
        {
            foreach (var d in _decals) if (d.Busy && d.Flat && d.R != null) d.R.enabled = !hide && FxBudget.Allowed(d.R);
            foreach (var d in _adecals) if (d.Busy && d.Flat && d.R != null) d.R.enabled = !hide && FxBudget.Allowed(d.R);
            foreach (var d in _walls) if (d.Busy && d.R != null) d.R.enabled = !hide && FxBudget.Allowed(d.R);   // tubes standing on the ground
        }
        readonly List<Decal> _decals = new List<Decal>(), _adecals = new List<Decal>(), _walls = new List<Decal>(), _domes = new List<Decal>();
        readonly List<TrailRenderer> _trails = new List<TrailRenderer>();
        readonly List<LineRenderer> _lines = new List<LineRenderer>();

        public static SkillFx Create(Camera cam)
        {
            var go = new GameObject("SkillFx");
            var f = go.AddComponent<SkillFx>();
            f._cam = cam; I = f;
            f.Init();
            return f;
        }

        // Per tier: particle count scale and pool sizes. Low keeps the look (flipbooks, decals) with far
        // fewer particles; the heavy systems (flame, smoke) are the ones cut hardest.
        public void SetTier(int tier)
        {
            tier = Mathf.Clamp(tier, 0, 3); Tier = tier;
            _mult = new[] { 0.35f, 0.6f, 1f, 1.2f }[tier];
            void Max(ParticleSystem ps, int[] m) { if (ps != null) { var mm = ps.main; mm.maxParticles = m[tier]; } }
            Max(_over, new[] { 500, 900, 1500, 2000 });
            Max(_under, new[] { 150, 300, 500, 700 });
            Max(_fall, new[] { 200, 350, 600, 800 });
            Max(_flame, new[] { 120, 250, 400, 550 });
            Max(_rimFlame, new[] { 90, 180, 280, 380 });
            Max(_smoke, new[] { 80, 160, 260, 360 });
            Max(_streaks, new[] { 150, 300, 500, 650 });
            Max(_debris, new[] { 40, 90, 160, 220 });
            Max(_leaves, new[] { 30, 60, 110, 150 });
        }

        void Init()
        {
            var addShader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Mobile/Particles/Additive") ?? Shader.Find("Sprites/Default");
            _add = new Material(addShader); _alpha = new Material(Shader.Find("Sprites/Default"));
            _dot = T(64, () => FxTextures.Dot(64)); _ring = T(128, () => FxTextures.Ring(128)); _crack = T(256, () => FxTextures.Crack(256));
            _burst = T(128, () => FxTextures.Burst(128)); _rune = T(256, () => FxTextures.Rune(256)); _streak = T(64, () => FxTextures.Streak(64));
            _hex = T(128, () => FxTextures.Hex(128)); _glow = T(64, () => FxTextures.Glow(64)); _shock = T(128, () => FxTextures.Shock(128));
            _rays = T(128, () => FxTextures.Rays(128)); _flare = T(128, () => FxTextures.Flare(128)); _caustic = T(128, () => FxTextures.Caustic(128));
            _foam = T(128, () => FxTextures.Foam(128)); _lava = T(128, () => FxTextures.Lava(128)); _crust = T(128, () => FxTextures.Crust(128));
            _pool = T(128, () => FxTextures.Pool(128));   // ground circles: see-through middle, a soft band (review E2)
            _hotRim = T(128, () => FxTextures.HotRim(128));   // Eruption's hot rim: a thin band at the edge (L425 round 2)
            _buffRing = T(128, () => FxTextures.BuffRing(128));   // the buff ring: thin, at the rim, a clear middle (L412)
            _swirl = T(128, () => FxTextures.Swirl(128));   // the Shadow area: thin spiral arms (L412)
            _wisps = T(64, () => FxTextures.Wisps(64)); _wisps.wrapMode = TextureWrapMode.Repeat; // tiles: it scrolls
            // Grounded copies (round 4): every additive decal lying on the ground draws its copy with a see-through middle.
            var byName = new Dictionary<string, Texture2D> { ["dot"] = _dot, ["ring"] = _ring, ["crack"] = _crack, ["burst"] = _burst, ["rune"] = _rune, ["glow"] = _glow,
                ["shock"] = _shock, ["rays"] = _rays, ["flare"] = _flare, ["caustic"] = _caustic, ["foam"] = _foam, ["lava"] = _lava, ["pool"] = _pool, ["buffring"] = _buffRing, ["hotrim"] = _hotRim, ["swirl"] = _swirl };
            foreach (var gs in FxTextures.GroundSet)
            {
                var src = byName[gs.Name]; int gn = src.width; var paint = gs.Paint;
                bool arms = FxTextures.Arms(gs.Name);
                _grounded[src] = T(gn, () => FxTextures.Grounded(paint(gn), gn, arms));
            }
            // Pillars and domes: the FxPillar shader (fresnel falloff, soft top, opacity cap); without it the old
            // additive particle shader, with the tube's vertex alpha giving it the same soft top.
            var pillar = Shader.Find("Sigilbound/FxPillar");
            _pillarShader = pillar != null && pillar.isSupported;
            _pillar = _pillarShader ? new Material(pillar) { name = "FxPillar" } : new Material(_add) { name = "FxPillarFallback" };
            _tube = Tube(20);

            _over = MakeSystem("Over", _add, _dot, 1500, 0);
            _under = MakeSystem("Under", _alpha, _dot, 500, 0);
            _fall = MakeSystem("Fall", _add, _dot, 600, 0.6f); // signature motifs that arc and drop (petals, drops, bones)

            _flame = MakeSystem("Flame", _add, T(256, () => FxTextures.FlameSheet(64)), 400, -0.05f, 0.12f);
            Sheet(_flame); Size(_flame, new Keyframe(0, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(1, 0.75f));
            Fade(_flame, 0.08f, 1f, 0.5f, 0.85f, new Color(0.75f, 0.68f, 0.62f));
            // Eruption's rim fire (L425 round 6): the same flipbook, but each tongue shrinks to nothing and is faded out by the
            // time the flipbook burns away into thin spikes (its last frames), so a dying tongue never stands as a dim spike.
            _rimFlame = MakeSystem("RimFlame", _add, _flame.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture as Texture2D, 280, -0.05f, 0.12f);
            Sheet(_rimFlame); Size(_rimFlame, new Keyframe(0, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1, 0.1f));
            Fade(_rimFlame, 0.06f, 1f, 0.35f, 0.55f, Color.white);

            _smoke = MakeSystem("Smoke", _alpha, T(256, () => FxTextures.SmokeSheet(64)), 260, -0.02f, 0.1f);
            Sheet(_smoke); Size(_smoke, new Keyframe(0, 0.5f), new Keyframe(1, 1.6f));
            Fade(_smoke, 0.15f, 1f, 0.55f, 0.7f, Color.white);
            var rol = _smoke.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            // Smoke sorts behind the additive glows it shares a spot with (review E3: a dark puff drawn over its glowing core
            // turned the core into a black smudge). A higher fudge draws earlier.
            _smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 4f;

            _streaks = MakeSystem("Streaks", _add, T(32, () => FxTextures.Spark(32)), 500, 0.45f, 0.05f);
            var sr = _streaks.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.045f; sr.lengthScale = 1.4f;
            Size(_streaks, new Keyframe(0, 1), new Keyframe(1, 0.2f));
            Fade(_streaks, 0.02f, 1f, 0.6f, 0.9f, Color.white);
            // L453 round 3: tint 1 (the legacy additive shader doubles it), so HueSafe's colours can reach 2 in HDR with their hue kept
            if (sr.sharedMaterial.HasProperty("_TintColor")) sr.sharedMaterial.SetColor("_TintColor", Color.white);

            _debris = MakeSystem("Debris", _alpha, T(64, () => FxTextures.Chunk(64)), 160, 1.0f, 0.02f);
            Size(_debris, new Keyframe(0, 1), new Keyframe(0.8f, 1), new Keyframe(1, 0));
            Fade(_debris, 0.01f, 1f, 0.8f, 1f, Color.white);
            var floor = new GameObject("FxFloor").transform; floor.SetParent(transform, false); floor.position = new Vector3(0, 0.02f, 0);
            var col = _debris.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes; col.mode = ParticleSystemCollisionMode.Collision3D;
            col.SetPlane(0, floor); col.bounce = 0.3f; col.dampen = 0.45f; col.lifetimeLoss = 0; col.radiusScale = 0.4f;

            _leaves = MakeSystem("Leaves", _alpha, T(64, () => FxTextures.Leaf(64)), 110, 0.12f, 0.1f);
            Size(_leaves, new Keyframe(0, 1), new Keyframe(1, 0.8f));
            Fade(_leaves, 0.1f, 1f, 0.7f, 1f, Color.white);
            var nz = _leaves.noise; nz.enabled = true; nz.strength = 1.1f; nz.frequency = 0.8f; nz.scrollSpeed = 0.4f; nz.quality = ParticleSystemNoiseQuality.Low;

            // Crit flash: a quad in front of the camera.
            var fq = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(fq.GetComponent<Collider>());
            fq.transform.SetParent(_cam.transform, false); fq.transform.localPosition = new Vector3(0, 0, _cam.nearClipPlane + 0.05f); fq.transform.localScale = new Vector3(3, 3, 1);
            _flash = fq.GetComponent<Renderer>(); _flash.sharedMaterial = new Material(_add) { mainTexture = _burst }; fq.SetActive(false);
            StartCoroutine(PaintTextures());
        }

        // The procedural textures (about 0.45 Mpx of noise math, 120-150 ms on a desktop core and several
        // times that on a phone) used to be painted on the main thread while the game started (performance
        // review #4). Now T() hands out a blank texture of the final size, the painting runs on a worker
        // thread (FxTextures is plain math), and each result is uploaded on its own frame. Effects only play in
        // battle, seconds later; until then the blank textures draw nothing.
        readonly List<(Texture2D tex, System.Func<float[]> paint)> _toPaint = new List<(Texture2D, System.Func<float[]>)>();
        public bool TexturesReady { get; private set; }
        Texture2D T(int n, System.Func<float[]> paint)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(new Color32[n * n]); t.Apply(false); // transparent until painted
            _toPaint.Add((t, paint));
            return t;
        }
        IEnumerator PaintTextures()
        {
            var jobs = _toPaint.ToArray(); _toPaint.Clear();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var work = System.Threading.Tasks.Task.Run(() => { var o = new float[jobs.Length][]; for (int i = 0; i < jobs.Length; i++) o[i] = jobs[i].paint(); return o; });
            while (!work.IsCompleted) yield return null;
            double painted = sw.Elapsed.TotalMilliseconds, mainMs = 0, worst = 0;
            if (work.IsFaulted) { Debug.LogWarning("Sigilbound: effect textures failed to paint: " + work.Exception?.GetBaseException().Message); yield break; }
            var px = work.Result;
            for (int i = 0; i < jobs.Length; i++)
            {
                var t0 = sw.Elapsed.TotalMilliseconds;
                var t = jobs[i].tex; int n = t.width; var p = px[i];
                var c = new Color32[n * n];
                for (int k = 0; k < c.Length; k++) c[k] = new Color(p[k * 4], p[k * 4 + 1], p[k * 4 + 2], p[k * 4 + 3]);
                t.SetPixels32(c); t.Apply(false, true); // drop the CPU copy: saves memory on phones
                double step = sw.Elapsed.TotalMilliseconds - t0; mainMs += step; worst = System.Math.Max(worst, step);
                yield return null;
            }
            TexturesReady = true;
            Debug.Log($"SBPERF fx textures: {jobs.Length} painted on a worker thread in {painted:0} ms; main thread {mainMs:0.0} ms over {jobs.Length} frames (longest {worst:0.0} ms)");
        }

        ParticleSystem MakeSystem(string name, Material mat, Texture2D tex, int max, float gravity, float drag = 0.08f)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.gravityModifier = gravity;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            Fade(ps, 0.12f, 1f, 0.6f, 0.8f, Color.white);
            Size(ps, new Keyframe(0, 1), new Keyframe(1, 0.25f));
            var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.dampen = drag; vel.limit = 100;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(mat) { mainTexture = tex };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }
        // Alpha: fade in to `peak` by tIn, hold to `holdA` at tHold, out to 0; colour drifts to `end`.
        static void Fade(ParticleSystem ps, float tIn, float peak, float tHold, float holdA, Color end)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, tHold * 0.5f), new GradientColorKey(end, 1) },
                      new[] { new GradientAlphaKey(tIn <= 0.011f ? peak : 0, 0), new GradientAlphaKey(peak, tIn), new GradientAlphaKey(holdA, tHold), new GradientAlphaKey(0, 1) });
            col.color = g;
        }
        static void Size(ParticleSystem ps, params Keyframe[] k) { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(k)); }
        static void Sheet(ParticleSystem ps)
        {
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid;
            ts.numTilesX = 4; ts.numTilesY = 4; ts.animation = ParticleSystemAnimationType.WholeSheet; ts.cycleCount = 1;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 0.999f));
        }

        // ---------- primitives ----------
        // Legacy additive doubles the tint. Settings > Accessibility > Flash effects caps how bright a spark gets.
        static Color Hdr(Color c, float k) { var o = c * Mathf.Min(k, Access.BurstCap) * 0.5f; o.a = 1; return o; }
        // An HDR palette colour squashed to a displayable one (for alpha-blended leaves, ink, splashes).
        static Color Ldr(Color c, float a = 1, float bright = 0.9f) { float m = Mathf.Max(c.r, Mathf.Max(c.g, Mathf.Max(c.b, 0.001f))); var o = c * (bright / m); o.a = a; return o; }
        static Vector3 Ground(Vector3 p, float y = 0.03f) => new Vector3(p.x, y, p.z);
        int N(float n) => Mathf.Max(1, Mathf.RoundToInt(n * _mult));
        // Time-based emission: how many to emit this frame at `perSec` (scaled by tier), carrying the remainder.
        int Rate(ref float acc, float perSec) { acc += perSec * _mult * Time.deltaTime; int k = (int)acc; acc -= k; return k; }
        // Life long enough to survive one frame: per-frame "head" particles never flicker at low fps.
        static float Hold => Mathf.Max(0.06f, Time.deltaTime * 1.6f);

        static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, Color c, float size, float life, float rot = 0, float spin = 0)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startColor = c, startSize = size, startLifetime = life, rotation = rot, angularVelocity = spin, applyShapeToPosition = false };
            ps.Emit(e, 1);
        }
        void Spark(ParticleSystem ps, Vector3 p, Vector3 v, Color c, float size, float life) => Emit(ps, p, v, c, size, life);
        void FlameAt(Vector3 p, Vector3 v, Color c, float size, float life) => Emit(_flame, p, v, c, size, life, Random.Range(-12f, 12f));
        void RimFlameAt(Vector3 p, Vector3 v, Color c, float size, float life) => Emit(_rimFlame, p, v, c, size, life, Random.Range(-24f, 24f));
        void Puff(Vector3 p, Vector3 v, Color c, float size, float life) => Emit(_smoke, p, v, c, size, life, Random.Range(0, 360f), Random.Range(-25f, 25f));
        void Streak(Vector3 p, Vector3 v, Color c, float size, float life) => Emit(_streaks, p, v, HueSafe(c), size, life);
        // L453: a particle's start colour is stored as Color32, so an HDR spark colour is clipped channel by channel: a warm
        // orange (2.8, 1.05, 0.22) x brightness came out (1, 1, 0.26), a pale yellow-white, and every reviewer saw grey or pale
        // specks where embers were meant. Scaled down to fit instead, the hue survives; the part that was over 1 turns a
        // little of it toward white (a hot core), and size or count, not clipping, carries the rest.
        public static Color HueSafe(Color c)
        {
            var (r, g, b) = BattleFx.SparkColor(c.r, c.g, c.b);
            var o = new Color((float)r, (float)g, (float)b, c.a);
            // round 2 (proof 50587312825: embers still pale peach, measured (246, 184, 121)): the project renders in Linear and the
            // legacy particle shader takes the vertex colour as linear, undecoded (the sky dome's L062 again), so 0.46 green showed
            // as 0.72. Decoded here, the palette's orange shows as orange.
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) o = o.linear;
            // round 3 (proof 50590135549, reviewer: true orange but darker than the lava and night ground, the embers vanished):
            // the streak material's tint is 1, so the shader doubles the vertex colour; a spark asked for brighter than 1 keeps
            // that brightness (up to 2) in HDR instead of losing it, and blooms
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            o *= Mathf.Clamp(m, 1f, (float)BattleFx.SparkMaxGain) * 0.5f;
            o.a = c.a;
            return o;
        }
        void Leaf(Vector3 p, Vector3 v, Color c, float size, float life) => Emit(_leaves, p, v, c, size, life, Random.Range(0, 360f), Random.Range(-260f, 260f));

        // Burst sparks: stretched streaks flying out and arcing down.
        void Sparks(Vector3 p, int n, Color c, float spd, float size = 0.12f, float life = 0.5f, float up = 0)
        {
            for (int i = 0; i < n; i++) Streak(p, Random.onUnitSphere * spd * Random.Range(0.4f, 1f) + Vector3.up * (up + spd * 0.25f), Hdr(c, 1.2f), size * Random.Range(0.45f, 0.8f), life * Random.Range(0.6f, 1f));
        }
        // Billowing smoke puffs (flipbook). The puff fills about half its cell, hence the size boost.
        void Smoke(Vector3 p, int n, Color c, float r = 0.4f, float size = 0.8f, float life = 1.1f, float alpha = 0.5f)
        {
            for (int i = 0; i < n; i++)
            {
                var off = Random.insideUnitSphere * r; off.y = Mathf.Abs(off.y);
                var col = c; col.a = alpha;
                Puff(p + off, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.3f, 0.8f), Random.Range(-0.2f, 0.2f)), col, size * 1.7f * Random.Range(0.75f, 1.25f), life * Random.Range(0.85f, 1.15f));
            }
        }
        // A dark effect puff that reads as magic, not dirt (review E3, Core BattleFx.Murk*): the element's glow in the middle
        // (additive, MurkCore of the puff's drawn size) over a faint dark puff (MurkDarkAlpha at most), so the dark is only a
        // thin rim round a coloured core. Same systems as before (smoke + over): no extra draws.
        // Where a crit's starburst goes: beside the body toward the middle of the screen, and a little toward the camera.
        Vector3 CritStarAt(Vector3 pos)
        {
            if (_cam == null) return pos;
            var cam = _cam.transform; float side = _cam.WorldToViewportPoint(pos).x < 0.5f ? 1f : -1f;
            var toCam = (cam.position - pos).normalized;
            return pos + cam.right * side * (float)BattleFx.CritOffset + toCam * 0.4f;
        }
        // A colour for a flash drawn over a body at gain k: its brightest displayed channel at most BattleFx.AirPeak (round 7).
        static Color OnBody(Color c, float k)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) * Mathf.Max(k, 1e-4f);
            return m > (float)BattleFx.AirPeak ? c * ((float)BattleFx.AirPeak / m) : c;
        }
        void Murk(Vector3 p, int n, Pal P, float r, float size, float life, float alpha, Color? dark = null)
        {
            var edge = dark ?? Ldr(P.Main, 1, (float)BattleFx.MurkRim);   // round 8: the element's own light colour (a deep rim made a maroon column in 12-6)
            Smoke(p, n, edge, r, size, life, Mathf.Min(alpha, (float)BattleFx.MurkDarkAlpha));
            float core = size * 1.7f * (float)BattleFx.MurkCore;   // Smoke draws a puff at 1.7 x size
            for (int i = 0; i < n; i++)
            {
                var off = Random.insideUnitSphere * r; off.y = Mathf.Abs(off.y);
                Spark(_over, p + off, new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.3f, 0.7f), Random.Range(-0.15f, 0.15f)), Hdr(i % 2 == 0 ? P.Main : P.Deep, (float)BattleFx.MurkGlow), core * Random.Range(0.8f, 1.1f), life * 0.75f);
            }
        }
        // Rock chunks thrown up from p, spread horizontally, bouncing on the floor.
        void Debris(Vector3 p, int n, float spread, float up = 4f, float size = 0.2f, Color? tint = null)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Random.insideUnitCircle.normalized * spread * Random.Range(0.5f, 1.4f);
                var c = (tint ?? STONE) * Random.Range(0.75f, 1.1f); c.a = 1;
                Emit(_debris, p + Vector3.up * 0.15f, new Vector3(d.x, up * Random.Range(0.6f, 1.3f), d.y), c, size * Random.Range(0.5f, 1.4f), Random.Range(1.3f, 1.9f), Random.Range(0, 360f), Random.Range(-420f, 420f));
            }
        }
        // Flames licking up from p (radius r), each tongue `size` tall.
        void Flames(Vector3 p, int n, Pal P, float r, float size, float life = 0.55f)
        {
            var F = P;
            for (int i = 0; i < n; i++)
            {
                var off = Random.insideUnitCircle * r;
                FlameAt(p + new Vector3(off.x, 0, off.y), new Vector3(off.x * 0.4f, Random.Range(0.9f, 1.7f), off.y * 0.4f), Hdr(i % 3 == 0 ? F.Core : F.Main, 0.9f), size * Random.Range(0.7f, 1.3f), life * Random.Range(0.8f, 1.2f));
            }
        }
        // Embers: tiny bright streaks drifting up and out.
        void Embers(Vector3 p, int n, Pal P, float spd)
        {
            for (int i = 0; i < n; i++) Streak(p + Random.insideUnitSphere * 0.2f, new Vector3(Random.Range(-1f, 1f) * spd * 0.5f, Random.Range(0.6f, 1.4f) * spd, Random.Range(-1f, 1f) * spd * 0.5f), Hdr(i % 2 == 0 ? P.Core : P.Main, 1.3f), Random.Range(0.035f, 0.07f), Random.Range(0.6f, 1.1f));
        }
        // Droplets: water drops arcing out and falling.
        void Droplets(Vector3 p, int n, float spd)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Random.insideUnitCircle * spd;
                Spark(_fall, p, new Vector3(d.x, Random.Range(1.6f, 3.2f) * spd * 0.6f, d.y), Hdr(i % 3 == 0 ? AQUA.Core : AQUA.Main, 0.9f), Random.Range(0.05f, 0.11f), Random.Range(0.55f, 0.9f));
            }
        }

        Decal Take(List<Decal> pool, PrimitiveType type, string name, Material mat, FxBudget.Kind kind = FxBudget.Kind.Extra)
        {
            foreach (var d in pool) if (!d.Busy) { d.Busy = true; d.T.gameObject.SetActive(true); FxBudget.Admit(d.R, kind); return d; }
            var go = GameObject.CreatePrimitive(type); go.name = name; Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.sharedMaterial = mat;
            var nd = new Decal { T = go.transform, R = r, B = new MaterialPropertyBlock(), Busy = true };
            pool.Add(nd); FxBudget.Admit(r, kind);
            return nd;
        }
        void Release(Decal d) { d.Busy = false; d.T.gameObject.SetActive(false); }

        // A flat quad on the ground (or a camera-facing one): scales s0 -> s1, spins rv rad/s, fades.
        // `upright` keeps a billboard level (anamorphic flares) instead of a random roll.
        void GroundFx(Texture2D tex, Vector3 p, float s0, float s1, Color c, float k, float life, float rv = 0, float delay = 0, bool billboard = false, bool upright = false)
        {
            if (!billboard) NoteFlat(delay, life);
            StartCoroutine(GroundRoutine(tex, p, s0, s1, c, k, life, rv, delay, billboard, upright, false));
        }
        // L412 round 4: when each flat ground effect starts and how long it lives, so a staged shot can be taken at the
        // moment the ground effects are brightest together (FlatPeak; the fade is GroundRoutine's).
        readonly List<(float start, float life)> _flatTimes = new List<(float start, float life)>();
        void NoteFlat(float delay, float life) { _flatTimes.RemoveAll(x => Time.time > x.start + x.life); _flatTimes.Add((Time.time + delay, life)); }
        // Every flat ground ring drawn now: its world centre and radius (the shots tour's readability check, L412).
        public void FlatRings(List<(Vector3 c, float r)> into)
        {
            into.Clear();
            foreach (var list in new[] { _decals, _adecals })
                foreach (var d in list) if (d.Busy && d.Flat && d.R != null && d.R.enabled) into.Add((d.T.position, d.T.localScale.x * 0.5f));
        }
        public (float wait, float level) FlatPeak(float horizon = 1.5f)
        {
            float best = 0, bestT = 0;
            for (float t = 0; t <= horizon; t += 0.02f)
            {
                float lv = 0, now = Time.time + t;
                foreach (var (st, life) in _flatTimes)
                {
                    float u = (now - st) / life; if (u <= 0 || u >= 1) continue;
                    lv += Mathf.Clamp01(u / 0.12f) * Mathf.Clamp01((1 - u) / 0.45f);
                }
                if (lv > best + 1e-4f) { best = lv; bestT = t; }
            }
            return (bestT, best);
        }
        // The same with an alpha-blended quad: `c` is a real colour whose alpha is the opacity (crust, ink).
        void GroundFxA(Texture2D tex, Vector3 p, float s0, float s1, Color c, float life, float rv = 0, float delay = 0)
        { NoteFlat(delay, life); StartCoroutine(GroundRoutine(tex, p, s0, s1, c, 1, life, rv, delay, false, false, true)); }
        IEnumerator GroundRoutine(Texture2D tex, Vector3 p, float s0, float s1, Color c, float k, float life, float rv, float delay, bool billboard, bool upright, bool alpha)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            // rings (the cast's rune circle, each target's hit, shield or ground ring) are kept first by Low's effect cap (L444, L447);
            // glows, pools, bursts, cracks and flares are extras
            var kind = (tex == _rune || tex == _ring) && !alpha ? FxBudget.Kind.Ring : FxBudget.Kind.Extra;
            var d = alpha ? Take(_adecals, PrimitiveType.Quad, "DecalA", _alpha, kind) : Take(_decals, PrimitiveType.Quad, "Decal", _add, kind);
            float rot = upright ? 0 : Random.Range(0, 360f);
            bool onGround = !billboard && !alpha;
            if (onGround && _grounded.TryGetValue(tex, out var flat)) tex = flat;   // on the ground: rim and rings, no plate
            d.Flat = !billboard;   // Take admitted it (on Low the cap may keep it off)
            d.B.SetTexture("_MainTex", tex);
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                float u = t / life, ease = 1 - Mathf.Pow(1 - u, 3), a = Mathf.Clamp01(u / 0.12f) * Mathf.Clamp01((1 - u) / 0.45f);
                float s = Mathf.Lerp(s0, s1, ease);
                d.T.position = p + Vector3.up * 0.04f;
                d.T.rotation = billboard ? _cam.transform.rotation * Quaternion.Euler(0, 0, rot + rv * t * Mathf.Rad2Deg) : Quaternion.Euler(90, rot + rv * t * Mathf.Rad2Deg, 0);
                d.T.localScale = new Vector3(s, s, 1);
                Color col; if (alpha) { col = c; col.a = c.a * a; } else col = Hdr(c, k * a);
                // Round 5: the palettes are HDR (gold's main is 3.4 / 2.2 / 0.5), so even a see-through texture added a channel past
                // 1 and burned a cream or magenta disc where the floor should show. A ground decal adds at most GroundPeak.
                if (onGround) { float pk = 2f * Mathf.Max(col.r, Mathf.Max(col.g, col.b)), cap = (float)BattleFx.GroundPeakAt(s) * (tex == _hotRim ? (float)BattleFx.HotRimPeak : 1f) * a; if (pk > cap && pk > 0) { col *= cap / pk; col.a = 1; } }
                d.B.SetVector("_TintColor", col); d.B.SetVector("_Color", col);
                d.R.SetPropertyBlock(d.B);
                yield return null;
            }
            Release(d);
        }

        // An open tube (no caps: the old primitive cylinder's lids read as a solid lamp shade), radius 0.5, from y 0
        // to 1, uv.y up its height. Vertex alpha holds the soft foot and the fade at the top for the fallback shader.
        static Mesh Tube(int sides)
        {
            float[] ys = { 0f, (float)BattleFx.FadeBottom, 0.4f, 0.7f, 1f };
            int rows = ys.Length, cols = sides + 1;
            var v = new Vector3[rows * cols]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var c = new Color[v.Length];
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2, y = ys[r]; int i = r * cols + k;
                    v[i] = new Vector3(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f); n[i] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    uv[i] = new Vector2(k / (float)sides * 2f, y);
                    float foot = Mathf.SmoothStep(0, 1, y / (float)BattleFx.FadeBottom), top = 1 - Mathf.SmoothStep(0, 1, (y - (1 - (float)BattleFx.FadeTop)) / (float)BattleFx.FadeTop);
                    c[i] = new Color(1, 1, 1, Mathf.Clamp01(foot) * Mathf.Clamp01(top));
                }
            var t = new List<int>();
            for (int r = 0; r < rows - 1; r++)
                for (int k = 0; k < sides; k++)
                {
                    int i = r * cols + k;
                    t.Add(i); t.Add(i + cols); t.Add(i + 1); t.Add(i + 1); t.Add(i + cols); t.Add(i + cols + 1);
                }
            var m = new Mesh { name = "FxTube", vertices = v, normals = n, uv = uv, colors = c };
            m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }
        Decal TakeTube()
        {
            var d = Take(_walls, PrimitiveType.Cylinder, "Wall", _pillar);
            var mf = d.T.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != _tube) mf.sharedMesh = _tube;
            return d;
        }
        // The pillar look for this frame: colour, opacity (capped per tier, BattleFx.PillarOpacity; Flash effects
        // can only lower it), fresnel and vertical fade. fade: (bottom feather, top fade); (0, 0) for a dome.
        void PillarLook(Decal d, Texture2D tex, Color c, float k, float a, Vector2 fade, float core)
        {
            float op = (float)BattleFx.PillarOpacity(Tier) * Mathf.Clamp01(k) * a * Mathf.Min(1f, Access.BurstCap);
            if (_pillarShader)
            {
                d.B.SetTexture("_MainTex", tex);
                d.B.SetVector("_TintColor", Ldr(c, 1, 1f));
                d.B.SetFloat("_Opacity", op); d.B.SetFloat("_Core", core); d.B.SetFloat("_Fresnel", (float)BattleFx.PillarFresnel); d.B.SetFloat("_RimSoft", (float)BattleFx.PillarRimSoft);
                d.B.SetVector("_VFade", new Vector4(fade.x, fade.y, 0, 0));
                d.B.SetVector("_Scroll", fade == Vector2.zero ? Vector4.zero : new Vector4(0.05f, -0.35f, 0, 0)); // domes: a still hex shell
            }
            else
            {
                d.B.SetTexture("_MainTex", tex == _wisps ? _streak : tex);
                var col = Ldr(c, 1, 1f) * op * 0.5f; col.a = 1; // legacy additive doubles
                d.B.SetVector("_TintColor", col); d.B.SetVector("_Color", col);
            }
            d.R.SetPropertyBlock(d.B);
        }

        // A translucent pillar / shock wall / splash crown: radius and height animate, fades. On a unit it lasts at
        // most BattleFx.MaxLifeOnTarget (callers pass LifeOnTarget) and never hides it (fresnel: clear in the middle).
        void Wall(Vector3 p, float r0, float r1, float h0, float h1, Color c, float k, float life, float delay = 0)
            => StartCoroutine(WallRoutine(p, r0, r1, h0, h1, c, k, life, delay));
        IEnumerator WallRoutine(Vector3 p, float r0, float r1, float h0, float h1, Color c, float k, float life, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var d = TakeTube();
            var fade = new Vector2((float)BattleFx.FadeBottom, (float)BattleFx.FadeTop);
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                float u = t / life, ease = 1 - Mathf.Pow(1 - u, 2), a = Mathf.Clamp01(u / 0.15f) * Mathf.Clamp01((1 - u) / 0.5f);
                float r = Mathf.Lerp(r0, r1, ease), h = Mathf.Lerp(h0, h1, ease);
                d.T.position = Ground(p, 0.01f); d.T.rotation = Quaternion.Euler(0, t * 40, 0); d.T.localScale = new Vector3(r * 2, h, r * 2);
                PillarLook(d, _wisps, c, k * (float)BattleFx.WallVeil, a, fade, (float)BattleFx.PillarCore);   // round 9: a soft veil
                yield return null;
            }
            Release(d);
        }

        void Dome(Vector3 p, float r0, float r1, Color c, float life) => StartCoroutine(DomeRoutine(p, r0, r1, c, life));
        IEnumerator DomeRoutine(Vector3 p, float r0, float r1, Color c, float life)
        {
            var d = Take(_domes, PrimitiveType.Sphere, "Dome", _pillar, FxBudget.Kind.Ring);   // a target's shield bubble: kept like its ring (L450)
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                float u = t / life, ease = 1 - Mathf.Pow(1 - u, 3), a = Mathf.Clamp01(u / 0.08f) * Mathf.Clamp01((1 - u) / 0.6f);
                float r = Mathf.Lerp(r0, r1, ease);
                d.T.position = p; d.T.localScale = Vector3.one * r * 2; d.T.rotation = Quaternion.Euler(0, t * 40, 0);
                PillarLook(d, _hex, c, (float)BattleFx.DomeOpacity, a, Vector2.zero, (float)BattleFx.DomeCore); // a fresnel rim only: clear across the unit (round 4)
                yield return null;
            }
            Release(d);
        }

        // Pooled trail: placed at `at` with its history cleared, then emitting.
        TrailRenderer TakeTrail(Vector3 at, float time, float width, Gradient g)
        {
            TrailRenderer tr = null;
            foreach (var x in _trails) if (!x.gameObject.activeSelf) { tr = x; break; }
            if (tr == null)
            {
                var go = new GameObject("Trail"); go.transform.SetParent(transform, false); go.SetActive(false);
                tr = go.AddComponent<TrailRenderer>(); tr.sharedMaterial = _add; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.receiveShadows = false;
                tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0); tr.minVertexDistance = 0.05f;
                _trails.Add(tr);
            }
            tr.transform.position = at; tr.Clear(); tr.time = time; tr.widthMultiplier = width; tr.colorGradient = g; tr.sharedMaterial = _add;
            tr.gameObject.SetActive(true); tr.emitting = true; FxBudget.Admit(tr, FxBudget.Kind.Path);
            return tr;
        }
        IEnumerator ReleaseTrail(TrailRenderer tr) { tr.emitting = false; yield return new WaitForSeconds(tr.time + 0.05f); tr.Clear(); tr.gameObject.SetActive(false); }

        LineRenderer TakeLine(int points, float width, Gradient g)
        {
            LineRenderer lr = null;
            foreach (var x in _lines) if (!x.gameObject.activeSelf) { lr = x; break; }
            if (lr == null)
            {
                var go = new GameObject("Line"); go.transform.SetParent(transform, false);
                lr = go.AddComponent<LineRenderer>(); lr.sharedMaterial = _over.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                _lines.Add(lr);
            }
            lr.gameObject.SetActive(true); lr.positionCount = points; lr.widthMultiplier = width; lr.widthCurve = AnimationCurve.Constant(0, 1, 1); lr.colorGradient = g; FxBudget.Admit(lr, FxBudget.Kind.Path);
            return lr;
        }
        void ReleaseLine(LineRenderer lr) { if (lr != null) lr.gameObject.SetActive(false); }

        // A wind ribbon: a trail spiralling up around p (gale). dir = +1 / -1 for the spin.
        void Ribbon(Vector3 p, float radius, float height, float dur, Pal P, float dir) => StartCoroutine(RibbonRoutine(p, radius, height, dur, P, dir));
        IEnumerator RibbonRoutine(Vector3 p, float radius, float height, float dur, Pal P, float dir)
        {
            float a0 = Random.Range(0, Mathf.PI * 2);
            Vector3 At(float u) { float a = a0 + dir * u * Mathf.PI * 3.2f, r = radius * (0.6f + 0.6f * u); return p + new Vector3(Mathf.Cos(a) * r, height * u, Mathf.Sin(a) * r); }
            var tr = TakeTrail(At(0), dur * 0.45f, 0.13f * Mathf.Max(0.6f, radius), Grad(Hdr(P.Core, 1.1f), Hdr(P.Main, 0.6f)));
            for (float t = 0; t < dur; t += Time.deltaTime) { tr.transform.position = At(t / dur); yield return null; }
            yield return ReleaseTrail(tr);
        }

        // ---------- element detail ----------
        // The layer that makes each element read as itself, added to casts, impacts, AoEs and signatures:
        //   flame - licking fire, embers and heat smoke      gale   - wind ribbons, leaves and dust
        //   tide  - splash crown, droplets and a foam ring    light  - rays, motes and a halo flare
        //   shadow - inky smoke, curling tendrils and void sparks
        void Detail(Vector3 p, Element el, float s)
        {
            if (el == Blow) { Rubble(p, s); return; }
            var P = Of(el); var g = Ground(p);
            switch (el)
            {
                case Element.Flame:
                    Flames(p, N(5 * s), P, 0.3f * s, 0.75f * s);
                    Embers(p, N(9 * s), P, 2.2f * s);
                    Murk(p + Vector3.up * 0.5f * s, N(2 * s), P, 0.3f * s, 0.8f * s, 1.3f, 0.4f);   // round 7: was a brown-black puff
                    break;
                case Element.Gale:
                    Ribbon(p - Vector3.up * 0.4f * s, 0.5f * s, 1.3f * s, 0.5f, P, 1);
                    if (s >= 0.9f) Ribbon(p - Vector3.up * 0.4f * s, 0.7f * s, 1.7f * s, 0.6f, P, -1);
                    for (int i = 0; i < N(5 * s); i++) Leaf(p + Random.insideUnitSphere * 0.3f * s, Random.insideUnitSphere * 2.2f * s + Vector3.up * 1.2f, Ldr(Color.Lerp(P.Main, P.Core, Random.value), 1, Random.Range(0.6f, 0.95f)), Random.Range(0.1f, 0.17f) * Mathf.Sqrt(s), Random.Range(0.9f, 1.4f));
                    Murk(g, N(2 * s), P, 0.4f * s, 0.55f * s, 0.8f, 0.28f, Ldr(P.Main, 1, (float)BattleFx.MurkRim));   // round 7 (06-1 Stormrend): was grey dust
                    break;
                case Element.Tide:
                    // Round 7 (164-scene-12-3, Rake): a squat splash-crown tube read as a solid green disc under the target from the
                    // battle camera (its inner wall fills the ellipse); now a spreading ring through the ground mask.
                    GroundFx(_ring, g, 0.2f * s, 1.3f * s, P.Core, 0.5f, 0.45f);
                    Droplets(p, N(14 * s), 1.6f * s);
                    GroundFx(_foam, g, 0.4f * s, 1.7f * s, AQUA.Core, 0.45f, 0.8f, 0.3f);
                    break;
                case Element.Light:
                    GroundFx(_rays, p, 0.6f * s, 2.0f * s, P.Core, 0.75f, 0.42f, 1.2f, 0, true);
                    GroundFx(_flare, p, 1.4f * s, 3.2f * s, P.Core, 0.7f, 0.26f, 0, 0, true, true);
                    GroundFx(_ring, p, 0.3f * s, 1.3f * s, P.Core, 0.55f, 0.32f, 0, 0, true); // halo
                    for (int i = 0; i < N(10 * s); i++) Spark(_over, p + Random.insideUnitSphere * 0.4f * s, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 1.1f), Random.Range(-0.3f, 0.3f)), Hdr(i % 2 == 0 ? P.Core : GOLD.Core, 1f), Random.Range(0.05f, 0.11f), Random.Range(0.7f, 1.2f));
                    break;
                case Element.Shadow:
                    Murk(p, N(3 * s), P, 0.25f * s, 0.65f * s, 0.9f, 0.75f);
                    // tendrils: violet streaks whipping out then curling back toward the centre
                    for (int i = 0; i < N(8 * s); i++)
                    {
                        float a = Random.Range(0, Mathf.PI * 2); var d = new Vector3(Mathf.Cos(a), Random.Range(-0.2f, 0.6f), Mathf.Sin(a));
                        Streak(p + d * 0.1f, d * Random.Range(2.5f, 4f) * s + Vector3.Cross(Vector3.up, d) * 1.5f, Hdr(i % 2 == 0 ? P.Main : P.Deep, 1.4f), Random.Range(0.06f, 0.1f), Random.Range(0.3f, 0.5f));
                    }
                    for (int i = 0; i < N(6 * s); i++) Spark(_over, p + Random.insideUnitSphere * 0.5f * s, Random.insideUnitSphere * 0.4f, Hdr(P.Core, 0.9f), Random.Range(0.04f, 0.08f), Random.Range(0.25f, 0.45f)); // void sparks
                    for (int i = 0; i < N(3 * s); i++) Spark(_over, p + Random.insideUnitSphere * 0.4f * s, new Vector3(0, Random.Range(0.4f, 0.9f), 0), Hdr(CURSE.Main, 0.6f), Random.Range(0.18f, 0.3f), Random.Range(0.8f, 1.2f)); // wisps
                    break;
                default:
                    Murk(g, N(2 * s), P, 0.3f * s, 0.6f * s, 0.8f, 0.35f, Ldr(P.Main, 1, (float)BattleFx.MurkRim));
                    Sparks(p, N(8 * s), P.Core, 3.5f * s, 0.1f, 0.35f);
                    break;
            }
        }
        // One trail particle behind a moving head (projectiles, beams): `back` is the head's velocity.
        void TrailBit(Vector3 p, Vector3 back, Element el, float s)
        {
            var P = Of(el); var drift = -back * 0.08f;
            switch (el)
            {
                case Element.Flame:
                    if (Random.value < 0.6f) FlameAt(p + Random.insideUnitSphere * 0.06f, drift + Vector3.up * 0.9f, Hdr(Random.value < 0.4f ? P.Core : P.Main, 0.9f), Random.Range(0.25f, 0.4f) * s, Random.Range(0.25f, 0.4f));
                    else Streak(p, drift + Random.insideUnitSphere * 1.2f + Vector3.up * 0.8f, Hdr(P.Core, 1.3f), 0.04f, 0.5f);
                    break;
                case Element.Gale:
                    if (Random.value < 0.25f) Leaf(p, drift + Random.insideUnitSphere * 1.2f, Ldr(P.Main, 1, Random.Range(0.6f, 0.95f)), 0.1f * s, 0.8f);
                    else Spark(_over, p + Random.insideUnitSphere * 0.08f, drift + Random.insideUnitSphere * 0.8f, Hdr(P.Core, 0.6f), 0.12f * s, 0.25f);
                    break;
                case Element.Tide:
                    Spark(_fall, p + Random.insideUnitSphere * 0.06f, drift + Random.insideUnitSphere * 0.7f + Vector3.up * 0.5f, Hdr(Random.value < 0.4f ? AQUA.Core : P.Main, 0.9f), Random.Range(0.05f, 0.09f) * s, 0.45f);
                    break;
                case Element.Light:
                    Spark(_over, p + Random.insideUnitSphere * 0.1f, drift + Random.insideUnitSphere * 0.3f + Vector3.up * 0.3f, Hdr(Random.value < 0.5f ? P.Core : GOLD.Core, 1f), Random.Range(0.05f, 0.1f) * s, Random.Range(0.4f, 0.7f));
                    break;
                case Element.Shadow:
                    if (Random.value < 0.35f) { Puff(p, drift + Vector3.up * 0.2f, Ldr(P.Main, (float)BattleFx.MurkDarkAlpha, (float)BattleFx.MurkRim), 0.5f * s, 0.55f); Spark(_over, p, drift + Vector3.up * 0.2f, Hdr(P.Main, (float)BattleFx.MurkGlow), 0.5f * s * 1.7f * (float)BattleFx.MurkCore, 0.45f); }
                    else Spark(_over, p + Random.insideUnitSphere * 0.08f, drift + Random.insideUnitSphere * 0.5f, Hdr(Random.value < 0.5f ? P.Main : CURSE.Main, 0.8f), Random.Range(0.1f, 0.18f) * s, 0.4f);
                    break;
                default:
                    Streak(p, drift + Random.insideUnitSphere, Hdr(P.Core, 1f), 0.04f, 0.3f);
                    break;
            }
        }

        // ---------- effects ----------
        // foot: the caster's footprint (BattleFx.Footprint: its element disc's diameter). The circle is that size,
        // not a 2.6 m stamp over its neighbours (art review M3); BattleController hides the disc meanwhile.
        public void CastCircle(Vector3 pos, Element el, float foot = 1.1f)
        {
            var P = Of(el); float f = foot / (float)BattleFx.AuraDiameter, life = (float)BattleFx.CircleTime;
            GroundFx(_rune, pos, 0.5f * foot, (float)BattleFx.CircleRune * foot, P.Main, 0.9f, life, 1.4f);
            GroundFx(_rune, pos, 0.25f * foot, 0.6f * foot, P.Core, 0.5f, life * 0.9f, -2.6f);
            GroundFx(_glow, pos, 0.9f * foot, (float)BattleFx.CircleGlow * foot, P.Main, 0.3f, life);
            Wall(pos, 0.36f * foot, 0.46f * foot, 0.1f, 0.55f * f, P.Main, 0.6f, 0.6f);
            int n = N(10);
            for (int i = 0; i < n; i++)
            {
                float th = i / (float)n * Mathf.PI * 2, r = 0.45f * foot;
                Spark(_over, pos + new Vector3(Mathf.Cos(th) * r, 0.12f, Mathf.Sin(th) * r), new Vector3(0, Random.Range(0.5f, 1.6f), 0), Hdr(i % 2 == 0 ? P.Core : P.Main, 1), Random.Range(0.1f, 0.24f), Random.Range(0.5f, 0.9f));
            }
            StartCoroutine(After(0.15f, () => Detail(pos + Vector3.up * 0.25f, el, 0.5f * Mathf.Min(1.4f, f))));
        }

        // Energy gathering into a unit (motes pulled toward its chest).
        public void Charge(Transform unit, Element el, float dur = 0.5f) => StartCoroutine(ChargeRoutine(unit, el, dur));
        IEnumerator ChargeRoutine(Transform unit, Element el, float dur)
        {
            var P = Of(el); float acc = 0;
            for (float t = 0; t < dur && unit != null; t += Time.deltaTime)
            {
                var at = unit.position + Vector3.up * 1.1f + unit.forward * 0.4f;
                for (int i = Rate(ref acc, 60); i > 0; i--) { var from = at + Random.onUnitSphere * 1.0f; Spark(_over, from, (at - from) * 2.4f, Hdr(P.Core, 1), 0.09f, 0.4f); }
                Spark(_over, at, Vector3.zero, Hdr(P.Main, 0.35f + 0.5f * t / dur), 0.3f + 0.5f * t / dur, Hold); // the gathering glow
                yield return null;
            }
            if (unit != null) GroundFx(_glow, unit.position + Vector3.up * 1.1f + unit.forward * 0.4f, 0.4f, 1.3f, P.Core, 0.7f, 0.25f, 0, 0, true);
        }

        // kind: "orb" (casters' foci), "bolt" (staffs, mirrors), "arrow" (bows), "shard" (others).
        // Each kind has its own head (glow orb / stretched lance / slim streak / spinning crystal) and a
        // ribbon trail; the element sheds its own trail bits (fire tongues, leaves, drops, motes, ink).
        public IEnumerator Projectile(Vector3 from, Vector3 to, Element el, string kind = "orb")
        {
            var P = Of(el);
            bool orb = kind == "orb", bolt = kind == "bolt", arrow = kind == "arrow";
            var trail = TakeTrail(from, arrow ? 0.12f : bolt ? 0.2f : 0.25f, orb ? 0.3f : arrow ? 0.05f : bolt ? 0.12f : 0.16f, Grad(Hdr(P.Core, 1.2f), Hdr(P.Main, 0.9f)));
            float dist = Vector3.Distance(from, to);
            float dur = (float)Sigilbound.Core.Impact.FlightTime(kind, dist), arc = (arrow ? 0.05f : bolt ? 0.03f : 0.14f) * dist; // speed-based; arc relative to distance
            float acc = 0, rate = arrow ? 14 : bolt ? 35 : 45; var prev = from;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                var pos = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * arc;
                var vel = Time.deltaTime > 0 ? (pos - prev) / Time.deltaTime : Vector3.zero; prev = pos;
                trail.transform.position = pos;
                // head
                if (orb) { Spark(_over, pos, Vector3.zero, Hdr(P.Main, 0.9f), 0.55f, Hold); Spark(_over, pos, Vector3.zero, Hdr(P.Core, 1.3f), 0.24f, Hold); }
                else if (bolt) { Streak(pos, vel * 0.7f, Hdr(P.Core, 1.6f), 0.2f, Hold); Spark(_over, pos, Vector3.zero, Hdr(P.Main, 0.7f), 0.4f, Hold); }
                else if (arrow) Streak(pos, vel * 0.5f, Hdr(P.Core, 1.3f), 0.08f, Hold);
                else { Emit(_over, pos, Vector3.zero, Hdr(P.Core, 1.2f), 0.26f, Hold); Streak(pos, vel * 0.35f, Hdr(P.Main, 1.2f), 0.14f, Hold); }
                for (int i = Rate(ref acc, rate); i > 0; i--)
                {
                    TrailBit(pos, vel, el, orb ? 1.1f : 0.8f);
                    if (!orb && !arrow && Random.value < 0.4f) Streak(pos, vel * 0.1f + Random.insideUnitSphere * 1.6f, Hdr(P.Core, 1.2f), 0.035f, 0.25f); // shard / bolt glints
                }
                yield return null;
            }
            StartCoroutine(ReleaseTrail(trail));
        }
        static Gradient Grad(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            return g;
        }

        public void Slash(Vector3 pos, Element el, Vector3 dir)
        {
            var P = Of(el);
            StartCoroutine(el == Blow ? ClawRoutine(pos, dir) : SlashRoutine(pos, P, dir));
            Sparks(pos, N(12), P.Core, 3.4f, 0.1f, 0.35f);
            Detail(pos, el, 0.4f);
        }
        IEnumerator SlashRoutine(Vector3 pos, Pal P, Vector3 dir)
        {
            // A blade arc: a bright thin edge over a wider soft glow, sweeping across the target.
            var glow = TakeLine(16, 0.55f, Grad(Hdr(P.Main, 0.9f), Hdr(P.Deep, 0.6f)));
            var edge = TakeLine(16, 0.16f, Grad(Hdr(P.Core, 2.0f), Hdr(P.Main, 1.4f)));
            var w = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.5f, 1), new Keyframe(1, 0)); glow.widthCurve = w; edge.widthCurve = w;
            var side = Vector3.Cross(Vector3.up, dir.sqrMagnitude > 0.01f ? dir.normalized : _cam.transform.forward).normalized;
            float tilt = Random.Range(-0.5f, 0.5f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                float u = t / 0.3f;
                for (int i = 0; i < 16; i++)
                {
                    float a = Mathf.Lerp(-1.1f, 1.1f, i / 15f) * Mathf.Clamp01(u * 2.5f);
                    var p = pos + (side * Mathf.Sin(a) + Vector3.up * (Mathf.Cos(a) - 0.6f) * 0.8f + Vector3.up * tilt * Mathf.Sin(a)) * 0.8f;
                    glow.SetPosition(i, p); edge.SetPosition(i, p);
                }
                glow.widthMultiplier = 0.55f * (1 - u); edge.widthMultiplier = 0.16f * (1 - u * u);
                yield return null;
            }
            ReleaseLine(glow); ReleaseLine(edge);
        }

        // Hit: a flash, a shock ring (in the air and on the ground), streak sparks, the element's detail
        // and a glow that lingers on the ground. Crits are bigger, with rays, a flare and flying debris.
        public void Impact(Vector3 pos, Element el, bool crit)
        {
            if (el == Blow) { BlowImpact(pos, crit); return; }
            var P = Of(el); float s = crit ? 1.55f : 1f; var g = Ground(pos);
            // Round 4 (the "bubble" over a crit target, 06-6): the flash in the air is a short glow and thin rings, not a filled
            // shock disc in front of the body.
            // Round 7 (06-6: a shield dome plus a crit turned Ysolde almost white): every flash drawn over the body adds at most
            // BattleFx.AirPeak (OnBody), so the hero's colours survive.
            GroundFx(_glow, pos, 0.6f * s, 1.7f * s, OnBody(P.Core, 0.7f), 0.7f, 0.15f, 0, 0, true);
            GroundFx(_ring, pos, 0.3f, 1.5f * s, OnBody(P.Main, 0.5f), 0.5f, 0.26f, 0, 0, true);
            // L412: one ground set per unit per GroundRepeat s (a multi-hit skill stacked a pool per hit into a filled disc).
            if (FreshGround(_hitGround, g))
            {
                GroundFx(_shock, g, 0.5f * s, 1.6f * s, P.Main, 0.5f, 0.5f);
                GroundFx(_pool, g, 0.8f * s, 1.5f * s, P.Main, 0.4f, 1.0f); // lingering glow: a spreading pool, clear in the middle (review E2)
            }
            Sparks(pos, N(crit ? 24 : 14), P.Core, crit ? 5.5f : 3.6f, 0.11f, 0.45f);
            Detail(pos, el, 0.7f * s);
            if (crit)
            {
                GroundFx(_ring, pos, 0.4f, 2.0f, OnBody(P.Core, 0.45f), 0.45f, 0.3f, 0, 0, true);
                float fl = Mathf.Max(0.25f, Access.FlashScale); // Flash effects: dimmer crit burst and flare
                // Round 9 (04-1: the crit starburst sat on the hero's chest): drawn off the torso, toward the middle of the field
                // (where the blow came from) and nearer the camera, and smaller (BattleFx.CritOffset, CritScale).
                var star = CritStarAt(pos); float cs = (float)BattleFx.CritScale;
                GroundFx(_burst, star, 1 * cs, 2.4f * cs, OnBody(P.Core, 0.6f * fl), 0.6f * fl, 0.24f, 0, 0, true);
                GroundFx(_flare, star, 2f * cs, 4.2f * cs, OnBody(P.Core, 0.8f * fl), 0.8f * fl, 0.24f, 0, 0, true, true);
                Embers(pos, N(5), P, 3.5f);   // round 4: grey rock chunks read as dark specks inside the flash
            }
        }

        public void Aoe(Vector3 centre, float radius, Element el)
        {
            var P = Of(el); var g = Ground(centre);
            AreaGround(g, radius * 1.3f, 1.2f);
            // No big rune circle stamped over the targets (owner-approved battle layout: it hid Boss Hask); the element's
            // own ground layer below stays.
            // element ground layer
            switch (el)
            {
                // Round 10 (Breach, Mournful Wave: a filled blue plate, the caustic web across the whole disc): a rim-weighted pool and
                // the thin foam ring.
                case Element.Tide: GroundFx(_pool, g, radius * 1.2f, radius * 2.2f, P.Main, (float)BattleFx.PoolGain, 1.4f, 0.3f); GroundFx(_foam, g, radius * 0.8f, radius * 2.2f, AQUA.Main, 0.4f, 1.0f, 0.2f); break;
                case Element.Flame:
                    GroundFx(_lava, g, radius * 1.2f, radius * 2.0f, P.Main, 0.7f, 1.3f, 0.1f);
                    // L425 round 2 (owner: a brighter rim, obvious at phone size): a hot band at the edge only, orange on the
                    // lava's rim and a yellow-white edge just inside it (two thin rims at BattleFx.HotRimPeak of the ground cap; the centre
                    // stays the lava's clear middle).
                    GroundFx(_hotRim, g, radius * 1.2f, radius * 2.0f, P.Main, 0.6f, 1.3f, 0.1f);
                    GroundFx(_hotRim, g, radius * 1.12f, radius * 1.87f, P.Core, 0.6f, 1.3f, 0.1f);
                    StartCoroutine(FireRim(g, radius, P)); break;   // L425 round 1: fire on the rim
                case Element.Light: GroundFx(_rays, g, radius * 1.2f, radius * 2.4f, P.Core, 0.55f, 1.0f, 0.6f); break;
                case Element.Shadow: GroundFx(_swirl, g, radius * 1.2f, radius * 2.2f, P.Main, (float)BattleFx.PoolGain * 0.7f, 1.4f, 0.6f); break;   // L412: thin arms, not a swirling disc   // was a black ink disc (review E3)
                default: GroundFx(_ring, g, radius * 0.6f, radius * 2.3f, P.Main, 0.5f, 0.9f, 2.5f); break;   // L412: a thin spinning ring (the core-coloured shock band bloomed: Stormrend 0.67)
            }
            Wall(centre, radius * 0.7f, radius * 0.95f, 0.3f, 1.8f, P.Main, 0.6f, (float)BattleFx.LifeOnTarget(1.1));   // review E2: 0.9 read as a solid ring from the battle camera
            for (int i = 0; i < N(24); i++) { var off = Random.insideUnitCircle * radius; Spark(_over, centre + new Vector3(off.x, 0.1f, off.y), new Vector3(0, Random.Range(1f, 3f), 0), Hdr(P.Core, 1), Random.Range(0.1f, 0.22f), Random.Range(0.5f, 1f)); }
            Murk(centre + Vector3.up * 0.3f, N(6), P, radius * 0.7f, 1.0f, 1.3f, 0.4f, Ldr(P.Main, 1, (float)BattleFx.MurkRim));
            // the element erupting at a few spots across the area, staggered
            int spots = _mult >= 1 ? 4 : 2;
            StartCoroutine(Stream(0.5f, spots, k => { var off = Random.insideUnitCircle * radius * 0.75f; Detail(centre + new Vector3(off.x, 0.3f, off.y), el, 0.75f); }));
        }

        // L425 round 1 (owner, after the see-through rounds: Eruption brighter, with its fiery feel back): flame tongues licking
        // up round the lava's rim and embers rising off it, flickering in waves. All of it stands up off the floor (particles,
        // not a ground decal), so the floor inside the ring stays as clear as before: nothing is added to the centre.
        // Round 13: fire colours with little green (the flame palette's Core, 4.2/2.3/0.8, read pale lime additive on a green
        // night floor): yellow-white, orange, deep red.
        static readonly Color FireWhite = new Color(2.6f, 1.6f, 0.55f), FireOrange = new Color(2.8f, 0.75f, 0.1f), FireRed = new Color(1.6f, 0.18f, 0.03f);
        IEnumerator FireRim(Vector3 g, float radius, Pal P)
        {
            // Round 10: a bright flare round the rim as it lands, then tongues twice as tall and denser (rim only).
            int n = Mathf.Max(10, N(30));
            for (int k = 0; k < n; k++)
            {
                float a = k / (float)n * Mathf.PI * 2; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Spark(_over, g + dir * radius * 0.92f + Vector3.up * 0.15f, dir * 0.6f + Vector3.up * 0.8f, Hdr(FireWhite, 2.2f), Random.Range(0.45f, 0.7f), Random.Range(0.18f, 0.28f));
            }
            // Round 14 (review at phone size: a fence of separate cones, the back ones climbing into the enemy row, the front
            // ones over the fallen and the caster's legs): one low blaze hugging the rim. Slower rise, shorter lives, wider
            // overlapping flames in quicker waves, set on and just outside the rim, leaning out.
            // Round 15 (reviewer on proof 50451588549: still a picket ring of candle cones, the dying waves stood as dark red
            // spikes for ~0.6 s, and tongues crossed the legs of an ally on the rim): a soft glow band under the tongues joins
            // them into one blaze; the tongues are wider; each wave is lower and shorter-lived than the last (they sink, not
            // darken), red tips only in the first half; no tongue within BattleFx.RimClear of a unit's feet (lower ones near
            // it), and the arc nearest the camera burns at BattleFx.RimFront of the height. Low: ~25 particles a wave.
            List<Vector3> feet = null;
            var camF = _cam != null ? Vector3.ProjectOnPlane(_cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            // Round 17 (proof 50572195036: the last waves, small from sinking, stood round the rim as a fence of short even
            // stakes until ~1.4 s): six full waves, then the blaze simply ends as its last tongues burn out; each tongue
            // varies more (size, lean, angle, count a third higher), so the ring reads as a blaze, not a row.
            for (int wave = 0; wave < 6; wave++)
            {
                float fade = 1f - wave * 0.03f, sink = 1f - wave * 0.06f, spin = Random.value * Mathf.PI * 2;
                // Round 18 (fresh reviewer on proof 50575886162): tongues rose over the hip and the bow hand of an archer standing
                // just outside the rim, i.e. in front of it as the camera sees it. The units are read again every wave (they move),
                // and a tongue is also skipped when it stands between the camera and a unit (in front, within 1.1 m sideways).
                feet = Bodies != null ? Bodies() : null;
                float late = wave / 5f;   // 0 first wave, 1 last: later tongues lean yellow, never brown-red (round 18)
                for (int k = 0; k < (n + 1) / 2; k++)   // the glow band: soft orange light along the rim, under the tongues
                {
                    float a = spin + (k * 2 + 1) / (float)n * Mathf.PI * 2; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Spark(_over, g + dir * radius * Random.Range(0.95f, 1.0f) + Vector3.up * 0.12f, dir * 0.08f + Vector3.up * 0.12f, Hdr(FireOrange, 0.6f + 0.25f * late), Random.Range(0.9f, 1.2f) * sink, Random.Range(0.2f, 0.28f));   // round 18: the band holds as the tongues sink, so the eye reads one band
                }
                int m = n + n / 3;
                for (int k = 0; k < m; k++)
                {
                    // round 18: free angles (natural clusters and gaps), not one tongue per even slot: the even sawtooth read as a fence
                    float a = spin + Random.value * Mathf.PI * 2;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var at = g + dir * radius * Random.Range(0.92f, 1.06f) + Vector3.up * 0.05f;
                    float clear = 99f;
                    if (feet != null) foreach (var f in feet) { var d = f - at; d.y = 0; clear = Mathf.Min(clear, d.magnitude); }
                    if (clear < (float)BattleFx.RimClear) continue;
                    bool hides = false;
                    if (feet != null) foreach (var f in feet)
                    {
                        var d = f - at; d.y = 0;
                        float ahead = Vector3.Dot(d, camF), side = Vector3.Dot(d, Vector3.Cross(Vector3.up, camF));
                        if (ahead > 0f && ahead < 3f && Mathf.Abs(side) < 1.1f) { hides = true; break; }   // the unit stands behind this tongue
                    }
                    if (hides) continue;
                    float sc = Random.Range(0.6f, 1.4f);   // round 18: uneven sizes
                    at += Vector3.up * 0.3f * sc;           // round 18: the quad's lower edge sat in the floor and cut a hard flat base
                    float h = sink * Random.Range(0.7f, 1.2f) * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01((clear - (float)BattleFx.RimClear) / 0.8f)) * (Vector3.Dot(dir, camF) < -0.3f ? (float)BattleFx.RimFront : 1f);
                    float life = Mathf.Lerp(0.6f, 1f, sink);
                    // a tongue (round 13: fire colours, no green lift; the night floor is green-blue and an additive yellow
                    // over it read lime): a yellow-white core at the base, an orange body licking up and a little outward
                    // (away from the units inside), deep red at the tips above it while the blaze is young.
                    if (k % 2 == 0) RimFlameAt(at, dir * 0.1f + Vector3.up * Random.Range(0.4f, 0.7f) * h, Hdr(FireWhite, 1.3f * fade), Random.Range(0.36f, 0.48f) * Mathf.Lerp(0.7f, 1f, h) * sc, Random.Range(0.2f, 0.28f) * life);
                    RimFlameAt(at, dir * Random.Range(0.15f, 0.3f) + Vector3.up * Random.Range(0.8f, 1.3f) * h, Hdr(Color.Lerp(FireOrange, FireWhite, 0.45f * late), 1.5f * fade), Random.Range(0.6f, 1.15f) * Mathf.Lerp(0.6f, 1f, h) * sc, Random.Range(0.24f, 0.34f) * life);
                    if (k % 2 == 1 && wave < 2) RimFlameAt(at + Vector3.up * 0.2f * h, dir * Random.Range(0.15f, 0.3f) + Vector3.up * Random.Range(1.2f, 1.7f) * h, Hdr(FireRed, 1.6f * fade), Random.Range(0.45f, 0.65f) * h, Random.Range(0.24f, 0.34f) * life);
                    if (k % 4 == 0) Streak(at + Vector3.up * 0.1f, dir * Random.Range(0.2f, 0.5f) + Vector3.up * Random.Range(1.2f, 2.0f) * h, Hdr(FireOrange, 1.6f), Random.Range(0.035f, 0.06f), Random.Range(0.4f, 0.7f));
                }
                yield return new WaitForSeconds(Random.Range(0.1f, 0.13f));
            }
        }
        // The feet of the units on the field now (set by the battle; null outside one): FireRim leaves a gap where one stands.
        public static System.Func<System.Collections.Generic.List<Vector3>> Bodies;

        public IEnumerator Beam(Vector3 from, Vector3 to, Element el, bool land = true)   // land false: the blow itself shows the hit (one ring, not two)
        {
            var P = Of(el);
            var glow = TakeLine(2, 0.7f, Grad(Hdr(P.Main, 1.0f), Hdr(P.Deep, 0.8f)));
            var core = TakeLine(2, 0.2f, Grad(Hdr(P.Core, 2.2f), Hdr(P.Core, 1.6f)));
            glow.SetPosition(0, from); glow.SetPosition(1, to); core.SetPosition(0, from); core.SetPosition(1, to);
            var dir = (to - from).normalized; float acc = 0, accHit = 0;
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float env = Mathf.Sin(t / 0.45f * Mathf.PI), jit = Random.Range(0.85f, 1.15f);
                glow.widthMultiplier = 0.7f * env * jit; core.widthMultiplier = 0.2f * env;
                Spark(_over, from, Vector3.zero, Hdr(P.Core, 1.2f), 0.7f * env, Hold);   // muzzle
                Spark(_over, to, Vector3.zero, Hdr(P.Main, 1.0f), 1.0f * env, Hold);     // contact
                for (int i = Rate(ref acc, 70); i > 0; i--) TrailBit(Vector3.Lerp(from, to, Random.value), dir * 6, el, 1f);
                for (int i = Rate(ref accHit, 40); i > 0; i--) Streak(to, (Random.onUnitSphere - dir) * Random.Range(2f, 4.5f), Hdr(P.Core, 1.3f), 0.06f, 0.3f);
                yield return null;
            }
            ReleaseLine(glow); ReleaseLine(core);
            if (land) Impact(to, el, true);
        }

        public void Shockwave(Vector3 pos, Element el, float radius = 3, bool pool = true)
        {
            var P = Of(el); var g = Ground(pos);
            // Review E2 (15-3's purple plate, 13-1's frost plate): the inner shock in the white-hot core colour, a glow disc
            // and a flat wall over the whole area read as one solid sticker. Now the front ring runs out (Shock: a band, clear
            // inside), a thin second ring follows it, the pool is clear in the middle, the wall is a low rim, and a short wisp
            // rises. Same four decals and walls as before.
            GroundFx(_shock, g, 0.4f, radius * 2.1f, P.Main, 0.55f, 0.5f);   // L412 round 3: 0.8 bloomed over the team
            GroundFx(_ring, g, 0.3f, radius * 1.7f, P.Main, 0.5f, 0.65f);
            // pool: false after an Aoe that lays its own (Shadow): stacked additive layers burned a white line on pale hems,
            // whose lowest few centimetres sit under the ground decals (round 3, 11-fx-area-purple-staged).
            // L412 round 3 (12-6 Maelstrom 0.55 staged): the pool under the wave stacked on the area's own ground layer and the
            // hits' pools into a filled glow that bloomed over the team; the wave is its two moving rings only (`pool` is kept
            // for callers and ignored).
            Wall(pos, 0.4f, radius, 0.45f, 0.08f, P.Main, 0.45f, 0.55f);
            Wisp(pos, P, radius * 0.45f);
            // a rolling ring of dust puffs pushed out with the wave
            int n = N(14);
            for (int i = 0; i < n; i++)
            {
                float th = i / (float)n * Mathf.PI * 2 + Random.Range(-0.15f, 0.15f); var d = new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th));
                Puff(new Vector3(pos.x, 0.3f, pos.z) + d * 0.4f, d * radius * Random.Range(1.2f, 1.7f) + Vector3.up * 0.3f, Ldr(P.Main, 0.35f, 0.6f), Random.Range(1.1f, 1.7f), Random.Range(0.7f, 1.0f));
            }
            // Glowing element motes thrown out with the wave (round 3: grey rock chunks here lit as dark hard spheres in the
            // purple flood, beside the heroes; a caster's wave throws no rock).
            Embers(pos, N(6), P, 3f);
        }
        public void Heal(Vector3 pos)
        {
            var P = HEAL;
            // A spreading pool (clear in the middle, so the feet show), the ring running out ahead of it, a short wisp rising
            // (review E2: was a solid plate with a white-hot centre).
            GroundFx(_pool, pos, 1.4f, 2.6f, P.Main, (float)BattleFx.PoolGain, 1.0f);   // L412 round 3: its rim spreads out past the feet
            GroundFx(_ring, pos, 0.6f, 1.8f, P.Main, 0.6f, 0.8f);
            Wisp(pos, P, 0.5f);
            Wall(pos, 0.6f, 0.5f, 1.2f, 2.1f, P.Main, 0.8f, (float)BattleFx.LifeOnTarget(1.1));
            for (int i = 0; i < N(28); i++) { float th = Random.Range(0, Mathf.PI * 2), r = Random.Range(0.15f, 0.6f); Spark(_over, pos + new Vector3(Mathf.Cos(th) * r, Random.Range(0.1f, 1.2f), Mathf.Sin(th) * r), new Vector3(0, Random.Range(0.6f, 1.6f), 0), Hdr(i % 3 == 0 ? P.Core : P.Main, 1), Random.Range(0.08f, 0.2f), Random.Range(0.6f, 1.1f)); }
        }

        public void Buff(Vector3 pos, bool good)
        {
            var P = good ? GOLD : CURSE;
            // Round 5 (Ascend: three buffs in one instant stacked three gold pools into a cream disc under every unit): one ring
            // per unit per instant. L412 (scene 05-6 read 0.58 of the floor's contrast under the Ascend rings, gate 0.6): the
            // "faint" pool was not faint (gold is HDR, so the GroundPeak cap, not its gain, set its strength) and the ring was
            // the wide one; now only the thin rim-weighted buff ring, clear inside 0.7 of its radius.
            bool fresh = true;
            foreach (var (bp, bt) in _buffGround) if (Time.time - bt < 0.3f && (bp - pos).sqrMagnitude < 0.04f) { fresh = false; break; }
            if (fresh)
            {
                _buffGround.RemoveAll(x => Time.time - x.t >= 0.3f); _buffGround.Add((pos, Time.time));
                GroundFx(_buffRing, pos, 0.6f, 1.6f, P.Main, 0.5f, 0.8f);
            }
            if (good) Wisp(pos, P, 0.45f);
            for (int i = 0; i < N(good ? 18 : 22); i++)
            {
                float th = Random.Range(0, Mathf.PI * 2), r = Random.Range(0.2f, 0.6f);
                var p = pos + new Vector3(Mathf.Cos(th) * r, good ? Random.Range(0.1f, 0.8f) : Random.Range(1.3f, 2f), Mathf.Sin(th) * r);
                Spark(_over, p, new Vector3(0, good ? Random.Range(1.8f, 2.8f) : -Random.Range(1.5f, 2.4f), 0), Hdr(P.Core, 1), Random.Range(0.08f, 0.18f), 0.6f);
            }
            if (!good) Murk(pos + Vector3.up * 1.2f, N(5), P, 0.4f, 0.5f, 0.7f, 0.5f);
        }

        public void Shield(Vector3 pos)
        {
            var P = AQUA;
            Dome(pos + Vector3.up * 0.85f, 0.6f, 1.05f, P.Main, (float)BattleFx.LifeOnTarget(1.2));
            GroundFx(_ring, pos + Vector3.up * 0.9f, 1, 1.5f, OnBody(P.Main, 0.35f), 0.35f, 0.2f, 0, 0, true);   // round 4: was a solid dot over the hero
            GroundFx(_rune, pos, 0.9f, 1.3f, P.Main, 0.6f, 0.8f, 1);
        }

        // Damage-over-time tick: poison bubbles (and a coloured pulse) on the unit.
        public void DebuffTick(Vector3 pos, string kind = "poison")
        {
            Color c = kind == "burn" ? Palettes["flame"].Main : kind == "bleed" ? L(2.6f, 0.12f, 0.1f) : kind == "freeze" ? AQUA.Main : L(0.6f, 2.6f, 0.35f);
            var cy = pos + Vector3.up * 1.0f;
            GroundFx(_ring, cy, 0.35f, 1.0f, c, 0.6f, 0.4f, 0, 0, true);
            for (int i = 0; i < N(10); i++) Spark(_over, pos + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.3f, 1.2f), Random.Range(-0.3f, 0.3f)), new Vector3(0, Random.Range(0.5f, 1f), 0), Hdr(c, 0.9f), Random.Range(0.1f, 0.2f), 0.6f);
            if (kind == "poison") Murk(pos + Vector3.up * 0.8f, N(4), new Pal { Main = c, Deep = c * 0.35f }, 0.3f, 0.6f, 0.7f, 0.55f, Ldr(c, 1, (float)BattleFx.MurkRim));   // review E3: a glowing green core, a thin rim in its own colour (round 7)
        }

        public void DeathFade(Vector3 pos, Element el)
        {
            var P = Of(el);
            GroundFx(_pool, pos, 1.0f, 1.9f, P.Main, 0.35f, 1.6f);
            GroundFx(_ring, pos, 0.5f, 1.9f, P.Core, 0.5f, 1.2f);
            Wall(pos, 0.45f, 0.15f, 1.6f, 2.4f, P.Main, 0.35f, (float)BattleFx.LifeOnTarget(1.5));
            StartCoroutine(Stream(1.2f, N(60), k => Spark(_over, pos + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.1f, 1.8f) * (1 - k * 0.6f), Random.Range(-0.35f, 0.35f)), new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.6f, 1.4f), Random.Range(-0.15f, 0.15f)), Hdr(P.Core, 1), Random.Range(0.06f, 0.14f), Random.Range(0.6f, 1.1f))));
            // The fallen unit's last breath: was 16 dark-grey puffs at 0.6, a black cloud behind the targets (review E3).
            Murk(pos + Vector3.up * 0.8f, N(10), P, 0.3f, 0.9f, 1.2f, 0.6f, Ldr(P.Main, 1, (float)BattleFx.MurkRim));
        }

        // ---------- signatures (phase E steps 53-55) ----------
        // Each hero's motif (Core HeroSignatures, from its design's fx line): a small burst on each of its
        // hits (scale ~0.6), a big one on its ultimates (~1.4). Coloured from the hero's element palette.
        public void Signature(Vector3 pos, Element el, Motif m, float scale = 1f)
        {
            if (el == Blow) { Rubble(pos, scale); return; }
            var P = Of(el); float s = scale; int n = N(14 * s);
            Vector3 Out(float spd) { var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.6f; return d * spd * Random.Range(0.5f, 1f); }
            Color Pale(Color c, float w) => Color.Lerp(c, new Color(3, 3, 3, 1), w);
            switch (m)
            {
                case Motif.Wind:
                    for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2; var r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Spark(_over, pos + r * 0.45f * s, Vector3.Cross(Vector3.up, r) * 2.6f * s + Vector3.up * Random.Range(0.3f, 1f), Hdr(P.Core, 1), 0.07f * s, 0.45f); }
                    GroundFx(_ring, pos, 0.3f * s, 1.3f * s, P.Main, 0.5f, 0.3f, 6f, 0, true);
                    Ribbon(pos - Vector3.up * 0.3f * s, 0.45f * s, 1.1f * s, 0.45f, P, 1); if (s > 1) Ribbon(pos - Vector3.up * 0.3f * s, 0.6f * s, 1.4f * s, 0.55f, P, -1); break;
                case Motif.Embers:
                    Flames(pos - Vector3.up * 0.2f * s, N(4 * s), Of(Element.Flame), 0.25f * s, 0.55f * s, 0.5f);
                    Embers(pos, n, P, 1.8f * s); break;
                case Motif.Water:
                    for (int i = 0; i < n; i++) Spark(_fall, pos, Out(2.2f * s) + Vector3.up * 2.2f * s, Hdr(i % 2 == 0 ? AQUA.Core : P.Main, 0.9f), Random.Range(0.05f, 0.11f) * s, 0.7f);
                    // L412 round 3: one ground set per unit per GroundRepeat s, shared with the hit (FreshGround(_hitGround, Ground(pos)))
                    if (FreshGround(_hitGround, Ground(pos)))
                    {
                        GroundFx(_foam, new Vector3(pos.x, 0.02f, pos.z), 0.3f * s, 1.5f * s, AQUA.Core, 0.5f, 0.6f, 0.3f);
                        GroundFx(_ring, Ground(pos), 0.15f * s, 1.0f * s, AQUA.Core, 0.5f, 0.4f);   // round 7: no squat tube (a disc)
                    }
                    break;
                case Motif.Bubbles:
                    for (int i = 0; i < n; i++) Spark(_over, pos + Random.insideUnitSphere * 0.4f * s, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.4f, 0.9f), Random.Range(-0.2f, 0.2f)), Hdr(Pale(AQUA.Main, 0.3f), 0.6f), Random.Range(0.1f, 0.2f) * s, 1.2f); break;
                case Motif.Frost:
                    for (int i = 0; i < n; i++) Streak(pos, Out(3.6f * s), Hdr(Pale(AQUA.Core, 0.5f), 1.2f), 0.06f * s, 0.4f);
                    Smoke(pos, N(4 * s), new Color(0.85f, 0.92f, 1f), 0.3f * s, 0.6f * s, 0.9f, 0.3f); break;
                case Motif.Leaves:
                    for (int i = 0; i < n; i++) Leaf(pos + Random.insideUnitSphere * 0.3f * s, Out(1.6f * s) + Vector3.up * 1.4f * s, Ldr(Color.Lerp(P.Main, HEAL.Main, Random.value), 1, Random.Range(0.55f, 0.95f)), Random.Range(0.1f, 0.16f) * s, Random.Range(1.0f, 1.5f));
                    break;
                case Motif.Petals: case Motif.Feathers:
                    var pc = m == Motif.Petals ? Pale(P.Main, 0.35f) : Pale(P.Core, 0.6f);
                    for (int i = 0; i < n; i++) Spark(_fall, pos + Random.insideUnitSphere * 0.3f * s, Out(1.4f * s) + Vector3.up * 1.6f * s, Hdr(pc, 0.8f), Random.Range(0.08f, m == Motif.Feathers ? 0.18f : 0.13f) * s, Random.Range(0.9f, 1.4f)); break;
                case Motif.Stars:
                    for (int i = 0; i < n; i++) Spark(_over, pos, Out(2.6f * s), Hdr(i % 2 == 0 ? GOLD.Core : P.Core, 1.2f), Random.Range(0.05f, 0.14f) * s, Random.Range(0.4f, 0.8f));
                    GroundFx(_burst, pos, 0.4f * s, 1.1f * s, GOLD.Core, 0.6f, 0.22f, 2f, 0, true);
                    GroundFx(_flare, pos, 0.8f * s, 2.0f * s, GOLD.Core, 0.5f, 0.2f, 0, 0, true, true); break;
                case Motif.Lightning:
                    StartCoroutine(BoltRoutine(pos, P, s)); Sparks(pos, N(10 * s), P.Core, 3.5f * s, 0.06f, 0.25f); break;
                case Motif.Smoke:
                    Murk(pos, N(5 * s), P, 0.35f * s, 0.7f * s, 1.1f, 0.55f, Ldr(P.Main, 1, (float)BattleFx.MurkRim)); break;
                case Motif.Wisps:
                    for (int i = 0; i < n; i++) Spark(_over, pos + Random.insideUnitSphere * 0.5f * s, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.5f, 1.1f), Random.Range(-0.3f, 0.3f)), Hdr(i % 2 == 0 ? CURSE.Main : P.Main, 0.8f), Random.Range(0.12f, 0.22f) * s, Random.Range(0.9f, 1.5f));
                    Murk(pos, N(2 * s), P, 0.3f * s, 0.5f * s, 0.9f, 0.55f); break;
                case Motif.Bones:
                    for (int i = 0; i < n; i++) Spark(_fall, pos, Out(2.4f * s) + Vector3.up * 1.4f * s, Hdr(new Color(1.1f, 1.05f, 0.9f), 0.7f), 0.07f * s, 0.6f);
                    GroundFx(_ring, pos, 0.3f * s, 1.2f * s, CURSE.Main, 0.4f, 0.3f, 0, 0, true); break;
                case Motif.Mud:
                    Murk(pos, N(5 * s), P, 0.3f * s, 0.5f * s, 0.7f, 0.7f, new Color(0.55f, 0.42f, 0.28f));
                    Debris(pos, N(5 * s), 1.4f * s, 2.6f * s, 0.1f * s, new Color(0.4f, 0.3f, 0.2f)); break;
                case Motif.Runes:
                    GroundFx(_rune, pos, 0.4f * s, 1.0f * s, P.Main, 0.8f, 0.5f, 2.2f, 0, true); Sparks(pos, N(8 * s), P.Core, 1.6f * s, 0.06f, 0.4f); break;
                case Motif.Notes:
                    for (int i = 0; i < n; i++) { float a = Random.Range(0, Mathf.PI * 2); Spark(_over, pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.35f * s, new Vector3(Mathf.Cos(a) * 0.4f, Random.Range(0.8f, 1.5f), Mathf.Sin(a) * 0.4f), Hdr(GOLD.Core, 0.9f), Random.Range(0.06f, 0.11f) * s, 0.9f); }
                    GroundFx(_ring, pos, 0.2f * s, 1.0f * s, GOLD.Main, 0.5f, 0.35f, 0, 0, true); break;
                case Motif.Poison:
                    Murk(pos, N(4 * s), new Pal { Main = L(0.7f, 2.4f, 0.4f), Deep = L(0.25f, 0.8f, 0.15f) }, 0.3f * s, 0.5f * s, 0.9f, 0.45f, new Color(0.45f, 0.7f, 0.3f));
                    for (int i = 0; i < n; i++) Spark(_over, pos + Random.insideUnitSphere * 0.3f, new Vector3(0, Random.Range(0.4f, 1f), 0), Hdr(new Color(0.7f, 2.4f, 0.4f), 0.8f), 0.07f * s, 0.8f); break;
                case Motif.Shards:
                    for (int i = 0; i < n; i++) Streak(pos, Out(5f * s), Hdr(Pale(P.Core, 0.3f), 1.4f), Random.Range(0.06f, 0.11f) * s, 0.35f);
                    GroundFx(_burst, pos, 0.3f * s, 1.0f * s, P.Core, 0.6f, 0.18f, 0, 0, true); break;
                default: // Motes
                    for (int i = 0; i < n; i++) Spark(_over, pos + Random.insideUnitSphere * 0.4f * s, new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.5f, 1.2f), Random.Range(-0.25f, 0.25f)), Hdr(i % 2 == 0 ? P.Core : GOLD.Core, 0.9f), Random.Range(0.05f, 0.1f) * s, 1.0f); break;
            }
        }
        // Branching lightning: a jagged main bolt with two forks, re-struck three times, and a flash.
        IEnumerator BoltRoutine(Vector3 pos, Pal P, float s)
        {
            var g = Grad(Hdr(P.Core, 2.2f), Hdr(P.Main, 1.6f));
            var main = TakeLine(10, 0.07f * s, g); var f1 = TakeLine(5, 0.04f * s, g); var f2 = TakeLine(5, 0.035f * s, g);
            var glow = TakeLine(10, 0.3f * s, Grad(Hdr(P.Main, 0.7f), Hdr(P.Deep, 0.5f)));
            GroundFx(_glow, pos, 0.6f * s, 1.8f * s, OnBody(P.Core, 1.0f), 1.0f, 0.2f, 0, 0, true);   // round 8: AirPeak over bodies
            int flicks = Accessibility.BoltFlicks(Access.Flash); // one steady strike when flashes are limited
            for (int flick = 0; flick < flicks; flick++)
            {
                var top = pos + new Vector3(Random.Range(-0.5f, 0.5f), 2.6f * s, Random.Range(-0.5f, 0.5f));
                var pts = new Vector3[10];
                for (int i = 0; i < 10; i++) { float u = i / 9f; pts[i] = Vector3.Lerp(top, pos, u) + (i > 0 && i < 9 ? Random.insideUnitSphere * 0.22f * s : Vector3.zero); main.SetPosition(i, pts[i]); glow.SetPosition(i, pts[i]); }
                void Fork(LineRenderer f, int from)
                {
                    var o = pts[from]; var d = (Random.onUnitSphere + Vector3.down * 0.6f).normalized * 0.9f * s;
                    for (int i = 0; i < 5; i++) f.SetPosition(i, o + d * (i / 4f) + (i > 0 ? Random.insideUnitSphere * 0.1f * s : Vector3.zero));
                }
                Fork(f1, Random.Range(2, 5)); Fork(f2, Random.Range(4, 8));
                main.widthMultiplier = 0.07f * s * (1 - flick * 0.2f);
                float wait = flicks == 1 ? 0.16f : 0.05f; while ((wait -= Time.deltaTime) > 0) yield return null;
            }
            ReleaseLine(main); ReleaseLine(f1); ReleaseLine(f2); ReleaseLine(glow);
        }

        // A short glowing trail on the weapon hand for one melee strike (element colour).
        public void WeaponTrail(Transform hand, Element el, float dur = 0.45f, bool ash = false) { if (hand != null) StartCoroutine(TrailRoutine(hand, ash ? ASH_FIRE : Of(el), dur, ash)); }
        IEnumerator TrailRoutine(Transform hand, Pal P, float dur, bool soft)
        {
            var tr = soft ? AshTrail(hand.position, 0.16f, 0.08f, P) : TakeTrail(hand.position, 0.18f, 0.14f, Grad(Hdr(P.Core, 1.3f), Hdr(P.Main, 0.6f)));
            for (float t = 0; t < dur && hand != null; t += Time.deltaTime) { tr.transform.position = hand.position; yield return null; }
            yield return ReleaseTrail(tr);
        }

        // Mythical heroes' ember orbit (MYTHICAL.md: the Legendary aura plus a slow ember-orbit ring): a few crimson and gold
        // embers on a slow ring around the waist, the ring turning with time.
        public void EmberOrbit(Vector3 pos, float t)
        {
            var crimson = new Color(1f, 0.231f, 0.361f); var gold = new Color(1f, 0.69f, 0.18f);
            for (int i = 0; i < 3; i++)
            {
                float a = t * 0.9f + i * Mathf.PI * 2 / 3;
                var p = pos + new Vector3(Mathf.Cos(a) * 0.62f, 0.75f + Mathf.Sin(t * 1.3f + i) * 0.08f, Mathf.Sin(a) * 0.62f);
                var v = new Vector3(-Mathf.Sin(a), 0.1f, Mathf.Cos(a)) * 0.35f;
                Spark(_over, p, v, Hdr(i == 0 ? gold : crimson, 1.4f), 0.07f, 0.9f);
            }
        }
        // Form 2's glow (ASHMIRA_FORMS.md "Art": the horns ignite, the tail tip burns, the cape hem glows): small licking flames
        // at each horn tip and the tail tip, and a row of embers along the cape hem, emitted a few times a second while the form
        // holds. Each point is a world position read from the bones that frame (horn tips from the head, tail sb_30_6, hem sb_2x_4).
        public void FormGlow(Vector3[] flames, int nFlames, Vector3[] hem, int nHem)
        {
            var hot = new Color(1f, 0.55f, 0.15f); var crimson = new Color(1f, 0.231f, 0.361f);
            for (int i = 0; i < nFlames; i++)
                for (int k = 0; k < 3; k++)   // build 47038660394: the first size (0.05-0.09) didn't show at battle distance
                    Spark(_over, flames[i] + Random.insideUnitSphere * 0.04f, new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(0.45f, 0.9f), Random.Range(-0.06f, 0.06f)), Hdr(k == 0 ? hot : crimson, 3.2f), Random.Range(0.12f, 0.2f), 0.45f);
            for (int i = 0; i < nHem; i++)
                Spark(_over, hem[i] + Random.insideUnitSphere * 0.06f, new Vector3(0, Random.Range(0.2f, 0.45f), 0), Hdr(i % 2 == 0 ? hot : crimson, 2.4f), Random.Range(0.08f, 0.13f), 0.6f);
        }
        // The one-second transformation beat (ASHMIRA_FORMS.md): a flame ring at her feet, a column of embers and a shock ring.
        public void FormBurst(Vector3 pos, Element el)
        {
            var P = Of(el);
            GroundFx(_ring, pos, 0.3f, 1.8f, P.Core, 0.9f, 0.6f, 0, 0, true);
            for (int i = 0; i < N(18); i++)
            {
                var off = Random.insideUnitCircle * 0.4f;
                Spark(_over, pos + new Vector3(off.x, Random.Range(0.1f, 0.6f), off.y), new Vector3(off.x, Random.Range(1.2f, 2.6f), off.y), Hdr(i % 3 == 0 ? new Color(1f, 0.231f, 0.361f) : P.Core, 1.8f), Random.Range(0.06f, 0.12f), 1.0f);
            }
        }

        // Legendary heroes' ambient aura: one or two motif motes drifting up around them.
        public void Aura(Vector3 pos, Element el, Motif m)
        {
            var P = Of(el);
            for (int i = 0; i < N(1.5f); i++)
            {
                var off = Random.insideUnitCircle * 0.55f;
                Spark(m == Motif.Petals || m == Motif.Leaves || m == Motif.Feathers ? _fall : _over, pos + new Vector3(off.x, Random.Range(0.1f, 1.2f), off.y), new Vector3(0, Random.Range(0.25f, 0.6f), 0), Hdr(P.Core, 0.5f), Random.Range(0.04f, 0.08f), 1.4f);
            }
        }

        // Heartfire Torrent: a stream of molten fire from the Titan's open chest core (`source`, read every frame so
        // it follows the socket as the body turns) toward a point that sweeps from `a` to `b` over `dur` seconds, in
        // the day's element. Layers: big licking flame tongues along the stream, ember streaks, a pale heat-haze
        // shimmer above it, dark smoke and molten splashes where it lands, and pools left behind. On Low only the
        // embers, the glowing core, the splashes and the pools (TitanSpec.HeavyBreath). All rates are per second.
        // alive: the caster is still there (its view is destroyed when the battle is left mid-breath); the stream ends when not.
        public IEnumerator Breath(System.Func<Vector3> source, Vector3 a, Vector3 b, Element el, float dur, System.Func<bool> alive = null)
        {
            var P = Of(el); var F = P; bool heavy = Sigilbound.Core.TitanSpec.HeavyBreath(Tier);
            float aEmber = 0, aFlame = 0, aHaze = 0, aSmoke = 0, aSplash = 0, nextPool = 0;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (alive != null && !alive()) yield break;
                var mouth = source(); var tgt = Vector3.Lerp(a, b, t / dur);
                float ramp = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((dur - t) / 0.25f + 0.3f);
                Spark(_over, mouth, Vector3.zero, Hdr(F.Core, 1.2f), 0.9f * ramp, Hold); // the glowing maw
                for (int i = Rate(ref aEmber, 150 * ramp); i > 0; i--)
                {
                    var to = tgt + Random.insideUnitSphere * 0.9f; to.y = Mathf.Max(0.2f, to.y);
                    var v = to - mouth; float spd = Random.Range(11f, 16f);
                    Streak(mouth + Random.insideUnitSphere * 0.25f, v.normalized * spd + Random.insideUnitSphere * 1.5f, Hdr(i % 3 == 0 ? P.Core : F.Core, 1.3f), Random.Range(0.05f, 0.1f), v.magnitude / spd * Random.Range(0.95f, 1.2f));
                }
                for (int i = heavy ? Rate(ref aFlame, 70 * ramp) : 0; i > 0; i--)
                {
                    var to = tgt + Random.insideUnitSphere * 0.7f; var v = to - mouth; float spd = Random.Range(8.5f, 11.5f);
                    FlameAt(mouth + Random.insideUnitSphere * 0.3f, v.normalized * spd + Random.insideUnitSphere * 0.8f + Vector3.up * 0.8f, Hdr(i % 3 == 0 ? F.Core : (i % 3 == 1 ? F.Main : P.Main), 1.0f), Random.Range(1.2f, 2.1f), v.magnitude / spd * Random.Range(0.9f, 1.15f));
                }
                for (int i = heavy ? Rate(ref aHaze, 8 * ramp) : 0; i > 0; i--) // heat haze: faint pale puffs rising over the stream
                {
                    var p = Vector3.Lerp(mouth, tgt, Random.Range(0.3f, 1f)) + Vector3.up * 0.6f;
                    Puff(p, Vector3.up * 1.2f, new Color(1f, 0.92f, 0.82f, 0.07f), Random.Range(1.6f, 2.4f), 0.8f);
                }
                for (int i = heavy ? Rate(ref aSmoke, 7) : 0; i > 0; i--) Puff(tgt + Random.insideUnitSphere * 0.5f + Vector3.up * 0.4f, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.8f, 1.4f), Random.Range(-0.3f, 0.3f)), new Color(0.2f, 0.14f, 0.11f, 0.45f), Random.Range(1.4f, 2.2f), Random.Range(1.0f, 1.4f));
                for (int i = Rate(ref aSplash, 26 * ramp); i > 0; i--) // molten splashes where it lands
                {
                    var d = Random.insideUnitCircle * 2.2f; var g = Ground(tgt, 0.15f) + new Vector3(d.x, 0, d.y) * 0.25f;
                    if (i % 2 == 0) Spark(_fall, g, new Vector3(d.x, Random.Range(2.5f, 4.5f), d.y), Hdr(i % 4 == 0 ? F.Core : F.Main, 1.1f), Random.Range(0.07f, 0.13f), Random.Range(0.55f, 0.85f));
                    else Streak(g, new Vector3(d.x * 1.5f, Random.Range(3f, 5f), d.y * 1.5f), Hdr(F.Core, 1.3f), 0.07f, 0.5f);
                }
                if (t >= nextPool) { nextPool = t + 0.32f; LavaPool(tgt, el); }
                yield return null;
            }
        }
        // A pool of lava where the breath lands: molten veins under a crust that forms over them, a red
        // underglow, bubbles that pop (with a flicker of flame and a spit of droplets) and heat smoke, ~3.5 s.
        public void LavaPool(Vector3 at, Element el = Element.Flame)
        {
            var F = Of(el); var g = Ground(at, 0.035f);
            GroundFx(_glow, g, 1.4f, 2.4f, F.Deep, 0.8f, 3.3f);
            GroundFx(_lava, g, 0.5f, 1.8f, F.Main, 1.25f, 3.5f, 0.06f);
            GroundFx(_lava, g, 0.3f, 1.2f, F.Core, 0.6f, 2.2f, -0.1f, 0.1f);
            GroundFxA(_crust, Ground(at, 0.05f), 0.7f, 2.0f, new Color(1, 1, 1, 0.95f), 3.2f, 0, 0.3f);
            if (Tier > 0) StartCoroutine(Bubbles(g, 3f, el));
            Murk(g, N(2), F, 0.5f, 0.8f, 1.6f, 0.35f, Ldr(F.Main, 1, (float)BattleFx.MurkRim));   // round 7: was a brown-black heat smoke
        }
        IEnumerator Bubbles(Vector3 g, float dur, Element el = Element.Flame)
        {
            var F = Of(el);
            float next = Random.Range(0.15f, 0.4f);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (t < next) { yield return null; continue; }
                next = t + Random.Range(0.25f, 0.5f) / Mathf.Max(0.5f, _mult);
                var off = Random.insideUnitCircle * 0.55f; var p = g + new Vector3(off.x, 0.01f, off.y);
                GroundFx(_ring, p, 0.08f, 0.4f, F.Core, 0.9f, 0.22f);
                for (int i = 0; i < 3; i++) Spark(_fall, p, new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.6f, 2.6f), Random.Range(-0.6f, 0.6f)), Hdr(F.Core, 1.1f), 0.06f, 0.5f);
                if (Random.value < 0.5f) FlameAt(p, Vector3.up * 0.8f, Hdr(F.Main, 0.9f), Random.Range(0.4f, 0.7f), 0.45f);
                if (Random.value < 0.3f) Puff(p + Vector3.up * 0.2f, Vector3.up * 0.7f, Ldr(F.Main, 0.3f, (float)BattleFx.MurkRim), 0.9f, 1.2f);
                yield return null;
            }
        }
        // Fire flaring up around a hero caught in the breath: licking tongues, embers, a little smoke.
        public void FireFlare(Vector3 feet, Element el = Element.Flame)
        {
            var F = Of(el);
            Flames(feet + Vector3.up * 0.1f, N(7), F, 0.4f, 0.9f, 0.6f);
            Embers(feet + Vector3.up * 0.5f, N(6), F, 2f);
            Murk(feet + Vector3.up * 1.0f, N(1), F, 0.2f, 0.6f, 1.0f, 0.35f, Ldr(F.Main, 1, (float)BattleFx.MurkRim));
        }

        // Burning cracks spreading across the ground from pos (Titan finishers): a dark fissure under the
        // glowing seams, rock chunks thrown up, embers breathing out of the cracks, and a dust ring.
        public void Cracks(Vector3 pos, Element el, float radius = 4)
        {
            var P = Of(el); var g = Ground(pos);
            GroundFxA(_crack, Ground(pos, 0.025f), radius * 0.35f, radius * 1.02f, new Color(0.04f, 0.025f, 0.02f, 0.9f), 2.4f);
            GroundFx(_crack, g, radius * 0.3f, radius, P.Main, 1.2f, 1.8f);
            GroundFx(_crack, g, radius * 0.2f, radius * 0.85f, P.Core, 0.7f, 1.0f, 0, 0.05f);
            GroundFx(_glow, g, radius * 0.6f, radius * 1.1f, P.Deep, 0.5f, 1.6f);
            Debris(pos, N(8 * Mathf.Clamp(radius / 4, 0.6f, 1.5f)), radius * 0.9f, 4.5f, 0.22f);
            StartCoroutine(Stream(1.0f, N(18), k =>
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(0.3f, 0.9f) * radius * 0.5f;
                Streak(g + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r), new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.5f, 3f), Random.Range(-0.4f, 0.4f)), Hdr(P.Core, 1.3f), 0.05f, Random.Range(0.6f, 1.0f));
            }));
            Dust(pos, radius * 0.6f, el);
        }
        // A rolling ring of dust and grit (the Titan landing, roaring, slamming): billowing puffs pushed
        // outward, a few pebbles and sparks.
        public void Dust(Vector3 pos, float radius, Element el)
        {
            float k = Mathf.Clamp(radius / 2, 0.5f, 2);
            int n = N(14 * k);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2 + Random.Range(-0.2f, 0.2f); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var col = Color.Lerp(DUST, Ldr(Of(el).Main, 1, 0.8f), 0.5f) * Random.Range(0.9f, 1.1f); col.a = 0.45f;   // round 7: element-tinted, never grey-black
                Puff(new Vector3(pos.x, 0.3f, pos.z) + d * radius * 0.3f, d * Random.Range(1.4f, 2.6f) * radius / 2 + Vector3.up * Random.Range(0.3f, 0.8f), col, Random.Range(0.9f, 1.5f) * Mathf.Clamp(radius / 2, 0.7f, 1.8f), Random.Range(1.0f, 1.5f));
            }
            Debris(pos, N(3 * k), radius * 0.8f, 2.5f, 0.12f);
            Sparks(pos + Vector3.up * 0.2f, N(10), Of(el).Main, 3f, 0.08f, 0.5f, 1.5f);
        }

        // Titan slam (Bedrock Hammer, Faultline Leap, the Earthsplitter): a flash, a double shock ring, a burst, rock chunks hurled up,
        // a dust wave, a spray of sparks and a ring of secondary impacts.
        public void TitanSlam(Vector3 pos, Element el)
        {
            var P = Of(el); const float R = 4.2f;
            GroundFx(_glow, pos + Vector3.up * 0.5f, 2f, 5f, P.Core, 1.1f, 0.2f, 0, 0, true);
            GroundFx(_flare, pos + Vector3.up * 0.5f, 4f, 9f, P.Core, 0.7f, 0.3f, 0, 0, true, true);
            Shockwave(pos, el, R);
            GroundFx(_shock, Ground(pos), 1.5f, R * 2.4f, P.Core, 1.1f, 0.7f);
            GroundFx(_burst, Ground(pos), R, R * 1.6f, P.Main, 0.8f, 0.9f);
            Debris(pos, N(16), 3.5f, 6f, 0.28f);
            Sparks(pos + Vector3.up * 0.4f, N(30), P.Core, 8, 0.12f, 0.6f, 2);
            int m = _mult >= 1 ? 6 : 3;
            for (int i = 0; i < m; i++) { float th = i / (float)m * Mathf.PI * 2, r = Random.Range(1.6f, 2.6f); var p = pos + new Vector3(Mathf.Cos(th) * r, 0.4f, Mathf.Sin(th) * r); StartCoroutine(After(0.08f + i * 0.05f, () => Impact(p, el, false))); }
        }

        // Energy gathering at a point (the Titan's chest core in the Heartfire Torrent's wind-up).
        public void ChargeAt(Vector3 at, Element el, float dur, float radius = 1f) => StartCoroutine(ChargeAtRoutine(at, el, dur, radius));
        IEnumerator ChargeAtRoutine(Vector3 at, Element el, float dur, float radius)
        {
            var P = Of(el); float acc = 0;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                for (int i = Rate(ref acc, 50); i > 0; i--) { var from = at + Random.onUnitSphere * radius; Spark(_over, from, (at - from) * 2.6f, Hdr(P.Core, 1), 0.14f, 0.38f); }
                yield return null;
            }
        }
        // The Titan's open chest core: one soft glow particle on it this frame (TitanBody; ~1 live particle).
        // The chest core (review E4): it was one additive sprite of the seam colour x up to 2.5, which clipped to a flat white
        // blob over the chest (phone-portrait intro). Now an element-coloured halo whose brightest channel stays at
        // BattleFx.CoreHalo, with a small white-hot centre (CoreHot of its size) that only shows as the core charges.
        public void CoreGlow(Vector3 at, Color seam, float strength, float size)
        {
            float k = Mathf.Clamp(strength, 0, 2.5f);
            var hue = Ldr(seam, 1, 1f);   // the seam colour with its brightest channel at 1
            Spark(_over, at, Vector3.zero, Hdr(hue, (float)BattleFx.CoreHalo * Mathf.Min(1f, k)), size, Hold);
            if (k > 1f) Spark(_over, at, Vector3.zero, Hdr(Color.Lerp(hue, Color.white, 0.35f), (k - 1f) * 0.5f), size * (float)BattleFx.CoreHot, Hold);
        }
        // Where a storm bolt lands (ArenaReactor.Lightning, review E4): a short flash on the ground and in the air. One pooled
        // decal; with Settings > Flash effects off nothing shows (the bolt itself is hidden then too).
        public void SkyFlash(Vector3 at, Color c)
        {
            if (Access.Flash >= 2) return;
            float fl = Mathf.Max(0.25f, Access.FlashScale);
            // Round 4: a hero in front still hid it, so the billboard is drawn on the camera's line to the strike, nearer than the
            // team (BattleFx.FlashNear m from the camera) and scaled to keep its size on screen: it reads over the heroes.
            bool onBody = at.y > 0.5f;   // titan-bolt-read round 2: a Titan fight's bolt strikes the Titan's shoulder, not the floor
            var hit = onBody ? at : at + Vector3.up * 1.2f; var eye = _cam != null ? _cam.transform.position : hit;
            float dist = Vector3.Distance(eye, hit), f = dist > (float)BattleFx.FlashNear ? (float)BattleFx.FlashNear / dist : 1f;
            // Round 8 (layout fx-bolt-staged: the white flash covered the knight in front): drawn over the team, so it adds at most
            // BattleFx.AirPeak like every flash over a body.
            float fs = onBody ? 0.72f : 1f;   // round 6: on a body the flash reached the centre hero's HP badge
            GroundFx(_glow, Vector3.Lerp(eye, hit, f), 3.5f * f * fs, 9f * f * fs, OnBody(c, 1.3f * fl), 1.3f * fl, 0.28f, 0, 0, true);
            for (int i = 0; i < N(10); i++) Streak(at + Vector3.up * 0.3f, Random.onUnitSphere * Random.Range(4f, 9f) + Vector3.up * 4f, Hdr(c, 1.4f), Random.Range(0.08f, 0.16f), Random.Range(0.3f, 0.55f));
            // titan-bolt-read: where it struck stays lit for the bolt's whole life (hold and afterglow). On the floor: a hot
            // blue-white glow that flashes and goes, and a cooling ember crack under it (both through the shared ground path).
            // On a body (the Titan's shoulder): a glow clinging to the struck point (drawn on the camera's line like the flash)
            // and embers dropping off it, no floor decal in mid-air.
            float r = (float)BattleFx.ScorchRadius, life = (float)BattleFx.BoltLife;
            var P = Of(Element.Tide); var F = Of(Element.Flame);   // the bolt's blue-white, then embers (floor-graded: BattleScenesFxTests)
            if (onBody)
            {
                GroundFx(_glow, Vector3.Lerp(eye, hit, f), 1.1f * f, 2.4f * f, OnBody(P.Core, fl), fl, life * 0.8f, 0, 0, true);
                // round 5 (reviewer: a dim blue blob, gone by frame 15): a warm scorch glow stays on the struck shoulder past the bolt
                GroundFx(_glow, Vector3.Lerp(eye, hit, f * 1.02f), 0.6f * f, 1.5f * f, OnBody(F.Core, fl), 0.9f * fl, life * 1.25f, 0, 0, true);
                // round 4 (reviewer: large ember dots read as flat orange discs away from the hit, the small ones vanished): bright
                // short streaks from the hit point itself, falling and spreading out, with a few small hot sparks among them
                for (int i = 0; i < N(18); i++)
                {
                    // round 6 (reviewer: still grey-white dots): faster (the streak stretches with speed), a deep warm orange
                    var v = new Vector3(Random.Range(-3.4f, 3.4f), Random.Range(-6f, 1f), Random.Range(-2.6f, 0.4f));
                    var warm = new Color(2.8f, 1.05f, 0.22f);
                    Streak(at + Random.insideUnitSphere * 0.15f, v, Hdr(i % 4 == 0 ? Color.Lerp(warm, new Color(2.6f, 2.0f, 1.3f), 0.5f) : warm, 2.4f), Random.Range(0.16f, 0.24f), Random.Range(0.6f, 1.0f));
                    if (i % 3 == 0) Spark(_over, at + Random.insideUnitSphere * 0.15f, v * 0.5f, Hdr(warm, 2.4f), Random.Range(0.16f, 0.24f), Random.Range(0.5f, 0.8f));
                }
                return;
            }
            GroundFx(_glow, at, r * 0.5f, r, P.Core, (float)BattleFx.ScorchPeak * fl, life * 0.6f);
            GroundFx(_crack, at, r * 0.55f, r * 0.75f, F.Deep, 0.8f * fl, life + 0.15f);
        }
        // A short rising wisp over a ground circle (review E2): a few soft motes lifting from the ring.
        void Wisp(Vector3 pos, Pal P, float r)
        {
            for (int i = 0; i < N(6); i++)
            {
                float th = Random.Range(0, Mathf.PI * 2);
                Spark(_over, pos + new Vector3(Mathf.Cos(th) * r, 0.1f, Mathf.Sin(th) * r), new Vector3(-Mathf.Cos(th) * 0.15f, Random.Range(0.9f, 1.5f), -Mathf.Sin(th) * 0.15f), Hdr(P.Main, 0.7f), Random.Range(0.25f, 0.4f), Random.Range(0.45f, 0.7f));
            }
        }
        // A crystal ridge breaking off the Titan: a flash in the seam colour, `n` crystal shards (none on Low) and a
        // few sparks, thrown along `dir`.
        public void RidgeShatter(Vector3 at, Vector3 dir, Element el, Color seam, int n)
        {
            GroundFx(_glow, at, 0.6f, 2.2f, seam, 1.2f, 0.25f, 0, 0, true);
            var crystal = new Color(0.62f, 0.64f, 0.7f, 1);
            for (int i = 0; i < n; i++)
            {
                var v = (dir.normalized + Random.insideUnitSphere * 0.45f) * Random.Range(4f, 7f);
                Emit(_debris, at, v, crystal * Random.Range(0.85f, 1.15f), Random.Range(0.25f, 0.45f), Random.Range(1.1f, 1.6f), Random.Range(0, 360f), Random.Range(-500f, 500f));
            }
            if (n > 0) Sparks(at, N(10), Of(el).Core, 5f, 0.1f, 0.5f, 1f);
        }

        // Short full-screen flash on crits.
        // Settings > Accessibility > Flash effects: weaker when Reduced, none when Off.
        // The quad sits at the near plane and is far bigger than the view, so only the bright middle of the burst shows:
        // it tints the WHOLE screen. Step 138: it held its full strength for its life and every crit restarted it, so an
        // AoE ultimate's chain of Gale crits ("Avalanche", the owner's 11-1 shot) washed the battle out in green. Now it
        // fades out, peaks at FlashPeak, and a crit within FlashGap of the last one doesn't flash again.
        public const float FlashPeak = 0.1f, FlashDur = 0.18f, FlashGap = 0.6f;
        Color _flashC; float _lastFlash = -10f;
        public static int FlashesShown, FlashesSkipped;   // the smoke tour's SBFLASH line
        public bool FlashOn => _flashT >= 0;
        public void CritFlash(Element el)
        {
            float fs = Access.FlashScale; if (fs <= 0) return;
            if (Time.unscaledTime - _lastFlash < FlashGap) { FlashesSkipped++; return; }
            _lastFlash = Time.unscaledTime; FlashesShown++;
            _flashT = 0; _flashDur = FlashDur;
            _flashC = Hdr(Of(el).Core, FlashPeak * fs);
            _flash.gameObject.SetActive(true);
            _flash.sharedMaterial.SetColor("_TintColor", _flashC);
            _flash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
        }

        void Update()
        {
            if (_flashT < 0) return;
            _flashT += Time.unscaledDeltaTime;
            float a = 1 - _flashT / _flashDur;
            if (a <= 0) { _flashT = -1; _flash.gameObject.SetActive(false); return; }
            var c = _flashC * (a * a); c.a = 1;   // additive: fading the colour fades the flash
            _flash.sharedMaterial.SetColor("_TintColor", c);
            _flash.transform.localScale = new Vector3(3, 3, 1) * (1 + _flashT * 3);
        }

        // Emits n times spread over dur seconds, by elapsed time (catches up within a frame at low fps).
        IEnumerator Stream(float dur, int n, System.Action<float> emit)
        {
            int done = 0;
            for (float t = 0; done < n; t += Time.deltaTime)
            {
                int want = Mathf.Min(n, Mathf.FloorToInt(t / dur * n) + 1);
                while (done < want) { emit(done / (float)n); done++; }
                yield return null;
            }
        }
        IEnumerator After(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }
    }
}
