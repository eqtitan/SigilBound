// Night battle lighting (PLAN step 151, docs/sigilbound/art/NIGHT_LIGHTING.md). Built with the arena on night stops only.
// Shipped (owner's pick after four comparison rounds, 2026-12-01): option C for the scenery plus the subtle night edge
// glow on the characters, no ring light. Option and EdgeGlow are statics so the smoke tour can still show "before" (0).
//   0 off: as before.
//   1 A painted light: soft light pools on the ground and halos at every fire-like prop, a sweeping ground ellipse
//     under the lighthouse beam, a warm hero fill toward the nearest fires and the moon key turned off the camera axis.
//     No new real-time lights.
//   2 B hybrid: A, plus real point lights on the fire sources nearest the ring (Low 0, Medium 2, High 3, Ultra 5,
//     counting the brazier lights ArenaReactor already adds) and a real spot light under the lighthouse beam (High+).
//     The character shaders take these lights (_SigilExtraLights = 1).
//   3 C everything: A's pools on every glowing prop, and every source (fire and glow) a real light, up to 12, with the
//     per-object light limit raised to 8.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;
#if SB_URP
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace Sigilbound.Client
{
    public sealed class NightLights : MonoBehaviour
    {
        public static int Option = 3;
        // Round 2 (owner, 2026-12-01): a soft moonlight on the ring so the heroes read; off in the shipped version. Ring adds one
        // cool spot light from the camera side, aimed at the ring, on every tier (the heroes take it through the shader loop).
        public static bool Ring;
        // Round 3 (owner, 2026-12-01: "both, compared", heroes "clearly readable"): the hero night fill inside the character
        // shaders instead of a light: a strong cool _SigilFillColor from the camera side. No light cost on any tier.
        public static bool HeroFill;
        // Round 2's ring at 1.1 lifted the heroes only 10-20 % (run 46579716974): round 3 is 5x, in a tighter cone.
        const float RingAtHeroes = 5.5f, RingCone = 46f, RingInner = 26f;
        static readonly Color HeroFillNight = new Color(0.42f, 0.48f, 0.62f);
        // Round 4 (owner, 2026-12-01: "edge glow + ring", two strengths): near-black outfits cannot be lit into reading (L104),
        // so the character shaders add an element-colour edge glow all round the silhouette at night (_SigilNightRim).
        // No light cost on any tier. The owner picked subtle (round 4, run 46734909185).
        // Owner-approved mockup (2026-12-02/03): 1.25 at Home and in battle (1.8 read as neon).
        public static float EdgeGlow = EdgeShipped;
        public const float EdgeSubtle = 0.6f, EdgeStrong = 1.4f, EdgeShipped = 1.25f;
        static readonly int NightRimId = Shader.PropertyToID("_SigilNightRim");
        // Night metal (CharacterPainted _SigilEnvNight): the metal reflection's studio light turns to dim moonlight on every
        // night stop, whatever Option says (Ulfgar's steel blade glared white at night, owner must-fix 2026-12-02).
        static readonly int EnvNightId = Shader.PropertyToID("_SigilEnvNight");
        public static readonly string[] Names = { "off", "A", "B", "C" };
        public static string Summary = "";   // what the last build did (the smoke tour logs it)
        // The moonlit pool under the fight (Core/BattleLight, battle-scenes review A3): 1 while a night battle is lit
        // (Arena.BrightenBattle), 0 otherwise (Home, menus, the tour's "before"). Its quads ride in the pool mesh below.
        public static float MoonPool;
        int _moonQuads;
        static readonly int ExtraId = Shader.PropertyToID("_SigilExtraLights");
        static readonly int FillDirId = Shader.PropertyToID("_SigilFillDir"), FillColorId = Shader.PropertyToID("_SigilFillColor");
        static readonly int[] PointBudget = { 0, 2, 3, 5 };
        static readonly int[] CBudget = { 0, 6, 12, 12 };   // C's real lights per tier (Low: none, the ring light only)
        static readonly Vector3 RingCentre = new Vector3(0, 0, 0.6f);
        static readonly Color Warm = new Color(1f, 0.6f, 0.3f), WarmPool = new Color(1f, 0.55f, 0.22f);
        static Texture2D _radial;

        sealed class Src { public Transform T; public Vector3 P; public float Foot, Size, Dist; public Color C; public bool Fire; public float Seed; }
        readonly List<Src> _src = new List<Src>();
        readonly List<Light> _lights = new List<Light>(); readonly List<Src> _lit = new List<Src>();
        int _option, _tier; bool _started;
        Camera _cam;
        // Lighthouse beam (the lair's turning lamp): its local beam axis, the ground sweep and the spot light.
        Transform _lamp; Vector3 _lampAxis, _lampFoot; float _sweepDist; Light _spot, _ring; bool _ringOn;
        Mesh _pools, _halos; Material _poolMat, _haloMat;
        Vector3[] _pv, _hv; Color[] _pc, _hc;
        int _maxAddRestore = -1;

        // darkSky: a biome that is night-dark at every hour (Biome.DarkSky): by day it gets the moonlit pool only (no edge
        // glow, fire lights or moon turn; the stop is not night), so its battles read like the night stops (review A3).
        public static void Build(Transform scenery, SceneLight li, Light sun, Camera cam, int tier, bool darkSky = false)
        {
            Shader.SetGlobalFloat(ExtraId, 0f);
            Shader.SetGlobalFloat(NightRimId, 0f);
            Shader.SetGlobalFloat(EnvNightId, li != null && li.Night ? 1f : 0f);
            Summary = "";
            if (li != null && !li.Night && darkSky)
            {
                if (BattleLight.MoonPoolQuads(tier) == 0) return;   // Low: the floor lift only, nothing added
                var p = scenery.gameObject.AddComponent<NightLights>();
                p._tier = tier; p._cam = cam; p._started = true;   // pool only: no real lights to start
                p.BuildPools(scenery);
                Summary = $"dark sky tier {Quality.Tiers[tier]}: moon pool {p._moonQuads}";
                return;
            }
            if (li == null || !li.Night || Option <= 0) return;
            var n = scenery.gameObject.AddComponent<NightLights>();
            Shader.SetGlobalFloat(NightRimId, EdgeGlow);
            n._option = Option; n._tier = tier; n._cam = cam; n._ringOn = Ring;
            n.Gather(scenery);
            n.Shared(sun);
            n.BuildPools(scenery);
            Summary = $"option {Names[Option]} tier {Quality.Tiers[tier]}: {n._src.Count} sources ({n.FireCount} fire), lamp {(n._lamp != null ? "yes" : "no")}{(HeroFill ? ", hero fill" : "")}{(EdgeGlow > 0 ? $", edge glow {EdgeGlow:0.0}" : "")}, moon pool {n._moonQuads}";
        }

        int FireCount { get { int k = 0; foreach (var s in _src) if (s.Fire) k++; return k; } }

        // Every prop that looks like it gives light: the fire and ember glow materials (lanterns, torch posts, braziers,
        // fire story pieces such as the Last Pyre), and for option C every other emissive prop (caps, crystals, shards).
        void Gather(Transform scenery)
        {
            foreach (var r in scenery.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name.StartsWith("Sky")) continue;
                if (r.name == "Story_lighthouse_lamp" && r.transform.lossyScale.x > 0.6f)
                {
                    _lamp = r.transform;
                    var mf = r.GetComponent<MeshFilter>();
                    var c = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.right;
                    c.y = 0; _lampAxis = c.sqrMagnitude > 1e-4f ? c.normalized : Vector3.right;
                    _lampFoot = new Vector3(r.transform.position.x, 0, r.transform.position.z);
                    _sweepDist = Mathf.Clamp(Vector3.Distance(_lampFoot, RingCentre), 8f, 20f);
                    continue;
                }
                bool isFire = false, isGlow = false; Color gc = Color.white;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    if (Scenery.Burns(m)) { isFire = true; break; }
                    if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor"))
                    {
                        var e = m.GetColor("_EmissionColor"); float mx = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                        if (mx > 0.05f) { isGlow = true; gc = e / mx; gc.a = 1; }
                    }
                }
                if (!isFire && !(isGlow && _option == 3)) continue;
                var b = r.bounds;
                var p = new Vector3(b.center.x, b.max.y - Mathf.Min(0.35f, b.size.y * 0.2f), b.center.z);
                float size = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z), 0.6f, 6f);
                if (size > 2.5f) p.y = b.center.y + b.extents.y * 0.4f;   // a big fire (the pyre): light from its body
                // the burning tree burns in its split trunk, low and to the front: a light in its middle would hang among the limbs
                if (r.name == "Story_great_tree") { p = r.transform.TransformPoint(0, 2f, -1.1f); size = 2.4f * r.transform.lossyScale.x; }
                float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(RingCentre.x, RingCentre.z));
                if (dist > 28f) continue;
                _src.Add(new Src { T = r.transform, P = p, Foot = b.min.y, Size = size, Dist = dist, C = isFire ? Warm : gc, Fire = isFire, Seed = _src.Count * 1.73f });
            }
            _src.Sort((a, c) => a.Dist.CompareTo(c.Dist));
        }

        // Every option: turn the moon key off the camera axis (it stood in front of the camera and back-lit the heroes)
        // and give the heroes a stronger cool fill, warmed toward the nearest fires.
        void Shared(Light sun)
        {
            if (sun != null)
            {
                var e = sun.transform.rotation.eulerAngles;
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(e.x, 38f), e.y + 70f, 0);
                sun.intensity *= 1.15f;
            }
            var fc = Shader.GetGlobalColor(FillColorId); var fd = (Vector3)Shader.GetGlobalVector(FillDirId);
            if (fc.maxColorComponent < 0.02f) { fc = new Color(0.10f, 0.12f, 0.18f); fd = _cam != null ? -_cam.transform.forward : Vector3.up; }
            Vector3 warmDir = Vector3.zero; float warm = 0;
            foreach (var s in _src)
            {
                if (!s.Fire) continue;
                float w = Mathf.Clamp01((16f - s.Dist) / 12f) * Mathf.Clamp(s.Size, 0.8f, 3f);
                if (w <= 0) continue;
                warm += w; warmDir += (s.P - (RingCentre + Vector3.up)).normalized * w;
            }
            var col = fc * 1.6f;
            if (warm > 0)
            {
                float k = Mathf.Clamp01(warm / 3f) * 0.38f;
                col += Warm * k;
                fd = Vector3.Slerp(fd.normalized, warmDir.normalized, Mathf.Clamp01(warm / 4f) * 0.5f);
            }
            if (HeroFill)
            {
                col += HeroFillNight;
                if (_cam != null) { var toCam = -_cam.transform.forward; toCam.y = Mathf.Max(toCam.y, 0.35f); fd = toCam.normalized; }
            }
            col.a = 1;
            Shader.SetGlobalColor(FillColorId, col); Shader.SetGlobalVector(FillDirId, fd.normalized);
        }

        static Texture2D Radial()
        {
            if (_radial != null) return _radial;
            const int N = 64;
            _radial = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "NightPool" };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (N - 1f) * 2 - 1, v = y / (N - 1f) * 2 - 1, d = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                float a = Mathf.Pow(1 - d, 2.2f);
                _radial.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            _radial.Apply();
            return _radial;
        }

        // The painted layer: one mesh of ground pools (plus the lighthouse sweep) and one of camera-facing halos, two
        // draw calls in all. Colours and the sweep are updated every frame (a gentle flicker).
        void BuildPools(Transform scenery)
        {
            _moonQuads = BattleLight.MoonPoolQuads(_tier);
            int nh = _src.Count + (_lamp != null ? 1 : 0);
            // the moon quads ride in the sources' pool mesh; with no sources none is built here (see EnsureMoonPool)
            if (BattleLight.PoolMeshes(_tier, nh, false) == 0) return;
            PoolMesh(nh + _moonQuads);
            _haloMat = Materials.Unlit(Color.white); _haloMat.mainTexture = Radial();
            _halos = Quads(scenery, "NightHalos", nh, _haloMat, out _hv, out _hc);
            UpdatePainted(0f);
        }
        void PoolMesh(int n)
        {
            _poolMat = Materials.Unlit(Color.white); _poolMat.mainTexture = Radial(); _poolMat.renderQueue = 2990;
            _pools = Quads(transform, "NightPools", n, _poolMat, out _pv, out _pc);
        }
        // A stop with no light sources (or a dark-sky stop by day) gets its pool mesh only when a lit battle turns the moon
        // pool on, and only on Medium and up (BattleLight.PoolMeshes): Home, the menus and Low add nothing.
        void EnsureMoonPool()
        {
            if (_pools != null || MoonPool <= 0) return;
            int nh = _src.Count + (_lamp != null ? 1 : 0);
            if (BattleLight.PoolMeshes(_tier, nh, true) == 0) return;
            PoolMesh(_moonQuads);
        }

        static Mesh Quads(Transform parent, string name, int n, Material m, out Vector3[] v, out Color[] c)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<SceneryMoves>(); // dynamic: kept out of the static batch
            var mesh = new Mesh { name = name }; mesh.MarkDynamic();
            v = new Vector3[n * 4]; c = new Color[n * 4]; var uv = new Vector2[n * 4]; var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                t[i * 6] = i * 4; t[i * 6 + 1] = i * 4 + 2; t[i * 6 + 2] = i * 4 + 1; t[i * 6 + 3] = i * 4; t[i * 6 + 4] = i * 4 + 3; t[i * 6 + 5] = i * 4 + 2;
            }
            mesh.vertices = v; mesh.uv = uv; mesh.colors = c; mesh.triangles = t;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return mesh;
        }

        static void Flat(Vector3[] v, int i, Vector3 c, Vector3 ax, float along, float across)
        {
            var side = new Vector3(-ax.z, 0, ax.x);
            v[i * 4] = c - ax * along - side * across; v[i * 4 + 1] = c - ax * along + side * across;
            v[i * 4 + 2] = c + ax * along + side * across; v[i * 4 + 3] = c + ax * along - side * across;
        }

        static void Fill4(Color[] c, int i, Color col) { c[i * 4] = c[i * 4 + 1] = c[i * 4 + 2] = c[i * 4 + 3] = col; }

        Vector3 SweepPoint(out Vector3 axXZ)
        {
            var ax = _lamp.TransformDirection(_lampAxis); ax.y = 0;
            axXZ = ax.sqrMagnitude > 1e-4f ? ax.normalized : Vector3.forward;
            return _lampFoot + axXZ * _sweepDist + Vector3.up * 0.06f;
        }

        void UpdatePainted(float t)
        {
            if (_pools == null) return;
            var right = _cam != null ? _cam.transform.right : Vector3.right; var up = _cam != null ? _cam.transform.up : Vector3.up;
            for (int i = 0; i < _src.Count; i++)
            {
                var s = _src[i];
                float fl = s.Fire ? 0.88f + 0.12f * Mathf.PerlinNoise(t * 5f, s.Seed) : 1f;
                float r = s.Size > 2.5f ? s.Size * 1.6f : 2.6f * Mathf.Clamp(s.Size, 0.8f, 1.6f);
                Flat(_pv, i, new Vector3(s.P.x, s.Foot + 0.04f, s.P.z), Vector3.forward, r, r);
                var pc = s.Fire ? WarmPool : s.C; pc.a = (s.Fire ? 0.5f : 0.32f) * fl; Fill4(_pc, i, pc);
                float h = s.Size > 2.5f ? s.Size * 0.9f : 0.75f;
                _hv[i * 4] = s.P + (-right - up) * h; _hv[i * 4 + 1] = s.P + (right - up) * h; _hv[i * 4 + 2] = s.P + (right + up) * h; _hv[i * 4 + 3] = s.P + (-right + up) * h;
                var hc = s.Fire ? new Color(1f, 0.72f, 0.4f) : s.C; hc.a = 0.55f * fl; Fill4(_hc, i, hc);
            }
            if (_lamp != null)
            {
                int i = _src.Count;
                var g = SweepPoint(out var ax);
                Flat(_pv, i, g, ax, 5.5f, 3f); Fill4(_pc, i, new Color(1f, 0.92f, 0.7f, 0.42f));
                var lp = _lamp.position; float h = 1.6f;
                _hv[i * 4] = lp + (-right - up) * h; _hv[i * 4 + 1] = lp + (right - up) * h; _hv[i * 4 + 2] = lp + (right + up) * h; _hv[i * 4 + 3] = lp + (-right + up) * h;
                Fill4(_hc, i, new Color(1f, 0.93f, 0.75f, 0.7f));
            }
            // the moonlit pool under the fight (Medium and up): a wide soft quad and a core over the battle rim, folded to a point
            // (no pixels drawn) while the pool is off, so Home and the menus pay no fill for it
            {
                var mc = BattleLight.MoonPoolColor; var ctr = new Vector3((float)BattleLayout.Centre.X, 0.05f, (float)BattleLayout.Centre.Z);
                float rx = (float)BattleLayout.Rx, rz = (float)BattleLayout.Rz;
                for (int q = 0; q < _moonQuads; q++)
                {
                    int i = _src.Count + (_lamp != null ? 1 : 0) + q;
                    float k = (float)(q == 0 ? BattleLight.MoonPoolWide : BattleLight.MoonPoolCore);
                    double peak = q == 0 ? BattleLight.MoonPoolWideAlpha : BattleLight.MoonPoolCoreAlpha;
                    float on = MoonPool > 0 ? 1f : 0f;
                    Flat(_pv, i, ctr, Vector3.forward, rz * k * on, rx * k * on);
                    Fill4(_pc, i, new Color((float)mc[0], (float)mc[1], (float)mc[2], (float)peak * MoonPool));
                }
            }
            _pools.vertices = _pv; _pools.colors = _pc;
            if (_halos != null) { _halos.vertices = _hv; _halos.colors = _hc; }
        }

        // Real lights (B, C) on the first frame, after ArenaReactor.Start has added its brazier lights.
        void StartLights()
        {
            _started = true;
            if (_ringOn) RingLight();
            if (_option < 2) { if (_ring != null) Summary += "; ring moonlight"; return; }
            int existing = 0;
            foreach (var s in _src) if (s.T.GetComponentInChildren<Light>() != null) existing++;
            int budget = _option == 3 ? CBudget[_tier] : Mathf.Max(0, PointBudget[_tier] - existing);
            foreach (var s in _src)
            {
                if (_lights.Count >= budget) break;
                if (s.T.GetComponentInChildren<Light>() != null) continue;
                var l = new GameObject("NightLight").AddComponent<Light>();
                l.transform.SetParent(transform, false); l.transform.position = s.P + Vector3.up * 0.25f;
                l.type = LightType.Point; l.shadows = LightShadows.None; l.color = s.C;
                bool big = s.Size > 2.5f;
                l.range = big ? 16f : s.Fire ? 7f : 4.5f;
                l.intensity = big ? 30f : s.Fire ? 6f : 2.5f;
                _lights.Add(l); _lit.Add(s);
            }
            if (_lamp != null && _tier >= 2)
            {
                _spot = new GameObject("NightBeam").AddComponent<Light>();
                _spot.transform.SetParent(transform, false);
                _spot.type = LightType.Spot; _spot.shadows = LightShadows.None; _spot.color = new Color(1f, 0.93f, 0.75f);
                _spot.spotAngle = 30f; _spot.innerSpotAngle = 12f;
                float d = Vector3.Distance(_lamp.position, SweepPoint(out _));
                _spot.range = d * 1.8f; _spot.intensity = 1.6f * d * d;   // URP point/spot falloff is about 1/d^2
            }
            if (_lights.Count > 0 || _spot != null || _ring != null) Shader.SetGlobalFloat(ExtraId, 1f);
#if SB_URP
            if (_option == 3 && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            { _maxAddRestore = urp.maxAdditionalLightsCount; urp.maxAdditionalLightsCount = 8; }
#endif
            Summary += $"; real lights {_lights.Count} point (+{existing} brazier){(_spot != null ? " + beam spot" : "")}{(_ring != null ? " + ring moonlight" : "")}";
        }

        // The ring moonlight: a wide, soft, cool spot from above and behind the battle camera onto the ring centre, so the
        // heroes' camera-facing sides read at night (the fires stand 6-8 m away and never reach them; comparison run 46571622234).
        void RingLight()
        {
            var centre = RingCentre + Vector3.up * 0.9f;   // hero chest height
            var back = _cam != null ? _cam.transform.position - centre : new Vector3(0, 0, -1);
            back.y = 0; back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
            var pos = centre + back * 6f + Vector3.up * 7f;
            _ring = new GameObject("NightRingMoon").AddComponent<Light>();
            _ring.transform.SetParent(transform, false);
            _ring.transform.position = pos; _ring.transform.rotation = Quaternion.LookRotation(centre - pos);
            _ring.type = LightType.Spot; _ring.shadows = LightShadows.None; _ring.color = new Color(0.72f, 0.8f, 1f);
            _ring.spotAngle = RingCone; _ring.innerSpotAngle = RingInner;
            float d = Vector3.Distance(pos, centre);
            _ring.range = d * 1.6f; _ring.intensity = RingAtHeroes * d * d;   // about RingAtHeroes at the heroes (URP falloff is about 1/d^2)
            Shader.SetGlobalFloat(ExtraId, 1f);
        }

        void Update()
        {
            if (!_started) StartLights();
            EnsureMoonPool();
            float t = Time.time;
            UpdatePainted(t);
            for (int i = 0; i < _lights.Count; i++)
                if (_lights[i] != null && _lit[i].Fire && _lit[i].Size <= 2.5f) _lights[i].intensity = 6f * (0.85f + 0.3f * Mathf.PerlinNoise(t * 6f, _lit[i].Seed));
            if (_spot != null && _lamp != null)
            {
                var g = SweepPoint(out _);
                _spot.transform.position = _lamp.position;
                _spot.transform.rotation = Quaternion.LookRotation(g - _lamp.position);
            }
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(ExtraId, 0f);
            Shader.SetGlobalFloat(NightRimId, 0f);
#if SB_URP
            if (_maxAddRestore >= 0 && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.maxAdditionalLightsCount = _maxAddRestore;
#endif
            if (_pools != null) Destroy(_pools);
            if (_halos != null) Destroy(_halos);
            if (_poolMat != null) Destroy(_poolMat);
            if (_haloMat != null) Destroy(_haloMat);
        }
    }
}
